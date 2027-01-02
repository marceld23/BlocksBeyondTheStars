// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Thin wrapper around the shared <see cref="IClientTransport"/> and <see cref="NetCodec"/>.
    /// It sends intents and raises typed events for authoritative state from the server. The
    /// client never decides outcomes — it only renders what the server reports.
    ///
    /// Lives in the Unity-free <c>BlocksBeyondTheStars.Client.Core</c> assembly so the exact same
    /// class runs inside the Unity player and inside the headless integration tests that drive the
    /// real in-process <c>GameServer</c> over a <see cref="LoopbackLink"/>. Continuous positions use
    /// Shared's <see cref="Vector3f"/>; the Unity layer adds <c>UnityEngine.Vector3</c> overloads via
    /// <c>NetworkClientUnityExtensions</c> so call-sites stay unchanged.
    /// </summary>
    public sealed partial class NetworkClient : IDisposable
    {
        private readonly IClientTransport _transport;

        public event Action<JoinAccepted>? JoinAccepted;
        public event Action<JoinRejected>? JoinRejected;
        public event Action<ChunkDataMessage>? ChunkReceived;
        public event Action<BlockChanged>? BlockChanged;
        public event Action<InventoryUpdate>? InventoryUpdated;
        public event Action<PlayerStateUpdate>? PlayerStateUpdated;
        public event Action<CraftResult>? CraftCompleted;
        public event Action<ActionRejected>? ActionRejected;
        public event Action<ServerMessage>? ServerMessageReceived;
        public event Action<MaintenanceNotice>? MaintenanceNoticeReceived; // restart countdown / operator banner

        /// <summary>The transport dropped AFTER a successful connect (server stopped, network died). The join
        /// flow only watches JoinRejected; without this a mid-game server stop left the client frozen with no
        /// feedback — the disconnect screen subscribes here.</summary>
        public event Action? Disconnected;

        // Ship docking (M18) and free space flight / combat (M19). Rendering is added later;
        // these hooks let the client react to the authoritative state the server reports.
        public event Action<DockRequestNotice>? DockRequested;

        /// <summary>Someone nearby wants to trade (#981) — the client must offer accept/decline and answer
        /// with <see cref="SendTradeRespond"/>, or the request dies unanswered.</summary>
        public event Action<TradeRequestNotice>? TradeRequested;

        public event Action<DockStatus>? DockStatusChanged;
        public event Action<ShipCombatStatus>? ShipCombatStatusChanged;
        public event Action<SpaceState>? SpaceStateReceived;
        public event Action<SpaceShipDesign>? SpaceShipDesignReceived; // item 20 S1: own ship as a voxel structure
        public event Action<StructureBlockChanged>? StructureBlockChangedReceived; // item 20 S2: a structure cell changed
        public event Action<StructureMiningProgress>? StructureMiningProgressReceived; // #685: EVA asteroid mining progress on a structure cell
        public event Action<LandedShipState>? LandedShipReceived; // ship-as-object: a parked ship placed/replaced/removed
        public event Action<SpaceEntityDestroyed>? SpaceEntityDestroyed;
        public event Action<SpaceClosed>? SpaceClosed;
        public event Action<SpaceWarpFx>? SpaceWarpReceived; // peaceful NPC trader warp-in/out flash for bystanders
        public event Action<StationBoarded>? StationBoardedReceived;
        public event Action<PlanetEnemyList>? PlanetEnemiesReceived;
        public event Action<PlanetEnemyDefeated>? PlanetEnemyDefeated;

        /// <summary>#3676: a guardian giant fight's state (move, aim, boss bar, lying pose).</summary>
        public event Action<GuardianGiantStatus>? GuardianGiantStatusReceived;
        public event Action<SentryShot>? SentryShotReceived; // #1214: cosmetic base-turret tracer
        public event Action<CreatureList>? CreaturesReceived;

        /// <summary>#2665: the 7.5 Hz motion of the animals near this player (positions, velocities, headings) — fed into the
        /// creature interpolators between the 2 Hz <see cref="CreaturesReceived"/> lists.</summary>
        public event Action<CreatureMotionFrame>? CreatureMotionReceived;

        /// <summary>#1998: a thump, stomp, breach or strike at a spot — dust, a camera shake, maybe a push.</summary>
        public event Action<WorldFx>? WorldFxReceived;

        /// <summary>#2158: another player's shot / swing / drill / scan / gadget / placement to draw with its item's fx
        /// style — or, with <see cref="ActionFx.Outcome"/> set, the server's confirmation of a gadget use (also for my
        /// own uses). Cosmetic; never echoes my own <see cref="SendFx"/>.</summary>
        public event Action<ActionFx>? ActionFxReceived;

        /// <summary>#2154: a creature was defeated (not despawned) — break it apart before the next creature list
        /// drops it.</summary>
        public event Action<CreatureDefeated>? CreatureDefeatedReceived;
        public event Action<ContainerList>? ContainersReceived;

        /// <summary>#2436: the stacks inside one storage crate — on opening the crate screen and after every change
        /// while it is open.</summary>
        public event Action<ContainerContents>? ContainerContentsReceived;

        /// <summary>Ground drop packets on this body (#853) — the bundles a full inventory left lying around.
        /// Rendered by <c>DropPacketView</c>; collected automatically by the server, so there is no intent.</summary>
        public event Action<DropPacketList>? DropPacketsReceived;
        public event Action<ShipPlacement>? ShipPlacementReceived;
        public event Action<ShipStations>? ShipStationsReceived;
        /// <summary>#1070: which crafting stations / research / ship-build are usable right now (server truth).</summary>
        public event Action<StationsInReach>? StationsInReachReceived;
        /// <summary>#1072: answer to <see cref="SendLocateStation"/> — nearest matching station block.</summary>
        public event Action<StationLocation>? StationLocationReceived;
        public event Action<PlanetPoiList>? PlanetPoisReceived;
        public event Action<BeaconList>? BeaconsReceived;
        public event Action<BeamList>? BeamsReceived; // placed beam blocks (teleporter pads) on the current world
        public event Action<CrystalNetList>? CrystalNetsReceived; // #2046: the Crystal Net's networks (cells + ON/OFF) on the current world
        public event Action<CrystalDeviceList>? CrystalDevicesReceived; // #2046: its devices (kind, mode, config, output)
        public event Action<CrystalDeviceDelta>? CrystalDeviceDeltaReceived; // #2267: the devices that changed since the last list
        public event Action<LiftList>? LiftsReceived; // #2266: the lifts of the current world (platform heights, moving or not)
        public event Action<SoundFx>? SoundFxReceived; // #2052: a device plays / loops / stops a sound at a cell
        public event Action<BioBook>? BioBookReceived; // #2203: the research book (species known, mixes tried)
        public event Action<BioLabResult>? BioLabResultReceived; // #2203: what the bio lab did
        public event Action<BeamTeleported>? BeamTeleportedReceived; // my arrival after a beam (snap + arrival fx)
        public event Action<BeamFx>? BeamFxReceived; // beam column VFX at both pads, shown to everyone on the world
        public event Action<BaseList>? BasesReceived; // player-founded planet bases (Grundstein) on the current world
        public event Action<LandingPadList>? LandingPadsReceived;
        public event Action<SystemWeather>? SystemWeatherReceived; // #2173: the live weather of the system's bodies
        public event Action<ShipTransitFx>? ShipTransitReceived;
        public event Action<ChatMessage>? ChatReceived;
        public event Action<VoiceFrame>? VoiceReceived; // a relayed voice frame from another player (Opus bytes)

        // Navigation, missions & feedback (M23).
        public event Action<StarMapData>? StarMapReceived;
        public event Action<MissionList>? MissionsReceived;
        public event Action<MissionResult>? MissionResultReceived;
        public event Action<RespawnNotice>? RespawnNoticeReceived;
        public event Action<RespawnOptions>? RespawnOptionsReceived;

        /// <summary>Whether the world is actually held, and whether the server allowed the request at all
        /// (it declines with more than one player joined).</summary>
        public event Action<PauseState>? PauseStateReceived;
        public event Action<ServerRules>? ServerRulesReceived;

        // Multiplayer presence (M24).
        public event Action<PlayerPresence>? PlayerPresenceReceived;
        public event Action<PlayerLeft>? PlayerLeftReceived;
        public event Action<PlayerFace>? PlayerFaceReceived; // another player's custom pixel face
        public event Action<PlayerBodyPaint>? PlayerBodyPaintReceived; // another player's body painting (#874)
        public event Action<PlayerToolLook>? PlayerToolLookReceived;   // another player's look for a tool (#1963)

        // Player-painted block designs (#817): the save-global registry (join list + live additions/wipes).
        public event Action<PaintDesignData>? PaintDesignReceived;
        public event Action<PaintDesignList>? PaintDesignListReceived;

        // Player-designed block forms (#843): the same pair for the form registry.
        public event Action<CustomShapeData>? CustomShapeReceived;
        public event Action<CustomShapeList>? CustomShapeListReceived;

        // World textures (#1959): the list arrives in pages after the join, single changes while playing.
        public event Action<WorldTextureData>? WorldTextureReceived;
        public event Action<WorldTextureList>? WorldTextureListReceived;
        public event Action<OwnedShips>? OwnedShipsReceived;
        public event Action<WorldEnvironment>? WorldEnvironmentReceived;
        public event Action<WorldReset>? WorldResetReceived;
        public event Action<NpcList>? NpcsReceived;
        public event Action<DoorList>? DoorsReceived;
        public event Action<MiningProgress>? MiningProgressReceived;

        // A harvested plant has begun regrowing on its cell: lets the client show the spawn source as a sprout
        // that grows in until the plant returns (cosmetic — the plant pops back via BlockChanged regardless).
        public event Action<FloraRegrowStarted>? FloraRegrowStartedReceived;

        // Data-cube minigames: cubes to render on the current world + the player's downloaded-games collection.
        public event Action<DataCubeList>? DataCubesReceived;
        public event Action<FactoryList>? FactoriesReceived; // factories on the current world (animated machines + terminals)
        public event Action<LandmarkList>? LandmarksReceived; // #3494/#3497: the world's landmark silhouettes and sound emitters
        public event Action<PlaceList>? PlacesReceived;       // the lively places: the inhabited places of the current world
        public event Action<NpcEmote>? NpcEmoteReceived;      // … and an NPC's gesture without a line
        public event Action<GameUnlocks>? GameUnlocksReceived;

        // Story system ("The VEGA Protocol"): the active story's shared progress, the world's net fragments,
        // a picked-up fragment's archive text, and a personal player memory unlocked by a machine kill.
        public event Action<StoryStateMessage>? StoryStateReceived;
        public event Action<NetFragmentList>? NetFragmentsReceived;
        public event Action<NetFragmentRevealed>? NetFragmentRevealedReceived;
        public event Action<PlayerMemoryRevealed>? PlayerMemoryReceived;
        public event Action<LoreTextRevealed>? LoreTextRevealedReceived;             // environmental lore text found (#1111)
        public event Action<ExploredMapData>? ExploredMapReceived;                   // persisted planet-map fog (#1113)
        public event Action<BuildCodeResult>? BuildCodeReceived;                     // blueprint copy result (#1117)
        public event Action<BuildPasteResult>? BuildPasteResultReceived;             // blueprint paste result (#1117)
        public event Action<NpcStandingList>? NpcStandingsReceived;                  // NPC relationship stages (#1118)
        public event Action<KnownNpcList>? KnownNpcsReceived;                        // "People you know" roster (#1118)
        public event Action<BaseResidentList>? BaseResidentsReceived;                // who lives at the base, E at the core (#2717)
        public event Action<YieldStatus>? YieldStatusReceived;                       // a base core's / station's yield store (#2999)
        public event Action<GuardianSystemRevealed>? GuardianSystemRevealedReceived; // finale system placed on the map
        public event Action<CoreHackProgress>? CoreHackProgressReceived;             // core-hack channel progress
        public event Action<CoreDialogueMessage>? CoreDialogueReceived;              // argument-duel node / win
        public event Action<StoryResolved>? StoryResolvedReceived;                   // #1124: play the resolution cinematic
        public event Action<CutscenePlay>? CutscenePlayReceived;                     // #2468: play a story pack's cutscene (tag 295)
        public event Action<ObjectiveList>? ObjectiveListReceived;                   // #2471: the objectives in the chip order (tag 299)
        public event Action<StoryPackStates>? StoryPackStatesReceived;               // #2471: the Journal's stories (tag 300)
        public event Action<GuidedPathState>? GuidedPathStateReceived;               // #4869: the guided path (tag 404)
        public event Action<ShipNeighbour>? ShipNeighbourReceived;                   // #4897: who is in docking range of the own floating ship
        public event Action<RelayNetworkState>? RelayNetworkReceived;                // #1125: SPS relay meters + jump lanes
        public event Action<NpcDialogState>? NpcDialogReceived;                      // #1127: NPC dialogue step (resolved text)

        // Scanning (knowledge), crashed-ship wreck repair, and player-to-player trade.
        public event Action<ScanResult>? ScanResultReceived;
        public event Action<WreckRepairStatus>? WreckRepairStatusChanged;
        public event Action<ShipRepairStatus>? ShipRepairStatusChanged;
        public event Action<TradeUpdate>? TradeUpdated;
        public event Action<TradeClosed>? TradeClosedReceived;

        // Contextual NPC greetings (item 15): a speech-bubble line when interacting with a vendor/quartermaster.
        public event Action<NpcGreeting>? NpcGreetingReceived;

        // Terrain-scanner pulse result (Feature 40): ore positions for the through-wall glow markers.
        public event Action<OreScanResult>? OreScanReceived;

        /// <summary>#2140: the ship's planet-scanner report for one body.</summary>
        public event Action<PlanetScanResult>? PlanetScanReceived;

        // Weather-scanner reading (#900): what the sky is doing, what is coming and how far off the front is.
        public event Action<WeatherForecast>? WeatherForecastReceived;

        // Far terrain (#1821): the persisted builds of one far-view tile (only for the current world).
        public event Action<FarTerrainTile>? FarTerrainTileReceived;

        // Far terrain (#1820): the current world's generator settings (after every join / world switch).
        public event Action<FarTerrainWorldInfo>? FarTerrainWorldInfoReceived;

        // First-scan ledger backing the Codex "Discoveries" chapter (#484): a full snapshot on join,
        // then a one-entry delta per first-time scan.
        public event Action<DiscoveryLog>? DiscoveryLogReceived;

        /// <summary>The player's achievements with live progress: a full snapshot on join and whenever a
        /// watched counter moves.</summary>
        public event Action<AchievementList>? AchievementsReceived;

        /// <summary>One achievement just earned — the cue for the celebration toast.</summary>
        public event Action<AchievementUnlocked>? AchievementUnlockedReceived;

        /// <summary>An achievement is due but its reward has nowhere to go; it stays claimable.</summary>
        public event Action<AchievementRewardDeferred>? AchievementRewardDeferredReceived;

        // Ship AI companion "VEGA": onboarding/advisor/story lines + the active objective chip.
        public event Action<ShipAiLine>? ShipAiLineReceived;

        /// <summary>The player's vega:* milestone ledger (join snapshot) — backs the re-readable VEGA tips log.</summary>
        public event Action<VegaJournal>? VegaJournalReceived;

        // Player alliances: the full roster (allies + pending requests) and a "someone proposed" toast notice.
        public event Action<AllianceList>? AllianceListReceived;
        public event Action<AllianceRequestNotice>? AllianceRequestReceived;

        // Crews (#1216) + map markers (#1217).
        public event Action<CrewList>? CrewListReceived;
        public event Action<CrewInviteNotice>? CrewInviteReceived;
        public event Action<MarkerList>? MarkerListReceived;

        // Player notes (#1844): the server pushes the full set on join and after every set/remove.
        public event Action<NoteList>? NoteListReceived;

        // Creature taming + companions: the live ritual state, the finished result, and the player's roster.
        public event Action<TameProgress>? TameProgressReceived;
        public event Action<TameResult>? TameResultReceived;

        // Bandits: a robber (on foot or as a ship) demands goods; the result closes the panel.
        public event Action<BanditDemand>? BanditDemandReceived;
        public event Action<BanditEncounterResult>? BanditResultReceived;
        public event Action<CompanionList>? CompanionsReceived;

        // Hover speeders: the world's live speeders + one-shot deploy/destruction effects.
        public event Action<SpeederList>? SpeedersReceived;
        public event Action<SpeederFx>? SpeederFxReceived;

        /// <summary>#4260: the player's own vehicle designs (on join and after every build or reset at a vehicle workshop).</summary>
        public event Action<VehicleDesignList>? VehicleDesignsReceived;

        // #2113: the monorail — the world's rail lines and its trains.
        public event Action<RailList>? RailsReceived;
        public event Action<TrainList>? TrainsReceived;

        public bool Connected { get; private set; }

        /// <summary>Uses the UDP transport by default; pass a loopback transport for singleplayer.</summary>
        public NetworkClient(IClientTransport? transport = null)
        {
            _transport = transport ?? new LiteNetLibClientTransport();
            _transport.Connected += () =>
            {
                Connected = true;
                _refusedServer = false; // #2222: a connection that comes up (again) is judged afresh
            };
            _transport.Disconnected += () =>
            {
                bool wasConnected = Connected;
                Connected = false;
                ResetWorldOrdering();
                if (wasConnected)
                {
                    Disconnected?.Invoke();
                }
            };
            _transport.PayloadReceived += EnqueuePayload;
            if (_transport is IObjectClientTransport objects)
            {
                objects.MessageReceived += EnqueueMessage; // #1531: the loopback hands decoded messages over
            }
        }

        // ---- Receive budget (#963) ----
        // The transport drains its whole event queue in one PollEvents() call, and dispatch used to happen
        // straight from that callback. After a stall — an alt-tabbed client (the player loop stops while the
        // transport thread keeps queueing), a hitch, a chunk burst — that meant decoding and applying MINUTES
        // of traffic inside a single frame: a multi-second freeze, then a long stutter while the resulting
        // mesh backlog drained at a few chunks per frame. The server has always budgeted its SENDING
        // (ChunkStreamPerTick / ChunkStreamBudgetMs); this is the receive-side counterpart.
        // #1531: an entry is either an encoded byte[] (socket transports) or a decoded message object (the
        // in-process loopback); one queue keeps the server's send order across both kinds.
        private readonly Queue<object> _inbox = new();

        /// <summary>Max payloads dispatched per <see cref="Poll"/>. Generous — a healthy frame never queues
        /// anywhere near this — so normal play behaves exactly as before and only a backlog is paced.</summary>
        public int MaxDispatchPerPoll { get; set; } = 96;

        /// <summary>Max CHUNK payloads dispatched per <see cref="Poll"/>. Chunks are by far the most expensive
        /// message (decode + store + mark 7 chunks dirty), so they get their own cap.
        /// <para>It MUST stay above the server's per-tick chunk budget (<c>ChunkStreamPerTick</c>, 16): a cap
        /// below what the server can send in one tick would not pace a backlog, it would CREATE one — the
        /// client could never catch up, and the gap would grow for as long as terrain kept streaming.</para></summary>
        public int MaxChunksPerPoll { get; set; } = 24;

        /// <summary>Payloads still waiting to be dispatched (diagnostics / tests).</summary>
        public int PendingPayloads => _inbox.Count;

        // ---- World-stream ordering (#1534, protocol v5) ----
        // Chunks and block changes arrive on their own transport channel, so they can overtake or trail the
        // JoinAccepted / WorldReset that introduces their world. Every such message carries the server's WorldId:
        // before the join the world stream is held back as raw payloads and replayed after JoinAccepted; after a
        // world switch WorldStreamOrder tells a leftover of the world just left from ground that came early.
        // Transports without channels (loopback, WebSocket) never trigger either path.
        private const int MaxHeldWorldStream = 512;
        private bool _joined;
        private readonly Queue<object> _heldBeforeJoin = new();
        private readonly WorldStreamOrder _worldOrder = new();
        private readonly System.Diagnostics.Stopwatch _sinceLastPoll = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>The WorldId of the last JoinAccepted / WorldReset (0 before the join or on a v4 server).</summary>
        public int CurrentWorldId => _worldOrder.CurrentWorldId;

        /// <summary>World-stream messages parked because their world is not the current one (diagnostics / tests).</summary>
        public int PendingFutureWorldMessages => _worldOrder.ParkedCount;

        private void ResetWorldOrdering()
        {
            _joined = false;
            _worldOrder.Reset();
            _heldBeforeJoin.Clear();
        }

        /// <summary>Hands on the ground that overtook the announcement of its world (#4670).</summary>
        private void DeliverEarlyGround(IReadOnlyList<object> early)
        {
            foreach (var message in early)
            {
                switch (message)
                {
                    case ChunkDataMessage c: ChunkReceived?.Invoke(c); break;
                    case BlockChanged b: BlockChanged?.Invoke(b); break;
                }
            }
        }

        private void ReplayHeldBeforeJoin()
        {
            while (_heldBeforeJoin.Count > 0)
            {
                DispatchItem(_heldBeforeJoin.Dequeue());
            }
        }

        private static bool IsWorldStreamItem(object item)
            => item is ChunkDataMessage or BlocksBeyondTheStars.Networking.Messages.BlockChanged
               || (item is byte[] payload && (NetCodec.IsMessageType<ChunkDataMessage>(payload) || NetCodec.IsMessageType<BlockChanged>(payload)));

        private static bool IsChunkItem(object item)
            => item is ChunkDataMessage || (item is byte[] payload && IsChunkPayload(payload));

        private void DispatchItem(object item)
        {
            if (item is byte[] payload)
            {
                OnPayload(payload);
            }
            else
            {
                Dispatch(item);
            }
        }

        private void EnqueuePayload(byte[] payload) => _inbox.Enqueue(payload);

        private void EnqueueMessage(object message) => _inbox.Enqueue(message);

        public void Connect(string host, int port)
        {
            _refusedServer = false; // a new connection is a new server to judge
            _transport.Connect(host, port);
        }

        /// <summary>
        /// The fingerprint of the block palette this client decodes chunks with (#2222,
        /// <c>GameContent.BlockFingerprint</c>). It travels with <see cref="Join"/>, and the server's own fingerprint in
        /// <see cref="Networking.Messages.JoinAccepted"/> must equal it — otherwise the client refuses the world and hangs
        /// up, because every block would be drawn as another one. Left unset, the fingerprint of the content this
        /// process built last is used (<c>GameContent.LastBuiltBlockFingerprint</c>): the game loads exactly one content
        /// set, so its client needs no extra wiring. A host with several content sets (tests) sets it explicitly.
        /// </summary>
        public string? ContentFingerprint { get; set; }

        private string EffectiveContentFingerprint
            => !string.IsNullOrEmpty(ContentFingerprint)
                ? ContentFingerprint!
                : BlocksBeyondTheStars.Shared.Content.GameContent.LastBuiltBlockFingerprint ?? string.Empty;

        /// <summary>What this client announces in <see cref="JoinRequest.Features"/> (#2466): it understands story packs
        /// (<c>packs1</c>). <c>cutscenes1</c> is added only by a host that can play cutscenes (<see cref="PlaysCutscenes"/>:
        /// the Unity client with its cutscene director, #2468) — a headless client without one keeps receiving the narrator
        /// lines alone, and the server stamps the scenes seen for it. A host may replace the list — a test that plays an
        /// older client sends none.</summary>
        public string[] Features { get; set; } = { ClientFeatures.Packs1 };

        /// <summary>#3021 "My festivals": the festival preset the next <see cref="Join"/> announces (−1 = none, the server's
        /// default) — set by the host before joining; <see cref="SendFestivalPrefs"/> keeps it current for a re-join.</summary>
        public int FestivalPreset { get; set; } = -1;

        /// <summary>#3021: the own festival list the next <see cref="Join"/> announces (preset custom).</summary>
        public string[] FestivalCustom { get; set; } = System.Array.Empty<string>();

        /// <summary>#3021: tells the server which festivals this player celebrates now (a settings change in game).</summary>
        public void SendFestivalPrefs(int preset, string[] custom, string locale)
        {
            FestivalPreset = preset;
            FestivalCustom = custom ?? System.Array.Empty<string>();
            Send(new SetFestivalPrefsIntent { Preset = preset, Custom = FestivalCustom, Locale = locale ?? string.Empty });
        }

        /// <summary>Whether this client announces <c>cutscenes1</c> (#2468): set by the Unity client when its cutscene
        /// director exists, before the join goes out; a headless test opts in or out the same way. Toggles the word in
        /// <see cref="Features"/>, keeping the rest of the list as it is.</summary>
        public bool PlaysCutscenes
        {
            get => HasFeature(ClientFeatures.Cutscenes1);
            set => SetFeature(ClientFeatures.Cutscenes1, value);
        }

        /// <summary>Whether this client announces <c>choices1</c> (#2499): set by the Unity client, whose VEGA panel draws a
        /// line's buttons (<see cref="ShipAiLine.Choices"/>) — the first-start question and the course offers' Start now /
        /// Later. A headless client leaves it off and keeps the plain lines. Toggles the word in <see cref="Features"/>.</summary>
        public bool ShowsChoices
        {
            get => HasFeature(ClientFeatures.Choices1);
            set => SetFeature(ClientFeatures.Choices1, value);
        }

        /// <summary>Whether this client announces <c>dialogclose1</c> (#2616): set by the Unity client, whose NPC dialogue
        /// panel takes the server's close (<see cref="NpcDialogState.ActionClose"/>) and sends the leave when the player closes
        /// it. Without it the server sends no close — an older panel would pop open again to show it. Toggles the word in
        /// <see cref="Features"/>.</summary>
        public bool ClosesDialogs
        {
            get => HasFeature(ClientFeatures.DialogClose1);
            set => SetFeature(ClientFeatures.DialogClose1, value);
        }

        /// <summary>Whether this client announces <c>robottalk1</c> (#3405): set by the Unity client, whose dialogue panel holds
        /// the conversation with the own robot (up to four replies, <see cref="NpcDialogState.RobotNpcId"/>). Without it E at
        /// the robot makes it say one line in VEGA's panel. Toggles the word in <see cref="Features"/>.</summary>
        public bool TalksWithRobot
        {
            get => HasFeature(ClientFeatures.RobotTalk1);
            set => SetFeature(ClientFeatures.RobotTalk1, value);
        }

        /// <summary>#4839: whether this client announces <c>goals1</c> — it has the texts of the next goal. Set by the Unity
        /// client before the join.</summary>
        public bool ShowsNextGoal
        {
            get => HasFeature(ClientFeatures.Goals1);
            set => SetFeature(ClientFeatures.Goals1, value);
        }

        /// <summary>#4868: whether this client announces <c>path1</c> — it shows the guided path and VEGA's projects. Set by the
        /// Unity client; off by default, so a headless client plays as before.</summary>
        public bool ShowsGuidedPath
        {
            get => HasFeature(ClientFeatures.Path1);
            set => SetFeature(ClientFeatures.Path1, value);
        }

        /// <summary>#4907 to #4910: whether this client announces <c>goals2</c> — it has the later texts of the objective line.
        /// Set by the Unity client before the join.</summary>
        public bool ShowsGoalSteps
        {
            get => HasFeature(ClientFeatures.Goals2);
            set => SetFeature(ClientFeatures.Goals2, value);
        }

        private bool HasFeature(string word) => Array.IndexOf(Features ?? Array.Empty<string>(), word) >= 0;

        private void SetFeature(string word, bool on)
        {
            var list = new List<string>(Features ?? Array.Empty<string>());
            list.RemoveAll(f => f == word);
            if (on)
            {
                list.Add(word);
            }

            Features = list.ToArray();
        }

        public void Join(string playerName, string? password = null, string locale = "en", string? token = null, int viewDistanceChunks = 0, string? hostedToken = null, string? installId = null)
            => Send(new JoinRequest { PlayerName = playerName, Password = password, Locale = locale, Token = token, ViewDistanceChunks = viewDistanceChunks, HostedToken = hostedToken, InstallId = installId, ContentFingerprint = EffectiveContentFingerprint, Features = Features ?? System.Array.Empty<string>(), FestivalPreset = FestivalPreset, FestivalCustom = FestivalCustom ?? System.Array.Empty<string>(), UtcOffsetMinutes = UtcOffsetMinutes });

        /// <summary>#2222: set once this client refused the server it is connected to. Until the next
        /// <see cref="Connect"/>, <see cref="Poll"/> hands nothing on — a transport may still deliver what was on
        /// the way (the rest of the join burst) after the hang-up.</summary>
        private bool _refusedServer;

        /// <summary>#2222: the server accepted the join but its block palette is not ours (or it named none) — tell the
        /// host through the same event a server refusal uses, with the same reason, and hang up. Nothing of that
        /// world is dispatched: what is still queued is dropped, and so is whatever arrives later.</summary>
        private void RefuseMismatchedServer()
        {
            _refusedServer = true;
            _inbox.Clear();
            _heldBeforeJoin.Clear();
            JoinRejected?.Invoke(new JoinRejected { Reason = Protocol.ContentMismatchReason });
            _transport.Disconnect();
        }

        /// <summary>Asks the server for the greeting line of the nearby NPC of this role ("vendor"/"quartermaster")
        /// when opening its interaction (item 15). The server gates on proximity and replies with an NpcGreeting.</summary>
        public void SendNpcGreet(string role) => Send(new NpcGreetIntent { Role = role });

        /// <summary>Talks to an NPC in reach (#1127) — the server opens a dialogue or answers with the
        /// ordinary greeting bubble when none applies.</summary>
        public void SendTalkToNpc(int npcId) => Send(new TalkToNpcIntent { NpcId = npcId });

        /// <summary>Picks a reply in the active NPC dialogue (#1127). The server owns the walk. #2616: <paramref name="npcId"/>
        /// names the NPC whose panel shows the reply (0 = not said).</summary>
        public void SendNpcDialogChoice(int choiceIndex, int npcId = 0)
            => Send(new NpcDialogChoiceIntent { ChoiceIndex = choiceIndex, NpcId = npcId });

        /// <summary>#2616: the player closed the dialogue panel of <paramref name="npcId"/> — the server ends that
        /// conversation and the NPC goes back to its day. Rides the choice intent (<see cref="NpcDialogChoiceIntent.Leave"/>).</summary>
        public void SendNpcDialogLeave(int npcId)
            => Send(new NpcDialogChoiceIntent { ChoiceIndex = NpcDialogChoiceIntent.Leave, NpcId = npcId });

        /// <summary>Answers a reporter's interview (2026-09 professions) — the server screens and stores it as local news.</summary>
        public void SendInterviewAnswer(int npcId, string text) => Send(new InterviewAnswerIntent { NpcId = npcId, Text = text ?? string.Empty });

        /// <summary>Takes an item from the Sandbox "All items" catalog (#1930; the server checks the mode).</summary>
        public void SendCreativeTakeItem(string itemKey, int count) => Send(new CreativeTakeItemIntent { ItemKey = itemKey ?? string.Empty, Count = count });

        /// <summary>The Settings button: skips the basic training (#2469: the tutorial pack's mandatory chapters) — or
        /// replays it from part 1 when <paramref name="restart"/> is set (the way back after a skip; never the prologue).</summary>
        public void SendSkipOnboarding(bool restart = false) => Send(new SkipOnboardingIntent { Restart = restart });

        /// <summary>Shortest gap between two reports of the same teaching flag (seconds): a held key or a menu toggled
        /// back and forth sends one, the server's own limit stays a backstop.</summary>
        public const double UiTutorialEventGapSeconds = 0.5;

        private readonly System.Collections.Generic.Dictionary<string, long> _uiTutorialSentAt = new(StringComparer.Ordinal);
        private readonly System.Diagnostics.Stopwatch _uiTutorialClock = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>#2469: reports a UI moment a tutorial step may teach (tag 298, <see cref="UiTutorialEvent"/>; the ids are
        /// <c>GameEventKeys.UiEvents</c>). Cheap and safe to send always: the server raises it only for a step that waits for
        /// it, an older server drops the tag. The same flag is sent at most every <see cref="UiTutorialEventGapSeconds"/>.
        /// Returns whether it went out.</summary>
        public bool SendUiTutorialEvent(string id) => SendUiTutorialEvent(id, _uiTutorialClock.ElapsedMilliseconds);

        /// <summary>The same with the time of the caller's own clock (milliseconds, never running back).</summary>
        public bool SendUiTutorialEvent(string id, long now)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            if (_uiTutorialSentAt.TryGetValue(id, out long at) && now - at < (long)(UiTutorialEventGapSeconds * 1000))
            {
                return false;
            }

            _uiTutorialSentAt[id] = now;
            Send(new UiTutorialEvent { Id = id });
            // The same UI moment may be a step of a playtest task (the Test Pilot page counts those itself).
            Playtests.PlaytestSignals.Raise(BlocksBeyondTheStars.Shared.Story.GameEventKeys.UiPrefix + id);
            return true;
        }

        /// <summary>#2466: the player's control of a player story pack (<see cref="StoryPackActions"/>: track, opt out,
        /// start/skip/replay a chapter, skip a step; #2471: restart the pack, replay a chapter).</summary>
        public void SendStoryPack(string packId, string action, string chapterId = "", string stepId = "")
            => Send(new StoryPackIntent { PackId = packId ?? string.Empty, Action = action ?? string.Empty, ChapterId = chapterId ?? string.Empty, StepId = stepId ?? string.Empty });

        /// <summary>#2471: the Journal opened — the server answers with <see cref="StoryPackStates"/> and <see cref="ObjectiveList"/>
        /// at once (an older server drops the unknown word).</summary>
        public void SendJournalRequest()
            => Send(new StoryPackIntent { Action = StoryPackActions.RequestStates });

        /// <summary>#2468: "Watch again" from the Story tab — the server re-sends a scene this player has seen
        /// (<see cref="CutscenePlay.Replay"/> = true).</summary>
        public void SendReplayCutscene(string packId, string cutsceneId)
            => Send(new StoryPackIntent { PackId = packId ?? string.Empty, Action = StoryPackActions.ReplayCutscene, CutsceneId = cutsceneId ?? string.Empty });

        /// <summary>#2468: the cutscene director is through with these scenes of one pack (tag 296) — watched, skipped
        /// (<paramref name="skipped"/>), downgraded or not playable by this build (<paramref name="unsupported"/>).</summary>
        public void SendCutsceneSeen(string packId, string[] ids, bool skipped = false, bool unsupported = false)
            => Send(new CutsceneSeenIntent { PackId = packId ?? string.Empty, Ids = ids ?? Array.Empty<string>(), Skipped = skipped, Unsupported = unsupported });

        /// <summary>World admin: live-edits the gameplay world options (empty fields = unchanged).</summary>
        public void SendSetWorldRules(string creatures = "", string planetEnemies = "", string spaceNpcs = "", string ufos = "",
            string bandits = "", string instantTravel = "", string keepInventory = "", string keepShip = "", string hazards = "",
            string autoAim = "", string starterTeleporter = "", string frontierDanger = "", string baseVisitors = "",
            string worldTextures = "", int machineCatchUpMinutes = -1, string returnToShip = "",
            string tutorialPolicy = "", string storyDensity = "", string friendlyVisitors = "",
            string festivals = "", string festivalPick = "", int basesPerWorld = -1, int baseYieldPercent = -1, string posters = "",
            string incidents = "", string signs = "", string nightSkip = "", string asteroidFields = "")
            => Send(new SetWorldRulesIntent
            {
                Posters = posters, // #4144: "Auto" | "Off" | "Admins" | "Everyone", empty = unchanged
                Signs = signs, // #4249: "Auto" | "Off" | "Admins" | "Everyone", empty = unchanged
                Incidents = incidents, // #4152: "Off" | "Rare" | "Normal", empty = unchanged
                AsteroidFields = asteroidFields, // #4922: a word of Frequency, empty = unchanged
                NightSkip = nightSkip, // #4848: "Off" | "One" | "Two" | "Three" | "All", empty = unchanged
                Festivals = festivals, // #3001: "On" | "Off", empty = unchanged
                FestivalPick = festivalPick, // #3001: a festival key | "calendar", empty = unchanged
                BasesPerWorld = basesPerWorld,       // #2996: -1 = unchanged
                BaseYieldPercent = baseYieldPercent, // #2999: -1 = unchanged
                FriendlyVisitors = friendlyVisitors, // #2602: "On" | "Off", empty = unchanged
                TutorialPolicy = tutorialPolicy, // #2466/#2472/#2498: "Auto" | "Courses" | "OptIn" | "Off", empty = unchanged
                StoryDensity = storyDensity,     // #2472: "Sparse" | "Normal" | "Dense", empty = unchanged
                MachineCatchUpMinutes = machineCatchUpMinutes, // #2269: -1 = unchanged
                WorldTextures = worldTextures,
                ReturnToShip = returnToShip, // #2286
                CreatureAbundance = creatures,
                PlanetEnemies = planetEnemies,
                SpaceNpcEnemies = spaceNpcs,
                AlienUfos = ufos,
                Bandits = bandits,
                InstantTravel = instantTravel,
                KeepInventoryOnDeath = keepInventory,
                KeepShipOnDeath = keepShip,
                EnvironmentalHazards = hazards,
                AutoAim = autoAim,
                StarterTeleporter = starterTeleporter,
                FrontierDanger = frontierDanger,
                BaseVisitors = baseVisitors,
            });

        /// <summary>World admin: publishes a texture for everyone in this world (#1959). The server validates key,
        /// animation, pixels and the alpha rule again, and answers non-admins with a reject toast. False when the
        /// frames are not something the game could show (nothing is sent then).</summary>
        public bool SendPublishWorldTexture(string key, IReadOnlyList<byte[]> frames, int fps)
        {
            if (!BlocksBeyondTheStars.Shared.Textures.TextureTiles.IsValidKey(key) || frames == null
                || !BlocksBeyondTheStars.Shared.Textures.TextureTiles.IsValidAnimation(frames.Count, fps))
            {
                return false;
            }

            string data = BlocksBeyondTheStars.Shared.Textures.WorldTextureCodec.Encode(frames);
            if (data.Length == 0)
            {
                return false;
            }

            Send(new PublishWorldTextureIntent { Key = key, Frames = frames.Count, Fps = frames.Count > 1 ? fps : 0, Data = data });
            return true;
        }

        /// <summary>World admin: takes a world texture back — everyone sees the official one again.</summary>
        public void SendRemoveWorldTexture(string key) => Send(new RemoveWorldTextureIntent { Key = key ?? string.Empty });

        /// <summary>Hyperjump into a (possibly unvisited) star system, arriving in flight mode there.</summary>
        public void SendHyperjumpSystem(string systemId) => Send(new HyperjumpSystemIntent { SystemId = systemId });

        /// <summary>The own pose, stamped with the world it was taken in (#2723) — a pose sent before a WorldReset arrived is
        /// recognised as one from the world just left.</summary>
        public void SendMove(Vector3f pos, float yaw, float pitch, bool climbing = false, bool crouching = false)
            => Send(new MoveIntent
            {
                X = pos.X,
                Y = pos.Y,
                Z = pos.Z,
                Yaw = yaw,
                Pitch = pitch,
                Climbing = climbing,
                Crouching = crouching,
                WorldId = CurrentWorldId,
            }, DeliveryMode.Unreliable);

        public void SendMine(int x, int y, int z) => Send(new MineBlockIntent { X = x, Y = y, Z = z });

        public void SendPlace(int x, int y, int z, string itemKey, string? label = null, int upFace = -1, int yaw = -1, int deviceDir = -1)
            => Send(new PlaceBlockIntent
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

        public void SendSetBeaconLabel(int beaconId, string label)
            => Send(new SetBeaconLabelIntent { BeaconId = beaconId, Label = label ?? string.Empty });

        /// <summary>Name/rename a beam block I own — by E on the pad (opens the transporter, which has a rename button).</summary>
        public void SendSetBeamName(int beamId, string name)
            => Send(new SetBeamNameIntent { BeamId = beamId, Name = name ?? string.Empty });

        /// <summary>Beam from the pad I'm standing at to a chosen destination pad on this world.</summary>
        /// <summary>#2046: toggle a switch (action 0), press a button / start a machine (1), configure a device (2), turn it
        /// (3, #2267) or reset a counter (4, #2263) at a cell. #2268: a device aboard a parked ship names the ship as its
        /// <paramref name="frame"/>, with the ship-local cell.</summary>
        public void SendSetCrystalDevice(int x, int y, int z, int action, int mode = 0, string config = "", string label = "", string frame = "")
            => Send(new SetCrystalDeviceIntent { X = x, Y = y, Z = z, Action = action, Mode = mode, Config = config ?? string.Empty, Label = label ?? string.Empty, Frame = frame ?? string.Empty });

        /// <summary>Something done at a bio lab (#2203): analyse a sample, mix, change or wash a tool, raise a seedling.</summary>
        public void SendBioLab(BioLabIntent intent) => Send(intent);

        public void SendBeamTeleport(int sourceId, int targetId)
            => Send(new BeamTeleportIntent { SourceId = sourceId, TargetId = targetId });

        /// <summary>Name/rename my base on a body (Grundstein) — by E at the stone, or the Map "Rename base" button. #2996: a
        /// player may have several bases on one body, so the core cell says which (without one the server takes the first).</summary>
        public void SendSetBaseName(string bodyId, string name, int? cellX = null, int cellY = 0, int cellZ = 0)
            => Send(new SetBaseNameIntent
            {
                BodyId = bodyId ?? string.Empty,
                Name = name ?? string.Empty,
                HasCell = cellX.HasValue,
                CellX = cellX ?? 0,
                CellY = cellY,
                CellZ = cellZ,
            });

        /// <summary>#2999: reads (<paramref name="collect"/> false) or collects the yield store of my base core at a cell on a
        /// body; the answer arrives as <see cref="YieldStatusReceived"/>.</summary>
        public void SendBaseYield(string bodyId, int cellX, int cellY, int cellZ, bool collect)
            => Send(new YieldIntent
            {
                Action = collect ? YieldIntent.ActionCollect : YieldIntent.ActionStatus,
                Kind = YieldIntent.KindBase,
                BodyId = bodyId ?? string.Empty,
                CellX = cellX,
                CellY = cellY,
                CellZ = cellZ,
            });

        /// <summary>#3036: sets my base core's focus (<c>BaseFocus</c>) — free, any time; the answer is a
        /// <see cref="YieldStatusReceived"/> with the new focus.</summary>
        public void SendBaseFocus(string bodyId, int cellX, int cellY, int cellZ, string focus)
            => Send(new YieldIntent
            {
                Action = YieldIntent.ActionFocus,
                Kind = YieldIntent.KindBase,
                BodyId = bodyId ?? string.Empty,
                CellX = cellX,
                CellY = cellY,
                CellZ = cellZ,
                Focus = focus ?? string.Empty,
            });

        /// <summary>#4901: switches the residents of my base on or off; the answer is a
        /// <see cref="BaseResidentsReceived"/> and a <see cref="YieldStatusReceived"/>.</summary>
        public void SendBaseResidents(string bodyId, int cellX, int cellY, int cellZ, bool on)
            => Send(new YieldIntent
            {
                Action = YieldIntent.ActionResidents,
                Kind = YieldIntent.KindBase,
                BodyId = bodyId ?? string.Empty,
                CellX = cellX,
                CellY = cellY,
                CellZ = cellZ,
                ResidentsOn = on,
            });

        /// <summary>#2999: reads or collects the yield store of my station (aboard it, at its core).</summary>
        public void SendStationYield(string stationId, bool collect)
            => Send(new YieldIntent
            {
                Action = collect ? YieldIntent.ActionCollect : YieldIntent.ActionStatus,
                Kind = YieldIntent.KindStation,
                StationId = stationId ?? string.Empty,
            });

        /// <summary>Rename a commissioned station I built — via the Map "Rename" button or E at the station core.</summary>
        public void SendSetStationName(string stationId, string name)
            => Send(new SetStationNameIntent { StationId = stationId ?? string.Empty, Name = name ?? string.Empty });

        /// <summary>#2952: give a visited star system, planet or moon my own name (empty = its generated name again). Only
        /// I see it — the server lays it over my star map as <see cref="NetBody.CustomName"/>.</summary>
        public void SendSetPlaceName(string placeId, string name)
            => Send(new SetPlaceNameIntent { PlaceId = placeId ?? string.Empty, Name = name ?? string.Empty });

        public void SendCraft(string recipeKey, int count = 1)
            => Send(new CraftIntent { RecipeKey = recipeKey, Count = count });

        /// <summary>Always-available "Dye"/"Glow" action: recolour a held building material (surface tint
        /// and/or a coloured light source). Output is the same item carrying the colour in its key.
        /// <paramref name="slot"/> pins the output to an inventory slot (hotbar action); -1 = first free.</summary>
        public void SendTintCraft(string sourceItemKey, int tint, int glow, int count = 1, int slot = -1)
            => Send(new TintCraftIntent { SourceItemKey = sourceItemKey ?? string.Empty, Tint = tint, Glow = glow, Count = count, Slot = slot });

        /// <summary>Always-available "Shape" action: re-form a held building material into another geometric
        /// shape (sphere/dome/pyramid/ramp/…). Output is the same item carrying the shape index in its key;
        /// shape 0 reverts it to a plain cube. <paramref name="slot"/> pins the output slot; -1 = first free.</summary>
        public void SendShapeCraft(string sourceItemKey, int shape, int count = 1, int slot = -1)
            => Send(new ShapeCraftIntent { SourceItemKey = sourceItemKey ?? string.Empty, Shape = shape, Count = count, Slot = slot });

        /// <summary>Crafts a player-designed form (#843): the micro-voxel bitmap rides along so the server can
        /// register/dedup it, then hands back the material carrying the registered shape index.
        /// <paramref name="slot"/> pins the output slot; -1 = first free.</summary>
        public void SendCustomShapeCraft(string sourceItemKey, string voxels, string name, int count = 1, int slot = -1)
            => Send(new CustomShapeCraftIntent
            {
                SourceItemKey = sourceItemKey ?? string.Empty,
                Voxels = voxels ?? string.Empty,
                Name = name ?? string.Empty,
                Count = count,
                Slot = slot,
            });

        /// <summary>Applies a saved paint design (64×64, or a legacy 32×32 one) to a held building material as an item modifier (the
        /// hotbar "own texture" action). Empty pixels strip the design. <paramref name="slot"/> pins the
        /// output slot; -1 = first free.</summary>
        public void SendPaintCraft(string sourceItemKey, string pixels, int count = 1, int slot = -1)
            => Send(new PaintCraftIntent
            {
                SourceItemKey = sourceItemKey ?? string.Empty,
                Pixels = pixels ?? string.Empty,
                Count = count,
                Slot = slot,
            });
        public void SendFallDamage(float impactSpeed) => Send(new FallDamageIntent { ImpactSpeed = impactSpeed });

        public void SendUnlock(string blueprintKey) => Send(new UnlockBlueprintIntent { BlueprintKey = blueprintKey });
        public void SendChat(string text) => Send(new ChatIntent { Text = text });

        /// <summary>Uploads one Opus-encoded voice frame (~20 ms of microphone) to the server, which relays it
        /// opaquely to the player's radio audience. Sent <see cref="DeliveryMode.Unreliable"/> — a dropped frame
        /// is inaudible and beats a resend. The server stamps the sender id, so it is left empty here.</summary>
        public void SendVoice(byte[] opus, int sequence)
            => Send(new VoiceFrame { Opus = opus ?? Array.Empty<byte>(), Sequence = sequence }, DeliveryMode.Unreliable);

        /// <summary>Sends a <c>/bump</c> bug report with an optional in-game screenshot (JPG bytes). The server
        /// persists a rich snapshot of the reporter's situation and writes the image alongside it. The
        /// caller passes the client's build version so a forwarded report shows the reporter's build rather
        /// than the server's (see <see cref="BumpReport.ClientVersion"/>), and its reply key so the forwarded
        /// row shares the reporter's thread credential (see <see cref="BumpReport.ReplyKey"/>, #1359). The F1 dialog also
        /// passes its title on its own (<see cref="BumpReport.FeedbackTitle"/>, #3508) — the only part the world's admins see.</summary>
        public void SendBumpReport(string description, byte[] image, string clientVersion = "", string replyKey = "",
            string feedbackTitle = "")
            => Send(new BumpReport
            {
                Description = description ?? string.Empty,
                Image = image ?? Array.Empty<byte>(),
                ClientVersion = clientVersion ?? string.Empty,
                ReplyKey = replyKey ?? string.Empty,
                FeedbackTitle = feedbackTitle ?? string.Empty,
            });

        // Admin/cheat console (server validates IsAdmin + the CheatsAllowed rule and replies with a ServerMessage).
        public void SendAdminCommand(string command, string? stringArg = null, int intArg = 0,
            string? targetPlayer = null, float x = 0f, float y = 0f, float z = 0f)
            => Send(new AdminCommandIntent
            {
                Command = command,
                StringArg = stringArg,
                IntArg = intArg,
                TargetPlayer = targetPlayer,
                X = x,
                Y = y,
                Z = z,
            });

        /// <summary>
        /// The quick-bar slot this client shows as selected (#2525): 0 until the player picks another one, and kept
        /// across reconnects. The server keeps (and saves) its own copy and mines with it, so the client re-sends this
        /// slot after every <see cref="Networking.Messages.JoinAccepted"/> and <see cref="WorldReset"/>. Before that, a
        /// restarted game showed slot 0 with the drill while the server still held the slot saved at the quit: a block
        /// in hand, and stone refused. The Unity HUD reads its slot from here, so the slot on screen and the slot
        /// re-sent cannot drift apart.
        /// </summary>
        public int SelectedHotbarSlot { get; private set; }

        /// <summary>Selects a quick-bar slot: remembers it as <see cref="SelectedHotbarSlot"/> and tells the server.</summary>
        public void SendSelectHotbar(int slot)
        {
            SelectedHotbarSlot = slot;
            Send(new SelectHotbarIntent { Slot = slot });
        }

        /// <summary>#2525: re-sends the remembered slot when the client enters a world (join, reconnect, world change).
        /// Marked as a resync, so the server reports no <c>hotbar:select</c> event for it.</summary>
        private void ResyncHotbarSlot() => Send(new SelectHotbarIntent { Slot = SelectedHotbarSlot, Resync = true });

        /// <summary>Rearranges the personal inventory: swap two slots, or stow out of the quick-bar with toSlot=-1
        /// (B58 — customising the quick-bar).</summary>
        public void SendMoveItem(int fromSlot, int toSlot) => Send(new MoveItemIntent { FromSlot = fromSlot, ToSlot = toSlot });

        /// <summary>Wears the gear in a backpack slot (#2110) — or, with <paramref name="fromCargo"/>, in a slot of the ship's
        /// cargo hold (#2289, aboard only); <paramref name="slot"/> −1 = the item's own slot (a module: the first free of
        /// the four module slots).</summary>
        public void SendEquipItem(int fromSlot, int slot = -1, bool fromCargo = false)
            => Send(new EquipItemIntent { FromSlot = fromSlot, Slot = slot, FromCargo = fromCargo });

        /// <summary>Takes worn gear off into a backpack slot (#2110); <paramref name="toSlot"/> −1 = the first free one.</summary>
        public void SendUnequipItem(int slot, int toSlot = -1) => Send(new UnequipItemIntent { Slot = slot, ToSlot = toSlot });

        /// <summary>Permanently destroys every stack of the item sitting in <paramref name="slot"/> — of the
        /// backpack, or of the ship's hold with <paramref name="fromCargo"/> (#599). Irreversible: only call
        /// this behind a confirmation. The starter kit is refused server-side.</summary>
        public void SendDiscardItem(int slot, bool fromCargo = false)
            => Send(new DiscardItemIntent { Slot = slot, FromCargo = fromCargo });

        /// <summary>Throws every sample of one kind out of the sample case (#2301), addressed by its full sample key.
        /// Irreversible: only call this behind a confirmation. The research book keeps the species.</summary>
        public void SendDiscardSample(string item) => Send(new DiscardSampleIntent { Item = item });

        /// <summary>#3870: hands one sample of a kind to the archive of the research station the player is aboard.</summary>
        public void SendGiveSampleToStation(string item) => Send(new GiveSampleToStationIntent { Item = item });

        // --- Ship docking (M18) ---
        public void SendDockRequest(string targetPlayer) => Send(new DockRequestIntent { TargetPlayer = targetPlayer });

        public void SendDockResponse(string requester, bool accept)
            => Send(new DockResponseIntent { Requester = requester, Accept = accept });

        public void SendUndock() => Send(new UndockIntent());

        /// <summary>#2723: walk over into the docked partner's ship while both float in space. The server checks everything
        /// again; "back to my ship" while visiting is <see cref="SendEnterShip"/>.</summary>
        public void SendVisitShip(string hostId) => Send(new VisitShipIntent { HostId = hostId ?? string.Empty });

        // --- Free space flight & combat (M19) ---
        public void SendBuildModule(string moduleKey) => Send(new BuildShipModuleIntent { ModuleKey = moduleKey });

        public void SendUninstallModule(string moduleKey) => Send(new UninstallShipModuleIntent { ModuleKey = moduleKey });

        public void SendEnterSpace() => Send(new EnterSpaceIntent());

        public void SendEnterShip() => Send(new EnterShipIntent());

        public void SendExitShip() => Send(new ExitShipIntent());

        public void SendLeaveSpace() => Send(new LeaveSpaceIntent());

        public void SendTransitLaunchDone() => Send(new TransitLaunchDoneIntent());

        /// <summary>#2242: fly through the wormhole in front of the ship (the server checks range and the rest).</summary>
        public void SendWormholeTransit(string wormholeId) => Send(new WormholeTransitIntent { WormholeId = wormholeId ?? string.Empty });

        /// <summary>Leave space and land on a body (empty = the current body), on a chosen landing pad (item 38;
        /// padIndex -1 = auto-pick the first free pad).</summary>
        public void SendLeaveSpace(string destinationBodyId, int padIndex = -1)
            => Send(new LeaveSpaceIntent { DestinationBodyId = destinationBodyId, PadIndex = padIndex });

        /// <summary>#3069: leave space and land on a player-built base pad, named by its cell on the destination body.</summary>
        public void SendLeaveSpaceToBasePad(string destinationBodyId, int cellX, int cellY, int cellZ)
            => Send(new LeaveSpaceIntent
            {
                DestinationBodyId = destinationBodyId,
                PadIndex = -1,
                HasPadCell = true,
                PadCellX = cellX,
                PadCellY = cellY,
                PadCellZ = cellZ,
            });

        /// <summary>#3069: names a base landing pad I own at a cell on my body and sets who may land on it
        /// (<c>BasePadAccess</c>: 0 only me, 1 me and my allies, 2 everyone).</summary>
        public void SendSetBasePad(int cellX, int cellY, int cellZ, string name, int access)
            => Send(new SetBasePadIntent { CellX = cellX, CellY = cellY, CellZ = cellZ, Name = name ?? string.Empty, Access = access });

        /// <summary>Asks the server for a body's fixed landing pads + their live occupancy (the pad chooser).</summary>
        public void SendRequestLandingPads(string bodyId) => Send(new RequestLandingPadsIntent { BodyId = bodyId });

        /// <summary>Fires a ship weapon at a space entity; the direction is the ship's nose at the moment of
        /// firing so the server can enforce the firing arc (#693). Zero = legacy no-arc behaviour.</summary>
        public void SendFireWeapon(string weaponKey, string targetEntityId, Vector3f dir = default)
            => Send(new FireWeaponIntent { WeaponKey = weaponKey, TargetEntityId = targetEntityId, DirX = dir.X, DirY = dir.Y, DirZ = dir.Z });

        /// <summary>Attacks a planet enemy/creature; the direction is the camera ray of the shot so the
        /// server can validate the claimed target against it (#693). Zero = legacy no-aim behaviour.
        /// <paramref name="charge"/> is the draw of a draw weapon's shot (#4182, the energy bow; 0 = a tap, 1 = fully
        /// drawn) — the server cuts it down to what its own clock allows and ignores it for every other weapon.</summary>
        public void SendAttackEntity(string entityId, Vector3f dir = default, float charge = 0f)
            => Send(new AttackEntityIntent { EntityId = entityId, DirX = dir.X, DirY = dir.Y, DirZ = dir.Z, Charge = charge });

        /// <summary>Reports a shot that hit terrain instead of an entity (#788), so an igniting weapon
        /// (laser/plasma) can set the block alight. Only sent for weapons that ignite — every other miss
        /// stays a purely cosmetic tracer.</summary>
        public void SendShootBlock(int x, int y, int z)
            => Send(new ShootBlockIntent { X = x, Y = y, Z = z });

        /// <summary>Asks the server to save the world + players to disk now (explicit save).</summary>
        public void SendSaveGame() => Send(new SaveGameIntent());

        /// <summary>Fires the ship's tractor beam to pull in salvage. Pass the auto-locked drop's id so the server
        /// pulls THAT drop in from a generous range; empty falls back to a blind radius sweep.</summary>
        public void SendTractorPull(string targetEntityId = "") => Send(new TractorPullIntent { TargetEntityId = targetEntityId });

        public void SendConsume(string itemKey) => Send(new ConsumeItemIntent { ItemKey = itemKey });

        /// <summary>The Feed action (#2018): throw one piece of the food in <paramref name="slot"/> to a begging herd.</summary>
        public void SendThrowFood(int slot) => Send(new ThrowFoodIntent { Slot = slot });

        /// <summary>#3766: lift one block of the selected hotbar stack over the head (<paramref name="carry"/>), or put it back.</summary>
        public void SendCarryBlock(bool carry) => Send(new CarryBlockIntent { Carry = carry });

        /// <summary>#3766: throw the carried block along the view direction; the server flies it and books the hit.</summary>
        public void SendThrowBlock(float dirX, float dirY, float dirZ) => Send(new ThrowBlockIntent { DirX = dirX, DirY = dirY, DirZ = dirZ });

        /// <summary>Uses the held gadget at the aim point. <paramref name="alt"/> (#3908) is the gadget's alternative
        /// action — only the Resonance Blaster on the other side reads it: false shapes a sound block, true dissolves the
        /// sound block aimed at.</summary>
        public void SendUseGadget(string gadgetKey, Vector3f target, bool alt = false)
            => Send(new UseGadgetIntent { GadgetKey = gadgetKey, X = target.X, Y = target.Y, Z = target.Z, Alt = alt });

        public void SendRequestKnownNpcs() => Send(new RequestKnownNpcsIntent());

        /// <summary>#2717: asks who lives at the player's base on a body (E at the core); the answer arrives as
        /// <see cref="BaseResidentsReceived"/>.</summary>
        public void SendRequestBaseResidents(string bodyId, int? cellX = null, int cellY = 0, int cellZ = 0)
            => Send(new RequestBaseResidentsIntent
            {
                BodyId = bodyId ?? string.Empty,
                HasCell = cellX.HasValue, // #2996: which of my bases on the body
                CellX = cellX ?? 0,
                CellY = cellY,
                CellZ = cellZ,
            });

        /// <summary>The preferences the server must know because it initiates what they silence: the NPC radio calls
        /// (#1119) and — since #2462 (B31) — VEGA's hints mute, so a muted hint is held back instead of burned unseen.
        /// Both on every call: send it at join and whenever either setting changes.</summary>
        public void SendSetNpcCalls(int mode, bool vegaHintsMuted)
            => Send(new SetNpcCallsIntent { Mode = mode, VegaHintsMuted = vegaHintsMuted });

        public void SendCopyBuild(int x1, int y1, int z1, int x2, int y2, int z2, string name)
            => Send(new CopyBuildIntent { X1 = x1, Y1 = y1, Z1 = z1, X2 = x2, Y2 = y2, Z2 = z2, Name = name });

        public void SendPasteBuild(string code, int x, int y, int z)
            => Send(new PasteBuildIntent { Code = code, X = x, Y = y, Z = z });

        public void SendLoadRation(string itemKey, int count) => Send(new LoadRationIntent { ItemKey = itemKey, Count = count });

        public void SendTeleportToShip() => Send(new TeleportToShipIntent());

        /// <summary>"Back to my ship" (#2286): the pause menu asks the server to put the stuck on-foot player back aboard
        /// their own ship. The server answers with a RespawnNotice snap, or an <c>@srv.return_ship.*</c> reject toast.</summary>
        public void SendReturnToShip() => Send(new ReturnToShipIntent());

        /// <summary>Suit teleporter: beam to an allied player on the same body (#1056; server validates everything).</summary>
        public void SendTeleportToPlayer(string targetPlayerId) => Send(new TeleportToPlayerIntent { TargetPlayerId = targetPlayerId });

        /// <summary>#2994/#2995: the teleporter jumps to a place on this body — a base core, beam pad or beacon by its cell, a map
        /// marker by its id, or (Quantum Teleporter) a free point by X/Z. The server finds and checks the place.</summary>
        public void SendTeleportToPoint(string kind, float x, float y, float z, string targetId = "")
            => Send(new TeleportToPointIntent { Kind = kind ?? string.Empty, X = x, Y = y, Z = z, TargetId = targetId ?? string.Empty });

        public void SendToggleStealth() => Send(new ToggleStealthIntent());

        public void SendSetJetpack(bool active) => Send(new SetJetpackIntent { Active = active });

        /// <summary>The glider opened or closed (#2296). The glide is local movement; the server checks the worn glider
        /// (a refusal comes back as an <c>ActionRejected</c> with action <c>"glider"</c>) and shows the wing to others.</summary>
        public void SendSetGliding(bool active) => Send(new SetGlidingIntent { Active = active });

        /// <summary>The energy rope was let go (#2319): the server forgets the anchor it shows to others. The shot goes
        /// through <see cref="SendUseGadget"/> with the hit point; the pull is local movement.</summary>
        public void SendReleaseRope() => Send(new ReleaseRopeIntent());

        /// <summary>Suit lamp on/off (#1077) — informational, feeds VEGA's context tips only.</summary>
        public void SendSetLamp(bool on) => Send(new SetLampIntent { On = on });

        public void SendSetSeated(bool active) => Send(new SetSeatedIntent { Active = active });

        /// <summary>Sits down on the seat at a cell (#2122): the server checks that the seat is there, in reach and
        /// free, and answers a refusal with an <c>ActionRejected</c> whose action is <c>"seat"</c>.</summary>
        public void SendSitDown(int x, int y, int z) => Send(new SetSeatedIntent { Active = true, HasCell = true, X = x, Y = y, Z = z });

        /// <summary>#4573: lies down in the bed at a cell, so the others see it; <see cref="SendSetSeated"/> (false) gets up.
        /// #4848: <paramref name="untilMorning"/> = the player wants to sleep until morning.</summary>
        public void SendLieDown(int x, int y, int z, bool untilMorning = false)
            => Send(new SetSeatedIntent { Lying = true, HasCell = true, X = x, Y = y, Z = z, UntilMorning = untilMorning });

        public void SendSetEva(bool active) => Send(new SetEvaIntent { Active = active });

        public void SendDisassemble(string itemKey) => Send(new DisassembleIntent { ItemKey = itemKey });

        public void SendScan(string subjectType, string subjectKey, string? entityId = null, (int X, int Y, int Z)? cell = null)
            => Send(new ScanIntent
            {
                SubjectType = subjectType,
                SubjectKey = subjectKey,
                EntityId = entityId ?? string.Empty,
                HasCell = cell.HasValue, // #3007: the block's cell, so distinct scans can be told apart
                CellX = cell?.X ?? 0,
                CellY = cell?.Y ?? 0,
                CellZ = cell?.Z ?? 0,
            });

        public void SendScanEntity(string entityId) => Send(new ScanEntityIntent { EntityId = entityId });

        /// <summary>#2140: survey a body of the current star system with the ship's planet scanner ("" = where the ship is).</summary>
        public void SendPlanetScan(string bodyId) => Send(new PlanetScanIntent { BodyId = bodyId ?? string.Empty });

        /// <summary>#2158: tells the others what I just did so they can draw it — <paramref name="kind"/> is one of
        /// <c>FxActionKinds</c>, <paramref name="itemKey"/> the held item (or the ship module in space; "" = bare hands),
        /// <paramref name="from"/>/<paramref name="to"/> world positions (muzzle → impact) in my current world's frame.
        /// Cosmetic and best-effort (unreliable): the server rate-limits it (~12/s) and drops anything implausible.</summary>
        public void SendFx(byte kind, string itemKey, Vector3f from, Vector3f to, bool hit)
            => Send(new FxIntent
            {
                Kind = kind,
                ItemKey = itemKey ?? string.Empty,
                FromX = from.X,
                FromY = from.Y,
                FromZ = from.Z,
                ToX = to.X,
                ToY = to.Y,
                ToZ = to.Z,
                Hit = hit,
            }, DeliveryMode.Unreliable);

        public void SendLootContainer(string containerId) => Send(new LootContainerIntent { ContainerId = containerId });

        public void SendDepositContainer(string containerId) => Send(new DepositContainerIntent { ContainerId = containerId });

        /// <summary>Dedicate a crate to specific base item keys (#1032); an empty array clears the filter.</summary>
        public void SendSetContainerFilter(string containerId, string[] items)
            => Send(new SetContainerFilterIntent { ContainerId = containerId, Items = items ?? System.Array.Empty<string>() });

        /// <summary>#2436: open (or close) the crate screen for a crate — the server answers with its contents and keeps
        /// them fresh while it is open.</summary>
        public void SendOpenContainer(string containerId, bool open = true)
            => Send(new OpenContainerIntent { ContainerId = containerId, Open = open });

        /// <summary>#2436: move one kind of item between the backpack and a crate (one stack, or every stack with
        /// <paramref name="all"/>). #2729: <paramref name="fromSlot"/> is the clicked backpack slot, so that very stack goes
        /// in rather than the first one of the same item (-1 = the first, as before).</summary>
        public void SendMoveContainerItem(string containerId, string item, bool toContainer, bool all = false, int fromSlot = -1)
            => Send(new MoveContainerItemIntent { ContainerId = containerId, Item = item ?? string.Empty, ToContainer = toContainer, All = all, FromSlot = fromSlot });

        /// <summary>Move items between the personal inventory and the ship's cargo hold. <paramref name="item"/> = ""
        /// with <paramref name="bulkAll"/> = true is "stow all" / "take all"; otherwise it moves all of one item.
        /// #2729: <paramref name="fromSlot"/> (a slot of the source side) moves exactly that stack, and
        /// <paramref name="count"/> &gt; 0 only that many items of it — or, without a slot, that many of
        /// <paramref name="item"/> across its stacks.</summary>
        public void SendMoveCargoItem(bool toCargo, string item = "", bool bulkAll = false, bool quiet = false, int fromSlot = -1, int count = 0)
            => Send(new MoveCargoItemIntent
            {
                ToCargo = toCargo,
                Item = item ?? string.Empty,
                BulkAll = bulkAll,
                Quiet = quiet,
                FromSlot = fromSlot,
                Count = count,
            });

        // --- Crashed-ship wreck repair / claim ---
        public void SendRepairWreck(int x, int y, int z, string itemKey)
            => Send(new RepairWreckIntent { X = x, Y = y, Z = z, ItemKey = itemKey });

        public void SendClaimWreck() => Send(new ClaimWreckIntent());

        // --- Own-ship repair (hull stat + missing design hull cells) ---
        public void SendRepairShip(string mode) => Send(new RepairShipIntent { Mode = mode });

        public void SendRepairShipCell(int x, int y, int z)
            => Send(new RepairShipIntent { Mode = "cell", X = x, Y = y, Z = z });

        // --- Player-to-player trade ---
        public void SendTradeRequest(string targetPlayer) => Send(new TradeRequestIntent { TargetPlayer = targetPlayer });

        public void SendTradeRespond(bool accept) => Send(new TradeRespondIntent { Accept = accept });

        public void SendTradeOffer(NetTradeItem[] items) => Send(new TradeOfferIntent { Items = items });

        public void SendTradeKnowledge(int amount) => Send(new TradeKnowledgeIntent { Amount = amount });

        /// <summary>#4237: sets the credits offered on this side of the open trade (the server caps it at the wallet).</summary>
        public void SendTradeCredits(int amount) => Send(new TradeCreditsIntent { Amount = amount });

        public void SendTradeConfirm() => Send(new TradeConfirmIntent());

        public void SendTradeCancel() => Send(new TradeCancelIntent());

        // Reports the ship's position while flying in space (for server-side collision).
        public void SendShipMove(Vector3f pos, float yaw = 0f) => Send(new ShipMoveIntent { X = pos.X, Y = pos.Y, Z = pos.Z, Yaw = yaw });

        /// <summary>EVA build/mine on a voxel structure (item 20 S2). Design-local cell coords.</summary>
        public void SendStructureEdit(string structureId, int x, int y, int z, bool mine, string itemKey = "",
            int upFace = -1, int yaw = -1, int deviceDir = -1)
            => Send(new StructureEditIntent
            {
                StructureId = structureId,
                X = x,
                Y = y,
                Z = z,
                Mine = mine,
                ItemKey = itemKey,
                UpFace = upFace,
                Yaw = yaw,
                DeviceDir = deviceDir,
            });

        /// <summary>Deploy a station core in front of the suit to start a player-built station (item 20 S4).</summary>
        public void SendDeployStationCore() => Send(new DeployStationCoreIntent());

        public void SendBoardStation(string stationId) => Send(new BoardStationIntent { StationId = stationId });

        public void SendLeaveStation() => Send(new LeaveStationIntent());

        /// <summary>#1842: switch zero-g construction mode on the boarded player station on/off for this player.</summary>
        public void SendSetStationZeroG(bool enabled) => Send(new SetStationZeroGIntent { Enabled = enabled });

        public void SendUseStation(string station) => Send(new UseStationIntent { Station = station });

        /// <summary>#1072: ask where the nearest station of this kind is (a CraftingStation name, "research" or "shipbuild").</summary>
        public void SendLocateStation(string station) => Send(new LocateStationIntent { Station = station });
        public void SendDoorInteract(int doorId) => Send(new DoorInteractIntent { DoorId = doorId });

        /// <summary>E on a placed heal tank: make it the custom spawn point (issue #461).</summary>
        public void SendSetSpawnPoint(int x, int y, int z) => Send(new SetSpawnPointIntent { X = x, Y = y, Z = z });

        /// <summary>Ask the server to hold (or release) the world while the local player sits in a menu. Only
        /// honoured while they are the sole player — the answer arrives as <see cref="PauseStateReceived"/>.</summary>
        public void SendPause(bool paused) => Send(new PauseIntent { Paused = paused });

        /// <summary>Answers a deferred death respawn: wake at the home spawn or at the ship (issue #462).</summary>
        public void SendRespawnChoice(bool useCustomSpawn) => Send(new RespawnChoiceIntent { UseCustomSpawn = useCustomSpawn });

        /// <summary>Claim the factory you're standing at by spending an access code (it becomes your base).</summary>
        public void SendClaimStructure(int factoryId) => Send(new ClaimStructureIntent { FactoryId = factoryId });

        /// <summary>Downloads the data cube the player is standing at into their arcade collection. The client
        /// resolves which game the cube holds (from its seed); the server validates proximity to the cube.</summary>
        public void SendUnlockGame(int cubeId, string gameKey) => Send(new UnlockGameIntent { CubeId = cubeId, GameKey = gameKey ?? string.Empty });

        // Story: pick up a net fragment I'm standing at; and (admin) choose the active story pack.
        public void SendNetFragmentFound(int fragmentId) => Send(new NetFragmentFoundIntent { FragmentId = fragmentId });
        public void SendStorySelect(string storyId) => Send(new StorySelectIntent { StoryId = storyId ?? string.Empty });
        public void SendCoreHackTick() => Send(new CoreHackIntent());                                  // channel the core hack
        public void SendCoreDialogueChoice(int choiceIndex) => Send(new CoreDialogueChoiceIntent { ChoiceIndex = choiceIndex }); // duel rebuttal
        public void SendRequestStoryResolution() => Send(new RequestStoryResolutionIntent());          // #1124: watch the ending again

        /// <summary>Pours items into a station's SPS relay conversion (#1125). The server clamps the count
        /// to what is missing and what the player holds, so int.MaxValue means "give everything I have".</summary>
        public void SendContributeRelay(string stationId, string item, int count)
            => Send(new ContributeRelayIntent { StationId = stationId ?? string.Empty, Item = item ?? string.Empty, Count = count });

        /// <summary>Reports a finished minigame run so the server can grant a knowledge reward.</summary>
        public void SendMinigameResult(string gameKey, int score, int rating, bool completed)
            => Send(new MinigameResultIntent { GameKey = gameKey ?? string.Empty, Score = score, Rating = rating, Completed = completed });

        // --- Far terrain (#1821) ---

        /// <summary>Asks for the persisted builds of far-view tiles: flat (tileX, tileZ) pairs on the canonical grid.</summary>
        public void SendFarTerrainTileRequest(int[] tilePairs)
            => Send(new FarTerrainTileRequest { WorldId = CurrentWorldId, Tiles = tilePairs });

        // --- Navigation & missions (M23) ---
        public void SendRequestStarMap() => Send(new RequestStarMap());

        public void SendTravel(string bodyId) => Send(new TravelIntent { DestinationBodyId = bodyId });

        public void SendRequestMissions() => Send(new RequestMissions());

        public void SendAcceptMission(string missionId) => Send(new AcceptMissionIntent { MissionId = missionId });

        public void SendTurnInMission(string missionId) => Send(new TurnInMissionIntent { MissionId = missionId });

        /// <summary>Posts a player-created mission (item 31): objectives others can complete + a staked reward, and (#4238)
        /// the credits staked beside it — 0 = none; the server caps the stake and takes it from the wallet.</summary>
        public void SendCreateMission(string title, string description, NetMissionObjective[] objectives, NetReward[] rewards, int credits = 0)
            => Send(new CreateMissionIntent { Title = title, Description = description, Objectives = objectives, Rewards = rewards, Credits = credits });

        public void SendAppearance(int skin, int torso, int arms, int legs, int hull = 0, int voice = 0)
            => Send(new SetAppearanceIntent { Skin = skin, Torso = torso, Arms = arms, Legs = legs, Hull = hull, Voice = voice }); // voice: #3767

        /// <summary>Sends the player's custom pixel face (empty clears it). Sent on join and on each edit —
        /// out of band from the presence stream.</summary>
        public void SendFace(string pixels) => Send(new SetFaceIntent { Pixels = pixels ?? string.Empty });

        /// <summary>Sends one of the player's avatar body-paint paintings (torso/arms/legs/helmet; empty
        /// clears it). Sent per painted part on join and on each edit — out of band from presence (#874).</summary>
        public void SendBodyPaint(int part, string pixels)
            => Send(new SetBodyPaintIntent { Part = part, Pixels = pixels ?? string.Empty });

        /// <summary>Sets (or, with an empty model, clears) the player's own look for a tool (#1963). Shares the
        /// server's 2 s appearance throttle with the face and the body paintings — pace the sends.</summary>
        public void SendToolLook(string itemKey, string model)
            => Send(new SetToolLookIntent { ItemKey = itemKey ?? string.Empty, Model = model ?? string.Empty });

        /// <summary>Paints a design (64×64, or a legacy 32×32 one) onto a placed world block (empty pixels clears the paint). The
        /// server dedups the bitmap into the save-global design registry and answers via the ordinary
        /// <see cref="BlockChanged"/> path (+ a <see cref="PaintDesignData"/> when the design is new).</summary>
        public void SendPaintBlock(int x, int y, int z, string pixels)
            => Send(new PaintBlockIntent { X = x, Y = y, Z = z, Pixels = pixels ?? string.Empty });

        public void SendCraftShip(string shipType) => Send(new CraftShipIntent { ShipType = shipType });

        public void SendSwitchShip(string shipId) => Send(new SwitchShipIntent { ShipId = shipId });

        // --- Player alliances ---
        /// <summary>Asks the server for the current alliance roster (sent when the Alliances tab opens).</summary>
        public void SendRequestAllianceList() => Send(new RequestAllianceListIntent());

        /// <summary>Proposes an alliance to another player (they must accept before it forms).</summary>
        public void SendRequestAlliance(string targetPlayerId) => Send(new RequestAllianceIntent { TargetPlayerId = targetPlayerId ?? string.Empty });

        /// <summary>Accepts or declines a pending alliance request from another player.</summary>
        public void SendAllianceResponse(string requesterId, bool accept)
            => Send(new AllianceResponseIntent { RequesterId = requesterId ?? string.Empty, Accept = accept });

        // --- Crews (#1216) ---
        /// <summary>Runs one crew verb (create/invite/accept/decline/leave/kick/rename/disband/list). One
        /// envelope intent for the whole feature; unused fields stay empty.</summary>
        public void SendCrewAction(string kind, string name = "", string targetPlayerId = "")
            => Send(new CrewActionIntent { Kind = kind ?? string.Empty, Name = name ?? string.Empty, TargetPlayerId = targetPlayerId ?? string.Empty });

        // --- Map markers + ping (#1217) ---
        /// <summary>Creates (empty id) or updates (own id) a named map marker on the current world.</summary>
        public void SendMarkerSet(string id, float x, float y, float z, string label, int icon, int color, bool shared)
            => Send(new MarkerActionIntent { Kind = "set", Id = id ?? string.Empty, X = x, Y = y, Z = z, Label = label ?? string.Empty, Icon = icon, Color = color, Shared = shared });

        /// <summary>Deletes one of my markers.</summary>
        public void SendMarkerRemove(string id) => Send(new MarkerActionIntent { Kind = "remove", Id = id ?? string.Empty });

        /// <summary>Raises a transient "look here" ping at a world position (server-side TTL + rate limit).</summary>
        public void SendMarkerPing(float x, float y, float z)
            => Send(new MarkerActionIntent { Kind = "ping", X = x, Y = y, Z = z });

        // --- Player notes (#1844) ---
        /// <summary>Creates (empty id) or updates (own id) a titled note. The server clamps, screens and echoes
        /// the whole list back.</summary>
        public void SendNoteSet(string id, string title, string body)
            => Send(new NoteActionIntent { Kind = "set", Id = id ?? string.Empty, Title = title ?? string.Empty, Body = body ?? string.Empty });

        /// <summary>Deletes one of my notes.</summary>
        public void SendNoteRemove(string id) => Send(new NoteActionIntent { Kind = "remove", Id = id ?? string.Empty });

        /// <summary>Ends an existing alliance with a partner (one-sided — either side may dissolve it).</summary>
        public void SendDissolveAlliance(string partnerId) => Send(new DissolveAllianceIntent { PartnerId = partnerId ?? string.Empty });

        // --- Creature taming + companions ---
        /// <summary>A response in the taming ritual ("feed" / "calm" / "approach" / "space" / "cancel"). The
        /// ritual is started by right-clicking the creature_translator gadget (SendUseGadget).</summary>
        public void SendTameRespond(string creatureId, string response)
            => Send(new TameRespondIntent { CreatureId = creatureId ?? string.Empty, Response = response ?? string.Empty });

        /// <summary>Asks the server for the player's companion roster (sent when the Companions tab opens).</summary>
        public void SendRequestCompanions() => Send(new RequestCompanionsIntent());

        // --- Bandits ---
        /// <summary>The player's answer to a bandit demand: hand the goods over (comply) or refuse.</summary>
        public void SendBanditResponse(int demandId, bool comply)
            => Send(new BanditResponseIntent { DemandId = demandId, Comply = comply });

        /// <summary>Rename a companion I own.</summary>
        public void SendSetCompanionName(string companionId, string name, bool useNameTag = false)
            => Send(new SetCompanionNameIntent { CompanionId = companionId ?? string.Empty, Name = name ?? string.Empty, UseNameTag = useNameTag });

        /// <summary>Release a companion (untame it).</summary>
        public void SendReleaseCompanion(string companionId) => Send(new ReleaseCompanionIntent { CompanionId = companionId ?? string.Empty });

        /// <summary>Feeds a companion one bait item to raise its bond (#1225).</summary>
        public void SendFeedCompanion(string companionId) => Send(new FeedCompanionIntent { CompanionId = companionId ?? string.Empty });

        /// <summary>#3344: one companion follows me — or stays home (a planet pet) / waits on board (a travelling one).</summary>
        public void SendSetCompanionFollow(string companionId, bool following)
            => Send(new SetCompanionFollowIntent { CompanionId = companionId ?? string.Empty, Following = following });

        /// <summary>#3344: "Take all" (true) / "Leave all" (false) in the Companions tab.</summary>
        public void SendSetAllCompanionsFollow(bool following) => Send(new SetCompanionFollowIntent { All = true, Following = following });

        /// <summary>#3344: "Set home here" — the spot I stand on becomes the home of a planet pet that stays home.</summary>
        public void SendSetCompanionHomeHere(string companionId)
            => Send(new SetCompanionFollowIntent { CompanionId = companionId ?? string.Empty, SetHomeHere = true });

        // --- Hover speeders ---
        /// <summary>Deploy a speeder in front of the player (reuses the gadget path on the speeder item).</summary>
        public void SendDeploySpeeder(Vector3f at) => SendUseGadget("speeder", at);

        /// <summary>Board a parked speeder I own.</summary>
        public void SendEnterSpeeder(string speederId) => Send(new EnterSpeederIntent { SpeederId = speederId ?? string.Empty });

        /// <summary>Dismount the speeder I'm driving.</summary>
        public void SendExitSpeeder() => Send(new ExitSpeederIntent());

        // --- #2113: the monorail ---

        /// <summary>Boards a train's wagon: standing (seat −1) or on a seat.</summary>
        public void SendEnterTrain(string trainId, int wagon, int seat = -1)
            => Send(new EnterTrainIntent { TrainId = trainId ?? string.Empty, Wagon = wagon, Seat = seat });

        public void SendExitTrain() => Send(new ExitTrainIntent());

        /// <summary>The cab's panel: −1 leaves a setting unchanged (#3446: <paramref name="passengers"/> — villagers ride along).</summary>
        public void SendSetTrain(string trainId, int speed = -1, int halt = -1, int autopilot = -1, int passengers = -1)
            => Send(new SetTrainIntent { TrainId = trainId ?? string.Empty, Speed = speed, Halt = halt, Autopilot = autopilot, Passengers = passengers });

        public void SendStowTrain(string trainId) => Send(new StowTrainIntent { TrainId = trainId ?? string.Empty });

        /// <summary>A rider's pose aboard a train: the wagon-local offset in the frame (#2113).</summary>
        public void SendFramedMove(string frameId, Vector3f local, float yaw, float pitch)
            => Send(new MoveIntent { FrameId = frameId ?? string.Empty, X = local.X, Y = local.Y, Z = local.Z, Yaw = yaw, Pitch = pitch, WorldId = CurrentWorldId }, DeliveryMode.Unreliable);

        /// <summary>Pack a deployed speeder back into the item.</summary>
        public void SendStowSpeeder(string speederId) => Send(new StowSpeederIntent { SpeederId = speederId ?? string.Empty });

        /// <summary>#4504: the driver of an armed vehicle (the Guardian speeder) pulls the trigger; the server picks the target.</summary>
        public void SendVehicleFire(string speederId) => Send(new VehicleFireIntent { SpeederId = speederId ?? string.Empty });

        /// <summary>Refuel a speeder from an energy cell in my inventory.</summary>
        public void SendRefuelSpeeder(string speederId) => Send(new RefuelSpeederIntent { SpeederId = speederId ?? string.Empty });

        /// <summary>Report a hard collision while driving (the server computes the hull damage).</summary>
        public void SendSpeederImpact(string speederId, float speed)
            => Send(new SpeederImpactIntent { SpeederId = speederId ?? string.Empty, Speed = speed });

        /// <summary>Ask the landed ship to bring one of my deployed vehicles back beside it (#1661).</summary>
        public void SendRecallVehicle(string vehicleId) => Send(new RecallVehicleIntent { VehicleId = vehicleId ?? string.Empty });

        /// <summary>#4260: at the vehicle workshop block on (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) —
        /// build what stands in its box into the own design for <paramref name="kind"/> (<c>speeder</c> / <c>boat</c>), or
        /// with <paramref name="reset"/> give the kind its standard design back.</summary>
        public void SendBuildVehicleDesign(int x, int y, int z, string kind, bool reset)
            => Send(new BuildVehicleDesignIntent { X = x, Y = y, Z = z, Kind = kind ?? string.Empty, Reset = reset });

        /// <summary>Pumps the transport and dispatches up to one frame's worth of queued payloads; call once
        /// per frame from a MonoBehaviour Update. Anything beyond the budget stays queued for the next frame
        /// (#963), so a backlog costs a few paced frames instead of one multi-second freeze.</summary>
        public void Poll()
        {
            _transport.Poll(); // fills _inbox via EnqueuePayload
            _worldOrder.Advance(_sinceLastPoll.Elapsed.TotalSeconds);
            _sinceLastPoll.Restart();

            if (_refusedServer)
            {
                _inbox.Clear(); // #2222: nothing of a server this client refused reaches the host
                return;
            }

            int dispatched = 0, chunks = 0;
            while (_inbox.Count > 0 && dispatched < MaxDispatchPerPoll)
            {
                // Chunks are capped separately; stop once that cap is hit and the next payload is a chunk,
                // rather than reordering the stream (block edits must not overtake the chunk they patch).
                if (chunks >= MaxChunksPerPoll && IsChunkItem(_inbox.Peek()))
                {
                    break;
                }

                var item = _inbox.Dequeue();
                dispatched++;
                bool isChunk = IsChunkItem(item);
                if (isChunk)
                {
                    chunks++;
                }

                if (!_joined && IsWorldStreamItem(item))
                {
                    // #1534: the world stream overtook the JoinAccepted on the other channel — park it.
                    if (_heldBeforeJoin.Count < MaxHeldWorldStream)
                    {
                        _heldBeforeJoin.Enqueue(item);
                    }

                    continue;
                }

                if (isChunk)
                {
                    long started = System.Diagnostics.Stopwatch.GetTimestamp(); // #4044: decode + handler of one chunk
                    DispatchItem(item);
                    ChunkWorkStats.Receive.AddSince(started);
                }
                else
                {
                    DispatchItem(item);
                }
            }
        }

        /// <summary>Cheap "is this a chunk?" test used by the receive budget — decoding twice would defeat the
        /// purpose, so it peeks at the codec's type tag instead.</summary>
        private static bool IsChunkPayload(byte[] payload) => NetCodec.IsMessageType<ChunkDataMessage>(payload);

        private void Send(object message, DeliveryMode mode = DeliveryMode.ReliableOrdered)
            => _transport.Send(NetCodec.Encode(message), mode);

        private void OnPayload(byte[] payload) => Dispatch(NetCodec.Decode(payload));

        private void Dispatch(object? message)
        {
            if (message is null || !MessageHandlers.TryGetValue(message.GetType(), out var handler))
            {
                return; // an unknown tag decodes to null and a type without an entry is ignored — as the switch did
            }

            handler(this, message);
        }

        public void Dispose()
        {
            _transport.Disconnect();
            _transport.Dispose();
        }
    }
}
