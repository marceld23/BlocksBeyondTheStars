// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 62 — the growth forms, partial of <see cref="WorldGenerator"/>. More than every second plant group
/// (WorldGenerator.LandGroupsGen62.cs says where they stand) gets a heart: a few big bundles of one form
/// (<see cref="GrowthForms"/>), some thick tufts at their rim, and fewer small plants around them. What grows where and how much
/// is <c>data/growth.json</c>; the pure rules are <see cref="GrowthRules"/>. The coral's own places are
/// WorldGenerator.CoralGen62.cs, the vines before walls and under crowns WorldGenerator.LedgeVineGen62.cs and
/// WorldGenerator.BlossomVineGen62.cs.
/// <para>
/// A heart belongs to its group cell and is worked out once, from the seed and the world position alone
/// (<see cref="BuildGrowthHeart"/>), then remembered: every chunk it reaches writes its own part of the same heart. The chunk
/// itself only answers whether a cell is free. Nothing here runs below generation 62 or on a type the table does not name.
/// </para>
/// </summary>
public sealed partial class WorldGenerator
{
    private const long GrowthHeartSalt = 0x62_6E0B01, GrowthFormSalt = 0x62_6E0B02, GrowthShapeSalt = 0x62_6E0B03;
    private const long GrowthColumnSalt = 0x62_6E0B04;

    /// <summary>The farthest a heart reaches from the middle of its group: the widest search (6), one step on to a wall's foot,
    /// and its own radius.</summary>
    private const int GrowthReach = 6 + 1 + GrowthRules.HeartRadius;

    /// <summary>A step in the ground of this many blocks is a wall to lean on.</summary>
    private const int GrowthWallStep = 2;

    /// <summary>Where a heart looks for something to lean on, around the middle of its group: the middle, three blocks out, six
    /// blocks out — a form's search says how many of them count.</summary>
    private static readonly (int X, int Z)[] GrowthSearch =
    {
        (0, 0),
        (3, 0), (2, 2), (0, 3), (-2, 2), (-3, 0), (-2, -2), (0, -3), (2, -2),
        (6, 0), (4, 4), (0, 6), (-4, 4), (-6, 0), (-4, -4), (0, -6), (4, -4),
    };

    private static readonly (int X, int Z)[] GrowthSides = { (1, 0), (0, 1), (-1, 0), (0, -1) };

    private readonly GrowthMemo _growth = new();

    /// <summary>One heart, relative to the middle of its group: the bundles and the small plants that make room.</summary>
    private sealed class GrowthHeart
    {
        public int X, Z;
        public ulong Rank;
        public (sbyte X, sbyte Z, byte Form)[] Bundles = System.Array.Empty<(sbyte, sbyte, byte)>();
        public (sbyte X, sbyte Z)[] Gone = System.Array.Empty<(sbyte, sbyte)>();
    }

    /// <summary>The hearts worked out so far and the last world's plan. A heart costs a few dozen column look-ups and up to four
    /// chunks share it, stacked ones not counted. Locked like the column memos: the client's minimap bakes on its own thread.</summary>
    private sealed class GrowthMemo
    {
        private const int Cap = 4096;
        private readonly object _gate = new();
        private readonly Dictionary<(string Planet, int I, int J), GrowthHeart?> _hearts = new();
        private GrowthPlan? _plan;
        private LandStandWorld? _stands;

        /// <summary>The stands of the last world asked for (WorldGenerator.LandGroupsGen62.cs): they decide which cells hold a
        /// group, so they are forgotten together with the hearts.</summary>
        public LandStandWorld? Stands
        {
            get => System.Threading.Volatile.Read(ref _stands);
            set => System.Threading.Volatile.Write(ref _stands, value);
        }

        public GrowthPlan? Plan
        {
            get => System.Threading.Volatile.Read(ref _plan);
            set => System.Threading.Volatile.Write(ref _plan, value);
        }

        public bool TryGet(string planet, int i, int j, out GrowthHeart? heart)
        {
            lock (_gate)
            {
                return _hearts.TryGetValue((planet, i, j), out heart);
            }
        }

        public void Set(string planet, int i, int j, GrowthHeart? heart)
        {
            lock (_gate)
            {
                if (_hearts.Count >= Cap)
                {
                    _hearts.Clear(); // a heart is a pure function of the world: forgetting one only costs its look-ups again
                }

                _hearts[(planet, i, j)] = heart;
            }
        }

        public void Clear()
        {
            Stands = null;
            lock (_gate)
            {
                _hearts.Clear();
            }
        }
    }

    /// <summary>The table's row of one planet type with every key looked up (immutable once built).</summary>
    private sealed class GrowthPlan
    {
        public PlanetType Planet = null!;
        public double Hearts, Kept, VineFibre, VineBerries;
        public GrowthFormRow[] Rows = System.Array.Empty<GrowthFormRow>();
        public double[] Shares = System.Array.Empty<double>();
        public int[] Rims = System.Array.Empty<int>();
        public BlockId[] Ids = System.Array.Empty<BlockId>();
        public GrowthYield[] Gives = System.Array.Empty<GrowthYield>();
        public bool[] Mineral = System.Array.Empty<bool>();
        public bool GrowsMineral;
        public HashSet<ushort>[] Hosts = System.Array.Empty<HashSet<ushort>>();
        public double[][] Likes = System.Array.Empty<double[]>();

        /// <summary>The three forms that count places of their own: where their row stands, and their share of those places.</summary>
        public int Coral = -1, Ledge = -1, Blossom = -1;
        public double CoralShare, SeabedShare, LedgeShare, BlossomShare;

        /// <summary>The small wild plants a bundle may take the place of, with what each gives.</summary>
        public readonly Dictionary<ushort, GrowthYield> SmallPlants = new();

        /// <summary>Small plants that give what no bundle gives (a blue blossom, a toxic gland): they keep their place.</summary>
        public readonly HashSet<ushort> Keeps = new();
        public readonly HashSet<ushort> Rock = new();

        /// <summary>The form of a heart from its roll, or −1: the shares may leave some groups as they are.</summary>
        public int FormFor(double roll)
        {
            double sum = 0;
            for (int i = 0; i < Shares.Length; i++)
            {
                sum += Shares[i];
                if (roll < sum)
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <summary>What every look-up of one heart needs: the chunk's constants and the column phase's.</summary>
    private readonly struct GrowthProbe
    {
        public GrowthProbe(FillContext k, ColumnContext columns, GrowthPlan plan)
        {
            K = k;
            Columns = columns;
            Plan = plan;
        }

        public readonly FillContext K;
        public readonly ColumnContext Columns;
        public readonly GrowthPlan Plan;
    }

    /// <summary>This world's plan, or null when nothing grows here: an older generation, a type the table does not name, or an
    /// airless moon of a type that has air.</summary>
    private GrowthPlan? GrowthPlanFor(PlanetType planet)
    {
        if (_terrainGeneration < WorldDescription.GrowthFormsGeneration || planet.Growth is not { } world
            || (_crateredWorld && !planet.IsAirless))
        {
            return null;
        }

        var plan = _growth.Plan;
        if (plan is null || !ReferenceEquals(plan.Planet, planet))
        {
            plan = BuildGrowthPlan(planet, world);
            _growth.Plan = plan;
        }

        return plan;
    }

    private GrowthPlan BuildGrowthPlan(PlanetType planet, GrowthWorld world)
    {
        var table = _content.Growth;
        int n = table.Forms.Count;
        var plan = new GrowthPlan
        {
            Planet = planet,
            Hearts = world.Hearts ?? table.Hearts,
            Kept = table.SmallPlantsKept,
            VineFibre = world.VineFibre,
            VineBerries = world.VineBerries,
            Rows = table.Forms.ToArray(),
            Shares = new double[n],
            Rims = new int[n],
            Ids = new BlockId[n],
            Gives = new GrowthYield[n],
            Mineral = new bool[n],
            Hosts = new HashSet<ushort>[n],
            Likes = new double[n][],
        };
        for (int i = 0; i < n; i++)
        {
            var row = plan.Rows[i];
            var block = _content.GetBlock(row.Block);
            double share = block is null ? 0.0 : world.Forms.GetValueOrDefault(row.Block);
            plan.Shares[i] = GrowthForms.DrawsHearts(row.Block) ? share : 0.0;
            TakeOwnPlaces(plan, world, row.Block, i, share);
            plan.Rims[i] = table.Forms.FindIndex(f => f.Block == row.Rim);
            plan.Ids[i] = block?.NumericId ?? BlockId.Air;
            plan.Gives[i] = block is null ? default : GrowthYield.Of(block);
            plan.Mineral[i] = plan.Gives[i].Crystals > 0 && GrowthForms.IsMineral(row.Block);
            plan.GrowsMineral |= plan.Mineral[i] && plan.Shares[i] > 0.0;
            plan.Hosts[i] = GrowthHostsOf(row.Block);
            plan.Likes[i] = GrowthLikesOf(row);
        }

        SortSmallPlants(plan);
        foreach (var key in new[] { "stone", "granite", "sandstone", "basalt", "scree", "crystal" })
        {
            plan.Rock.Add(_content.GetBlock(key)?.NumericId.Value ?? 0);
        }

        return plan;
    }

    /// <summary>Which small plants make room for a heart, with what each gives, and which always stay.</summary>
    private void SortSmallPlants(GrowthPlan plan)
    {
        foreach (var sp in FloraCatalog.All)
        {
            // An own list, not the wild hives' (IsWildSmallPlant): a solid mushroom or cactus makes room as well, or a heart
            // would have holes wherever one stands.
            if (sp.OnSurface && !sp.Aquatic && !sp.Hanging && !sp.Cultivated && !sp.Authored && !sp.Fruit && !sp.Rainbow && !sp.Growth
                && _content.GetBlock(sp.Key) is { } small)
            {
                if (GrowthYield.Covers(small))
                {
                    plan.SmallPlants[small.NumericId.Value] = GrowthYield.Of(small);
                }
                else
                {
                    plan.Keeps.Add(small.NumericId.Value);
                }
            }
        }
    }

    /// <summary>Notes the row and the share of a form that stands in no drawn heart.</summary>
    private static void TakeOwnPlaces(GrowthPlan plan, GrowthWorld world, string key, int row, double share)
    {
        switch (key)
        {
            case GrowthForms.FingerCoralKey:
                (plan.Coral, plan.CoralShare, plan.SeabedShare) = (row, share, world.Seabed);
                break;
            case GrowthForms.LedgeVineKey:
                (plan.Ledge, plan.LedgeShare) = (row, share);
                break;
            case GrowthForms.BlossomVineKey:
                (plan.Blossom, plan.BlossomShare) = (row, share);
                break;
        }
    }

    private HashSet<ushort> GrowthHostsOf(string key)
    {
        var hosts = new HashSet<ushort>();
        if (FloraCatalog.Find(key) is { } species)
        {
            foreach (var list in new[] { species.Hosts, species.LateHosts })
            {
                foreach (var host in list)
                {
                    if (_content.GetBlock(host) is { } block)
                    {
                        hosts.Add(block.NumericId.Value);
                    }
                }
            }
        }

        return hosts;
    }

    private static double[] GrowthLikesOf(GrowthFormRow row)
    {
        var likes = new double[(int)GrowthPlace.Tree + 1];
        foreach (var liked in row.Places)
        {
            if (Shared.Content.GameContent.TryGrowthPlace(liked.Key, out var place))
            {
                likes[(int)place] = liked.Value;
            }
        }

        return likes;
    }

    // ------------------------------------------------------------------ the chunk's part

    /// <summary>Whether the world was made with plant life. With the option off the vines and corals stay away, and what costs plant
    /// fibre finds no small plant to pay it. The crystal groups stay: they stand for the loose crystals this pass has taken.</summary>
    private bool PlantsOn => _floraFactor > 0.0;

    /// <summary>Writes the hearts that reach into this chunk: the bundles first, then the gaps the small plants leave.
    /// <paramref name="groundTops"/> = each column's ground, indexed <c>lx * ChunkSize + lz</c>; <paramref name="blossomTrees"/> =
    /// the trees whose vines this pass hangs.</summary>
    private void StampGrowth(ChunkData chunk, FillContext k, System.ReadOnlySpan<int> groundTops,
        List<(FruitRecorder Tree, int X, int Z)>? blossomTrees)
    {
        const int cs = WorldConstants.ChunkSize;
        if (GrowthPlanFor(k.Planet) is not { } plan)
        {
            return;
        }

        if (PlantsOn)
        {
            StampLedgeVines(chunk, k, plan, groundTops);
        }

        HangBlossomVines(chunk, k, blossomTrees);
        if (!AnyGroundIn(groundTops, k.Origin.Y))
        {
            return; // the air and the rock of a world: most of its chunks stop here
        }

        // One mark per column: 0 nothing, 1 the small plant goes, 2 + n a bundle of form n. Two hearts may meet in a column;
        // the higher rank has it, whatever order the cells are walked in.
        System.Span<byte> marks = stackalloc byte[cs * cs];
        System.Span<ulong> ranks = stackalloc ulong[cs * cs];
        marks.Clear();
        ranks.Clear();
        GatherGrowthHearts(k, plan, marks, ranks);
        for (int i = 0; i < marks.Length; i++)
        {
            int ly = groundTops[i] + 1 - k.Origin.Y;
            if (marks[i] == 0 || ly < 0 || ly >= cs)
            {
                continue;
            }

            int lx = i / cs, lz = i % cs;
            var cell = chunk.Get(lx, ly, lz);
            bool plant = plan.SmallPlants.ContainsKey(cell.Value);
            if (marks[i] == 1)
            {
                if (plant)
                {
                    chunk.Set(lx, ly, lz, BlockId.Air);
                }
            }
            else if (cell.IsAir || plant || (marks[i] - 2 == plan.Coral && cell == k.SeaWaterId)) // a trunk, a boulder, a ruin keeps its cell
            {
                chunk.Set(lx, ly, lz, plan.Ids[marks[i] - 2]);
            }
        }
    }

    private static bool AnyGroundIn(System.ReadOnlySpan<int> groundTops, int originY)
    {
        foreach (int top in groundTops)
        {
            if (top + 1 >= originY && top + 1 < originY + WorldConstants.ChunkSize)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Walks the group cells whose heart may reach the chunk and marks its columns.</summary>
    private void GatherGrowthHearts(FillContext k, GrowthPlan plan, System.Span<byte> marks, System.Span<ulong> ranks)
    {
        const int cs = WorldConstants.ChunkSize;
        int lat = LatPeriod;
        int cellsX = System.Math.Max(1, _circumference / FloraGroupCell), cellsZ = System.Math.Max(1, lat / FloraGroupCell);
        const int span = cs + (2 * GrowthReach);
        int firstX = (int)((long)WorldConstants.WrapX(k.Origin.X - GrowthReach, _circumference) * cellsX / _circumference);
        int firstZ = (int)((long)(Wz(k.Origin.Z - GrowthReach) + (lat / 2)) * cellsZ / lat);
        int nx = System.Math.Min(cellsX, (span / FloraGroupCell) + 2), nz = System.Math.Min(cellsZ, (span / FloraGroupCell) + 2);
        ColumnContext? columns = null;
        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                int gi = (firstX + i) % cellsX, gj = (firstZ + j) % cellsZ;
                if (!_growth.TryGet(plan.Planet.Key, gi, gj, out var heart))
                {
                    GrowthCellMiddle(k.Seed, gi, gj, out int mx, out int mz);
                    if (!GrowthReaches(k, mx, mz))
                    {
                        continue; // a heart that never comes near this chunk is worked out by the chunk it stands in
                    }

                    columns ??= BuildColumnContext(k);
                    heart = BuildGrowthHeart(new GrowthProbe(k, columns, plan), gi, gj);
                    _growth.Set(plan.Planet.Key, gi, gj, heart);
                }

                if (heart is not null)
                {
                    MarkGrowthHeart(k, heart, marks, ranks);
                }
            }
        }
    }

    private bool GrowthReaches(FillContext k, int mx, int mz)
    {
        int dx = WorldConstants.WrapDeltaX(mx - k.Origin.X, _circumference), dz = WorldConstants.WrapDeltaZ(mz - k.Origin.Z, _circumference);
        return dx >= -GrowthReach && dx < WorldConstants.ChunkSize + GrowthReach && dz >= -GrowthReach && dz < WorldConstants.ChunkSize + GrowthReach;
    }

    private void MarkGrowthHeart(FillContext k, GrowthHeart heart, System.Span<byte> marks, System.Span<ulong> ranks)
    {
        const int cs = WorldConstants.ChunkSize;
        int x0 = WorldConstants.WrapDeltaX(heart.X - k.Origin.X, _circumference);
        int z0 = WorldConstants.WrapDeltaZ(heart.Z - k.Origin.Z, _circumference);
        foreach (var (dx, dz) in heart.Gone)
        {
            int lx = x0 + dx, lz = z0 + dz;
            if (lx >= 0 && lx < cs && lz >= 0 && lz < cs && marks[(lx * cs) + lz] == 0)
            {
                marks[(lx * cs) + lz] = 1;
            }
        }

        foreach (var (dx, dz, form) in heart.Bundles)
        {
            int lx = x0 + dx, lz = z0 + dz;
            if (lx >= 0 && lx < cs && lz >= 0 && lz < cs && heart.Rank > ranks[(lx * cs) + lz])
            {
                marks[(lx * cs) + lz] = (byte)(2 + form);
                ranks[(lx * cs) + lz] = heart.Rank;
            }
        }
    }

    // ------------------------------------------------------------------ one heart

    /// <summary>Whether this group cell holds a group with a heart. The dearer question second: a cell may look for water.</summary>
    private bool GrowthCellHasHeart(long seed, GrowthPlan plan, int gi, int gj)
    {
        var (cellW, cellH) = FloraGroupCellSize();
        return Noise.Value01(seed + GrowthHeartSalt, gi, 0, gj) < plan.Hearts
            && LandCellHolds(LandStandsFor(seed, plan.Planet), gi, gj, cellW, cellH, LatPeriod);
    }

    /// <summary>The column the group of a cell is centred on, whether the cell holds one or not.</summary>
    private void GrowthCellMiddle(long seed, int gi, int gj, out int x, out int z)
    {
        var (cellW, cellH) = FloraGroupCellSize();
        FloraGroupCentre(seed, gi, gj, cellW, cellH, out double cx, out double cz);
        x = WorldConstants.WrapX((int)cx, _circumference);
        z = Wz((int)cz - (LatPeriod / 2));
    }

    private (double W, double H) FloraGroupCellSize()
        => ((double)_circumference / System.Math.Max(1, _circumference / FloraGroupCell), (double)LatPeriod / System.Math.Max(1, LatPeriod / FloraGroupCell));

    /// <summary>Works one heart out: its form, the place it leans on, its bundles on ground that carries them, and the small
    /// plants of its group that make room. Null when the cell holds none.</summary>
    private GrowthHeart? BuildGrowthHeart(in GrowthProbe p, int gi, int gj)
    {
        long seed = p.K.Seed;
        if (!GrowthCellHasHeart(seed, p.Plan, gi, gj))
        {
            return null;
        }

        GrowthCellMiddle(seed, gi, gj, out int mx, out int mz);
        ulong hash = StableHashing.Mix64(unchecked((ulong)(seed + GrowthShapeSalt)) ^ (((ulong)(uint)gi << 32) | (uint)gj));
        if (IsDeepSeaFloor(p, GrowthColumn(p, mx, mz)))
        {
            return PlantsOn ? BuildReef(p, gi, gj, mx, mz, hash) : null;
        }

        int form = GrowthFormAt(p, gi, gj, mx, mz, hash, out int ax, out int az, out int ay);
        if (form < 0)
        {
            return null;
        }

        var spots = new List<GrowthSpot>();
        var bids = new List<GrowthBid>();
        foreach (var s in GrowthRules.SpotsFor(hash, p.Plan.Rows[form], form, p.Plan.Rims[form]))
        {
            int x = mx + ax + s.DX, z = mz + az + s.DZ;
            var col = GrowthColumn(p, x, z);
            int rise = col.SeabedY - ay; // a coral stays as close to the water as the place it leans on
            if (rise >= -1 && rise <= (form == p.Plan.Coral ? 0 : 1) && GrowthRootsAt(p, col, s.Form) && !GrowthKeepsOut(p, col, x, z))
            {
                var stands = GroundPlantAt(p.K, col, x, z);
                var gives = p.Plan.SmallPlants.GetValueOrDefault(stands.Value);
                if (p.Plan.Keeps.Contains(stands.Value) || (gives.Crystals > 0 && !p.Plan.GrowsMineral))
                {
                    continue; // nothing on this world would give the crystal back
                }

                spots.Add(new GrowthSpot(ax + s.DX, az + s.DZ, s.Form));
                bids.Add(new GrowthBid(p.Plan.Gives[s.Form], gives, p.Plan.Mineral[s.Form]));
            }
        }

        return spots.Count == 0 ? null : SettleGrowthHeart(p, gi, gj, mx, mz, hash, spots, bids);
    }

    /// <summary>Weighs the bundles against the small plants of the group and puts the heart together.</summary>
    private GrowthHeart? SettleGrowthHeart(in GrowthProbe p, int gi, int gj, int mx, int mz, ulong hash, List<GrowthSpot> spots, List<GrowthBid> bids)
    {
        var small = GrowthNeighbours(p, gi, gj, mx, mz, hash, spots, out var cells);
        var planted = new bool[bids.Count];
        var gone = new bool[small.Count];
        // A crystal group mostly stands where no plant gives crystals, so the other hearts of its world give one up for it.
        bool owes = p.Plan.GrowsMineral && !bids.Exists(b => b.Free);
        // And every heart pays its part of the vines, which hang where no small plant stands.
        var owed = new GrowthYield(GrowthRules.Owed(hash, 3, p.Plan.VineFibre), GrowthRules.Owed(hash, 4, p.Plan.VineBerries), owes ? 1 : 0);
        GrowthRules.Settle(bids, small, p.Plan.Kept, owed, planted, gone);

        var bundles = new List<(sbyte, sbyte, byte)>();
        for (int i = 0; i < spots.Count; i++)
        {
            if (planted[i])
            {
                bundles.Add(((sbyte)spots[i].DX, (sbyte)spots[i].DZ, (byte)spots[i].Form));
            }
        }

        if (bundles.Count == 0)
        {
            return null;
        }

        var room = new List<(sbyte, sbyte)>();
        for (int i = 0; i < gone.Length; i++)
        {
            if (gone[i])
            {
                room.Add(((sbyte)cells[i].X, (sbyte)cells[i].Z));
            }
        }

        return new GrowthHeart { X = mx, Z = mz, Rank = hash | 1UL, Bundles = bundles.ToArray(), Gone = room.ToArray() };
    }

    /// <summary>What the group's small plants give that stand beside the bundles, in a shuffled order. A column belongs to one
    /// group only, so no plant pays for two hearts.</summary>
    private List<GrowthYield> GrowthNeighbours(in GrowthProbe p, int gi, int gj, int mx, int mz, ulong hash, List<GrowthSpot> spots,
        out List<(int X, int Z)> cells)
    {
        const int reach = (int)(LandGroupMinRadius + LandGroupRadiusSpan + FloraGroupRagged) + 1;
        var found = new List<(ulong Order, int X, int Z, GrowthYield Gives)>();
        for (int dx = -reach; dx <= reach; dx++)
        {
            for (int dz = -reach; dz <= reach; dz++)
            {
                int x = mx + dx, z = mz + dz;
                if ((dx * dx) + (dz * dz) > reach * reach || spots.Exists(s => s.DX == dx && s.DZ == dz)
                    || FloraZoneAt(p.K.Seed, x, z, p.K.Planet, out int ci, out int cj) != FloraZoneInside || ci != gi || cj != gj)
                {
                    continue;
                }

                var plant = GroundPlantAt(p.K, GrowthColumn(p, x, z), x, z);
                if (!plant.IsAir && p.Plan.SmallPlants.TryGetValue(plant.Value, out var gives))
                {
                    found.Add((StableHashing.Mix64(hash ^ (ulong)(uint)((dx * 64) + dz + 4096)), dx, dz, gives));
                }
            }
        }

        found.Sort((a, b) => a.Order.CompareTo(b.Order));
        cells = found.ConvertAll(f => (f.X, f.Z));
        return found.ConvertAll(f => f.Gives);
    }

    // ------------------------------------------------------------------ where it stands

    /// <summary>The place a heart of this form leans on, relative to the middle of its group: of the columns around it that
    /// carry the form, the one it likes best (the table's places). False when none does.</summary>
    private bool FindGrowthPlace(in GrowthProbe p, int form, int mx, int mz, ulong hash, out int ax, out int az, out int ay)
    {
        ax = az = ay = 0;
        var likes = p.Plan.Likes[form];
        int look = p.Plan.Rows[form].Search switch { 0 => 1, 3 => 9, _ => GrowthSearch.Length };
        double best = 0.0;
        int turn = (int)(hash % 8);
        for (int i = 0; i < look; i++)
        {
            var (dx, dz) = GrowthSearch[i == 0 ? 0 : 1 + (((i - 1) & ~7) | (((i - 1) + turn) & 7))]; // no side of the group is favoured
            var col = GrowthColumn(p, mx + dx, mz + dz);
            if (!GrowthRootsAt(p, col, form))
            {
                continue;
            }

            double liked = System.Math.Max(likes[(int)GrowthPlace.Open], p.Plan.Rock.Contains(col.SurfaceId.Value) ? likes[(int)GrowthPlace.Rock] : 0.0);
            LeanOn(p, likes, form, col, ref dx, ref dz, mx, mz, ref liked);
            if (liked > best)
            {
                best = liked;
                (ax, az, ay) = (dx, dz, GrowthColumn(p, mx + dx, mz + dz).SeabedY);
            }
        }

        return best > 0.0;
    }

    /// <summary>What stands two blocks away on the four sides of a column: a wall, a bank, lava, a tree. A wall draws the heart
    /// one step on, to its foot.</summary>
    private void LeanOn(in GrowthProbe p, double[] likes, int form, ColumnProfile col, ref int dx, ref int dz, int mx, int mz, ref double liked)
    {
        int x = mx + dx, z = mz + dz;
        foreach (var (sx, sz) in GrowthSides)
        {
            var side = GrowthColumn(p, x + (2 * sx), z + (2 * sz));
            bool wet = side.WaterTop > side.SeabedY;
            if (wet && System.Math.Abs(side.WaterTop - col.SeabedY) <= 2)
            {
                bool lava = side.ColumnFluid == p.K.LavaFloorId;
                liked = System.Math.Max(liked, lava ? likes[(int)GrowthPlace.Lava]
                    : side.ColumnFluid == p.K.SeaWaterId && side.IceTop == 0 && (form != p.Plan.Coral || side.WaterTop == p.K.FluidLevel)
                        ? likes[(int)GrowthPlace.Shore] : 0.0); // a coral grows at the sea, not on a river's bank
            }
            else if (!wet && side.SeabedY >= col.SeabedY + GrowthWallStep && likes[(int)GrowthPlace.Wall] > liked)
            {
                liked = likes[(int)GrowthPlace.Wall];
                var foot = GrowthColumn(p, x + sx, z + sz);
                if (System.Math.Abs(foot.SeabedY - col.SeabedY) <= 1 && GrowthRootsAt(p, foot, form))
                {
                    (dx, dz) = (x + sx - mx, z + sz - mz);
                }
            }

            if (likes[(int)GrowthPlace.Tree] > liked && GrowthTreeAt(p, side, x + (2 * sx), z + (2 * sz)))
            {
                liked = likes[(int)GrowthPlace.Tree];
            }
        }
    }

    /// <summary>Whether a tree most likely roots at a column: the tree pass's own roll against the density of the column's
    /// biome (<see cref="StampTrees"/>). Only a preference hangs on it, so the pass's rarer refusals are not asked.</summary>
    private bool GrowthTreeAt(in GrowthProbe p, ColumnProfile col, int x, int z)
    {
        if (!p.K.Trees)
        {
            return false;
        }

        double roll = Noise.Value01(p.K.Seed + 5150, WorldConstants.WrapX(x, _circumference), 11, Wz(z));
        var biome = p.K.Biomes[col.BiomeIndex];
        double density = p.K.TreeDensity * biome.TreeMul * biome.Theme.TreeMulFor(_terrainGeneration);
        return roll < density * WoodTreeFactor // the first look spares most columns the masks
            && roll < density * TreeFactorAt(p.K.Planet, p.K.Seed, x, z, ForestMaskAt(p.K.Planet, p.K.Seed, x, z), roll / density);
    }

    /// <summary>Whether a form roots at a column: dry ground of the kind it grows on, no tar.</summary>
    private static bool GrowthRootsAt(in GrowthProbe p, ColumnProfile col, int form)
        => col.SeabedY + 1 > col.WaterTop && col.OilSeepLo == int.MaxValue && !col.OilPuddle && p.Plan.Hosts[form].Contains(col.SurfaceId.Value);

    /// <summary>Whether something else has the ground of a column: a sand sea, a shrine or a reserved site, the vent of a geyser or
    /// of a blowhole, a cave mouth. Asked for the bundles only, the dearest test last.</summary>
    private bool GrowthKeepsOut(in GrowthProbe p, ColumnProfile col, int x, int z)
        => IsSandSeaAt(p.K.Planet, x, z) || RuneShrineClaims(p.K.Planet, x, z, 1) || (p.K.Geysers && GeyserRollsAt(p.K.Seed, x, z))
            || (WonderFor(p.K.Planet) is { Blowholes: true } wonder && BlowholeAt(p.K.Planet, wonder, x, z))
            || TunnelOpensGround(p.K.Planet, x, z, col.SeabedY);

    /// <summary>A column's profile, on its canonical coordinates: a heart may lie across a seam of the world.</summary>
    private ColumnProfile GrowthColumn(in GrowthProbe p, int x, int z) => LandColumn(p.Columns, x, z);

    // ------------------------------------------------------------------ the crystal columns

    /// <summary>Whether a loose crystal column of the set dressing makes room for what the crystal groups give (generation 62,
    /// the table's <c>crystalColumns</c>). Never on an older world.</summary>
    private bool GrowthTakesCrystalColumn(PlanetType planet, int wx, int wz)
        => GrowthPlanFor(planet) is not null
            && Noise.Value01(PlanetSeed(planet) + GrowthColumnSalt, WorldConstants.WrapX(wx, _circumference), 3, Wz(wz)) >= planet.Growth!.CrystalColumns;
}
