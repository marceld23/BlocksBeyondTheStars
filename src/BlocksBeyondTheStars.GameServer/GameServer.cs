// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Reflection;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The authoritative game server: it owns the world, players and ship, validates every
/// client intent and broadcasts the resulting state. The client never decides outcomes
/// (technical requirements §7, §15). Drive it by calling <see cref="Tick"/> at the
/// configured rate, or use <see cref="Run"/> for a blocking loop.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001:Types that own disposable fields should be disposable",
    Justification = "Process-lifetime singleton; its ManualResetEventSlim is released when the host process exits. Making it IDisposable would cascade CA2213 onto the long-lived owned services (transport, persistence) that the host tears down explicitly.")]
public sealed partial class GameServer
{
    private const string ShipId = "default";
    private const float MaxReach = 8f;
    internal const int HotbarSlots = 9;
    private const int MaxPlayerNameLength = Protocol.MaxPlayerNameLength; // client-supplied names are capped to this on join (the client fields cap at the same, #1368)

    // Vertical build band: client-driven block edits and chunk streaming are clamped to this Y range so a
    // spoofed position can't make the server generate/persist chunks at arbitrary heights — otherwise a cheat
    // client placing/mining at ever-increasing Y grows RAM + disk without bound (DoS). The band is far wider
    // than any legitimate build: terrain sits near Y≈64, the highest planet atmosphere line is ~320 (above
    // which a player floats in space on foot). The floor covers the DEEPEST world foundation roll
    // (surface − 2048 → bedrock near Y −1990, #580) so "dig to the bedrock" works on every world — the old
    // −512 silently walled off the bottom kilometre on deep-rolled worlds. Widening the band grows the
    // worst-case chunk volume a spoofed client could force by ~2×; still hard-bounded, and the streaming
    // LOD never sends deep chunks far from a player, so normal-play cost is unchanged.
    private const int MinBuildY = -2100;
    private const int MaxBuildY = 1024;

    /// <summary>True when a client-supplied block Y is inside the legal vertical build band (see MinBuildY).</summary>
    private static bool WithinBuildHeight(int y) => y >= MinBuildY && y <= MaxBuildY;

    /// <summary>Replaces every control character (CR/LF/tab/ANSI/NUL) in a client-supplied string with a
    /// space. Used before any free text is broadcast to other players or written to a log/file — control
    /// chars would otherwise corrupt chat UIs, forge log lines or break persisted JSON.</summary>
    internal static string StripControlChars(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var sb = new System.Text.StringBuilder(text.Length);
        foreach (char c in text)
        {
            sb.Append(char.IsControl(c) ? ' ' : c);
        }

        return sb.ToString().Trim();
    }

    private readonly ServerConfig _config;
    private readonly GameContent _content;
    private readonly IServerTransport _transport;

    /// <summary>#1531: set when the transport can carry message objects (the in-process loopback) — every send
    /// site below prefers it, skipping the codec entirely. Null for socket transports.</summary>
    private readonly IObjectServerTransport? _objectTransport;
    private readonly IWorldRepository _repo;
    private readonly IGameLogger _log;
    // Not readonly only for the SetAiProviderForTest seam (#2591), which swaps in a fake behind the same screen.
    private IAiMissionProvider _ai;

    private readonly Lazy<CrashReportWriter> _crashWriter;

    /// <summary>The durable, endpoint-independent sink for contained tick faults and process-wide crashes.
    /// Lazily created (after <see cref="Start"/> has resolved the world directory) and shared with the host's
    /// <c>AppDomain</c>/<c>TaskScheduler</c> handlers so every server fault is written to one place.
    /// <see cref="Lazy{T}"/> instead of <c>??=</c> (#426 S18): the first accesses can race — a crash handler
    /// on any thread vs. the tick thread — and a torn double-init would split reports over two writers.</summary>
    public CrashReportWriter CrashWriter => _crashWriter.Value;

    /// <summary>Build string baked into each crash report (informational version if the build set one, else
    /// the assembly version) so a report identifies the binary that produced it.</summary>
    private static string ServerVersionString =>
        typeof(GameServer).Assembly.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(GameServer).Assembly.GetName().Version?.ToString()
        ?? "unknown";

    private readonly Dictionary<int, PlayerSession> _sessions = new();

    // Synthetic connection ids for local (non-networked) sessions count down from -1 so they
    // never collide with transport-assigned ids (which are positive).
    private int _nextLocalConnectionId = -1;

    private WorldMetadata _meta = new();

    /// <summary>The galaxy-global generator settings (#2235): seed, world options, continents, lava cores, terrain
    /// generation. Never configured for a body — every resident world generates with its own sibling of it
    /// (<see cref="ServerWorld.Generator"/>), and a computation about a body that is not under the cursor gets a
    /// short-lived sibling of its own (<see cref="BodyGenerator"/>).</summary>
    private WorldGenerator _generatorTemplate = null!;

    /// <summary>Set (and restored in a <c>finally</c>) while a computation runs for a body that is not the active world:
    /// <see cref="_generator"/> then answers for that body (#2235).</summary>
    private WorldGenerator? _bodyGeneratorOverride;

    /// <summary>The generator the server's direct terrain queries use (#2235): the active world's own generator — or,
    /// while <see cref="_bodyGeneratorOverride"/> is set, the one made for the body being computed. Never shared between
    /// worlds, so a chunk another world generates inline can no longer move the ground under this world's queries.</summary>
    private WorldGenerator _generator => _bodyGeneratorOverride ?? _worlds?.Active?.World.Generator ?? _generatorTemplate;

    /// <summary>A fresh generator in a body's mode for a computation about that body (#2235) — the landing pads of a
    /// body not yet loaded, the weather at another body's pads. It replaces the old save-mode / set-mode /
    /// restore-mode dance on the one shared generator, which also threw away the active world's column memos.</summary>
    private WorldGenerator BodyGenerator(int circumference, bool cratered, IReadOnlyList<BlocksBeyondTheStars.WorldGeneration.LandingPadFlatten>? pads,
        string locationId)
    {
        var generator = _generatorTemplate.CreateSibling();
        generator.SetWorldMode(circumference, cratered, pads, locationId);
        return generator;
    }

    private WorldManager _worlds = null!;
    private Galaxy _galaxy = new();

    /// <summary>The session the server is currently serving (the "ship cursor"). Per-player ship state
    /// (`_ship`/`_ships`/`_activeShipId`) resolves through this, set before each player's messages + ticks
    /// (mirrors the world Active cursor; single-threaded). Falls back to the first joined player.</summary>
    private PlayerSession? _current;

    /// <summary>Empty placeholder returned when no player is being served (avoids null ship access).</summary>
    private readonly ShipState _noShip = new();

    private PlayerSession? CurrentOrFirst()
    {
        if (_current is { Joined: true })
        {
            return _current;
        }

        foreach (var s in _sessions.Values)
        {
            if (s.Joined)
            {
                return s;
            }
        }

        return _current;
    }

    /// <summary>The active ship of the player currently being served (the ship cursor).</summary>
    private ShipState _ship
    {
        get
        {
            var s = CurrentOrFirst();
            return s != null && s.Ships.TryGetValue(s.ActiveShipId, out var ship) ? ship : _noShip;
        }
    }

    /// <summary>Points the ship cursor at a session, refreshing the derived combat stats for its ship.</summary>
    private void SetCurrent(PlayerSession session)
    {
        if (!ReferenceEquals(_current, session))
        {
            _current = session;
            RecomputeShipCombatStats();
        }
    }

    /// <summary>Points BOTH cursors (world + ship) at a player before serving them — used by the public
    /// test/util entry methods that bypass the OnPayload dispatch (which already does this).</summary>
    private void Serve(PlayerSession session)
    {
        SetActiveWorld(session.CurrentLocationId);
        SetCurrent(session);
    }

    /// <summary>The active voxel world. Routed through <see cref="WorldManager"/> so multi-world can hold
    /// several resident worlds; today there is exactly one active world (behaviour unchanged).</summary>
    private ServerWorld _world => _worlds.Active.World;

    private double _sinceAutoSave;
    // Far-chunk unload throttle: sweeping every loaded chunk against every player each tick would be wasteful,
    // so the server only evicts out-of-range cached chunks on this cadence (seconds). Bounds server memory on
    // long exploration — without it _loaded grows unbounded as a player crosses the world (the cache never shrank).
    private double _sinceChunkSweep;
    // Fractional playtime carry: whole seconds are flushed into _meta.CumulativePlaytimeSeconds, the
    // sub-second remainder lives here between ticks. Only advanced while a player is joined.
    private double _playtimeCarry;
    private volatile bool _running;
    // Latches a stop request permanently, unlike _running which Run() re-arms on entry. Needed because the
    // SIGINT handler is registered BEFORE Start() (issue #243): a stop requested while startup worldgen is
    // still running must survive until Run() begins, which then drains + saves immediately instead of looping.
    private volatile bool _stopRequested;
    // True while the Run() loop owns the tick thread. Lets Stop() (possibly called from another thread, e.g. a
    // Ctrl-C handler) hand the save off to the run loop instead of saving concurrently with a live Tick().
    private volatile bool _runLoopActive;
    private readonly System.Threading.ManualResetEventSlim _stopped = new(true);

    public GameServer(
        ServerConfig config,
        GameContent content,
        IServerTransport transport,
        IWorldRepository repo,
        IGameLogger? logger = null,
        IAiMissionProvider? aiProvider = null)
    {
        _config = config;
        _content = content;
        _transport = transport;
        _objectTransport = transport as IObjectServerTransport;
        _repo = repo;
        _log = logger ?? new NullGameLogger();
        // #3518: the generator entries the source registry does not accept (unknown source, wrong pool, bad parameters) are
        // dropped with a warning — Shared, which loads the content, cannot see the registry.
        WorldGeneration.Sources.SourceTemplates.Validate(content, _log.Warn);
        // Everything the AI writes for players passes the world's content screen (#1221). Wrapped HERE,
        // at the one place the provider is chosen, so no AI call site has to remember it — including an
        // injected test double, which is what lets the fallback be tested.
        _ai = new ScreenedAiTextProvider(
            aiProvider
            ?? (config.AiLevel != AiLevel.Off
                ? new HttpAiMissionProvider(config.AiBackendUrl, timeoutSeconds: config.AiTimeoutSeconds)
                : new NullAiMissionProvider()),
            ScreenAiText);
        _crashWriter = new Lazy<CrashReportWriter>(
            () => new CrashReportWriter(
                BugReportPaths.ResolveCrashes(Path.Combine(_repo.WorldDirectory, "crashes")),
                _config.WorldName,
                ServerVersionString,
                _meta?.Seed ?? 0L), // #4080: built at the first crash, when the world's metadata is loaded
            LazyThreadSafetyMode.ExecutionAndPublication);
        ConstructSystems();
        WireSoundersStory(); // #3368: the Sounders' Song — puzzle starters, solved handlers, the dialog listener

        // The tick order, built once — see GameServerTickSchedule.cs. These four lines must stay the LAST statements of
        // the constructor: a schedule entry may capture a subsystem field (e.g. after a subsystem extraction), which must
        // already be assigned by then.
        _heldSchedule = BuildHeldSchedule();
        _preWorldSchedule = BuildPreWorldSchedule();
        _perWorldSchedule = BuildPerWorldSchedule();
        _postWorldSchedule = BuildPostWorldSchedule();
    }

    private GameRules Rules => _config.Rules;

    public ServerWorld World => _world;
    public ShipState Ship => _ship;
    public Galaxy Galaxy => _galaxy;
    /// <summary>The location of the active cursor world (the world being operated on). With one player/
    /// world this is simply where they are; <c>_meta.ActiveLocationId</c> remains the default join body.</summary>
    public string ActiveLocationId => _worlds.Active?.LocationId ?? _meta.ActiveLocationId;
    public IReadOnlyDictionary<int, PlayerSession> Sessions => _sessions;
    public WorldMetadata Metadata => _meta;

    /// <summary>Number of worlds currently resident in memory (test/inspection — one per occupied body).</summary>
    public int ResidentWorldCount => _worlds.Count;

    /// <summary>The resident voxel world for a body without moving the active cursor, or null (test/inspection).</summary>
    public ServerWorld? WorldAt(string locationId) => _worlds.Find(locationId)?.World;

    // ---------------- Lifecycle ----------------

    public void Start()
    {
        // #1988: from here to "started on port" every pass reports itself, so a slow boot can be read off the
        // log and the loading screen can show the real step instead of a timed animation.
        _boot = new BootProgress(_log, BootProgress.PlanetStages);
        BootStage("persistence", InitializePersistence);

        // #1510: build every message formatter now, not one by one during the first player's join burst.
        // #1987: …but alongside the galaxy/world build instead of in front of it. Compiling the formatters is
        // 7–8 s of pure Reflection.Emit that depends on nothing, and its result is needed only once
        // _transport.Start opens the port — the last step of this method. Joined below.
        var warmUp = StartFormatterWarmUp();

        var launchRules = _config.Rules.Clone();
        _meta = _repo.LoadMetadata() ?? CreateInitialMetadata();
        _meta.SaveVersion = WorldMetadata.CurrentSaveVersion; // #2223: this build wrote it from here on (a newer save was refused above; an older one was copied first, #2464)
        _systemTimeDays = System.Math.Max(0.0, _meta.SystemTimeDays); // #3041: the year goes on where the save left it

        // World options: once created, the WORLD owns its rules — the save's override replaces the launch
        // config's rules (singleplayer passes creation options only once; dedicated restarts keep the set).
        // Saves from before world options existed have no override and keep using the config's rules.
        if (_meta.RulesOverride is not null)
        {
            _config.Rules = _meta.RulesOverride;
        }

        // Hosted servers can now opt everyone into free space flight from launch config/env. If an
        // older world baked the previous default (off), preserve other saved world rules but lift this one.
        if (launchRules.FreeSpaceFlight && !_config.Rules.FreeSpaceFlight)
        {
            _config.Rules.FreeSpaceFlight = true;
            _meta.RulesOverride = _config.Rules.Clone();
            _log.Info("Free space flight enabled for this world by server launch rules.");
        }

        // Same lift for admin cheats (#642): every existing singleplayer save baked AdminCheats=false
        // (the flag predates --admin-cheats), so without this the launcher's opt-in would only ever
        // reach freshly created worlds. Launch-config cheats are an explicit operator choice — the
        // bundled host always passes the flag; dedicated servers only when started with it.
        if (launchRules.AdminCheats && !_config.Rules.AdminCheats)
        {
            _config.Rules.AdminCheats = true;
            _config.Rules.AllowCheatsInSurvival |= launchRules.AllowCheatsInSurvival;
            _meta.RulesOverride = _config.Rules.Clone();
            _log.Info("Admin cheats enabled for this world by server launch rules.");
        }

        // Creative/Sandbox worlds fly. The rule is new, so every existing Creative save baked the `false`
        // default — without this lift the fix would only ever reach worlds created after the update, and the
        // player who asked for it would still be walking in the world he already has. A Creative world that
        // deliberately turned flight OFF keeps that choice, because the launch rules carry it explicitly.
        if (_config.Rules.GameMode == GameMode.Creative && !_config.Rules.CreativeFlight && launchRules.CreativeFlight)
        {
            _config.Rules.CreativeFlight = true;
            _meta.RulesOverride = _config.Rules.Clone();
            _log.Info("Free flight enabled for this creative world.");
        }

        // Chat screening (#1207) is new, so every existing save deserializes the Filtered default — that is the
        // intended floor and needs no lift. A STRICTER launch choice (a family preset or --chat-mode safe) must
        // still reach an existing world, though, so Safe is lifted onto a save that only carries the default.
        if (launchRules.ChatMode == ChatMode.Safe && _config.Rules.ChatMode == ChatMode.Filtered)
        {
            _config.Rules.ChatMode = ChatMode.Safe;
            _meta.RulesOverride = _config.Rules.Clone();
            _log.Info("Safe chat mode enabled for this world by server launch rules.");
        }

        RepairLegacyShipHulls(); // #2751: once per save — self-built hulls an earlier update left in old block ids (marker saved below)
        _repo.SaveMetadata(_meta);

        _generatorTemplate = new WorldGenerator(_meta.Seed, _content);
        // World options: flora/ore factors are part of the save's description — set BEFORE any chunk
        // generates so worldgen stays deterministic across reloads. Continents (#704) ride the same
        // path: baked at creation, re-applied on every load, never flipped on an existing save.
        _generatorTemplate.SetWorldOptionFactors(
            _meta.Description.FloraDensity.FloraFactor(),
            _meta.Description.RareResources.OreFactor());
        _generatorTemplate.SetContinentsEnabled(_meta.Description.TerrainContinents);
        _generatorTemplate.SetLavaCoreVolcanoes(_meta.Description.LavaCoreVolcanoes); // #1631: new worlds only, like continents
        _generatorTemplate.SetTerrainGeneration(_meta.Description.TerrainGeneration); // #1644: the wave this save was created with
        _generatorTemplate.SetBuildWorkers(BuildWorkers); // #3068: a new world's river grid on several threads
        _generatorTemplate.SetColumnMemoBudget(TerrainMemory.ColumnMemoBytes()); // #4582: one budget for all generators
        _worlds = new WorldManager(_content, _generatorTemplate, _repo);
        if (_content.GetPlanet(_meta.DefaultPlanetType) is { Void: true })
        {
            _boot?.Replan(BootProgress.VoidStages); // a station start runs fewer passes than a planet
        }

        BootStage("galaxy", BuildGalaxy); // resolves _meta.ActiveLocationId to a concrete celestial body id
        BootStage("registries", () =>
        {
            LoadPlayerStations(); // item 20 S4: restore persisted player stations onto the star map + registry
            RecomputeRelayLanes(); // #1125: jump lanes re-derive from the completed relays (never persisted)
            RegisterUniqueDerelict(); // #1129: "The Long Quiet" — the galaxy's one boardable derelict (derived)
            RegisterDerelicts();      // #2632: the broken old stations (seeded builds + their persisted edits)
            LoadAllBases();       // restore player-founded planet bases (Grundstein) server-wide for the travel screen
            LoadAllBasePads();    // #3069: their landing pads, server-wide — the land chooser asks about any body
            LoadPaintDesigns();   // restore the save-global paint-design registry (painted blocks reference it by id)
            LoadCustomShapes();   // …and the player-designed form registry (shaped blocks/items reference it by index)
            LoadWorldTextures();  // …and the textures its admins published for everyone (#1958)
            LoadAllAlliances();   // restore the player alliance graph server-wide (shared station/base access)
            LoadAllCrews();       // restore the crews (#1216) — membership implies alliance while it lasts
            LoadStoryState();     // restore the per-save story progress + active story pack (server-wide, P0)
            LoadBioRegister();    // #2201: the species the save has sampled — what cloning and crossing read
            LoadFloatingSalvage(); // #2748: salvage left floating in space before the restart (fresh entity ids)

            // Ships are per-player now: each player loads/creates their own on join (no global ship at start).
            BuildMissions();
        });

        // Builds the active world for the start body plus all its per-world state (weather, fauna,
        // flora, fluids, landing zones, containers, stamped ship/settlement/wreck). Reused by travel.
        SwitchActiveWorld(_meta.DefaultPlanetType, _meta.ActiveLocationId);

        // Persist any newly generated structure-loot guard keys so caches don't respawn on reload.
        _repo.SaveMetadata(_meta);

        _boot?.BeginFinish(); // #3260: the loading screen says "Connecting…" from here
        FinishFormatterWarmUp(warmUp); // #1987: the formatters must be ready before the port opens
        _boot?.Finish();
        _boot = null; // only the initial boot is reported — a travel-time LoadWorld runs unreported

        _transport.ClientConnected += OnClientConnected;
        _transport.ClientDisconnected += OnClientDisconnected;
        _transport.PayloadReceived += OnPayload;
        _transport.Start(_config.GameplayPort);

        _log.Info($"Server '{_config.ServerName}' started on port {_config.GameplayPort}, world '{_meta.WorldName}' (seed {_meta.Seed}, planet {_meta.DefaultPlanetType}).");
    }

    /// <summary>#1988: the boot's pass reporter while <see cref="Start"/> runs; null at every other time, so a
    /// travel-time world load runs unreported.</summary>
    private BootProgress? _boot;

    /// <summary>Runs a boot pass, reported with its duration while the server is starting (#1988).</summary>
    private void BootStage(string name, Action step)
    {
        if (_boot is null)
        {
            step();
            return;
        }

        _boot.Run(name, step);
    }

    /// <summary>Runs one step inside a boot pass, reported indented beneath it (#1990).</summary>
    private void BootDetail(string name, Action step)
    {
        if (_boot is null)
        {
            step();
            return;
        }

        _boot.Detail(name, step);
    }

    /// <summary>Opens the save and brings its block-id palette up to date — the first boot pass.</summary>
    private void InitializePersistence()
    {
        try
        {
            _repo.Initialize();
        }
        catch (InvalidDataException ex)
        {
            _log.Error($"Failed to initialize persistence: database is corrupted. " +
                       $"The database was left untouched. Error: {ex.Message}");

            throw;
        }

        EnsureSaveVersionSupported(); // #2223: a save a newer build wrote is refused before anything is rewritten

        // Record the current block-id palette and remap any save written under a different block set BEFORE
        // world load. Block ids are assigned by key sort order, so adding a block shifts them; without this a
        // content update would silently decode every stored edit to the wrong block.
        // #2223: a copy of the save before its ids are rewritten — and #2464: a copy before an older save is
        // stamped with this build's save version (one copy covers both when they happen together).
        if (!BackupBeforePaletteRemap())
        {
            BackupBeforeSaveVersionStamp();
        }

        _repo.EnsureBlockPalette(_content.BlockPalette());
    }

    /// <summary>The background message-formatter warm-up (#1987) and what it measured.</summary>
    private sealed class FormatterWarmUp
    {
        public System.Threading.Thread? Thread;
        public int Count;
        public double ElapsedMs;

        public void Run()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Count = NetCodec.WarmUp();
            ElapsedMs = watch.Elapsed.TotalMilliseconds;
        }
    }

    /// <summary>
    /// Starts the formatter warm-up (#1510) on a background thread so its 7–8 s of Reflection.Emit overlap the
    /// galaxy + world build instead of preceding it (#1987). Encoding from that thread while the boot's own
    /// broadcasts encode on this one is safe: MessagePack serialization is thread-safe and NetCodec's encode
    /// scratch buffer is <c>[ThreadStatic]</c>.
    /// <para>A platform that cannot start a thread — the in-browser build runs this very server in-process —
    /// warms up inline instead, exactly as before; the same fallback <see cref="ChunkGenerationPool.TryStart"/>
    /// uses (#1817). There the warm-up is cheap anyway, because IL2CPP cannot build the dynamic formatters at
    /// all and the codec falls back to JSON on the first encode.</para>
    /// </summary>
    private FormatterWarmUp StartFormatterWarmUp()
    {
        var warmUp = new FormatterWarmUp();
        try
        {
            var thread = new System.Threading.Thread(warmUp.Run)
            {
                IsBackground = true,
                Name = "netcodec-warmup",
                Priority = System.Threading.ThreadPriority.BelowNormal, // the world build is what the player waits for
            };
            thread.Start();
            warmUp.Thread = thread;
        }
        catch (Exception)
        {
            warmUp.Run(); // no threads on this platform — inline, like before
        }

        return warmUp;
    }

    /// <summary>Waits for the warm-up (if it ran on a thread) and logs its result — one log site for both paths,
    /// so the line always says what was compiled and how long it took.</summary>
    private void FinishFormatterWarmUp(FormatterWarmUp warmUp)
    {
        warmUp.Thread?.Join();
        string how = warmUp.Thread is null ? "inline" : "in parallel with the world build";
        _log.Info($"NetCodec warm-up: {warmUp.Count} message formatters compiled ({warmUp.ElapsedMs:F0} ms, {how}).");
    }

    private WorldMetadata CreateInitialMetadata()
    {
        long seed = _config.Seed != 0 ? _config.Seed : WorldGenerator.StableHash(_config.WorldName);
        return new WorldMetadata
        {
            WorldName = _config.WorldName,
            Seed = seed,
            DefaultPlanetType = _config.StartPlanet,
            ActiveLocationId = _config.StartPlanet,
            Description = _config.World,
            // Bake the chosen singleplayer "Creative" world options into the save so they persist + reapply.
            CreativeUnlockAllBlueprints = _config.CreativeUnlockAllBlueprints,
            CreativeStartAllShips = _config.CreativeStartAllShips,
            CreativeStarterKit = _config.CreativeStarterKit,
            // World options: the rules chosen at creation become the world's own (live admin edits update them).
            RulesOverride = _config.Rules.Clone(),
            // Born after ship-as-object: no stamped hulls can exist in this save, so the legacy
            // stamp-residue cleanup (#870) must never touch it.
            CreatedWithShipObjects = true,
        };
    }

    /// <summary>
    /// Builds the deterministic galaxy from the seed + world description, applies persisted
    /// generation status, and marks the start location as visited.
    /// </summary>
    private void BuildGalaxy()
    {
        // #1123: a grown save regenerates with the persisted extra count — system N is a pure function
        // of (seed, N), so the grown systems come back byte-identical, in the same pass as the fixed ones.
        int systemCount = _meta.Description.StarSystemCount + Math.Max(0, _meta.GalaxyGrownSystems);
        // #2437: the generator is told the start type so its gas-giant pass never eats the planet the pick below lands on.
        _galaxy = GenerateGalaxy(systemCount); // #3640: with the civilizations' pinned guarantees
        _padCache.Clear(); // pads are a function of the galaxy (#1618)
        _fixedBodies.Clear(); // #3969: the hand-made systems append their bodies again below
        _seasonProfiles.Clear(); // #3993: profiles are a function of the galaxy's bodies and types

        // #2242: the wormholes — a pure pass over the FIXED systems after the generator, so the layout is untouched
        // and growth never moves one. Never in the story's finale system (it is not even in the galaxy yet).
        _galaxy.Wormholes = WormholePlacer.Place(_galaxy.Systems, _meta.Seed, _meta.Description.Wormholes,
            _meta.Description.StarSystemCount, _content.Wormholes);

        // #2353: the debris fields — the same kind of pure pass, AFTER the wormholes (their ends measure the outermost
        // orbit over every body, and a field never moves one). The generator's SeparateFromBodies skips the new kind, so
        // the start station added later (EnsureStartSystemStation) lands where it always did.
        DebrisFieldPlacer.Place(_galaxy.Systems, _meta.Seed, _meta.Description.DebrisFields,
            _meta.Description.StarSystemCount, _content.SpaceSalvage, ArchetypeNameOf);

        var stored = _repo.LoadLocationStatuses();
        foreach (var body in _galaxy.AllBodies())
        {
            if (stored.TryGetValue(body.Id, out var s) && Enum.TryParse<GenerationStatus>(s, out var status))
            {
                body.Status = status;
            }

            // #468: the persisted type map is the authority — a body keeps the type it was first seen with,
            // no matter how data/planets.json changed since. Unknown pinned types (a removed data entry)
            // fall back to the fresh derivation rather than crashing LoadWorld.
            if (_meta.BodyPlanetTypes.TryGetValue(body.Id, out var pinned)
                && _content.GetPlanet(pinned) is not null)
            {
                body.PlanetType = pinned;
            }
        }

        // Choose a start body: the first planet matching the configured start planet type. When no body
        // matches, two fallbacks keep the start experience intact (air + food + materials):
        //  - Unknown type (a --start-planet typo would otherwise crash LoadWorld): adopt the first
        //    breathable planet that grows flora, else any planet, as the world default.
        //  - Known type without a body in this galaxy (per-type frequency overrides removed it, or a
        //    forced --start-planet for the marketing captures): RETYPE the first planet to the configured
        //    type. The start terrain is always generated from DefaultPlanetType, so retyping keeps the
        //    star map — and a later travel-back, which regenerates by body type — consistent with the
        //    surface the player actually spawned on.
        CelestialBody? start = null, firstPlanet = null, firstBreathable = null;
        foreach (var body in _galaxy.AllBodies())
        {
            if (body.Kind != CelestialKind.Planet)
            {
                continue;
            }

            firstPlanet ??= body;
            if (firstBreathable is null
                && _content.GetPlanet(body.PlanetType ?? string.Empty) is { } def
                && string.Equals(def.Atmosphere, "breathable", StringComparison.OrdinalIgnoreCase)
                && def.FloraDensity > 0)
            {
                firstBreathable = body;
            }

            if (body.PlanetType == _meta.DefaultPlanetType)
            {
                start = body;
                break;
            }
        }

        if (start is null && firstPlanet is not null)
        {
            if (_content.GetPlanet(_meta.DefaultPlanetType) is null)
            {
                start = firstBreathable ?? firstPlanet;
                _meta.DefaultPlanetType = start.PlanetType ?? string.Empty;
            }
            else
            {
                start = firstPlanet;
                start.PlanetType = _meta.DefaultPlanetType;
            }
        }

        if (start is not null)
        {
            _meta.ActiveLocationId = start.Id;
            _startBodyId = start.Id; // #3993: the start planet always has four seasons
            _generatorTemplate.SetStartBody(start.Id); // #4549: and always an average landscape
            // #596: the start planet always carries rings — the sky band is the feature's shop window.
            // Deterministic from the body id, so every restart re-derives the same ring; cosmetic only.
            UniverseGenerator.EnsureStartPlanetRings(start);
            // #678: the start planet is a landmark — it trades its designation for a coined proper name.
            // Runs after the retype above so the name's biome flavor matches the FINAL planet type.
            var startSystem = _galaxy.Systems.FirstOrDefault(s => s.Id == start.SystemId);
            if (startSystem is not null)
            {
                UniverseGenerator.EnsureStartPlanetProperName(startSystem, start);
            }

            // #2691: from generation 26 the start planet is never a small world (a size floor, re-derived on every load like
            // the ring). Before LoadWorld, so the world is built at that size.
            UniverseGenerator.EnsureStartPlanetSize(startSystem, start, _meta.Seed, _meta.Description);

            // #2988: from generation 31 the start system carries lead and uranium (the jump generator's fuel) — only while
            // its types are not pinned yet (a fresh world); the pins below keep the retype from then on.
            if (startSystem is not null && !_meta.BodyPlanetTypes.ContainsKey(start.Id))
            {
                foreach (var ore in UniverseGenerator.EnsureStartSystemJumpOres(startSystem, start, _meta.Seed, _meta.Description, _content))
                {
                    _log.Info($"Start system '{startSystem.Name}' lacked a jump ore — '{ore.Name}' ({ore.Id}) is now '{ore.PlanetType}'.");
                }
            }

            if (start.Status != GenerationStatus.Visited)
            {
                start.Status = GenerationStatus.Visited;
                _repo.SetLocationStatus(start.Id, start.Status.ToString());
            }
        }

        // #468 (decision #1: freeze): pin every body's FINAL type — including the start-planet retype
        // above — so future planets.json edits can never re-roll them. On an existing save this adopts
        // whatever the player currently sees; new systems get pinned the first time they appear.
        bool typesDirty = false;
        foreach (var body in _galaxy.AllBodies())
        {
            if (string.IsNullOrEmpty(body.PlanetType))
            {
                continue;
            }

            if (!_meta.BodyPlanetTypes.TryGetValue(body.Id, out var known) || known != body.PlanetType)
            {
                _meta.BodyPlanetTypes[body.Id] = body.PlanetType;
                typesDirty = true;
            }
        }

        if (typesDirty)
        {
            _repo.SaveMetadata(_meta);
        }

        // 2026-09: a type with a fixed name (Titas) names its body — after the pins, so the name follows the final type.
        UniverseGenerator.ApplyFixedNames(_galaxy, _content);

        // #1924: the start system always has a real station (after the names, so it is called after the final start
        // name). A pre-variance save already has a fallback station in every system; an older save starting in sys0 keeps
        // its synthesized one (it may have been boarded) — everywhere else nothing guaranteed a station before.
        if (_meta.Description.SpaceStations != Frequency.Off && _meta.Description.SystemVariance
            && _galaxy.FindBody(_meta.ActiveLocationId) is { } startBody
            && (startBody.SystemId != "sys0" || _meta.Description.TerrainGeneration >= WorldDescription.StartStationGeneration)
            && _galaxy.Systems.FirstOrDefault(s => s.Id == startBody.SystemId) is { } homeSystem
            && UniverseGenerator.EnsureStartSystemStation(homeSystem, startBody) is { } homeStation)
        {
            _log.Info($"Start system '{homeSystem.Name}' rolled no station — added '{homeStation.Name}' ({homeStation.Id}).");
        }

        // #2632: the derelict stations — the LAST pass, after the start station (which must never count a derelict as the
        // system's station) and after the names (one drifts beside a body); old saves gain theirs like the debris fields.
        PlaceDerelicts();

        // #3357: the pack star systems this save revealed before (the Sounders' Ornemis), back at their pinned map spot —
        // after the start body is chosen, so they never become the spawn world.
        EnsurePackSystemsInGalaxy();

        // #3969: the fixed systems of data/systems (Sol) the save revealed before, back at their pinned spot — and one whose
        // growth rule an older save already met. After the pack systems, so a pack keeps an id both declare.
        EnsureFixedSystemsInGalaxy();

        // Finale (P6): the galaxy is regenerated from seed each start, so an already-revealed save needs its Guardian
        // system re-appended — but the story state is not loaded yet at this point (the "registries" boot stage
        // runs after this one), so LoadStoryState does it (#2460, B06). It still lands after start-body selection,
        // so it never affects the spawn world. A fresh reveal adds it live via RevealGuardianSystemIfReady.
    }

    /// <summary>The archetype a system's INHABITANTS live by (#546) — traders, bandit ships, ambient drones and UFOs, the bump.
    /// Recomputed from the seed on demand (nothing persisted); the start system is never lawless or empty (#3436,
    /// <see cref="StartSystemArchetype"/>). Layout passes (debris fields, stamped camps) use <see cref="RolledSystemArchetypeOf"/>.</summary>
    private SystemArchetype SystemArchetypeOf(string? systemId)
        => IsStartSystem(systemId) ? StartSystemArchetype(systemId) : RolledSystemArchetypeOf(systemId);

    /// <summary>Sets the world-wide default/active body (used by new joins + the star map) and ensures its
    /// world is resident. Called once at startup.</summary>
    private void SwitchActiveWorld(string planetTypeKey, string locationId)
    {
        _meta.DefaultPlanetType = planetTypeKey;
        _meta.ActiveLocationId = locationId;
        if (_ship is not null)
        {
            _ship.CurrentLocationId = locationId;
        }

        LoadWorld(planetTypeKey, locationId);
        _repo.SaveMetadata(_meta);
    }

    /// <summary>Ensures the world for a body is resident (creating + initialising it the first time) and
    /// makes it the active cursor. Cached: a revisited world keeps its in-memory state. Returns the world.</summary>
    private LoadedWorld LoadWorld(string planetTypeKey, string locationId)
    {
        var planet = _content.GetPlanet(planetTypeKey)
                     ?? throw new InvalidOperationException($"Unknown planet type '{planetTypeKey}'.");

        // The walkable circumference varies by body: asteroids are tiny, moons small, planets large
        // (deterministic from the body id + its size class), and the noise/wrap/chunk keys all use it.
        var worldBody = _galaxy?.FindBody(locationId);
        var sizeClass = WorldConstants.SizeClassFor(worldBody?.Kind ?? CelestialKind.Planet, planet.Key);
        // #549: the archetype's size bias stretches the band (lone giant up to 16000, swarm dwarf down to
        // 4000); bodies outside the galaxy (station interiors, ship worlds) carry no bias.
        // #2691: from terrain generation 26 the size is seeded by the world as well (older saves keep their classic sizes).
        int circumference = WorldCircumferenceOf(locationId, sizeClass, worldBody?.SizeBias ?? 0f);

        var world = _worlds.GetOrCreate(planet, locationId, circumference, out bool isNew);
        world.SizeClass = sizeClass; // remembered for the per-world gravity band seeded in InitWeather
        // Airless MOONS get cratered regolith too (item 33) — even when their planet type normally has air on a
        // full planet. The asteroid type carries Cratered in data, so it's handled by the planet type itself.
        world.World.Cratered = IsAirlessMoon(worldBody, planet); // stamped on the world so chunk gen re-configures fully (#424 S13)
        // Frontier scaling (#1122): outer systems generate richer rare-tier veins. Stamped like Cratered,
        // so every chunk generation re-configures the shared generator with it.
        world.World.FrontierOreBoost = FrontierOreBoostFor(FrontierTierForBody(locationId));
        // Configure this world's own generator (#2235) with the stamps just set (size, cratering, pads —
        // LandingPadFlats is still empty for a brand-new world; BuildLandingPads below refills it).
        // The location id salts the per-body identity (#478): terrain character, rosters, structures.
        world.World.ApplyGeneratorMode();
        if (!isNew)
        {
            return world; // already resident — keep its fauna/structures/edits
        }

        // Fresh world: GetOrCreate set it active. Build its per-world state + structures. The player's own
        // ship is stamped per-player on join/travel (not here), so each player gets their ship in their world.
        ResetWorldRuntimeState();
        BootStage("weather", InitWeather);

        // #586: decide the placement mode BEFORE anything writes blocks. No persisted edits at all ⇒ the
        // world was never materialised ⇒ the guaranteed (escalating) placement search may run; otherwise the
        // frozen legacy search re-derives positions so structures stay attached to their stamped blocks.
        world.VirginAtLoad = !_repo.HasAnyBlockEdits(locationId);
        world.StampReport.Clear();

        // The flora registry is built on EVERY world, void or not (#628). A station grows nothing of its own,
        // but its hydroponics bay holds real crops — and without the registry the server would not recognise
        // them as flora at all, so harvesting one would not schedule a regrow and no seed could be planted
        // aboard. What keeps plants out of open space is the enclosure test in the regrow/plant paths, not
        // this registry. On a void world the species roster comes out empty, which is exactly right: crops
        // are cultivated, so they carry no world identity anyway.
        BootStage("flora", () =>
        {
            InitFlora();
            LoadFloraRegrow(); // restore persisted harvest regrowths so a restart doesn't strand bare cells
            LoadWeatherDeposits(); // #900: restore settled snow so a restart doesn't strand cells that can never melt
        });
        var resident = world.World;
        resident.BlockSet += cell => MarkBaseWallsDirty(resident, cell); // #1367: a build inside a base's box refreshes its wall fill
        resident.BlockSet += cell => MarkBaseAirDirty(resident, cell); // #2543: ...and its sealed-room air
        resident.PlayerBlockSet += cell => GrowBaseWallReach(resident, cell); // #1862: what a player builds sizes the base's fill box
        resident.PlayerBlockSet += cell => GrowBaseAirTop(resident, cell); // #2651: ...and lifts its sky line over the tallest build
        resident.PlayerBlockSet += cell => NoteBaseAnchorEdit(resident, cell); // #3211: ...and joins the base's anchored chunks
        resident.BlockSet += cell => MarkBaseIndexDirty(resident, cell); // #1865: a bed, a post or a crop changed near a base
        resident.BlockSet += cell => OnSentryChainCellSet(resident, cell); // #2879: a sentry post or power relay came or went
        var npcWorld = world;
        resident.BlockSet += cell => MarkNpcPathsDirty(npcWorld, cell); // #1866: a wall built across a walking NPC's route
        resident.BlockSet += cell => OnFurnitureCellSet(npcWorld, cell); // #2655: a bed or seat went (its claim is released) or came
        var farWorld = world;
        resident.BlockSet += cell => MarkFarTileDirty(farWorld, cell); // #1821: a far view sees builds change
        resident.BlockSet += cell => OnRealBlockSetOverSound(farWorld, cell); // #3907: a real block hides the sound block in its cell, air shows it again
        resident.PlayerBlockSet += cell => OnPlayerBlockSetOverSound(farWorld, cell); // #3907: the real side wins — a block a player built dissolves it
        resident.ShapedBlockReplaced += (cell, was, wasShape) => OnShapedBlockReplaced(resident, cell, was, wasShape); // #1961: a form over several blocks falls as one piece
        resident.BlockSet += cell => OnPosterCellSet(farWorld, cell, byPlayer: false); // #4141: a poster whose wall went comes off
        resident.PlayerBlockSet += cell => OnPosterCellSet(farWorld, cell, byPlayer: true); // … and one a player built in front of
        resident.BlockSet += cell => OnHiveCellSet(resident, cell); // #4270: an empty hive (placed or just harvested) starts gathering
        resident.BlockSet += cell => OnWeatherSnowCellSet(farWorld, cell); // #4351: a shovelled drift leaves the thaw table
        resident.BlockSet += cell => OnSandDriftCellSet(farWorld, cell, byPlayer: false); // #4677: … and so does a sand drift
        resident.PlayerBlockSet += cell => OnSandDriftCellSet(farWorld, cell, byPlayer: true); // … or one a player dyed or painted: it is theirs now
        BootStage("containers", LoadContainers); // every world, void ones included: a station's placed crates persist like a planet's (#1562)

        // A void world (an orbital station) has no terrain, so it gets none of the OTHER planet-surface
        // content — no fauna/fluids, no settlements/wrecks/landing zones. Only its stamped structure lives
        // there (the caller stamps it). Weather is initialised above so the env reads its space-sky settings.
        if (!planet.Void)
        {
            BootStage("landing pads", BuildLandingPads); // FIRST: the pads must reach worldgen before any pad-area chunk generates
            BootStage("fluids", () =>
            {
                InitFluids();
                LoadFluidState(); // #657: restore flowing cells so a restart doesn't promote them to sources
            });
            BootStage("fire", () =>
            {
                InitFire();
                LoadFireState(); // #784: restore burn timers so a restart doesn't strand permanent, inert flames
            });
            BootStage("creatures", InitCreatures);

            BootStage("structures", () => WithSiteGround(world.VirginAtLoad, () => // #3569: fresh stamps reserve their ground
            {
                if (locationId == GuardianCoreBodyId)
                {
                    // The finale body is special: ONLY the Guardian-core chamber + its aperture are placed here.
                    // No random settlements / wrecks / vaults / data cubes / net fragments — the procedural
                    // structure generator never touches the finale area (by design), so nothing collides with it.
                    StampGuardianCoreChamber();
                }
                else
                {
                    // 2026-09 (generation 8): a type with a structure whitelist (Titas, Valuma) stamps only what it names.
                    // #3358: Soaniri on any save — the pack appends it to old galaxies too, and no town may stamp over Mirun.
                    bool restricted = StructuresRestricted(planet); // #3421: shared with the /ressaw prediction
                    // #3517: a kind's whitelist key and its data switch come from data/structure_types.json (the switch is read
                    // here for the kinds whose server switch is read here; the others read it beside theirs).
                    bool Allowed(string kind) => StructureKindAllowed(kind, planet, restricted);
                    bool Stamps(string kind) => StructureType(kind).Enabled && Allowed(kind);
                    RegisterBootFootprints(); // #3514: the pads and the planned crash site, before any stamper
                    BootDetail("given places", StampGivenPlaces); // #3980: structures at given seats — before every rolled kind, which keeps clear of them

                    // #3310 (generation 33): a type's stone text tablets (KuBa-W) — first, in front of their pads, on every
                    // world of the type whatever the structure options say (self-skips on every other type).
                    BootDetail("text monuments", StampTextMonuments);

                    // #3358 (the Sounders pack): Soaniri's village Mirun, the ruin city Ornasa and the Choir Tower — on the
                    // sounder_world type only, right after the tablets and before the monuments (they reserve around them).
                    BootDetail("sounder world", StampSounderWorld);
                    BootDetail("civilizations", StampCivilizations); // #3639 (generation 43): a lost civilization on its home body — before the settlements, which keep clear of it
                    bool settles = _config.PlaceSettlements && Stamps(StructureTypeRules.Settlement);
                    if (settles)
                    {
                        BootDetail("settlements", StampSettlement);
                    }

                    // #2125 (generation 19): right after the towns, before anything else reserves ground — the rolled line only
                    // where the towns were stamped; #3985: a place list's lines on its cities' records whatever the options say.
                    BootDetail("intercity rail", () => StampIntercityRail(rolled: settles));

                    if (_config.PlaceRuins && Stamps(StructureTypeRules.Ruin))
                    {
                        BootDetail("ruins", StampRuins); // standalone fallen-city ruins (unprotected) — after settlements so they avoid them
                    }

                    if (Allowed(StructureTypeRules.RailRuin))
                    {
                        BootDetail("rail ruins", StampRailRuins); // #2166 (generation 20): an abandoned monorail station on some worlds — after the ruins, before every later structure
                    }

                    if (Allowed(StructureTypeRules.BanditCamp))
                    {
                        BootDetail("bandit camps", StampBanditCamps); // small hostile outposts (unprotected; self-skips per config + Bandits rule)
                    }

                    if (Allowed(StructureTypeRules.Lodge))
                    {
                        BootDetail("lodges", StampLodges); // #2640: wilderness huts and their residents (generation 25+; after the camps so it avoids them)
                    }

                    if (Allowed(StructureTypeRules.Outpost))
                    {
                        BootDetail("pioneer outposts", StampPioneerOutposts); // #2681: the lodge variant a pioneer lives in (after the huts so it avoids them)
                    }

                    BootDetail("sps labs", StampSpsLabs); // 2026-09: abandoned SPS research stations — only on a type that allows them (Titas)

                    if (_config.PlaceMonuments && Stamps(StructureTypeRules.Monument)) // #3358: a restricted type may keep its rune relics (Soaniri)
                    {
                        BootDetail("monuments", StampMonuments); // eroded rune relics (unprotected) — the only surface feature airless bodies get
                    }

                    if (_config.PlaceFactories && Stamps(StructureTypeRules.Factory))
                    {
                        BootDetail("factories", StampFactories); // rare industrial factories (protected until claimed) — avoid settlements
                    }

                    if (_config.PlaceWrecks && Stamps(StructureTypeRules.Wreck))
                    {
                        BootDetail("wreck", StampWreck);
                    }

                    BootDetail("landmarks", () => StampLandmarks(restricted)); // #3486 (generation 37): one giant authored building — after everything that stands on the ground, before what is buried
                    BootDetail("giant wrecks", () => StampGiantWrecks(restricted)); // #3610 (generation 42): a giant ship wreck — right after the landmark, which it keeps clear of
                    BootDetail("guardian giants", () => StampGuardianGiants(restricted)); // #3680 (generation 44): fallen guardian giants — after every surface structure, which they keep clear of
                    BootDetail("sps towers", () => StampSpsTowers(restricted)); // #3893 (generation 47): the ruin of a guide tower where people live — after every surface structure, which it keeps clear of
                    BootDetail("ancient ruins", () => StampAncientRuins(restricted)); // #3334 (generation 35): the buried G.D.S. ruin — before the vaults, which keep clear of it

                    if (_config.PlaceVaults && Stamps(StructureTypeRules.Vault))
                    {
                        BootDetail("vaults", StampVaults); // buried vault ruins ("Welten reicher" W-R3) — 0-2 per world, loot via containers
                    }

                    if (_config.PlaceDataCubes && Stamps(StructureTypeRules.DataCube))
                    {
                        BootDetail("data cubes", StampDataCubes); // minigame download cubes — 0-N per world (many bodies get none)
                    }

                    if (NetFragmentsLieOn(planet, locationId)) // #4727: shared with the landing map
                    {
                        BootDetail("net fragments", StampNetFragments); // story net fragments scattered on the surface (P2; self-skips when story off / Void)
                    }

                    if (_config.PlaceChests && Stamps(StructureTypeRules.Chest))
                    {
                        BootDetail("chests", StampChests); // rare standalone treasure caches (0-N per body)
                    }

                    if (Stamps(StructureTypeRules.UniqueSite))
                    {
                        BootDetail("unique sites", StampUniqueSites); // #1129: this body may carry one of the galaxy's one-of-a-kind places
                    }
                }
            }));
        }

        LoadPlayerDoors(); // persisted player-built doors load on every world (void or not, settlement or not)
        LoadBeacons();     // placed radio beacons restore their label/owner entities (the blocks come back via edits)
        LoadPosters();     // #4141: the photos hung on this world's walls
        LoadBeams();       // placed beam blocks restore their name/owner entities (the blocks come back via edits)
        LoadCrystalNet();  // #2046: conduits + devices rebuild their networks from their rows
        RegisterPendingWorldCircuits(); // #2260: the settlements' pre-built circuits (a reload finds their rows already)
        LoadBredPlants();  // #2209: which species stands in which cell of this world
        LoadRails();       // #2113: the monorail's pylons, links and trains from the metadata

        MarkBodyVisited(locationId); // #1856: resolves a station world's `station:` id to its body, so stations chart too

        // P3: if a peaceful trader landed on this body while its world was unloaded, re-create its parked ship
        // + pilot now that the world is resident again (the registry is the source of truth, not world state).
        MaterializeLandedTraderHere();

        return world;
    }

    /// <summary>Clears all per-world runtime state so a freshly switched world doesn't keep the old
    /// planet's entities/structures. Persistent collections (landing zones, containers) are reloaded by
    /// their Load* methods; fauna/enemies/NPCs/fluids/flora re-populate from the new world.</summary>
    private void ResetWorldRuntimeState()
    {
        _creatures.Clear();
        _speciesRoster = System.Array.Empty<Shared.Definitions.CreatureSpecies>();
        _planetEnemies.Clear();
        _wadePlans.Clear(); // #2554: robot water-exit plans belong to the old world's machines
        _bandits.Clear();
        _banditCamps.Clear();
        _monuments.Clear();
        _npcs.Clear();
        _worlds.Active.NpcPathQueue.Clear(); // #1866
        _doors.Clear();
        BaseAirDoorsChanged(); // #2543
        _dataCubes.Clear();
        _settlements.Clear();
        _settlementMarkers.Clear();
        _worlds.Active.GuestBeds.Clear(); // #2986
        _baseMarkers.Clear(); // #1865: rebuilt with the residents by the next base-life scan
        _wreckMarkers.Clear();
        _floraRegrow.Clear();
        _fluidLevel.Clear();
        _activeFluid.Clear();
        _fallingFluid.Clear();
        _worlds.Active.LandedShips.Clear(); // parked-ship objects are per-world; a fresh world starts empty
    }

    /// <summary>Travels the given player to a celestial body by id (also the test/util entrypoint). This is
    /// the unconditional "go there" path — it bypasses the Instant Travel quick-travel gate (it stands in for
    /// flying there + landing), so it always lands the player and marks the body visited.</summary>
    public void Travel(string playerId, string destinationBodyId)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is not null)
        {
            HandleTravel(session, new TravelIntent { DestinationBodyId = destinationBodyId }, quickTravel: false);
        }
    }

    /// <summary>Test hook: toggle the Instant Travel world rule.</summary>
    public void SetInstantTravelForTest(bool on) => Rules.InstantTravel = on;

    /// <summary>Test hook: flips the AutoAim world rule (#693) without a session/admin round-trip.</summary>
    public void SetAutoAimForTest(bool on) => Rules.AutoAim = on;

    /// <summary>Test hook for the travel-screen quick-travel path (gated by the Instant Travel rule). Returns
    /// whether the player ended up at the destination (i.e. the travel was allowed).</summary>
    public bool QuickTravelForTest(string playerId, string destinationBodyId)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return false;
        }

        HandleTravel(session, new TravelIntent { DestinationBodyId = destinationBodyId }, quickTravel: true);
        return session.CurrentLocationId == destinationBodyId;
    }

    private bool AllowNormalTravel(PlayerSession session, TravelIntent intent, bool quickTravel, bool adminBypass = false, bool allowCurrentBody = false)
    {
        Serve(session); // act on the traveller's own world + ship (the jump-drive check below needs it)

        if (!Rules.FreeSpaceFlight)
        {
            Reject(session, "travel", "@srv.travel.flight_disabled");
            return false;
        }

        var body = _galaxy?.FindBody(intent.DestinationBodyId);
        // #2506: no way into the Guardian system while the story is off — but a pilot already flying there may still land on
        // the body they are at (the leave-space path), so nobody is stranded.
        bool landingWhereTheyAre = allowCurrentBody
            && string.Equals(intent.DestinationBodyId, session.CurrentLocationId, StringComparison.Ordinal);
        // #3997: an admin's travel command is not bound by the hidden star chart, only by the story's rules.
        bool hidden = body is not null && (adminBypass ? StorySystemHiddenFor(session, body.SystemId) : SystemHiddenFor(session, body.SystemId));
        if (body is null || (hidden && !landingWhereTheyAre))
        {
            Reject(session, "travel", "@srv.travel.no_destination");
            return false;
        }

        // A space station is BOARDED straight from the travel screen (Q1: "board directly"), gated by having
        // visited it before — not landed on like a surface.
        if (body.Kind == CelestialKind.SpaceStation)
        {
            TravelToStation(session, body.Id, quickTravel);
            return false; // the station boarding path handles the travel, so the caller must not continue to land on it
        }

        if ((body.Kind != CelestialKind.Planet && body.Kind != CelestialKind.Moon && body.Kind != CelestialKind.AsteroidField)
            || string.IsNullOrEmpty(body.PlanetType))
        {
            // Planets, moons AND landable asteroids are surfaces you land on (B45); belts/wrecks are not
            // "travel" destinations (you visit those differently).
            Reject(session, "travel", "@srv.travel.surface_only");
            return false;
        }

        if (body.Id == session.CurrentLocationId && !allowCurrentBody)
        {
            Reject(session, "travel", "@srv.travel.already_there"); // allowCurrentBody: the body was never loaded (a hyperjump anchor, #1566)
            return false;
        }

        // Instant Travel gate (world option, default off): the travel-screen shortcut may only reach bodies
        // you've already landed on. To reach a new world, fly there and land manually (which marks it). A
        // manual flight landing (quickTravel=false) bypasses this — you physically flew there.
        if (quickTravel && !Rules.InstantTravel && !session.State.LandedBodies.Contains(body.Id))
        {
            Reject(session, "travel", "@srv.travel.not_visited");
            return false;
        }

        // A jump to a different star system is a hyperspace jump — it needs a jump generator fitted,
        // UNLESS an SPS jump lane links the two systems (#1125): the relay network carries you.
        var origin = _galaxy?.FindBody(session.CurrentLocationId);
        bool hyperjump = origin is null || origin.SystemId != body.SystemId;
        if (hyperjump && !adminBypass && (_ship is null || !_ship.HasModule("jump_generator"))
            && !HasJumpLane(origin?.SystemId, body.SystemId))
        {
            Reject(session, "travel", "@srv.travel.no_jump_generator");
            return false;
        }
        // Fixed landing pads (item 38): claim the player's chosen (or first free) pad before tearing down the
        // flight state. A full body (every pad occupied) refuses the landing here, leaving the player in flight.
        // An observer takes no pad (issue #487): pads are finite and communal, and being refused entry to a busy
        // world — the world most likely to need an operator's eyes — would be exactly backwards.
        if (!session.Spectating && !ClaimPadOrReject(session, body.Id, intent.PadIndex, PadCellOf(intent.HasPadCell, intent.PadCellX, intent.PadCellY, intent.PadCellZ)))
        {
            return false;
        }

        return true;
    }

    /// <summary>Travels (instantly) to a body. <paramref name="quickTravel"/> = true is the travel-screen
    /// shortcut: it is gated by the Instant Travel world rule — when that rule is off you may only quick-travel
    /// to bodies you've already landed on. <paramref name="quickTravel"/> = false is a manual flight landing
    /// (you flew there and chose to set down), which is always allowed. <paramref name="adminTeleport"/> (#2493: a fleet admin's
    /// <c>/goto</c>, which also passes <paramref name="adminBypass"/>) books the arrival silently, like an observer's.</summary>
    private void HandleTravel(PlayerSession session, TravelIntent intent, bool quickTravel = true, bool adminBypass = false, bool allowCurrentBody = false,
        bool adminTeleport = false)
    {

        if (!AllowNormalTravel(session, intent, quickTravel, adminBypass, allowCurrentBody))
        {
            return;
        }

        OtherSideBeforeMove(session); // #3904: a world change (an admin's /goto) brings a player back from over there first

        var body = _galaxy.FindBody(intent.DestinationBodyId)!;
        var origin = _galaxy?.FindBody(session.CurrentLocationId);
        bool hyperjump = origin is null || origin.SystemId != body.SystemId;

        // Per-player travel: only THIS player moves. Other players stay on their own worlds.
        string oldLoc = session.CurrentLocationId;

        // #3139: build the destination FIRST, then close the flight. SpaceClosed goes out at once, the WorldReset only after
        // this; a cold world takes seconds to build, and with the flight closed first the client finished its landing
        // descent and stood on the OLD world's still-loaded chunks for those seconds. Leaving the flight can send a docked
        // visitor home (another world load), so the destination is made the active world again afterwards.
        LoadWorld(body.PlanetType!, body.Id); // loads/initialises the destination + sets the Active cursor
        LeaveSpace(session.State.PlayerId);
        SetActiveWorld(body.Id);
        session.CurrentLocationId = body.Id;
        OnMarkerOwnerLeftWorld(session, oldLoc, disconnected: false); // the players left behind lose this player's pings (#1293)

        // #2493: a fleet admin's /goto is a teleport, not a voyage — booked like an observer's arrival: no jump achievement,
        // no story milestone, no frontier growth, no explorer credit. (The admin's finale shortcut, which drives the arc on
        // purpose, keeps the full arrival.)
        bool silentArrival = session.Spectating || adminTeleport;
        if (hyperjump && !silentArrival)
        {
            OnAchievementHyperjump(session);        // "Jump Pilot" (#1102)
            RecordStoryMilestone("hyperjump:first"); // the save's first jump between stars advances the arc (#1105)
            RaiseGameEvent(session, GameEventKeys.HyperjumpAny, body.SystemId); // #2465
        }

        MarkArrivedOnBody(session, body.Id, silent: silentArrival); // landed here → a quick-travel target + its system now known

        // Park this player's own ship object on the destination world before placing them.
        SetCurrent(session);
        if (_ship is not null)
        {
            _ship.CurrentLocationId = body.Id; // keep the ship's body in sync so a later launch rises off THIS body (B48)
        }

        // An observer arrives with no ship and no announcement (issue #487).
        if (_config.PlaceStarterShip && !session.Spectating)
        {
            PlaceLandedShip();
        }

        var (systemName, planetName) = ActiveLocationNames();
        if (!session.Spectating)
        {
            OnPlayerTravelled(session, body.Id, body.Name); // complete any "travel to a place" mission objective (item 31) — #3502: not by watching

            if (IsGuardianSystemLocation(body.Id))
            {
                TryStartStoryTrack(session); // #2470: never leave a player in the finale without its story
            }

            ShipAiOnTravelled(session); // VEGA onboarding: a landing after the first launch + world-type flavour
            RaiseGameEvent(session, GameEventKeys.TravelLanded, LandingContext(quickTravel, adminBypass)); // #2465
        }

        var pad = PlayerPad(session); // the pad claimed above (item 38)
        int surfaceY = PadSurfaceY(pad.CenterX, pad.CenterZ); // the ship placement's height: median, raised over player builds (#1318)
        var spawn = _shipPlaced ? _healTank : new Vector3f(pad.CenterX + 0.5f, surfaceY + 2f, pad.CenterZ + 0.5f);
        session.State.Position = spawn;
        session.AwaitingSpawnAdopt = true; // #865: the client still streams its pre-landing pose for a beat
        session.Streaming.SentChunks.Clear();
        if (!session.Spectating)
        {
            session.State.RespawnPoint = _shipPlaced ? _healTank : spawn;
            session.State.AboardShip = true;
            BroadcastShipTransit(session, body.Id, pad.CenterX + 0.5f, surfaceY, pad.CenterZ + 0.5f, landing: true); // others see the descent (item 38)
        }

        Send(session, new WorldReset { PlanetType = body.PlanetType!, PlanetName = planetName, SystemName = systemName, Hyperjump = hyperjump, LocationId = session.CurrentLocationId });
        // The parked ship objects and the ground go out BEFORE the position (#1450): the client settles the
        // moment it knows where it is, and the deck it is meant to stand on has to exist by then — with the
        // ship arriving after the snap, the terrain under the pad answered the ground check and the player
        // sank through the deck. The RespawnNotice puts the landing on the strict "feet on a floor" settle
        // (the same channel the touchdown from flight uses, #971) instead of the loose world-spawn one.
        SendLandedShips(session); // every parked ship object on this world (incl. the player's own)
        StreamFootingNow(session, spawn);
        SendPlayerState(session);
        Send(session, new RespawnNotice { X = spawn.X, Y = spawn.Y, Z = spawn.Z, Reason = "@srv.land.touchdown" });
        SendShipCombatStatus(session);
        SendShipPlacement(session);
        SendShipStations(session);
        SendStationsInReach(session); // #1070: the Tab-menu gates start from the server truth, not a guess
        SendPlanetPois(session);
        SendEnvironment(session);
        if (!session.Spectating)
        {
            // Observers watch the world as it is: they neither seed fauna around themselves nor bring pets
            // along, both of which would be visible changes made by an invisible person (issue #487).
            QueueFaunaSeed(session); // arrive to a living world, once its ground has streamed in (#2960)
            SpawnCompanionsForSession(session); // re-materialise the player's pets if this is their companions' home world
        }

        SendCreatures(session);
        SendCompanions(session); // the player's full companion roster (for the Companions menu tab)
        SendDoors(session);
        SendDataCubes(session); // minigame download cubes on this body
        SendNetFragments(session); // story net fragments on this body (P2)
        SendVegaObjective(session); // the story objective is per body — "a fragment is HERE" (#1110)
        SendFactories(session); // factories on this body (animated machines + production terminals)
        SendLandmarks(session); // #3494/#3497: the landmark's far silhouette and its sound emitters
        SendBeacons(session);
        SendMarkers(session); // the new body's markers (#1217) — the old world's set is stale now
        SendBeams(session); // placed beam blocks (teleporter pads) on this body
        SendCrystalNet(session); // #2046: the Crystal Net lists of this world
        SendRails(session);      // #2113: the rail lines and trains of this world
        SendBases(session); // player-founded bases on this body (Grundstein markers)
        MigrateSettlementMemory(session); // #2598: this body's old shared villager entries become people (once)
        BroadcastLandingPads(session); // the arrival claimed a pad — everyone's map must show it (#1020)
        SendContainers(session);
        SendStarMap(session);
        SendSystemWeather(session); // #2173: the live weather of the system's bodies (sky bodies, maps)
        SendShipRepairStatus(session); // the repair panel follows the ship, not the last console press (#1561)
        SyncAppearance(session); // faces + body paintings both ways — appearance is per-world state (#982)
        if (body.Id == GuardianCoreBodyId)
        {
            SendDuelNodeTo(session); // #2478: a duel running at the core shows its current node to whoever lands there
        }

        Send(session, new ServerMessage
        {
            Text = hyperjump
                ? Localize(session.Locale, "srv.travel.hyperjumped").Replace("{system}", systemName).Replace("{planet}", planetName)
                : Localize(session.Locale, "srv.travel.arrived").Replace("{planet}", planetName),
        });
        CheckpointSave($"landed on {planetName}"); // auto-save when landing on a body

        // Drop the old world from memory if this was the last player there (edits are already persisted).
        if (!string.IsNullOrEmpty(oldLoc) && oldLoc != body.Id && !OccupiedLocations().Contains(oldLoc))
        {
            _worlds.Unload(oldLoc);
        }
    }

    private void HandleTravelIntent(PlayerSession session, TravelIntent intent, bool quickTravel = true)
    {
        if (ShipFaultRefusesJump(session))
        {
            return; // #4155: no jump to another body while the drive is down
        }

        // Landed ship: turn map travel into an automatic space transit (#1614).
        var body = _galaxy?.FindBody(intent.DestinationBodyId);
        if (body is not null && !InSpace(session.State.PlayerId) && !session.Spectating)
        {
            var origin = _galaxy?.FindBody(session.CurrentLocationId);
            bool crossSystem = origin is null || origin.SystemId != body.SystemId;

            if (crossSystem && !session.State.LandedBodies.Contains(body.Id))
            {
                Reject(session, "travel", "@srv.travel.not_visited");
                return;
            }

            var held = session.Claim; // AllowNormalTravel claims the destination's pad up front
            if (!AllowNormalTravel(session, intent, quickTravel))
            {
                return;
            }

            BeginTransit(session, body.Id, crossSystem ? body.SystemId : null, intent.PadIndex,
                PadCellOf(intent.HasPadCell, intent.PadCellX, intent.PadCellY, intent.PadCellZ));
            if (!session.Transit.AutomaticTransit)
            {
                session.Claim = held; // the take-off was refused — the ship still stands at its old place
            }

            return; // the transit path handles the travel, so the caller must not continue to land on it
        }

        // Existing behavior for callers that are already in space / other contexts (and the reject of an unknown body).
        // A trip the pilot starts in flight replaces any transit still pending.
        ClearTransit(session);
        HandleTravel(session, intent, quickTravel);
    }

    /// <summary>#1614: starts an automatic transit from a parked ship. The ship takes off exactly like a helm launch
    /// (the players on the body see it rise), the client plays the take-off and reports it with
    /// <see cref="TransitLaunchDoneIntent"/>, and <see cref="AdvanceTransit"/> takes it from there: a warp into
    /// <paramref name="systemId"/> when the trip leaves the system, then the landing on <paramref name="destinationBodyId"/>
    /// — or free flight in the new system when there is no destination ("Hyperjump to this system").</summary>
    private void BeginTransit(PlayerSession session, string? destinationBodyId, string? systemId, int padIndex, Vector3i? basePad = null)
    {
        session.Transit.PendingTransitBodyId = destinationBodyId;
        session.Transit.PendingTransitSystemId = systemId;
        session.Transit.PendingTransitPadIndex = padIndex;
        session.Transit.PendingTransitBasePad = basePad;
        session.Transit.AutomaticTransit = true;
        session.Transit.TransitLaunchTimer = 0;

        // No warp flag here: the warp belongs between the take-off and the arrival, not over the take-off.
        EnterSpace(session.State.PlayerId, skipLaunch: false);
        if (!InSpace(session.State.PlayerId))
        {
            ClearTransit(session); // the launch was refused (not aboard, a ship that can't fly …) — its reject says why
        }
    }

    /// <summary>#1614: forgets any pending automatic transit of this player.</summary>
    private static void ClearTransit(PlayerSession session)
    {
        session.Transit.PendingTransitBodyId = null;
        session.Transit.PendingTransitSystemId = null;
        session.Transit.PendingTransitPadIndex = -1;
        session.Transit.PendingTransitBasePad = null;
        session.Transit.AutomaticTransit = false;
        session.Transit.TransitLaunchTimer = 0;
    }

    private void HandleTransitLaunchDone(PlayerSession session, TransitLaunchDoneIntent intent)
    {
        if (session.Transit.AutomaticTransit)
        {
            AdvanceTransit(session);
        }
    }

    /// <summary>#1614: moves an automatic transit on to its next stage — when the client reports the current stage
    /// as played, or when the server stops waiting for that (<see cref="TickTransits"/>). A trip into another star
    /// system first warps the flight there, anchored on the destination so the client's landing descent heads for
    /// it; the next stage lands like a manual landing. A pilot who is no longer in flight just drops the transit,
    /// so a stray signal can never move a player who already landed.</summary>
    private void AdvanceTransit(PlayerSession session)
    {
        string playerId = session.State.PlayerId;
        string? destinationBodyId = session.Transit.PendingTransitBodyId;
        string? systemId = session.Transit.PendingTransitSystemId;
        int padIndex = session.Transit.PendingTransitPadIndex;
        var basePad = session.Transit.PendingTransitBasePad; // #3069: a base pad picked for the trip
        session.Transit.TransitLaunchTimer = 0;

        if (!InSpace(playerId))
        {
            ClearTransit(session);
            return;
        }

        if (!string.IsNullOrEmpty(systemId))
        {
            var system = _galaxy?.Systems.FirstOrDefault(s => s.Id == systemId);
            if (system is null || system.Bodies.Count == 0)
            {
                ClearTransit(session);
                ResendSpaceState(session); // nowhere to jump to — hand the controls back
                return;
            }

            // The warp is the next stage; with no destination the trip ends with it, in free flight.
            session.Transit.PendingTransitSystemId = null;
            if (string.IsNullOrEmpty(destinationBodyId))
            {
                ClearTransit(session);
            }

            var anchor = (destinationBodyId is null ? null : _galaxy?.FindBody(destinationBodyId))
                ?? system.Bodies.FirstOrDefault(b => !string.IsNullOrEmpty(b.PlanetType))
                ?? system.Bodies[0];
            JumpFlightToSystem(session, system, anchor);
            if (!session.Transit.AutomaticTransit)
            {
                TellArrivedInFlight(session, system, anchor); // the trip ends here, in flight — the landing never says it
            }

            return;
        }

        ClearTransit(session);
        if (!string.IsNullOrEmpty(destinationBodyId))
        {
            // #2465: the trip was chosen on the map — its landing is a quick travel for the story steps, although the
            // ship flies it and sets down through the flight landing.
            _landingContextOverride = GameEventKeys.TravelQuick;
            try
            {
                LandOnBody(playerId, destinationBodyId, padIndex, basePad);
            }
            finally
            {
                _landingContextOverride = null;
            }

            if (InSpace(playerId))
            {
                ResendSpaceState(session); // the landing was refused (every pad taken …) — hand the controls back
            }
        }
    }

    /// <summary>#1614: the server side of a transit stage that the client never reported — the take-off or the warp
    /// lasts a few seconds, so after <see cref="ServerConfig.TransitLaunchTimeoutSeconds"/> the transit moves on by
    /// itself. Runs over every joined player: a pilot who warped into another system flies over a body whose world
    /// is not loaded, which the per-world tick never visits.</summary>
    private void TickTransits(double dt)
    {
        foreach (var session in _sessions.Values.Where(s => s.Joined && s.Transit.AutomaticTransit).ToList())
        {
            session.Transit.TransitLaunchTimer += dt;
            if (session.Transit.TransitLaunchTimer >= _config.TransitLaunchTimeoutSeconds)
            {
                AdvanceTransit(session);
            }
        }
    }

    /// <summary>Persistence key for a player's ACTIVE ship. Kept as the legacy single-ship key (#848): every
    /// save still mirrors the active ship here, so a save written by this build stays loadable by an older one
    /// and the pre-fleet write sites need no change. The other ships use <see cref="FleetShipSaveKey"/>.</summary>
    internal static string ShipSaveKey(string playerId) => "ship_" + playerId;

    /// <summary>Persistence key for one ship of a player's fleet (#848). The `ship` table is a generic
    /// key→JSON store, so per-ship rows need no schema change; <c>PlayerState.FleetShipIds</c> is the index.</summary>
    internal static string FleetShipSaveKey(string playerId, string shipId) => "ship_" + playerId + "#" + shipId;

    /// <summary>Per player: fleet ids whose ship row failed to load this session (#1275) — kept in the saved index.</summary>
    private readonly Dictionary<string, List<string>> _unloadableFleetIds = new();

    /// <summary>Sets up a freshly-joined player's ship: points the cursor at them, restores their whole fleet
    /// and the ship they were flying, and parks it on their (active) world. A player owns their own fleet
    /// (multiple ships via crafting/wreck-claim) with exactly one active ship.</summary>
    private void SetupPlayerShip(PlayerSession session)
    {
        SetActiveWorld(session.CurrentLocationId);
        SetCurrent(session);
        MarkArrivedOnBody(session, session.CurrentLocationId); // the home body is a quick-travel target from the start
        OnStarChartJoin(session); // #3997: a fresh view of this player's chart + the never-stuck check
        RestoreFleet(session);
        MigrateBaseSettlerMemory(session); // pre-#1262 saves: settler keyed by base NAME → duplicates per rename
        int restoredPad = session.AssignedPadIndex;
        RestoreLandingPad(session);
        RecomputeShipCombatStats();
        if (_config.PlaceStarterShip)
        {
            PlaceLandedShip(); // park this player's ship object on their world
            session.State.RespawnPoint = _healTank;
            LeaveMoltenPad(session, restoredPad);
        }

        PersistFleet(session);
    }

    /// <summary>Restores a joining player's fleet from the save (#848). Every owned ship is loaded from its own
    /// row and the active ship is the one they were last flying. A save from before per-ship persistence has no
    /// fleet index — it migrates through the legacy single-ship key, so an existing ship is never lost — and a
    /// brand-new player gets a starter ship.</summary>
    private void RestoreFleet(PlayerSession session)
    {
        var p = session.State;
        session.Ships.Clear();
        var unloaded = new List<string>();
        foreach (var id in p.FleetShipIds)
        {
            if (string.IsNullOrEmpty(id) || session.Ships.ContainsKey(id))
            {
                continue;
            }

            if (_repo.LoadShip(FleetShipSaveKey(p.PlayerId, id)) is { } stored)
            {
                ClampInventory(stored.Cargo, $"ship '{id}' (owner '{p.PlayerId}') cargo");
                session.Ships[id] = stored;
            }
            else
            {
                // A row that fails to load today (corrupt, or written by a newer build) stays in the fleet
                // index — SaveFleet used to rewrite the index from the loaded set, which made the loss
                // permanent and silently put the player back into ship one (#1275).
                unloaded.Add(id);
                _log.Warn($"Fleet ship '{id}' of '{p.PlayerId}' could not be loaded — kept in the fleet index, unavailable this session.");
            }
        }

        _unloadableFleetIds[p.PlayerId] = unloaded;

        if (session.Ships.Count == 0)
        {
            // Pre-#848 save (or a first join): the single persisted ship becomes the fleet's starter entry.
            var legacyShip = _repo.LoadShip(ShipSaveKey(p.PlayerId)) ?? CreateStarterShip();
            ClampInventory(legacyShip.Cargo, $"legacy starter ship (owner '{p.PlayerId}') cargo");
            session.Ships[ShipId] = legacyShip;
        }

        if (!session.Ships.ContainsKey(session.ActiveShipId))
        {
            if (unloaded.Contains(session.ActiveShipId))
            {
                // Say so instead of quietly handing over the starter — the player would otherwise think
                // their hauler was gone (#1275).
                Send(session, new ServerMessage { Text = Localize(session.Locale, "srv.fleet.ship_unavailable") });
            }

            session.ActiveShipId = session.Ships.Keys.First(); // a dropped/unknown active id falls back to ship one
        }
    }

    /// <summary>Revalidates the landing pad restored from the save (#848). Pads are communal and finite, so a
    /// persisted pad that is out of range for this body, or already held by another player standing on it, is
    /// released — the next <c>PlayerPad</c> call then hands out the first free one, as before this existed.</summary>
    private void RestoreLandingPad(PlayerSession session)
    {
        if (session.AssignedFreeSpot is { } spot && string.Equals(spot.BodyId, session.CurrentLocationId, System.StringComparison.Ordinal))
        {
            return; // #4795: a free spot is no pad to validate — placing the ship checks it again
        }

        if (session.AssignedBasePad is { } baseCell)
        {
            // #3069: a base pad held when the player left — kept while it still stands and nobody else holds it.
            if (BasePadAt(session.CurrentLocationId, baseCell) is null || BasePadHolderName(session.CurrentLocationId, baseCell, session.State.PlayerId) is not null)
            {
                session.HoldNoPad();
            }
            else
            {
                session.HoldBasePad(baseCell);
                return;
            }
        }

        int idx = session.AssignedPadIndex;
        if (idx < 0)
        {
            return;
        }

        if (_landingPads.Count == 0)
        {
            BuildLandingPads(); // the pad set is recomputed per world load; make sure it's there to validate against
        }

        if (idx >= _landingPads.Count || PadOccupiedByOther(session.CurrentLocationId, idx, session.State.PlayerId))
        {
            session.HoldNoPad();
            return;
        }

        // A save whose ship stands in a lava shaft (terrain generation 7 and older keep their pads): release the pad
        // when a better one is free, so PlaceLandedShip parks the ship there ("landed in the lava", 2026-09-15).
        if (_landingPads[idx].Molten)
        {
            int better = PreferredFreePadIndex(session.CurrentLocationId, _landingPads, session.State.PlayerId);
            if (better >= 0 && !_landingPads[better].Molten)
            {
                session.HoldNoPad();
            }
        }
    }

    /// <summary>After a ship moved off a lava pad on load: a player saved aboard, or standing over that pad's footprint,
    /// wakes aboard the re-parked ship instead of between walls of lava.</summary>
    private void LeaveMoltenPad(PlayerSession session, int previousPad)
    {
        if (previousPad < 0 || previousPad >= _landingPads.Count || session.AssignedPadIndex == previousPad || !_shipPlaced)
        {
            return;
        }

        var old = _landingPads[previousPad];
        if (!old.Molten || InSpace(session.State.PlayerId))
        {
            return;
        }

        var pos = session.State.Position;
        int margin = old.Radius + 4;
        bool overOldPad = System.Math.Abs(WorldConstants.WrapDeltaX((int)System.Math.Floor(pos.X) - old.CenterX, _world.Circumference)) <= margin
            && System.Math.Abs((int)System.Math.Floor(pos.Z) - old.CenterZ) <= margin;
        if (overOldPad || session.State.AboardShip)
        {
            session.State.Position = _healTank;
            session.State.AboardShip = true;
            _log.Info($"'{session.State.Name}': ship moved off lava pad {previousPad + 1} to pad {session.AssignedPadIndex + 1}.");
        }
    }

    /// <summary>Writes a player's whole fleet to the save (#848): every owned ship under its own key, the
    /// active one additionally under the legacy key, and the fleet index onto the player record. The caller
    /// persists the player state itself (or calls <see cref="PersistFleet"/>, which does both). #3503: an invisible admin's
    /// ship is written on the body it stood on when admin mode started, wherever the admin hovers.</summary>
    private void SaveFleet(PlayerSession session) => WithAdminEntryShipBody(session, () => SaveFleetRows(session));

    private void SaveFleetRows(PlayerSession session)
    {
        var p = session.State;
        // Ships whose rows failed to load this session stay in the index (#1275): never prune what we could not read.
        p.FleetShipIds = _unloadableFleetIds.TryGetValue(p.PlayerId, out var kept) && kept.Count > 0
            ? session.Ships.Keys.Concat(kept).Distinct().ToList()
            : session.Ships.Keys.ToList();
        foreach (var (id, ship) in session.Ships)
        {
            _repo.SaveShip(FleetShipSaveKey(p.PlayerId, id), ship);
        }

        if (session.Ships.TryGetValue(session.ActiveShipId, out var active))
        {
            _repo.SaveShip(ShipSaveKey(p.PlayerId), active); // legacy key: still the active ship
        }
    }

    /// <summary>Persists a fleet change (craft, wreck claim, ship switch) immediately, rather than leaving a
    /// bought-and-paid-for ship riding on the next autosave.</summary>
    private void PersistFleet(PlayerSession session)
    {
        SaveFleet(session);
        _repo.SavePlayer(session.State); // carries the fleet index + active ship id
    }

    private ShipState CreateStarterShip()
    {
        // Prefer the data-driven "starter" ship design; fall back to a built-in module list.
        if (_content.GetShip("starter") is { } def)
        {
            return BuildShipFromDefinition(def);
        }

        var ship = new ShipState { CurrentLocationId = _meta.DefaultPlanetType };
        foreach (var key in new[] { "cockpit", "reactor", "life_support", "workshop", "medbay", "quarters", "cargo_hold_basic", "ship_laser_basic", "tractor_beam" })
        {
            if (_content.GetShipModule(key) is not null)
            {
                ship.Modules.Add(key);
            }
        }

        ResizeCargo(ship);
        return ship;
    }

    /// <summary>Recomputes cargo capacity from built modules, preserving existing contents.</summary>
    private void ResizeCargo(ShipState ship)
    {
        int slots = 0;
        foreach (var moduleKey in ship.Modules)
        {
            if (_content.GetShipModule(moduleKey) is { } m && m.Stats.TryGetValue("cargo_slots", out var s))
            {
                slots += (int)s;
            }
        }

        slots = System.Math.Max(slots, 1);
        if (ship.Cargo.SlotCount == slots)
        {
            return;
        }

        var resized = new Inventory(slots);
        for (int i = 0; i < ship.Cargo.SlotCount; i++)
        {
            if (ship.Cargo.Slots[i] is { } stack && !stack.IsEmpty)
            {
                resized.Add(stack.Item, stack.Count, _content.MaxStackOf(stack.Item));
            }
        }

        ship.Cargo = resized;
    }

    /// <summary>Blocking loop; runs until <see cref="Stop"/> is called.</summary>
    public void Run()
    {
        _running = !_stopRequested; // a stop requested before the loop started (SIGINT during startup worldgen) skips straight to the drain+save below
        _runLoopActive = true;
        _stopped.Reset();
        double tickSeconds = 1.0 / System.Math.Max(1, _config.TickRate);
        // #1536: on Windows Thread.Sleep quantises to the system timer (15.6 ms by default), so a 66.7 ms
        // period slept as 62.5 / 78 ms — raise the resolution to 1 ms for the lifetime of the loop.
        using var timerResolution = HighResolutionTimerScope.Enter();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        double last = sw.Elapsed.TotalSeconds;

        try
        {
            while (_running)
            {
                double now = sw.Elapsed.TotalSeconds;
                double dt = now - last;
                last = now;

                // Backstop: the per-system Guards inside Tick contain the simulation, but anything OUTSIDE
                // them (transport.Poll, the world-loop scaffolding, an autosave path) must not be able to
                // crash the loop either — a crash here would drop every player AND skip the shutdown save
                // below. Contain it, log it (throttled) and keep the loop alive.
                try
                {
                    Tick(dt);
                }
                catch (Exception ex)
                {
                    RecordTickFault("Tick", ex);
                }

                double sleep = tickSeconds - (sw.Elapsed.TotalSeconds - now);
                if (sleep > 0)
                {
                    System.Threading.Thread.Sleep((int)(sleep * 1000));
                }
            }

            // Shutdown was requested (RequestStop): persist + close down HERE, on the tick thread, so the
            // save never races a concurrent Tick. This is the only place that touches _sessions/_repo at
            // shutdown when a run loop is active.
            Shutdown();
        }
        finally
        {
            _runLoopActive = false;
            _stopped.Set(); // wake any thread blocked in Stop()
        }
    }

    /// <summary>Signals the <see cref="Run"/> loop to stop after the current tick. Safe to call from any
    /// thread (e.g. a Ctrl-C handler) and at any time — even BEFORE <see cref="Run"/> starts (a stop during
    /// startup worldgen is latched and honored on loop entry). It does NOT save — the run loop drains +
    /// saves on the tick thread.</summary>
    public void RequestStop()
    {
        _stopRequested = true;
        _running = false;
    }

    public void Stop()
    {
        if (_runLoopActive)
        {
            // A run loop owns the tick thread: ask it to stop and let IT do the save (no cross-thread save
            // race). Block until it has drained, with a timeout so a wedged tick can't hang shutdown forever.
            RequestStop();
            _stopped.Wait(TimeSpan.FromSeconds(10));
            return;
        }

        // No run loop (tests / manual TickForTest drivers): save synchronously inline on the caller's thread.
        Shutdown();
    }

    /// <summary>Persists everything and closes the transport. Always runs on the thread that owns ticking
    /// (the run loop, or the test driver) so it never races a concurrent <see cref="Tick"/>.</summary>
    private void Shutdown()
    {
        EndIncidentsForShutdown(); // #4152: incidents are not saved — what one put into a world must not be saved either
        SaveAll();
        FinishBackups(); // #2223: a backup still being written gets a moment to complete (it reads; the flush below wants no reader)
        _repo.Flush();
        _bodyPrewarmSystem.Dispose(); // #4789: its background thread stops
        _chunkGenPool?.Dispose(); // #1817: release the worker threads
        _transport.Stop();
        _log.Info("Server stopped and world saved.");
    }

    // ---------------- Tick ----------------

    // --- The world pause --------------------------------------------------------------------------------
    // "Im Einzelspieler sollte das Spiel pausiert werden, wenn man in das Menü geht." The Esc dialog was
    // already titled "Pause" with a "Resume" button but nothing ever stopped (#612), and the client was not
    // told about the hold either (#908). Both only ever served a LONE player: a second joined player had the
    // request refused outright, so two friends taking a break both watched hunger drain behind their menus.
    //
    // #973 makes it a group decision instead. The intent lives on each session; the world holds once EVERY
    // joined player is asking for it, and runs again the moment one of them resumes. Nobody can freeze a
    // world for anybody else, because everybody has to agree — which is also why no rule switches this off.

    /// <summary>True while the world is held. DERIVED from the players' intents by
    /// <see cref="RecomputePause"/> — never assign it anywhere else. Only the simulation stops: the transport
    /// keeps being polled, or the unpause could never arrive.</summary>
    private bool _paused;

    /// <summary>Seconds the world has been held, in real time. A client that dies with its menu open must not
    /// leave the world frozen forever (it would also never save), so the hold expires.</summary>
    private double _pausedFor;

    /// <summary>What the last <see cref="PauseState"/> broadcast said. The pause dialog shows who is still
    /// missing, so the message has to go out whenever the tally moves — but only then, not every tick.</summary>
    private (bool Paused, int Holding, int Joined, string Waiting) _pauseBroadcast = (false, -1, -1, string.Empty);

    /// <summary>Longest a lone player may hold the world before it resumes on its own.</summary>
    private const double MaxPauseSeconds = 30 * 60;

    /// <summary>Longest a GROUP hold may last. Shorter than a solo hold on purpose: it suspends everyone
    /// else's evening too, and a hold nobody is left to end costs more the more players are waiting on it.</summary>
    private const double MaxGroupPauseSeconds = 10 * 60;

    /// <summary>True while the world is holding — for tests and the /status snapshot.</summary>
    public bool IsPaused => _paused;

    /// <summary>Drives the pause intent for tests (the client sends it when the Esc menu opens/closes, and
    /// repeats it as a keep-alive while the menu stays open). Stamps the heartbeat the way the wire path
    /// does — this stands in for a real payload, and a test client must not look silent for sending one.</summary>
    public void PauseForTest(PlayerSession session, bool paused)
    {
        session.Liveness.LastPayloadAt = _uptime;
        HandlePause(session, new PauseIntent { Paused = paused });
    }

    /// <summary>
    /// Records a player's pause intent. It is always accepted — what it means for the WORLD is decided by
    /// <see cref="RecomputePause"/>, which holds only when everybody agrees. (Before #973 a request was
    /// refused outright whenever a second player was joined.)
    /// </summary>
    private void HandlePause(PlayerSession session, PauseIntent intent)
    {
        session.Liveness.PausedSilentSeconds = 0; // hearing from this client at all is what the keep-alive is for

        if (!intent.Paused)
        {
            session.Liveness.PauseHoldExpired = false; // closing the menu ends the hold — and any lockout on it
        }
        else
        {
            // A repeat while this session already wants the hold is the client's keep-alive: behind an open
            // menu it is the only payload it sends, and the only proof that it is still alive (see
            // SweepSilentPausedSessions). Seeing one also tells us this client is new enough to send them.
            if (session.Liveness.WantsPause)
            {
                session.Liveness.SendsPauseKeepAlive = true;
            }

            if (session.Liveness.PauseHoldExpired)
            {
                // The hold already ran out under this open menu. The keep-alives still prove the client is
                // alive (stamped above), but they must not put the world straight back to sleep — that would
                // make the ceiling meaningless. Closing and reopening the menu asks again.
                return;
            }
        }

        session.Liveness.WantsPause = intent.Paused;
        RecomputePause();
    }

    /// <summary>
    /// Derives the hold from the players' intents and broadcasts it whenever the tally moves. The world holds
    /// while at least one player is joined and EVERY joined non-spectator wants it held.
    /// <para>
    /// Spectators are excluded exactly as in #908: an invisible admin observing a world is not someone whose
    /// game a pause could interrupt — counting them silently denied the actual players their pause, and would
    /// now block it forever (an observer never opens a pause menu). Everywhere else in the server draws the
    /// same line (see <c>GameServerObserver</c>).
    /// </para>
    /// </summary>
    private void RecomputePause()
    {
        int joined = 0;
        int holding = 0;
        foreach (var s in _sessions.Values)
        {
            if (!s.Joined || s.Spectating)
            {
                continue;
            }

            joined++;
            if (s.Liveness.WantsPause)
            {
                holding++;
            }
        }

        // Only worth naming names when somebody is actually waiting on somebody: this runs every tick, and
        // while everyone is simply playing (holding == 0) nobody has a pause dialog to read them in.
        List<string>? waitingFor = null;
        if (holding > 0 && holding < joined)
        {
            foreach (var s in _sessions.Values)
            {
                if (s.Joined && !s.Spectating && !s.Liveness.WantsPause)
                {
                    (waitingFor ??= new List<string>()).Add(s.State.Name);
                }
            }
        }

        // "Nobody joined" must not read as "everybody agrees": an empty world would hold forever, never save,
        // and on a hosted server never idle out.
        bool hold = joined > 0 && holding == joined;
        if (hold != _paused)
        {
            if (hold)
            {
                SaveAll(); // a held world is a natural, safe save point — and covers a client that never comes back
            }

            _paused = hold;
            _pausedFor = 0;
            foreach (var s in _sessions.Values)
            {
                s.Liveness.PausedSilentSeconds = 0; // the paused-silence clock only runs while the world stands still
            }

            _log.Info(hold
                ? $"World held — all {joined} player(s) are in the pause menu."
                : "World resumed.");
        }

        string waiting = waitingFor is null ? string.Empty : string.Join(", ", waitingFor);
        var tally = (_paused, holding, joined, waiting);
        if (tally != _pauseBroadcast)
        {
            _pauseBroadcast = tally;

            // Broadcast, not a reply to the asker: every client stops its OWN world clock from this message,
            // and the pause dialog shows the tally to everyone waiting in it.
            Broadcast(new PauseState
            {
                Paused = _paused,
                Allowed = true, // the intent is always recorded now; only the world's answer can be "not yet"
                HoldingPlayers = holding,
                JoinedPlayers = joined,
                WaitingFor = waiting,
            });
        }
    }

    /// <summary>Clears every player's pause intent when the hold expires on its own, and latches the menus
    /// that were holding it (see <see cref="PlayerSessionLiveness.PauseHoldExpired"/>) — otherwise the world would
    /// re-enter the hold on the very next recompute, with everybody still sitting in their menus.</summary>
    private void ClearPauseIntents()
    {
        foreach (var s in _sessions.Values)
        {
            s.Liveness.PauseHoldExpired |= s.Liveness.WantsPause;
            s.Liveness.WantsPause = false;
        }
    }

    /// <summary>Advances the hold and releases it when it must not continue: the last holder left, a client
    /// died behind its menu, or the hold outlived its ceiling. Returns true while the world is (still) held.
    /// <para>Also runs while the world is NOT held — the tally it broadcasts has to follow players joining and
    /// leaving, not just the pause itself.</para></summary>
    private bool HoldingPause(double deltaSeconds)
    {
        if (!_paused)
        {
            RecomputePause(); // a join/leave changes what the pause dialogs are waiting for
            return false;
        }

        _pausedFor += deltaSeconds;
        double ceiling = _pauseBroadcast.Holding > 1 ? MaxGroupPauseSeconds : MaxPauseSeconds;
        if (_pausedFor >= ceiling)
        {
            _log.Info($"Pause expired after {ceiling / 60:0} min — resuming the world.");
            ClearPauseIntents();
            RecomputePause();
            return false;
        }

        SweepSilentPausedSessions(deltaSeconds); // a client that died mid-pause must not hold the world hostage
        RecomputePause(); // a swept session takes its intent with it — with nobody left the hold ends here
        return _paused;
    }

    public void Tick(double deltaSeconds)
    {
        _tickSeconds = deltaSeconds; // #2665: entity snapshots of this tick are stamped at its end (SnapshotTime)
        BeginTickTiming(); // #1504: no-op unless ServerConfig.TickTimingLogSeconds > 0
        _transport.Poll();

        // A held world still pumps the network (the unpause has to get through) and still runs the moderation /
        // maintenance intake, but no simulation advances: no hunger, no creatures, no weather, no clock.
        if (HoldingPause(deltaSeconds))
        {
            // #2558: the one clock that does run — "Back to my ship"'s fight grace and fall reading age behind the menu.
            _heldSeconds += deltaSeconds;
            RunTickSteps(_heldSchedule, deltaSeconds); // the control plane + spectator streaming (GameServerTickSchedule.cs)
            EndTickTiming(deltaSeconds);
            return;
        }
        // The shared orbital clock advances once per server tick — not once per occupied world, which ran it twice
        // as fast with two worlds loaded (#2173: the biome weather offsets the maps mirror rotate on it).
        _systemTimeDays += deltaSeconds / SystemDaySeconds;
        _meta.SystemTimeDays = _systemTimeDays; // #3041: saved with the metadata, so a restart keeps the season
        RunTickSteps(_preWorldSchedule, deltaSeconds); // space instances + transits (GameServerTickSchedule.cs)

        // Tick each occupied world with the Active cursor set to it, so its environment/fauna/fluids/
        // weather/presence/chunk-streaming only touch that world's players. With a single occupied world
        // this runs once and is identical to the old flat tick. When no world is occupied we still tick the
        // active one (so its weather/fluids advance — and so headless tests with no players still simulate).
        var ticking = OccupiedLocations();
        // #1566: a pilot who hyperjumped in flight occupies a body whose world was never loaded (the jump
        // anchors the flight instance there without landing). Skipping it silently used to leave NOTHING
        // ticking — weather, day cycle, fluids and fauna froze for as long as he cruised the new system.
        ticking.RemoveAll(loc => !_worlds.IsLoaded(loc));
        if (ticking.Count == 0 && _worlds.Active != null)
        {
            ticking.Add(_worlds.Active.LocationId);
        }

        // #2173: the worlds whose TickWeather runs this tick — the ambient weather leaves exactly these alone.
        _weatherTicked.Clear();
        _weatherTicked.UnionWith(ticking);
        _storyTickedWorlds.Clear(); // #2477: their players get the story pass from TickShipAi, the others after the loop
        _storyTickedWorlds.UnionWith(ticking);

        // Decide once per tick whether this is a chunk-sweep tick (throttled), then run the eviction per active
        // world inside the loop so each world's anchors are its own players. See SweepFarChunks.
        _sinceChunkSweep += deltaSeconds;
        bool sweepDue = _sinceChunkSweep >= ChunkSweepIntervalSeconds;
        if (sweepDue)
        {
            _sinceChunkSweep = 0;
        }

        bool farTilesDue = FarTileRefreshDue(deltaSeconds); // #1821: re-send far-terrain tiles an edit changed

        foreach (var locId in ticking)
        {
            if (!SetActiveWorld(locId))
            {
                continue;
            }

            // Every simulation system of this world, each contained on its own (GameServerTickSchedule.cs).
            RunTickSteps(_perWorldSchedule, deltaSeconds, sweepDue, farTilesDue);
        }

        // The systems that run once per tick after the worlds (GameServerTickSchedule.cs), then autosave and backups.
        RunTickSteps(_postWorldSchedule, deltaSeconds);
        TickAutosave(deltaSeconds);
        Guard("Backups", TickBackups); // #2223: rotating backups, written off the tick thread

        EndTickTiming(deltaSeconds);
    }

    /// <summary>The autosave cadence. Called UNGUARDED from <see cref="Tick"/>: it guards <see cref="SaveAll"/> itself
    /// under the name "Autosave", so wrapping it in a second guard would double-count that tick-timing bucket.</summary>
    private void TickAutosave(double deltaSeconds)
    {
        _sinceAutoSave += deltaSeconds;
        if (_sinceAutoSave >= _config.AutoSaveIntervalMinutes * 60.0)
        {
            _sinceAutoSave = 0;
            if (Guard("Autosave", SaveAll))
            {
                _log.Info("Autosave complete.");
            }
        }
    }

    /// <summary>Advances the world's cumulative playtime — but only while at least one player is joined, so an
    /// idle dedicated server (or a headless test with no players) never inflates it. Whole elapsed seconds are
    /// committed to <see cref="WorldMetadata.CumulativePlaytimeSeconds"/>; the sub-second remainder carries over.
    /// The value is persisted by the next <see cref="SaveAll"/> (it rides along in the metadata blob).</summary>
    private void AccumulatePlaytime(double deltaSeconds)
    {
        bool anyJoined = false;
        foreach (var s in _sessions.Values)
        {
            if (s.Joined)
            {
                anyJoined = true;
                break;
            }
        }

        if (!anyJoined)
        {
            return;
        }

        _playtimeCarry += deltaSeconds;
        if (_playtimeCarry >= 1.0)
        {
            long whole = (long)_playtimeCarry;
            _meta.CumulativePlaytimeSeconds += whole;
            _playtimeCarry -= whole;
        }
    }

    /// <summary>Test helper kept explicit so tests can drive one authoritative server tick.</summary>
    public void TickForTest(double deltaSeconds) => Tick(deltaSeconds);

    /// <summary>Test seam (#1558): a client position report through the real handler (wrap rules included).</summary>
    public void MoveForTest(string playerId, float x, float y, float z)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleMove(session, new MoveIntent { X = x, Y = y, Z = z, Yaw = session.State.Yaw, Pitch = session.State.Pitch });
        }
    }

    /// <summary>Test entrypoint mirroring the AI damage ticks (creatures/bandits/machines/speeders): a direct
    /// <see cref="RespawnPlayer"/> call, deliberately WITHOUT serving the victim first — those ticks run with
    /// the ship cursor on whoever was served last, which is exactly the #1020 death-in-a-foreign-ship setup.</summary>
    public void KillPlayerForTest(PlayerSession session, string reason) => RespawnPlayer(session, reason);

    /// <summary>Saves everything durably NOW, outside the autosave cadence — the same guarded path the
    /// periodic autosave takes. The browser singleplayer host calls this when the tab loses focus
    /// (visibility change): a WebGL page gets no reliable shutdown callback, so waiting out the autosave
    /// interval would risk losing up to that many minutes on a tab close.</summary>
    public void SaveNow()
    {
        _sinceAutoSave = 0;
        if (Guard("SaveNow", SaveAll))
        {
            _repo.Flush(); // durable now — the browser host persists its snapshot blob on this signal
            _log.Info("On-demand save complete.");
        }
    }

    private void TickEnvironment(double dt)
    {
        TickFallen(); // #3765: who may start again, the light where somebody fell
        FlushBioRegister(force: false); // #2201: a changed species register is written a little later, once
        if (ReconcileSpeeders()) // materialise present owners' speeders / despawn departed owners' (hover vehicles)
        {
            BroadcastSpeeders();
        }

        foreach (var session in JoinedInActiveWorld())
        {
            SetCurrent(session); // per-player ship cursor: own heal-tank/aboard/stamp resolve correctly
            UpdateAboard(session);

            var p = session.State;

            // #2723: a guest who walks out of the docked friend's hull goes home to their own ship (after this loop — a
            // world change). The guest's own walkabout record belongs to their OWN parked ship, not to this hull.
            if (IsVisitingShip(p.PlayerId))
            {
                if (GuestSteppedOutOfHostHull(p.PlayerId, p.Position))
                {
                    QueueVisitWalkOut(p.PlayerId);
                    continue;
                }
            }
            // Walk out of the ship's hatch while it floats in space → step straight onto an EVA spacewalk
            // (rather than falling into the void around the interior). The door you already have IS the airlock.
            else if (InShipInterior(p.PlayerId) && SteppedOutOfShipHull(p.Position))
            {
                StartEvaFromShip(p.PlayerId);
                continue; // transitioned out of this world — skip the rest of the on-foot tick for this player
            }

            // Built/climbed a tower above the atmosphere → float in space on foot (item 10).
            UpdateAboveAtmosphere(session);
            TickReentryFallGrace(session, dt); // #2276: the way back below the line ends at the first landing

            DecayTeleportCooldown(p.PlayerId, dt);
            DecayBeamCooldown(p.PlayerId, dt);
            TickStealth(session, dt);
            TickJetpack(session, dt);
            // A deferred respawn choice is pending (issue #462): the player lies at the death spot at 0 HP.
            // No drains, no regen, no re-death — just enforce the timeout fallback to the ship.
            if (session.Respawn.RespawnChoiceDeadline > 0)
            {
                if (_uptime >= session.Respawn.RespawnChoiceDeadline)
                {
                    session.Respawn.RespawnChoiceDeadline = 0;
                    CompleteRespawn(session, session.Respawn.PendingRespawnReason, session.Respawn.PendingRespawnSalvaged,
                        session.Respawn.PendingRespawnSameWorld, useCustomSpawn: false);
                }

                continue;
            }

            TickLampSight(session); // #3339: a lit night-sight lamp keeps the night sight running (GameServerRessaw.cs)
            TickBioEffects(session, dt); // #2202: count the status effects down, heal and recharge

            float maxOxygen = MaxOxygen(p);
            if (p.GodMode)
            {
                p.Health = 100f;
                p.Oxygen = maxOxygen;
                p.Hunger = 100f;
                continue; // invulnerable: no drain, no death
            }

            if (session.OtherSide)
            {
                HoldVitalsOverThere(session, dt); // #3904: no hunger, no air, no cold and no harm on the other side
                continue;
            }

            // On an EVA spacewalk there is no atmosphere and no ship/station life support: always drain,
            // regardless of the body you launched from being breathable. InEva overrides everything below.
            // Standing physically inside the landed ship's cabin counts as life support too — a sealed cabin
            // gives air even on an airless planet, so you never suffocate inside your own ship (B41b).
            bool insideShip = !p.InEva && ShipInteriorContains(p.Position);
            // A founded base's zone is a life-support field (issue #782): the Grundstein projects air over
            // its whole protection cube — the same hand-wave station interiors already use. Any base counts,
            // not just your own: visitors breathe too, the protection rules still keep them from editing.
            // Beyond the cube, every enclosed room of the base breathes too (#794, #2651): walls of airtight
            // full-cube blocks, any door in the doorways — every door holds air and is a bulkhead (#2653).
            var playerCell = new Vector3i(
                (int)System.Math.Floor(p.Position.X), (int)System.Math.Floor(p.Position.Y), (int)System.Math.Floor(p.Position.Z));
            bool atBase = !p.InEva && (InAnyBaseZone(playerCell) || InSealedBaseRoom(playerCell));
            // A boarded station breathes too — but a PLAYER-BUILT one only inside a sealed pocket of its hull
            // (#1473): a hole means helmet on until it is patched (a force-field block plugs it).
            bool stationAir = !p.InEva && StationLifeSupport(p, playerCell);
            // #2070: an intact factory hall still breathes — under its roof the old industrial life support holds, on every
            // world (Toxica-Maxima's plants are the shelters its corrosive air and acid storms leave you).
            bool factoryAir = !p.InEva && InFactoryAir(p.Position);
            bool cityAir = !p.InEva && InSkyCityAir(p.Position); // #2112: a sky city's breathable pocket
            // Oxygen switched off by the mode (Sandbox, #2712) holds everywhere — on a spacewalk too: it used to sit inside
            // the EVA guard, so a Sandbox spacewalk drained the tank and suffocated the player.
            bool lifeSupport = (!p.InEva && (p.AboardShip || insideShip || atBase || stationAir || factoryAir || cityAir))
                || !Rules.OxygenEnabledFor(p.ModeOverride);
            // Which source keeps this player breathing — sent to the client so the HUD can name it
            // (0 none, 1 ship cabin/aboard, 2 station, 3 base zone or sealed room, 4 factory hall, 5 sky city; 6, the DISTRU
            // suit's filter, is set below — GameServerDistruSuit.cs). Base ranks
            // after the ship and the station so the label only claims the base when nothing closer already covers you.
            // A spacewalk names none: the suit keeps the bond to the ship (AboardShip), not its cabin air.
            p.LifeSupportSource = (byte)(!lifeSupport || p.InEva ? 0
                : p.AboardShip || insideShip ? 1
                : stationAir ? 2
                : atBase ? 3
                : factoryAir ? 4
                : cityAir ? 5 : 0);
            // #2542/#2654: walking out of base air into a room that leaks names the opening.
            TrackBaseAirPresence(session, playerCell, atBase,
                otherLifeSupport: p.AboardShip || insideShip || stationAir || factoryAir || cityAir);
            // Submerged underwater the suit runs on its own air, even on a breathable world — diving spends
            // the oxygen tank just like a toxic/airless atmosphere does (the extractor can't pull from water).
            // Life support overrides this (ship cabin, station, base zone): an underwater base is a dome.
            bool submerged = !lifeSupport && !p.InEva && HeadUnderwater(p);
            // First swim: VEGA names the keys that swim up and dive, and the tank that counts down under water (#1455).
            // #3924: from the moment the body swims (the chest in the water), not only once the head goes under — a
            // swimmer floating with the head above the water never heard which key dives.
            if (submerged || (!lifeSupport && !p.InEva && ChestInWater(p)))
            {
                ShipAiHintOnce(session, "swim");
            }
            // Above the atmosphere (built a tower up into space) the air runs out too, even on a breathable
            // world — the suit tank drains until the player descends back below the line. Life support wins
            // over the altitude line as well, so a base founded on a peak above it still breathes.
            // #2120: the ship interior's void world "breathes" only so the cabin needs no special case — out in space
            // there is no air: an extension that is not sealed is outside the ship's air, helmet on.
            bool worldAir = AtmosphereBreathable && !InShipInterior(p.PlayerId);
            bool suitAir = !lifeSupport && DistruSuitFilters(p, submerged); // #4446: the full DISTRU suit filters toxic air

            // #2432: Creative/Sandbox — the suit battery is bottomless, like oxygen and hunger are off. Topping it up
            // every tick, wherever the player is (instead of guarding each of the seven drains), keeps the bar full,
            // makes every "no energy" refusal unreachable and lets the jetpack and the cloak run as long as they like.
            if (!Rules.SuitEnergyDrainsFor(p.ModeOverride))
            {
                p.SuitEnergy = MaxSuitEnergy(p);
            }

            if (!submerged && (lifeSupport || (!p.AboveAtmosphere && !p.InEva && worldAir && !InSpsLab(p.Position)))) // 2026-09: a lab module holds no air
            {
                // Aboard the ship (life support), boarded on a station (its life support), oxygen disabled
                // by rules, or a breathable atmosphere: regenerate, no drain (up to the tank capacity).
                // Health regen never revives a dead player (0 HP) — that would outrun the death check
                // below and quietly skip the respawn on breathable worlds.
                p.Oxygen = System.Math.Min(maxOxygen, p.Oxygen + (float)(dt * 25));
                if (p.Health > 0f && session.Hazards.ToxicWaterSeconds <= ToxicWaterGraceSeconds && p.Exposure < 1f && !RessawStinging(session) // 2026-09: toxic water, a full exposure meter and (#3335) Ressaw stop the regen
                    && !HealingPausedByHit(p)) // #3794: and it waits a few seconds after a hit
                {
                    // #2202: a "tired" side effect takes natural healing away for as long as it lasts.
                    p.Health = System.Math.Min(100f, p.Health + (float)(dt * 2) * Shared.Bio.PlayerEffects.NaturalHealingFactor(p.Effects));
                }

                // Aboard the ship the suit recharges (powers the jetpack / stealth / suit tools); outside it
                // only refills at a heal-tank. Don't recharge while actively spending it.
                if (p.AboardShip && !p.Stealthed && !p.Jetpacking)
                {
                    p.SuitEnergy = System.Math.Min(MaxSuitEnergy(p), p.SuitEnergy + (float)(dt * 20)); // #2297: up to the worn battery
                }
            }
            else if (suitAir)
            {
                BreatheThroughDistruFilter(session, maxOxygen, dt); // #4446: the tank refills as under breathable air
            }
            else if (!(submerged && BreathesInRessaw(p))) // #3337: in Ressaw the full diving suit holds the tank
            {
                // Outside without breathable air (toxic / airless) or submerged underwater: drain the tank.
                float drain = (float)(dt * Rules.OxygenDrainPerSecond) * BodyUpgrades.OxygenDrainFactor(p.Effects, BodyOf(p)); // #2202, #4533: the hyper lung
                if (!submerged && !p.InEva && !p.AboveAtmosphere && _oxygenExtractability > 0 && Wears(p, "oxygen_extractor"))
                {
                    // The suit extracts some oxygen from a toxic atmosphere — reduces (never refills)
                    // the drain, scaled by how breathable-ish this world is. Airless worlds (0) don't help.
                    drain *= 1f - OxygenExtractorEffectiveness * (float)_oxygenExtractability;
                }

                p.Oxygen = System.Math.Max(0f, p.Oxygen - drain);
                if (p.Oxygen <= 0f)
                {
                    DamagePlayer(p, (float)(dt * 5));
                }
            }

            session.Hazards.HazardDeathReason = null; // set below by a hazard with its own death line (2026-09)

            // Lava burns (reduced by armor). Every hit below goes through DamagePlayer — nothing hurts in Sandbox (#2712).
            if (InLava(p.Position))
            {
                DamagePlayer(p, (float)(dt * 15), mitigated: true);
            }

            // The gas sea (#2112, the gas giant): there is no bottom and nothing to breathe — armour is no help. Faster than
            // lava, so a fall from an island ends in seconds, not in a long sink — the dense gas under it faster still (#2134).
            float gasDps = GasContactDpsAt(p.Position);
            if (gasDps > 0f)
            {
                DamagePlayer(p, (float)(dt * gasDps));
                session.Hazards.HazardDeathReason = "@srv.death.gas";
            }

            // Standing in fire burns too (item 30) — a little less than lava.
            if (InFire(p.Position))
            {
                DamagePlayer(p, (float)(dt * 10), mitigated: true);
            }

            // Corrosive air (#2026, the toxic worlds that rolled it): outdoors the air itself slowly burns. Before the
            // water, so a player in toxic water on such a world dies of the water (the faster of the two).
            TickCorrosiveAir(session, dt, sheltered: lifeSupport || submerged || suitAir); // #4446: the full DISTRU suit too

            // Toxic water (2026-09, Titas): after a short grace the water itself burns — standing on its ice is safe.
            TickToxicWater(session, dt);
            TickRessaw(session, dt); // #3335/#3432: Ressaw stings from the first touch; the full diving suit keeps it out (GameServerRessaw.cs)

            // Extreme heat / cold / vacuum stress the suit (#666): climate control drains suit energy
            // first (insulation gear slows it), an empty suit means slow exposure damage.
            TickTemperature(session, dt);

            // Hunger (survival): aboard the ship, boarded on a station (both have life support), or when
            // disabled, sate; otherwise drain and, once empty, starve (health loss until the player eats).
            if (p.AboardShip || InStation(p.PlayerId) || !Rules.HungerEnabledFor(p.ModeOverride))
            {
                p.Hunger = System.Math.Min(100f, p.Hunger + (float)(dt * 10));
            }
            else
            {
                p.Hunger = System.Math.Max(0f, p.Hunger - (float)(dt * Rules.HungerDrainPerSecond) * Shared.Bio.PlayerEffects.HungerDrainFactor(p.Effects)); // #2202
                if (p.Hunger <= EmergencyRationThreshold)
                {
                    TryAutoEatRation(session); // suit auto-feeds a stored ration before starvation
                }

                if (p.Hunger <= 0f)
                {
                    DamagePlayer(p, (float)(dt * 3));
                }
            }

            if (p.Health <= 0f)
            {
                RespawnPlayer(session, session.Hazards.HazardDeathReason ?? "@srv.death.critical");
                continue;
            }

            // Periodic vitals sync: oxygen/hunger/energy/health drain + regen every tick SERVER-side, but
            // PlayerStateUpdate used to go out only on discrete events — the HUD bars froze in between.
            // Push the state twice a second whenever a vital has visibly moved since the last send.
            session.Sync.VitalsSyncTimer += dt;
            if (session.Sync.VitalsSyncTimer >= 0.5)
            {
                session.Sync.VitalsSyncTimer = 0;
                bool changed = System.Math.Abs(p.Health - session.Sync.LastSentHealth) > 0.4f
                    || System.Math.Abs(p.Oxygen - session.Sync.LastSentOxygen) > 0.4f
                    || System.Math.Abs(p.SuitEnergy - session.Sync.LastSentEnergy) > 0.4f
                    || System.Math.Abs(p.Hunger - session.Sync.LastSentHunger) > 0.4f
                    || System.Math.Abs(p.Exposure - session.Hazards.LastSentExposure) > 0.004f;
                if (changed)
                {
                    session.Hazards.LastSentExposure = p.Exposure;
                    session.Sync.LastSentHealth = p.Health;
                    session.Sync.LastSentOxygen = p.Oxygen;
                    session.Sync.LastSentEnergy = p.SuitEnergy;
                    session.Sync.LastSentHunger = p.Hunger;
                    SendPlayerState(session);
                }
            }
        }
    }

    /// <summary>Blocks of overlap below the atmosphere line before the in-space state drops, so a player
    /// hovering right at the boundary doesn't flicker in and out of zero-g.</summary>
    private const float AtmosphereHysteresis = 4f;

    /// <summary>Flips <see cref="Shared.State.PlayerState.AboveAtmosphere"/> when an on-foot player crosses
    /// the planet's atmosphere line (item 10), broadcasting the change. Only an on-foot player on a real
    /// planet qualifies (not aboard / EVA / ship interior; only worlds with an atmosphere line). A boarder who
    /// leaves a player-built station's gravity volume (#1485) floats the same way — see
    /// <see cref="OutsideStationGravity"/>.
    /// <para>#2276: natural summits may rise above the line too (a "peak at the edge of space"), so the planet case is
    /// made readable and survivable: the first float explains the controls once (VEGA), and sinking back below the
    /// line arms a fall grace until the first landing (<see cref="TickReentryFallGrace"/>).</para></summary>
    private void UpdateAboveAtmosphere(PlayerSession session)
    {
        var p = session.State;
        bool above;
        bool planetLine = false; // the flip below is a planet's atmosphere line, not a station's gravity box or a boarding
        if (InStation(p.PlayerId))
        {
            above = OutsideStationGravity(session);
        }
        else
        {
            bool eligible = _atmosphereHeight > 0
                && !p.AboardShip && !p.InEva
                && !InShipInterior(p.PlayerId);
            planetLine = eligible;

            // Hysteresis: cross up at the line, drop only once a few blocks back below it.
            above = eligible && (p.AboveAtmosphere
                ? p.Position.Y > _atmosphereHeight - AtmosphereHysteresis
                : p.Position.Y > _atmosphereHeight);
        }

        if (above != p.AboveAtmosphere)
        {
            p.AboveAtmosphere = above;
            if (planetLine)
            {
                if (above)
                {
                    RaiseGameEvent(session, GameEventKeys.PlayerZeroG); // #2479: the pilot course's react step — before the hint it absorbs
                    ShipAiHintOnce(session, "zero_g"); // first float above a planet: how to get back down (#2276)
                }
                else
                {
                    session.ReentryFallGrace = true; // full gravity is back — the suit brakes the fall (#2276)
                    session.ReentryGroundedSeconds = 0;
                }
            }

            SendPlayerState(session);
        }
    }

    /// <summary>Seconds on the ground after a re-entry before the fall grace ends (#2276) — long enough for the landing's
    /// own fall report to arrive (it travels with the first grounded position), short enough that the next real fall
    /// counts again.</summary>
    private const double ReentryGraceSettleSeconds = 1.0;

    /// <summary>#2276: keeps the re-entry fall grace until the first landing. Ends once the feet rest on ground (or in a
    /// liquid, which breaks every fall anyway) for <see cref="ReentryGraceSettleSeconds"/>, and at once when the player
    /// boards, goes on an EVA, floats above the line again or leaves for a station/ship interior.</summary>
    private void TickReentryFallGrace(PlayerSession session, double dt)
    {
        if (!session.ReentryFallGrace)
        {
            return;
        }

        var p = session.State;
        if (p.AboardShip || p.InEva || p.AboveAtmosphere || InStation(p.PlayerId) || InShipInterior(p.PlayerId))
        {
            session.ReentryFallGrace = false;
            return;
        }

        if (!StandingOnGround(p.Position))
        {
            session.ReentryGroundedSeconds = 0;
            return;
        }

        session.ReentryGroundedSeconds += dt;
        if (session.ReentryGroundedSeconds >= ReentryGraceSettleSeconds)
        {
            session.ReentryFallGrace = false;
        }
    }

    /// <summary>True when the cell right under the feet holds a block, or the feet stand in a liquid — the server's
    /// coarse "has landed" read for the re-entry grace (#2276). The client owns on-foot movement; this only needs to
    /// tell a player standing somewhere from one still falling through open air.</summary>
    private bool StandingOnGround(Vector3f feet)
    {
        int x = (int)System.Math.Floor(feet.X), z = (int)System.Math.Floor(feet.Z);
        if (!_world.GetBlock(new Vector3i(x, (int)System.Math.Floor(feet.Y - 0.2f), z)).IsAir)
        {
            return true;
        }

        return IsLiquid(_world.GetBlock(new Vector3i(x, (int)System.Math.Floor(feet.Y + 0.1f), z)));
    }

    /// <summary>True when the player's head is under water — diving spends the suit's oxygen tank. A plant, ladder or
    /// building form the water surrounds counts as water too (#1902: a kelp stalk used to be a breathable air shaft).
    /// #3923: the client's float keeps this point (+1.5) 0.2 m above the surface (<c>SwimRules.FloatDepth</c>).</summary>
    private bool HeadUnderwater(Shared.State.PlayerState p) => WetAt(p, 1.5f);

    /// <summary>#3924: true when the player's chest is in the water — where the client swims (it samples the same +1.1).</summary>
    private bool ChestInWater(Shared.State.PlayerState p) => WetAt(p, 1.1f);

    /// <summary>Whether the cell <paramref name="height"/> metres above the player's feet is water or another liquid, or a
    /// plant, ladder or form the water surrounds (<see cref="WetCell"/>).</summary>
    private bool WetAt(Shared.State.PlayerState p, float height)
    {
        if (_waterId == 0)
        {
            return false;
        }

        int hx = (int)System.Math.Floor(p.Position.X), hy = (int)System.Math.Floor(p.Position.Y + height), hz = (int)System.Math.Floor(p.Position.Z);
        if (IsLiquid(_world.GetBlock(new BlocksBeyondTheStars.Shared.Geometry.Vector3i(hx, hy, hz))))
        {
            return true; // #2106: a head in oil breathes as little as a head in water
        }

        return WetCells.IsWet(hx, hy, hz);
    }

    /// <summary>Seconds in a toxic type's water before it starts to hurt (2026-09, Titas).</summary>
    private const double ToxicWaterGraceSeconds = 3.0;

    /// <summary>The water of a type with <see cref="Shared.Definitions.PlanetType.WaterDamagePerSecond"/> hurts anyone in it
    /// (feet or head in a water cell) after <see cref="ToxicWaterGraceSeconds"/>; a speeder or the ice on top keeps you dry.
    /// #2027: only on a world whose water IS toxic (a toxic world rolls it; Titas always). #2028: like every environmental
    /// hazard it is off in Creative mode and at hazard tier Off, and it scales with the tier.</summary>
    private void TickToxicWater(PlayerSession session, double dt)
    {
        var p = session.State;
        double dps = (_world.Planet?.WaterDamagePerSecond ?? 0.0) * Rules.HazardSeverityFactor;
        bool wet = dps > 0.0 && _waterId != 0 && !p.InEva && p.InSpeeder.Length == 0 && !p.AboardShip
            && _generator.TerrainGeneration >= Shared.World.WorldDescription.ExtremePlanetsGeneration
            && Rules.TemperatureHazardsEnabledFor(p.ModeOverride) && ActiveTraits.ToxicWater
            && (FeetInWater(p) || HeadUnderwater(p));
        if (!wet)
        {
            session.Hazards.ToxicWaterSeconds = 0;
            return;
        }

        session.Hazards.ToxicWaterSeconds += dt;
        ShipAiHintOnce(session, "toxic_water");
        if (session.Hazards.ToxicWaterSeconds > ToxicWaterGraceSeconds)
        {
            DamagePlayer(p, (float)(dt * dps) * BodyUpgrades.ToxinPass(BodyOf(p))); // #4533: the toxin filter
            session.Hazards.HazardDeathReason = "@srv.death.toxic_water";
        }
    }

    /// <summary>True when the player's feet stand in a water cell (2026-09: the toxic-water check — wading counts).</summary>
    private bool FeetInWater(Shared.State.PlayerState p)
        => WetCells.IsWet((int)System.Math.Floor(p.Position.X), (int)System.Math.Floor(p.Position.Y + 0.2f), (int)System.Math.Floor(p.Position.Z));

    /// <summary>Test seam (2026-09): the toxic-water clock.</summary>
    public double ToxicWaterSecondsForTest(string playerId) => FindSessionByPlayerId(playerId)?.Hazards.ToxicWaterSeconds ?? 0;

    /// <summary>Hunger level at or below which the suit auto-consumes a stored emergency ration.</summary>
    private const float EmergencyRationThreshold = 15f;

    /// <summary>Base fraction of oxygen drain the suit extractor can offset (× the planet's extractability).</summary>
    private const float OxygenExtractorEffectiveness = 0.6f;

    /// <summary>
    /// Auto-feed when hungry: the suit's ration dispenser dispenses stored food first; failing that
    /// a loose emergency ration in the inventory is eaten. Applies the food's hunger restore.
    /// </summary>
    private void TryAutoEatRation(PlayerSession session)
    {
        var p = session.State;

        // 1) The ration dispenser — eat the first stored food (any consumable that sates hunger). #2216: never a
        //    preparation (a bar that an older build let in): the suit would hand out its hunger and lose its effect.
        //    #2633: never food that hurts (spoiled food, contaminated meat an older build let in) — the suit would feed it
        //    without the harm.
        for (int i = 0; i < p.RationStore.SlotCount; i++)
        {
            if (p.RationStore.Slots[i] is { } stack && !stack.IsEmpty && !IsPreparation(stack.Item)
                && _content.GetItem(stack.Item) is { Category: ItemCategory.Consumable } food && food.ConsumeHunger > 0f
                && food.ConsumeHealth >= 0f)
            {
                string fed = stack.Item;
                p.RationStore.Remove(fed, 1);
                p.Hunger = System.Math.Min(100f, p.Hunger + food.ConsumeHunger);
                SendInventory(session);
                if (StartConsumeEffect(session, food)) // #4188: a drink the suit hands out warms or cools like one drunk by hand
                {
                    SendPlayerState(session);
                }

                RaiseGameEvent(session, GameEventKeys.SuitAutoFeed, fed); // #2469: the tutorial's ration-dispenser reaction
                return;
            }
        }

        // 2) Fallback: a loose emergency ration carried in the inventory.
        if (p.Inventory.Has("emergency_ration", 1))
        {
            p.Inventory.Remove("emergency_ration", 1);
            float restore = _content.GetItem("emergency_ration")?.ConsumeHunger ?? 40f;
            p.Hunger = System.Math.Min(100f, p.Hunger + restore);
            SendInventory(session);
            RaiseGameEvent(session, GameEventKeys.SuitAutoFeed, "emergency_ration"); // #2469
        }
    }

    /// <summary>Whether an item is a bio lab preparation — a real one or a blank (#2216). A preparation is not plain
    /// food, whatever it feeds (a bar sates hunger too): its effect is only ever started by taking it deliberately,
    /// so the ration dispenser neither stores nor dispenses one.</summary>
    private static bool IsPreparation(string itemKey)
        => Shared.Bio.BioItems.FormOf(ItemKey.Base(itemKey)) is not null;

    /// <summary>Loads food from the player's inventory into the suit ration dispenser (food only, up to capacity).</summary>
    public void LoadRation(string playerId, string itemKey, int count)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return;
        }

        var def = _content.GetItem(itemKey);
        if (def is not { Category: ItemCategory.Consumable } || def.ConsumeHunger <= 0f || IsPreparation(itemKey))
        {
            Reject(session, "ration", "@srv.ration.food_only");
            return;
        }

        if (def.ConsumeHealth < 0f)
        {
            Reject(session, "ration", "@srv.ration.harmful"); // #2633: spoiled or contaminated food is eaten by hand, if at all
            return;
        }

        var p = session.State;
        int want = System.Math.Min(System.Math.Max(1, count), p.Inventory.CountOf(itemKey));
        if (want <= 0)
        {
            Reject(session, "ration", "@srv.ration.no_food");
            return;
        }

        int leftover = p.RationStore.Add(itemKey, want, def.MaxStack); // capped by the dispenser's slots
        int stored = want - leftover;
        if (stored > 0)
        {
            p.Inventory.Remove(itemKey, stored);
            SendInventory(session);
        }
        else
        {
            Reject(session, "ration", "@srv.ration.full");
        }
    }

    private void HandleLoadRation(PlayerSession session, LoadRationIntent intent)
        => LoadRation(session.State.PlayerId, intent.ItemKey, intent.Count);

    /// <summary>
    /// Returns the player to the heal-tank in their ship's Medbay and restores vitals. Per
    /// the active rules, non-tool items may be left behind in a salvage capsule at the
    /// death site (`anf_admin_blueprinf.md` §2–3).
    /// </summary>
    private void RespawnPlayer(PlayerSession session, string reason)
    {
        // #3188: a body that is still choosing where to wake up has died already. A creature, machine or robber left beside it
        // used to run this again every tick — a fresh death flash and sound, a reset choice deadline, a save and a log line
        // each time, and a "no salvage capsule" note after the choice although one lies at the death spot.
        if (session.Respawn.ChoicePending || session.Respawn.Fallen) // #3765: or is already watching
        {
            return;
        }

        OtherSideBeforeMove(session); // #3904: a forced respawn brings a player back from over there first

        // Deaths dealt by AI ticks (creatures, guardians, bandits, speeder crashes) arrive here with the
        // ship cursor still on whoever the server served last — everything downstream (_ship/_shipPlaced/
        // _healTank) would resolve to THAT player's ship, respawning the victim inside someone else's hull
        // (#1020, same class as #997). Pin the cursor to the dying player before any of it is read.
        SetCurrent(session);
        // #2723: a death ends a docking visit on both sides — a dying guest's visit is forgotten (the respawn moves them),
        // a dying host's guest goes home before the respawn takes the ship away.
        EndShipVisitsOf(session);
        EndCreatureDuelOf(session.State.PlayerId, DuelEnd.Lost); // #3365: a duel with a Soundi ends — try again any time
        if (!session.Respawn.SparedByPvp)
        {
            AdminEventDeath(session, reason); // #3506: the admin view logs the death and its cause (a PvP defeat logs itself)
        }

        var p = session.State;
        bool dropSalvage = !Rules.KeepInventoryOnDeath && !session.Respawn.SparedByPvp && // #2972: a PvP defeat costs nothing
                           Rules.DeathPenalty is DeathPenalty.Normal or DeathPenalty.Hard or DeathPenalty.Revive;

        bool salvaged = false;
        if (dropSalvage)
        {
            var capsule = new StoredContainer
            {
                Id = "salvage_" + Guid.NewGuid().ToString("N"),
                Planet = _world.LocationId,
                Kind = "salvage_capsule",
                Position = p.Position.ToBlock(),
            };

            for (int i = 0; i < p.Inventory.SlotCount; i++)
            {
                if (p.Inventory.Slots[i] is { } stack && !stack.IsEmpty)
                {
                    var def = _content.GetItem(stack.Item);
                    if (def is { Category: ItemCategory.Tool })
                    {
                        continue; // tools are never lost
                    }

                    capsule.Items.Add(stack.Clone());
                    p.Inventory.SetSlot(i, null);
                }
            }

            if (capsule.Items.Count > 0)
            {
                AddContainer(capsule); // persists + tracks + broadcasts (now lootable)
                salvaged = true;
            }
        }

        // Capture where the player died BEFORE resetting state — it decides whether a full world transition
        // is needed (you died away from the ship's world) or just a snap to the heal-tank.
        bool wasInFlightView = InSpace(p.PlayerId);
        bool wasInShipInterior = _inShipInterior.ContainsKey(p.PlayerId);

        // On foot on a planet your ship is already there (you land with it) — a plain heal-tank snap. You only
        // need a world transition if you died away from your ship's world: in the flight view, on a spacewalk,
        // inside the ship, or boarded on a station.
        bool sameWorld = !wasInFlightView && !wasInShipInterior && !InStation(p.PlayerId);

        // Respawn choice (issue #462): with a home spawn set (heal tank in a base/station, issue #461) the
        // relocation is DEFERRED — the death screen offers ship vs home and answers with RespawnChoiceIntent.
        // Until then the player lies at the death spot at 0 HP: the environment tick skips pending players
        // (no drains, no re-death) and enforces the timeout fallback to the ship.
        if (FallInsteadOfRespawn(session, reason, salvaged, sameWorld))
        {
            return; // #3765: a Hard Survival world — the player watches until revived (GameServerFallen.cs)
        }

        if (!string.IsNullOrEmpty(p.CustomSpawnBodyId))
        {
            p.Health = 0f;
            session.Respawn.RespawnChoiceDeadline = _uptime + RespawnChoiceTimeout;
            session.Respawn.PendingRespawnSalvaged = salvaged;
            session.Respawn.PendingRespawnSameWorld = sameWorld;
            session.Respawn.PendingRespawnReason = reason;
            Send(session, new RespawnOptions
            {
                Reason = reason,
                SalvageCapsuleDropped = salvaged,
                CustomLabel = PlaceNameFor(session, p.CustomSpawnLabel),
            });
            SendInventory(session); // the salvage capsule already emptied the pockets — reflect it under the modal
            _repo.SavePlayer(p);    // a disconnect mid-choice re-offers the choice on the next join (health 0)
            _log.Info($"Player '{p.Name}' died — respawn choice offered (home '{p.CustomSpawnLabel}').");
            return;
        }

        CompleteRespawn(session, reason, salvaged, sameWorld, useCustomSpawn: false);
    }

    /// <summary>Seconds a deferred respawn choice may stay unanswered before the ship respawn runs.</summary>
    private const double RespawnChoiceTimeout = 30.0;

    /// <summary>The relocation half of a death: resets vitals and places the player at the ship heal-tank
    /// (classic behaviour) or, on request, at their home spawn (issue #462) with the ship as fallback.</summary>
    private void CompleteRespawn(PlayerSession session, string reason, bool salvaged, bool sameWorld, bool useCustomSpawn)
    {
        var p = session.State;
        RaiseGameEvent(session, GameEventKeys.PlayerRespawned); // #2469: the tutorial's "you only fainted" reaction
        ResetVegaAboardWelcome(session); // #2595: waking up in the ship after a death is no homecoming
        p.Health = 100f;
        p.Oxygen = MaxOxygen(p);
        p.SuitEnergy = MaxSuitEnergy(p); // #2297: full means the worn battery's full
        p.Hunger = 100f;
        p.Stealthed = false;
        p.Gliding = false; // #2296: and folds the wing
        p.RopeAnchor = null; // #2319: and drops the rope
        p.Seated = false; // death stands you up (#806)
        p.SeatCell = null; // and frees the chair (#2122)
        p.InEva = false; // a death ends any spacewalk
        _inShipInterior.Remove(p.PlayerId); // and any in-ship walkabout
        _dockedFromEva.Remove(p.PlayerId);  // and any "ship floating while docked" memory
        ReleaseDrivenVehicle(p);            // and the seat of a speeder/boat — the bond used to survive (#1661)
        LeaveTrainSilently(p);              // #2113: and the train — the respawn places the body

        if (useCustomSpawn && TryCustomRespawn(session, reason, salvaged, sameWorld))
        {
            _repo.SavePlayer(p);
            _log.Info($"Player '{p.Name}' respawned at their home spawn '{p.CustomSpawnLabel}' (salvage={salvaged}).");
            return;
        }

        if (useCustomSpawn)
        {
            // The home attempt may have loaded another world before failing — the ship transition below
            // reloads the ship's own world, so the plain same-world snap is no longer safe.
            sameWorld = false;
        }

        // Dying while boarded used to leave the station membership behind (InStation stayed true after the
        // recovery to the ship — permanent free life support). Always drop it here: every non-station respawn
        // target below leaves the station, and the station home spawn re-registers it itself.
        _boardedStation.Remove(p.PlayerId);
        ClearStationZeroG(session); // #1842: the chosen float dies with the boarding

        if (sameWorld)
        {
            // Died on the ship's own world on foot — snap to the heal-tank, no loading screen.
            p.Position = p.RespawnPoint;
            session.AwaitingSpawnAdopt = true; // #865: ignore death-spot reports until the client snaps
            p.AboardShip = true;
            Send(session, new RespawnNotice
            {
                X = p.RespawnPoint.X,
                Y = p.RespawnPoint.Y,
                Z = p.RespawnPoint.Z,
                Reason = reason,
                SalvageCapsuleDropped = salvaged,
                Died = !session.Respawn.FallenRestarting, // an actual death → client plays the red death flash + sound (#3765: not twice)
            });
            SendInventory(session);
            SendPlayerState(session);
        }
        else
        {
            // Died on a spacewalk, in the flight view, inside the ship, or on another body — recover with a
            // proper world transition to the ship's planet + heal-tank, so you always come back WITH the ship
            // and are never left stuck in the flight view or a stale world.
            RecoverToShip(session, reason, salvaged);
        }

        _repo.SavePlayer(p);
        _log.Info($"Player '{p.Name}' respawned (salvage={salvaged}, transition={!sameWorld}).");
    }

    /// <summary>The player's answer to a deferred respawn choice (no-op without one pending, so a duplicate
    /// or late packet can't double-respawn).</summary>
    private void HandleRespawnChoice(PlayerSession session, RespawnChoiceIntent choice)
    {
        if (session.Respawn.Fallen)
        {
            RestartFallenAtShip(session); // #3765: only once nobody is left who could revive
            return;
        }

        if (session.Respawn.RespawnChoiceDeadline <= 0)
        {
            return;
        }

        session.Respawn.RespawnChoiceDeadline = 0;
        CompleteRespawn(session, session.Respawn.PendingRespawnReason, session.Respawn.PendingRespawnSalvaged,
            session.Respawn.PendingRespawnSameWorld, choice.UseCustomSpawn);
    }

    /// <summary>Recovery with a world transition: lands the player at their ship's heal-tank on the ship's
    /// planet, leaving any space instance first so the client drops out of the flight view. Used by the death
    /// flow and — with <paramref name="died"/> false — by the loss of the ship under a living pilot (#1945),
    /// which is a world change just the same: without it the client keeps the world it was last told about
    /// (the ship interior, say), drops every chunk of the world it now stands on and hangs in the air.
    /// <paramref name="parkShip"/> places the hull even in a world that does not place ships at all: a wreck has to
    /// stand on the pad to be repairable, which is what the ship-loss path always did.</summary>
    private void RecoverToShip(PlayerSession session, string reason, bool salvaged, bool died = true, bool parkShip = false)
    {
        var p = session.State;
        // Pin the ship cursor BEFORE the first _ship read: this runs from death paths where the cursor may
        // still point at another player (#1020) — reading (or re-homing, below) _ship then targets the
        // wrong player's ship and recovers the victim to the world THAT ship is parked on.
        SetCurrent(session);
        string shipHome = !string.IsNullOrEmpty(_ship?.CurrentLocationId) ? _ship.CurrentLocationId : _meta.ActiveLocationId;

        // Finale rule (P6): a death inside the Guardian system must not respawn the clone in the boss arena —
        // send it back to the world it launched into the finale from (re-homing the ship there), so there is no
        // death-loop and the finale has to be re-approached.
        string homeLoc = ResolveRespawnHome(p.PlayerId, shipHome);
        if (homeLoc != shipHome && _ship is not null)
        {
            _ship.CurrentLocationId = homeLoc; // the ship follows the clone back to the prior world
        }

        var homeBody = _galaxy?.FindBody(homeLoc);
        string homeType = !string.IsNullOrEmpty(homeBody?.PlanetType) ? homeBody.PlanetType : _meta.DefaultPlanetType;

        LeaveSpace(p.PlayerId); // exit any flight view (sends SpaceClosed if in one)
        _inShipInterior.Remove(p.PlayerId); // a walkabout inside the hull ends here too

        LoadWorld(homeType, homeLoc);
        SetCurrent(session);
        if (_config.PlaceStarterShip || parkShip)
        {
            PlaceLandedShip();
        }

        OnMarkerOwnerLeftWorld(session, session.CurrentLocationId, disconnected: false); // pings die with the clone (#1293)
        session.CurrentLocationId = homeLoc;
        MarkArrivedOnBody(session, homeLoc); // respawned onto this body → keep it a quick-travel target
        p.Position = _shipPlaced ? _healTank : p.RespawnPoint;
        p.RespawnPoint = _shipPlaced ? _healTank : p.RespawnPoint;
        session.AwaitingSpawnAdopt = true; // #865: ignore death-spot reports until the client snaps
        p.AboardShip = true;
        ResetVegaAboardWelcome(session); // #2595: put back aboard (a death, a lost ship) — no "welcome back aboard"
        session.Streaming.SentChunks.Clear();

        var (systemName, planetName) = ActiveLocationNames();
        Send(session, new WorldReset { PlanetType = homeType, PlanetName = planetName, SystemName = systemName, Hyperjump = false, LocationId = session.CurrentLocationId });
        Send(session, new RespawnNotice
        {
            X = p.Position.X,
            Y = p.Position.Y,
            Z = p.Position.Z,
            Reason = reason,
            SalvageCapsuleDropped = salvaged,
            Died = died,
        });
        SendPlayerState(session);
        SendEnvironment(session);
        SendInventory(session);
        SendLandedShips(session); // the respawn world's parked ship objects
        SendShipPlacement(session); // #1346: the client clears its ship marker on every WorldReset (#1308) — re-arm the blip
        SendPlanetPois(session);
        SendCreatures(session);
        SendContainers(session);
        SendNpcs(session);
        SendDoors(session); // the client drops all doors on WorldReset (#1429) — restock the home world's
        SendWorldScopedLists(session); // …and every other per-world list it drops (#1560)
    }

    /// <summary>Every per-world list the client wipes on a <see cref="WorldReset"/> besides doors and the ship
    /// placement: teleporter pads, beacons, bases, markers, factories, data cubes, net fragments, speeders.
    /// Travel/landing and join always sent them; the death-recovery, custom-respawn and station-return resets
    /// re-sent only the doors (#1429), so a pad you walked back to after leaving your station kept its glow
    /// but stopped answering E until the next landing or relog (#1560). Since #2740 also the arrival body's landing-pad
    /// list and the star map (whose active body the world map reads the pads of) — like the travel path: a recovery
    /// after the flight pad chooser had looked at a padless body left the world map without pads, and one onto another
    /// body drew the previous body's.</summary>
    private void SendWorldScopedLists(PlayerSession session)
    {
        SendDataCubes(session);
        SendNetFragments(session);
        SendFactories(session);
        SendLandmarks(session);
        SendBeacons(session);
        QueueWorldPosters(session); // #4141: the world's posters, in pages
        SendMarkers(session);
        SendBeams(session);
        SendCrystalNet(session); // #2046: the Crystal Net lists of this world
        SendRails(session);      // #2113: the rail lines and trains of this world
        SendBases(session);
        SendSpeeders(session);
        SendVehicleDesigns(session); // #4260: the player's own speeder / boat designs (the held miniature, the workshop window)
        BroadcastLandingPads(session); // #2740: the arrival body's pads — and a ship re-parked on one shows for the others
        SendStarMap(session);          // #2740: "you are here" — the world map reads the pads of the star map's active body
    }

    /// <summary>Upper bound on a client-requested render distance (matches the in-game slider's max), so a
    /// spoofed JoinRequest can't make the server stream/generate an enormous column (memory/CPU DoS). Raised from 8
    /// to 16 with the slider: the view streams as a disc (<see cref="IsColumnInStreamDisc"/>), so 16 plus the
    /// load-ahead ring still stays inside the sweep's 20-chunk sent-set prune and the client's 24-chunk unload.</summary>
    private const int MaxClientViewDistanceChunks = 16;

    /// <summary>Horizontal radius (chunks, Chebyshev) within which the FULL vertical span streams — so caves,
    /// overhangs and digging straight down near the player are always covered. Beyond it, only the surface band
    /// (below) streams. Small view distances (≤ this) are therefore unaffected by the vertical LOD. #3208: a host
    /// knob (<see cref="ServerConfig.NearColumnRadiusChunks"/>, default 4 = 64 blocks; 3 before, and still 3 in the
    /// browser), because it is also the guaranteed radius of every loaded-only reader (base walls, air, NPC paths,
    /// fluids, the Crystal Net). It never reaches past the player's streaming disc (view distance + 1).</summary>
    private int NearFullColumnRadius => _config.NearColumnRadiusChunks;

    /// <summary>#3208: chunks below the player's chunk a near column streams (48 blocks down, fixed).</summary>
    private const int NearColumnChunksDown = 3;

    /// <summary>#3208: chunks above the player's chunk a near column streams — <see cref="ServerConfig.NearColumnChunksUp"/>
    /// (3 = 48 blocks up by default; 2 before, and still 2 in the browser).</summary>
    private int NearColumnChunksUp => _config.NearColumnChunksUp;

    /// <summary>#3208: whether column (dx, dz) chunks from the player's chunk streams its full vertical span — pure, so the
    /// streamed set's shape is unit-testable for every radius without a world.</summary>
    internal static bool IsNearFullColumn(int dx, int dz, int nearRadius)
        => System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) <= nearRadius;

    /// <summary>For far columns, how many chunks below / above the column's surface chunk still stream — the
    /// visible shell of distant terrain (cliffs just under the surface, trees/features just above). Kept small;
    /// fog hides the far edge, so a tall distant cliff cropping a chunk low is acceptable for the perf win.</summary>
    private const int FarSurfaceBandBelow = 1;
    private const int FarSurfaceBandAbove = 1;

    /// <summary>Total height cap (chunks) for a far column's band. A SUBMERGED column stretches its band from the
    /// seabed up to the sea SURFACE (see <see cref="StreamChunks"/>), which a flooded rift could make hundreds of
    /// blocks tall; this caps that. Trimming happens at the BOTTOM — the surface is what the player actually sees,
    /// and the deep seabed under it is hidden by the underwater haze anyway.</summary>
    private const int FarColumnMaxChunks = 6;

    /// <summary>The chunk-Y band a FAR column streams: from just below its terrain surface up to just above its
    /// VISIBLE top — the waterline on a submerged column, the ground itself on a dry one. Pure arithmetic, so the
    /// rule is unit-testable without spinning up a world. <paramref name="seaLevel"/> is int.MinValue on a dry
    /// world (and below the terrain on any column that stands above the sea), which leaves the band exactly where
    /// it was before #987.</summary>
    internal static (int LoCy, int HiCy) FarColumnBand(int surfaceY, int seaLevel) => FarColumnBand(surfaceY, seaLevel, int.MinValue);

    /// <summary>The far band with the column's highest extra band (#2333): a sky island, a pillar crown or an arch bar
    /// standing <paramref name="bandTopY"/> high is the column's visible top the same way the waterline is on a
    /// submerged one, so the band stretches up to it (<see cref="int.MinValue"/> = no band over the column). The
    /// six-chunk cap still trims at the bottom: the crown is what the player sees, the ground far below it is hazed.</summary>
    internal static (int LoCy, int HiCy) FarColumnBand(int surfaceY, int seaLevel, int bandTopY)
    {
        int surfCy = WorldConstants.WorldToChunk(surfaceY);
        int visibleTop = seaLevel > surfaceY ? seaLevel : surfaceY;
        if (bandTopY > visibleTop)
        {
            visibleTop = bandTopY;
        }

        int hiCy = WorldConstants.WorldToChunk(visibleTop) + FarSurfaceBandAbove;
        // Trim at the BOTTOM when a very deep body would blow the cap: the waterline is what the player sees, the
        // seabed far below it is lost in the underwater haze (and the client culls fluid faces toward the chunks
        // we never sent, so the cut stays invisible).
        return (System.Math.Max(surfCy - FarSurfaceBandBelow, hiCy - (FarColumnMaxChunks - 1)), hiCy);
    }

    /// <summary>Extra chunk rings streamed BEYOND the player's view radius (and beyond the client's fog edge, which
    /// sits at the view radius). This terrain loads while it is still fully hazed, so as the player walks forward the
    /// newly-revealed edge is already meshed and simply fades in through the fog instead of popping in from nothing
    /// (#388). Past <see cref="NearFullColumnRadius"/> the extra ring streams only the cheap far surface band (at a view
    /// distance below the near radius it is a near column — #3208), and it stays within the sweep's keepRadius
    /// (maxViewRadius + 4) so it is not immediately evicted.</summary>
    private const int LoadAheadRings = 1;

    /// <summary>Whether the column (dx, dz) chunks from the player's chunk belongs to a view of
    /// <paramref name="streamRadius"/> chunks (view radius + load-ahead). The fog edge is a CIRCLE, so the square's
    /// corners were never visible — yet they sat farther out (radius × √2) than the sweep's keep/prune radius
    /// (view + 4), so the sweep evicted them and the streamer regenerated them every 10 s (already at view distance
    /// 8, far worse at 16). Measured to the column's NEAREST edge (the player can stand anywhere in their own chunk),
    /// so every column the fog circle reaches still streams, load-ahead ring included; every column within
    /// <see cref="NearFullColumnRadius"/> the loop visits is kept for any radius.</summary>
    internal static bool IsColumnInStreamDisc(int dx, int dz, int streamRadius)
    {
        int ax = System.Math.Max(System.Math.Abs(dx) - 1, 0);
        int az = System.Math.Max(System.Math.Abs(dz) - 1, 0);
        return ax * ax + az * az <= streamRadius * streamRadius;
    }

    /// <summary>#1818: how far ahead (seconds of the player's current horizontal velocity) the streaming order looks.
    /// A speeder or jetpack flight gets the terrain it is flying into before the terrain it leaves behind.</summary>
    private const float StreamLookAheadSeconds = 1.25f;

    /// <summary>#1818: the streaming order of one candidate chunk (lower = sooner), from its offset to the player's
    /// chunk, the horizontal look direction (unit vector, or zero) and the look-ahead shift (chunks). The near ring
    /// (Chebyshev ≤ 1 horizontally) always comes first, by plain distance — the footing never waits for scenery.
    /// Beyond it the distance is measured from the look-ahead anchor and weighted by the direction: ×1 straight
    /// ahead, ×1.5 to the side, ×2 behind. With no look direction and no motion the order is the old nearest-first.</summary>
    internal static int StreamPriorityKey(int dx, int dy, int dz, float forwardX, float forwardZ, float aheadDx, float aheadDz)
    {
        int plainSq = dx * dx + dy * dy + dz * dz;
        if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) <= 1)
        {
            return plainSq; // 0..11 for the near column span (dy −3..+2): always ahead of every far key (≥ 16)
        }

        float ax = dx - aheadDx;
        float az = dz - aheadDz;
        float distSq = ax * ax + dy * dy + az * az;
        float len = (float)System.Math.Sqrt(dx * dx + dz * dz);
        float facing = (dx * forwardX + dz * forwardZ) / len; // −1 behind … +1 ahead; 0 without a look direction
        float factor = 1f + 0.5f * (1f - facing);
        double key = 16.0 + distSq * factor * 8.0;
        return key >= int.MaxValue ? int.MaxValue : (int)key;
    }

    /// <summary>#1818: updates the session's smoothed horizontal velocity from its position (wrap-aware). A gap of
    /// more than two seconds or a jump longer than a speeder can cover resets it (teleport, travel, respawn).</summary>
    private void SampleStreamVelocity(PlayerSession session)
    {
        var pos = session.State.Position;
        double since = _uptime - session.Streaming.StreamSampleAt;
        if (session.Streaming.StreamSampleAt < 0 || since > 2.0 || since < 0)
        {
            session.Streaming.StreamSampleX = pos.X;
            session.Streaming.StreamSampleZ = pos.Z;
            session.Streaming.StreamSampleAt = _uptime;
            session.Streaming.StreamVelX = 0f;
            session.Streaming.StreamVelZ = 0f;
            return;
        }

        if (since < 0.2)
        {
            return; // sample over a few ticks so the per-tick position jitter averages out
        }

        int circumference = _world.Circumference;
        float ddx = WrapDelta(pos.X - session.Streaming.StreamSampleX, circumference);
        float ddz = WrapDelta(pos.Z - session.Streaming.StreamSampleZ, WorldConstants.LatitudePeriodFor(circumference));
        float vx = 0f, vz = 0f;
        if (ddx * ddx + ddz * ddz <= 96f * 96f)
        {
            vx = (float)(ddx / since);
            vz = (float)(ddz / since);
            float speed = (float)System.Math.Sqrt(vx * vx + vz * vz);
            const float MaxSpeed = 120f; // blocks/s — well above any speeder
            if (speed > MaxSpeed)
            {
                vx *= MaxSpeed / speed;
                vz *= MaxSpeed / speed;
            }
        }

        session.Streaming.StreamVelX = 0.5f * (session.Streaming.StreamVelX + vx);
        session.Streaming.StreamVelZ = 0.5f * (session.Streaming.StreamVelZ + vz);
        session.Streaming.StreamSampleX = pos.X;
        session.Streaming.StreamSampleZ = pos.Z;
        session.Streaming.StreamSampleAt = _uptime;

        static float WrapDelta(float d, int period)
        {
            if (period <= 0)
            {
                return d;
            }

            float half = period * 0.5f;
            while (d > half)
            {
                d -= period;
            }

            while (d < -half)
            {
                d += period;
            }

            return d;
        }
    }

    /// <summary>#1817: the background chunk generator, started on the first streaming pass that needs it (null when
    /// <see cref="ServerConfig.ChunkGenWorkers"/> is 0 or the platform cannot start threads).</summary>
    private ChunkGenerationPool? _chunkGenPool;
    private bool _chunkGenPoolTried;
    private readonly List<ChunkCoord> _streamBatch = new();
    private readonly List<ChunkCoord> _streamSpeculate = new();

    private ChunkGenerationPool? ChunkGenPool()
    {
        if (!_chunkGenPoolTried)
        {
            _chunkGenPoolTried = true;
            _chunkGenPool = ChunkGenerationPool.TryStart(_generatorTemplate, _config.ChunkGenWorkers);
            if (_chunkGenPool != null)
            {
                _log.Info($"Chunk generation runs on {_chunkGenPool.Workers} worker thread(s).");
            }
        }

        return _chunkGenPool;
    }

    /// <summary>Diagnostics (#1817): chunks the streamer adopted from a worker vs generated on the tick thread.</summary>
    public long ChunksFromWorkersForTest => _chunkGenPool?.AdoptedFromWorkers ?? 0;

    /// <summary>#3799: the pool's worker threads — for the test that drops a server without <see cref="Stop"/>.</summary>
    internal System.Threading.Thread[] ChunkWorkerThreadsForTest =>
        _chunkGenPool?.ThreadsForTest ?? System.Array.Empty<System.Threading.Thread>();

    /// <summary>#1507: a settled view is re-enumerated at least this often (ticks) even when nothing observable
    /// changed — a cheap safety net against any sent-set change the count-based check could miss.</summary>
    private const int StreamSettledRecheckTicks = 30;

    /// <summary>#1507: upper bound for the per-world far-column band cache (entries are 16 bytes).</summary>
    private const int FarColumnBandCacheCap = 250_000;

    /// <summary>Diagnostic: how many full view-column enumerations StreamChunks ran (per player pass).</summary>
    public int StreamEnumerationsForTest { get; private set; }

    /// <summary>This player's streaming radius in chunks: their requested view distance (clamped to the slider
    /// range) when they sent one, otherwise the host's configured default.</summary>
    private int EffectiveViewRadius(PlayerSession session)
        => session.ViewDistance > 0
            ? System.Math.Clamp(session.ViewDistance, 1, MaxClientViewDistanceChunks)
            : System.Math.Max(1, _config.ViewDistanceChunks);

    /// <summary>How far (chunks, measured chunk to chunk in 3-D) a sent chunk may lie from the player before the sweep drops it
    /// from the sent-set — the view radius plus four, at most 20. The client unloads one chunk further out (#3208).</summary>
    private int SentSetPruneRadius(PlayerSession session) => ChunkKeepRules.KeepRadius(EffectiveViewRadius(session));

    private void StreamChunks() => StreamChunks(spectatorsOnly: false);

    /// <summary>Chunk streaming for observers while the world is held paused (#996): spectators don't hold
    /// the pause and keep moving, but the paused tick skips the per-world simulation loop (and with it
    /// <see cref="StreamChunks()"/>) entirely. Non-spectators sit in their pause menus and have no use for
    /// chunks until the world resumes.</summary>
    private void StreamChunksToSpectators()
    {
        if (!_sessions.Values.Any(s => s.Joined && s.Spectating))
        {
            return; // the common case — nobody is observing
        }

        foreach (var locId in OccupiedLocations())
        {
            if (SetActiveWorld(locId))
            {
                StreamChunks(spectatorsOnly: true);
            }
        }
    }

    private void StreamChunks(bool spectatorsOnly)
    {
        int perTickBudget = System.Math.Max(1, _config.ChunkStreamPerTick);

        // Optional wall-clock budget (browser singleplayer: the tick shares the render thread). Started
        // before any generation so a burst of expensive first-visit gens is cut off mid-loop; at least one
        // chunk per tick always goes out so streaming can never starve entirely.
        var streamTimer = _config.ChunkStreamBudgetMs > 0
            ? System.Diagnostics.Stopwatch.StartNew()
            : null;

        // Chunk band the build height maps to — the streamed column is clamped into it so a spoofed player
        // position can't make the server generate/cache chunks at arbitrary heights (memory DoS). See MinBuildY.
        int minChunkY = WorldConstants.WorldToChunk(MinBuildY);
        int maxChunkY = WorldConstants.WorldToChunk(MaxBuildY);

        // #1817: finished background generations become resident first, so this pass sends them for free.
        var pool = ChunkGenPool();
        if (pool != null)
        {
            pool.BeginPass();
            pool.AdoptReady(_world, 64);
        }

        _streamSpeculate.Clear();
        bool anyEnumerated = false;

        foreach (var session in JoinedInActiveWorld())
        {
            if (spectatorsOnly && !session.Spectating)
            {
                continue; // paused-world streaming (#996) serves only the observers
            }

            SyncStreamMeasure(session); // #4791: first forget what the measure of this moment no longer keeps
            SampleStreamVelocity(session); // #1818: every pass, so the look-ahead is current when the view unsettles
            if (session.Streaming.FarInfoDue)
            {
                session.Streaming.FarInfoDue = false;
                SendFarTerrainWorldInfo(session); // #1820: after the JoinAccepted / WorldReset that introduced the world
            }

            int radius = EffectiveViewRadius(session); // per-player: honour the client's View Distance slider
            int streamRadius = radius + LoadAheadRings; // load one hazed ring past the fog edge so it fades in, not pops (#388)
            var band = FlightBandOf(session); // #4791
            streamRadius = band == FlightBand.OnFoot ? streamRadius : FlyerStreamRadius(session, streamRadius);
            var center = WorldConstants.WorldToChunk(session.State.Position.ToBlock());
            center = new ChunkCoord(center.X, System.Math.Clamp(center.Y, minChunkY, maxChunkY), center.Z);

            // #1507: a settled view (the last pass found nothing to send) is skipped until something that can
            // change the answer changes — the centre chunk, the radius or the sent-set size (sweep/prune/ghost/
            // footing all add or remove entries) — or the periodic re-check comes due. The enumeration below is
            // up to ~1200 coords + one terrain lookup per far column, per player, per tick; standing still it
            // produced an empty list every time.
            int sentCount = session.Streaming.SentChunks.Count;
            if (session.Streaming.StreamSettled
                && session.Streaming.StreamSettledCenter == center
                && session.Streaming.StreamSettledRadius == streamRadius
                && session.Streaming.StreamSettledSentCount == sentCount
                && session.Streaming.StreamSettledBand == (int)band
                && session.Streaming.StreamSettledTarget == StreamTargetOf(session)
                && ++session.Streaming.StreamSettledTicks < StreamSettledRecheckTicks)
            {
                continue;
            }

            session.Streaming.StreamSettled = false;
            StreamEnumerationsForTest++;
            anyEnumerated = true;

            // #1818: look direction (yaw 0 = +Z, 90 = +X) and a look-ahead shift along the current velocity, in chunks.
            double yawRad = session.State.Yaw * System.Math.PI / 180.0;
            float forwardX = (float)System.Math.Sin(yawRad);
            float forwardZ = (float)System.Math.Cos(yawRad);
            float aheadMax = streamRadius * 0.5f;
            float aheadSeconds = band == FlightBand.OnFoot ? StreamLookAheadSeconds : FlyerLookAheadSeconds;
            float aheadDx = System.Math.Clamp(session.Streaming.StreamVelX * aheadSeconds / WorldConstants.ChunkSize, -aheadMax, aheadMax);
            float aheadDz = System.Math.Clamp(session.Streaming.StreamVelZ * aheadSeconds / WorldConstants.ChunkSize, -aheadMax, aheadMax);

            // Collect the not-yet-sent chunks in the view column and stream them NEAREST-FIRST. The player's
            // own chunk (its floor) then loads before everything else, so a freshly spawned/teleported player
            // gets solid ground under them immediately instead of falling through while a fixed bottom-up
            // order slowly works up toward the surface (which, on a fresh world's slow first-gen + a large
            // view distance, could outlast the client's settle-freeze and drop them below the terrain).
            //
            // Distance-based vertical LOD: near the player (Chebyshev ≤ NearFullColumnRadius) the FULL vertical
            // span streams so digging down / walking into caves never outruns the terrain. Beyond that, only the
            // band around THAT column's actual surface streams — the deep underground + high air far away are
            // never seen, so skipping them roughly halves the chunk count at a large view distance (faster fill,
            // lighter client). Surface-relative (not player-relative) so a distant valley or peak well off the
            // player's own altitude still streams its visible shell. See StreamColumnSpan.
            //
            // #4791: a pilot gets the ground however high the ship is — CollectFlyerChunks. On foot nothing of that counts.
            var pending = new List<(ChunkCoord Coord, int Key)>();
            var aim = new StreamAim(forwardX, forwardZ, aheadDx, aheadDz);
            if (band == FlightBand.OnFoot)
            {
                CollectWalkerChunks(session, center, streamRadius, aim, pending);
            }
            else if (!CollectFlyerChunks(session, band, center, streamRadius, aim, pending) && pending.Count == 0)
            {
                continue; // how high something is built is not known yet: the view cannot be settled
            }

            if (pending.Count == 0)
            {
                // Nothing to send for this view: remember it, so the next ticks skip the enumeration (#1507).
                session.Streaming.StreamSettled = true;
                session.Streaming.StreamSettledCenter = center;
                session.Streaming.StreamSettledRadius = streamRadius;
                session.Streaming.StreamSettledSentCount = sentCount;
                session.Streaming.StreamSettledBand = (int)band;
                session.Streaming.StreamSettledTarget = StreamTargetOf(session);
                session.Streaming.StreamSettledTicks = 0;
                continue;
            }

            pending.Sort((a, b) => a.Key.CompareTo(b.Key));

            // Send in batches. Without a generation pool a batch is one chunk (the historical loop). With one, a batch
            // is generated in parallel on the workers AND this thread before it goes out in order (#1817) — the pass
            // sends exactly what it always sent, the generation just stops being serial.
            int sent = 0;
            int idx = 0;
            int batchSize = pool == null ? 1 : pool.Workers + 1;
            var batch = _streamBatch;
            while (idx < pending.Count && sent < perTickBudget)
            {
                // Time budget spent (see above) — but only after at least one send, so progress is guaranteed.
                if (streamTimer != null && sent > 0 && streamTimer.Elapsed.TotalMilliseconds >= _config.ChunkStreamBudgetMs)
                {
                    break;
                }

                batch.Clear();
                while (idx < pending.Count && batch.Count < batchSize && sent + batch.Count < perTickBudget)
                {
                    var candidate = pending[idx++].Coord;
                    if (session.Streaming.SentChunks.Contains(candidate) || batch.Contains(candidate))
                    {
                        continue; // two view offsets can map to the same wrapped chunk — send it once
                    }

                    batch.Add(candidate);
                }

                if (batch.Count == 0)
                {
                    break;
                }

                pool?.EnsureGenerated(_world, batch);
                foreach (var coord in batch)
                {
                    StreamChunkNow(session, coord);
                    sent++;
                }
            }

            // #1817: the chunks right behind this pass's budget are the next pass's work — start them now.
            if (pool != null)
            {
                for (int i = idx; i < pending.Count && _streamSpeculate.Count < pool.Workers * 6; i++)
                {
                    var next = pending[i].Coord;
                    if (!session.Streaming.SentChunks.Contains(next) && !_world.IsChunkLoaded(next))
                    {
                        _streamSpeculate.Add(next);
                    }
                }
            }
        }

        if (pool != null && anyEnumerated)
        {
            pool.Speculate(_world, _streamSpeculate);
        }
    }

    /// <summary>The unsent chunks of a walker's view, with their streaming order.</summary>
    private void CollectWalkerChunks(PlayerSession session, ChunkCoord center, int streamRadius, StreamAim aim, List<(ChunkCoord Coord, int Key)> pending)
    {
        int minChunkY = WorldConstants.WorldToChunk(MinBuildY);
        int maxChunkY = WorldConstants.WorldToChunk(MaxBuildY);
        int seaLevel = _generator.SeaLevel(_world.Planet); // int.MinValue on a dry world; cached per world
        int nearRadius = NearFullColumnRadius; // #3208: the host's knob, read once per pass
        int liftRadius = LandmarkLiftRadius(session); // #3489: how high a landmark's columns stream for this player
        int floraLift = FloraLiftRadius(session); // #3859: how high a tall tree's columns stream for this player
        for (int dx = -streamRadius; dx <= streamRadius; dx++)
            for (int dz = -streamRadius; dz <= streamRadius; dz++)
            {
                if (!IsColumnInStreamDisc(dx, dz, streamRadius))
                {
                    continue; // a square corner past the round fog edge — never visible, and outside the sweep's keep radius
                }

                var (loDy, hiDy) = StreamColumnSpan(center, dx, dz, nearRadius, seaLevel, liftRadius, floraLift);
                for (int dy = loDy; dy <= hiDy; dy++)
                {
                    int cy = center.Y + dy;
                    if (cy < minChunkY || cy > maxChunkY)
                    {
                        continue; // never stream/generate outside the build-height band
                    }

                    // Canonicalize longitude so chunks just west of the seam (center.X+dx < 0) stream as the
                    // wrapped chunk from the far side — the player can see across X = 0 ≡ X = Circumference.
                    var coord = WorldConstants.CanonicalChunk(new ChunkCoord(center.X + dx, cy, center.Z + dz), _world.Circumference);
                    if (session.Streaming.SentChunks.Contains(coord))
                    {
                        continue;
                    }

                    pending.Add((coord, StreamPriorityKey(dx, dy, dz, aim.ForwardX, aim.ForwardZ, aim.AheadDx, aim.AheadDz)));
                }
            }
    }

    /// <summary>The chunk-Y span (relative to the player's chunk <paramref name="center"/>) that column (dx, dz) streams:
    /// the full near column (<see cref="NearColumnChunksDown"/> down, <see cref="NearColumnChunksUp"/> up) within
    /// <paramref name="nearRadius"/>, otherwise the far column's surface band.
    /// <para>SurfaceHeight is the TERRAIN top — under a sea that is the seabed, and the generator fills everything from
    /// there up to the sea level with the sea fluid. Anchoring the band at the seabed therefore cut a deep ocean off
    /// mid-water, and the client (which reads a missing chunk as air) rendered that cut as a wavy water SURFACE hanging
    /// in mid-water, with fake waterfall streaks down the band's side edges (#987). <see cref="FarColumnBand(int,int,int)"/>
    /// stretches a submerged column up to its real waterline instead. #1507: the band is cached per canonical column on
    /// the world — a pure function of the generator's surface and the world's sea level, so it never changes for a world.</para></summary>
    private (int LoDy, int HiDy) StreamColumnSpan(ChunkCoord center, int dx, int dz, int nearRadius, int seaLevel, int liftRadius = 0,
        int floraLift = 0)
    {
        if (IsNearFullColumn(dx, dz, nearRadius))
        {
            return WithFloraTop(center, dx, dz, WithStructureTop(center, dx, dz, (-NearColumnChunksDown, NearColumnChunksUp), liftRadius), floraLift);
        }

        var bands = _worlds.Active.FarColumnBands;
        var columnKey = (WorldConstants.CanonicalChunkX(center.X + dx, _world.Circumference),
            WorldConstants.CanonicalChunkZ(center.Z + dz, _world.Circumference));
        if (!bands.TryGetValue(columnKey, out var band))
        {
            var planet = _world.Planet;
            int worldX = (center.X + dx) * WorldConstants.ChunkSize + WorldConstants.ChunkSize / 2;
            int worldZ = (center.Z + dz) * WorldConstants.ChunkSize + WorldConstants.ChunkSize / 2;
            // #2333: a band over the chunk column (a crown, an arch bar, a sky island) streams with it.
            int bandTop = _generator.HighestBandTopInSquare(planet,
                (center.X + dx) * WorldConstants.ChunkSize, (center.Z + dz) * WorldConstants.ChunkSize, WorldConstants.ChunkSize);
            band = FarColumnBand(_generator.SurfaceHeight(planet, worldX, worldZ), seaLevel, bandTop);
            if (bands.Count >= FarColumnBandCacheCap)
            {
                bands.Clear(); // a lap around a big world at VD 8 is ~50k columns; keep the table bounded
            }

            bands[columnKey] = band;
        }

        return WithFloraTop(center, dx, dz, WithStructureTop(center, dx, dz, (band.LoCy - center.Y, band.HiCy - center.Y), liftRadius), floraLift);
    }

    /// <summary>#3310: a column that carries a stone text tablet streams up to the tablet's top — the tablets of KuBa-W stand
    /// 80–110 blocks tall, far above both the near column's reach and a far column's surface band, and a tablet cut off
    /// at the top could not be read.
    /// <para>#3489: a column that carries a LANDMARK streams up to the landmark's top in that column as well, but only as far
    /// as the player's chunk sphere reaches (<paramref name="liftRadius"/> chunks, <see cref="LandmarkLiftRadius"/>): a chunk
    /// beyond it would be pruned from the sent-set and unloaded by the client right away, and sent again on the next pass.
    /// What stands above the sphere is the far silhouette's to draw (#3497).</para></summary>
    private (int LoDy, int HiDy) WithStructureTop(ChunkCoord center, int dx, int dz, (int LoDy, int HiDy) span, int liftRadius)
    {
        int hi = span.HiDy;
        int tablet = TextMonumentTopChunk(center.X + dx, center.Z + dz);
        if (tablet != int.MinValue)
        {
            hi = System.Math.Max(hi, tablet - center.Y);
        }

        int reach = (liftRadius * liftRadius) - (dx * dx) - (dz * dz);
        if (reach > 0)
        {
            int landmark = LandmarkTopChunk(center.X + dx, center.Z + dz);
            if (landmark != int.MinValue)
            {
                hi = System.Math.Max(hi, System.Math.Min(landmark - center.Y, (int)System.Math.Sqrt(reach)));
            }
        }

        return (span.LoDy, hi);
    }

    /// <summary>Sends one chunk to a session right now and records it as sent. The regular streaming pass
    /// and the arrival pre-load (<see cref="StreamFootingNow"/>) share this so a chunk is encoded the same way
    /// whichever path delivers it first.</summary>
    private void StreamChunkNow(PlayerSession session, ChunkCoord coord)
    {
        var chunk = _world.GetOrLoadChunk(coord);
        // #3907: over there a chunk that carries sound blocks goes out in its second variant (real + sound blocks); every
        // other chunk, and every chunk for a player on the real side, is the one real cache entry.
        var sound = session.OtherSide ? SoundChunkAt(coord) : null;
        if (_objectTransport != null)
        {
            // #1531: the cached chunk MESSAGE goes over as an object — no RLE encode, no codec, no decode.
            var message = sound is null ? ChunkMessageFor(chunk, coord) : SoundChunkMessageFor(chunk, coord, sound);
            _objectTransport.SendMessage(session.ConnectionId, message, DeliveryMode.ReliableOrderedBulk);
        }
        else
        {
            var payload = sound is null ? ChunkPayloadFor(chunk, coord) : SoundChunkPayloadFor(chunk, coord, sound);
            SendEncoded(session.ConnectionId, payload, DeliveryMode.ReliableOrderedBulk); // #1534: the world-stream channel
        }
        session.Streaming.SentChunks.Add(coord);
        if (!session.Flight.Airborne) // #4791: what is only flown over is not walked — MarkWalkedAround at the touchdown
        {
            MarkExploredCell(session, coord); // #1113: the planet map remembers this across sessions
        }
    }

    /// <summary>Diagnostics for #1532: chunk payloads encoded vs served from the per-version cache.</summary>
    public int ChunkPayloadEncodes { get; private set; }
    public int ChunkPayloadCacheHits { get; private set; }
    private const int ChunkPayloadCacheCap = 1024; // ~2–20 KB each

    /// <summary>The chunk as a wire message: RLE when it runs (nearly always), dense otherwise, plus the sparse
    /// modifier / shape arrays. Fresh per chunk version; both caches below hold the result read-only.</summary>
    private ChunkDataMessage BuildChunkMessage(ChunkData chunk, ChunkCoord coord)
    {
        var msg = new ChunkDataMessage
        {
            Cx = coord.X,
            Cy = coord.Y,
            Cz = coord.Z,
            WorldId = ActiveWorldId, // #1534: the caches are per world, so this is stable per entry
        };
        var rle = ChunkBlocksRle.Encode(chunk.RawBlocks);
        if (rle.Length < WorldConstants.BlocksPerChunk)
        {
            msg.BlocksRle = rle;
        }
        else
        {
            msg.Blocks = chunk.ToArray();
        }

        PackChunkModifiers(chunk, msg); // dyed-block / coloured-light cells, if any
        msg.EditRuns = chunk.EditedRuns(); // #3118: built vs natural ground for the client's ground details
        msg.DugRuns = chunk.DugRuns(); // #4011: carved-out cells — the terrain forms stay off the walls around them
        return msg;
    }

    /// <summary>#1531: the object-path twin of <see cref="ChunkPayloadFor"/> — the decoded message, cached per
    /// chunk version, handed to the loopback client as is (the client copies the blocks it keeps).</summary>
    private ChunkDataMessage ChunkMessageFor(ChunkData chunk, ChunkCoord coord)
    {
        var cache = _worlds.Active.ChunkMessages;
        if (cache.TryGetValue(coord, out var hit) && hit.Version == chunk.Version)
        {
            ChunkPayloadCacheHits++;
            return hit.Message;
        }

        var msg = BuildChunkMessage(chunk, coord);
        ChunkPayloadEncodes++;
        if (cache.Count >= ChunkPayloadCacheCap)
        {
            cache.Clear();
        }

        cache[coord] = (chunk.Version, msg);
        return msg;
    }

    /// <summary>#1532: the encoded ChunkDataMessage of a chunk, cached per (chunk version, codec format) on the
    /// world. Two players streaming the same chunk used to encode it twice, and a player returning after a
    /// sweep re-encoded it again. The RLE runs straight from the chunk's backing array (no 4096-cell clone);
    /// the client accepts both representations (ChunkDataMessage.DecodeBlocks), dense only for a degenerate
    /// chunk. Decisive on the browser JSON path — ~15-25 KB of JSON numbers per chunk shrink to usually a few
    /// hundred bytes — and it trims native payloads and VPS egress too.</summary>
    private byte[] ChunkPayloadFor(ChunkData chunk, ChunkCoord coord)
    {
        var cache = _worlds.Active.ChunkPayloads;
        bool json = NetCodec.UseJsonEncoding;
        if (cache.TryGetValue(coord, out var hit) && hit.Version == chunk.Version && hit.Json == json)
        {
            ChunkPayloadCacheHits++;
            return hit.Payload;
        }

        var msg = BuildChunkMessage(chunk, coord);
        var payload = NetCodec.Encode(msg);
        ChunkPayloadEncodes++;
        if (cache.Count >= ChunkPayloadCacheCap)
        {
            cache.Clear();
        }

        cache[coord] = (chunk.Version, json, payload);
        return payload;
    }

    /// <summary>Pre-loads the ground under a player about to be snapped to <paramref name="feet"/>: the
    /// chunk holding the feet cell and the one holding the cell below it (a floor on a chunk boundary lives
    /// in the lower one). The nearest-first streaming pass would deliver them on the next ticks anyway, but
    /// a far beam or landing reaches the client BEFORE that pass — and the client's settle freeze then had
    /// no floor to wait for, released on its grace timer and dropped the player through the floor the pad
    /// sat on (#1449). Sending the two chunks ahead of the snap closes that window.</summary>
    private void StreamFootingNow(PlayerSession session, Vector3f feet)
    {
        int minChunkY = WorldConstants.WorldToChunk(MinBuildY);
        int maxChunkY = WorldConstants.WorldToChunk(MaxBuildY);
        var feetCell = feet.ToBlock();
        var below = new Vector3i(feetCell.X, feetCell.Y - 1, feetCell.Z);
        foreach (var cell in new[] { feetCell, below })
        {
            var coord = WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(cell), _world.Circumference);
            if (coord.Y < minChunkY || coord.Y > maxChunkY || session.Streaming.SentChunks.Contains(coord))
            {
                continue;
            }

            StreamChunkNow(session, coord);
        }
    }

    /// <summary>How often (seconds) the server evicts cached chunks that drifted out of every player's keep-range.
    /// Coarse on purpose: chunk caching is cheap and re-loading is on-demand, so a slow sweep is plenty to keep
    /// memory bounded without scanning the whole cache every tick.</summary>
    private const double ChunkSweepIntervalSeconds = 10.0;

    /// <summary>Evicts cached chunks in the active world that fall outside the keep-range of every joined player,
    /// bounding server memory on long exploration (the cache otherwise only ever grew). The keep radius sits a
    /// few chunks beyond the streaming radius so a chunk the player can currently see is never dropped; chunks
    /// regenerate on demand (with persisted edits re-applied) if the player returns. The client unloads its own
    /// far chunks too (~384 blocks, #966), so each session's sent-set is also pruned by that session's OWN
    /// distance below — the cache eviction alone only forgets chunks far from EVERY player, which left a
    /// returning player's sent-set stale wherever another player kept the area alive (#1030). The resident set stays
    /// proportional to the view, not the distance travelled (the never-read MaxLoadedChunksPerPlayer knob is gone, #1824).</summary>
    private void SweepFarChunks()
    {
        var viewers = new List<ChunkViewer>();
        CollectChunkViewers(viewers);
        if (viewers.Count == 0)
        {
            return; // nobody here — leave the cache as-is (an idle world isn't growing it)
        }

        // Keep a margin beyond the widest player's horizontal streaming radius so the diagonal/vertical fringe of
        // the streamed column (dy -3..+3, #3208) is never evicted while still in view. A single shared keep radius (the
        // max across players) is safe: it can only keep MORE than any one player needs, never less. #3211: the
        // anchored chunks (Crystal Nets, base builds) stay resident wherever they are — refreshed here, at the sweep's pace.
        RefreshChunkAnchors();
        var removed = _world.UnloadFarChunks(viewers, PinnedChunks(_worlds.Active.ChunkAnchors.Anchored)); // #3985: + a rail section being stamped

        // Also drop the evicted coords from every player's sent-set. A swept chunk is far from EVERY anchor (that
        // is the sweep's condition), so this is safe for all sessions — and it lets the client unload the same far
        // chunks (bounding its own memory) and still get them re-streamed fresh if it walks back into range.
        if (removed.Count > 0)
        {
            foreach (var session in JoinedInActiveWorld())
            {
                foreach (var coord in removed)
                {
                    session.Streaming.SentChunks.Remove(coord);
                }
            }
        }

        // The eviction above only forgets chunks that are far from EVERY player — but the client unloads by its
        // own distance alone (RepositionChunks, ~384 blocks = 24 chunks; in the air on the map, #4791). So while another player camped in an
        // area, its chunks stayed cached AND stayed in a departed player's sent-set even though that player's
        // client had long discarded them; on return, StreamChunks skipped them as "already sent" and the
        // returner stood in void terrain the server actually had ("/tpp … I only see space", #1030). Prune each
        // sent-set by ITS OWN session's anchor too. The prune radius must stay below the client's 24-chunk
        // unload distance (or a client-unloaded chunk could survive in the sent-set); a chunk pruned while the
        // client still holds it merely re-streams when it re-enters the view, which is idempotent.
        // Both the eviction above and this prune measure the short way round BOTH seams
        // (WorldConstants.WrappedChunkDistanceSquared): the sent-set and the cache hold CANONICAL coords, so an
        // unwrapped distance would read a chunk just across a seam as "far" — and a player standing near a seam
        // (the spawn pad is at x = 0 on every world) would re-stream half their view every sweep (#1502).
        foreach (var session in JoinedInActiveWorld())
        {
            PruneSentChunks(session, ViewerOf(session));
        }
    }

    /// <summary>Fills a chunk message's sparse colour-modifier + shape arrays from the chunk's dyed/glowing/
    /// shaped cells (no-op for the overwhelming majority of chunks, which carry none).</summary>
    private static void PackChunkModifiers(BlocksBeyondTheStars.Shared.World.ChunkData chunk, ChunkDataMessage msg)
    {
        var mods = chunk.Modifiers;
        if (mods is not null && mods.Count > 0)
        {
            int n = mods.Count;
            var idx = new int[n];
            var tint = new int[n];
            var glow = new int[n];
            int i = 0;
            foreach (var kv in mods)
            {
                idx[i] = kv.Key;
                tint[i] = kv.Value.Tint;
                glow[i] = kv.Value.Glow;
                i++;
            }

            msg.ModIndex = idx;
            msg.ModTint = tint;
            msg.ModGlow = glow;
        }

        var shapes = chunk.Shapes;
        if (shapes is not null && shapes.Count > 0)
        {
            int n = shapes.Count;
            var sIdx = new int[n];
            var sData = new int[n];
            int i = 0;
            foreach (var kv in shapes)
            {
                sIdx[i] = kv.Key;
                sData[i] = kv.Value;
                i++;
            }

            msg.ShapeIndex = sIdx;
            msg.ShapeData = sData;
        }
    }

    /// <summary>Seconds a chunk is exempt from a full ghost re-stream after it just had one (#965).</summary>
    private const double GhostRestreamCooldown = 10.0;

    /// <summary>Heals a stale client chunk view (a "ghost" block the server no longer has): confirms the cell's
    /// authoritative block immediately, and — only if the same chunk ghosts REPEATEDLY — forgets the chunk on
    /// this session so <see cref="StreamChunks"/> re-sends the whole authoritative chunk.
    /// <para>The corrective <see cref="BlockChanged"/> fixes the normal single-cell case on its own. Re-streaming
    /// the full chunk on EVERY ghost was a bandwidth/CPU amplifier: one ghost cost a whole chunk on the wire plus
    /// seven chunk remeshes on the client, and a client that double-sent its mine intents (#965) produced one per
    /// mined block. Returns whether the caller should log the ghost — the log is rate-limited with the
    /// re-stream so a mining session can no longer spam hundreds of warnings.</para></summary>
    private bool ResyncStaleChunk(PlayerSession session, Vector3i pos)
    {
        var (rsTint, rsGlow) = _world.GetModifier(pos);
        Send(session, new BlockChanged { X = pos.X, Y = pos.Y, Z = pos.Z, Block = _world.GetBlock(pos).Value, Tint = rsTint, Glow = rsGlow, Shape = _world.GetShape(pos) });

        var coord = WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(pos), _world.Circumference);
        if (session.Streaming.GhostChunkSeen.TryGetValue(coord, out double lastAt) && _uptime - lastAt < GhostRestreamCooldown)
        {
            return false; // already re-streamed this chunk moments ago — the BlockChanged above is enough
        }

        session.Streaming.GhostChunkSeen[coord] = _uptime;
        session.Streaming.SentChunks.Remove(coord); // not-sent again → StreamChunks re-streams it on the next tick
        return true;
    }

    // ---------------- Connection handling ----------------

    /// <summary>Transport connections that are open as far as the server knows (#2749): added when the transport
    /// reports a connection, removed by the first <see cref="OnClientDisconnected"/> for it. A server-initiated
    /// hang-up (heartbeat kick, rejoin eviction) tears the session down at once and the transport then echoes the
    /// close on its next poll — that echo finds the id gone and stays silent instead of logging a second close.</summary>
    private readonly HashSet<int> _openConnections = new();

    private void OnClientConnected(int connectionId)
    {
        // Session is created on a successful JoinRequest; just note the pending connection.
        _openConnections.Add(connectionId);
        _log.Info($"Connection {connectionId} opened; awaiting join.");
    }

    /// <summary>The live session holding a player name (case-insensitive), or null. One session per name:
    /// PlayerId == name, so two clients under one name would alias the same player state.</summary>
    private PlayerSession? FindJoinedSessionByName(string name)
    {
        foreach (var s in _sessions.Values)
        {
            if (s.Joined && string.Equals(s.State.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return s;
            }
        }

        return null;
    }

    /// <summary>Seconds without a single payload after which a joined session is considered dead (#964).
    /// The transport cannot see this case: a client whose game froze or whose machine died mid-frame can keep
    /// answering pings from its network thread, so only the absence of INTENTS proves nobody is playing.
    /// Generously above any legitimate quiet period — a playing client sends movement/pose updates
    /// continuously, and a paused one sends the pause keep-alive (see <see cref="SweepSilentPausedSessions"/>,
    /// which applies the same budget on a clock that keeps running while the world does not).</summary>
    private const double SessionHeartbeatTimeout = 90.0;

    /// <summary>Drops joined sessions that have gone silent (see <see cref="SessionHeartbeatTimeout"/>), so a
    /// crashed player's name and slot are released long before the transport notices.</summary>
    private void SweepSilentSessions()
    {
        List<int>? dead = null;
        foreach (var (connectionId, session) in _sessions)
        {
            if (session.Joined && session.Liveness.HeartbeatTracked && _uptime - session.Liveness.LastPayloadAt > SessionHeartbeatTimeout)
            {
                (dead ??= new List<int>()).Add(connectionId);
            }
        }

        DropSilentSessions(dead);
    }

    /// <summary>
    /// Drops clients that fell silent WHILE THE WORLD STOOD STILL (#973). The normal sweep above cannot see
    /// them: it ages sessions against <c>_uptime</c>, which a simulation system advances — and a held world
    /// runs no simulation, so every heartbeat freezes along with the clock.
    /// <para>
    /// Two things go wrong without this pass. A player whose client crashes behind its pause menu squats
    /// their name and slot for the whole hold — up to <see cref="MaxGroupPauseSeconds"/> — which is exactly
    /// the rejoin lockout #964 removed for a running world. And if EVERY paused client dies (a host machine
    /// going to sleep), nobody is left to resume: the world sits frozen, saving nothing, until the ceiling.
    /// </para>
    /// <para>
    /// Only clients that have shown they send the pause keep-alive are swept. One from before #973 sends
    /// nothing at all while its menu is open — dropping it for that would be a regression, not a fix — so a
    /// mixed-version world simply keeps the old behaviour and waits out the ceiling.
    /// </para>
    /// </summary>
    private void SweepSilentPausedSessions(double deltaSeconds)
    {
        List<int>? dead = null;
        foreach (var (connectionId, session) in _sessions)
        {
            if (!session.Joined || !session.Liveness.HeartbeatTracked || !session.Liveness.SendsPauseKeepAlive)
            {
                continue;
            }

            session.Liveness.PausedSilentSeconds += deltaSeconds;
            if (session.Liveness.PausedSilentSeconds > SessionHeartbeatTimeout)
            {
                (dead ??= new List<int>()).Add(connectionId);
            }
        }

        DropSilentSessions(dead);
    }

    /// <summary>Disconnects the sessions a heartbeat sweep found dead, logging each one.</summary>
    private void DropSilentSessions(List<int>? dead)
    {
        if (dead is null)
        {
            return;
        }

        foreach (int connectionId in dead)
        {
            string who = _sessions.TryGetValue(connectionId, out var s) ? s.State.Name : "?";
            _log.Warn($"Player '{who}' sent nothing for {SessionHeartbeatTimeout:0}s — dropping the session (connection {connectionId}).");
            _transport.DisconnectClient(connectionId);
            OnClientDisconnected(connectionId);
        }
    }

    private void OnClientDisconnected(int connectionId)
    {
        _joinGates.Remove(connectionId); // transport connection ids may be reused — a new connection starts fresh
        // #2749: only a connection the server still knew logs its close. The transport's echo of a hang-up the
        // server already handled (DropSilentSessions, the rejoin eviction) finds neither entry and stays quiet.
        bool known = _openConnections.Remove(connectionId) | _sessions.ContainsKey(connectionId);
        if (_sessions.TryGetValue(connectionId, out var session) && session.Joined)
        {
            // #3197: each step guarded on its own (GameServerSessionLifecycle.cs) — whatever throws, the save still tries and
            // the session still leaves _sessions, so no joined ghost keeps the name and blocks the rejoin.
            RunLeaveSteps(LeaveTeardownSteps, session, string.Empty);
            string loc = session.CurrentLocationId;
            _sessions.Remove(connectionId);
            _stepListenersDirty = true; // #2466: the leaver's active steps no longer need the event bus
            RunLeaveSteps(LeaveCleanupSteps, session, loc);
        }
        else
        {
            _sessions.Remove(connectionId);
        }

        if (known)
        {
            _log.Info($"Connection {connectionId} closed.");
        }
    }

    private void OnPayload(int connectionId, byte[] payload)
    {
        var message = NetCodec.Decode(payload);
        if (message is null)
        {
            return;
        }

        if (message is JoinRequest join)
        {
            // Re-join guard (#424 S8): a joined connection re-sending JoinRequest would reload the player
            // from the DB (rolling back progress since the last autosave) and re-run the full ~40-message
            // join burst — an asymmetric amplifier. A legitimate client never re-joins on a live
            // connection, so drop it without a reply (an answer would feed the amplifier).
            if (_sessions.TryGetValue(connectionId, out var existing) && existing.Joined)
            {
                _log.Warn($"Connection {connectionId} sent a JoinRequest while already joined — dropped.");
                return;
            }

            // Flood gate for the join path (#424 S8): joins arrive before a session (and its token bucket)
            // exists, so they get their own per-connection bucket. Even a rejected join does DB/crypto work,
            // and an accepted one is the most expensive message the server has.
            if (!AllowJoinAttempt(connectionId))
            {
                return;
            }

            // Guarded like every other handler (#964): HandleJoin registers the session BEFORE its ~40-message
            // burst, so an exception midway used to leave a half-built session that held the player's name
            // forever — with no way for them to get back in.
            try
            {
                HandleJoin(connectionId, join);
            }
            catch (Exception ex)
            {
                _log.Error($"Join from connection {connectionId} threw: {ex}");
                try
                {
                    // #998: the join burst may already have parked the player's ship object
                    // (SetupPlayerShip) — plain session removal left it orphaned in the world with no
                    // owner to ever clean it up. Tear the world half down, but deliberately do NOT
                    // save: the session may be half-restored, and persisting partial state could
                    // clobber the real save the retry-join is about to load.
                    if (_sessions.TryGetValue(connectionId, out var half))
                    {
                        LeaveSpace(half.State.PlayerId);
                        if (SetActiveWorld(half.CurrentLocationId))
                        {
                            RemoveLandedShip(half);
                            RemoveConstructionSite(half);
                            BroadcastToWorld(new PlayerLeft { PlayerId = half.State.PlayerId });
                        }
                    }
                }
                catch (Exception cleanupEx)
                {
                    _log.Error($"Join-failure cleanup for connection {connectionId} threw: {cleanupEx}");
                }

                _sessions.Remove(connectionId); // never leave a half-joined session holding the name
                SendTo(connectionId, new JoinRejected { Reason = "@srv.join.failed" });
            }

            return;
        }

        if (!_sessions.TryGetValue(connectionId, out var session) || !session.Joined)
        {
            return; // ignore gameplay intents before joining
        }

        session.Liveness.LastPayloadAt = _uptime; // app-level heartbeat (#964) — see SweepSilentSessions
        session.Liveness.PausedSilentSeconds = 0; // the same signal on a clock that runs while the world is held (#973)

        // Per-connection flood gate: a token bucket refilled at MsgRatePerSecond, capped at MsgBurst.
        // Every joined intent costs one token; when the bucket is empty the packet is dropped. This bounds
        // the single-threaded tick against a client that spams cheap-to-send intents (Move/Mine/Place/
        // SetFace/star-map requests) far faster than a human ever could (audit 2026-07-05). Generous enough
        // that legitimate bursts (movement + block edits) never notice.
        if (!AllowMessage(session))
        {
            return;
        }

        // Operate on the sender's world + ship: block edits, broadcasts, ship state and lookups in the
        // handlers below all go through the Active world cursor + the ship cursor.
        SetActiveWorld(session.CurrentLocationId);
        SetCurrent(session);

        // A handler throwing must never take down the single-threaded tick (whole-server DoS). Log it with
        // the offending message type + connection and drop the message; the world keeps simulating.
        try
        {
            Dispatch(session, message);
        }
        catch (Exception ex)
        {
            _log.Error($"Handler for {message.GetType().Name} from connection {connectionId} threw: {ex}");
        }
    }

    // Token-bucket flood gate constants: a human client peaks well under 100 intents/s; 200/s sustained
    // with a 400-token burst never throttles real play but caps a scripted flood cheaply.
    private const double MsgRatePerSecond = 200.0;
    private const double MsgBurst = 400.0;

    // Join-attempt gate (#424 S8): a client joins once per connection; retries after a rejection are
    // human-paced. 1/s with a burst of 5 never throttles a real client but caps a scripted join flood.
    private const double JoinRatePerSecond = 1.0;
    private const double JoinBurst = 5.0;

    private sealed class JoinGate
    {
        public double Budget = JoinBurst;
        public int LastRefillTick;
    }

    // Per-connection pre-join token buckets; entries are dropped when the connection closes.
    private readonly Dictionary<int, JoinGate> _joinGates = new();

    /// <summary>Same token-bucket scheme as <see cref="AllowMessage"/> but for pre-session join attempts,
    /// keyed by connection id. Returns false when the connection's join budget is exhausted (drop it).</summary>
    private bool AllowJoinAttempt(int connectionId)
    {
        if (!_joinGates.TryGetValue(connectionId, out var gate))
        {
            _joinGates[connectionId] = gate = new JoinGate { LastRefillTick = Environment.TickCount };
        }

        int now = Environment.TickCount;
        int elapsedMs = unchecked(now - gate.LastRefillTick);
        if (elapsedMs is < 0 or > 60_000)
        {
            elapsedMs = 0; // clock wrap or a long gap — just don't over-refill
        }

        gate.LastRefillTick = now;
        gate.Budget = System.Math.Min(JoinBurst, gate.Budget + (elapsedMs / 1000.0 * JoinRatePerSecond));
        if (gate.Budget < 1.0)
        {
            return false;
        }

        gate.Budget -= 1.0;
        return true;
    }

    /// <summary>Refills the session's token bucket by elapsed wall time and consumes one token. Returns
    /// false when the bucket is empty (drop the message).</summary>
    private static bool AllowMessage(PlayerSession session)
    {
        int now = Environment.TickCount;
        int elapsedMs = unchecked(now - session.Throttles.LastMsgRefillTick);
        if (elapsedMs is < 0 or > 60_000)
        {
            elapsedMs = 0; // clock wrap or a long gap — just don't over-refill
        }

        session.Throttles.LastMsgRefillTick = now;
        session.Throttles.MsgBudget = System.Math.Min(MsgBurst, session.Throttles.MsgBudget + (elapsedMs / 1000.0 * MsgRatePerSecond));
        if (session.Throttles.MsgBudget < 1.0)
        {
            return false;
        }

        session.Throttles.MsgBudget -= 1.0;
        return true;
    }

    private void Dispatch(PlayerSession session, object message)
    {
        // Observer mode is read-only apart from block removal (issue #487): an invisible admin who could
        // craft, loot, trade or shoot would change a world nobody can see them in. Dropped silently — the
        // client already hides the affordances, so a rejection toast would just be noise.
        if (session.Spectating && !SpectatorMayHandle(message))
        {
            return;
        }

        if (session.Respawn.Fallen && !FallenMayHandle(message))
        {
            return; // #3765: the fallen watch — they move their camera and talk, nothing else
        }

        if (session.OtherSide && !OtherSideAllows(session, message))
        {
            return; // #3904: over there a player moves, talks and touches the rune stones — the gate said the one line
        }

        // #995: while every player holds the world paused, the simulation is frozen — so gameplay intents
        // must not mutate the frozen world either. A stock client sends nothing from its pause menu, so this
        // only stops a modified client from mining/building/moving while everyone else's clock stands still.
        // Control-plane traffic stays live (the resume path, chat, saves, read-only requests, admin
        // commands), and spectators are exempt: they never hold the pause and keep moving (#996).
        if (_paused && !session.Spectating && !PausedMayHandle(message))
        {
            return;
        }

        // #3370: a body waiting for the respawn choice (#462) lies dead at the death spot — it answers the choice, keeps the
        // control plane, and does nothing in the world (it used to mine and build for the whole 30 s).
        if (session.Respawn.ChoicePending && !ChoicePendingMayHandle(message))
        {
            return;
        }

        // #2723: a guest in a docked friend's ship looks only — building, mining and painting there (the void around the
        // hull included) is refused with a line that says so; travel and teleports wait until the guest is home, and the
        // pause menu's "Back to my ship" takes them home.
        if (RefusedForGuest(session, message))
        {
            return;
        }

        // The intent → handler table lives in GameServerDispatch.cs; a type without an entry is dropped, as the switch did.
        if (IntentHandlers.TryGetValue(message.GetType(), out var handler))
        {
            handler(this, session, message);
        }
    }

    /// <summary>The body to place a (re)joining player on: the one they were last on (persisted per-player)
    /// if it is a real landable body; for a player saved aboard a station the planet that station undocks to
    /// (#1925 — the station itself is re-boarded once the join is through, <see cref="RestoreStationOnJoin"/>);
    /// otherwise the home/default body — for a first join, or a transient save location like space.</summary>
    private (string Body, string Type) RestoreJoinBody(Shared.State.PlayerState state)
    {
        if (_galaxy?.FindBody(state.CurrentLocationId) is { } b
            && b.Kind is CelestialKind.Planet or CelestialKind.Moon or CelestialKind.AsteroidField
            && !string.IsNullOrEmpty(b.PlanetType))
        {
            return (b.Id, b.PlanetType);
        }

        if (SavedStationBody(state.CurrentLocationId) is { } station)
        {
            return StationReturnLocation(station.Id, station);
        }

        return (_meta.ActiveLocationId, _meta.DefaultPlanetType);
    }

    private void HandleJoin(int connectionId, JoinRequest join)
    {
        if (join.ProtocolVersion != Protocol.Version)
        {
            SendTo(connectionId, new JoinRejected
            {
                Reason = Localize(join.Locale, "srv.join.protocol_mismatch")
                    .Replace("{server}", Protocol.Version.ToString())
                    .Replace("{client}", join.ProtocolVersion.ToString()),
            });
            return;
        }

        if (RefuseContentMismatch(connectionId, join)) // #2222: another block set — the client would draw the wrong blocks
        {
            return;
        }

        if (!string.IsNullOrEmpty(_config.ServerPassword)
            && !Shared.Security.SecretCompare.FixedTimeEquals(join.Password, _config.ServerPassword))
        {
            SendTo(connectionId, new JoinRejected { Reason = "@srv.join.bad_password" });
            return;
        }

        var name = string.IsNullOrWhiteSpace(join.PlayerName) ? $"player_{connectionId}" : join.PlayerName.Trim();
        if (name.Length > MaxPlayerNameLength)
        {
            name = name.Substring(0, MaxPlayerNameLength); // cap a client-supplied name so it can't be a multi-KB blob (persisted + broadcast in presence)
        }

        // Chat text is control-char-stripped (HandleChat); the join name must be too — it is persisted
        // and broadcast in presence, and a smuggled newline would corrupt logs and list UIs (#938).
        name = StripControlChars(name).Trim();
        if (name.Length == 0)
        {
            name = $"player_{connectionId}";
        }

        // Name screening at the join itself (#938): the WorldHost gates only cover HOSTED worlds — on a
        // self-hosted or direct-connect server this is the only gate there is. Blocked names are turned
        // away; watch-list names join normally but leave a log line + optional operator ping (a human
        // reviews ambiguous terms, the filter never guesses).
        var nameScreenResult = JoinNameScreen.Screen(name);
        if (nameScreenResult.Verdict == Shared.Moderation.NameVerdict.Block)
        {
            _log.Warn($"Join of '{name}' rejected: name matches blocked term '{nameScreenResult.MatchedTerm}'.");
            SendTo(connectionId, new JoinRejected { Reason = "@srv.join.name_blocked" });
            return;
        }

        if (nameScreenResult.Verdict == Shared.Moderation.NameVerdict.Watch)
        {
            _log.Warn($"NAME FLAG: join name '{name}' matches watch-list term '{nameScreenResult.MatchedTerm}' (allowed; review manually).");
            NotifyOperator("Name flagged", $"Player name '{name}' on world '{_config.WorldName}' matches watch-list term '{nameScreenResult.MatchedTerm}'. The join was allowed — review manually.", "triangular_flag_on_post");
        }

        // Hosted-worlds gate: with a JoinTokenSecret configured, only joins the control plane vouched for
        // (a valid HMAC token, bound to THIS world and THIS name) get in. Validated offline — no network
        // dependency on the control plane. Local sessions (AddLocalPlayer) never pass through here, so the
        // bundled singleplayer host is unaffected even if a secret were set.
        string hostedAccountId = string.Empty;
        if (!string.IsNullOrEmpty(_config.JoinTokenSecret))
        {
            long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!Shared.Security.HostedJoinToken.TryValidate(
                    _config.JoinTokenSecret, _config.WorldName, join.HostedToken, nowUnix,
                    out hostedAccountId, out string tokenName, out string tokenError)
                || !string.Equals(tokenName, name, StringComparison.OrdinalIgnoreCase))
            {
                _log.Warn($"Join of '{name}' rejected: hosted token check failed ({(tokenError.Length > 0 ? tokenError : "name mismatch")}).");
                SendTo(connectionId, new JoinRejected { Reason = "@srv.join.token_required" });
                return;
            }
        }

        if (_config.WhitelistEnabled && !_config.Whitelist.Contains(name))
        {
            SendTo(connectionId, new JoinRejected { Reason = "@srv.join.not_whitelisted" });
            return;
        }

        // Fleet admin (issue #487): the operator of this installation, config-only and never persisted —
        // see ServerConfig.FleetAdminPlayers for why this must not become a PlayerRole. Case-insensitive
        // (#495): the hosted token check above compares names OrdinalIgnoreCase too, and a silent
        // `marcel` ≠ `Marcel` mismatch would grant nothing with no error anywhere.
        bool fleetAdmin = IsFleetAdminName(name);

        if (!TryLoadJoiningPlayer(connectionId, name, out var state))
        {
            return;
        }

        string tokenHash = HashNameToken(join.Token);

        // Reconnect eviction (#964). A client that dies without closing its socket cleanly — PC crash, hard
        // kill, a frozen game whose transport thread keeps answering pings — leaves a session that still
        // looks joined. It holds the name and a player slot, so the player's OWN reconnect is refused, and
        // nothing frees it until the transport finally gives up (22 minutes in the 2026-08-12 playtest).
        // Whoever proves ownership of the name with the matching token is the rightful owner of that
        // session: drop the old one and let them back in. This is exactly what the name token is for.
        if (FindJoinedSessionByName(name) is { } stale
            && !string.IsNullOrEmpty(state.NameTokenHash) && state.NameTokenHash == tokenHash)
        {
            _log.Info($"Player '{name}' reconnected — dropping their previous session (connection {stale.ConnectionId}).");
            _transport.DisconnectClient(stale.ConnectionId);
            OnClientDisconnected(stale.ConnectionId); // saves + tears the old session down synchronously

            // #3186: the record loaded above is older than what the old session has just written — the new session is built
            // from that save (its fleet and hold are restored from it as well), never from the last autosave: the backpack
            // would roll back, and items moved into the hold since then would exist twice.
            if (!TryLoadJoiningPlayer(connectionId, name, out state))
            {
                return;
            }
        }

        // A fleet admin gets a reserved slot on top of MaxPlayers: they come to observe a world, and a full
        // world is exactly when moderation is most likely to be needed. Their observer session also does not
        // count toward the cap for anyone else (see JoinedPlayerCount).
        int joinedCount = JoinedPlayerCount();
        if (joinedCount >= _config.MaxPlayers && !fleetAdmin)
        {
            SendTo(connectionId, new JoinRejected { Reason = "@srv.join.server_full" });
            return;
        }

        // Name reservation: one live session per name — PlayerId == name, so a second client under
        // the same name would alias (and corrupt) the same player state.
        if (FindJoinedSessionByName(name) != null)
        {
            SendTo(connectionId, new JoinRejected { Reason = "@srv.join.name_online:" + name });
            return;
        }

        // Name verification: the first join under a name claims it with the client's per-install token;
        // later joins must present the matching token (protects the host/admin identity from spoofing).
        // Unclaimed records (legacy saves / tokenless clients) adopt the first token they see.
        if (!string.IsNullOrEmpty(state.NameTokenHash) && state.NameTokenHash != tokenHash)
        {
            SendTo(connectionId, new JoinRejected { Reason = "@srv.join.name_taken:" + name });
            return;
        }

        if (string.IsNullOrEmpty(state.NameTokenHash) && !string.IsNullOrEmpty(tokenHash))
        {
            state.NameTokenHash = tokenHash;
            _repo.SavePlayer(state); // persist the claim immediately, not only on the next save cycle
        }

        // A configured admin name is granted the Admin role (the world creator keeps WorldAdmin).
        if (state.Role != PlayerRole.WorldAdmin && _config.AdminPlayers.Contains(name))
        {
            state.Role = PlayerRole.Admin;
        }

        // Hosted worlds: the join token proved this is the control plane's owner account for this world.
        bool verifiedOwner = !string.IsNullOrEmpty(_config.WorldOwnerAccountId)
            && hostedAccountId == _config.WorldOwnerAccountId;

        // #2486: on an instance without player admins (the arcade pool), a saved admin role is taken back here —
        // AFTER the name check above, so a rejected impostor can never demote the real holder of a name.
        EnforceNoPlayerAdmins(state, name, verifiedOwner);

        // Owner bootstrap (hosted worlds): the token-verified owner account is granted WorldAdmin even when
        // someone else already holds that role — an uploaded singleplayer save carries its old first-joiner
        // WorldAdmin, and without this the uploader could be locked out of administering their own world.
        if (verifiedOwner && state.Role != PlayerRole.WorldAdmin)
        {
            state.Role = PlayerRole.WorldAdmin;
            _repo.SavePlayer(state); // persist immediately, like the name claim above
            // Deliberately no account id in the log line — ids are registry references and don't belong
            // in log files (CodeQL cs/cleartext-storage); the name identifies the event well enough.
            _log.Info($"Player '{name}' recognised as the world owner — granted WorldAdmin.");
        }

        ForgetWalkaboutOnJoin(state.PlayerId); // #2722: the join puts the player on a body — no walk inside a floating ship survives it

        // Return the player to the body they were last on (persisted per-player), not always the home world.
        // Ensure that body's world is resident + the active cursor before placing them + sending world data.
        string savedLocation = state.CurrentLocationId; // #1925: a station is re-boarded after the join burst
        var savedPosition = state.Position;
        var (joinBody, joinBodyType) = RestoreJoinBody(state);
        LoadWorld(joinBodyType, joinBody);

        var session = new PlayerSession(connectionId, state)
        {
            Joined = true,
            CurrentLocationId = joinBody,
            Locale = NormalizeLocale(join.Locale),
            ViewDistance = join.ViewDistanceChunks,
            InstallId = StripControlChars(join.InstallId).Trim(), // #1222: arcade guest identity, empty otherwise
            IsFleetAdmin = fleetAdmin,
            Liveness = { HeartbeatTracked = true }, // joined over the wire → silence is meaningful (#964)
            InJoinPlacement = true, // #2465: the join's own placement raises no game events (cleared at the end)
            Story = { CutsceneJoinAt = _uptime }, // #2467: cutscenes wait until the client is in the world
        };
        session.Liveness.LastPayloadAt = _uptime; // start the heartbeat clock now (#964) — a client that freezes
                                                  // right after joining must age out like any other silent session
        foreach (string feature in join.Features ?? System.Array.Empty<string>())
        {
            if (!string.IsNullOrEmpty(feature) && feature.Length <= 32 && session.ClientFeatures.Count < 16)
            {
                session.ClientFeatures.Add(feature); // #2466: what the client understands (packs1 …) — bounded, it is client input
            }
        }

        ApplyJoinFestivalPrefs(session, join); // #3021 the festival selection, #3315 the local UTC offset: before the join greets

        // #2460 (B01): newcomer or veteran is decided HERE, once, before anything below can pay knowledge or
        // blueprints into the state (the spawn-system mapping, the Creative grants, the story beat catch-up).
        session.Join = TakeJoinSnapshot(state);
        _sessions[connectionId] = session;
        session.Vega.PreviousSeenUtc = state.LastSeenUtc ?? string.Empty; // #2595: when they were last online, before the overwrite
        state.LastSeenUtc = WallUtcNowIso(); // "last seen" for the admin player list (issue #488)
        MigrateSettlementMemory(session); // #2598: the join world's old shared villager entries become people (once)
        SetupPlayerShip(session); // give the player their own ship, stamped into their world
        EnsureSafeSpawn(session, savedLocation); // self-heal a position persisted mid-fall (don't load them into the void)
        session.AwaitingSpawnAdopt = true; // #865: drop pre-snap position reports until the client is here
        ApplyCreativeGrants(session); // singleplayer "Creative" world: unlock-all / all-ships / starter kit
        GrantStarterTeleporter(session); // StarterTeleporter world rule (#1056): hand out the device on join

        var (systemName, planetName) = ActiveLocationNames();
        SendTo(connectionId, new JoinAccepted
        {
            PlayerId = state.PlayerId,
            WorldSeed = _meta.Seed,
            WorldName = _config.WorldName, // #4080: the save's name (as "My worlds" lists it) — reports name it beside the seed
            PlanetType = joinBodyType,
            PlanetName = planetName,
            SystemName = systemName,
            WorldId = WorldIdOf(state.CurrentLocationId), // #1534
            CumulativePlaytimeSeconds = _meta.CumulativePlaytimeSeconds,
            TerrainContinents = _meta.Description.TerrainContinents,
            TerrainGeneration = _meta.Description.TerrainGeneration, // #1644
            TerrainLavaCoreVolcanoes = _meta.Description.LavaCoreVolcanoes, // #2172: the planet map previews need it too
            TerrainStartBody = _startBodyId, // #4550: its landscape rolls differently
            ContentFingerprint = _content.BlockFingerprint, // #2222: the client checks it against its own
            AdminCallSupported = !SinglePlayerServer, // #3508: the client offers "Call an admin" only then — never in singleplayer (#3638)
            AtmosphereFlightSupported = Rules.FreeSpaceFlight, // #4790: the client offers the dive and the own take-off only then
            LocationId = state.CurrentLocationId, // generation 48: the client builds the world's colour harmony from the body's id
        });
        session.AnnouncedWorldId = WorldIdOf(state.CurrentLocationId); // #2117
        SendInventory(session);
        SendPlayerState(session);
        OtherSideOnJoin(session); // #3904: on our side — a player who left over there stands at their entry gate
        SendShipRepairStatus(session); // a ship at 1/200 hull shows its repair panel from the first frame (#1561)
        SendRules(session);
        // Online admins carry a player-mode roster in their rule set (#1121) — refresh it now that this
        // player is on it.
        foreach (var other in _sessions.Values)
        {
            if (other.Joined && other != session && other.State.IsAdmin)
            {
                SendRules(other);
            }
        }

        SendShipCombatStatus(session);
        SendLandedShips(session); // every parked ship object on the join world
        SendShipPlacement(session);
        SendShipStations(session);
        SendStationsInReach(session); // #1070
        SendPlanetPois(session);
        SendOwnedShips(session);
        SendEnvironment(session);
        QueueFaunaSeed(session); // seed fauna so the world feels alive on entry, once its ground has streamed in (#2960)
        if (ApplyBondDecay(state))
        {
            _repo.SavePlayer(state); // #1225: the days away are charged once, here, and written straight back
        }

        SpawnCompanionsForSession(session); // re-materialise the player's pets if they joined onto their companions' home world
        SpawnSpeedersForSession(session); // re-materialise the player's deployed hover speeders on the join world
        SendCreatures(session);
        SendCompanions(session); // the player's full companion roster (for the Companions menu tab)
        SendDoors(session);
        SendDataCubes(session);   // minigame download cubes on the join world
        SendNetFragments(session); // story net fragments on the join world (P2)
        SendFactories(session);   // factories on the join world (animated machines + production terminals)
        SendLandmarks(session);   // #3494/#3497: the landmark's far silhouette and its sound emitters
        SendGameUnlocks(session); // the player's downloaded-games collection (per-player, persisted)
        BackfillPlaceDiscoveries(session); // pre-#1113 saves: mirror already-landed bodies into "Places" first
        BackfillScanSites(session); // pre-#1843 saves: derive WHERE for place/monument keys from the body id
        SendDiscoveryLog(session); // the first-scan ledger, for the Codex "Discoveries" chapter (#484)
        SendBioBook(session);      // #2203: the research book — species held or analysed, mixes tried
        SendHeldSpecies(session);  // #3732: …and the species of what lies in the hold, which the book leaves out

        // Achievements: settle anything that came due while a reward had nowhere to go, retro-award entries that
        // were added to the data file since this save was made, and send the list with live progress.
        SettleAchievements(session);
        TellOwnerOfStationsCommissionedAway(session); // #2492: a station an ally commissioned while this owner was away
        PayPendingPosterReturns(session); // #4238/#4252: a posted mission completed while its poster was away pays its return now
        SendBeacons(session);
        QueueWorldPosters(session); // #4141: the join world's posters, in pages
        SendBeams(session); // placed beam blocks (teleporter pads) on the join world
        SendCrystalNet(session); // #2046: the Crystal Net lists of this world
        SendRails(session);      // #2113: the rail lines and trains of this world
        SendBases(session); // player-founded bases on the join world (Grundstein markers)
        SendAllianceList(session); // the player's alliance roster (shared station/base access + Funk tab)
        SendCrewList(session);     // crew roster + open invites (#1216)
        OnMarkerOwnerJoined(session); // the loaded state is the truth for this player's shared markers (#1293)
        SendMarkers(session);      // own + shared map markers on the join world (#1217)
        SendNotes(session);        // the player's own notes (#1844)
        CutscenesOnJoin(session); // #2467: scenes committed in an earlier session but never confirmed — before new ones queue
        StoryOnJoin(session); // #2470: migration, the prologue for a newcomer to the story, then the meter + catch-up (held until the track starts)
        SendRelayNetwork(session); // SPS relay meters + jump lanes (#1125)
        ArmNpcRadioOnJoin(session); // NPC calls (#1119): quiet period first; the join scan then catches up
        BroadcastLandingPads(session); // the join claimed a pad — everyone's map must show it (#1020)
        SendContainers(session);
        SendExistingPresences(session); // show already-online players to the newcomer
        SyncAppearance(session);        // custom faces + body paintings, BOTH ways (#982)
        SendPaintDesigns(session);      // paint-design registry — before any chunk with painted blocks can arrive
        _doorLockSystem.SendNames(session); // #4620: what the keys in the pack are called
        SendCustomShapes(session);      // …and the form registry, for the same reason (#843)
        QueueWorldTextures(session);    // #1958: the world's textures follow in pages, one per tick
        ShipAiOnJoin(session); // VEGA: tips quiet, the chip (#2470: the prologue played in StoryOnJoin; the training is the pack below)
        GreetAndStartPacksOnJoin(session); // #3001: VEGA's festival greeting, #2466: the player packs — which comes first: #4569
        TryStartStoryTrack(session); // #2470: the story track starts here when the training is through or off (or for a veteran)
        StoryMissionsOnJoin(session); // #2476: a running story mission listens again
        SendVegaJournal(session); // the tips log snapshot — after the tutorial's migration, so it lists the migrated steps
        PushJournal(session, force: true); // #2471: the Journal's stories and the objective list, once everything above ran
        RestoreStationOnJoin(session, savedLocation, savedPosition); // #1925: quit on a station → back on it

        // Hosted worlds: one-time welcome (community rules + beta notice) on the player's FIRST join of
        // this world — the acceptance screen lives on the portal; this is the friendly in-game reminder.
        // Keyed on the join-token gate (only official hosted instances run with a secret).
        if (!string.IsNullOrEmpty(_config.JoinTokenSecret) && !state.HostedWelcomeShown)
        {
            // Server-side localized (not a token): the copy is long-form prose, and join.Locale is at hand.
            Send(session, new ServerMessage { Text = Localize(session.Locale, "srv.join.welcome") });
            state.HostedWelcomeShown = true; // persists with the next save cycle
        }

        // A restart countdown may already be running — the newcomer needs the banner too.
        if (BuildActiveMaintenanceNotice() is { } maintenance)
        {
            Send(session, maintenance);
        }

        session.InJoinPlacement = false; // #2465: from here on, what happens is the player's doing
        _log.Info($"Player '{name}' joined (connection {connectionId}).");
        AdminEventJoin(session); // #3506: the admin view's log
    }

    /// <summary>SHA-256 hex of a join token; empty/missing token → empty hash (name stays unclaimed). The one function
    /// the world picker shares (#4495: it tells which of a saved world's players this install may continue).</summary>
    private static string HashNameToken(string? token) => BlocksBeyondTheStars.Shared.Security.NameTokens.Hash(token);

    /// <summary>Whether a brand-new player record gets WorldAdmin as the world's first-ever joiner (#2486). Only on
    /// a world without a control-plane owner (singleplayer, LAN, self-hosting — whoever creates such a world owns
    /// it) and only where player admins exist at all. A hosted world names its owner (<c>BBS_WORLD_OWNER</c>) and
    /// the owner rule in <see cref="HandleJoin"/> grants them WorldAdmin, so its first joiner is just a Player: on a
    /// portal world that may be a friend who arrives before the owner, on an arcade pool world it is the first
    /// anonymous guest (owner id <c>glitch</c> never matches a guest's <c>glitch:&lt;install&gt;</c>). An uploaded
    /// save keeps its existing rows — this only decides roles for records created now.</summary>
    private bool FirstJoinerBecomesWorldAdmin()
        => string.IsNullOrEmpty(_config.WorldOwnerAccountId)
            && !_config.NoPlayerAdmins
            && _repo.ListPlayerIds().Count == 0;

    /// <summary><see cref="ServerConfig.NoPlayerAdmins"/> (#2486): a joining player whose saved role is Admin or
    /// WorldAdmin is demoted to Player — written straight back and logged — unless the name is a configured
    /// <see cref="ServerConfig.AdminPlayers"/> entry or the join is the token-verified world owner. Fleet admins are
    /// a session flag, not a role, so their powers are untouched. No-op without the flag.</summary>
    private void EnforceNoPlayerAdmins(PlayerState state, string name, bool verifiedOwner)
    {
        if (!_config.NoPlayerAdmins || !state.IsAdmin || verifiedOwner || _config.AdminPlayers.Contains(name))
        {
            return;
        }

        var held = state.Role;
        state.Role = PlayerRole.Player;
        _repo.SavePlayer(state); // persist immediately, like the name claim and the owner bootstrap
        _log.Warn($"Player '{name}' held the {held} role on a world without player admins (no-player-admins) — demoted to Player.");
    }

    private PlayerState CreateNewPlayer(string name)
    {
        int spawnX = 0, spawnZ = 0;
        if (Rules.PersonalLandingZones && _landingPads.Count > 0)
        {
            // First spawn: drop the new player on the first free landing pad of the home body (item 38). The pad
            // is NOT claimed here — occupancy is live, and a pad is only held once the player's ship is parked
            // on it (PlayerPad), which is also where the claim starts being persisted (#848).
            int idx = PreferredFreePadIndex(_world.LocationId, _landingPads, name); // dry > islet > seabed (#1621)
            var pad = _landingPads[idx >= 0 ? idx : 0];
            spawnX = pad.CenterX;
            spawnZ = pad.CenterZ;
        }

        int surfaceY = PadSurfaceY(spawnX, spawnZ); // the level the ship parks at: median, raised over player builds (#1318)
        var spawn = new Vector3f(spawnX + 0.5f, surfaceY + 2f, spawnZ + 0.5f);
        var state = new PlayerState
        {
            PlayerId = name,
            Name = name,
            Position = spawn,
            // #997: this runs BEFORE the new session exists, so the per-player ship cursor (_shipPlaced /
            // _healTank) still points at whoever the server processed last — with PlaceStarterShip=false
            // the HOST's heal tank persisted as a brand-new player's respawn anchor. The pad spawn is the
            // only anchor that is truly theirs here; SetupPlayerShip re-anchors to their own heal tank.
            RespawnPoint = spawn,
            AboardShip = true,
            Credits = _content.Market.Rules.StartingCredits, // #4227: a new character's wallet
            // The very first player to join becomes the world admin (world creator) — unless the world has a
            // control-plane owner or no player admins at all (#2486, see FirstJoinerBecomesWorldAdmin).
            Role = FirstJoinerBecomesWorldAdmin()
                ? PlayerRole.WorldAdmin
                : (_config.AdminPlayers.Contains(name) ? PlayerRole.Admin : PlayerRole.Player),
        };

        // Starter kit: a basic drill and a hand scanner in the first hotbar slots, plus a suit lamp so the
        // player can light up caves / the ship at night (toggle with L), a simple melee weapon and a weak
        // ranged sidearm so a fresh player can fight back from a distance, not only by walking into a
        // hostile's bite range. Blocks are placed directly — select a block item and right-click — so there
        // is no separate "block placer" tool.
        // Stocked FROM StarterKit.Items so the list the discard guard protects (#599) is the same list the
        // player is actually handed — one array, no drift between the two. #2288: a wearable kit piece (the suit lamp)
        // is put ON straight away — gear works only while worn (#2110) — and the rest fills the quick-bar from slot 0
        // without a hole where the lamp used to sit.
        int next = 0;
        foreach (string key in StarterKit.Items)
        {
            var slot = EquipSlots.Parse(_content.GetItem(key)?.EquipSlot);
            if (slot is { } own)
            {
                var into = EquipSlots.IsModule(own) ? EquipSlots.ModuleSlotFor(state.Equipment) : own;
                state.Equipment.SetSlot((int)into, new ItemStack(key, 1));
            }
            else
            {
                state.Inventory.SetSlot(next++, new ItemStack(key, 1));
            }
        }

        state.EquipmentInitialised = true; // the kit is worn already — nothing from before the slots to move (#2110)

        // Starter food so a fresh pilot can't starve before discovering the food loop: a few berries to eat by
        // hand straight away (VEGA's "eat" lesson points here) in the quick-bar slot right after the kit, plus emergency
        // rations pre-loaded into the suit dispenser so the low-hunger auto-feed safety net works from the first minute,
        // not only once they craft one.
        state.Inventory.SetSlot(next, new ItemStack("berries", 5));
        state.RationStore.SetSlot(0, new ItemStack("emergency_ration", 2));

        // A water world (the ocean type) hands the pilot a boat as well (#1215): the shore is right there and the
        // speeder is hours of tech away. A plain stack, not part of the protected StarterKit — a boat is rebuildable
        // from wood, so throwing it away is a choice the player may make.
        if (StartBodyIsWaterWorld)
        {
            state.Inventory.Add("boat", 1, 1);
        }

        _repo.SavePlayer(state);
        return state;
    }

    /// <summary>A curated "Creative" starter set (singleplayer): a couple of better tools + generous stacks of
    /// the key materials/ores/components so you can build right away. Survival mechanics still apply, so this is a
    /// head start, not infinite resources. Unknown keys are skipped. (Tools go to the backpack; the material
    /// stacks go to the ship's cargo hold so the backpack keeps free slots for mining — #677.)</summary>
    private static readonly (string Item, int Count)[] CreativeKit =
    {
        ("titanium_drill", 1), ("advanced_scanner", 1),
        ("iron_ore", 99), ("copper_ore", 99), ("titanium_ore", 99), ("silicate", 99), ("carbon", 99),
        ("iron_ingot", 99), ("iron_plate", 99), ("titanium_plate", 99), ("steel", 99), ("light_alloy", 99),
        ("metal_panel", 99), ("copper_wire", 99), ("cable", 99), ("circuit_board", 99), ("carbon_composite", 99),
        ("energy_cell_1", 99), ("glass", 99), ("data_fragment", 99),
        ("iron_wall", 99), ("stone", 99), ("station_core", 8),
    };

    /// <summary>Applies the world's chosen singleplayer "Creative" options to a (re)joining player: unlock every
    /// blueprint, own every ship type, and — once — grant the curated starter kit. Blueprints + ships are
    /// idempotent so they reapply cleanly on every load (which also rebuilds the in-memory fleet). Survival rules
    /// are untouched (the player chose "head start", not no-mechanics).</summary>
    private void ApplyCreativeGrants(PlayerSession session)
    {
        if (!_meta.CreativeUnlockAllBlueprints && !_meta.CreativeStartAllShips && !_meta.CreativeStarterKit)
        {
            return; // an Explorer world — nothing to grant
        }

        Serve(session); // point the ship/world cursors at this player before granting
        var p = session.State;

        if (_meta.CreativeUnlockAllBlueprints)
        {
            bool changed = false;
            foreach (var key in _content.Blueprints.Keys)
            {
                changed |= p.UnlockedBlueprints.Add(key);
            }

            if (changed)
            {
                _repo.SavePlayer(p);
            }

            UnlockAllGames(session); // Creative: also recover every data fragment (minigame) so they can be tested
        }

        if (_meta.CreativeStartAllShips)
        {
            var owned = new HashSet<string>(session.Ships.Values.Select(s => s.ShipType));
            bool sandbox = Rules.GameMode == GameMode.Creative;
            foreach (var def in _content.Ships.Values)
            {
                // A type the fleet already holds is skipped, so a ship that joins the grant later (a new ship, or the
                // Guardian ships of a Sandbox world made before #4443) arrives at the next join.
                if (GrantedInCreative(def, sandbox) && owned.Add(def.Key))
                {
                    AddOwnedShipFromDefinition(def, "creative");
                }
            }
        }

        if (_meta.CreativeStarterKit && !_meta.CreativeKitGranted)
        {
            // Only the kit's TOOLS go into the backpack; the material stacks land in the ship's cargo hold.
            // The backpack has 24 slots and the starter gear already occupies five — stuffing the ~21 material
            // stacks in there left it 24/24 full, and a full backpack refuses every on-foot mine since #600
            // ("inventory full" on each swing), which players read as "mining is broken in Sandbox" (#677).
            // The starter hold (48 slots) absorbs the whole kit; leftovers are dropped with a log rather than
            // spilled back into the backpack, because free backpack slots ARE the fix.
            int overflow = 0;
            foreach (var (item, count) in CreativeKit)
            {
                if (_content.GetItem(item) is not { } idef)
                {
                    continue;
                }

                int maxStack = _content.MaxStackOf(item);
                if (idef.Category == ItemCategory.Tool)
                {
                    int left = p.Inventory.Add(item, count, maxStack);
                    overflow += left > 0 ? _ship.Cargo.Add(item, left, maxStack) : 0;
                }
                else
                {
                    overflow += _ship.Cargo.Add(item, count, maxStack);
                }
            }

            if (overflow > 0)
            {
                _log.Warn($"Creative kit: {overflow} item(s) did not fit the cargo hold and were dropped.");
            }

            _meta.CreativeKitGranted = true;
            _repo.SaveMetadata(_meta);
            _repo.SavePlayer(p); // persist the granted kit so a reload keeps it (and the one-time flag holds)
            SaveFleet(session); // the kit lives in the hold now — persist the fleet with the flag
            SendInventory(session);
        }
    }

    /// <summary>Whether the "all ships" grant hands out a ship type: every ship but the starter (the fleet has it already).
    /// A wreck-only ship (#4433: the Guardian drone, the Guardian UFO) is found, repaired and claimed in every other world,
    /// the Creative head start included; a Sandbox world (<paramref name="sandbox"/>: the world plays in Creative mode) hands
    /// it out like the rest, whatever its space-enemy and UFO rules say (#4443).</summary>
    private static bool GrantedInCreative(ShipDefinition def, bool sandbox)
        => def.Key != "starter" && (!def.WreckOnly || sandbox);

    /// <summary>
    /// Adds a fully-joined player session without a network handshake, using a synthetic
    /// (negative) connection id. Used by singleplayer/local co-op and by multi-player server
    /// tests, since the loopback transport only models a single networked client. The caller
    /// drives this player's actions through the authoritative server methods directly.
    /// </summary>
    public PlayerSession AddLocalPlayer(string name, string locale = "en")
    {
        PlayerState state;
        try
        {
            state = LoadJoiningPlayer(name);
        }
        catch (InvalidDataException ex)
        {
            _log.Error($"Failed to load local player '{name}': save data is corrupted. " +
                       $"Kept data untouched for manual recovery. Error: {ex.Message} -> {ex.InnerException?.Message}");
            throw; // Preserve the contract: surface the corruption to UI/caller without overwriting
        }

        if (state.Role != PlayerRole.WorldAdmin && _config.AdminPlayers.Contains(name))
        {
            state.Role = PlayerRole.Admin;
        }

        EnforceNoPlayerAdmins(state, name, verifiedOwner: false); // #2486: same rule as the network join

        int connectionId = _nextLocalConnectionId--;

        ForgetWalkaboutOnJoin(state.PlayerId); // #2722: like the network join

        // Return the player to the body they were last on (persisted); home/default for a fresh player.
        string savedLocation = state.CurrentLocationId;
        var savedPosition = state.Position;
        var (joinBody, joinBodyType) = RestoreJoinBody(state);
        LoadWorld(joinBodyType, joinBody);

        var session = new PlayerSession(connectionId, state)
        {
            Joined = true,
            CurrentLocationId = joinBody,
            Locale = NormalizeLocale(locale),
            IsFleetAdmin = IsFleetAdminName(name), // config-only, like the network join path
            // NOT heartbeat-tracked (#964): a locally-added player drives the server through direct calls
            // and never sends a payload, so silence is normal rather than a sign of a dead client.
            InJoinPlacement = true, // #2465: like the network join, the placement raises no game events
        };
        AddLocalClientFeatures(session); // #2466 packs1, #2616 dialogclose1, #3904 otherside1: a local player runs in this build
        session.Join = TakeJoinSnapshot(state); // #2460: the arrival state, like the network join path
        _sessions[connectionId] = session;
        session.AnnouncedWorldId = WorldIdOf(joinBody); // #2117: joined on this body, like a JoinAccepted would say
        session.Vega.PreviousSeenUtc = state.LastSeenUtc ?? string.Empty; // #2595: like the network join, before the overwrite
        state.LastSeenUtc = WallUtcNowIso();
        MigrateSettlementMemory(session); // #2598: like the network join
        SetupPlayerShip(session); // local/test players get their own ship too
        EnsureSafeSpawn(session, savedLocation); // self-heal a position persisted mid-fall (don't load them into the void)
        session.AwaitingSpawnAdopt = true; // #865: drop pre-snap position reports until the client is here
        ApplyCreativeGrants(session); // singleplayer "Creative" world: unlock-all / all-ships / starter kit
        GrantStarterTeleporter(session); // StarterTeleporter world rule (#1056): hand out the device on join
        OnMarkerOwnerJoined(session); // the loaded state is the truth for this player's shared markers (#1293)
        RestoreStationOnJoin(session, savedLocation, savedPosition); // #1925: saved aboard a station → back on it
        TellOwnerOfStationsCommissionedAway(session); // #2492: like the network join
        PayPendingPosterReturns(session); // #4238: like the network join
        OtherSideOnJoin(session); // #3904: like the network join
        EndLocalJoinPlacement(session); // #2465 the join's own placement is over; #3506 the admin view logs the join
        return session;
    }

    /// <summary>Test seam: feeds a raw payload through the REAL receive path (join gate, flood gate, heartbeat
    /// stamp, dispatch) — the only way to exercise joins and rejoins without a live socket (#964).</summary>
    public void HandlePayloadForTest(int connectionId, byte[] payload) => OnPayload(connectionId, payload);

    /// <summary>Test hook: players currently counted against the player cap.</summary>
    public int JoinedPlayerCountForTest => JoinedPlayerCount();

    /// <summary>Test hook: how many chunks this session has had fully re-streamed by the ghost heal (#965).</summary>
    public int GhostReStreamsForTest(string playerId)
        => FindSessionByPlayerId(playerId)?.Streaming.GhostChunkSeen.Count ?? 0;

    /// <summary>Test hook: an air cell just above the player, for driving the ghost-block path.</summary>
    public Vector3i? FindAirCellForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is not { } session)
        {
            return null;
        }

        Serve(session);
        var p = session.State.Position;
        for (int dy = 2; dy < 12; dy++)
        {
            var cell = new Vector3i((int)System.Math.Floor(p.X), (int)System.Math.Floor(p.Y) + dy, (int)System.Math.Floor(p.Z));
            if (WithinBuildHeight(cell.Y) && _world.GetBlock(cell).IsAir)
            {
                return cell;
            }
        }

        return null;
    }

    /// <summary>Test seam: simulates a player's connection dropping, running the same disconnect handling a
    /// real transport close would (session cleanup, save, world unload) — so tests can assert that behaviour
    /// without a live socket. No-op if the player isn't joined.</summary>
    public void DisconnectLocalPlayerForTest(string playerId)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            OnClientDisconnected(session.ConnectionId);
        }
    }

    /// <summary>Test seam (#1838): the client reported a hard landing at <paramref name="impactSpeed"/>.</summary>
    public void FallDamageForTest(string playerId, float impactSpeed)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleFallDamage(session, new FallDamageIntent { ImpactSpeed = impactSpeed });
        }
    }

    /// <summary>Test seam (#2276): pins the active world's gravity multiplier (normally seeded per world).</summary>
    internal void SetGravityFactorForTest(float factor) => _gravityFactor = factor;

    /// <summary>Runs the authoritative mine validator for a player until the block breaks (used by local
    /// play / tests). Hard blocks now need several drill hits, so this applies hits up to a safe cap.</summary>
    public void MineBlock(string playerId, int x, int y, int z)
    {
        if (FindSessionByPlayerId(playerId) is not { } session)
        {
            return;
        }

        var pos = new Vector3i(x, y, z);
        bool wasWater = _world.GetBlock(pos).Value == _waterId;
        for (int i = 0; i < 32 && _world.GetBlock(pos) is { IsAir: false } id && (wasWater || id.Value != _waterId); i++)
        {
            HandleMine(session, new MineBlockIntent { X = x, Y = y, Z = z }); // #4707: a picked water plant is gone once water stands there
        }
    }

    /// <summary>Places a block from a held item for a player (test/util entrypoint). An optional label rides
    /// along for labelled blocks (a radio beacon).</summary>
    public void PlaceBlock(string playerId, int x, int y, int z, string itemKey, string? label = null,
        int upFace = -1, int yaw = -1, int deviceDir = -1)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandlePlace(session, new PlaceBlockIntent
            {
                X = x,
                Y = y,
                Z = z,
                ItemKey = itemKey,
                Label = label ?? string.Empty,
                UpFace = upFace,
                Yaw = yaw,
                DeviceDir = deviceDir,
            });
        }
    }

    /// <summary>Applies a single mining hit (for tests that need to observe per-hit progress).</summary>
    public void MineBlockOnce(string playerId, int x, int y, int z)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleMine(session, new MineBlockIntent { X = x, Y = y, Z = z });
        }
    }

    /// <summary>Runs the authoritative craft validator for a player (used by local play / tests).</summary>
    public void Craft(string playerId, string recipeKey, int count = 1)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            Serve(session);
            HandleCraft(session, new CraftIntent { RecipeKey = recipeKey, Count = count });
        }
    }

    /// <summary>Runs the always-available "Shape" action for a player (used by local play / tests): re-forms a
    /// held building material into another geometric shape, like <see cref="Craft"/> for the dye/glow action.</summary>
    public void ShapeCraft(string playerId, string sourceItemKey, int shape, int count = 1)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            Serve(session);
            HandleShapeCraft(session, new ShapeCraftIntent { SourceItemKey = sourceItemKey, Shape = shape, Count = count });
        }
    }

    /// <summary>Runs the player-designed form craft for a player (test/util entrypoint, like <see cref="ShapeCraft"/>).</summary>
    public void CustomShapeCraft(string playerId, string sourceItemKey, string voxels, string name = "", int count = 1)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            Serve(session);
            HandleCustomShapeCraft(session, new CustomShapeCraftIntent { SourceItemKey = sourceItemKey, Voxels = voxels, Name = name, Count = count });
        }
    }

    /// <summary>Runs the authoritative blueprint-unlock validator for a player (used by local play / tests).</summary>
    public void UnlockBlueprint(string playerId, string blueprintKey)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleUnlock(session, new UnlockBlueprintIntent { BlueprintKey = blueprintKey });
        }
    }

    /// <summary>Sends a chat line as a player through the real handler (used by local play / tests): exercises
    /// the radio gate, rate limit and tiered reach.</summary>
    public void Chat(string playerId, string text)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleChat(session, new ChatIntent { Text = text });
        }
    }

    /// <summary>Relays a voice frame as a player through the real handler (used by local play / tests).</summary>
    public void SendVoice(string playerId, byte[] opus, int sequence)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleVoice(session, new VoiceFrame { Opus = opus, Sequence = sequence });
        }
    }

    // ---------------- Authoritative validators ----------------

    /// <summary>How far (blocks) a position report may sit from a just-placed spawn and still count as the
    /// client adopting it. A snapped client reports from the spawn itself; the pre-snap ghost pose is the
    /// world origin or the pre-teleport spot — typically thousands of blocks out. Generous, so a slow first
    /// settle (falling a few blocks onto the pad) can never wedge the gate shut.</summary>
    private const float SpawnAdoptRadius = 64f;

    private void HandleMove(PlayerSession session, MoveIntent move)
    {
        if (session.Respawn.RespawnChoiceDeadline > 0)
        {
            return; // lying dead awaiting the respawn choice — the corpse doesn't walk
        }

        // #2723: a pose stamped with a world the server has already moved this player out of — the client had not read the
        // WorldReset yet. Every ship interior shares the same coordinates, so the spawn gate's distance cannot tell such a
        // pose from a real step (coming home from a friend's ship it read as a walk out of the hatch). 0 = an older client.
        if (move.WorldId != 0 && move.WorldId != session.AnnouncedWorldId)
        {
            return;
        }

        if (HandleFramedMove(session, move))
        {
            return; // #2113: aboard a train the pose is wagon-local; the world position is derived from the train
        }

        // MVP: trust position but clamp to sane finite values. (Full movement validation later.)
        if (float.IsFinite(move.X) && float.IsFinite(move.Y) && float.IsFinite(move.Z))
        {
            // ROUND WORLDS: the client transform runs unbounded as it laps the world in any direction; the
            // authoritative position is canonical — X in [0, Circumference), Z in the latitude domain
            // (±period/2, period ≈ circumference/2). The old pole clamp is gone: north–south wraps seamlessly
            // like east–west. Stations/space keep their own small coordinate space (no wrap there): a
            // player station's void world reports a circumference too, and wrapping X there turned every
            // step west of x 0 into x ≈ 5950 — beyond the gravity box, airless, and "drifted away" (#1558).
            int circ = _world.Circumference; // this world's size (asteroids small, planets large)
            float x = move.X;
            float z = move.Z;
            bool onSurface = !InStation(session.State.PlayerId) && !InSpace(session.State.PlayerId);
            if (onSurface)
            {
                x = (float)WorldConstants.WrapX((double)move.X, circ);
                z = (float)WorldConstants.WrapZ((double)move.Z, circ);
            }

            var reported = new Vector3f(x, move.Y, z);

            // #2723: the older client's half of the stale-pose guard above — just after a switch into a ship interior the
            // client stands at the heal tank, so a report from outside the hull is a pose from the interior it left.
            if (StaleShipInteriorPose(session, reported))
            {
                return;
            }

            // Spawn-adoption gate (#865): right after the server places this player (join, travel landing,
            // respawn), the client may still be streaming a stale pose from before it processed the snap —
            // most damagingly the scene-default transform near the world origin during the very first join.
            // Drop reports far from the placed position until one arrives close to it; that first nearby
            // report proves the client has adopted the spawn and normal trust resumes. Wrap-aware, so a
            // spawn next to a world seam never reads as "far". Stations/space keep their own small
            // coordinate spaces where a fresh join cannot occur — the gate only guards surface play.
            if (session.AwaitingSpawnAdopt && onSurface)
            {
                if (WorldConstants.WrapDistanceSquared(reported, session.State.Position, circ)
                    > SpawnAdoptRadius * SpawnAdoptRadius)
                {
                    return; // pre-snap ghost pose — the authoritative spawn stands
                }

                session.AwaitingSpawnAdopt = false;
            }

            var before = session.State.Position;
            session.State.Position = reported;
            session.State.Yaw = move.Yaw;
            session.State.Pitch = move.Pitch;
            session.State.Climbing = move.Climbing; // #2193: pose only — the climb itself is on-foot movement, the client's
            session.State.Crouching = move.Crouching; // #2435: pose only, like the climb — the presence shows the squat to the others
            ClearRopeIfNotHeld(session.State); // #2319: a rope nobody can hold any more (boarded, seated, in space, put away)
            TrackVerticalSpeed(session, before.Y, reported.Y); // #2286: "Back to my ship" refuses a falling player
            TutorialMovementEvents(session, before, reported, onSurface, move.Crouching); // #2469: walk / jump / crouch lessons
            UpdateDrivingSpeeder(session); // if driving a speeder, slave it to this pose + drain its energy cell
            if (onSurface && !session.OtherSide) // #3905: nobody on our side hears steps from over there
            {
                GiantsOnPlayerMoved(session, before, reported); // #2001: footsteps on the sand sea are heard
            }
        }
    }

    // Accumulated mining effort per block (a hard block needs several hits before it breaks).
    // Mining progress per cell, tagged with the block it belongs to — so if a cell's block changes (flora
    // regrowth, fluid flow, a structure stamp, a placed block) the leftover progress doesn't carry to the NEW
    // block and one-shot it. A block of a given hardness then always takes the same number of hits (B52).
    private readonly Dictionary<Vector3i, (ushort Block, float Progress)> _miningProgress = new();

    private const float FallSafeImpactSpeed = 14f;  // at 1 g; below this a landing is harmless (scaled by √g, see SafeFallSpeed)
    private const float FallDamagePerSpeed = 4.5f;  // health lost per unit of impact speed over the safe cap

    /// <summary>The impact speed this world's gravity lets a player land at unharmed — 14 · √g, the same rule the client
    /// uses before it reports a fall at all (<c>PlayerController.RecomputeGravity</c>: a heavier world accelerates you
    /// faster, so the speed for the same few blocks of drop grows with √g). With the old flat 14 the smallest reported
    /// fall on a heavy world already cost ~14 health, and a light world's threshold sat higher than intended (#2276).
    /// The factor gets the client's own guard and clamp, so both sides always agree.</summary>
    private float SafeFallSpeed()
    {
        float g = _gravityFactor;
        if (g <= 0.05f || float.IsNaN(g))
        {
            g = 1f; // a missing/zero value — the client falls back to the baseline too
        }

        g = System.Math.Clamp(g, 0.2f, 2.5f);
        return FallSafeImpactSpeed * (float)System.Math.Sqrt(g);
    }

    /// <summary>Applies fall damage from a hard landing the client reported (it owns on-foot movement),
    /// scaled by how far over a safe impact speed it was and reduced by armor. A lethal fall respawns the
    /// player at the heal-tank (with the death flag → the client's death flash).</summary>
    private void HandleFallDamage(PlayerSession session, FallDamageIntent intent)
    {
        var p = session.State;
        if (InSpace(p.PlayerId) || !float.IsFinite(intent.ImpactSpeed))
        {
            return; // piloting in space — there is no on-foot fall to take
        }

        if (p.InTrain.Length > 0)
        {
            return; // #2113: the frame's own motion is never a fall
        }

        if (_uptime < session.MovingFallGraceUntil)
        {
            return; // #2264: a trapdoor, a phase block or a bridge opened under this player — a moving block never hurts
        }

        if (session.StationZeroG || InStationZeroGFallGrace(session))
        {
            return; // #1842: hovering in zero-g construction mode, or dropped to the deck because it was just switched off
        }

        if (session.ReentryFallGrace)
        {
            // #2276: the first landing after sinking back below a planet's atmosphere line — the suit's brake thrusters
            // carried the descent. This landing ends the grace; the next fall counts again.
            session.ReentryFallGrace = false;
            return;
        }

        if (Rules.CreativeFlightFor(p.ModeOverride) || p.Fly)
        {
            // #1838: a suit that can fly never takes a fall. The client's own guard only knows the ACTIVE flight
            // mode (cleared by the double-tap toggle, water and ladders), so a flyer who dropped down a shaft with
            // the mode off reported a real impact — and died of it ("Den Sturz hast du nicht überlebt").
            return;
        }

        float over = intent.ImpactSpeed - SafeFallSpeed();
        over *= 1f - FallProtection(p); // #2110: the boots take a share of the excess before it hurts
        if (over <= 0f)
        {
            return;
        }

        EmitVibration(p.Position, VibrationSource.HardLanding, p.PlayerId); // #2001: a hard landing shakes the sand
        if (DamagePlayer(p, System.Math.Min(120f, over * FallDamagePerSpeed), mitigated: true) <= 0f)
        {
            return; // armour and shield took it all — or nothing hurts here (Sandbox, god mode; #2712)
        }

        if (p.Health <= 0f)
        {
            RespawnPlayer(session, "@srv.death.fall");
        }
        else
        {
            SendPlayerState(session);
        }
    }

    /// <summary>#4421: the refusal for a block of a protected settlement. A player in Sandbox — the world's mode or a
    /// per-player creative override — is told the village stays protected there too: Sandbox frees everything else, so the
    /// plain "This settlement is protected." read like a bug to a player who expected to take everything apart.</summary>
    private string SettlementProtectRefusal(PlayerSession session)
        => Rules.ModeFor(session.State.ModeOverride) == GameMode.Creative
            ? "@srv.protect.settlement_sandbox"
            : "@srv.protect.settlement";

    private void HandleMine(PlayerSession session, MineBlockIntent mine)
    {
        if (session.OtherSide)
        {
            BareHandsOnSound(session, mine); // #3914: over there the mine key only ever works a sound block, never the real world
            return;
        }

        // Longitude wraps: canonicalize X up front so reach, protection, mining progress and the broadcast
        // all agree, whatever lap the client's unbounded transform reported the block from. MUST use THIS
        // world's circumference: the no-arg default (6000) silently mapped every block intent beyond
        // X=6000 onto a column thousands of blocks away on bigger worlds — "cannot mine anything".
        var pos = WorldConstants.CanonicalBlock(new Vector3i(mine.X, mine.Y, mine.Z), _world.Circumference);

        // Outside the legal build band there is no world to touch — drop it without loading/caching a chunk
        // there (a spoofed-Y mining spam would otherwise generate chunks at arbitrary heights). See MinBuildY.
        if (!WithinBuildHeight(pos.Y))
        {
            return;
        }

        // #3199: the reach next — pure arithmetic, while the block read below loads or generates the target chunk on the
        // tick thread. X and Z are free, so a far target used to cost a chunk per intent (a far air cell even a ghost-block
        // heal) before it was refused. Every path below asked for this same reach already: the doors, the fire and the torch.
        if (!WithinReach(session.State, pos))
        {
            Reject(session, "mine", "@out_of_reach");
            return;
        }

        // A player-built door fills an air cell as an entity — mining it removes the door + returns the item.
        if (RemovePlayerDoorAt(session, pos))
        {
            return;
        }

        // #2119: a door the player built into their own parked ship is the ship's — picking it up is a ship edit.
        // #4430: so is a door of their self-built ship, on its construction site or commissioned.
        if (TryPickUpShipDoor(session, pos) || TryTakeSelfBuiltShipDoor(session, pos))
        {
            return;
        }

        // #1746: the client can aim at doors now, so a stamped station / settlement door arrives here as well.
        // It is protected like the wall it sits in — say so, rather than healing a "ghost block" at its air cell.
        if (StampedDoorRefusal(session, pos) is { } doorRefusal)
        {
            Reject(session, "mine", doorRefusal);
            return;
        }

        var current = _world.GetBlock(pos);
        if (current.IsAir)
        {
            // The client aimed at a block here but the server has air — its chunk view is STALE (a ghost block).
            // Heal SILENTLY: the resync sends the corrective BlockChanged + re-streams the chunk, the client's
            // voxel world fixes itself and the held drill simply hits the real block on its next tick. The old
            // "Block is already empty." reject read as "mining is broken" to players and added nothing — the
            // heal is the fix either way. Log the spot so the actual ghost SOURCE can be identified from
            // reports (a SetBlock somewhere that skipped its broadcast).
            if (ResyncStaleChunk(session, pos))
            {
                _log.Warn($"Ghost block healed at {pos.X},{pos.Y},{pos.Z} for '{session.State.Name}' (client saw a block, server has air).");
            }

            return;
        }

        if (HiveHitInGrace(pos, current))
        {
            // #4270: the hive was harvested a moment ago and the button is still held — the hit changes nothing. Answered
            // like a hard block's hit that does not break it yet, with no effort counted: the hive stays standing.
            Send(session, new MiningProgress { X = pos.X, Y = pos.Y, Z = pos.Z, Fraction = 0f });
            return;
        }

        // Hitting a flame stamps it out (#790), and swinging a torch at something flammable sets it alight
        // (#786). Both come BEFORE the protection and mineability checks: fire is not a mineable block, and a
        // torch must be able to light plants it could never mine. Ignition runs its own protection chain.
        if (TryStampOutFire(session, pos, current.Value) || TryTorchIgnite(session, pos, current.Value))
        {
            return;
        }

        if (IsShipBlock(pos))
        {
            // #1710: this guard is about the pad ground the hull stands on, never about the hull — which has
            // not been world blocks since ship-as-object. Saying "ship hull" here sent a builder off writing a
            // feature request for removable doors, because the door she was aiming at answered as a hull.
            Reject(session, "mine", "@srv.mine.ship_pad");
            return;
        }

        // Picking a plant is not vandalism (#626/#628). Settlement and station protection exists so nobody
        // tears down the houses or opens the hull — but a greenhouse is FOOD, and the whole point of it is
        // that the player walks in and harvests. Flora is never structural, and a harvested plant regrows on
        // its bed, so this takes nothing permanent from the settlement. Everything else the greenhouse is made
        // of — glass, beds, frame — stays protected.
        // #4463: the same goes for a layer that comes and goes by itself — weather snow (#4352 lets it settle in a
        // village on purpose) and a festival deposit. It is nobody's build, and the settlement's protection made a drift
        // on a village path impossible to shovel away until it melted.
        bool harvestingPlant = IsFlora(current.Value) || IsTransientDeposit(pos);

        // #2125: the intercity line's stations and pylons are the towns' — protected like them, with a line of their own.
        if (!harvestingPlant && IsIntercityRailBlock(pos) && !IsSettlementBoxBlock(pos))
        {
            Reject(session, "mine", "@srv.protect.rail");
            return;
        }

        // A natural tree inside the box is not the settlement's either (#1659) — see IsSettlementProtected.
        if (!harvestingPlant && IsSettlementProtected(pos, current))
        {
            // #2640: a lodge says whose hut it is (the plants in its plot stay pickable — harvestingPlant above).
            Reject(session, "mine", IsLodgeBlock(pos) && !IsSettlementBoxBlock(pos) && !IsIntercityRailBlock(pos)
                ? LodgeProtectRefusal(pos) // #2681: a pioneer's outpost says "outpost"
                : SettlementProtectRefusal(session));
            return;
        }

        if (!harvestingPlant && IsStationBlock(pos))
        {
            Reject(session, "mine", "@srv.protect.station");
            return;
        }

        // Generation 39: a structure its template protects (a statue, the burger restaurant …) — admins pass.
        if (!harvestingPlant && IsProtectedStructureCell(pos, session.State.IsAdmin))
        {
            Reject(session, "mine", "@srv.protect.structure");
            return;
        }

        // #1830: the Guardian core is breached, not dug out — its column was a bare-hand light block and the
        // one-shot stamp never brought it back once a player had mined it.
        if (IsGuardianCoreProtected(pos))
        {
            Reject(session, "mine", "@srv.protect.core");
            return;
        }

        // #3311: KuBa-W's stone tablets carry the school club's names — nobody digs them out (admins neither).
        if (IsTextMonumentProtected(pos))
        {
            Reject(session, "mine", "@srv.protect.monument");
            return;
        }

        if (IsFactoryProtected(pos, session.State.PlayerId, session.State.IsAdmin))
        {
            Reject(session, "mine", "@srv.protect.factory");
            return;
        }

        if (IsBaseProtected(pos, session.State.PlayerId, session.State.IsAdmin))
        {
            Reject(session, "mine", "@srv.protect.base");
            return;
        }

        if (BasePadBusy(pos))
        {
            Reject(session, "mine", "@srv.basepad.busy"); // #3069: a ship stands on (or holds) this landing pad
            return;
        }

        if (LockedCrateMineRefusal(session, pos) is { Length: > 0 } lockedCrate)
        {
            Reject(session, "mine", lockedCrate); // #3294: an owner-locked crate stays until its owner has emptied it
            return;
        }

        var def = _world.Definition(current);
        if (def is null || !def.Mineable)
        {
            Reject(session, "mine", "@srv.mine.not_mineable");
            return;
        }

        if (session.Spectating && ObserverMineRefusal(pos, def) is { } observerRefusal)
        {
            Reject(session, "mine", observerRefusal); // #3503: an observer never destroys what a crate holds
            return;
        }

        var tool = ActiveTool(session.State);
        bool fist = FistMayBreak(tool, def); // #4621: Hard Survival — the bare fist works on hard blocks too, and it hurts
        if (!fist && !ToolCanMine(tool, def))
        {
            NoteTierGate(session, def);
            Reject(session, "mine", WrongToolReason(session, def));
            return;
        }

        // Powered drills draw suit energy per swing (#796) — the same rule energy weapons follow per shot.
        // An empty suit rejects the swing BEFORE any progress accrues; the basic and diamond drills declare
        // no cost and keep working, so a drained player is never locked out of mining entirely.
        if (tool.EnergyPerUse > 0f)
        {
            if (session.State.SuitEnergy < tool.EnergyPerUse)
            {
                Reject(session, "mine", "@no_energy");
                return;
            }

            session.State.SuitEnergy -= tool.EnergyPerUse;
            SendPlayerState(session);
        }

        // Harder blocks need more drill effort; stronger drills apply more per hit. Soft blocks
        // (mud/dirt) break in one hit; hard ones (stone/metal/ore) take several. Accumulate until break.
        float hardness = System.Math.Max(0.2f, def.Hardness);
        float power = fist ? BareFistRules.Power : SwingMiningPower(tool); // #4542: a preparation and the muscles make the hits come sooner, not stronger
        // Only keep prior progress if it was for THIS same block (else a replaced block starts fresh — B52).
        float prior = _miningProgress.TryGetValue(pos, out var prev) && prev.Block == current.Value ? prev.Progress : 0f;
        float progress = prior + power;
        if (fist && !PayForFistHit(session, progress / hardness))
        {
            return; // #4621: too hurt already — the hit does not count
        }

        if (progress + 0.0001f < hardness)
        {
            _miningProgress[pos] = (current.Value, progress);
            Send(session, new MiningProgress { X = pos.X, Y = pos.Y, Z = pos.Z, Fraction = progress / hardness });
            return;
        }

        if (session.Spectating)
        {
            ObserverBreak(session, pos, def); // #3503: one block, no items, logged
            return;
        }

        var pool = new MaterialPool(_content, session.State, _ship);
        if (tool.MiningRadius > 0)
        {
            BreakAreaColumnAbove(session, pos, tool.MiningRadius, tool, pool); // #2532: the plant on the aimed block first
        }

        if (_world.GetBlock(pos) == current) // a hanging plant aimed at fell with its host above (#2532) — no second yield
        {
            BreakBlockAt(session, pos, def, pool);
        }

        // Powerful drills clear a small area at once.
        if (tool.MiningRadius > 0)
        {
            BreakArea(session, pos, tool.MiningRadius, tool, pool);
        }

        SendInventory(session);

        // #853: whatever found no room is now lying on the ground as a drop packet instead of blocking the
        // swing. One spill call for the whole burst, so an area drill leaves one bundle, not one per cell.
        SpillPoolOverflow(session, pool, pos);
    }

    /// <summary>The poisonous twin of a toxic species' drop (#2038): <c>toxic_&lt;item&gt;</c> when such an item exists
    /// (berries → toxic_berries, every fruit → its toxic counterpart), else the drop itself (fibre is fibre).</summary>
    private string ToxicCounterpart(string item)
        => _content.GetItem("toxic_" + item) != null ? "toxic_" + item : item;

    /// <summary>Breaks one block: clears it, banks its drops in the pool, broadcasts the change,
    /// schedules flora regrowth and advances mining missions. Clears any accumulated mining progress.
    /// <para>
    /// Nothing is ever destroyed here, but nothing is refused either: what the player's inventory (and the
    /// cargo hold, when aboard) cannot take stays in the pool's leftovers, and the caller spills it onto the
    /// ground as a drop packet (#853). Mining used to be refused outright in that situation — correct while
    /// there was no world container to spill into (#600/#607), and pure frustration once there is one.
    /// </para>
    /// <para>A filled transport crate is broken together with the miner's save (#3193, see
    /// <see cref="BreakTransportCrateAndSave"/>): its packed key must reach the database with the record it points at.</para></summary>
    private void BreakBlockAt(PlayerSession session, Vector3i pos, BlockDefinition def, MaterialPool pool)
    {
        if (FilledTransportCrateAt(def, pos) is not null)
        {
            BreakTransportCrateAndSave(session, pos, def, pool);
            return;
        }

        BreakBlockCore(session, session.State.PlayerId, pos, def, pool, null);
    }

    /// <summary>The break itself, with or without a player: a machine (#2055: the auto-drill) mines through the same
    /// path — drops composed the same way, the same wakes and hooks — but banks the yield through <paramref name="bank"/>
    /// and skips the player-only hooks (VEGA, missions, the bed partner).</summary>
    private void BreakBlockCore(PlayerSession? session, string ownerId, Vector3i pos, BlockDefinition def, MaterialPool? pool, System.Action<string, int>? bank)
    {
        if (TryHarvestHive(session, pos, def, pool, bank))
        {
            return; // #4270: a full hive gives its honey and stays standing, empty (GameServerHives)
        }

        var current = _world.GetBlock(pos);
        var (dropTint, dropGlow) = _world.GetModifier(pos); // read the dye/glow BEFORE clearing, to recover it into the drop
        int dropDescriptor = _world.GetShape(pos);
        int dropShape = ShapeCode.ShapeOf(dropDescriptor); // recover the FORM (orientation is re-derived on re-place)
        // Recover the paint design into the drop too — the same round trip dye and form make. Only a LIVE
        // design travels; a wiped one is dropped here so the tombstoned id never rides an item into a stack.
        int dropDesign = ShapeCode.DesignOf(dropDescriptor);
        if (!IsLivePaintDesign(dropDesign))
        {
            dropDesign = 0;
        }

        if (PropShapes.IsStampedForm(def.Key, dropShape))
        {
            // A prop's server-stamped form is not player data — dropping it plain keeps the mined item
            // stacking with crafted ones (a "bed#s01" would never merge with a "bed"). Asking the shared
            // helper rather than comparing against the ONE default matters for the ladder (#909), which is
            // stamped as a wall plate OR a free-standing pole: the pole form would otherwise drop as its own
            // item key, split the stack, and then place as a plate anyway (the ladder item is not shapeable,
            // so a shape suffix on it is ignored at place time).
            dropShape = 0;
        }

        // Work out exactly what this break yields. Nothing here can fail any more: what the player cannot
        // carry ends up on the ground (see SpillPoolOverflow at the call sites), so the block always falls.
        var yield = new List<ItemAmount>();
        // #3084: a festival's pumpkin is a present, not this world's wild species — it always drops the plain fruit, even
        // where the roster made pumpkins toxic (asked before the break strikes the deposit off the ledger).
        bool toxicFloraDrop = IsFlora(current.Value) && !IsFestivalDeposit(pos)
            && _floraSpeciesByBlock.TryGetValue(current.Value, out var toxSp) && toxSp.Toxic;
        // #2209: a bred plant yields what its body parent's form yields (its own toxic twin already applied).
        uint bredSeed = IsBredPlant(current.Value) ? BredSeedAt(pos) : 0;
        var dyedFlower = DyedFlowerYield(def, current.Value, dropTint); // #4012: a dyed flower gives its dyed seed back
        foreach (var drop in dyedFlower ?? (bredSeed != 0 ? BredYield(bredSeed) : def.Drops))
        {
            string item = toxicFloraDrop && dyedFlower is null ? ToxicCounterpart(drop.Item) : drop.Item;
            // #4339: a switched-off lamp ("_off" twin) drops its lit item with the dye it wears, like the lamp itself — and so
            // does a failing one (#4444).
            if ((dropTint != 0 || dropGlow != 0 || dropShape != 0 || dropDesign != 0)
                && _content.GetItem(item)?.PlacesBlock == CrystalNetRules.LightOnKey(FailingLamps.LitKeyOf(def.Key)))
            {
                item = ItemKey.Compose(item, dropTint, dropGlow, dropShape, dropDesign);
            }

            yield.Add(new ItemAmount(item, drop.Count));
        }

        // #1761: a scrap block hands over ONE draw from its weighted table on top of its fixed drops — a hash of
        // the cell and the seed, so placing and breaking the same block on the same cell never yields twice.
        int fixedDrops = yield.Count;
        if (def.RandomDrops is { Count: > 0 } && WeightedDrop.Draw(def.RandomDrops, _meta.Seed, pos.X, pos.Y, pos.Z) is { } lucky)
        {
            yield.Add(lucky);
            fixedDrops++;
        }

        if (IsContainerBlock(def.Key))
        {
            PackTransportCrate(def, pos, yield); // #3098: a transport crate keeps what it holds — packed into its drop
            yield.AddRange(CrateContentsAt(pos)); // a mined crate/wood box hands its stored stacks back too
        }

        // Attribution (issue #490): removing a block is an edit like any other, and it is the one that grief
        // reports are actually about ("someone tore my house down") — so the remover is recorded as the owner.
        // #2201: a mineral sample comes only from a deposit as the world made it — asked before the break itself
        // becomes an edit of this cell. A block a player set here (crystal, salt, a log) is no deposit and no tree.
        bool naturalDeposit = session is not null && !IsFlora(current.Value)
            && (_treeSpeciesByBlock.ContainsKey(current.Value) || def.Drops.Any(d => MaterialOfDrop(d.Item).Length > 0))
            && !_repo.HasPlayerBlockEdits(_world.LocationId, pos, pos);
        var left = LeftByPlant(pos, current); // #4707: a water plant taken out of its bed leaves water, everything else air
        _world.SetBlock(pos, left, owner: ownerId);
        _miningProgress.Remove(pos);
        if (IsContainerBlock(def.Key))
        {
            if (pool is not null) { RemoveCrateContainer(pos, pool); } // mining a crate/wood box returns its stored contents (Task 5 Stage 3b)
        }

        ForgetBlockRegistrations(pos, def); // the beacon's label, the base, the beam pad … (shared with the blaster, #3100)

        // Bank the yield computed above. The crate case already handed its own stacks over in
        // RemoveCrateContainer, so only the block's own drops are added here.
        bool floraHarvest = IsFlora(current.Value);
        // #900: a spore bloom fattens the harvest — the reason to head out INTO the strange weather.
        int bloomBonus = floraHarvest ? WeatherHarvestBonus() : 0;
        if (floraHarvest && session is not null)
        {
            bloomBonus += (int)Shared.Bio.PlayerEffects.Of(session.State.Effects, Shared.Bio.BioEffect.Gathering); // #2202
        }

        foreach (var drop in yield.Take(fixedDrops))
        {
            if (pool is not null) { pool.Add(drop.Item, drop.Count + bloomBonus); } else { bank?.Invoke(drop.Item, drop.Count + bloomBonus); }
            RaiseGameEvent(session, GameEventKeys.ItemGained, ItemKey.Base(drop.Item), drop.Count + bloomBonus); // #2469: e.g. the berry lesson
        }

        if (floraHarvest && fixedDrops > 0 && !IsSapling(current.Value))
        {
            RaiseGameEvent(session, GameEventKeys.HarvestAny, def.Key); // #3023: "bring in sixty plants" — every plant that gave something
        }

        // #2201: what a player breaks also yields a sample of its species (a plant, a tree) or of its deposit (an ore).
        // #3503: not for an observer — the moderation lever yields nothing.
        if (session is not null && !session.Spectating)
        {
            BioOnBlockBroken(session, pos, def, current.Value, bredSeed, naturalDeposit);
        }

        AnnounceEmptied(pos, left);
        if (FurnitureShapes.IsBedBlockKey(def.Key))
        {
            if (session is not null) { ClearBedPartner(session, pos, current, dropDescriptor); } // #1846: a two-cell bed falls as one piece
        }

        if (IsSapling(current.Value))
        {
            ForgetSaplingGrowth(pos); // #1774: a picked sapling is in the pocket, not regrowing
        }
        else if (floraHarvest && ForgetFestivalDeposit(pos))
        {
            // #3006: a festival's plant stays harvested — the deposit is struck off, nothing regrows, the cell is plain air again.
        }
        else if (floraHarvest && dyedFlower is null) // #4012: a picked dyed flower is in the pocket as its seed — nothing regrows
        {
            ScheduleFloraRegrow(pos, current.Value, dropTint); // regrows if the host stays intact — a fruit in its colour (#2038)
        }

        // Wake adjacent fluid so a hole opened in or under a body of water/lava refills — whether the mined
        // block was the fluid itself or a rock/kelp surrounded by it (a finite pool still drains to its last cells).
        if (IsFluid(current.Value) || HasFluidNeighbor(pos))
        {
            OnFluidRemoved(pos);
        }

        OnSupportRemoved(pos); // #1319: a granular block above a mined cell settles down

        if (session is null || session.Spectating)
        {
            return; // a machine's break (#3503: or an observer's): no VEGA, no mission progress, no flowerling grudge
        }

        OnBlockMined(session, def.Key, yield.Take(fixedDrops));
        OnBlockMinedHints(session, def); // #2257: the first crystal tells what crystal can do; #2964: the first find in the backpack
        RaiseGameEvent(session, GameEventKeys.MineAny, def.Key); // #2465: the story-pack steps
        ShipAiOnBlockBroken(session, def.Key); // VEGA context tips (#1077): digging score, by-hand streak, rare-ore learned
        CreaturesOnBlockBroken(session, pos); // #1760: a flowerling that SEES this turns on the miner
        GuardianGiantOnBlockBroken(pos); // #3676: digging at a sleeping guardian giant that can wake wakes it
    }

    /// <summary>Area mining for powerful drills: breaks the mineable, unprotected blocks around a centre.
    /// Neighbours the tool could not mine directly (kind/tier — #797) are left standing, so a future
    /// low-tier area drill cannot sweep up ore above its own tier.</summary>
    private void BreakArea(PlayerSession session, Vector3i center, int radius, ToolProperties tool, MaterialPool pool)
    {
        // Top layer first (#2532): a plant on a cell of the burst is harvested before its ground goes — mined the other
        // way round, the ground's support hook would pop it (wild flora vanishes) before the sweep reached it. The
        // centre column above the aimed block went even earlier (BreakAreaColumnAbove, before the centre itself).
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = radius; dy >= -radius; dy--)
                for (int dz = -radius; dz <= radius; dz++)
                {
                    if (dx == 0 && dy >= 0 && dz == 0)
                    {
                        continue; // done already — a second visit would also scoop up the water a picked plant left (#4707)
                    }

                    BreakAreaCell(session, new Vector3i(center.X + dx, center.Y + dy, center.Z + dz), tool, pool);
                }
    }

    /// <summary>#2532: the burst's cells straight above the aimed block, top first — broken BEFORE the aimed block, so
    /// a plant standing on it is harvested rather than popped by its ground's support hook.</summary>
    private void BreakAreaColumnAbove(PlayerSession session, Vector3i center, int radius, ToolProperties tool, MaterialPool pool)
    {
        for (int dy = radius; dy >= 1; dy--)
        {
            BreakAreaCell(session, new Vector3i(center.X, center.Y + dy, center.Z), tool, pool);
        }
    }

    /// <summary>One cell of an area burst: broken when it is mineable by the tool and nobody's protected block. #4405: the
    /// cell is wrapped onto the world's X range first — a burst at the seam adds its offsets to the canonical aimed cell,
    /// and every message and table after this point (the block change, the regrow cue and timer) must name the one cell.</summary>
    private void BreakAreaCell(PlayerSession session, Vector3i cell, ToolProperties tool, MaterialPool pool)
    {
        var p = WorldConstants.CanonicalBlock(cell, _world.Circumference);
        var b = _world.GetBlock(p);
        if (b.IsAir || IsBreakProtected(p, b, session.State.PlayerId, session.State.IsAdmin)
            || HiveHitInGrace(p, b)) // #4270: a hive the burst just harvested
        {
            return;
        }

        var d = _world.Definition(b);
        if (d is null || !d.Mineable || !ToolCanMine(tool, d))
        {
            return;
        }

        // A full inventory no longer stops the sweep: every block falls and the pool's leftovers
        // are spilled ONCE by the caller, so a burst leaves one ground packet, not one per cell.
        BreakBlockAt(session, p, d, pool);
    }

    /// <summary>#2784: the one protection list for the breaks that cannot answer with a reason — the cells around an
    /// area burst and the crystal drill/laser. It holds the same kinds <see cref="HandleMine"/> refuses one by one (ship
    /// pad, settlement, station, Guardian core, intercity rail, factory, base); each path used to keep its own copy, and
    /// they had drifted: an area burst swept the blocks of a factory next to the aimed one. The settlement rule covers
    /// the intercity line already (<see cref="IsSettlementBlock"/> holds it) but lets a player-built block on it go;
    /// <see cref="HandleMine"/> refuses that one too, and so does this list.</summary>
    private bool IsBreakProtected(Vector3i p, BlockId id, string actorId, bool actorIsAdmin)
        => IsShipBlock(p) || IsSettlementProtected(p, id) || IsStationBlock(p)
           || IsProtectedStructureCell(p, actorIsAdmin) // generation 39: a structure its template protects
           || IsGuardianCoreProtected(p) // #1830
           || IsTextMonumentProtected(p) // #3311: KuBa-W's stone tablets
           || (IsIntercityRailBlock(p) && !IsSettlementBoxBlock(p))
           || IsFactoryProtected(p, actorId, actorIsAdmin)
           || IsBaseProtected(p, actorId, actorIsAdmin)
           || BasePadBusy(p); // #3069: a landing pad that holds a ship

    /// <summary>Test seam for <see cref="IsBreakProtected"/> against the block currently in the cell.</summary>
    public bool BreakProtectedForTest(Vector3i p, string actorId, bool isAdmin = false)
        => IsBreakProtected(p, _world.GetBlock(p), actorId, isAdmin);

    /// <summary>
    /// Banks loot from an event that cannot be refused after the fact — a creature is already dead, a wreck
    /// already burst.
    /// <para>
    /// With a <paramref name="spillAt"/> cell the overflow lands on the ground as a drop packet (#853) and
    /// nothing is lost. Without one — in space, where there is no ground to spill onto — what does not fit is
    /// genuinely gone, so the player is at least TOLD instead of the drop vanishing in silence (the complaint
    /// that started this: "Items futsch"). Prefer a capacity check up front
    /// (<see cref="MaterialPool.CanFit"/>) wherever the action can still be refused.
    /// </para>
    /// </summary>
    private void BankLoot(PlayerSession session, MaterialPool pool, IEnumerable<ItemAmount> drops, Vector3i? spillAt = null, bool creatureLoot = false)
    {
        foreach (var drop in drops)
        {
            pool.Add(drop.Item, drop.Count);
        }

        if (spillAt is { } cell)
        {
            // #1312: a creature's drop spills as an EXPIRING loot packet; everything else (mining, wrecks,
            // machines) keeps the #853 promise and lies there until someone comes back for it.
            SpillPoolOverflow(session, pool, cell, creatureLoot);
            return;
        }

        // Reuses the same rate-limited "your pockets are full" hint as every other overflow site (#600), rather
        // than a second warning channel saying the same thing.
        WarnIfPoolOverflowed(session, pool);
    }

    /// <summary>
    /// Takes the other half of a two-cell bed down with the half that was just mined (#1846), when the partner
    /// cell really holds it (same block, the complementary form, the same yaw — a stray bed half left by a
    /// world edit is not somebody else's bed). The partner yields nothing: the mined half already dropped the
    /// whole bed. Cleared, mirrored and broadcast like any broken block; a legacy one-cell bed has no partner.
    /// </summary>
    private void ClearBedPartner(PlayerSession session, Vector3i pos, BlockId bed, int minedDescriptor)
    {
        if (!FurnitureShapes.TryBedPartnerOffset(minedDescriptor, out int dx, out int dz))
        {
            return;
        }

        var partner = WorldConstants.CanonicalBlock(new Vector3i(pos.X + dx, pos.Y, pos.Z + dz), _world.Circumference);
        if (_world.GetBlock(partner).Value != bed.Value)
        {
            return;
        }

        int partnerDescriptor = _world.GetShape(partner);
        int expected = FurnitureShapes.BedPartnerDescriptor(minedDescriptor);
        if (ShapeCode.ShapeOf(partnerDescriptor) != ShapeCode.ShapeOf(expected)
            || ShapeCode.OrientationOf(partnerDescriptor) != ShapeCode.OrientationOf(expected))
        {
            return;
        }

        _world.SetBlock(partner, BlockId.Air, owner: session.State.PlayerId);
        _miningProgress.Remove(partner);
        BroadcastToWorld(new BlockChanged { X = partner.X, Y = partner.Y, Z = partner.Z, Block = BlockId.AirValue });
        WriteBackStationCell(partner, BlockId.Air);
        if (HasFluidNeighbor(partner))
        {
            OnFluidRemoved(partner);
        }

        OnSupportRemoved(partner);
    }

    private void HandleCraft(PlayerSession session, CraftIntent craft)
    {
        var recipe = _content.GetRecipe(craft.RecipeKey);

        // Epic #4243: nothing is bartered through a recipe any more — vendors sell and buy for credits
        // (GameServerMarketTrade.cs). The content check refuses a recipe with the station "market"; this keeps a hand-made
        // data pack from trading through the craft path all the same.
        if (recipe is null || recipe.Station == CraftingStation.Market)
        {
            Reject(session, "craft", "@srv.craft.unknown_recipe");
            return;
        }

        // Bound the batch size (avoid input*count overflow); a full stack in one order is the useful ceiling.
        int count = System.Math.Clamp(craft.Count, 1, ItemDefinition.DefaultMaxStack);

        // Creative mode: no material/blueprint/station cost — just produce the output.
        if (!Rules.CraftingCostsMaterialsFor(session.State.ModeOverride))
        {
            var freePool = new MaterialPool(_content, session.State, _ship);
            var freeOutputs = recipe.Outputs.Select(o => new ItemAmount(o.Item, o.Count * count)).ToList();

            // Room for the result FIRST, exactly like the paid path below: a free craft that does not fit used
            // to report success and drop the surplus on the floor of a full inventory (#1937).
            if (!freePool.CanFit(freeOutputs))
            {
                CraftFail(session, recipe.Key, "@inventory_full");
                return;
            }

            foreach (var output in freeOutputs)
            {
                freePool.Add(output.Item, output.Count);
            }

            Send(session, new CraftResult { Success = true, RecipeKey = recipe.Key });
            SendInventory(session);
            RaiseGameEvent(session, GameEventKeys.CraftAny, recipe.Key, count); // #2465: a free craft is still a craft
            RaiseGameEvent(session, GameEventKeys.CraftStation, CraftStationArg(recipe.Station), count); // #2481: by station
            return;
        }

        if (!string.IsNullOrEmpty(recipe.RequiredBlueprint) &&
            !session.State.UnlockedBlueprints.Contains(recipe.RequiredBlueprint!))
        {
            CraftFail(session, recipe.Key, "@srv.craft.blueprint_locked");
            return;
        }

        if (!StationAvailable(session.State, recipe.Station))
        {
            // Send a machine-readable token so the client can localize it AND name the exact station
            // the recipe needs (Severin playtest #2: "crafting station not available" while standing at
            // a workbench — meat actually needs a detoxifier). The station enum name maps to the existing
            // "ui.craft.station_<name>" locale keys client-side. #2585: aboard, the token names the ship MODULE instead
            // (a forge built into the cabin is decoration) — see StationMissingReason.
            CraftFail(session, recipe.Key, StationMissingReason(session, recipe.Station));
            return;
        }

        // A factory only produces its own roster (a seeded subset of the factory recipes). The terminal the
        // player stands at decides what's on offer — never every factory recipe.
        if (recipe.Station == CraftingStation.Factory)
        {
            var factory = FactoryTerminalNear(session.State);
            if (factory is null || !factory.Roster.Contains(recipe.Key))
            {
                CraftFail(session, recipe.Key, "@srv.craft.factory_roster");
                return;
            }
        }

        var pool = new MaterialPool(_content, session.State, _ship);
        // #2958: keep the group.
        var scaledInputs = recipe.Inputs.Select(i => new ItemAmount(i.Item, i.Count * count) { Group = i.Group }).ToList();
        if (!pool.Has(scaledInputs))
        {
            // #2585: name what is missing ("Titanium Ore (0/2)") — "Missing materials." left the player guessing.
            CraftFail(session, recipe.Key, MissingMaterialsReason(session, pool, scaledInputs));
            return;
        }

        // Room for the RESULT before anything is consumed. Without this the inputs were removed, the
        // output silently dropped on the floor of a full inventory (MaterialPool.Add's leftover was
        // ignored) and the client was still told Success = true — a player lost crafted glass AND the
        // sand that went into it with 24/24 slots occupied and no ship cargo in reach. Checked against
        // the SCALED outputs so a batch craft that only partly fits is refused as a whole.
        var scaledOutputs = recipe.Outputs.Select(o => new ItemAmount(o.Item, o.Count * count)).ToList();
        if (!pool.CanFit(scaledOutputs))
        {
            // Machine-readable so the client can localize it (same convention as "@need_station:").
            CraftFail(session, recipe.Key, "@inventory_full");
            return;
        }

        pool.Remove(scaledInputs);
        foreach (var output in scaledOutputs)
        {
            pool.Add(output.Item, output.Count);
        }

        Send(session, new CraftResult { Success = true, RecipeKey = recipe.Key });
        SendInventory(session);
        WarnIfPoolOverflowed(session, pool); // #600: outputs that found no room are gone — say so
        OnAchievementCraft(session, recipe);
        RaiseGameEvent(session, GameEventKeys.CraftAny, recipe.Key, count); // #2465: amount = the batch count
        RaiseGameEvent(session, GameEventKeys.CraftStation, CraftStationArg(recipe.Station), count); // #2481: a factory's craft …
    }

    /// <summary>The argument of <see cref="GameEventKeys.CraftStation"/>: the station's name in lower case (#2481) — only
    /// built while a step listens (with no listener a raise is one compare, the string would be wasted).</summary>
    private string CraftStationArg(Shared.Definitions.CraftingStation station)
        => HasGameEventListener(GameEventKeys.CraftStation) ? station.ToString().ToLowerInvariant() : string.Empty;

    /// <summary>
    /// The always-available "Dye"/"Glow" action: turn a held building material into a coloured (and/or
    /// glowing) variant of itself. The output is the same item with the colour encoded in its key
    /// (<see cref="ItemKey"/>), so it stacks separately and, when placed/mined, carries the colour through.
    /// Dyeing is a free 1:1 recolour (no station, no dye item); a glow variant additionally consumes a
    /// luminescent <c>crystal</c> per unit. Only tintable materials qualify.
    /// </summary>
    private void HandleTintCraft(PlayerSession session, TintCraftIntent intent)
    {
        string baseKey = ItemKey.Base(intent.SourceItemKey);
        var item = _content.GetItem(baseKey);
        if (item is null || string.IsNullOrEmpty(item.PlacesBlock))
        {
            CraftFail(session, "tint", "@srv.craft.tint_item");
            return;
        }

        var blockDef = _content.GetBlock(item.PlacesBlock!);
        // #4012: a dyeable seed (the flower seed) takes the colour too — the colour only, never a glow.
        bool dyeOnly = GameContent.IsDyeOnly(item);
        if (blockDef is null || !_content.IsDyeable(item) || (dyeOnly && (intent.Glow & 0xFFFFFF) != 0))
        {
            CraftFail(session, "tint", "@srv.craft.tint_material");
            return;
        }

        int tint = intent.Tint & 0xFFFFFF;
        int glow = intent.Glow & 0xFFFFFF;
        if (tint == 0 && glow == 0)
        {
            CraftFail(session, "tint", "@srv.craft.no_colour");
            return;
        }

        int count = System.Math.Clamp(intent.Count, 1, ItemDefinition.DefaultMaxStack);
        // Preserve any shape/design the source already carried — colouring a shaped or painted block keeps them.
        string output = ItemKey.Compose(baseKey, tint, glow,
            ItemKey.Shape(intent.SourceItemKey), ItemKey.Design(intent.SourceItemKey));

        // Creative mode: no material cost — just produce the coloured material.
        if (!Rules.CraftingCostsMaterialsFor(session.State.ModeOverride))
        {
            var freeTintPool = new MaterialPool(_content, session.State, _ship);
            AddCraftOutput(session, freeTintPool, output, count, intent.Slot);
            Send(session, new CraftResult { Success = true, RecipeKey = "tint" });
            SendInventory(session);
            WarnIfPoolOverflowed(session, freeTintPool); // #600
            RaiseGameEvent(session, GameEventKeys.CraftTint, baseKey, count); // #2465
            return;
        }

        // Consume the chosen source stack (its exact key — recolouring an already-dyed item works too) plus,
        // for a glowing variant, one crystal per unit as the luminescent core.
        var pool = new MaterialPool(_content, session.State, _ship);
        var inputs = new List<ItemAmount> { new ItemAmount(intent.SourceItemKey, count) };
        if (glow != 0)
        {
            inputs.Add(new ItemAmount("crystal", count));
        }

        if (!pool.Has(inputs))
        {
            CraftFail(session, "tint", glow != 0 ? "@srv.craft.need_crystal" : "@srv.craft.missing_material");
            return;
        }

        // The coloured result is a DIFFERENT item key than the source, so it needs room — but the room the
        // consumed source frees up counts (a whole-stack recolour in a full inventory is still a 1:1 swap).
        if (!pool.CanFitAfterRemoving(inputs, new[] { new ItemAmount(output, count) }))
        {
            CraftFail(session, "tint", "@inventory_full");
            return;
        }

        pool.Remove(inputs);
        AddCraftOutput(session, pool, output, count, intent.Slot);
        Send(session, new CraftResult { Success = true, RecipeKey = "tint" });
        SendInventory(session);
        // #600: dyeing PART of a stack needs a fresh slot for the new key, so a full inventory can still lose it.
        WarnIfPoolOverflowed(session, pool);
        RaiseGameEvent(session, GameEventKeys.CraftTint, baseKey, count); // #2465
    }

    /// <summary>
    /// Stores a craft output preferring an explicit personal-inventory slot — the hotbar slot the player
    /// invoked the action on, so a slot-local transform visibly lands in THAT slot instead of the first free
    /// one (or the cargo hold). Falls back to the ordinary pool add for whatever the slot cannot take: slot
    /// out of range (-1 = the legacy behaviour), occupied by a different item, or stack-capacity overflow.
    /// </summary>
    private void AddCraftOutput(PlayerSession session, MaterialPool pool, string output, int count, int slot)
    {
        var inv = session.State.Inventory;
        if (slot >= 0 && slot < inv.SlotCount && count > 0)
        {
            int maxStack = _content.MaxStackOf(output);
            var existing = inv.Slots[slot];
            if (existing is null || existing.IsEmpty)
            {
                int put = System.Math.Min(count, maxStack);
                inv.SetSlot(slot, new ItemStack(output, put));
                count -= put;
            }
            else if (existing.Item == output && existing.Count < maxStack)
            {
                int put = System.Math.Min(count, maxStack - existing.Count);
                existing.Count += put;
                count -= put;
            }
        }

        if (count > 0)
        {
            pool.Add(output, count);
        }
    }

    /// <summary>
    /// The always-available "Shape" action: re-form a held building material into another geometric shape
    /// (sphere, dome, pyramid, ramp, …) that still behaves like a block. The output is the same item with the
    /// shape index encoded in its key (<see cref="ItemKey"/>), preserving any colour the source already
    /// carried, so it stacks separately and carries the form through place/mine. Free 1:1 (no station, no extra
    /// item), like dyeing. Only shapeable materials qualify; <c>Shape == 0</c> re-forms back to a plain cube.
    /// The placement ORIENTATION isn't chosen here — it's derived from the player's facing when the block is set.
    /// </summary>
    private void HandleShapeCraft(PlayerSession session, ShapeCraftIntent intent)
    {
        if (!IsShapeableSource(session, intent.SourceItemKey, "shape"))
        {
            return;
        }

        int shape = intent.Shape;
        if (shape != 0 && !ShapeCode.IsValidShape(shape))
        {
            CraftFail(session, "shape", "@srv.craft.unknown_shape");
            return;
        }

        ApplyShapeExchange(session, intent.SourceItemKey, intent.Count, shape, "shape", intent.Slot);
    }

    /// <summary>Validates that a craft source is a building material that can be re-formed at all — the
    /// shared head of the built-in Shape action and the player-designed form craft (#843).</summary>
    private bool IsShapeableSource(PlayerSession session, string sourceItemKey, string tag)
    {
        var item = _content.GetItem(ItemKey.Base(sourceItemKey));
        if (item is null || string.IsNullOrEmpty(item.PlacesBlock))
        {
            CraftFail(session, tag, "@srv.craft.shape_item");
            return false;
        }

        var blockDef = _content.GetBlock(item.PlacesBlock!);
        if (blockDef is null || !blockDef.Shapeable)
        {
            CraftFail(session, tag, "@srv.craft.shape_material");
            return false;
        }

        return true;
    }

    /// <summary>
    /// The free 1:1 exchange behind every form craft: consume the source stack, hand back the same material
    /// carrying <paramref name="shape"/> in its key, colour preserved. Shared by the built-in Shape action and
    /// the player-designed form craft so the two can never drift apart (inventory-full guard, creative path,
    /// overflow warning, VEGA hooks all live here once).
    /// </summary>
    private void ApplyShapeExchange(PlayerSession session, string sourceItemKey, int intentCount, int shape, string tag, int slot = -1)
    {
        string baseKey = ItemKey.Base(sourceItemKey);

        // Re-forming to the shape the source already has (incl. "cube" on a plain block) is a no-op.
        if (shape == ItemKey.Shape(sourceItemKey))
        {
            CraftFail(session, tag, "@srv.craft.same_shape");
            return;
        }

        int count = System.Math.Clamp(intentCount, 1, ItemDefinition.DefaultMaxStack);
        // Only the form changes — keep whatever colour/design the source carried.
        string output = ItemKey.Compose(baseKey, ItemKey.Tint(sourceItemKey), ItemKey.Glow(sourceItemKey),
            shape, ItemKey.Design(sourceItemKey));

        // A form over several blocks (#1961) is made from as many blocks as it has cells — and gives them back.
        // `count` is how many SOURCE items the player offers: 10 planks make five two-cell wardrobes; one
        // wardrobe turned back into cubes makes two planks. Going from one big form straight to another would
        // leave remainders nobody asked for, so that takes the detour over plain blocks.
        int unitsIn = MaterialUnitsOfShape(ItemKey.Shape(sourceItemKey));
        int unitsOut = MaterialUnitsOfShape(shape);
        if ((unitsIn > 1 || unitsOut > 1) && baseKey != "shape_stencil") // a stencil carries the design, not the material
        {
            ApplyMultiCellExchange(session, sourceItemKey, output, count, unitsIn, unitsOut, shape, tag, slot);
            return;
        }

        // Creative mode: no material cost — just produce the shaped material.
        if (!Rules.CraftingCostsMaterialsFor(session.State.ModeOverride))
        {
            var freeShapePool = new MaterialPool(_content, session.State, _ship);
            AddCraftOutput(session, freeShapePool, output, count, slot);
            Send(session, new CraftResult { Success = true, RecipeKey = tag });
            SendInventory(session);
            WarnIfPoolOverflowed(session, freeShapePool); // #600
            if (shape != 0) RevealShapeAnomalyMemory(session); // forming a non-cube → VEGA's "why we built blocky" memory
            RaiseShapeCrafted(session, baseKey, shape, count);
            return;
        }

        // Free 1:1: consume the exact source stack (re-shaping an already coloured/shaped item works too).
        var pool = new MaterialPool(_content, session.State, _ship);
        var inputs = new List<ItemAmount> { new ItemAmount(sourceItemKey, count) };
        if (!pool.Has(inputs))
        {
            CraftFail(session, tag, "@srv.craft.missing_material");
            return;
        }

        // Same as tinting: the re-formed result carries a different composed key, so it needs room — counting
        // the room the consumed source frees up. A 1:1 transform must never be able to destroy the material.
        if (!pool.CanFitAfterRemoving(inputs, new[] { new ItemAmount(output, count) }))
        {
            CraftFail(session, tag, "@inventory_full");
            return;
        }

        pool.Remove(inputs);
        AddCraftOutput(session, pool, output, count, slot);
        Send(session, new CraftResult { Success = true, RecipeKey = tag });
        SendInventory(session);
        WarnIfPoolOverflowed(session, pool); // #600: same partial-stack trap as dyeing
        if (shape != 0) RevealShapeAnomalyMemory(session); // forming a non-cube → VEGA's "why we built blocky" memory
        RaiseShapeCrafted(session, baseKey, shape, count);
    }

    /// <summary>#2465: the game events of a form craft — <c>craft:shape</c> for every re-form (a free Creative one
    /// included), and <c>insight:shape_noncube</c> when the result is not a cube (the trigger of VEGA's shape memory).</summary>
    private void RaiseShapeCrafted(PlayerSession session, string baseKey, int shape, int count)
    {
        RaiseGameEvent(session, GameEventKeys.CraftShape, baseKey, count);
        if (shape != 0)
        {
            RaiseGameEvent(session, GameEventKeys.InsightShapeNoncube, baseKey);
        }
    }

    /// <summary>The N:1 / 1:N branch of <see cref="ApplyShapeExchange"/> for forms over several blocks (#1961).
    /// Same guards as the 1:1 path: nothing is consumed unless the result fits.</summary>
    private void ApplyMultiCellExchange(PlayerSession session, string sourceItemKey, string output, int offered,
        int unitsIn, int unitsOut, int shape, string tag, int slot)
    {
        if (unitsIn > 1 && unitsOut > 1)
        {
            CraftFail(session, tag, "@srv.shape.multi_to_multi");
            return;
        }

        int consumed, produced;
        if (unitsOut > 1)
        {
            // "Make one" from the crafting menu arrives as an offer of ONE item — for a form over N blocks that
            // means N of them. A whole stack offered from the hotbar becomes as many forms as it holds.
            offered = System.Math.Max(offered, unitsOut);
            produced = offered / unitsOut;
            consumed = produced * unitsOut;
        }
        else
        {
            consumed = offered;
            produced = offered * unitsIn;
        }

        var pool = new MaterialPool(_content, session.State, _ship);
        var outputs = new[] { new ItemAmount(output, produced) };
        if (!Rules.CraftingCostsMaterialsFor(session.State.ModeOverride))
        {
            // Creative / Sandbox: free, but the result still has to fit (#1937).
            if (!pool.CanFit(outputs))
            {
                CraftFail(session, tag, "@inventory_full");
                return;
            }

            AddCraftOutput(session, pool, output, produced, slot);
        }
        else
        {
            var inputs = new List<ItemAmount> { new ItemAmount(sourceItemKey, consumed) };
            if (!pool.Has(inputs))
            {
                CraftFail(session, tag, unitsOut > 1 ? "@srv.shape.needs_blocks" : "@srv.craft.missing_material");
                return;
            }

            if (!pool.CanFitAfterRemoving(inputs, outputs))
            {
                CraftFail(session, tag, "@inventory_full");
                return;
            }

            pool.Remove(inputs);
            AddCraftOutput(session, pool, output, produced, slot);
        }

        Send(session, new CraftResult { Success = true, RecipeKey = tag });
        SendInventory(session);
        WarnIfPoolOverflowed(session, pool);
        if (shape != 0)
        {
            RevealShapeAnomalyMemory(session);
        }

        RaiseShapeCrafted(session, ItemKey.Base(sourceItemKey), shape, produced);
    }

    /// <summary>Fraction of a crafted item's recipe inputs recovered when it is disassembled.</summary>
    private const float DisassemblyRecoveryRate = 0.5f;

    /// <summary>Dismantles one crafted item at a workshop, returning a portion of its recipe components.</summary>
    public void Disassemble(string playerId, string itemKey)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return;
        }

        // Find the crafting recipe that produces this item (so we know what it's made of).
        // Market (barter) recipes are trades, not construction; transmuter recipes synthesise raw ore
        // from matter dust — neither is a built item, so they must not make raw resources look
        // "disassemblable" (else mined ore could be reversed into matter dust + an energy cell).
        // Factory recipes deliberately consume MORE cheap raw than the base recipe, so disassembling
        // a factory-made item must never refund that surplus (craft cheap-bulk → disassemble for more).
        // Campfire recipes are cooking / rendering (char wood → carbon, boil water → salt), not
        // construction — without this exclusion mined and harvested drops that a campfire recipe happens
        // to output would "disassemble" into wood or water at any workbench (#1298).
        RecipeDefinition? recipe = null;
        int perCraft = 1;
        foreach (var r in _content.Recipes.Values)
        {
            if (r.Station is CraftingStation.Transmuter or CraftingStation.Factory or CraftingStation.Campfire)
            {
                continue;
            }

            var output = r.Outputs.FirstOrDefault(o => o.Item == itemKey);
            if (output is not null && r.Inputs.Count > 0)
            {
                recipe = r;
                perCraft = System.Math.Max(1, output.Count);
                break;
            }
        }

        if (recipe is null)
        {
            Reject(session, "disassemble", "@srv.craft.no_disassemble");
            return;
        }

        if (!StationAvailable(session.State, CraftingStation.Workshop))
        {
            Reject(session, "disassemble", "@srv.craft.need_workshop");
            return;
        }

        var pool = new MaterialPool(_content, session.State, _ship);
        if (pool.Count(itemKey) < 1)
        {
            Reject(session, "disassemble", "@srv.misc.no_item");
            return;
        }

        // Work out the salvage first so it can be checked for room BEFORE the item is consumed — otherwise
        // disassembling with a full inventory destroys the item and returns nothing.
        var salvage = new List<ItemAmount>();
        foreach (var input in recipe.Inputs)
        {
            int recovered = (int)System.Math.Floor(input.Count * DisassemblyRecoveryRate / perCraft);
            if (recovered > 0)
            {
                salvage.Add(new ItemAmount(input.Item, recovered));
            }
        }

        // Recipes whose every input floors to zero at the recovery rate (berries, skewers, seeds …) would
        // otherwise consume the item for nothing — refuse up front so the player keeps it (#1298).
        if (salvage.Count == 0)
        {
            Reject(session, "disassemble", "@srv.disassemble.nothing");
            return;
        }

        if (!pool.CanFit(salvage))
        {
            Reject(session, "disassemble", "@inventory_full");
            return;
        }

        pool.Remove(new[] { new ItemAmount(itemKey, 1) });
        foreach (var part in salvage)
        {
            pool.Add(part.Item, part.Count);
        }

        SendInventory(session);
        WarnIfPoolOverflowed(session, pool); // #600: recovered components that found no room are gone
    }

    private void HandleDisassemble(PlayerSession session, DisassembleIntent intent)
        => Disassemble(session.State.PlayerId, intent.ItemKey);

    private void HandleUnlock(PlayerSession session, UnlockBlueprintIntent unlock)
    {
        var bp = _content.GetBlueprint(unlock.BlueprintKey);
        if (bp is null || BlueprintHiddenFor(session, bp)) // #3350: a hidden blueprint is not there yet for this player
        {
            Reject(session, "unlock", "@srv.unlock.unknown");
            return;
        }

        if (session.State.UnlockedBlueprints.Contains(bp.Key))
        {
            Reject(session, "unlock", "@srv.unlock.already");
            return;
        }

        // Research is location-bound to the cockpit (#1074) — the Tech tab used to claim a "lab" that no
        // ship ever had while this handler enforced nothing at all. Free-crafting (Creative) worlds skip it, like crafting does.
        if (Rules.CraftingCostsMaterialsFor(session.State.ModeOverride) && !ResearchAvailable(session))
        {
            Reject(session, "unlock", "@srv.unlock.cockpit");
            return;
        }

        foreach (var pre in bp.Prerequisites)
        {
            if (!session.State.UnlockedBlueprints.Contains(pre))
            {
                Reject(session, "unlock", "@srv.unlock.prerequisite");
                return;
            }
        }

        var pool = new MaterialPool(_content, session.State, _ship);
        if (!pool.Has(bp.UnlockCost))
        {
            Reject(session, "unlock", "@srv.unlock.materials");
            return;
        }

        if (session.State.KnowledgePoints < bp.KnowledgeCost)
        {
            Reject(session, "unlock", "@srv.unlock.knowledge");
            return;
        }

        // Knowledge is a permanent threshold (item 11): it gates the unlock but is never spent — only the
        // research materials are consumed. (Knowledge can also be taught to others without losing any.)
        pool.Remove(bp.UnlockCost);
        CompleteBlueprintUnlock(session, bp); // GameServerMarketBlueprints.cs — shared with a purchase at a counter (#4234)
    }

    /// <summary>The joined session playing under <paramref name="name"/>. Matched case-insensitively and
    /// with surrounding whitespace/quotes ignored, like every other admin-side player lookup
    /// (<c>/where</c>, <c>/builds</c>, <c>/goto</c>, <c>/kick</c>) — an exact-case compare made
    /// <c>/tpp marcel</c> fail for <c>Marcel</c> with a message that read like the player did not exist
    /// (#980).</summary>
    private PlayerSession? FindSessionByName(string? name)
    {
        string wanted = (name ?? string.Empty).Trim().Trim('"').Trim();
        return wanted.Length == 0 ? null : FindJoinedSessionByName(wanted);
    }

    private void CheatLog(PlayerState admin, string message)
    {
        _log.Info($"[CHEAT] Admin {admin.Name} {message}.");
        AdminEventCheat(admin, message); // #3506: the admin view's log keeps every admin action too
    }

    /// <summary>Per-player mode override (#1121): <c>/mode &lt;player&gt; survival|creative|world</c> — the
    /// world admin lets one player play by another mode's rules than the world's (kid = creative flight +
    /// free crafting, parent unchanged). "world" clears the override. Online players only: the override is
    /// applied to the live session and persisted with it.</summary>
    private void AdminSetPlayerMode(PlayerSession session, string? targetName, string? modeArg)
    {
        var target = FindSessionByName(targetName);
        if (target is null)
        {
            Reject(session, "admin", "@srv.mode.usage");
            return;
        }

        PlayerModeOverride? over = (modeArg ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "survival" => PlayerModeOverride.Survival,
            "creative" => PlayerModeOverride.Creative,
            "world" or "none" or "clear" => PlayerModeOverride.None,
            _ => null,
        };
        if (over is null)
        {
            Reject(session, "admin", "@srv.mode.usage");
            return;
        }

        target.State.ModeOverride = over.Value;
        _repo.SavePlayer(target.State);
        CheatLog(session.State, $"set {target.State.Name}'s mode override to {over.Value}");

        // The target's client re-reads its effective rules (mode label, O2 bar, flight) right away; every
        // admin's Character tab re-renders its player-mode rows from the re-broadcast roster.
        foreach (var s in _sessions.Values)
        {
            if (s.Joined && (s == target || s.State.IsAdmin))
            {
                SendRules(s);
            }
        }

        SendPlayerState(target); // CanFly follows the override
        string modeName = Rules.ModeFor(over.Value).ToString();
        Send(target, new ServerMessage
        {
            Text = Localize(target.Locale, over.Value == PlayerModeOverride.None ? "srv.mode.cleared_you" : "srv.mode.set_you")
                .Replace("{mode}", modeName),
        });
        if (target != session)
        {
            Send(session, new ServerMessage
            {
                Text = Localize(session.Locale, "srv.mode.set_admin")
                    .Replace("{player}", target.State.Name)
                    .Replace("{mode}", over.Value == PlayerModeOverride.None ? Rules.GameMode.ToString() : modeName),
            });
        }
    }

    // ---------------- Helpers ----------------

    private bool WithinReach(PlayerState player, Vector3i block)
    {
        // The client aims an 8 m ray FROM THE CAMERA at a block FACE, while this check used to measure the
        // BODY position to the block CENTRE off a move stream that only updates at 10 Hz (unreliable) — three
        // stacked discrepancies (eye offset ~0.8, centre-vs-face up to ~0.87, movement lag ~1) that made
        // legitimate mines bounce with "Out of reach" (2026-06-10 bug). Measure to the nearest point of the
        // block instead — vertically against the player's body segment (anchor-agnostic), X and Z the short way
        // round both seams — with a small slack for the move-stream lag. HandleMove fully trusts the
        // reported position anyway, so this stays a sanity bound, not an anti-cheat wall.
        double dx = System.Math.Abs(WorldConstants.WrapDeltaX((block.X + 0.5) - player.Position.X, _world.Circumference));
        dx = System.Math.Max(0.0, dx - 0.5); // to the near face, not the centre

        double by = block.Y + 0.5;
        double lo = player.Position.Y - 0.5, hi = player.Position.Y + 1.8; // body segment (feet-or-centre anchored)
        double dy = by < lo ? lo - by : by > hi ? by - hi : 0.0;
        dy = System.Math.Max(0.0, dy - 0.5);

        // #2785: the world wraps north–south too, and the client's own reach check (InteractReach) measures Z the short
        // way round; a plain difference refused a block just across the latitude seam.
        double dz = System.Math.Abs(WorldConstants.WrapDeltaZ((block.Z + 0.5) - player.Position.Z, _world.Circumference));
        dz = System.Math.Max(0.0, dz - 0.5);

        const double slack = 1.0; // covers the 10 Hz move-stream trailing the true position while walking
        double max = MaxReach + slack;
        return dx * dx + dy * dy + dz * dz <= max * max;
    }

    /// <summary>Squared distance between two on-planet positions measured the short way round the longitude
    /// seam — every surface proximity check uses this so a creature/door/vendor/container just across X = 0 is
    /// adjacent, not a world away, at this world's size. (Space combat keeps plain distances.)</summary>
    private double WrapDistSq(Vector3f a, Vector3f b) => WorldConstants.WrapDistanceSquared(a, b, _world.Circumference);

    /// <summary>Wrap-aware squared distance from a position to a block cell (the cell's min corner).</summary>
    private double WrapDistSq(Vector3f a, Vector3i b) => WorldConstants.WrapDistanceSquared(a, new Vector3f(b.X, b.Y, b.Z), _world.Circumference);

    private ToolProperties ActiveTool(PlayerState player)
    {
        if (BeamTickTool(player) is { } beamTick)
        {
            return beamTick; // #3898: a held beam's tick runs down the shot's path with the tick's own numbers
        }

        if (DrawShotTool(player) is { } drawShot)
        {
            return drawShot; // #4182: a draw weapon's shot carries the damage and reach of its draw
        }

        int slot = player.SelectedHotbarSlot;
        if (slot >= 0 && slot < player.Inventory.SlotCount && player.Inventory.Slots[slot] is { } stack && !stack.IsEmpty)
        {
            var def = _content.GetItem(stack.Item);
            if (def is { Category: ItemCategory.Tool, Tool: not null })
            {
                // #2206: the values of THIS tool — what the bio lab changed on it rides in its item key.
                return Shared.Bio.ToolMods.Effective(def, stack.Item)!;
            }
        }

        return new ToolProperties { Kind = ToolKind.None, Tier = 0 };
    }

    /// <summary>Delegates to the shared rule (#1686) so the server, the client fluid cursor and the client's
    /// "this block wants a better drill" hint can never disagree about what a tool may break.</summary>
    private static bool ToolCanMine(ToolProperties tool, BlockDefinition block)
        => MiningRules.ToolCanMine(tool, block);

    /// <summary>
    /// The reject token for a swing the held tool cannot land (#1686). The bare "your tool cannot mine this"
    /// left a new player with no move to make — a Machine Housing in the open world simply refused to break
    /// and never said what would work. When the content set has a tool that WOULD break it, the token carries
    /// that tool's name (localized for this session) so the message can name it. Falls back to the old
    /// wording when nothing in the game can break the block at all.
    /// <para>#2525: "not strong enough" is only said for a real tier gate (the right kind of tool, too weak). An empty
    /// hand, a block or a weapon in the hand gets "you need this tool in your hand" instead, and when the player
    /// carries a tool that would do, the message names that one and says where it is: stone refused with a block in
    /// hand used to read "your tool is not strong enough — needs: Basic Drill" while that drill sat in the quick-bar.</para>
    /// </summary>
    private string WrongToolReason(PlayerSession session, BlockDefinition block)
    {
        if (MiningRules.IsTierGate(ActiveTool(session.State), block))
        {
            var stronger = MiningRules.CheapestToolFor(_content, block);
            return stronger is null
                ? "@srv.mine.wrong_tool"
                : "@srv.mine.wrong_tool_named:" + LocalizedName(session.Locale, stronger.NameKey, stronger.Key);
        }

        if (CarriedToolFor(session.State, block) is { } carried)
        {
            return (carried.InQuickBar ? "@srv.mine.need_tool_in_hand_quickbar:" : "@srv.mine.need_tool_in_hand_backpack:")
                   + LocalizedName(session.Locale, carried.Tool.NameKey, carried.Tool.Key);
        }

        var wanted = MiningRules.CheapestToolFor(_content, block);
        return wanted is null
            ? "@srv.mine.wrong_tool"
            : "@srv.mine.need_tool_in_hand:" + LocalizedName(session.Locale, wanted.NameKey, wanted.Key);
    }

    /// <summary>#2525: the first tool in the player's own inventory that would mine <paramref name="block"/> (quick-bar
    /// slots come first, so a tool there wins), with whether it sits in the quick-bar; null when none does. Judged by
    /// the tool's effective values, like <see cref="ActiveTool"/> (#2206: a bio-lab change rides in the item key).</summary>
    private (ItemDefinition Tool, bool InQuickBar)? CarriedToolFor(PlayerState player, BlockDefinition block)
    {
        var slots = player.Inventory.Slots;
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] is not { IsEmpty: false } stack
                || _content.GetItem(stack.Item) is not { Category: ItemCategory.Tool, Tool: not null } def)
            {
                continue;
            }

            if (Shared.Bio.ToolMods.Effective(def, stack.Item) is { } tool && ToolCanMine(tool, block))
            {
                return (def, i < HotbarSlots);
            }
        }

        return null;
    }

    private bool StationAvailable(PlayerState player, CraftingStation station) => StationAvailable(player, _ship, station);

    /// <summary>The station check against an explicit ship (the per-player tick that publishes
    /// <see cref="StationsInReach"/> must not swing the ship cursor around, #1070).</summary>
    private bool StationAvailable(PlayerState player, ShipState ship, CraftingStation station)
    {
        if (station == CraftingStation.Hand)
        {
            return true;
        }

        if (station == CraftingStation.Market)
        {
            return MarketAvailable(player); // a counter in reach (vendor, trading post, the ship's console) — no recipe uses it; the client's menu reads it from StationsInReach
        }

        // Off the ship, a placed workbench/forge enables crafting on a world — base-building (Task 5 Stage 3).
        if (!player.AboardShip)
        {
            return station switch
            {
                CraftingStation.Workshop => NearStationBlock(player, "workbench"),
                CraftingStation.Refinery => NearStationBlock(player, "forge"),
                CraftingStation.Detoxifier => NearStationBlock(player, "detoxifier"),
                CraftingStation.Transmuter => NearStationBlock(player, "matter_forge"),
                CraftingStation.AlgaeTank => NearStationBlock(player, "algae_tank"),
                CraftingStation.Campfire => NearStationBlock(player, "campfire") || NearStationBlock(player, KitchenBath.Stove), // #4340
                CraftingStation.Decontaminator => NearStationBlock(player, "decontaminator"), // #2067
                // A factory's production terminal. The terminal BLOCK is craftable since #1108 (a housing
                // for your own halls), but only a spawned factory structure produces — gate on the structure
                // like HandleCraft's roster check does, not on the block, or the menu lights the Factory tab
                // up for a player-placed terminal that then refuses every recipe (#1265).
                CraftingStation.Factory => FactoryTerminalNear(player) is not null,
                _ => false,
            };
        }

        if (station == CraftingStation.Campfire)
        {
            return HullHoldsStove(player); // #4343: a stove in the hull the player stands in is the cooking place aboard
        }

        var moduleKey = station switch
        {
            CraftingStation.Workshop => "workshop",
            CraftingStation.Refinery => "refinery",
            CraftingStation.Detoxifier => "detoxifier",
            CraftingStation.Transmuter => "transmuter",
            CraftingStation.Decontaminator => "decontaminator", // #2067
            _ => string.Empty,
        };

        return moduleKey.Length > 0 && ship.HasModule(moduleKey);
    }

    /// <summary>True when a placed crafting-station block (workbench/forge) sits within reach of the player,
    /// so they can craft at a base on a world without being aboard the ship (Task 5 Stage 3).</summary>
    private bool NearStationBlock(Shared.State.PlayerState player, string blockKey)
    {
        if (_content.GetBlock(blockKey) is not { } def || def.NumericId.Value == 0)
        {
            return false;
        }

        ushort id = def.NumericId.Value;
        int px = (int)System.Math.Floor(player.Position.X);
        int py = (int)System.Math.Floor(player.Position.Y);
        int pz = (int)System.Math.Floor(player.Position.Z);
        const int reach = 3;
        for (int dx = -reach; dx <= reach; dx++)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dz = -reach; dz <= reach; dz++)
                {
                    if (_world.GetBlock(new Shared.Geometry.Vector3i(px + dx, py + dy, pz + dz)).Value == id)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the player can use a market (barter) trade station — either the ship's trade console
    /// (aboard) or standing next to a settlement vendor.
    /// </summary>
    private bool MarketAvailable(PlayerState player)
        => player.AboardShip || NearSettlementVendor(player) || NearSpaceStationVendor(player)
           || NearLandedTraderPilot(player) // P3: barter with a peaceful trader landed on a planet surface
           || NearBaseVendor(player) // #1865: the trading post at home, staffed by a resident
           || NearBaseGuestMerchant(player) // #2602: a travelling merchant visiting the base
           || NearVendorNpc(player); // #2626: beside any vendor — the reach the client keeps its trade screen bound to

    private void SaveAll()
    {
        // One transaction for the whole save: every player + ship + metadata commits once instead of paying a
        // separate WAL commit per row (which scales with the player count and stalls the tick thread).
        _repo.RunInTransaction(() =>
        {
            foreach (var session in _sessions.Values)
            {
                if (!session.Joined)
                {
                    continue;
                }

                SaveFleet(session); // each player's own ships; also refreshes the fleet index on their state
                session.State.LastSeenUtc = WallUtcNowIso(); // #2595: online right now — "last seen" stays current
                SavePlayerRecord(session); // #3503: an invisible admin is saved at the admin mode's entry point
            }

            CheckpointLootPackets(); // #1367: expiring drop packets carry their exact age across a shutdown
            FlushBioRegister(force: true); // #2201: the species register rides with every save
            FlushFloatingSalvage();        // #2748: floating space salvage, atomic with the cargo saved above
            FlushDerivedStations();        // #3613: the giant wrecks' coalesced changes — never lost on a clean stop
            FlushMarketLedger(force: true); // #4230: the shared market's stock and purses, atomic with the wallets above
            _repo.SaveMetadata(_meta);
        });
    }

    /// <summary>Auto-saves at a natural checkpoint (landing on a body, docking a station) so the player's
    /// per-planet position is captured there, not only on the autosave timer / an explicit save.</summary>
    private void CheckpointSave(string reason)
    {
        SaveAll();
        _log.Info($"Checkpoint save ({reason}).");
    }

    /// <summary>Player chat (requires a radio; length-capped + rate-limited). Reach depends on the best radio
    /// tier held: comm_radio = same world, system_radio = same star system, galaxy_radio = the whole game.</summary>
    private void HandleChat(PlayerSession session, ChatIntent chat)
    {
        string text = (chat.Text ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return;
        }

        // Debug snapshot command — captured + persisted for the dev; works without a comm radio. Rate-limit it
        // like chat so it can't be spammed to write a dev snapshot per packet (disk/log growth).
        if (text.StartsWith("/bump", System.StringComparison.OrdinalIgnoreCase))
        {
            if (!TakeChatSlot(session))
            {
                return; // rate limit (#3187: one slot clock for every chat line and command — GameServerChatThrottle.cs)
            }

            HandleBump(session, text.Length > 5 ? text.Substring(5).Trim() : string.Empty);
            return;
        }

        // Paint moderation v1 (#821): "/reportpaint" flags the nearest painted block for operator review.
        // Like /bump it is intercepted before the radio gate — reporting must not require any equipment.
        // NOT "/report": that is the client-side PLAYER report to the worlds portal (ReportChatCommand).
        if (text.Equals("/reportpaint", System.StringComparison.OrdinalIgnoreCase))
        {
            if (!TakeChatSlot(session))
            {
                return; // rate limit
            }

            HandlePaintReport(session);
            return;
        }

        // World textures (#1958): "/reporttexture <key>" — any player may flag one.
        if (text.StartsWith("/reporttexture", System.StringComparison.OrdinalIgnoreCase)
            && (text.Length == 14 || text[14] == ' '))
        {
            if (!TakeChatSlot(session))
            {
                return; // rate limit
            }

            HandleWorldTextureReport(session, text.Length > 14 ? text.Substring(15) : string.Empty);
            return;
        }

        // The same for player-designed forms (#843) — geometry can be just as rude as a painting.
        if (text.Equals("/reportshape", System.StringComparison.OrdinalIgnoreCase))
        {
            if (!TakeChatSlot(session))
            {
                return; // rate limit
            }

            HandleCustomShapeReport(session);
            return;
        }

        // Posters (#4144) — a photo on a wall can be anything; any player may flag the one next to them.
        if (text.Equals("/reportposter", System.StringComparison.OrdinalIgnoreCase))
        {
            if (!TakeChatSlot(session))
            {
                return; // rate limit
            }

            HandlePosterReport(session);
            return;
        }

        // Signs (#4249) — a sign's text passed the chat screen, but a screen misses things; anyone may flag the one nearby.
        if (text.Equals("/reportsign", System.StringComparison.OrdinalIgnoreCase))
        {
            if (!TakeChatSlot(session))
            {
                return; // rate limit
            }

            HandleSignReport(session);
            return;
        }

        // Reporting a PLAYER (#1222). Intercepted here for the same reason as the two above: a report must
        // not require equipment. On an official world a client with a portal account posts to the portal and
        // never reaches this — this is the path for everyone else, above all an arcade guest, whose only
        // identity is the install id that came with their join. It also sits ABOVE the mute check on
        // purpose: a paused chat must never take away the way to ask for help.
        if (text.Equals("/report", System.StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("/report ", System.StringComparison.OrdinalIgnoreCase))
        {
            if (!TakeChatSlot(session))
            {
                return; // rate limit
            }

            HandlePlayerReport(session, text.Substring("/report".Length).Trim());
            return;
        }

        // #3507/#3508: "/r Text" answers in the direct chat, "/admin Text" calls an admin — before the radio gate and the mute
        // check for the same reason as /report (the call for help must always get through; /r applies the mute itself).
        if (TryHandleAdminChatCommand(session, text))
        {
            return;
        }

        // A pasted build share code would be silently cut to garbage by the chat cap — and a chat line
        // cannot be copied back out anyway. Refuse it with a pointer to the blueprint tool's clipboard
        // flow instead of truncating (#1154).
        if (text.Length > 200 && text.StartsWith("BBTS1-", System.StringComparison.Ordinal))
        {
            Send(session, new ServerMessage { Text = "@srv.chat.code_too_long" });
            return;
        }

        if (text.Length > 200)
        {
            text = text.Substring(0, 200);
        }

        // Strip control characters (CR/LF/tab/ANSI/NUL) before the line is broadcast verbatim to other
        // players — otherwise a client could inject newlines/escape sequences into everyone's chat UI.
        text = StripControlChars(text);
        if (text.Length == 0)
        {
            return;
        }

        // Observers are silent by default (issue #487): an invisible admin whose chat line pops up in the
        // channel is no longer invisible. "/say Text" is the deliberate way to speak.
        if (session.Spectating)
        {
            const string sayPrefix = "/say ";
            if (!text.StartsWith(sayPrefix, System.StringComparison.OrdinalIgnoreCase))
            {
                Send(session, new ServerMessage { Text = "@srv.obs.muted" });
                return;
            }

            text = text.Substring(sayPrefix.Length).Trim();
            if (text.Length == 0)
            {
                return;
            }
        }

        if (!HasAnyRadio(session) && !session.Spectating)
        {
            // #2567: a radio in the backpack, on the quick-bar or in the hold does nothing until it is worn — say so,
            // instead of claiming the player has no radio while one sits in their hand.
            Reject(session, "chat", CarriesUnwornRadio(session) ? "@srv.misc.radio_not_worn" : "@srv.misc.need_radio");
            return;
        }

        if (!TakeChatSlot(session))
        {
            return; // rate limit
        }

        // Anti-spam (#1208). The 700 ms limit above stops a held key; these two sliding windows stop a
        // burst of distinct lines and someone who keeps tripping the content filter. An auto-muted
        // sender's lines never reach the channel — they are told once, and the operator is pinged.
        if (ChatMuted(session) || NoteChatLine(session))
        {
            return;
        }

        // Content screening (#1207): slurs/hate terms drop the line, profanity and personal data are masked,
        // watch-list hits ping the operator. Sits AFTER the rate limit so a dropped line still spends the
        // sender's chat slot, and after every slash command so commands are never "filtered".
        if (ScreenChatLine(session, text) is not { } relayed)
        {
            return;
        }

        text = relayed;

        // Keep the line as report evidence (#1222) — RAM only, twenty lines per session, and the only copy
        // that ever leaves the process is the excerpt inside a report someone actually filed.
        NoteChatLineForEvidence(session, text);

        string sender = string.IsNullOrEmpty(session.State.Name) ? "Pilot" : session.State.Name;
        // Reach follows the sender's best radio tier (world / system / galaxy), not a flat game-wide broadcast.
        SendToRadioAudience(
            session,
            new ChatMessage { Sender = sender, SenderId = session.State.PlayerId, Text = text }, // #1209: mute keys on the id
            DeliveryMode.ReliableOrdered);
        RaiseGameEvent(session, GameEventKeys.ChatSent); // #2482: the "Together" course
    }

    internal const double VoiceFrameBurst = 15.0; // #3048: 300 ms of 20 ms frames — one tick's worth plus a stall
    private const double VoiceFramesPerSecond = 60.0;

    /// <summary>Live voice relay (opt-in). A thin, opaque forwarder: the server never decodes the Opus payload —
    /// it stamps the speaker's id and relays the frame to the same tiered radio audience as text chat (world /
    /// system / galaxy by the best radio held), sent Unreliable for lowest latency. Gated on the same radio
    /// requirement as chat; silently dropped when voice is disabled or the player holds no radio (the client is
    /// told voice is available via <see cref="ServerRules.VoiceChatEnabled"/>, so it should not be sending).</summary>
    private void HandleVoice(PlayerSession session, VoiceFrame frame)
    {
        if (!_config.VoiceChatEnabled || frame.Opus is not { Length: > 0 } || !HasAnyRadio(session))
        {
            return;
        }

        // Cap a single frame so a malicious client can't relay huge payloads to the whole audience. ~20 ms of
        // Opus is well under 1 KB even at high bitrate; 4 KB is a generous ceiling.
        if (frame.Opus.Length > 4096)
        {
            return;
        }

        // Per-speaker frame-rate cap before the 1→N audience fan-out. Real voice is ~50 frames/s (20 ms
        // each); 60/s is generous. Without it a client could flood frames as fast as the socket allows,
        // each amplified to the whole radio audience (audit 2026-07-05). #3048: a token bucket, not a "next
        // frame at" gate — _uptime only moves once per tick, so a gate let one frame per tick through (15 of 50).
        var t = session.Throttles;
        t.VoiceBudget = System.Math.Min(VoiceFrameBurst, t.VoiceBudget + (System.Math.Max(0, _uptime - t.VoiceRefilledAt) * VoiceFramesPerSecond));
        t.VoiceRefilledAt = _uptime;
        if (t.VoiceBudget < 1.0)
        {
            return;
        }

        t.VoiceBudget -= 1.0;
        frame.FromPlayerId = session.State.PlayerId; // authoritative sender id (don't trust the client's field)
        SendToRadioAudienceExcept(session, frame, DeliveryMode.Unreliable);
    }

    private void Reject(PlayerSession session, string action, string reason)
    {
        if (!BeamTickRefused(session, reason)) // #3898: a held beam's refused tick is said now and then, not four times a second
        {
            Send(session, new ActionRejected { Action = action, Reason = reason });
        }
    }

    /// <summary>Seconds between two "backpack full" toasts for one player (#600).</summary>
    private const double InventoryFullHintCooldown = 8.0;

    /// <summary>
    /// Tells the player when a pool could not store everything it was handed (#600). Mined drops and craft
    /// outputs used to vanish without a word once both the 24 inventory slots and the cargo hold were full —
    /// the block broke, and nothing arrived. Throttled per player, because one drill swing can overflow on a
    /// dozen blocks at once. The token is localized client-side (<c>GameBootstrap.ServerMessageText</c>), so
    /// the player reads it in their own language rather than the server's.
    /// </summary>
    private void WarnIfPoolOverflowed(PlayerSession session, MaterialPool pool)
    {
        if (pool.Overflow <= 0 || _uptime < session.Throttles.NextInventoryFullHintAt)
        {
            return;
        }

        session.Throttles.NextInventoryFullHintAt = _uptime + InventoryFullHintCooldown;
        Send(session, new ServerMessage { Text = "@inventory_full" });
    }

    private void CraftFail(PlayerSession session, string recipeKey, string reason)
        => Send(session, new CraftResult { Success = false, RecipeKey = recipeKey, Reason = reason });

    private void SendPlayerState(PlayerSession session)
    {
        var p = session.State;
        Send(session, new PlayerStateUpdate
        {
            PlayerId = p.PlayerId,
            X = p.Position.X,
            Y = p.Position.Y,
            Z = p.Position.Z,
            Yaw = p.Yaw,
            Pitch = p.Pitch,
            Health = p.Health,
            Oxygen = p.Oxygen,
            SuitEnergy = p.SuitEnergy,
            Hunger = p.Hunger,
            AboardShip = p.AboardShip,
            InEva = p.InEva,
            AboveAtmosphere = p.AboveAtmosphere,
            SuitClimateActive = p.SuitClimateActive,
            Exposure = p.Exposure,
            ExposureActive = session.Hazards.ExposureActive,
            ExposureHot = session.Hazards.ExposureHot,
            Uneasy = session.Hazards.MoodUneasy,
            LifeSupportSource = p.LifeSupportSource,
            StationName = CurrentStationName(p.PlayerId, session),
            AiCoreTier = VegaCoreTier(session),
            InSpeeder = p.InSpeeder,
            InTrain = p.InTrain, // #2113
            TrainSeat = p.TrainSeat,
            Spectating = session.Spectating || session.Respawn.Fallen, // #3765: the fallen fly the observer's camera
            Role = (byte)p.Role, // #3503: the client learns its own role (self only, never in the presence)
            AdminMode = session.Admin.Mode,
            AdminModeAvailable = AdminModeAvailableFor(session),
            // A creative world lets everybody fly; a per-player Creative override (#1121) grants it too;
            // /fly keeps working as the per-player admin cheat.
            CanFly = Rules.CreativeFlightFor(p.ModeOverride) || p.Fly,
            StationZeroG = session.StationZeroG, // #1842: chosen float on a player station (session-only)
            Effects = DumpEffects(p), // #2202
            Shield = p.Shield,
            Stealthed = p.Stealthed, // #2291: the own cloak (others see it through the presence)
            ReturnToShipCooldownSeconds = ReturnToShipCooldownLeft(session), // #2286: the pause menu greys its button
            ReturnToShipFightSeconds = (float)ReturnToShipFightLeft(session), // #2559: … and counts a fight down on it
            LastHitFromX = session.Sync.LastHitFrom.X, // #2564: who hurt the player last — the HUD marker points at them
            LastHitFromY = session.Sync.LastHitFrom.Y,
            LastHitFromZ = session.Sync.LastHitFrom.Z,
            LastHitEntityId = session.Sync.LastHitEntityId,
            LastHitSeq = session.Sync.LastHitSeq,
        });
    }

    /// <summary>Resolves the friendly (system, planet) names for the currently active world (the Active
    /// cursor's location), so per-world init/tick label the right body even with several worlds resident.</summary>
    private (string System, string Planet) ActiveLocationNames()
        => LocationNamesFor(_worlds.Active?.LocationId ?? _meta.ActiveLocationId);

    /// <summary>Resolves the friendly (system, planet) names for any body id — resident or not (#1567: a bump
    /// filed in flight right after a hyperjump describes a body that has never been loaded). A boarded station's
    /// <c>station:&lt;id&gt;</c> world resolves to its station body (#1856): the station's system, the station's
    /// name. Falls back to the active world's planet type for locations the galaxy does not carry (ship interiors).</summary>
    private (string System, string Planet) LocationNamesFor(string locationId)
    {
        if (ResolveLocationBody(locationId) is { } body)
        {
            return (StarSystemAt(locationId)?.Name ?? string.Empty, body.Name);
        }

        return (string.Empty, _worlds.Active?.PlanetType ?? _meta.DefaultPlanetType);
    }

    /// <summary>The star system a body id sits in (#3123: the star colour keys on it), or null for a location the galaxy
    /// does not carry (a ship interior).</summary>
    private StarSystem? StarSystemAt(string locationId)
    {
        if (ResolveLocationBody(locationId) is not { } body)
        {
            return null;
        }

        // A player station's system is its HOST body's (like RelaySystemOf): the star-map entry can sit under
        // the save's default system on multi-world servers.
        string systemId = ResolveLocationHostBody(locationId)?.SystemId ?? body.SystemId;
        return _galaxy.Systems.FirstOrDefault(s => s.Id == systemId);
    }

    private void SendStarMap(PlayerSession session)
    {
        var systems = _galaxy.Systems.Where(sys => !SystemHiddenFor(session, sys.Id)).Select(sys => new NetStarSystem // #2506, #3357: per player
        {
            Id = sys.Id,
            Name = StarMapSystemName(session, sys), // #3357: a pack system in the player's language
            MapX = sys.MapX,
            MapY = sys.MapY,
            Bodies = sys.Bodies.Select(b => ToNetBody(b, session)).ToArray(),
            Tier = FrontierTierOf(sys.Id), // #1122: the star map tags frontier systems
            StarColor = StarColorOf(sys), // #1604/#3123: the same star the sky and the ship interior show
        }).Select(sys => WithPlaceNames(sys, session.State)).ToArray(); // #2952: this player's own names, theirs alone

        var players = StarMapPlayersFor(session); // #3052: no observer but oneself; #3905: nobody who is over there (GameServerOtherSide.Visibility.cs)

        // This player's own progression: bodies landed on + systems entered. The body/system the player is
        // currently on always counts (covers legacy saves + the very first spawn before anything was marked).
        var landed = new HashSet<string>(session.State.LandedBodies);
        var known = StarMapKnownSystems(session); // #3997: on a hidden map the allies' entered systems too
        // #1856: aboard a station the location id is the station's WORLD (`station:<id>`); the map speaks body ids,
        // so resolve it — "you are here" then lands on the station body and the client can find its system.
        var hereBody = ResolveLocationBody(session.CurrentLocationId);
        if (hereBody is not null)
        {
            landed.Add(hereBody.Id);
            if (!string.IsNullOrEmpty(hereBody.SystemId))
            {
                known.Add(hereBody.SystemId);
            }
        }

        Send(session, new StarMapData
        {
            Systems = systems,
            ActiveLocationId = hereBody?.Id ?? session.CurrentLocationId,
            Players = players,
            LandedBodyIds = landed.ToArray(),
            KnownSystemIds = known.ToArray(),
            MyStationBodyIds = MyStationBodyIds(session.State.PlayerId), // bodies the player has a station orbiting
            MyBases = MyBaseList(session.State.PlayerId, session.Locale),                // bodies the player has founded a base on
            Wormholes = WormholesFor(session, hereBody?.SystemId),           // #2242: the rifts they can see, and where the known ones lead
        });
    }

    /// <summary>Refreshes the shared star map for every joined player (e.g. after a station is renamed).</summary>
    private void BroadcastStarMap()
    {
        foreach (var s in _sessions.Values.Where(s => s.Joined))
        {
            SendStarMap(s);
        }
    }

    /// <summary>Records that a player has physically arrived ON a body — marks it landed (a quick-travel
    /// target) and its system known (its bodies + mini map revealed on the travel screen). Persisted.
    /// <paramref name="silent"/> books the arrival without any effect (#2493: a visible admin's <c>/goto</c>), like an
    /// observer's.</summary>
    private void MarkArrivedOnBody(PlayerSession session, string bodyId, bool silent = false)
    {
        var body = _galaxy?.FindBody(bodyId);
        if (body == null)
        {
            return;
        }

        // An invisible observer (#2460, N1) — or an admin's /goto (#2493) — is booked as having been there, so a later
        // rejoin or a real landing on this body counts nothing either, but leaves no trace in the shared world: no story
        // points, no frontier growth, no achievements, no knowledge.
        if (session.Spectating || silent)
        {
            // #3502: the invisible admin mode books nothing at all — its save is the entry point, so no rejoin ever lands
            // here, and a body only watched must not become a quick-travel target or a known system of the admin's own play.
            if (session.Admin.Mode != AdminModes.Invisible)
            {
                session.State.LandedBodies.Add(body.Id);
                if (!string.IsNullOrEmpty(body.SystemId))
                {
                    session.State.KnownSystems.Add(body.SystemId);
                }
            }

            SendExploredMap(session, body.Id);
            return;
        }

        // Only the FIRST arrival on a body counts toward the explorer achievements — hopping back and forth
        // between two planets must not farm them.
        if (session.State.LandedBodies.Add(body.Id))
        {
            OnAchievementVisit(session);
            RecordPlaceDiscovery(session, body); // #1113: a "Places" Codex entry + the knowledge grant
            RaiseGameEvent(session, GameEventKeys.VisitBody, body.Id); // #2465 (the join's spawn body raises nothing)
            if (body.Kind is CelestialKind.Planet or CelestialKind.Moon or CelestialKind.AsteroidField)
            {
                RaiseGameEvent(session, GameEventKeys.VisitWorld, body.Id); // #2469: the landing lesson (a station is no world)
            }
        }

        bool firstEntry = !string.IsNullOrEmpty(body.SystemId) && session.State.KnownSystems.Add(body.SystemId);
        if (firstEntry)
        {
            OnSystemMapped(session, body.SystemId);
        }

        ChartOnArrival(session, body.SystemId, firstEntry, jumped: false); // #3997: the hidden star map's neighbours
        SendExploredMap(session, body.Id); // #1113: the remembered fog for this body's planet map
    }

    /// <summary>Records that a player has entered a star system in flight (a hyperjump arrival) — reveals
    /// the system's bodies + mini map on the travel screen, without marking any body landed. Persisted.</summary>
    private void MarkSystemKnown(PlayerSession session, string systemId)
    {
        bool firstEntry = !string.IsNullOrEmpty(systemId) && session.State.KnownSystems.Add(systemId);
        if (session.Spectating)
        {
            return; // booked, nothing more — see MarkArrivedOnBody (#2460, N1)
        }

        if (firstEntry)
        {
            OnSystemMapped(session, systemId);
        }

        ChartOnArrival(session, systemId, firstEntry, jumped: true); // #3997: neighbours, and the radar array's finds
    }

    /// <summary>A player's first arrival in a star system: the explorer achievements, a story milestone and the
    /// frontier check. The very first system a player knows is their spawn system and maps nothing new — like the
    /// spawn world in <c>RecordPlaceDiscovery</c>, it pays no story points (#2460, N4): every fresh identity used to
    /// add +2 to the shared arc on joining, so on an arcade world the third guest already revealed a beat, and the
    /// beat's knowledge read the newcomer as a veteran.</summary>
    private void OnSystemMapped(PlayerSession session, string systemId)
    {
        OnAchievementVisitSystem(session); // "System Hopper" / "Starfarer" (#1102)
        if (session.State.KnownSystems.Count > 1)
        {
            RecordStoryMilestone(); // a new star system mapped → story milestone (P3)
            RaiseGameEvent(session, GameEventKeys.VisitSystem, systemId); // #2465: never the spawn system
        }

        MaybeGrowGalaxy(session, systemId); // #1123: reaching the edge pushes the frontier out
    }

    /// <summary>Projects a galaxy body to its network form, including its fixed-landing-pad capacity + how many
    /// pads are currently free (item 38) so the star map can flag a full body. Non-surface bodies have 0 pads.
    /// The free count is AS SEEN BY the receiver (#999): their own in-space reservation doesn't count against
    /// them, matching the pad chooser (#977) and the landing itself.</summary>
    private NetBody ToNetBody(BlocksBeyondTheStars.Shared.World.CelestialBody b, PlayerSession receiver)
    {
        int total = string.IsNullOrEmpty(b.PlanetType) ? 0 : PadCountFor(b.Id, b.PlanetType!, b.Kind);
        return new NetBody
        {
            Id = b.Id,
            Name = StarMapBodyName(receiver, b), // #3902, #3969: a cruiser's wreck and a fixed body in the receiver's language
            Kind = b.Kind.ToString(),
            PlanetType = b.PlanetType,
            Status = b.Status.ToString(),
            OwnerName = b.Kind == CelestialKind.SpaceStation ? StationOwnerName(b.Id) : string.Empty,
            Purpose = b.Kind == CelestialKind.SpaceStation ? StationPurposeOf(b.Id) : string.Empty,
            SystemX = b.SystemX,
            SystemY = b.SystemY,
            SystemZ = b.SystemZ,
            OrbitPeriodDays = b.OrbitPeriodDays,
            ParentId = b.ParentId,
            SizeBias = b.SizeBias, // #549: the archetype size bias (already part of Circumference; an older client reads it)
            Circumference = WorldCircumferenceOf(b), // #2691: the client sizes every view of this body from THIS value
            VisibleDiameter = b.Fixed?.VisibleDiameter ?? 0f, // #3970: a fixed drawn size (Sol's giants), else 0 = from Circumference
            Landscape = (int)LandscapeOfBody(b), // #4556: the map names it before landing
            RingSeed = b.RingSeed, // #596: 0 = no rings; the client renders the ring system from this
            PadsTotal = total,
            PadsFree = total > 0 ? FreePadCount(b.Id, total, receiver.State.PlayerId) : 0,
            Salvaged = b.Kind == CelestialKind.Wreck && IsWreckSalvaged(b.Id), // #2354: nothing left to carve there
        };
    }

    /// <summary>World admins additionally get the online players' mode overrides, feeding the Character-tab rows (empty
    /// for everyone else).</summary>
    private (string[] Names, string[] Values) OnlineModeRows(PlayerSession session)
    {
        if (!session.State.IsAdmin)
        {
            return (System.Array.Empty<string>(), System.Array.Empty<string>());
        }

        // #3504: an observer is not on the roster — it is the player list of an admin who may be no observer at all
        var online = _sessions.Values.Where(s => s.Joined && !s.Spectating).OrderBy(s => s.State.Name).Take(24).ToList();
        return (online.Select(s => s.State.Name).ToArray(), online.Select(s => s.State.ModeOverride.ToString()).ToArray());
    }

    private void SendRules(PlayerSession session)
    {
        var r = Rules;
        // The mode + its derived switches are the receiver's EFFECTIVE ones (#1121): a per-player override
        // makes the kid's client read "Creative" (and hide the O2 bar) while the world stays Survival.
        var over = session.State.ModeOverride;
        var (modeNames, modeValues) = OnlineModeRows(session);
        Send(session, new ServerRules
        {
            GameMode = r.ModeFor(over).ToString(),
            Pvp = r.Pvp.ToString(),
            FriendlyFire = r.FriendlyFire ? "On" : "Off", // #2972 (empty = a server without on-foot PvP)
            AggressiveAliens = r.AggressiveAliens.ToString(),
            EnvironmentalHazards = r.EnvironmentalHazards.ToString(),
            DeathPenalty = r.DeathPenalty.ToString(),
            KeepInventoryOnDeath = r.KeepInventoryOnDeath,
            KeepShipOnDeath = r.KeepShipOnDeath,
            OxygenEnabled = r.OxygenEnabledFor(over),
            OxygenDrainPerSecond = r.OxygenEnabledFor(over) ? r.OxygenDrainPerSecond : 0f, // #4535
            AdminCheatsActive = r.CheatsAllowed,
            CreatureAbundance = r.CreatureAbundance.ToString(),
            PlanetEnemies = r.PlanetEnemies.ToString(),
            SpaceNpcEnemies = r.SpaceNpcEnemies.ToString(),
            AlienUfos = r.AlienUfos.ToString(),
            Bandits = r.Bandits.ToString(),
            FootHostiles = r.GameMode == GameMode.Survival ? "On" : "Off", // #4668: the WORLD's mode, whatever the receiver's own is
            InstantTravel = r.InstantTravel,
            AutoAim = r.AutoAim,
            StarterTeleporter = r.StarterTeleporter,
            ReturnToShip = r.ReturnToShip ? "On" : "Off", // #2286 (empty = a server without the rule)
            MachineCatchUpMinutes = r.MachineCatchUpMinutes, // #2269
            BasesPerWorld = r.BasesPerWorld, // #2996
            BaseYieldPercent = r.BaseYieldPercent, // #2999
            WorldTextures = r.WorldTextures ? "Admins" : "Off",
            Posters = r.Posters.ToString(),
            PostersAllowed = MayHangPosters(session), // #4144
            Signs = r.Signs.ToString(), // #4249
            SignsAllowed = MayPutUpSigns(session),
            FrontierDanger = r.FrontierDanger,
            BaseVisitors = r.BaseVisitors,
            FriendlyVisitors = r.FriendlyVisitors ? "On" : "Off", // #2602 (empty = a server without the rule)
            Incidents = r.Incidents.ToString(), // #4152: "Off" / "Rare" / "Normal" (empty = a server without the rule)
            TutorialPolicy = r.TutorialPolicy.ToString(), // #2466
            Festivals = r.Festivals ? "On" : "Off", // #3001 (empty = a server without festivals)
            FestivalPick = r.FestivalPick ?? string.Empty,
            ActiveFestivals = ActiveFestivalsFor(session).ToArray(), // #3021: this player's festivals, the leading one first
            FestivalForced = FestivalsForced, // #3022: a hand-picked festival shows for everybody, its mood every day
            StoryDensity = r.StoryDensity.ToString(), // #2472 (empty = a server without the live edit)
            MainStory = session.State.IsAdmin ? _storyState.StoryId : string.Empty, // #2506: the admins' "Main story" row
            VoiceChatEnabled = _config.VoiceChatEnabled,
            ChatMode = EffectiveChatMode.ToString(),
            PlayerModeNames = modeNames,
            PlayerModeValues = modeValues,
        });
    }

    /// <summary>World options, live edit (world admin only): applies the sent gameplay activities to the
    /// running rules, persists them into the save's rules override and re-broadcasts the rule set, so the
    /// change survives reloads and every client's settings view updates.</summary>
    private void HandleSetWorldRules(PlayerSession session, SetWorldRulesIntent intent)
    {
        if (!session.State.IsAdmin)
        {
            Reject(session, "world_rules", "@srv.admin.rules_admin_only");
            return;
        }

        static void Apply(string value, System.Action<AlienActivity> set)
        {
            if (!string.IsNullOrEmpty(value) && System.Enum.TryParse<AlienActivity>(value, ignoreCase: true, out var v))
            {
                set(v);
            }
        }

        float storyScaleBefore = StoryScale; // #2475: hostiles switched off make up the kill share at once (and back)
        Apply(intent.CreatureAbundance, v => Rules.CreatureAbundance = v);
        Apply(intent.PlanetEnemies, v => Rules.PlanetEnemies = v);
        Apply(intent.SpaceNpcEnemies, v => Rules.SpaceNpcEnemies = v);
        Apply(intent.AlienUfos, v => Rules.AlienUfos = v);
        Apply(intent.Bandits, v => Rules.Bandits = v);
        ApplyOnOff(intent.InstantTravel, v => Rules.InstantTravel = v);
        ApplyOnOff(intent.KeepInventoryOnDeath, v => Rules.KeepInventoryOnDeath = v);
        ApplyOnOff(intent.KeepShipOnDeath, v => Rules.KeepShipOnDeath = v);
        ApplyPvpRules(intent); // #2972: the PvP mode + friendly fire
        ApplyPosterRule(intent); // #4144: who may hang posters
        ApplySignRule(intent); // #4249: who may put up signs

        // Environmental hazards (#670): the live switch for the temperature hazard — Off disables it
        // on a running world without CLI flags, Light/Hard soften/sharpen it.
        if (!string.IsNullOrEmpty(intent.EnvironmentalHazards)
            && System.Enum.TryParse<HazardLevel>(intent.EnvironmentalHazards, ignoreCase: true, out var hz))
        {
            Rules.EnvironmentalHazards = hz;
        }

        if (!string.IsNullOrEmpty(intent.AutoAim))
        {
            Rules.AutoAim = intent.AutoAim.Equals("On", System.StringComparison.OrdinalIgnoreCase);
        }

        if (!string.IsNullOrEmpty(intent.StarterTeleporter))
        {
            Rules.StarterTeleporter = intent.StarterTeleporter.Equals("On", System.StringComparison.OrdinalIgnoreCase);
        }

        if (!string.IsNullOrEmpty(intent.ReturnToShip))
        {
            Rules.ReturnToShip = intent.ReturnToShip.Equals("On", System.StringComparison.OrdinalIgnoreCase); // #2286
        }

        if (System.Array.IndexOf(CrystalNetRules.CatchUpChoicesMinutes, intent.MachineCatchUpMinutes) >= 0)
        {
            Rules.MachineCatchUpMinutes = intent.MachineCatchUpMinutes; // #2269: only the offered steps
        }

        if (System.Array.IndexOf(BaseRules.BasesPerWorldChoices, intent.BasesPerWorld) >= 0)
        {
            Rules.BasesPerWorld = intent.BasesPerWorld; // #2996: lowering it never removes a base that stands
        }

        if (System.Array.IndexOf(BaseRules.YieldChoicesPercent, intent.BaseYieldPercent) >= 0 && intent.BaseYieldPercent != Rules.BaseYieldPercent)
        {
            AccrueAllYieldStores(); // #2999: the old rate pays the time it ran for
            Rules.BaseYieldPercent = intent.BaseYieldPercent;
        }

        if (!string.IsNullOrEmpty(intent.FrontierDanger))
        {
            Rules.FrontierDanger = intent.FrontierDanger.Equals("On", System.StringComparison.OrdinalIgnoreCase);
        }

        bool worldTexturesBefore = Rules.WorldTextures;
        if (!string.IsNullOrEmpty(intent.WorldTextures))
        {
            Rules.WorldTextures = intent.WorldTextures.Equals("On", System.StringComparison.OrdinalIgnoreCase);
        }

        if (!string.IsNullOrEmpty(intent.BaseVisitors))
        {
            Rules.BaseVisitors = intent.BaseVisitors.Equals("On", System.StringComparison.OrdinalIgnoreCase);
        }

        if (!string.IsNullOrEmpty(intent.FriendlyVisitors))
        {
            // #2602: off sends a guest already at a base home (its script sees the rule on the next step).
            Rules.FriendlyVisitors = intent.FriendlyVisitors.Equals("On", System.StringComparison.OrdinalIgnoreCase);
        }

        ApplyIncidentRuleIntent(intent.Incidents); // #4152: "Off"/"Rare"/"Normal" — live: the next due roll reads it
        ApplyFestivalRuleIntent(intent); // #3001: the festivals switch and the manual pick

        bool tutorialPolicyChanged = false;
        if (ServerConfig.TryParseTutorialPolicy(intent.TutorialPolicy, out var tutorialPolicy) && tutorialPolicy != Rules.TutorialPolicy)
        {
            Rules.TutorialPolicy = tutorialPolicy; // #2466: the tutorial's world rule, live
            tutorialPolicyChanged = true;
        }

        // #2472: the story pace, live (was creation-only). A faster pace may already cover the next beats — they are
        // revealed right away by AdvanceStory below; a slower one only stretches what is still ahead (heard beats stay).
        bool storyDensityChanged = false;
        if (ServerConfig.TryParseStoryDensity(intent.StoryDensity, out var storyDensity) && storyDensity != Rules.StoryDensity)
        {
            Rules.StoryDensity = storyDensity;
            storyDensityChanged = true;
        }

        _meta.RulesOverride = Rules.Clone(); // the world owns its rules — persist the edit
        _repo.SaveMetadata(_meta);

        foreach (var s in _sessions.Values)
        {
            if (s.Joined)
            {
                SendRules(s);
                if (GrantStarterTeleporter(s)) { SendInventory(s); } // #1056: flipping the rule on hands the device to everyone online now
                if (tutorialPolicyChanged)
                {
                    AdvancePlayer(s); // #2466: Auto starts the tutorial for whoever has not seen it; Off stops it
                    SendVegaObjective(s);
                }
            }
        }

        if (worldTexturesBefore != Rules.WorldTextures)
        {
            ResendWorldTexturesToAll(); // #1958: switched off → every client drops them; on → they come back
        }

        if (storyDensityChanged || System.Math.Abs(StoryScale - storyScaleBefore) > 0.0001f)
        {
            // #2472: reveal what the new pace already covers, persist, re-send the meter (no-op without a story). #2475: also
            // when the enemy rules changed the peaceful-world factor — beats never go back, the meter is clamped.
            AdvanceStory();
        }

        _log.Info($"World rules updated by '{session.State.Name}': creatures={Rules.CreatureAbundance}, " +
                  $"planet={Rules.PlanetEnemies}, space={Rules.SpaceNpcEnemies}, ufos={Rules.AlienUfos}, " +
                  $"bandits={Rules.Bandits}, instantTravel={Rules.InstantTravel}, hazards={Rules.EnvironmentalHazards}, " +
                  $"autoAim={Rules.AutoAim}, starterTeleporter={Rules.StarterTeleporter}, returnToShip={Rules.ReturnToShip}, pvp={Rules.Pvp}/ff={Rules.FriendlyFire}, " +
                  $"friendlyVisitors={Rules.FriendlyVisitors}, incidents={Rules.Incidents}, tutorial={Rules.TutorialPolicy}, storyDensity={Rules.StoryDensity}.");
    }

    /// <summary>Rearranges the player's personal inventory by swapping two slots (B58 — customising the quick-bar,
    /// slots 0..HotbarSlots-1). <c>ToSlot == -1</c> stows the item out of the quick-bar into the first free
    /// backpack slot. Server-authoritative: validates indices, then swaps and re-syncs.</summary>
    private void HandleMoveItem(PlayerSession session, MoveItemIntent intent)
    {
        var inv = session.State.Inventory;
        int from = intent.FromSlot;
        if (from < 0 || from >= inv.SlotCount || inv.Slots[from] is null)
        {
            return; // nothing to move
        }

        int to = intent.ToSlot;
        if (to == -1)
        {
            to = inv.FirstEmptySlot(HotbarSlots); // stow into the backpack (past the quick-bar)
            if (to < 0)
            {
                to = inv.FirstEmptySlot(0); // backpack full → any free slot
            }

            if (to < 0 || to == from)
            {
                return; // inventory full / nowhere to stow
            }
        }
        else if (to < 0 || to >= inv.SlotCount || to == from)
        {
            return;
        }

        inv.Swap(from, to);
        SendInventory(session);
        RaiseGameEvent(session, GameEventKeys.ItemMoved); // #2469: the tutorial's backpack lesson
    }

    /// <summary>Test seam: drives a quick-bar move/swap for a player (B58).</summary>
    public void MoveItemForTest(string playerId, int fromSlot, int toSlot)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleMoveItem(session, new MoveItemIntent { FromSlot = fromSlot, ToSlot = toSlot });
        }
    }

    /// <summary>
    /// Permanently destroys everything the player holds of one item (#599). Every other way to part with an
    /// item stores it somewhere (hold, crate, trade) or consumes it in a recipe, so unwanted loot used to be
    /// carried around forever. The slot picks the item — a dyed/shaped stack has a composite key — and then
    /// <b>all</b> stacks of that key go, because clearing "the 300 dirt" one stack at a time is busywork.
    /// The starter kit is refused so nobody can strand themselves without a drill or a light; observers never
    /// reach here (<c>SpectatorMayHandle</c> defaults to false). Client-side the button is hidden for those
    /// items too — this check exists because the server never trusts the client.
    /// </summary>
    private void HandleDiscardItem(PlayerSession session, DiscardItemIntent intent)
    {
        if (intent.FromCargo && !session.State.AboardShip)
        {
            Reject(session, "discard", "@srv.misc.aboard_for_cargo");
            return;
        }

        var inv = intent.FromCargo ? _ship.Cargo : session.State.Inventory;
        int slot = intent.Slot;
        if (slot < 0 || slot >= inv.SlotCount || inv.Slots[slot] is not { IsEmpty: false } stack)
        {
            return; // empty or out-of-range slot: nothing to discard
        }

        if (StarterKit.IsProtected(stack.Item))
        {
            Reject(session, "discard", "@srv.misc.starter_protected");
            return;
        }

        if (CarriedLossRefusal(stack.Item) is { } stillFull)
        {
            Reject(session, "discard", stillFull); // #3098/#3099: a full bag or packed crate is emptied first, never thrown away
            return;
        }

        string item = stack.Item;
        int count = inv.CountOf(item);
        if (count <= 0 || !inv.Remove(item, count))
        {
            return;
        }

        SendInventory(session);
        _log.Info($"'{session.State.Name}' discarded {count}x {item} from the {(intent.FromCargo ? "hold" : "backpack")}.");
    }

    /// <summary>Test seam: discards the item in a player's slot through the real handler (#599).</summary>
    public void DiscardItemForTest(string playerId, int slot, bool fromCargo = false)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            HandleDiscardItem(session, new DiscardItemIntent { Slot = slot, FromCargo = fromCargo });
        }
    }

    private void SendInventory(PlayerSession session)
    {
        NoteInventoryChangedForRewards(session); // #3082: a reward waiting for room gets another try next tick
        if (!session.InJoinPlacement)
        {
            SendHeldSpecies(session); // #3732: name what arrives — during the join the full book does that
        }

        // #1535: the unlocked set rides only when it changed since this session's last update (a signature over
        // the set, so scan unlocks / achievement rewards / creative grants all count, not just HandleUnlock).
        var unlocked = session.State.UnlockedBlueprints;
        long signature = unchecked(unlocked.Count * 1000003L);
        foreach (var key in unlocked)
        {
            signature = unchecked(signature * 31 + StringComparer.Ordinal.GetHashCode(key));
        }

        bool unchanged = session.Sync.SentBlueprintsOnce && session.Sync.SentBlueprintsSignature == signature;
        session.Sync.SentBlueprintsOnce = true;
        session.Sync.SentBlueprintsSignature = signature;

        // #2201: the sample case rides the same way — only when it changed since this session's last update.
        long sampleSignature = 17;
        foreach (var stack in session.State.SampleCase.Slots)
        {
            sampleSignature = unchecked(sampleSignature * 31
                + (stack is { IsEmpty: false } ? StringComparer.Ordinal.GetHashCode(stack.Item) * 397 + stack.Count : 0));
        }

        bool samplesUnchanged = session.Sync.SentSamplesOnce && session.Sync.SentSamplesSignature == sampleSignature;
        session.Sync.SentSamplesOnce = true;
        session.Sync.SentSamplesSignature = sampleSignature;
        Send(session, new InventoryUpdate
        {
            Samples = samplesUnchanged ? Array.Empty<NetItemStack>() : DumpInventory(session.State.SampleCase),
            SamplesUnchanged = samplesUnchanged,
            Personal = DumpInventory(session.State.Inventory),
            PersonalSlotCount = session.State.Inventory.SlotCount,   // #2110
            Equipment = DumpInventory(session.State.Equipment),      // #2110
            Cargo = session.State.AboardShip ? DumpInventory(_ship.Cargo) : Array.Empty<NetItemStack>(),
            CargoSlotCount = session.State.AboardShip ? _ship.Cargo.SlotCount : 0,
            UnlockedBlueprints = unchanged ? Array.Empty<string>() : unlocked.ToArray(),
            BlueprintsUnchanged = unchanged,
            KnowledgePoints = session.State.KnowledgePoints,
            Credits = Math.Max(0, session.State.Credits),
        });
    }

    /// <summary>Test seam for #1535.</summary>
    internal void SendInventoryForTest(PlayerSession session) => SendInventory(session);

    private static NetItemStack[] DumpInventory(Inventory inv)
    {
        var list = new List<NetItemStack>();
        for (int i = 0; i < inv.SlotCount; i++)
        {
            if (inv.Slots[i] is { } s && !s.IsEmpty)
            {
                list.Add(new NetItemStack { Slot = i, Item = s.Item, Count = s.Count });
            }
        }

        return list.ToArray();
    }

    // #1534 (v5): every world is numbered once per server run; the world stream (chunks, block changes) carries
    // the number and rides its own transport channel, and JoinAccepted / WorldReset tell the client which number
    // is current — that is how the client orders the two channels. The numbering is per process (not persisted).
    private readonly Dictionary<string, int> _worldIds = new(StringComparer.Ordinal);

    private int WorldIdOf(string? locationId)
    {
        if (string.IsNullOrEmpty(locationId))
        {
            return 0;
        }

        if (!_worldIds.TryGetValue(locationId, out int id))
        {
            id = _worldIds.Count + 1;
            _worldIds[locationId] = id;
        }

        return id;
    }

    private int ActiveWorldId => WorldIdOf(_worlds.Active?.LocationId);

    private void Send(PlayerSession session, object message)
    {
        var mode = DeliveryMode.ReliableOrdered;
        switch (message)
        {
            case WorldReset reset:
                reset.WorldId = WorldIdOf(session.CurrentLocationId); // the stream that follows is this world's
                session.AnnouncedWorldId = reset.WorldId; // #2117: the world the client now accepts chunks for
                session.Streaming.FarInfoDue = true; // #1820: the far view needs the new world's generator settings
                session.FaunaRosterSent = null; // #3245: the environment send after the reset tells the world's species
                break;
            case BlockChanged change:
                change.WorldId = WorldIdOf(session.CurrentLocationId);
                mode = DeliveryMode.ReliableOrderedBulk;
                break;
            case FarTerrainTile:
                mode = DeliveryMode.ReliableOrderedBulk; // #1821: terrain data rides the world-stream channel
                break;
            case FloraRegrowStarted:
                mode = DeliveryMode.ReliableOrderedBulk; // #4404: in order with the block changes it depends on
                break;
        }

        if (_objectTransport != null)
        {
            _objectTransport.SendMessage(session.ConnectionId, message, mode); // #1531: no codec on the loopback
            return;
        }

        _transport.Send(session.ConnectionId, NetCodec.Encode(message), mode);
    }

    /// <summary>Sends an already-encoded payload (so a broadcast encodes the message once and reuses the same
    /// bytes for every recipient instead of re-serializing per send). The payload is read-only after encoding.</summary>
    private void SendEncoded(int connectionId, byte[] payload, DeliveryMode mode = DeliveryMode.ReliableOrdered)
        => _transport.Send(connectionId, payload, mode);

    private void SendTo(int connectionId, object message)
    {
        if (_objectTransport != null)
        {
            _objectTransport.SendMessage(connectionId, message, DeliveryMode.ReliableOrdered);
            return;
        }

        _transport.Send(connectionId, NetCodec.Encode(message), DeliveryMode.ReliableOrdered);
    }

    private void Broadcast(object message)
    {
        if (_objectTransport != null)
        {
            _objectTransport.BroadcastMessage(message, DeliveryMode.ReliableOrdered);
            return;
        }

        _transport.Broadcast(NetCodec.Encode(message), DeliveryMode.ReliableOrdered);
    }

    // ---------------- Radio reach (tiered comms: text chat + voice) ----------------

    /// <summary>Whether a player can transmit on comms at all (holds any radio tier).</summary>
    private static bool HasAnyRadio(PlayerSession s)
        => Wears(s.State, "comm_radio")      // #2110: a radio works only while worn (a module slot)
        || Wears(s.State, "system_radio")
        || Wears(s.State, "galaxy_radio");

    /// <summary>#2567: whether the player has a radio with them that is NOT worn — in the backpack (quick-bar included) or
    /// in the active ship's hold. Tells "put it on" apart from "you have none" when comms are refused.</summary>
    private static bool CarriesUnwornRadio(PlayerSession s)
    {
        return HasRadio(s.State.Inventory) || (ActiveShipOf(s) is { } ship && HasRadio(ship.Cargo));

        static bool HasRadio(Inventory inv)
        {
            foreach (var stack in inv.Slots)
            {
                if (stack is { IsEmpty: false } && ItemKey.Base(stack.Item) is "comm_radio" or "system_radio" or "galaxy_radio")
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>The players who can hear <paramref name="sender"/>'s comms, by the widest radio tier they hold
    /// (the tiers stack as upgrades). <c>galaxy_radio</c> = everyone joined; <c>system_radio</c> = everyone on a
    /// body in the same star system; <c>comm_radio</c> = everyone on the same world. The sender is included (so
    /// text chat echoes locally, exactly as the prior game-wide broadcast did). When a player's location has no
    /// resolvable star system (station/void worlds), the system tier falls back to same-world reach.</summary>
    private IEnumerable<PlayerSession> RadioAudience(PlayerSession sender)
    {
        var inv = sender.State.Equipment; // #2110: the worn radio

        if (inv.Has("galaxy_radio", 1))
        {
            return _sessions.Values.Where(s => s.Joined);
        }

        if (inv.Has("system_radio", 1))
        {
            string sysId = _galaxy?.FindBody(sender.CurrentLocationId)?.SystemId ?? string.Empty;
            if (!string.IsNullOrEmpty(sysId))
            {
                return _sessions.Values.Where(s => s.Joined
                    && (_galaxy?.FindBody(s.CurrentLocationId)?.SystemId ?? string.Empty) == sysId);
            }
            // No star system here (e.g. a station interior) → behave like a local radio.
        }

        string loc = sender.CurrentLocationId;
        return _sessions.Values.Where(s => s.Joined && s.CurrentLocationId == loc);
    }

    /// <summary>Sends a comms message to the sender's tiered radio audience, encoding once and reusing the bytes
    /// for every recipient. Text chat uses <see cref="DeliveryMode.ReliableOrdered"/>; voice frames use
    /// <see cref="DeliveryMode.Unreliable"/> (latency over delivery — a dropped 20 ms frame is inaudible).</summary>
    private void SendToRadioAudience(PlayerSession sender, object message, DeliveryMode mode)
    {
        if (_objectTransport != null)
        {
            foreach (var s in RadioAudience(sender))
            {
                _objectTransport.SendMessage(s.ConnectionId, message, mode);
            }

            return;
        }

        var payload = NetCodec.Encode(message);
        foreach (var s in RadioAudience(sender))
        {
            _transport.Send(s.ConnectionId, payload, mode);
        }
    }

    /// <summary>As <see cref="SendToRadioAudience"/> but skips the sender — used for voice, where a speaker must
    /// not hear their own relayed frames (text chat, by contrast, echoes the sender's own line into their log).</summary>
    private void SendToRadioAudienceExcept(PlayerSession sender, object message, DeliveryMode mode)
    {
        byte[]? payload = _objectTransport == null ? NetCodec.Encode(message) : null;
        foreach (var s in RadioAudience(sender))
        {
            if (s.ConnectionId == sender.ConnectionId)
            {
                continue;
            }

            if (_objectTransport != null)
            {
                _objectTransport.SendMessage(s.ConnectionId, message, mode);
            }
            else
            {
                _transport.Send(s.ConnectionId, payload!, mode);
            }
        }
    }

    // ---------------- Multi-world routing (Active cursor) ----------------

    /// <summary>Joined players currently in the active cursor world. With one world this is every joined
    /// player; with several resident worlds it is just that world's occupants.</summary>
    private IEnumerable<PlayerSession> JoinedInActiveWorld()
    {
        string loc = _worlds.Active?.LocationId ?? string.Empty;
        foreach (var s in _sessions.Values)
        {
            if (s.Joined && s.CurrentLocationId == loc)
            {
                yield return s;
            }
        }
    }

    /// <summary>Sends a world-local message (block change, entity list, environment, presence) only to the
    /// players in the active cursor world, so a player on planet A never receives planet B's events.</summary>
    private void BroadcastToWorld(object message)
    {
        // Encode ONCE and reuse the bytes for every recipient — re-encoding per send made a 4-player world
        // serialize the same block-change / entity / environment message 4× (the biggest steady-state GC cost).
        var mode = DeliveryMode.ReliableOrdered;
        if (message is BlockChanged change)
        {
            change.WorldId = ActiveWorldId; // #1534: the recipients are exactly the active world's players
            mode = DeliveryMode.ReliableOrderedBulk;
        }
        else if (message is FloraRegrowStarted)
        {
            // #4404: a regrow cue rides the world-stream channel too. A client drops the marker when the ground under it
            // turns to air, which only works when the cue arrives before that block change — the two channels are
            // ordered separately, so on different channels nothing kept the order the server sent them in.
            mode = DeliveryMode.ReliableOrderedBulk;
        }

        if (_objectTransport != null)
        {
            foreach (var s in JoinedInActiveWorld())
            {
                _objectTransport.SendMessage(s.ConnectionId, message, mode); // #1531: the object itself, once per recipient
            }

            return;
        }

        var payload = NetCodec.Encode(message);
        foreach (var s in JoinedInActiveWorld())
        {
            SendEncoded(s.ConnectionId, payload, mode);
        }
    }

    /// <summary>Points the Active cursor at the resident world for a body. True if it is the current world
    /// or a cached one; false if not loaded (an occupied world is always loaded, so it normally succeeds).
    /// <para>#2235: every resident world has its own generator (<see cref="ServerWorld.Generator"/>), and
    /// <see cref="_generator"/> answers with the one under the cursor — the creature spawner, the giants and the
    /// ground-height fallback read this world's ground, whatever another world generated in between. (Until #2226 /
    /// #2235 one shared generator followed the cursor and kept the mode of whichever world configured it last.) The
    /// mode is re-applied here as a safety net; an unchanged mode costs a comparison.</para></summary>
    private bool SetActiveWorld(string locationId)
    {
        if ((_worlds.Active == null || _worlds.Active.LocationId != locationId) && !_worlds.SetActive(locationId))
        {
            return false;
        }

        _worlds.Active!.World.ApplyGeneratorMode();
        return true;
    }

    /// <summary>The distinct bodies that currently have at least one joined player (the worlds to tick).</summary>
    private List<string> OccupiedLocations()
    {
        var seen = new List<string>();
        foreach (var s in _sessions.Values)
        {
            if (s.Joined && !string.IsNullOrEmpty(s.CurrentLocationId) && !seen.Contains(s.CurrentLocationId))
            {
                seen.Add(s.CurrentLocationId);
            }
        }

        return seen;
    }

    /// <summary>
    /// Clamps every stack in an inventory to its item definition's max stack limit,
    /// logging any anomalies that exceed the cap.
    /// </summary>
    private void ClampInventory(Inventory? inventory, string context)
    {
        if (inventory is null)
        {
            return;
        }

        for (int i = 0; i < inventory.SlotCount; i++)
        {
            var stack = inventory.Slots[i];
            if (stack is null || stack.IsEmpty || string.IsNullOrEmpty(stack.Item))
            {
                continue;
            }

            int maxStack = _content.MaxStackOf(stack.Item);
            if (stack.Count > maxStack)
            {
                _log.Warn($"Clamping {context} slot {i} ('{stack.Item}'): count {stack.Count} exceeds max stack {maxStack}.");
                stack.Count = maxStack;
            }
        }
    }
}
