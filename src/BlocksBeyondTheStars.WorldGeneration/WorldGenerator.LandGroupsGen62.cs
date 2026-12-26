// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 62 — the stands, partial of <see cref="WorldGenerator"/>: one mask for everything that stands on the ground.
/// Plant groups, boulders, crystals, dead trees and giant plants gather where it is high and leave open ground where it is low, so
/// a walk leads from an open view to a thicket and on, instead of over an even scatter. The mask moves things, it does not add any:
/// <see cref="LandStandFactor"/> averages one over a large area. Nothing here runs below
/// <see cref="WorldDescription.GrowthFormsGeneration"/>, so every older world stays bit for bit.
/// <para>
/// The small plants keep the group cells of generation 48 (WorldGenerator.FloraGroupsGen48.cs). Whether a cell holds a group is
/// decided here from generation 62 on: nearly always in a stand, hardly ever on open ground, and more often beside water, which
/// the strip behind that growth pays for (<see cref="LandCellRolls"/>).
/// </para>
/// </summary>
public sealed partial class WorldGenerator
{
    /// <summary>The wavelength of the stands in blocks on an average world. A stand, and the open ground between two, is about
    /// twice that wide: 27 blocks on average, the median 20 (measured).</summary>
    private const double LandStandScale = 14.0;

    /// <summary>The wavelength by the world's landscape character (generation 59): calm land has wide views and large stands,
    /// exciting land changes more often. Only the size differs, never the share, so the mean below holds for every kind.</summary>
    private const double LandStandCalm = 1.35, LandStandExciting = 0.8;

    /// <summary>The noise values mapped to open ground (0) and to the thick of a stand (1), the same distance from the noise's
    /// middle: that alone makes the mean one half.</summary>
    private const double LandStandLow = 0.45, LandStandHigh = 0.55;

    /// <summary>The mean of <see cref="LandStandAt"/> over a large area (measured, pinned by a test).</summary>
    internal const double LandStandMean = 0.5;

    private const long LandStandSalt = 0x57A4D1;

    private bool LandStandsActive => _terrainGeneration >= WorldDescription.GrowthFormsGeneration;

    /// <summary>How deep in a stand a column lies: 0 = open ground, 1 = the thick of it. Torus-periodic, from the seed and the
    /// position alone.</summary>
    internal double LandStandAt(long seed, double worldX, double worldZ)
        => LandStandAt(LandStandsFor(seed, null), worldX, worldZ);

    /// <summary>The factor on the chance of a thing that gathers in stands: <paramref name="open"/> on open ground, more inside,
    /// one on average.</summary>
    internal double LandStandFactor(long seed, double worldX, double worldZ, double open)
        => open + ((1.0 - open) * LandStandAt(seed, worldX, worldZ) / LandStandMean);

    /// <summary>How deep in a stand a column lies whose outline is drawn in by <paramref name="core"/> (a noise value).</summary>
    private double LandStandAt(LandStandWorld land, double worldX, double worldZ, double core = 0.0)
    {
        double m = FbmT(land.Seed + LandStandSalt, worldX, worldZ, land.Scale, octaves: 1);
        double t = (m - core - LandStandLow) / (LandStandHigh - LandStandLow);
        t = t < 0 ? 0 : t > 1 ? 1 : t;
        return t * t * (3.0 - (2.0 * t));
    }

    // ------------------------------------------------------------------ what one world needs

    /// <summary>One world's stands: its wavelength, what a look at the water reads, and the group cells decided so far.</summary>
    private sealed class LandStandWorld
    {
        /// <summary>The cells held: a window of 64 × 64 cells (512 blocks), so the chunks round a player never push each other
        /// out. A slot is one whole number, its key and its answer together, so a reader on another thread sees both or neither.</summary>
        private const int WindowBits = 6;
        private const int WindowMask = (1 << WindowBits) - 1;
        private readonly int[] _cells = new int[1 << (2 * WindowBits)];

        public LandStandWorld(long seed, PlanetType? planet, double scale, ColumnContext? waters)
        {
            Seed = seed;
            Planet = planet;
            Scale = scale;
            Waters = waters;
        }

        public long Seed { get; }

        public PlanetType? Planet { get; }

        public double Scale { get; }

        /// <summary>What the look for water reads, or null on a world without any.</summary>
        public ColumnContext? Waters { get; }

        public bool TryGet(int gi, int gj, out bool holds)
        {
            int cell = System.Threading.Volatile.Read(ref _cells[Slot(gi, gj)]);
            holds = (cell & 1) != 0;
            return cell >> 1 == Key(gi, gj);
        }

        public void Set(int gi, int gj, bool holds)
            => System.Threading.Volatile.Write(ref _cells[Slot(gi, gj)], (Key(gi, gj) << 1) | (holds ? 1 : 0));

        private static int Slot(int gi, int gj) => ((gi & WindowMask) << WindowBits) | (gj & WindowMask);

        /// <summary>Never 0, the empty slot. Worlds have a few thousand cells per axis at most.</summary>
        private static int Key(int gi, int gj) => ((gi << 14) | gj) + 1;
    }

    /// <summary>The stands of the world a seed belongs to. The planet may be left out: it is then the type of the content whose
    /// seed this is, so every caller reads the same mask.</summary>
    private LandStandWorld LandStandsFor(long seed, PlanetType? planet)
    {
        var land = _growth.Stands;
        if (land is null || land.Seed != seed || (planet is not null && !ReferenceEquals(planet, land.Planet)))
        {
            planet ??= LandPlanetOf(seed);
            land = new LandStandWorld(seed, planet, LandStandScale * LandStandStretch(planet), planet is null ? null : LandWaters(planet));
            _growth.Stands = land;
        }

        return land;
    }

    private PlanetType? LandPlanetOf(long seed)
    {
        foreach (var planet in _content.Planets.Values)
        {
            if (PlanetSeed(planet) == seed)
            {
                return planet;
            }
        }

        return null;
    }

    private double LandStandStretch(PlanetType? planet)
    {
        var kind = planet is null ? LandscapeKind.None
            : LandscapeCharacter.For(planet, RosterSeed, _terrainGeneration, _crateredWorld, OnStartBody);
        return LandscapeKinds.LevelOf(kind) switch
        {
            LandscapeLevel.Calm => LandStandCalm,
            LandscapeLevel.Exciting => LandStandExciting,
            _ => 1.0,
        };
    }

    // ------------------------------------------------------------------ the plant groups

    /// <summary>The small plants keep to the core of a stand: their groups are larger than those of generation 48 and close up
    /// there, so they need less ground for the same number of plants.</summary>
    private const double LandPlantCore = 0.08;

    /// <summary>The radius of a group from generation 62 on: the smallest plus up to the span.</summary>
    internal const double LandGroupMinRadius = 2.4, LandGroupRadiusSpan = 2.4;

    /// <summary>The farthest a ring reaches: 5.4 × 1.5 = 8.1 blocks, still less than the 9.6 that the look at the eight
    /// neighbouring cells allows (<see cref="FloraZoneAt"/>).</summary>
    private const double LandGroupReach = (LandGroupMinRadius + LandGroupRadiusSpan + FloraGroupRagged) * FloraGroupRingScale;

    /// <summary>The chance that a group cell holds a group on open ground and in the thick of a stand.</summary>
    internal const double LandCellOpenChance = 0.02, LandCellStandChance = 0.98;

    /// <summary>The chance beside water, and what is left of a cell's chance in the strip behind it, which pays for the first. Over
    /// ten types with water the plants on land stay within 5 % of what the mask alone gives, on average the same (measured).</summary>
    private const double LandShoreChance = 0.6, LandBehindShoreShare = 0.4;

    /// <summary>The columns a look for water asks around the middle of a group: beside the water — the outer ring of the growth
    /// hearts' search, so both read the same columns — and behind the shore.</summary>
    private static readonly (int X, int Z)[] LandBesideShore =
    {
        (6, 0), (4, 4), (0, 6), (-4, 4), (-6, 0), (-4, -4), (0, -6), (4, -4),
    };

    private static readonly (int X, int Z)[] LandBehindShore =
    {
        (15, 0), (11, 11), (0, 15), (-11, 11), (-15, 0), (-11, -11), (0, -15), (11, -11),
    };

    /// <summary>Water this much higher or lower than the ground is no shore for its plants: a gorge, a waterfall.</summary>
    private const int LandShoreStep = 3;

    /// <summary>A fourth zone from generation 62 on: open ground inside a stand, between its groups.</summary>
    internal const int FloraZoneGap = 3;

    /// <summary>The share of surface columns in each zone (open, ring, inside, gap), measured over whole worlds.</summary>
    internal static readonly double[] LandZoneShare = { 0.573, 0.166, 0.203, 0.058 };

    /// <summary>The density factor of each zone before the cap: a clearing keeps a stray plant now and then, a stand is thinly
    /// grown between its groups, and the groups take the rest, so the factors average one.</summary>
    internal static readonly double[] LandZoneFactor = LandZoneFactors(open: 0.05, ring: 0.4, gap: 0.25);

    /// <summary>The zones in the order they fill up on lush ground, where a full zone hands its growth on: the clearings last.</summary>
    private static readonly int[] LandZoneOrder = { FloraZoneInside, FloraZoneRing, FloraZoneGap, FloraZoneOpen };

    private static double[] LandZoneFactors(double open, double ring, double gap)
    {
        double rest = 1.0 - (open * LandZoneShare[FloraZoneOpen]) - (ring * LandZoneShare[FloraZoneRing]) - (gap * LandZoneShare[FloraZoneGap]);
        var factor = new double[4];
        (factor[FloraZoneOpen], factor[FloraZoneRing], factor[FloraZoneGap]) = (open, ring, gap);
        factor[FloraZoneInside] = rest / LandZoneShare[FloraZoneInside];
        return factor;
    }

    /// <summary>The planting chance of a column in <paramref name="zone"/> from the ungrouped, uncapped density
    /// <paramref name="raw"/>: what the cap cuts off in one zone goes to the next, spread over its share of the ground. The mean
    /// over a large area is the ungrouped capped density, however lush the ground.</summary>
    internal static double StandFloraDensity(double raw, int zone)
    {
        double excess = 0.0;
        foreach (int z in LandZoneOrder)
        {
            double want = (raw * LandZoneFactor[z]) + (excess / LandZoneShare[z]);
            double density = want > FloraDensityCap ? FloraDensityCap : want;
            if (z == zone)
            {
                return density;
            }

            excess = (want - density) * LandZoneShare[z];
        }

        return 0.0;
    }

    /// <summary>Whether a group cell holds a group, remembered: every column of a cell and its neighbours asks.</summary>
    private bool LandCellHolds(LandStandWorld land, int gi, int gj, double cellW, double cellH, int lat)
    {
        if (!land.TryGet(gi, gj, out bool holds))
        {
            holds = LandCellRolls(land, gi, gj, cellW, cellH, lat);
            land.Set(gi, gj, holds);
        }

        return holds;
    }

    /// <summary>One roll against the chance of the place. Most cells are decided by the mask alone; only those whose roll lies
    /// between the lowest and the highest chance water could give them look at the ground.</summary>
    private bool LandCellRolls(LandStandWorld land, int gi, int gj, double cellW, double cellH, int lat)
    {
        FloraGroupCentre(land.Seed, gi, gj, cellW, cellH, out double cx, out double cz);
        double stand = LandStandAt(land, cx, cz - (lat / 2), LandPlantCore);
        double chance = LandCellOpenChance + ((LandCellStandChance - LandCellOpenChance) * stand);
        double roll = Noise.Value01(land.Seed + FloraGroupPresenceSalt, gi, 0, gj);
        if (land.Waters is null || roll >= System.Math.Max(chance, LandShoreChance) || roll < chance * LandBehindShoreShare)
        {
            return roll < chance;
        }

        return LandCellHoldsByWater(land.Waters, (int)cx, (int)cz - (lat / 2), planned: roll < chance);
    }

    /// <summary>Whether a cell whose roll water could decide holds its group, whose middle is (<paramref name="x"/>, <paramref name="z"/>):
    /// beside water a cell gets one although the mask has none <paramref name="planned"/>, in the strip behind it one falls away. Asks
    /// first what settles most cells: a look at a column is dear.</summary>
    private bool LandCellHoldsByWater(ColumnContext waters, int x, int z, bool planned)
    {
        var middle = LandColumn(waters, x, z);
        int y = middle.SeabedY;
        if (planned && !LandWaterFarther(waters, x, z, y))
        {
            return true; // no water that far out: neither a strip nor a shore that would change anything
        }

        var wonder = WonderFor(waters.Planet);
        if (middle.WaterTop > y || (wonder.Marshes && MarshRegionAt(wonder, x, z)))
        {
            return planned; // under water: a reef's place, no plant's. In a marsh everything is a shore and nothing would pay for it.
        }

        int wet = 0;
        bool landBehind = false;
        for (int i = 0; i < LandBesideShore.Length && (wet < 2 || !(planned || landBehind)); i++)
        {
            if (LandWaterAt(waters, x + LandBesideShore[i].X, z + LandBesideShore[i].Z, y))
            {
                wet++;
                landBehind = landBehind || (!planned && LandLiesBehind(waters, x, z, y, i));
            }
        }

        return wet >= 2 && (planned || landBehind); // a pool of a block or two is no shore
    }

    private bool LandWaterFarther(ColumnContext waters, int x, int z, int groundY)
    {
        foreach (var (dx, dz) in LandBehindShore)
        {
            if (LandWaterAt(waters, x + dx, z + dz, groundY))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the land goes on behind a shore, on the side away from the water: the strip there pays for the growth, so a
    /// spit of land or a flat full of pools keeps the chance it has.</summary>
    private bool LandLiesBehind(ColumnContext waters, int x, int z, int groundY, int side)
    {
        for (int turn = 3; turn <= 5; turn++)
        {
            var (dx, dz) = LandBehindShore[(side + turn) & 7];
            if (LandWaterAt(waters, x + dx, z + dz, groundY))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether a column holds open water about as high as the ground beside it.</summary>
    private bool LandWaterAt(ColumnContext waters, int x, int z, int groundY)
    {
        var col = LandColumn(waters, x, z);
        return col.WaterTop > col.SeabedY && col.ColumnFluid == waters.SeaWaterId && col.IceTop == 0
            && System.Math.Abs(col.WaterTop - groundY) <= LandShoreStep;
    }

    private ColumnProfile LandColumn(ColumnContext columns, int x, int z)
    {
        System.Span<ColumnBand> bands = stackalloc ColumnBand[MaxColumnBands];
        System.Span<(int Lo, int Hi)> tunnels = stackalloc (int Lo, int Hi)[TunnelMaxSpans];
        return ColumnProfileFor(columns, WorldConstants.WrapX(x, _circumference), Wz(z), bands, tunnels);
    }

    /// <summary>The columns' constants when this world can hold open water at all (a sea, ponds, rivers), else null: a desert
    /// never pays for a look.</summary>
    private ColumnContext? LandWaters(PlanetType planet)
    {
        var columns = TunnelProbeFor(planet).Ctx;
        bool sea = columns.FluidId == columns.SeaWaterId && columns.FluidLevel != int.MinValue;
        return !columns.SeaWaterId.IsAir && (sea || columns.Ponds || columns.RiverField.FillFluid == columns.SeaWaterId) ? columns : null;
    }
}
