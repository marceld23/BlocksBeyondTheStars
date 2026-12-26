// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Concurrent;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 63 (#4672): the lakes that lie in a landform — the caldera lake, the shield volcano's summit lake, the
/// maar lake and the tarn — end at their rim (partial of <see cref="WorldGenerator"/>). Before, a lake took its level from the
/// raw ground at the landform's centre and its outline from a fixed share of the radius, so on a slope, and at every caldera's
/// foot, the water stood like a wall over lower ground.
/// <para>From this generation a lake is a closed SHAPE (a disc out to the crest, a tarn's rectangle). Its level is the lowest
/// ground among all columns that touch the shape from outside — the lowest point of its rim, where a river's water counts as
/// the ground — but never higher than the landform's own design. Every column inside the shape whose ground lies below the level
/// is water up to it. So a water column's neighbour is water of the same level, or ground at least that high: no wall, by
/// construction. A lake that is not two blocks deep anywhere, or whose rim reaches down to the sea, is left out.</para>
/// <para>The lake owns its columns: no pond, river reach below its level, sea fill or small body stands in it. It is read from
/// the ground BEFORE the site grades (<see cref="GradedHeight"/>), so a town that grows never moves a lake, and a grade
/// keeps the shore instead (<see cref="KeepRimLakeSealed"/>). Because a graded height asks for the lake, nothing that resolves one
/// (<see cref="BuildRimLake"/>) may ask <see cref="SurfaceHeight"/>: that would never end. A pure function of the world, cached once per lake and process.</para>
/// </summary>
public sealed partial class WorldGenerator
{
    /// <summary>The lakes with a rim, in their order of precedence.</summary>
    private enum RimLakeKind : byte
    {
        Caldera,
        Shield,
        Maar,
        Tarn,

        /// <summary>An oasis's pond: it is dug into the ground, so it is no lake of a hollow - only its level is found here.</summary>
        Oasis,
    }

    /// <summary>How many kinds lie in a landform's hollow (an oasis does not).</summary>
    private const int RimLakeKinds = 4;

    /// <summary>A lake shallower than this everywhere is left out.</summary>
    private const int RimLakeMinDepth = 2;

    /// <summary>The outline a lake may fill, in offsets from its landform's centre: a disc, or a tarn's rectangle.</summary>
    private readonly struct RimLakeShape
    {
        private readonly bool _round;
        private readonly double _radius, _cos, _sin, _alongLo, _alongHi, _halfWidth;

        public RimLakeShape(double radius)
            : this()
        {
            _round = true;
            _radius = radius;
        }

        public RimLakeShape(double angle, double alongLo, double alongHi, double halfWidth)
            : this()
        {
            _cos = System.Math.Cos(angle);
            _sin = System.Math.Sin(angle);
            _alongLo = alongLo;
            _alongHi = alongHi;
            _halfWidth = halfWidth;
        }

        /// <summary>How far the shape and the columns that touch it reach from the centre, on either axis.</summary>
        public int Reach => (int)System.Math.Ceiling(_round ? _radius
            : System.Math.Max(System.Math.Abs(_alongLo), System.Math.Abs(_alongHi)) + _halfWidth) + 1;

        /// <summary>The spacing of the inner samples: a small maar is looked at closely, a caldera on a wide grid.</summary>
        public int SampleStep(int widest) => System.Math.Clamp((int)((_round ? _radius : _halfWidth) / 6.0), 3, widest);

        /// <summary>The middle of the shape.</summary>
        public (int Dx, int Dz) Middle => _round ? (0, 0)
            : ((int)System.Math.Round((_alongLo + _alongHi) * 0.5 * _cos), (int)System.Math.Round((_alongLo + _alongHi) * 0.5 * _sin));

        /// <summary>Whether a column may hold the lake's water.</summary>
        public bool Holds(double dx, double dz) => Within(dx, dz, 0.0);

        /// <summary>Whether a column lies in the shape or touches it.</summary>
        public bool Near(double dx, double dz) => Within(dx, dz, 1.0);

        private bool Within(double dx, double dz, double margin)
        {
            if (_round)
            {
                double r = _radius + margin;
                return dx * dx + dz * dz < r * r || (margin > 0.0 && dx * dx + dz * dz <= r * r);
            }

            double along = dx * _cos + dz * _sin, across = -dx * _sin + dz * _cos;
            return margin > 0.0
                ? along >= _alongLo - margin && along <= _alongHi + margin && System.Math.Abs(across) <= _halfWidth + margin
                : along > _alongLo && along < _alongHi && System.Math.Abs(across) < _halfWidth;
        }
    }

    /// <summary>One resolved lake: its shape, its water's top cell and what fills it.</summary>
    private sealed class RimLake
    {
        public static readonly RimLake None = new(default, int.MinValue, false);

        public RimLake(RimLakeShape shape, int level, bool lava)
        {
            Shape = shape;
            Level = level;
            Lava = lava;
        }

        public RimLakeShape Shape { get; }

        /// <summary>The top water cell, or <see cref="int.MinValue"/> when the landform stays dry.</summary>
        public int Level { get; }

        public bool Lava { get; }

        public bool IsDry => Level == int.MinValue;
    }

    /// <summary>The resolved lakes of one world. Two threads may resolve the same lake at once: both get the same answer.</summary>
    private sealed class RimLakeBook
    {
        /// <summary>The lakes the chunks hold.</summary>
        public readonly ConcurrentDictionary<(RimLakeKind Kind, ulong Hash), RimLake> Real = new();

        /// <summary>The planet map's estimate (no river field, a sparse look at the rim).</summary>
        public readonly ConcurrentDictionary<(RimLakeKind Kind, ulong Hash), RimLake> Map = new();
    }

    private static readonly WorldDataCache<RimLakeBook> _rimLakeBooks = new(16);
    private WorldSlot<RimLakeBook>? _rimLakeSlot;
    private long _rimLakeGroundReads;

    private RimLakeBook RimLakesFor(PlanetType planet)
    {
        var key = (_worldSeed, planet.Key, _circumference, _crateredWorld, _locationSalt, _continentsEnabled, _lavaCoreVolcanoes, WorldVariant);
        if (_rimLakeSlot is { } fast && fast.Key == key)
        {
            return fast.Value;
        }

        var book = _rimLakeBooks.GetOrBuild(key, static () => new RimLakeBook());
        _rimLakeSlot = new WorldSlot<RimLakeBook>(key, book);
        return book;
    }

    /// <summary>Whether a world's lakes end at their rim: generation 63 on, and a landform that may hold one.</summary>
    private bool HasRimLakes(WonderProfile w)
        => _terrainGeneration >= WorldDescription.TownLifeGeneration
           && ((w.Calderas && w.CalderaLakes) || w.ShieldVolcanoes || w.Maars || w.GlacialTroughs);

    // ---------------- the column questions ----------------

    /// <summary>The lake whose shape holds or touches a column; the offsets are measured from its landform's centre.</summary>
    private bool TryGetRimLakeNear(PlanetType planet, WonderProfile w, int worldX, int worldZ, out RimLake lake, out bool inside)
    {
        for (int k = 0; k < RimLakeKinds; k++)
        {
            if (TryGetRimLakeNear(planet, w, (RimLakeKind)k, worldX, worldZ, out lake, out inside))
            {
                return true;
            }
        }

        lake = RimLake.None;
        inside = false;
        return false;
    }

    private bool TryGetRimLakeNear(PlanetType planet, WonderProfile w, RimLakeKind kind, int worldX, int worldZ, out RimLake lake, out bool inside)
    {
        lake = RimLake.None;
        inside = false;
        if (!TryGetRimLakeCell(w, kind, worldX, worldZ, out ulong h, out double dx, out double dz)
            || dx * dx + dz * dz > RimLakeFarthest(kind) * RimLakeFarthest(kind))
        {
            return false;
        }

        lake = ResolveRimLake(planet, w, kind, h, worldX - (int)dx, worldZ - (int)dz);
        if (lake.IsDry || !lake.Shape.Near(dx, dz))
        {
            return false;
        }

        inside = lake.Shape.Holds(dx, dz);
        return true;
    }

    /// <summary>The water (or lava) of a lake with a rim at a column whose ground is <paramref name="surfaceY"/>: its top cell and
    /// its bed. A river reach at or below the lake's level drowns in it, and so does
    /// a pool that stood in the hollow; one that still flows higher, on its own ground, keeps its column.</summary>
    private bool TryGetRimLakeColumn(PlanetType planet, WonderProfile w, int worldX, int worldZ, int surfaceY, out int top, out int bed, out bool lava)
    {
        top = bed = 0;
        lava = false;
        if (!w.RimLakes || !TryGetRimLakeNear(planet, w, worldX, worldZ, out var lake, out bool inside) || !inside)
        {
            return false;
        }

        int ground = surfaceY;
        if (t_naturalOnly == 0 && RiverFieldFor(planet).TryGet(worldX, worldZ, out var river) && !river.Underground)
        {
            if (river.WaterSurfaceY > lake.Level && surfaceY >= lake.Level)
            {
                return false;
            }

            ground = System.Math.Min(surfaceY, river.BedY);
        }

        top = lake.Level;
        bed = ground;
        lava = lake.Lava;
        return ground < top;
    }

    /// <summary>The lake in a landform's hollow at a surface column (#4672): the caldera, shield, maar or trough lake that owns
    /// it, with its top cell, its bed and whether it is lava. False everywhere before terrain generation 63 — there these
    /// lakes are answered by <see cref="TryGetWaterSurface"/> and <see cref="TryGetLavaSurface"/> alone.</summary>
    public bool TryGetRimLake(PlanetType planet, int worldX, int worldZ, out int topY, out int bedY, out bool lava)
    {
        topY = bedY = 0;
        lava = false;
        var w = WonderFor(planet);
        return w.RimLakes && TryGetRimLakeNear(planet, w, worldX, worldZ, out _, out bool inside) && inside // no height is asked away from a lake
               && TryGetRimLakeColumn(planet, w, worldX, worldZ, SurfaceHeight(planet, worldX, worldZ), out topY, out bedY, out lava);
    }

    /// <summary>Whether a lake with a rim holds or touches this column — no pond and no small body may stand there.</summary>
    private bool RimLakeClaims(PlanetType planet, WonderProfile w, int worldX, int worldZ)
        => w.RimLakes && TryGetRimLakeNear(planet, w, worldX, worldZ, out _, out _);

    /// <summary>A site grade never cuts the shore of a lake or an oasis: a column of the shape or its rim that stood at or above the
    /// water stays there.</summary>
    private int KeepRimLakeSealed(PlanetType planet, int worldX, int worldZ, int before, int after)
    {
        var w = WonderFor(planet);
        if (w.RimLakes && TryGetRimLakeNear(planet, w, worldX, worldZ, out var lake, out _) && before >= lake.Level)
        {
            after = System.Math.Max(after, lake.Level);
        }

        return HasSettledOases(w) && TryGetRimLakeNear(planet, w, RimLakeKind.Oasis, worldX, worldZ, out var pond, out _) && before >= pond.Level
            ? System.Math.Max(after, pond.Level)
            : after;
    }

    /// <summary>Whether a world's oases lie at one level, the lowest ground round the pond (generation 63 on).</summary>
    private bool HasSettledOases(WonderProfile w) => w.Oases && _terrainGeneration >= WorldDescription.TownLifeGeneration;

    /// <summary>Generation 63: whether a column holds an oasis's water - what the town planner and the pads must see (#4672).</summary>
    private bool OasisWaterAt(PlanetType planet, int worldX, int worldZ)
    {
        var w = WonderFor(planet);
        return HasSettledOases(w) && TryGetRimLakeNear(planet, w, RimLakeKind.Oasis, worldX, worldZ, out _, out bool inside) && inside
               && TryGetRawWaterColumn(planet, worldX, worldZ, out _, out _);
    }

    /// <summary>The highest cell an underground river's passage may open under a column: it stays under the ground, and three deep
    /// under a lake's bed (#4672).</summary>
    private static int UndergroundRoofLimit(int surfaceY, bool rimLake) => surfaceY - (rimLake ? 3 : 1);

    // ---------------- the small bodies ----------------

    /// <summary>The highest bank a small body or an oasis is dug into; ground higher than that over its water stays dry.</summary>
    private const int SmallBodyMaxBank = 2;

    /// <summary>
    /// Generation 63: the generation-1 body at a column that stands over nothing. A lake in a hollow comes first and keeps every
    /// small body off itself and its rim. An oasis fills to the lowest ground round its pond. The flush bodies — marsh, hot
    /// spring, playa, pools and thaw ponds, whose water used to stand level with each column's own ground — go down to the lowest
    /// of the four grounds beside them, so none ends in a step over lower land; on a ledge they are left out.
    /// </summary>
    private bool TryGetSettledWater(PlanetType planet, WonderProfile w, int worldX, int worldZ, int surfaceY, BlockId water, BlockId lava,
        out int top, out int bed, out BlockId fluid)
    {
        if (RimLakeClaims(planet, w, worldX, worldZ))
        {
            bool lake = TryGetRimLakeColumn(planet, w, worldX, worldZ, surfaceY, out top, out bed, out bool rimLava);
            fluid = !lake ? BlockId.Air : rimLava ? lava : water;
            return lake;
        }

        if (w.Oases && TryGetOasisWater(planet, w, worldX, worldZ, surfaceY, out top, out bed))
        {
            fluid = water;
            return true;
        }

        if (!TryGetClassicGen1Water(planet, w, worldX, worldZ, surfaceY, water, lava, classicLakes: false, out top, out bed, out fluid))
        {
            return false;
        }

        int depth = top - bed;
        top = LowestGroundBeside(planet, worldX, worldZ, surfaceY);
        bed = top - depth;
        return surfaceY - top <= SmallBodyMaxBank && top > ResolveSeaFluid(planet).Level;
    }

    /// <summary>The lowest of a column's own ground and the four grounds beside it.</summary>
    private int LowestGroundBeside(PlanetType planet, int worldX, int worldZ, int surfaceY)
        => System.Math.Min(System.Math.Min(GroundBeside(planet, worldX + 1, worldZ), GroundBeside(planet, worldX - 1, worldZ)),
            System.Math.Min(System.Math.Min(GroundBeside(planet, worldX, worldZ + 1), GroundBeside(planet, worldX, worldZ - 1)), surfaceY));

    /// <summary>The ground beside a small body: the surface, or a river's water where one runs there.</summary>
    private int GroundBeside(PlanetType planet, int worldX, int worldZ)
    {
        int ground = SurfaceHeight(planet, worldX, worldZ);
        return RiverFieldFor(planet).TryGet(worldX, worldZ, out var river) && !river.Underground
            ? System.Math.Min(ground, river.WaterSurfaceY) : ground;
    }

    private bool TryGetOasisWater(PlanetType planet, WonderProfile w, int worldX, int worldZ, int surfaceY, out int top, out int bed)
    {
        top = bed = 0;
        if (!TryGetRimLakeCell(w, RimLakeKind.Oasis, worldX, worldZ, out ulong h, out double dx, out double dz))
        {
            return false;
        }

        double radius = OasisRadius(h), dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist >= radius)
        {
            return false;
        }

        top = ResolveRimLake(planet, w, RimLakeKind.Oasis, h, worldX - (int)dx, worldZ - (int)dz).Level;
        double u = dist / radius;
        bed = System.Math.Min(surfaceY, top) - System.Math.Max(1, (int)System.Math.Round(3.0 * (1.0 - u * u)));
        return surfaceY - top <= SmallBodyMaxBank + 1 && top > ResolveSeaFluid(planet).Level;
    }

    // ---------------- the landforms ----------------

    /// <summary>The landform cell of a kind at a column — the very hotspot its height overlay rolls.</summary>
    private bool TryGetRimLakeCell(WonderProfile w, RimLakeKind kind, int worldX, int worldZ, out ulong h, out double dx, out double dz)
    {
        h = 0;
        dx = dz = 0.0;
        return kind switch
        {
            RimLakeKind.Caldera => w.Calderas && w.CalderaLakes
                && TryGetHotspot(w.Seed ^ 0x0CA1DE7A, CalderaCellSize, CalderaChance, CalderaMaxRadius + 30.0, worldX, worldZ, out h, out dx, out dz),
            RimLakeKind.Shield => w.ShieldVolcanoes
                && TryGetHotspot(w.Seed ^ 0x5A1E1D02, ShieldCellSize, ShieldChance, ShieldMaxRadius + 20.0, worldX, worldZ, out h, out dx, out dz),
            RimLakeKind.Maar => w.Maars
                && TryGetHotspot(w.Seed ^ 0x3AA201, MaarCellSize, MaarChance, MaarMaxRadius * 1.15 + 6.0, worldX, worldZ, out h, out dx, out dz),
            RimLakeKind.Oasis => w.Oases
                && TryGetHotspot(w.Seed ^ OasisSalt, OasisCellSize, OasisChance, OasisMaxRadius + OasisRing + 10.0, worldX, worldZ, out h, out dx, out dz),
            _ => w.GlacialTroughs
                && TryGetHotspot(w.Seed ^ 0x61AC1A1, TroughCellSize, LandformChance(w, TroughChance), TroughMaxHalfLen + TroughMaxHalfWidth + 16.0,
                    worldX, worldZ, out h, out dx, out dz),
        };
    }

    /// <summary>No lake of a kind reaches farther from its centre than this (a cheap way out for most columns).</summary>
    private static double RimLakeFarthest(RimLakeKind kind) => kind switch
    {
        RimLakeKind.Caldera => CalderaMaxRadius,
        RimLakeKind.Shield => ShieldMaxRadius * 0.3,
        RimLakeKind.Maar => MaarMaxRadius * 1.15,
        RimLakeKind.Oasis => OasisMaxRadius + 1.0,
        _ => TroughMaxHalfLen + TroughMaxHalfWidth,
    };

    /// <summary>The outlines a lake of this landform may take, the likeliest first: round the crest of the rim, a little inside it
    /// and a little outside; a tarn's upper end closer to or farther from the trough's deep end.</summary>
    private static RimLakeShape[] RimLakeShapes(RimLakeKind kind, ulong h)
    {
        double roll = ((h >> 16) & 0x3FF) / 1023.0; // the landforms' own size roll
        switch (kind)
        {
            case RimLakeKind.Caldera:
                double caldera = 200.0 + roll * (CalderaMaxRadius - 200.0);
                return new[] { new RimLakeShape(caldera * 0.86), new RimLakeShape(caldera * 0.81), new RimLakeShape(caldera * 0.91) };
            case RimLakeKind.Shield:
                double bowl = (200.0 + roll * (ShieldMaxRadius - 200.0)) * 0.22;
                return new[] { new RimLakeShape(bowl), new RimLakeShape(bowl * 0.85), new RimLakeShape(bowl * 1.15) };
            case RimLakeKind.Maar:
                double maar = 20.0 + roll * (MaarMaxRadius - 20.0);
                return new[] { new RimLakeShape(maar), new RimLakeShape(maar * 0.9), new RimLakeShape(maar * 1.06) };
            default:
                double angle = roll * System.Math.PI;
                double halfLen = 200.0 + ((h >> 26) & 0x3FF) / 1023.0 * (TroughMaxHalfLen - 200.0);
                double halfWidth = 25.0 + ((h >> 56) & 0xFF) / 255.0 * (TroughMaxHalfWidth - 25.0);
                var tarns = new RimLakeShape[4];
                for (int i = 0; i < tarns.Length; i++)
                {
                    tarns[i] = new RimLakeShape(angle, halfLen * (0.5 - i * 0.25), halfLen, halfWidth);
                }

                return tarns;
        }
    }

    /// <summary>The highest level the landform's design allows: the share of its hollow it filled before.</summary>
    private int RimLakeDesignLevel(PlanetType planet, RimLakeKind kind, ulong h, int cx, int cz, RimLakeShape shape)
    {
        switch (kind)
        {
            case RimLakeKind.Caldera:
                return RawSurfaceHeight(planet, cx, cz) - (int)System.Math.Round((20.0 + ((h >> 56) & 0xFF) / 255.0 * 20.0) * 0.4);
            case RimLakeKind.Shield:
                return NaturalSurfaceHeight(planet, cx, cz) + 3;
            case RimLakeKind.Maar:
                return RawSurfaceHeight(planet, cx, cz) - (int)System.Math.Round((8.0 + ((h >> 26) & 0x3FF) / 1023.0 * 6.0) * 0.4);
            default:
                var (dx, dz) = shape.Middle; // the land beside the tarn, not beside the trough's middle
                return RawSurfaceHeight(planet, cx + dx, cz + dz) - 2;
        }
    }

    // ---------------- the level ----------------

    private RimLake ResolveRimLake(PlanetType planet, WonderProfile w, RimLakeKind kind, ulong h, int cx, int cz)
    {
        var book = RimLakesFor(planet);
        var lakes = t_naturalOnly == 0 ? book.Real : book.Map;
        if (lakes.TryGetValue((kind, h), out var known))
        {
            return known;
        }

        var lake = t_naturalOnly == 0 ? BuildRimLake(planet, w, kind, h, cx, cz) : BuildMapRimLake(planet, w, kind, h, cx, cz);
        lakes[(kind, h)] = lake;
        return lake;
    }

    private RimLake BuildRimLake(PlanetType planet, WonderProfile w, RimLakeKind kind, ulong h, int cx, int cz)
    {
        int sea = ResolveSeaFluid(planet).Level;
        var field = RiverFieldFor(planet);
        if (kind == RimLakeKind.Oasis)
        {
            var pond = new RimLakeShape(OasisRadius(h));
            return new RimLake(pond, RimLevel(planet, field, pond, cx, cz, int.MinValue, RawSurfaceHeight(planet, cx, cz)), false);
        }

        int level = sea;
        RimLakeShape shape = default;
        foreach (var candidate in RimLakeShapes(kind, h))
        {
            if (candidate.Reach + 2 > System.Math.Min(_circumference, LatPeriod) / 2)
            {
                continue; // a world so small that the shape would meet itself
            }

            int design = RimLakeDesignLevel(planet, kind, h, cx, cz, candidate);
            int rim = RimLevel(planet, field, candidate, cx, cz, level, design);
            if (rim > level)
            {
                level = rim;
                shape = candidate;
                if (rim >= design)
                {
                    break; // full to its design: no other outline holds more
                }
            }
        }

        if (level == sea || !DeepEnough(planet, field, shape, cx, cz, level) || RimLakeBlocked(planet, w, kind, shape, cx, cz, level, field))
        {
            return RimLake.None;
        }

        return new RimLake(shape, level, RimLakeIsLava(planet, kind));
    }

    /// <summary>The planet map's estimate of a lake (#2758: a map pixel spans dozens of blocks and must never build a river
    /// field): the first outline, a sparse look at its rim on the natural ground.</summary>
    private RimLake BuildMapRimLake(PlanetType planet, WonderProfile w, RimLakeKind kind, ulong h, int cx, int cz)
    {
        var shape = RimLakeShapes(kind, h)[0];
        if (shape.Reach + 2 > System.Math.Min(_circumference, LatPeriod) / 2)
        {
            return RimLake.None;
        }

        int level = RimLakeDesignLevel(planet, kind, h, cx, cz, shape), reach = shape.Reach, sea = ResolveSeaFluid(planet).Level;
        for (int dx = -reach; dx <= reach; dx++)
            for (int dz = -reach; dz <= reach; dz++)
            {
                if ((dx + dz * 3) % 8 == 0 && shape.Near(dx, dz) && !shape.Holds(dx, dz))
                {
                    level = System.Math.Min(level, NaturalSurfaceHeight(planet, cx + dx, cz + dz));
                }
            }

        return level <= sea || level - NaturalSurfaceHeight(planet, cx + shape.Middle.Dx, cz + shape.Middle.Dz) < RimLakeMinDepth
            ? RimLake.None
            : new RimLake(shape, level, RimLakeIsLava(planet, kind));
    }

    private bool RimLakeIsLava(PlanetType planet, RimLakeKind kind)
        => _content.GetBlock("lava") is not null
           && (kind == RimLakeKind.Shield || (kind == RimLakeKind.Caldera && planet.HasTag(TerrainTag.Volcanic) && WaterAbundanceOf(planet) < 0.3));

    /// <summary>The lowest ground among the columns that touch the shape from outside, at most <paramref name="design"/>. Gives up
    /// (and answers <paramref name="atLeast"/>) as soon as it can no longer beat <paramref name="atLeast"/>.</summary>
    private int RimLevel(PlanetType planet, RiverField field, RimLakeShape shape, int cx, int cz, int atLeast, int design)
    {
        int level = design, reach = shape.Reach;
        for (int dx = -reach; dx <= reach && level > atLeast; dx++)
            for (int dz = -reach; dz <= reach && level > atLeast; dz++)
            {
                if (shape.Near(dx, dz) && !shape.Holds(dx, dz))
                {
                    level = System.Math.Min(level, RimGround(planet, field, cx + dx, cz + dz));
                }
            }

        return System.Math.Max(level, atLeast);
    }

    /// <summary>The ground that would hold a lake at a column: the surface before the site grades — a river's water where one runs
    /// (the lake would flow off on it), the bottom of the shaft where one vanishes underground.</summary>
    private int RimGround(PlanetType planet, RiverField field, int worldX, int worldZ)
    {
        System.Threading.Interlocked.Increment(ref _rimLakeGroundReads);
        int ground = ValleyHeight(planet, field, worldX, worldZ, NaturalSurfaceHeight(planet, worldX, worldZ));
        if (!field.TryGet(worldX, worldZ, out var river))
        {
            return ground;
        }

        return !river.Underground ? System.Math.Min(ground, river.WaterSurfaceY) : river.Mouth ? System.Math.Min(ground, river.BedY) : ground;
    }

    private bool DeepEnough(PlanetType planet, RiverField field, RimLakeShape shape, int cx, int cz, int level)
    {
        int step = shape.SampleStep(16), reach = shape.Reach / step * step;
        for (int dx = -reach; dx <= reach; dx += step)
            for (int dz = -reach; dz <= reach; dz += step)
            {
                if (shape.Holds(dx, dz) && level - RimGround(planet, field, cx + dx, cz + dz) >= RimLakeMinDepth)
                {
                    return true;
                }
            }

        return false;
    }

    /// <summary>Whether something else opens or fills the hollow: a volcano's crater, a daylight hall, a swallow hole of an
    /// underground river, a river's own lake that stands higher, or a lake of a kind that comes first. Then this one is left out.</summary>
    private bool RimLakeBlocked(PlanetType planet, WonderProfile w, RimLakeKind kind, RimLakeShape shape, int cx, int cz, int level, RiverField field)
    {
        int reach = shape.Reach;
        if (w.Volcanoes)
        {
            foreach (var (cone, dx, dz) in VolcanoConesFrom(planet, cx, cz)) // never the craters' rim heights: they are graded ground
            {
                double touch = reach + cone.CraterR;
                if ((double)dx * dx + (double)dz * dz <= touch * touch)
                {
                    return true;
                }
            }
        }

        int step = shape.SampleStep(8);
        for (int dx = -reach; dx <= reach; dx++)
            for (int dz = -reach; dz <= reach; dz++)
            {
                if (!shape.Near(dx, dz))
                {
                    continue;
                }

                int x = cx + dx, z = cz + dz;
                bool rim = !shape.Holds(dx, dz);
                if (rim && field.TryGetPooled(x, z, out _) && field.TryGet(x, z, out var pool) && pool.WaterSurfaceY > level)
                {
                    return true; // a river's own lake reaches over the rim and stands higher
                }

                if ((w.UndergroundRivers && field.TryGet(x, z, out var river) && river.Underground && river.Mouth)
                    || ((rim || (dx % step == 0 && dz % step == 0)) && (DaylightHallNear(planet, w, x, z) || EarlierRimLakeNear(planet, w, kind, x, z))))
                {
                    return true;
                }
            }

        return false;
    }

    private bool DaylightHallNear(PlanetType planet, WonderProfile w, int worldX, int worldZ)
        => w.DaylightHalls && TryGetDaylightHall(planet, w, worldX, worldZ, out var hall, out double dx, out double dz)
           && (dx / hall.Rx) * (dx / hall.Rx) + (dz / hall.Rz) * (dz / hall.Rz) <= 1.0;

    private bool EarlierRimLakeNear(PlanetType planet, WonderProfile w, RimLakeKind kind, int worldX, int worldZ)
    {
        for (int k = 0; k < (int)kind; k++)
        {
            if (TryGetRimLakeNear(planet, w, (RimLakeKind)k, worldX, worldZ, out _, out _))
            {
                return true;
            }
        }

        return false;
    }

    // ---------------- test seams ----------------

    /// <summary>Gives this generator a book of its own for the current world mode (tests): it resolves every lake itself, as a
    /// freshly started server does, whatever other generators of the process have found.</summary>
    internal void ForgetRimLakesForTest(PlanetType planet)
    {
        RimLakesFor(planet);
        _rimLakeSlot = new WorldSlot<RimLakeBook>(_rimLakeSlot!.Key, new RimLakeBook());
    }

    /// <summary>The lakes with a rim of a world (tests), and its oases if asked: kind, centre, reach, level — dry landforms with
    /// level <see cref="int.MinValue"/>. Empty before generation 63.</summary>
    internal List<(string Kind, int X, int Z, int Reach, int Level, bool Lava)> RimLakesForTest(PlanetType planet, bool oases = false)
    {
        var list = new List<(string, int, int, int, int, bool)>();
        var w = WonderFor(planet);
        var seen = new HashSet<(RimLakeKind, ulong)>();
        int half = LatPeriod / 2;
        int kinds = !oases ? RimLakeKinds : RimLakeKinds + 1;
        for (int x = 0; _terrainGeneration >= WorldDescription.TownLifeGeneration && x < _circumference; x += 100)
            for (int z = -half; z < half; z += 100)
                for (int k = 0; k < kinds; k++)
                {
                    var kind = (RimLakeKind)k;
                    if (!TryGetRimLakeCell(w, kind, x, z, out ulong h, out double dx, out double dz) || !seen.Add((kind, h)))
                    {
                        continue;
                    }

                    int cx = WorldConstants.WrapX(x - (int)dx, _circumference), cz = WorldConstants.WrapZ(z - (int)dz, _circumference);
                    var lake = ResolveRimLake(planet, w, kind, h, cx, cz);
                    list.Add((kind.ToString(), cx, cz, lake.IsDry ? 0 : lake.Shape.Reach, lake.Level, lake.Lava));
                }

        return list;
    }

    /// <summary>How many rim columns this generator has read to find lake levels (tests: once per lake, then never again).</summary>
    internal long RimLakeGroundReadsForTest => System.Threading.Interlocked.Read(ref _rimLakeGroundReads);
}
