// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Surface flora (World systems). Worldgen places one plant per eligible column (bounded — no
/// spreading). When a plant is harvested it <b>regrows on the same cell after a delay, as long
/// as its host block underneath is still intact</b> (mine the ground and it won't return). Since #628 that
/// holds <b>aboard a station too</b> — a void world grows nothing of its own, but a hydroponics bay's crops
/// come back like any other plant, provided the cell stays sealed inside the hull.
/// Seeds let the player replant flora on a valid host block (validated here). Growth is capped:
/// one plant per host cell, never spreading.
///
/// Planned extension: per-species procedural appearance/effects and a maturity/"produces seeds"
/// state (normal harvest yields the species material — wood/berries/fibre; seeds only from a
/// matured, producing plant).
/// </summary>
public sealed partial class GameServer
{
    private const double FloraRegrowSeconds = 30.0;

    /// <summary>How long a sapling waits before looking again when the room for its tree is taken (#1774; how long it
    /// takes to grow is its kind's, <see cref="BlocksBeyondTheStars.Shared.Definitions.SaplingKind.GrowSeconds"/>).</summary>
    private const double SaplingRetrySeconds = 30.0;

    private readonly HashSet<ushort> _floraIds = new();
    private readonly Dictionary<ushort, HashSet<ushort>> _floraHostIds = new();

    // #2226: this world's flora species by block id — the active WORLD's table (see LoadedWorld.FloraSpeciesByBlock).
    // It was the server's once: with two worlds resident a harvest, a scan or a sample on one world read the name and
    // the edible/toxic trait the other world had rolled. The id sets around it are the content's and the same everywhere.
    private Dictionary<ushort, BlocksBeyondTheStars.Shared.Definitions.FloraSpecies> _floraSpeciesByBlock => _worlds.Active.FloraSpeciesByBlock;

    // This world's tree species by block id: the trunk + leaves of the ordinary trees share one coined,
    // edible/toxic tree, the giant trees' blocks (#1783, generation 6) a second one — so a scan of a trunk or
    // a leaf reads as the tree it belongs to (built in InitFlora; see TreeSpeciesForBlock). Per world, like the flora (#2226).
    private Dictionary<ushort, BlocksBeyondTheStars.Shared.Definitions.TreeSpecies> _treeSpeciesByBlock => _worlds.Active.TreeSpeciesByBlock;
    private Dictionary<Vector3i, (ushort FloraId, double Timer, int Tint)> _floraRegrow => _worlds.Active.FloraRegrow;

    private readonly HashSet<ushort> _floraHangingIds = new(); // #1759: species whose host is the block above

    // #2038: the fruit shapes (they regrow slowly and in their colour), this world's active ones in catalog order and
    // the roster seed FruitRules rolls the per-kind shape and colour from — the same seed worldgen used. #2226: the
    // active ones, the guaranteed fruit and the seed are the active WORLD's (a sapling grown on one world bore the
    // other world's fruit); the shape ids are the content's.
    private readonly HashSet<ushort> _fruitIds = new();
    private List<string> _activeFruitKeys => _worlds.Active.ActiveFruitKeys;

    /// <summary>#2084: the fruit this world is sure to grow on its palms and jungle trees (the type's guaranteed fruit on a
    /// generation-16 world), or null.</summary>
    private string? _guaranteedFruit { get => _worlds.Active.GuaranteedFruit; set => _worlds.Active.GuaranteedFruit = value; }
    private long _fruitRosterSeed { get => _worlds.Active.FruitRosterSeed; set => _worlds.Active.FruitRosterSeed = value; }

    private void InitFlora()
    {
        _floraIds.Clear();
        _floraHostIds.Clear();
        _floraHangingIds.Clear();
        _fruitIds.Clear();
        foreach (var sp in BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.All)
        {
            if (_content.GetBlock(sp.Key) is not { } flora || flora.NumericId.Value == 0)
            {
                continue;
            }

            _floraIds.Add(flora.NumericId.Value);
            if (sp.Fruit)
            {
                _fruitIds.Add(flora.NumericId.Value); // #2038: hangs from a leaf, regrows in its colour
            }
            // Regrow on a late host too, and — generation 11 — on the cave rock a species grows on underground.
            _floraHostIds[flora.NumericId.Value] = HostIds(sp.Hosts.Concat(sp.LateHosts).Concat(sp.CaveHosts).Distinct().ToArray());
            if (sp.Hanging && !sp.Clings) // a ledge vine roots beside it, neither above nor below (GameServerGrowthRoots)
            {
                _floraHangingIds.Add(flora.NumericId.Value); // #1759: roots in the block ABOVE
            }
        }

        InitSaplings(); // #1774, #2977–#2980: every sapling kind (GameServerSaplings)

        // #2209: the bred plant — flora for harvest, regrowth and the hull rule, but no catalog species: what stands in
        // a cell is the player's own species (GameServerBioBreeding), and its soil rule is its own (BredHostValid).
        _hybridId = _content.GetBlock(BlocksBeyondTheStars.Shared.Bio.FloraForm.BlockKey)?.NumericId.Value ?? 0;
        if (_hybridId != 0)
        {
            _floraIds.Add(_hybridId);
        }

        // Per-BODY flora roster (#478): each archetype block gets this world's coined name + edible/toxic
        // trait, surfaced when the player scans the plant. The seed is salted with the body's location id —
        // the SAME formula as WorldGenerator.RosterSeed, or the scanned names would disagree with what
        // worldgen actually planted. (Previously every world of the same planet type shared one roster.)
        _floraSpeciesByBlock.Clear();
        _activeFruitKeys.Clear();
        var planet = _content.GetPlanet(_worlds.Active.PlanetType);
        long rosterSeed = BlocksBeyondTheStars.WorldGeneration.WorldGenerator.RosterSeedFor(_meta.Seed, _world.LocationId); // #1722: THE formula
        _fruitRosterSeed = rosterSeed;
        _guaranteedFruit = planet is null ? null
            : BlocksBeyondTheStars.WorldGeneration.FruitRules.GuaranteedFruitFor(planet, _meta.Description.TerrainGeneration);
        if (planet != null)
        {
            // #1715: the roster reads the world's generation — from generation 4 the biome themes take part in
            // the activation roll, exactly as worldgen's ResolveFlora rolls it.
            foreach (var fs in BlocksBeyondTheStars.WorldGeneration.FloraGenerator.GenerateRoster(planet, rosterSeed, _meta.Description.TerrainGeneration))
            {
                if (_content.GetBlock(fs.BlockKey) is { } b && b.NumericId.Value != 0)
                {
                    _floraSpeciesByBlock[b.NumericId.Value] = fs;
                    if (fs.Active && BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.IsFruit(fs.BlockKey))
                    {
                        _activeFruitKeys.Add(fs.BlockKey); // #2038: catalog order, as worldgen's ResolveFlora keeps it
                    }
                }
            }
        }

        // Per-body tree species (#478): the trunk (wood_log) and every crown (tree_leaves, and since #2038 the needles and
        // fronds of a conifer or palm too) share this world's one coined name + edible/toxic trait, surfaced when the
        // player scans a tree. The giant trees (#1783) are a second species on their own blocks — only on a generation-6
        // world, where they can actually grow.
        _treeSpeciesByBlock.Clear();
        if (planet != null && BlocksBeyondTheStars.WorldGeneration.TreeGenerator.Generate(planet, rosterSeed) is { } tree)
        {
            MapTreeBlocks(tree, "wood_log", "tree_leaves", "pine_needles", "palm_frond");
        }

        if (planet != null
            && _meta.Description.TerrainGeneration >= BlocksBeyondTheStars.Shared.World.WorldDescription.NewKindsGeneration
            && BlocksBeyondTheStars.WorldGeneration.TreeGenerator.GenerateGiant(planet, rosterSeed) is { } giant)
        {
            MapTreeBlocks(giant, BlocksBeyondTheStars.WorldGeneration.WorldGenerator.GiantLogKey, BlocksBeyondTheStars.WorldGeneration.WorldGenerator.GiantLeavesKey);
        }

        // #2851 (generation 29): the tree kinds of one wood stand on their own leaf slots, the blossom crown and the saguaro —
        // each slot is a species of its own (tr2..tr5), so the scanner names a birch and an oak differently. Only the slots
        // this world can grow: a lodge's warning list of poisonous plants must never name a tree that is not here.
        if (planet != null)
        {
            foreach (int slot in BlocksBeyondTheStars.WorldGeneration.TreeGenerator.SlotsGrownOn(planet, rosterSeed, _meta.Description.TerrainGeneration))
            {
                if (BlocksBeyondTheStars.WorldGeneration.TreeGenerator.GenerateSlot(planet, rosterSeed, slot) is { } species)
                {
                    MapTreeBlocks(species, System.Linq.Enumerable.ToArray(BlocksBeyondTheStars.WorldGeneration.TreeGenerator.SlotBlockKeys(slot)));
                }
            }
        }
    }

    private void MapTreeBlocks(BlocksBeyondTheStars.Shared.Definitions.TreeSpecies tree, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (_content.GetBlock(key) is { } b && b.NumericId.Value != 0)
            {
                _treeSpeciesByBlock[b.NumericId.Value] = tree;
            }
        }
    }

    /// <summary>This world's tree species for a block key (name + toxic trait) if the block is a tree block
    /// (trunk or leaves), else null. Trunk and leaves both map to the same species — one tree, one identity.
    /// Used by the scanner to name + classify a scanned tree.</summary>
    public BlocksBeyondTheStars.Shared.Definitions.TreeSpecies? TreeSpeciesForBlock(string blockKey)
        => _content.GetBlock(blockKey) is { } b && _treeSpeciesByBlock.TryGetValue(b.NumericId.Value, out var tree) ? tree : null;

    /// <summary>This world's generated flora species for a block key (name + toxic trait), or null if the
    /// block isn't flora here. Used by the scanner to name + classify a scanned plant.</summary>
    public BlocksBeyondTheStars.Shared.Definitions.FloraSpecies? FloraSpeciesForBlock(string blockKey)
        => _content.GetBlock(blockKey) is { } b && _floraSpeciesByBlock.TryGetValue(b.NumericId.Value, out var fs) ? fs : null;

    private HashSet<ushort> HostIds(params string[] keys)
    {
        var set = new HashSet<ushort>();
        foreach (var k in keys)
        {
            if (_content.GetBlock(k) is { } d)
            {
                set.Add(d.NumericId.Value);
            }
        }

        return set;
    }

    private bool IsFlora(ushort id) => id != 0 && _floraIds.Contains(id);

    /// <summary>Drops a cell's growth timer — a regrow or a sapling's clock — from the queue and the save (#2532: also
    /// when the ground a waiting plant would root in is gone).</summary>
    private void ForgetFloraRegrow(Vector3i pos)
    {
        if (_floraRegrow.Remove(pos))
        {
            _repo.DeleteFloraRegrow(_world.LocationId, pos);
        }
    }

    /// <summary>Test seam (#2038): the fruit shape this world's trees of a kind bear (null = none).</summary>
    public string? FruitShapeForTest(BlocksBeyondTheStars.Shared.Definitions.TreeKind kind)
        => BlocksBeyondTheStars.WorldGeneration.FruitRules.ShapeFor(_fruitRosterSeed, kind, _activeFruitKeys, _guaranteedFruit);

    /// <summary>Test seam (#2038): the colour every fruit of a tree kind carries on this world.</summary>
    public int FruitTintForTest(BlocksBeyondTheStars.Shared.Definitions.TreeKind kind)
        => BlocksBeyondTheStars.WorldGeneration.FruitRules.TintFor(_fruitRosterSeed, kind);

    /// <summary>True if the flora may be planted at the cell — the block below must be a valid host (for a hanging
    /// species, #1759, the block ABOVE).</summary>
    private bool IsValidFloraHost(ushort floraId, Vector3i pos)
    {
        if (IsBredPlant(floraId))
        {
            return BredHostValid(pos) && BredAirOk(pos); // #2209
        }

        if (ClingsToSide(floraId))
        {
            return HeldBesides(pos); // generation 62: any solid block beside it
        }

        if (!_floraHostIds.TryGetValue(floraId, out var hosts))
        {
            return false;
        }

        int hostY = _floraHangingIds.Contains(floraId) ? pos.Y + 1 : pos.Y - 1;
        ushort host = _world.GetBlock(new Vector3i(pos.X, hostY, pos.Z)).Value;
        return hosts.Contains(host);
    }

    private static readonly Vector3i[] FloraHorizontalDirs =
    {
        new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1),
    };

    // Cap on the void-enclosure flood-fill: a plant boxed in by this many reachable floor cells without finding
    // an open drop is treated as enclosed. Far larger than any single station room, so real interiors always pass.
    private const int FloraEnclosureFloodBudget = 512;

    // How far below a floorless cell to look for something solid before calling that cell open space (#628).
    // A hole in a station deck — a stair shaft between two floors — drops onto the room below within a couple of
    // cells and is NOT the void; the hull's outer edge has nothing under it for the rest of the world. Deep
    // enough to clear any deck-to-deck gap the station generator builds (room height is at most 8).
    private const int FloraVoidDropProbe = 10;

    /// <summary>Core void-enclosure test, shared by live placement and the void-world stamp paths. Returns true if
    /// the flora cell is NOT fully enclosed — i.e. a billboard plant there would show the void behind it and let the
    /// player walk out into space. <paramref name="get"/> reads the block id at a cell (0 = empty) over whichever
    /// space is being checked (the live world, or a structure's own cell map at stamp time).
    ///
    /// A flora cell is exposed when either the floor directly under it is not solid, OR a bounded flood-fill of the
    /// walkable space at foot level (stepping through non-solid cells) reaches a cell that opens onto SPACE — a drop
    /// with nothing solid anywhere below it. The flood-fill (rather than the old single-neighbour check) also
    /// catches a plant standing one or more cells in from an open ledge, which the one-cell test missed.
    ///
    /// A reachable hole is only the void if the fall never lands: a stair shaft cut through a station deck has the
    /// floor below it a few cells down (#628), and treating that as open space would have barred crops from every
    /// multi-deck hydroponics bay. The plant's OWN cell still demands solid ground directly beneath it — but for a growth form
    /// that hangs (<paramref name="hangs"/>, generation 62): its holder is above or beside it, so under it a room is enough.</summary>
    private bool FloraCellOpensToVoid(System.Func<Vector3i, ushort> get, Vector3i flora, bool hangs)
    {
        bool Solid(Vector3i p)
        {
            ushort id = get(p);
            // Fluids count as ground here: a fall into water/lava lands, it doesn't leave the world — and
            // water lily / kelp hosts must keep passing this check now that water's Solid flag is false
            // (dropped so the entombed rescue stops teleporting swimmers to the surface).
            return id != 0 && (IsFluid(id) || (_content.BlockById(new BlockId(id))?.Solid ?? false));
        }

        // True when a cell has nothing to land on: no solid block within probe range below it.
        bool OpensToSpace(Vector3i p)
        {
            for (int drop = 1; drop <= FloraVoidDropProbe; drop++)
            {
                if (Solid(new Vector3i(p.X, p.Y - drop, p.Z)))
                {
                    return false; // a deck / the ground below — a fall, not a departure
                }
            }

            return true;
        }

        // The plant must stand on a solid floor; nothing under it is an immediate fall-through.
        if (hangs ? OpensToSpace(flora) : !Solid(new Vector3i(flora.X, flora.Y - 1, flora.Z)))
        {
            return true;
        }

        // Flood-fill the reachable walkable cells at the plant's own level. Any reachable open cell with no solid
        // floor below opens onto the void (you would walk off the edge and fall). Bounded so this stays cheap.
        var seen = new HashSet<Vector3i> { flora };
        var queue = new Queue<Vector3i>();
        queue.Enqueue(flora);
        while (queue.Count > 0 && seen.Count <= FloraEnclosureFloodBudget)
        {
            var c = queue.Dequeue();
            foreach (var d in FloraHorizontalDirs)
            {
                var n = new Vector3i(c.X + d.X, c.Y + d.Y, c.Z + d.Z);
                if (Solid(n) || !seen.Add(n))
                {
                    continue; // a wall blocks movement here, or the cell was already visited
                }

                if (OpensToSpace(n))
                {
                    return true; // a reachable cell with nothing to land on — open to the void
                }

                queue.Enqueue(n);
            }
        }

        return false; // boxed in within the budget — no escape to the void
    }

    /// <summary>On a void world (a space station floating in the void) flora may only sit fully INSIDE the hull, so
    /// the billboard plant (no opaque face, no collider) never shows the void behind it nor lets the player walk
    /// out into space. On normal worlds terrain always backs the plant, so this is a no-op there.</summary>
    private bool IsFloraEnclosedForVoidWorld(Vector3i pos, ushort floraId = 0)
        => !_world.Planet.Void || !FloraCellOpensToVoid(p => _world.GetBlock(p).Value, pos, IsHangingGrowth(floraId));

    /// <summary>Test seam: run the void-enclosure predicate against an arbitrary cell map, so the flood-fill /
    /// ledge logic can be unit-tested without boarding a full void world. Returns true if the cell opens to the void.</summary>
    public bool FloraCellOpensToVoidForTest(System.Func<int, int, int, ushort> get, int x, int y, int z)
        => FloraCellOpensToVoid(p => get(p.X, p.Y, p.Z), new Vector3i(x, y, z), IsHangingGrowth(get(x, y, z)));

    /// <summary>Test/diagnostic: whether a flora block could be planted at a cell.</summary>
    public bool CanPlantFlora(string floraKey, int x, int y, int z)
    {
        var def = _content.GetBlock(floraKey);
        return def != null && IsFlora(def.NumericId.Value) && IsValidFloraHost(def.NumericId.Value, new Vector3i(x, y, z));
    }

    /// <summary>Restores this world's persisted flora regrowths into the queue (so a harvest-then-restart
    /// brings the plant back instead of leaving it gone for good). Void worlds (stations) load these too since
    /// #628 — their hydroponics bay is the one place a plant grows out there, and the enclosure test in
    /// <see cref="TickFlora"/> is what keeps it inside the hull.</summary>
    private void LoadFloraRegrow()
    {
        foreach (var fr in _repo.ListFloraRegrow(_world.LocationId))
        {
            // Drop stale rows whose block is no longer flora in this content set (defensive — keeps the queue clean).
            if (IsFlora(fr.Block))
            {
                _floraRegrow[fr.WorldPosition] = (fr.Block, fr.Timer, fr.Tint);
            }
            else
            {
                _repo.DeleteFloraRegrow(_world.LocationId, fr.WorldPosition);
            }
        }
    }

    /// <summary>Schedules a harvested plant to regrow on its cell (if the host stays intact). Persisted so the
    /// regrow survives a restart — without it the harvest's air edit would keep the cell bare for good.</summary>
    private void ScheduleFloraRegrow(Vector3i pos, ushort floraId, int tint = 0)
    {
        // #4403: a plant without ground (one that stood over a cave mouth, or whose ground went first) does not grow back —
        // no timer, no stored row and no cue, which a client would show for the whole regrow time as a plant growing in
        // mid-air before the expiry found no ground and dropped it. A bred plant's record goes with it. #4707: the same for a
        // plant that left deep water in its cell.
        bool bred = IsBredPlant(floraId);
        if (!(bred ? BredHostValid(pos) : IsValidFloraHost(floraId, pos)) || !FloraMayRegrowInto(pos, floraId, out _))
        {
            if (bred)
            {
                ForgetBredPlant(pos);
            }

            return;
        }

        // #2038: a fruit takes longer to ripen again than a tuft of grass, and it comes back in the colour its tree kind
        // rolled — the cell's tint, read by the harvest before the cell was cleared and persisted with the timer.
        // #2209: a bred plant grows back more slowly than a wild one — its samples must not come faster than a wild plant's.
        double seconds = RegrowSecondsAt(pos, floraId);
        _floraRegrow[pos] = (floraId, seconds, tint);
        _repo.SaveFloraRegrow(_world.LocationId, pos, floraId, seconds, tint);

        // Cosmetic cue: tell clients the spawn source has started regrowing so they can render a sprout that
        // grows in over the delay (the plant pops back on its own via BlockChanged regardless of this).
        BroadcastToWorld(new FloraRegrowStarted
        {
            X = pos.X,
            Y = pos.Y,
            Z = pos.Z,
            Block = floraId,
            Seconds = (float)seconds,
        });
    }

    /// <summary>Regrow timers are stepped once per second of sim time (#1508), not every tick: the timers are in
    /// seconds and every cell's step evaluates the local weather (biome + temperature + precipitation — three
    /// generator/noise lookups per cell), so at 15 Hz a harvested meadow of a few hundred cells cost thousands of
    /// noise evaluations per second for nothing. Regrowth lands at most one second later than before.</summary>
    private const double FloraStepSeconds = 1.0;

    // #2226: per world — the tick runs once per occupied world, and a world with nothing to regrow resets the count.
    private double _sinceFloraStep { get => _worlds.Active.SinceFloraStep; set => _worlds.Active.SinceFloraStep = value; }

    private void TickFlora(double dt)
    {
        if (_floraRegrow.Count == 0)
        {
            _sinceFloraStep = 0;
            return;
        }

        _sinceFloraStep += dt;
        if (_sinceFloraStep < FloraStepSeconds)
        {
            return;
        }

        double stepDt = _sinceFloraStep;
        _sinceFloraStep = 0;
        _repo.RunInTransaction(() => StepFlora(stepDt)); // #1505: one commit per step for the regrown cells + row deletes
    }

    /// <summary>One regrow step over every tracked cell with the accumulated sim time (the body of
    /// <see cref="TickFlora"/>; runs inside a repository transaction).</summary>
    private void StepFlora(double dt)
    {
        List<Vector3i>? done = null;
        // Iterate over a copy of the keys so we can update/remove entries safely.
        foreach (var pos in new List<Vector3i>(_floraRegrow.Keys))
        {
            var (floraId, timer, tint) = _floraRegrow[pos];
            // #900: rain waters the ground. The regrow clock runs faster while it's actually raining on
            // this cell and slower through a dry season, a heatwave or corrosive rain.
            timer -= dt * (IsMineralGrowth(pos, floraId) ? 1.0 : WeatherRegrowFactor(pos)); // no rain hurries a stone
            if (timer > 0)
            {
                _floraRegrow[pos] = (floraId, timer, tint);
                continue;
            }

            // #1774: a sapling's timer means "try to grow", not "come back": gone → forget it; no room → ask again later.
            // #2532: its ground gone → forget it as well (the support hook normally pops such a sapling first).
            if (IsSapling(floraId))
            {
                if (_world.GetBlock(pos).Value != floraId || SaplingLostGround(pos) || TryGrowTree(pos))
                {
                    (done ??= new List<Vector3i>()).Add(pos);
                }
                else
                {
                    _floraRegrow[pos] = (floraId, SaplingRetrySeconds, 0);
                    _repo.SaveFloraRegrow(_world.LocationId, pos, floraId, SaplingRetrySeconds);
                }

                continue;
            }

            if (GearKeepsFree(pos))
            {
                _floraRegrow[pos] = (floraId, SaplingRetrySeconds, tint); // it comes back once the ship is gone
                continue;
            }

            (done ??= new List<Vector3i>()).Add(pos);

            // Regrow only if the cell is still air, not inside a landed ship, and the host below is a
            // valid ground for it (so flora never grows up through the ship hull/interior). On a void world
            // (#628) the cell must additionally be sealed inside a hull — a plant regrowing in an open cell
            // out there would show the void through its billboard and let the player walk off into space.
            bool bred = IsBredPlant(floraId);
            if (!ShipInteriorContains(new Vector3f(pos.X, pos.Y, pos.Z)) && FloraMayRegrowInto(pos, floraId, out bool intoWater)
                && IsValidFloraHost(floraId, pos) && IsFloraEnclosedForVoidWorld(pos, floraId)
                && (!bred || BredSeedAt(pos) != 0))
            {
                // #2209: a bred plant comes back as the species that stood here — colour and form from its genome.
                int glow = 0;
                if (bred)
                {
                    (tint, glow) = BredStamp(BredSeedAt(pos));
                }

                _world.SetBlock(pos, new BlockId(floraId), tint, glow); // a fruit in its tree kind's colour (#2038), everything else plain
                // #1857: the harvest wrote Air into the station's cell grid (see WriteBackStationCell in the mine
                // path); the regrowth puts the plant back there too, so the hull seen from outside keeps its garden.
                MirrorStationCellDeferred(pos, new BlockId(floraId));
                BroadcastToWorld(new BlockChanged { X = pos.X, Y = pos.Y, Z = pos.Z, Block = floraId, Tint = tint, Glow = glow });
                if (intoWater)
                {
                    UntrackFluid(pos); // the plant takes the water's cell, as a placed block does (AnnouncePlacedBlock)
                    OnFluidRemoved(pos);
                }
            }
            else if (bred)
            {
                ForgetBredPlant(pos); // its soil or its air is gone: the plant does not come back
            }
        }

        FlushMirroredStationCells(); // #1857: one row write + one design refresh per step, however many cells regrew

        if (done != null)
        {
            foreach (var pos in done)
            {
                _floraRegrow.Remove(pos);
                _repo.DeleteFloraRegrow(_world.LocationId, pos); // consumed (regrew or host lost) — clear the persisted row
            }
        }
    }
}
