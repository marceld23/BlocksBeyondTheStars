// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Terrain generation 62 — the eye-catchers, partial of <see cref="WorldGenerator"/>: things worth walking to. A grid of cells
/// about 156 blocks wide holds at most one each: a lone great tree, a tor on a hill or a crystal group
/// (<see cref="EyeCatcherShapes"/>), at the place of a dozen looked at that is seen from farthest away.
/// <para>
/// A cell is worked out once, from the seed and the ground alone, then remembered. Everything it raises stays well inside it, so a
/// chunk asks its own cells and no neighbour. The place comes from the ground before a reserved site was graded: a site that is
/// reserved later empties a cell. Only where its grade opens or closes a hollow or a pond right under a place can the cell choose
/// another one. A lone great tree is an ordinary giant tree with a place of its
/// own (<see cref="LoneTreeAt"/>), so the trunk's site test, the streaming's top and the far view know it without a second rule.
/// </para>
/// </summary>
public sealed partial class WorldGenerator
{
    private const double EyeCellSize = 156.0;

    /// <summary>How far a place keeps from its cell's edges: a giant crown, and room between two neighbours.</summary>
    private const int EyeMargin = 26;

    private const int EyeLooksX = 4, EyeLooksZ = 3, EyeTries = 12;
    private const long EyeSalt = 0x62_E7EC01;

    /// <summary>The forest mask over which the woods begin (<see cref="StampTrees"/>' fringe): nothing stands out there.</summary>
    private const double EyeWoods = 0.52;

    /// <summary>Half the footprint that must be free: the widest foot of a tor, a trunk.</summary>
    private const int EyeFoot = 3;

    /// <summary>What a place is compared with: columns near by, in the middle distance and far out.</summary>
    private static readonly (int X, int Z)[] EyeRing =
    {
        (12, 0), (0, 12), (-12, 0), (0, -12),
        (20, 20), (-20, 20), (-20, -20), (20, -20),
        (44, 0), (0, 44), (-44, 0), (0, -44),
    };

    private const int EyeRingNear = 4, EyeRingMiddle = 8;

    /// <summary>A place lower than its surroundings by more than this, or with more than a quarter of the land round it standing over
    /// it, is a hollow: nobody would see the thing from afar.</summary>
    private const double EyeHollow = -0.5;

    private readonly EyeMemo _eyeCatchers = new();

    private enum EyeKind : byte
    {
        None,
        Tree,
        Tor,
        Crystals,
    }

    /// <summary>One cell and what it holds; immutable once it is in the memo.</summary>
    private sealed class EyeCell
    {
        public PlanetType Planet = null!;
        public int X0, X1, Z0, Z1; // its columns, canonical, the upper ends excluded
        public EyeKind Kind;
        public int X, Z, Low, High;
        public BlockId Block;
        public (sbyte X, sbyte Z, int Y)[] Cells = System.Array.Empty<(sbyte, sbyte, int)>();
        public GiantTreeSite Tree;

        public bool Holds(PlanetType planet, int cx, int cz)
            => cx >= X0 && cx < X1 && cz >= Z0 && cz < Z1 && ReferenceEquals(planet, Planet);
    }

    /// <summary>What one world's eye-catchers need (immutable once built).</summary>
    private sealed class EyePlan
    {
        public PlanetType Planet = null!;
        public long Seed;
        public bool Active, Trees, Geysers, Fifi;
        public int Nx, Nz, Lat, Sea;
        public double Cw, Ch, Chance, TreeBound, CrystalShare;
        public BlockId Rock, Crystal;
        public GiantTreeSiteInputs TreeSites = null!;
        public WonderProfile Wonder = null!;
    }

    /// <summary>The cells worked out so far, the last world's plan and the last cell asked for. The last cell answers nearly every
    /// column of a chunk without a lock. Locked like the growth hearts' memo: the client's minimap bakes on its own thread.</summary>
    private sealed class EyeMemo
    {
        private const int Cap = 4096;
        private readonly object _gate = new();
        private readonly Dictionary<(string Planet, int A, int B), EyeCell> _cells = new();
        private EyePlan? _plan;
        private EyeCell? _last;

        public EyePlan? Plan
        {
            get => System.Threading.Volatile.Read(ref _plan);
            set => System.Threading.Volatile.Write(ref _plan, value);
        }

        public EyeCell? Last
        {
            get => System.Threading.Volatile.Read(ref _last);
            set => System.Threading.Volatile.Write(ref _last, value);
        }

        public bool TryGet(string planet, int a, int b, out EyeCell? cell)
        {
            lock (_gate)
            {
                return _cells.TryGetValue((planet, a, b), out cell);
            }
        }

        public void Set(string planet, int a, int b, EyeCell cell)
        {
            lock (_gate)
            {
                if (_cells.Count >= Cap)
                {
                    _cells.Clear(); // a pure function of the world: forgetting one only costs its look-ups again
                }

                _cells[(planet, a, b)] = cell;
            }
        }

        public void Clear()
        {
            Plan = null;
            Last = null;
            lock (_gate)
            {
                _cells.Clear();
            }
        }
    }

    // ------------------------------------------------------------------ which worlds

    /// <summary>Whether a world raises eye-catchers: solid, unnamed country of generation 62. A type with a look of its own keeps it:
    /// authored and mapped worlds, city worlds, a structure whitelist, the scrap and the gaming planet; asteroids and the solar
    /// system are not selectable.</summary>
    private bool EyeCatchersOn(PlanetType p)
        => _terrainGeneration >= WorldDescription.GrowthFormsGeneration && p.Selectable && !p.Void && !p.IsGasWorld && !p.HasTerrainMap
           && !p.RestrictStructures && !p.OncePerGalaxy && string.IsNullOrEmpty(p.CityWorld) && string.IsNullOrEmpty(p.FixedName)
           && !p.HasTag(TerrainTag.Scrap) && !p.HasTag(TerrainTag.Gaming);

    /// <summary>The share of cells that raise one, by landscape character: a wide view asks for something to look at, mountains and
    /// gorges catch the eye themselves.</summary>
    private static double EyeChanceFor(LandscapeKind kind) => kind switch
    {
        LandscapeKind.WidePlain => 0.95,
        LandscapeKind.GentleCountry => 0.9,
        LandscapeKind.LoneMountains => 0.85,
        LandscapeKind.BroadRegions => 0.8,
        LandscapeKind.ColourfulMix => 0.75,
        LandscapeKind.TornCountry => 0.6,
        LandscapeKind.GreatMountains => 0.5,
        _ => 0.7,
    };

    private EyePlan EyePlanFor(PlanetType planet)
    {
        var plan = _eyeCatchers.Plan;
        if (plan is null || !ReferenceEquals(plan.Planet, planet))
        {
            plan = EyeCatchersOn(planet) ? BuildEyePlan(planet) : new EyePlan { Planet = planet };
            _eyeCatchers.Plan = plan;
        }

        return plan;
    }

    private EyePlan BuildEyePlan(PlanetType planet)
    {
        long seed = PlanetSeed(planet);
        int lat = LatPeriod;
        int nx = System.Math.Max(1, (int)System.Math.Round(_circumference / EyeCellSize));
        int nz = System.Math.Max(1, (int)System.Math.Round(lat / EyeCellSize));
        var biomes = ResolveBiomes(planet);
        bool flora = planet.FloraDensity > 0, vents = _content.GetBlock("geyser_vent") is not null;
        // How far the world option for plant life is turned stays out: the client's far view only hears whether it is off
        // (FarTerrainWorldInfo.NoPlants) and must find the same places. So a tree may still root in a foot on a world whose option is
        // turned up, and on no other.
        double density = TreeDensityFor(planet, flora, FloraMulMost), treeMul = 0.0;
        foreach (var b in biomes)
        {
            treeMul = System.Math.Max(treeMul, b.TreeMul * b.Theme.TreeMulFor(_terrainGeneration));
        }

        var rock = ResolveBlock(planet.DeepBlock);
        var crystal = CrystalPropsFor(planet) ? _content.GetBlock("crystal")?.NumericId ?? BlockId.Air : BlockId.Air;
        return new EyePlan
        {
            Planet = planet,
            Seed = seed,
            Lat = lat,
            Nx = nx,
            Nz = nz,
            Cw = _circumference / (double)nx,
            Ch = lat / (double)nz,
            Active = !rock.IsAir && _circumference / (double)nx > (2 * EyeMargin) + 8 && lat / (double)nz > (2 * EyeMargin) + 8,
            Chance = EyeChanceFor(LandscapeOf(planet)),
            Sea = SeaLevel(planet),
            Rock = rock,
            Crystal = crystal,
            CrystalShare = planet.HasTag(TerrainTag.Crystal) ? 0.5 : 0.2,
            // The giant trees' own gate; an airless moon of a living type grows none that stand out.
            Trees = PlantsOn && density > 0.0 && !_crateredWorld && !planet.IsAirless && _content.GetBlock("wood_log") is not null
                && _content.GetBlock("tree_leaves") is not null && _content.GetBlock(GiantLogKey) is not null && _content.GetBlock(GiantLeavesKey) is not null,
            TreeBound = density * treeMul,
            Geysers = vents && (GeyserWaterFor(planet) > GeyserWetThreshold || GeyserVolcanicFor(planet, HasVolcanoes(planet))),
            Fifi = flora,
            TreeSites = GiantTreeSiteInputsFor(planet, seed, biomes, SeaLevel(planet)),
            Wonder = WonderFor(planet),
        };
    }

    // ------------------------------------------------------------------ the cell of a column

    /// <summary>The cell a canonical column lies in, worked out on the first question.</summary>
    private EyeCell EyeCellAt(EyePlan plan, int cx, int cz)
    {
        if (_eyeCatchers.Last is { } last && last.Holds(plan.Planet, cx, cz))
        {
            return last;
        }

        int a = System.Math.Min(plan.Nx - 1, (int)(cx / plan.Cw)), b = System.Math.Min(plan.Nz - 1, (int)((cz + (plan.Lat / 2)) / plan.Ch));
        if (!_eyeCatchers.TryGet(plan.Planet.Key, a, b, out var cell))
        {
            cell = BuildEyeCell(plan, a, b);
            _eyeCatchers.Set(plan.Planet.Key, a, b, cell);
        }

        _eyeCatchers.Last = cell;
        return cell!;
    }

    /// <summary>Whether a lone great tree of generation 62 roots at a canonical column. Asked for every column the giant trees'
    /// pass scans, so nearly all of them end at the last cell's bounds.</summary>
    private bool LoneTreeAt(PlanetType planet, int cx, int cz)
    {
        if (_terrainGeneration < WorldDescription.GrowthFormsGeneration)
        {
            return false;
        }

        if (_eyeCatchers.Last is not { } cell || !cell.Holds(planet, cx, cz))
        {
            var plan = EyePlanFor(planet);
            if (!plan.Active)
            {
                return false;
            }

            cell = EyeCellAt(plan, cx, cz);
        }

        return cell.Kind == EyeKind.Tree && cell.X == cx && cell.Z == cz;
    }

    // ------------------------------------------------------------------ the place

    /// <summary>One place looked at.</summary>
    private struct EyeSpot
    {
        public int X, Z, Y;
        public double Rise, Score;
    }

    private EyeCell BuildEyeCell(EyePlan plan, int a, int b)
    {
        int half = plan.Lat / 2;
        var cell = new EyeCell
        {
            Planet = plan.Planet,
            X0 = (int)System.Math.Ceiling(a * plan.Cw),
            X1 = a == plan.Nx - 1 ? _circumference : (int)System.Math.Ceiling((a + 1) * plan.Cw),
            Z0 = (int)System.Math.Ceiling(b * plan.Ch) - half,
            Z1 = b == plan.Nz - 1 ? plan.Lat - half : (int)System.Math.Ceiling((b + 1) * plan.Ch) - half,
        };
        ulong hash = Noise.Hash(plan.Seed + EyeSalt, a, 0, b);
        if (EyeCatcherShapes.Unit(hash, 60) >= plan.Chance)
        {
            return cell;
        }

        System.Span<EyeSpot> spots = stackalloc EyeSpot[EyeLooksX * EyeLooksZ];
        for (int i = 0; i < spots.Length; i++)
        {
            spots[i] = LookAtEyeSpot(plan, hash, a, b, i);
        }

        for (int t = 0; t < EyeTries; t++)
        {
            int best = 0;
            for (int i = 1; i < spots.Length; i++)
            {
                best = spots[i].Score > spots[best].Score ? i : best;
            }

            var spot = spots[best];
            if (spot.Score <= 0.0)
            {
                break;
            }

            spots[best].Score = 0.0;
            if (EyeGroundHolds(plan, spot))
            {
                if (!EyeGroundTaken(plan, spot))
                {
                    RaiseEyeCatcher(plan, cell, spot, hash);
                }

                break; // a taken place leaves the cell empty: moving on would make the choice depend on what was built when
            }
        }

        return cell;
    }

    /// <summary>One of the cell's dozen places, spread evenly and jittered, and how well a thing would be seen there: raised over
    /// its surroundings, with the land lower all round, on open ground beside a stand. 0 in the sea, in the woods and in a hollow.</summary>
    private EyeSpot LookAtEyeSpot(EyePlan plan, ulong hash, int a, int b, int i)
    {
        double u = ((i % EyeLooksX) + EyeCatcherShapes.Unit(hash, 100 + i)) / EyeLooksX;
        double v = ((i / EyeLooksX) + EyeCatcherShapes.Unit(hash, 200 + i)) / EyeLooksZ;
        var spot = new EyeSpot
        {
            X = (int)((a * plan.Cw) + EyeMargin + (u * (plan.Cw - (2 * EyeMargin)))),
            Z = (int)((b * plan.Ch) + EyeMargin + (v * (plan.Ch - (2 * EyeMargin)))) - (plan.Lat / 2),
        };
        if (plan.Trees && ForestMaskAt(plan.Planet, plan.Seed, spot.X, spot.Z) > EyeWoods)
        {
            return spot;
        }

        spot.Y = EyeGround(plan, spot.X, spot.Z);
        if (spot.Y + 1 <= plan.Sea)
        {
            return spot;
        }

        int around = 0, seen = 0;
        for (int r = 0; r < EyeRing.Length; r++)
        {
            int h = System.Math.Max(plan.Sea, EyeGround(plan, spot.X + EyeRing[r].X, spot.Z + EyeRing[r].Z));
            around += r < EyeRingMiddle ? h : 0;
            seen += h <= spot.Y + 2 ? 1 : 0;
        }

        double beside = 0.0;
        for (int r = 0; r < EyeRingNear; r++)
        {
            beside = System.Math.Max(beside, LandStandAt(plan.Seed, spot.X + EyeRing[r].X, spot.Z + EyeRing[r].Z));
        }

        double open = 1.0 - LandStandAt(plan.Seed, spot.X, spot.Z);
        spot.Rise = spot.Y - (around / (double)EyeRingMiddle);
        if (spot.Rise < EyeHollow || seen * 4 < EyeRing.Length * 3)
        {
            return spot;
        }

        spot.Score = 2.0 + System.Math.Max(-1.0, System.Math.Min(1.0, spot.Rise / 6.0)) + (seen / (double)EyeRing.Length)
            + (0.5 * open) + (0.35 * open * beside) + (0.15 * EyeCatcherShapes.Unit(hash, 300 + i));
        return spot;
    }

    /// <summary>The ground of a column before any reserved site was graded into it.</summary>
    private int EyeGround(EyePlan plan, int x, int z)
    {
        x = WorldConstants.WrapX(x, _circumference);
        z = Wz(z);
        return _sites.Length == 0 || !StagesApply(plan.Planet) ? SurfaceHeight(plan.Planet, x, z)
            : ValleyHeight(plan.Planet, RiverFieldFor(plan.Planet), x, z, NaturalSurfaceHeight(plan.Planet, x, z));
    }

    /// <summary>Whether the land itself carries an eye-catcher here: gentle and dry, no tar, no lava, no sand sea, no vent, no cave
    /// mouth, nothing hollow under it or hanging over it, no tree whose trunk would cut into it (the giant plants keep away by
    /// themselves, <see cref="EyeCatcherClaims"/>). The rolls come first: they cost a hash, the water and the tunnels a search.</summary>
    private bool EyeGroundHolds(EyePlan plan, in EyeSpot s)
    {
        for (int i = 0; i < 9; i++)
        {
            if (System.Math.Abs(EyeGround(plan, s.X + (((i / 3) - 1) * EyeFoot), s.Z + (((i % 3) - 1) * EyeFoot)) - s.Y) > 3)
            {
                return false;
            }
        }

        const int side = (2 * EyeFoot) + 1;
        for (int i = 0; i < side * side; i++)
        {
            int x = s.X + (i / side) - EyeFoot, z = s.Z + (i % side) - EyeFoot;
            if (EyePlantRolls(plan, x, z) || (plan.Geysers && GeyserRollsAt(plan.Seed, x, z)))
            {
                return false;
            }
        }

        for (int i = 0; i < 9; i++)
        {
            if (!EyeColumnDry(plan, s.X + (((i / 3) - 1) * EyeFoot), s.Z + (((i % 3) - 1) * EyeFoot)))
            {
                return false;
            }
        }

        for (int i = 0; i < side * side; i++)
        {
            int x = s.X + (i / side) - EyeFoot, z = s.Z + (i % side) - EyeFoot;
            if ((plan.Wonder.Blowholes && BlowholeAt(plan.Planet, plan.Wonder, x, z)) || TunnelOpensGround(plan.Planet, x, z, EyeGround(plan, x, z)))
            {
                return false;
            }
        }

        return RuneShrineOpenGround(plan.Planet, s.X, s.Z);
    }

    /// <summary>Whether a column lies dry. The ponds are asked by their mask alone: a pond the full rule leaves dry is a hollow, no
    /// place for an eye-catcher, and the full rule searches the whole pond.</summary>
    private bool EyeColumnDry(EyePlan plan, int x, int z)
    {
        var planet = plan.Planet;
        int y = EyeGround(plan, x, z);
        return y + 1 > plan.Sea && !IsSandSeaAt(planet, x, z) && !OilSeepNear(planet, x, z) && !MapPondAt(planet, x, z, y)
            && !IsSurfaceLava(planet, x, z) && SurfaceRiverDepth(planet, x, z) == 0 && SurfaceGen1WaterDepth(planet, x, z) == 0;
    }

    /// <summary>Whether an ordinary tree or a Fifi plant may root at a column: their own rolls, the ground not asked. The shore of a
    /// pond is not looked for (its factor counts everywhere), because a reserved site may move the water.</summary>
    private bool EyePlantRolls(EyePlan plan, int x, int z)
    {
        int cx = WorldConstants.WrapX(x, _circumference), cz = Wz(z);
        double roll = plan.TreeBound > 0.0 ? Noise.Value01(plan.Seed + 5150, cx, 11, cz) : 1.0;
        return (roll < plan.TreeBound * WoodTreeFactor && roll < plan.TreeBound * System.Math.Max(OpenShoreFactor,
                TreeFactorAt(plan.Planet, plan.Seed, x, z, ForestMaskAt(plan.Planet, plan.Seed, x, z), needed: double.MaxValue)))
            || (plan.Wonder.Oases && roll < OasisPalmDensity && OasisPalmFringeAt(plan.Planet, x, z))
            || (plan.Fifi && FifiPlantRules.IsGroveMember(plan.Seed, cx, cz, _circumference));
    }

    /// <summary>Whether a column lies within <paramref name="margin"/> blocks of an eye-catcher's middle, on either axis: the giant
    /// mushrooms and the giant plants, which are written before it, do not root there. The cell's own eye-catcher is the only one so
    /// near (<see cref="EyeMargin"/>). Nothing on an older world.</summary>
    private bool EyeCatcherClaims(PlanetType planet, int worldX, int worldZ, int margin)
    {
        if (_terrainGeneration < WorldDescription.GrowthFormsGeneration || EyePlanFor(planet) is not { Active: true } plan)
        {
            return false;
        }

        int cx = WorldConstants.WrapX(worldX, _circumference), cz = Wz(worldZ);
        var cell = EyeCellAt(plan, cx, cz);
        return cell.Kind != EyeKind.None && System.Math.Abs(cx - cell.X) <= margin && System.Math.Abs(cz - cell.Z) <= margin;
    }

    /// <summary>Whether something built has the place: a rune shrine, a reserved site or its graded rim, a landing pad.</summary>
    private bool EyeGroundTaken(EyePlan plan, in EyeSpot s)
    {
        if (RuneShrineClaims(plan.Planet, s.X, s.Z, GiantTreeMargin))
        {
            return true;
        }

        for (int i = 0; _sites.Length != 0 && i < 9; i++)
        {
            int x = s.X + (((i / 3) - 1) * EyeFoot), z = s.Z + (((i % 3) - 1) * EyeFoot);
            if (SurfaceHeight(plan.Planet, x, z) != EyeGround(plan, x, z))
            {
                return true;
            }
        }

        foreach (var p in _landingPads)
        {
            double dx = WorldConstants.WrapDeltaX(s.X - p.CenterX, _circumference), dz = WorldConstants.WrapDeltaZ(s.Z - p.CenterZ, _circumference);
            double keep = System.Math.Max(p.Radius, p.IsletRadius) + IsletRimWobble + GiantTreeMargin + 4.0;
            if ((dx * dx) + (dz * dz) < keep * keep)
            {
                return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ what stands there

    /// <summary>Puts the motif on a place: a tree rather on gentle open ground, a rock rather on a hill, crystals only where loose
    /// ones lie about anyway. A tree the ground refuses leaves its place to the other two.</summary>
    private void RaiseEyeCatcher(EyePlan plan, EyeCell cell, in EyeSpot s, ulong hash)
    {
        (cell.X, cell.Z) = (s.X, s.Z);
        if (plan.Trees && EyeCatcherShapes.Unit(hash, 61) < (s.Rise >= 3.0 ? 0.45 : 0.7)
            && TryGiantTreeSite(plan.TreeSites, s.X, s.Z, s.Y, out var tree))
        {
            cell.Kind = EyeKind.Tree;
            cell.Tree = tree;
            return;
        }

        bool crystals = !plan.Crystal.IsAir && EyeCatcherShapes.Unit(hash, 62) < plan.CrystalShare;
        cell.Kind = crystals ? EyeKind.Crystals : EyeKind.Tor;
        cell.Block = crystals ? plan.Crystal : plan.Rock;
        var cells = new List<(sbyte, sbyte, int)>(160);
        foreach (var (x, y, z) in crystals ? EyeCatcherShapes.CrystalGroup(hash) : EyeCatcherShapes.Tor(hash))
        {
            int ground = EyeGround(plan, s.X + x, s.Z + z);
            for (int fill = y == 1 ? ground + 1 : s.Y + y; fill <= s.Y + y; fill++) // the foot goes down to its own ground
            {
                if (fill > ground)
                {
                    cells.Add(((sbyte)x, (sbyte)z, fill));
                }
            }
        }

        foreach (var (x, z) in crystals ? new List<(int, int)>() : EyeCatcherShapes.Fallen(hash))
        {
            int ground = EyeGround(plan, s.X + x, s.Z + z);
            if (System.Math.Abs(ground - s.Y) <= 4 && EyeColumnDry(plan, s.X + x, s.Z + z)
                && !(plan.Geysers && GeyserRollsAt(plan.Seed, s.X + x, s.Z + z)) && !TunnelOpensGround(plan.Planet, s.X + x, s.Z + z, ground))
            {
                cells.Add(((sbyte)x, (sbyte)z, ground + 1));
            }
        }

        cell.Low = cell.High = s.Y;
        foreach (var (_, _, y) in cells)
        {
            (cell.Low, cell.High) = (System.Math.Min(cell.Low, y), System.Math.Max(cell.High, y));
        }

        cell.Cells = cells.ToArray();
    }

    /// <summary>Writes the tor or the crystals that reach into this chunk, into air and small wild plants only. The great trees are
    /// written by their own pass (<see cref="StampGiantTrees"/>).</summary>
    private void StampEyeCatchers(ChunkData chunk, FillContext k)
    {
        if (_terrainGeneration < WorldDescription.GrowthFormsGeneration)
        {
            return;
        }

        var plan = EyePlanFor(k.Planet);
        for (int i = 0; plan.Active && i < 4; i++) // a chunk is far smaller than a cell: its corners name every cell it lies in
        {
            var cell = EyeCellAt(plan, WorldConstants.WrapX(k.Origin.X + ((i & 1) * (WorldConstants.ChunkSize - 1)), _circumference),
                Wz(k.Origin.Z + ((i >> 1) * (WorldConstants.ChunkSize - 1))));
            if (cell.Cells.Length != 0 && cell.Low < k.Origin.Y + WorldConstants.ChunkSize && cell.High >= k.Origin.Y)
            {
                WriteEyeCatcher(chunk, k.Origin, cell);
            }
        }
    }

    private void WriteEyeCatcher(ChunkData chunk, Vector3i origin, EyeCell cell)
    {
        const int cs = WorldConstants.ChunkSize;
        int x0 = WorldConstants.WrapDeltaX(cell.X - origin.X, _circumference), z0 = WorldConstants.WrapDeltaZ(cell.Z - origin.Z, _circumference);
        if (x0 < -EyeCatcherShapes.Reach || x0 >= cs + EyeCatcherShapes.Reach || z0 < -EyeCatcherShapes.Reach || z0 >= cs + EyeCatcherShapes.Reach)
        {
            return;
        }

        foreach (var (dx, dz, y) in cell.Cells)
        {
            int lx = x0 + dx, ly = y - origin.Y, lz = z0 + dz;
            if (lx < 0 || lx >= cs || ly < 0 || ly >= cs || lz < 0 || lz >= cs)
            {
                continue;
            }

            var there = chunk.Get(lx, ly, lz);
            if (there.IsAir || IsWildSmallPlant(there))
            {
                chunk.Set(lx, ly, lz, cell.Block);
            }
        }
    }

    // ------------------------------------------------------------------ for the far view and the tests

    /// <summary>
    /// The lone great trees that root in a <paramref name="size"/>-wide square of columns, in the square's own frame (their
    /// coordinates do not wrap at a seam). What the far view draws them from; an older world has none.
    /// </summary>
    public void LoneGreatTreesIn(PlanetType planet, int x0, int z0, int size, List<LoneGreatTree> into)
    {
        foreach (var cell in EyeCellsIn(planet, x0, z0, size))
        {
            int x = x0 + WorldConstants.WrapX(cell.X - x0, _circumference), z = z0 + EyeWrap(cell.Z - z0, LatPeriod);
            if (cell.Kind == EyeKind.Tree && x < x0 + size && z < z0 + size)
            {
                into.Add(new LoneGreatTree(x, z, cell.Tree.BaseY, FormOf(cell.Tree.Shape), GiantTreeSizeOf(cell.Tree.Shape, cell.Tree.SizeF)));
            }
        }
    }

    /// <summary>Every eye-catcher in a square (tests, measuring): what, where, its cells — a great tree lists none, its own pass
    /// writes it.</summary>
    internal List<(string Kind, int X, int Z, int Cells)> EyeCatchersIn(PlanetType planet, int x0, int z0, int size)
    {
        var found = new List<(string, int, int, int)>();
        foreach (var cell in EyeCellsIn(planet, x0, z0, size))
        {
            int x = x0 + WorldConstants.WrapX(cell.X - x0, _circumference), z = z0 + EyeWrap(cell.Z - z0, LatPeriod);
            if (cell.Kind != EyeKind.None && x < x0 + size && z < z0 + size)
            {
                found.Add((cell.Kind.ToString(), x, z, cell.Cells.Length));
            }
        }

        return found;
    }

    private static int EyeWrap(int v, int period) => ((v % period) + period) % period;

    private List<EyeCell> EyeCellsIn(PlanetType planet, int x0, int z0, int size)
    {
        var cells = new List<EyeCell>();
        var plan = EyePlanFor(planet);
        if (!plan.Active)
        {
            return cells;
        }

        int step = (int)System.Math.Min(plan.Cw, plan.Ch) / 2;
        for (int x = 0; x < size + step; x += step)
        {
            for (int z = 0; z < size + step; z += step)
            {
                var cell = EyeCellAt(plan, WorldConstants.WrapX(x0 + System.Math.Min(x, size - 1), _circumference), Wz(z0 + System.Math.Min(z, size - 1)));
                if (!cells.Contains(cell))
                {
                    cells.Add(cell);
                }
            }
        }

        return cells;
    }
}
