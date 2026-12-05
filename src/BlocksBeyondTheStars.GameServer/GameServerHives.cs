// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Beehives and honey (#4270). One block in two states (<see cref="HiveRules"/>): the empty <c>beehive</c> and the full
/// <c>beehive_full</c>. See <c>docs/developer/HIVES_AND_HONEY.md</c>.
/// <list type="bullet">
/// <item><b>Harvest</b> (<see cref="TryHarvestHive"/>, the first step of <see cref="BreakBlockCore"/>): breaking a FULL hive
/// banks its drops — <c>toxic_honey</c> instead of <c>honey</c> where the world's honey insect is poisonous
/// (<see cref="HoneyInsects"/>) — and leaves the EMPTY hive standing. The player, the base gardener, an NPC and a drill all
/// break through that one path, so all of them harvest the same way. Breaking an empty hive is an ordinary break — except
/// for a player right after a harvest: the cell's grace (<see cref="HiveHitInGrace"/>) swallows a held button's hits.</item>
/// <item><b>Refill</b> (<see cref="TickHives"/>): an empty hive joins its world's gathering list
/// (<see cref="WorldMetadata.Hives"/>, persisted) the moment a <c>beehive</c> block is set in a cell — placed, left by a
/// harvest, stamped — and counts down <see cref="HiveFillSeconds"/> of gathering. While its chunk is loaded the clock runs
/// only while the hive can gather (<see cref="HiveRules.CanGather"/>; the answer is cached for
/// <see cref="HiveGatherCacheSeconds"/>); while it is not loaded the clock runs and the swap waits for the chunk. At zero the
/// block becomes <c>beehive_full</c>.</item>
/// <item><b>Ownership</b>: both swaps are server writes with an EMPTY owner, which keeps the cell's last editor — the player
/// who placed the hive stays its owner for the base gardener, a visitor who harvests never becomes one, and a wild hive
/// (terrain generation 53) never gets one.</item>
/// <item><b>Placement hint</b> (<see cref="OnHivePlaced"/>): a hive with no flower in reach is never refused; VEGA says once
/// what is missing (at most one line per player every <see cref="HiveHintCooldownSeconds"/>).</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Seconds of gathering an empty hive needs before it is full (<see cref="HiveRules.FillSeconds"/>, five
    /// minutes).</summary>
    internal const int HiveFillSeconds = HiveRules.FillSeconds;

    /// <summary>The gathering list of a world is stepped this often (seconds of server time) — every hive of the list moves
    /// on by this much per step.</summary>
    private const int HiveStepSeconds = 5;

    /// <summary>How long one hive's "can it gather" answer is kept before the flowers, the room, the sky and the weather
    /// are asked again (seconds of server time). The flower search reads a few thousand cells, so it is not done every
    /// step.</summary>
    private const double HiveGatherCacheSeconds = 30.0;

    /// <summary>A changed gathering list (a hive joined, turned full or went) is written at most this often (seconds of
    /// server time). The countdown itself rides along with every full save (autosave, checkpoint, shutdown).</summary>
    private const double HiveSaveSeconds = 60.0;

    /// <summary>The placement hint is said at most once per player in this many seconds — ten hives set down in a row on
    /// bare rock get one line, not ten.</summary>
    private const double HiveHintCooldownSeconds = 60.0;

    /// <summary>How long a just-harvested hive ignores a player's mine hits (seconds of server time). The client sends a
    /// hit every 0.22–0.28 s while the button is held and an empty hive breaks by hand in one hit, so without this grace
    /// a held button would take the honey and, a quarter of a second later, the hive itself.</summary>
    private const double HiveGraceSeconds = 0.8;

    /// <summary>Every hit the grace swallows keeps it running until at least this many seconds after that hit: one
    /// continuous hold never breaks the hive; letting go for longer than this and pressing again does.</summary>
    private const double HiveGraceExtendSeconds = 0.6;

    /// <summary>The VEGA line of a hive placed with no flower in reach.</summary>
    internal const string HiveNoFlowersLine = "vega.sys.hive_no_flowers";

    // The cells next to a hive that may be the inside of its room: above first (a hive on a floor), then the four sides.
    private static readonly Vector3i[] HiveRoomFaces =
    {
        new(0, 1, 0), new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1), new(0, -1, 0),
    };

    private bool _hiveIdsResolved;
    private ushort _hiveEmptyId;
    private ushort _hiveFullId;
    private readonly HashSet<ushort> _blossomIds = new();

    // Per world (location id): the uptime of its next gathering step (one shared gate would give every step to the world
    // that is ticked first, see _npcRestoreAt).
    private readonly Dictionary<string, double> _hiveStepAt = new();

    // Per hive (world, canonical cell): the cached "can it gather" answer and the uptime until which it holds.
    private readonly Dictionary<(string World, Vector3i Cell), (bool Ok, double Until)> _hiveGatherCache = new();

    // Per world (location id): the just-harvested hive cells (canonical) and the uptime until which a player's hit on them
    // is swallowed. An entry goes when it is asked after it ran out, when its cell no longer holds the empty hive, or in
    // the world's next TickHives after it ran out.
    private readonly Dictionary<string, Dictionary<Vector3i, double>> _hiveGrace = new();

    // Per player id: the uptime from which on the placement hint may be said again.
    private readonly Dictionary<string, double> _hiveHintAt = new(StringComparer.Ordinal);

    // The gathering list changed since it was last written, and the uptime from which on the next coalesced write may run.
    // A hive that JOINED the list is written on the very next TickHives, whatever the gate says (_hivesAdded): its block
    // edit is already on disk (the repository writes every SetBlock at once), so a crash must not lose its list entry.
    private bool _hivesDirty;
    private bool _hivesAdded;
    private double _hivesSaveAt;

    // Test seams: force the world's honey insect poisonous (or not), and the air temperature at every hive.
    private bool? _honeyToxicOverride;
    private float? _hiveTemperatureOverride;

    private void EnsureHiveIds()
    {
        if (_hiveIdsResolved)
        {
            return;
        }

        _hiveIdsResolved = true;
        _hiveEmptyId = _content.GetBlock(HiveRules.EmptyKey)?.NumericId.Value ?? 0;
        _hiveFullId = _content.GetBlock(HiveRules.FullKey)?.NumericId.Value ?? 0;
        foreach (var species in FloraCatalog.All)
        {
            if (HiveRules.IsBlossomKey(species.Key) && _content.GetBlock(species.Key) is { } def && !def.NumericId.IsAir)
            {
                _blossomIds.Add(def.NumericId.Value);
            }
        }
    }

    // ---------------- harvest ----------------

    /// <summary>The harvest of a full hive, as the first step of <see cref="BreakBlockCore"/>: banks the hive's drops the
    /// way a break banks them (into <paramref name="pool"/>, else through <paramref name="bank"/>), poisonous where the
    /// world's honey insect is, and puts the EMPTY hive back in the cell — an ownerless write, so the cell keeps its editor —
    /// with its dye and form. No regrow, no support or fluid wake: the cell stays solid. False for every other block.</summary>
    private bool TryHarvestHive(PlayerSession? session, Vector3i pos, BlockDefinition def, MaterialPool? pool, System.Action<string, int>? bank)
    {
        if (def.Key != HiveRules.FullKey)
        {
            return false;
        }

        EnsureHiveIds();
        if (_hiveEmptyId == 0)
        {
            return false;
        }

        foreach (var drop in def.Drops)
        {
            string item = HiveHoneyItem(drop.Item);
            if (pool is not null)
            {
                pool.Add(item, drop.Count);
            }
            else
            {
                bank?.Invoke(item, drop.Count);
            }

            RaiseGameEvent(session, GameEventKeys.ItemGained, ItemKey.Base(item), drop.Count);
        }

        _miningProgress.Remove(pos);
        PutHiveState(pos, _hiveEmptyId); // the empty hive joins the gathering list through BlockSet (OnHiveCellSet)
        StartHiveGrace(pos); // a held mine button must not pick the empty hive up a moment later
        return true;
    }

    /// <summary>Starts the grace of a just-harvested hive (<see cref="HiveGraceSeconds"/>).</summary>
    private void StartHiveGrace(Vector3i cell)
    {
        if (!_hiveGrace.TryGetValue(_world.LocationId, out var cells))
        {
            _hiveGrace[_world.LocationId] = cells = new Dictionary<Vector3i, double>();
        }

        cells[WorldConstants.CanonicalBlock(cell, _world.Circumference)] = _uptime + HiveGraceSeconds;
    }

    /// <summary>Whether a player's hit on this cell falls into a just-harvested hive's grace — then the hit is swallowed
    /// and the grace runs on until <see cref="HiveGraceExtendSeconds"/> after it. A grace that ran out, or whose cell no
    /// longer holds the empty hive, is dropped and the hit counts as usual. <paramref name="cell"/> is canonical.</summary>
    private bool HiveHitInGrace(Vector3i cell, BlockId current)
    {
        if (_hiveGrace.Count == 0 || !_hiveGrace.TryGetValue(_world.LocationId, out var cells) || !cells.TryGetValue(cell, out double until))
        {
            return false;
        }

        if (_uptime >= until || current.Value != _hiveEmptyId)
        {
            cells.Remove(cell);
            if (cells.Count == 0)
            {
                _hiveGrace.Remove(_world.LocationId);
            }

            return false;
        }

        cells[cell] = System.Math.Max(until, _uptime + HiveGraceExtendSeconds);
        return true;
    }

    /// <summary>Drops the active world's graces that ran out (from <see cref="TickHives"/>).</summary>
    private void PruneHiveGrace()
    {
        if (!_hiveGrace.TryGetValue(_world.LocationId, out var cells))
        {
            return;
        }

        foreach (var cell in cells.Where(c => _uptime >= c.Value).Select(c => c.Key).ToList())
        {
            cells.Remove(cell);
        }

        if (cells.Count == 0)
        {
            _hiveGrace.Remove(_world.LocationId);
        }
    }

    /// <summary>Whether the honey insect of the active world is poisonous (<see cref="HoneyInsects.For"/>).</summary>
    private bool HoneyIsToxicHere()
        => _honeyToxicOverride ?? HoneyInsects.For(_meta.Seed, _world.LocationId, _world.PlanetKey).Toxic;

    /// <summary>A hive's drop on the active world: its poisonous twin (<c>toxic_honey</c>) where the honey insect is
    /// poisonous, else the drop itself.</summary>
    private string HiveHoneyItem(string item) => HoneyIsToxicHere() ? ToxicCounterpart(item) : item;

    /// <summary>What a block's drop really is when it is harvested: the hive's honey through <see cref="HiveHoneyItem"/>,
    /// every other block's drop as it is (the gardener's room check, #4273).</summary>
    private string HarvestDropItem(BlockDefinition def, string item) => def.Key == HiveRules.FullKey ? HiveHoneyItem(item) : item;

    /// <summary>Swaps a hive cell to the other state: an ownerless write (the cell keeps its last editor) with the cell's
    /// dye and form, told to every client and mirrored into a player station's grid.</summary>
    private void PutHiveState(Vector3i cell, ushort block)
    {
        var (tint, glow) = _world.GetModifier(cell);
        int shape = _world.GetShape(cell);
        var id = new BlockId(block);
        _world.SetBlock(cell, id, tint, glow, shape);
        BroadcastToWorld(new BlockChanged { X = cell.X, Y = cell.Y, Z = cell.Z, Block = block, Tint = tint, Glow = glow, Shape = shape });
        WriteBackStationCell(cell, id, tint, glow, shape);
    }

    // ---------------- the gathering list ----------------

    /// <summary>The <see cref="ServerWorld.BlockSet"/> hook: a cell that now holds an empty hive joins its world's
    /// gathering list (a hive already on it keeps its time).</summary>
    private void OnHiveCellSet(ServerWorld world, Vector3i cell)
    {
        EnsureHiveIds();
        if (_hiveEmptyId == 0 || world.GetBlockIfLoaded(cell).Value != _hiveEmptyId)
        {
            return;
        }

        if (!_meta.Hives.TryGetValue(world.LocationId, out var list))
        {
            _meta.Hives[world.LocationId] = list = new List<HiveRecord>();
        }

        foreach (var h in list)
        {
            if (h.X == cell.X && h.Y == cell.Y && h.Z == cell.Z)
            {
                return;
            }
        }

        if (list.Count >= HiveRules.MaxPerWorld)
        {
            return; // a full list: this hive waits empty until a place frees up
        }

        list.Add(new HiveRecord { X = cell.X, Y = cell.Y, Z = cell.Z, Remaining = HiveFillSeconds });
        _hiveGatherCache.Remove((world.LocationId, cell));
        _hivesDirty = true;
        _hivesAdded = true; // written on the next step, not after the coalescing gate (FlushHivesIfDue)
    }

    /// <summary>Per-world step of the gathering list (registered after <c>TickFlora</c>, every
    /// <see cref="HiveStepSeconds"/>). See the class summary.</summary>
    private void TickHives(double dt)
    {
        FlushHivesIfDue();
        PruneHiveGrace();
        string world = _world.LocationId;
        if (!_meta.Hives.TryGetValue(world, out var list) || list.Count == 0)
        {
            return;
        }

        if (_hiveStepAt.TryGetValue(world, out double due) && _uptime < due)
        {
            return;
        }

        _hiveStepAt[world] = _uptime + HiveStepSeconds;
        StepHives(list, HiveStepSeconds);
    }

    /// <summary>Moves every hive of the active world's list on by <paramref name="seconds"/>: an unloaded hive's clock runs,
    /// a loaded one's only while it can gather; a loaded hive whose time is up turns full and leaves the list, and so does a
    /// cell that no longer holds an empty hive.</summary>
    private void StepHives(List<HiveRecord> list, int seconds)
    {
        EnsureHiveIds(); // after a restart the list comes from the save before any hive block was set
        string world = _world.LocationId;
        bool changed = false;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var h = list[i];
            var cell = new Vector3i(h.X, h.Y, h.Z);
            if (!NpcCellLoaded(cell))
            {
                h.Remaining = HiveRules.Advance(h.Remaining, seconds); // away from every player: the bees work on
                continue;
            }

            if (_world.GetBlockIfLoaded(cell).Value != _hiveEmptyId)
            {
                list.RemoveAt(i); // broken, built over, or already full
                _hiveGatherCache.Remove((world, cell));
                changed = true;
                continue;
            }

            if (h.Remaining > 0 && HiveCanGather(cell))
            {
                h.Remaining = HiveRules.Advance(h.Remaining, seconds);
            }

            if (h.Remaining <= 0)
            {
                list.RemoveAt(i);
                _hiveGatherCache.Remove((world, cell));
                PutHiveState(cell, _hiveFullId);
                changed = true;
            }
        }

        if (changed)
        {
            MarkHivesChanged(list);
        }
    }

    /// <summary>Whether a hive of the active world gathers right now — cached per hive for
    /// <see cref="HiveGatherCacheSeconds"/>.</summary>
    private bool HiveCanGather(Vector3i cell)
    {
        var key = (_world.LocationId, cell);
        if (_hiveGatherCache.TryGetValue(key, out var cached) && _uptime < cached.Until)
        {
            return cached.Ok;
        }

        bool ok = HiveCanGatherNow(cell);
        _hiveGatherCache[key] = (ok, _uptime + HiveGatherCacheSeconds);
        return ok;
    }

    /// <summary>The uncached gathering rule (<see cref="HiveRules.CanGather"/>) for a hive of the active world. Flowers
    /// first — without them nothing else is asked.</summary>
    private bool HiveCanGatherNow(Vector3i cell)
    {
        if (!HiveBlossomNear(cell))
        {
            return false;
        }

        if (HiveInSealedRoom(cell))
        {
            return true;
        }

        // Out in the open: each question is asked only while the answers before it still allow gathering (the weather and
        // the temperature look up the biome).
        var at = new Vector3f(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f);
        bool atmosphere = AtmospherePresent;
        bool day = atmosphere && !IsNightAt(at);
        bool wet = day && HiveWeatherWet(at);
        bool freezing = day && !wet && (_hiveTemperatureOverride ?? CrystalTemperatureAt(at)) < HiveRules.FrostBelowC;
        return HiveRules.CanGather(blossomNear: true, sealedRoom: false, atmosphere, day, wet, freezing);
    }

    /// <summary>Whether rain, snow or any other wet weather falls at the hive (the world's weather, shifted for its biome).</summary>
    private bool HiveWeatherWet(Vector3f at)
    {
        if (!IsWetWeather(_weatherState))
        {
            return false; // the world is dry — skip the biome lookup
        }

        return IsWetWeather(BiomeWeatherAt(at).State);
    }

    private static bool IsWetWeather(string state) => state is "rain" or "storm" or "drizzle" or "blizzard" or "acid_rain";

    /// <summary>Whether a flower (<see cref="HiveRules.IsBlossomKey"/>) stands within <see cref="HiveRules.BlossomReach"/>
    /// beside and <see cref="HiveRules.BlossomReachVertical"/> above or below the hive — wild, planted, in a pot or on a
    /// hydro tray, or a bred plant grown from a flower. Loaded chunks only.</summary>
    private bool HiveBlossomNear(Vector3i hive)
    {
        EnsureHiveIds();
        for (int dy = -HiveRules.BlossomReachVertical; dy <= HiveRules.BlossomReachVertical; dy++)
            for (int dx = -HiveRules.BlossomReach; dx <= HiveRules.BlossomReach; dx++)
                for (int dz = -HiveRules.BlossomReach; dz <= HiveRules.BlossomReach; dz++)
                {
                    var c = new Vector3i(hive.X + dx, hive.Y + dy, hive.Z + dz);
                    ushort id = _world.GetBlockIfLoaded(c).Value;
                    if (id != 0 && (_blossomIds.Contains(id) || (IsBredPlant(id) && BredBlossomAt(c))))
                    {
                        return true;
                    }
                }

        return false;
    }

    /// <summary>Whether the bred plant at the cell grew from a flower (its body or crown is one).</summary>
    private bool BredBlossomAt(Vector3i cell)
        => BioEntry(BredSeedAt(cell))?.Flora is { } genome
           && (HiveRules.IsBlossomKey(genome.BodyBlock) || HiveRules.IsBlossomKey(genome.CrownBlock));

    /// <summary>Whether the hive stands in a sealed room: a base's sealed room (<see cref="InSealedBaseRoom"/>) or a sealed
    /// pocket of a player station. The room's air fill holds air cells only, so the cells next to the hive are asked.</summary>
    private bool HiveInSealedRoom(Vector3i hive)
    {
        bool station = IsSealedAirStationWorld(_world.LocationId);
        if (!station && _bases.Count == 0)
        {
            return false;
        }

        foreach (var face in HiveRoomFaces)
        {
            var n = hive + face;
            if (!_world.GetBlockIfLoaded(n).IsAir)
            {
                continue;
            }

            if (InSealedBaseRoom(n) || (station && BreathableAirAt(n)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Notes a change of the active world's list (an emptied world's entry goes); the write is coalesced.</summary>
    private void MarkHivesChanged(List<HiveRecord> list)
    {
        if (list.Count == 0)
        {
            _meta.Hives.Remove(_world.LocationId);
        }

        _hivesDirty = true;
    }

    /// <summary>Writes the metadata when the gathering list changed and the last such write is at least
    /// <see cref="HiveSaveSeconds"/> ago — or at once when a hive joined it (placed, or left empty by a harvest): the
    /// block edit of that hive is on disk already, and every hive that joins in one tick shares the one write. Every full
    /// save writes the same metadata, the list (and its countdowns) in it.</summary>
    private void FlushHivesIfDue()
    {
        if (!_hivesDirty || (!_hivesAdded && _uptime < _hivesSaveAt))
        {
            return;
        }

        _hivesDirty = false;
        _hivesAdded = false;
        _hivesSaveAt = _uptime + HiveSaveSeconds;
        _repo.SaveMetadata(_meta);
    }

    // ---------------- placement ----------------

    /// <summary>A placed empty hive with no flower in reach: VEGA says what is missing (never a refusal — the hive simply
    /// waits for flowers). At most one line per player every <see cref="HiveHintCooldownSeconds"/>.</summary>
    private void OnHivePlaced(PlayerSession session, Vector3i pos)
    {
        if (HiveBlossomNear(pos))
        {
            return;
        }

        string player = session.State.PlayerId;
        if (_hiveHintAt.TryGetValue(player, out double next) && _uptime < next)
        {
            return;
        }

        _hiveHintAt[player] = _uptime + HiveHintCooldownSeconds;
        SendVegaLine(session, HiveNoFlowersLine, 1);
    }

    // ---------------- test seams ----------------

    /// <summary>Test seam (#4270): the empty hives on the active world's gathering list (copies).</summary>
    internal IReadOnlyList<HiveRecord> HivesForTest
        => _meta.Hives.TryGetValue(_world.LocationId, out var list)
            ? list.Select(h => new HiveRecord { X = h.X, Y = h.Y, Z = h.Z, Remaining = h.Remaining }).ToList()
            : new List<HiveRecord>();

    /// <summary>Test seam (#4270): the gathering time a hive of the active world still needs, or null when it is not on
    /// the list.</summary>
    internal int? HiveRemainingForTest(Vector3i cell)
    {
        cell = WorldConstants.CanonicalBlock(cell, _world.Circumference);
        return HivesForTest.FirstOrDefault(h => h.X == cell.X && h.Y == cell.Y && h.Z == cell.Z)?.Remaining;
    }

    /// <summary>Test seam (#4270): one gathering step of <paramref name="seconds"/> on the active world, every hive's cached
    /// answer dropped first (so a changed sky, weather or flower bed counts at once).</summary>
    internal void StepHivesForTest(int seconds)
    {
        _hiveGatherCache.Clear();
        if (_meta.Hives.TryGetValue(_world.LocationId, out var list))
        {
            StepHives(list, seconds);
        }
    }

    /// <summary>Test seam (#4270): the cell's last editor in the block-edit store ("" for a server write, null without a row).</summary>
    internal string? CellEditorForTest(Vector3i cell)
        => _repo.GetBlockAttribution(_world.LocationId, WorldConstants.CanonicalBlock(cell, _world.Circumference))?.Owner;

    /// <summary>Test seam (#4270): the uncached gathering rule for a hive of the active world.</summary>
    internal bool HiveCanGatherForTest(Vector3i cell) => HiveCanGatherNow(WorldConstants.CanonicalBlock(cell, _world.Circumference));

    /// <summary>Test seam (#4270): forces the world's honey insect poisonous (true) or harmless (false); null asks
    /// <see cref="HoneyInsects"/> again.</summary>
    internal void ForceHoneyToxicForTest(bool? toxic) => _honeyToxicOverride = toxic;

    /// <summary>Test seam (#4270): the air temperature every hive feels (°C); null reads the world again.</summary>
    internal void SetHiveTemperatureForTest(float? celsius) => _hiveTemperatureOverride = celsius;
}
