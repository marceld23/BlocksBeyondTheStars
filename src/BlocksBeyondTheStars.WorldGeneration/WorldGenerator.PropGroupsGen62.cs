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
/// Terrain generation 62 — the set dressing and the giant flora in stands, partial of <see cref="WorldGenerator"/>. The natural rows
/// of the two tables (<see cref="PropKinds"/>, <see cref="GiantFloraKinds"/>) follow the stands of WorldGenerator.LandGroupsGen62.cs,
/// each rolled place leans on the best spot within a few blocks (<see cref="PropStand"/>), and in the thick of a stand a boulder is
/// one large stone with small ones round it, a crystal shard a few shards leaning together, and a dead tree, a log, a termite mound or
/// a giant plant has two or three of its kind round it. Finds and made things keep their even scatter. Nothing here runs below
/// <see cref="WorldDescription.GrowthFormsGeneration"/>.
/// <para>
/// A place is worked out from the seed and the world position alone, so every chunk it reaches finds the same one, and it is
/// remembered per chunk column: the chunks above and below only write their own cells of it.
/// </para>
/// </summary>
public sealed partial class WorldGenerator
{
    /// <summary>What is left of a row's chance on open ground.</summary>
    private const double PropOpenShare = 0.25;

    /// <summary>From this depth in a stand on, things stand in groups.</summary>
    private const double PropThick = 0.6;

    /// <summary>The share of the rolled places in the thick that become a group. A group has 3.5 stones, or the crystal of 3.75
    /// single shards, so the number of stones and of crystal blocks per area stays.</summary>
    private const double StoneGroupShare = 1.0 / 3.5, ShardGroupShare = 1.0 / 3.75;

    /// <summary>The same for trunks, logs and mounds, which stand three or four together, and for the giant plants, of which one that
    /// stands too near to another falls away.</summary>
    private const double TrunkGroupShare = 1.0 / 3.5, GiantGroupShare = 1.0 / 3.1;

    /// <summary>How far the companions of a trunk or a giant plant are rolled from it: the nearest, the farthest.</summary>
    private const int TrunkGroupNear = 3, GiantGroupNear = 5, PropGroupFar = 7;

    /// <summary>Two giant plants never stand this near to each other or nearer, on both axes: the arms of two cacti stay apart, and no
    /// stem goes through the fan of a fern.</summary>
    private const int GiantRoom = 3;

    /// <summary>Per plant chance of a world, the share of its props that lay unseen below generation 62, because a small plant kept its
    /// cell (measured: a sixth on a river meadow). Now the prop takes the cell, so the chance is this much lower.</summary>
    private const double PropHiddenByPlants = 0.75;

    /// <summary>The highest plant chance that rule holds for. Only the flower fields lie above it (0.73): a boulder has several cells, and
    /// where plants cover the ground one of them still showed. Without the limit they lost a sixth of their boulders and a quarter of
    /// their crystal; with it they keep all the boulders and 88 % of the crystal (measured on 424 hectares).</summary>
    private const double PropPlantsMost = 0.55;

    /// <summary>A sand sea's share of the dry ground, per share of the whole world: the other waters lie in the land around it.</summary>
    private const double SandSeaOfDryGround = 1.15;

    /// <summary>How far a place may move to lean on something, and how much higher or lower it may end.</summary>
    private const int PropLeanReach = 4, PropLeanRise = 6;

    /// <summary>The farthest cell of any row from its root (a stone circle, a rib cage), and of a group of stones.</summary>
    private const int PropWidestReach = 8, StoneGroupReach = 5;

    private const long PropPlaceSalt = 0x62_9209, PropGroupSalt = 0x62_920A;

    /// <summary>How a row gathers in the stands, and what it leans on there.</summary>
    private enum PropStand : byte
    {
        None,     // no part of it: a find, a made thing, a row with a place of its own
        Free,     // gathers, but leans on nothing
        Stones,   // rubble at the foot of a wall
        Bones,    // the same
        Shards,   // beside a rock edge or on bare rock
        Crystals, // the same
        Trunk,    // on open ground one step off a wall
        Log,      // the same
        Cairn,    // on the highest spot around
    }

    /// <summary>One prop or giant plant of a chunk column: its row, its root relative to the column's corner, its ground.</summary>
    private readonly struct PropPlace
    {
        public PropPlace(int row, int dx, int dz, int ground, int shapeHash, ulong hash, bool group)
        {
            (Row, DX, DZ, Ground) = ((short)row, (sbyte)dx, (sbyte)dz, ground);
            (ShapeHash, Hash, Group) = ((short)shapeHash, hash, group);
        }

        public readonly ulong Hash;
        public readonly int Ground;
        public readonly short Row, ShapeHash;
        public readonly sbyte DX, DZ;
        public readonly bool Group;
    }

    /// <summary>A row of the prop table that is on in this world, resolved.</summary>
    private readonly struct PropRow
    {
        public PropRow(int kind, BlockId material, BlockId secondary, double bound, int margin)
        {
            (Kind, Material, Secondary, Bound, Margin) = (kind, material, secondary, bound, margin);
        }

        public readonly int Kind, Margin; // how far from a chunk a roll of the row can still reach into it
        public readonly BlockId Material, Secondary;
        public readonly double Bound; // the highest chance the row has anywhere: a roll above it needs no look at the stands
    }

    /// <summary>The places worked out so far, per chunk column. Locked like the growth hearts: the minimap bakes on its own thread.</summary>
    private sealed class PropMemo
    {
        private const int Cap = 1024;
        private readonly Dictionary<(int X, int Z), PropPlace[]> _columns = new();

        public PropPlace[]? Get(int x, int z)
        {
            lock (_columns)
            {
                return _columns.GetValueOrDefault((x, z));
            }
        }

        public void Set(int x, int z, PropPlace[] places)
        {
            lock (_columns)
            {
                if (_columns.Count >= Cap)
                {
                    _columns.Clear(); // a place is a pure function of the world: forgetting it only costs its look-ups again
                }

                _columns[(x, z)] = places;
            }
        }
    }

    /// <summary>What the two passes know of the current world. It belongs to the world's tunnel probe, which every change of the
    /// world mode drops (<see cref="InvalidateColumnCaches"/>), so the remembered places go with it.</summary>
    private sealed class PropWorld
    {
        public TunnelProbe Probe = null!;
        public PlanetType Planet = null!;
        public WonderProfile Wonder = null!;
        public long Seed;
        public int FluidLevel;
        public double Share;
        public GrowthProbe Ground;
        public PropRow[]? Rows;
        public BlockId Cache;
        public readonly HashSet<ushort> Rock = new();
        public readonly PropMemo Props = new(), Giants = new();
    }

    private PropWorld? _propWorld;

    private PropWorld PropWorldFor(PlanetType planet, long seed, int fluidLevel)
    {
        var probe = TunnelProbeFor(planet);
        var world = System.Threading.Volatile.Read(ref _propWorld);
        if (world is not null && ReferenceEquals(world.Probe, probe))
        {
            return world;
        }

        world = new PropWorld
        {
            Probe = probe,
            Planet = planet,
            Wonder = WonderFor(planet),
            Seed = seed,
            FluidLevel = fluidLevel,
            Share = PropWorldShare(planet),
            Ground = new GrowthProbe(ResolveFillContext(planet, default), probe.Ctx, null!),
            Cache = _content.GetBlock("data_cache")?.NumericId ?? BlockId.Air,
        };
        foreach (var key in new[] { "stone", "granite", "sandstone", "basalt", "scree", "crystal", planet.DeepBlock })
        {
            if (_content.GetBlock(key) is { } rock)
            {
                world.Rock.Add(rock.NumericId.Value);
            }
        }

        System.Threading.Volatile.Write(ref _propWorld, world);
        return world;
    }

    // ------------------------------------------------------------------ the set dressing

    /// <summary>The set dressing of generation 62: works the props of this chunk column out once and writes this chunk's part.</summary>
    private void StampPropStands(PlanetType planet, long seed, ChunkData chunk, ChunkCoord coord,
        BlockId boulderId, BlockId crystalId, BlockId deadLogId, int fluidLevel)
    {
        var world = PropWorldFor(planet, seed, fluidLevel);
        world.Rows ??= PropRowsFor(world, boulderId, crystalId, deadLogId);
        var origin = WorldConstants.ChunkOrigin(coord);
        if (world.Props.Get(coord.X, coord.Z) is not { } places)
        {
            places = PlaceProps(world, world.Rows, origin.X, origin.Z);
            world.Props.Set(coord.X, coord.Z, places);
        }

        foreach (var place in places)
        {
            if (place.Ground + 1 - MaxStampRise < origin.Y + WorldConstants.ChunkSize && place.Ground + MaxStampRise >= origin.Y)
            {
                StampPlacedProp(world, world.Rows[place.Row], chunk, origin, place);
            }
        }
    }

    private PropRow[] PropRowsFor(PropWorld world, BlockId boulderId, BlockId crystalId, BlockId deadLogId)
    {
        ResolvePropRows(world.Planet, world.Wonder, boulderId, crystalId, deadLogId, out var material, out var secondary);
        double most = world.Share * (PropOpenShare + ((1.0 - PropOpenShare) / LandStandMean));
        var rows = new List<PropRow>();
        for (int k = 0; k < PropKinds.Length; k++)
        {
            if (!material[k].IsAir)
            {
                var stand = PropKinds[k].Stand;
                int margin = stand == PropStand.None ? PropWidestReach : PropReachOf(stand) + PropLeanOf(stand) + (StandsInCompany(stand) ? PropGroupFar : 0);
                rows.Add(new PropRow(k, material[k], secondary[k], PropKinds[k].Chance * (stand == PropStand.None ? 1.0 : most), margin));
            }
        }

        return rows.ToArray();
    }

    /// <summary>What each row of the prop table is built from on this world — Air where the row is off.</summary>
    private void ResolvePropRows(PlanetType planet, WonderProfile wonderProps, BlockId boulderId, BlockId crystalId, BlockId deadLogId,
        out BlockId[] rowMaterial, out BlockId[] rowSecondary)
    {
        BlockId MaterialOf(PropMaterial m) => m switch
        {
            PropMaterial.Crystal => crystalId,
            PropMaterial.DeadLog => deadLogId,
            _ => boulderId,
        };

        // #1648: per-chunk row resolution — the classic rows by material rule, the generation-1 rows by their
        // world gate + block key. A row that is off here never rolls (same as a missing material before).
        rowMaterial = new BlockId[PropKinds.Length];
        rowSecondary = new BlockId[PropKinds.Length];
        for (int k = 0; k < PropKinds.Length; k++)
        {
            ref readonly var kind = ref PropKinds[k];
            if (kind.Gate is { } gate)
            {
                rowMaterial[k] = gate(wonderProps, planet) ? _content.GetBlock(kind.MaterialKey!)?.NumericId ?? BlockId.Air : BlockId.Air;
                rowSecondary[k] = kind.SecondaryKey is { } sk ? _content.GetBlock(sk)?.NumericId ?? BlockId.Air : BlockId.Air;
            }
            else
            {
                rowMaterial[k] = MaterialOf(kind.Material);
            }

            // Generation 8 (Titas, Valuma): a type with a structure whitelist keeps no made-by-someone props.
            if (planet.RestrictStructures && _terrainGeneration >= WorldDescription.ExtremePlanetsGeneration
                && kind.Name is "monolith" or "stone-circle" or "wall-fragment" or "buried-pillar")
            {
                rowMaterial[k] = BlockId.Air;
            }
        }
    }

    /// <summary>The factor on every row of the stands that keeps their number per hectare of a world: the land round a sand sea bears
    /// what no longer lies on the sea, and on lush ground nothing is hidden by plants any more.</summary>
    private double PropWorldShare(PlanetType planet)
    {
        double lush = 0.0;
        foreach (var biome in planet.Biomes)
        {
            lush += biome.FloraDensityMul / planet.Biomes.Count;
        }

        double plants = planet.FloraDensity * (planet.Biomes.Count == 0 ? 1.0 : lush);
        return (1.0 - (PropHiddenByPlants * System.Math.Min(PropPlantsMost, plants))) / (SandSeaWorld(planet) ? 1.0 - (SandSeaOfDryGround * System.Math.Min(0.8, planet.SandSeaShare)) : 1.0);
    }

    /// <summary>Whether a row's roll hits at a column (canonical coordinates): against its own chance, or against the chance the
    /// stands give it there. <paramref name="share"/> is <see cref="PropWorldShare"/>.</summary>
    private bool PropRolls(in PropKind kind, long seed, int cx, int cz, double share)
    {
        double roll = Noise.Value01(seed + kind.Salt, cx, kind.Row, cz);
        return LandStandsActive && kind.Stand != PropStand.None
            ? roll < kind.Chance * share * LandStandFactor(seed, cx, cz, PropOpenShare)
            : roll < kind.Chance;
    }

    /// <summary>Every prop that reaches into a chunk column. The scan is as wide as the farthest place that can lean, bring companions
    /// and grow into it, for each row as wide as that row needs; the first row that hits a column has it, as ever, so every chunk
    /// decides a column the same.</summary>
    private PropPlace[] PlaceProps(PropWorld world, PropRow[] rows, int x0, int z0)
    {
        int margin = 0;
        foreach (var row in rows)
        {
            margin = System.Math.Max(margin, row.Margin);
        }

        var found = new List<PropPlace>();
        for (int dx = -margin; dx < WorldConstants.ChunkSize + margin; dx++)
        {
            int cx = WorldConstants.WrapX(x0 + dx, _circumference);
            for (int dz = -margin; dz < WorldConstants.ChunkSize + margin; dz++)
            {
                int cz = Wz(z0 + dz);
                for (int r = 0; r < rows.Length; r++)
                {
                    if (!PropTouches(dx, dz, rows[r].Margin) || !PropRowHits(world, rows[r], cx, cz))
                    {
                        continue;
                    }

                    if (!PropRowBefore(world, rows, r, dx, dz, cx, cz))
                    {
                        PlaceRolledProp(world, r, PropKinds[rows[r].Kind], x0, z0, dx, dz, found);
                    }

                    break;
                }
            }
        }

        return found.Count == 0 ? System.Array.Empty<PropPlace>() : found.ToArray();
    }

    private bool PropRowHits(PropWorld world, in PropRow row, int cx, int cz)
    {
        ref readonly var kind = ref PropKinds[row.Kind];
        return Noise.Value01(world.Seed + kind.Salt, cx, kind.Row, cz) < row.Bound && PropRolls(kind, world.Seed, cx, cz, world.Share);
    }

    /// <summary>Whether a row that the scan leaves out so far from the chunk has a column that <paramref name="hit"/> rolled.</summary>
    private bool PropRowBefore(PropWorld world, PropRow[] rows, int hit, int dx, int dz, int cx, int cz)
    {
        for (int r = 0; r < hit; r++)
        {
            if (!PropTouches(dx, dz, rows[r].Margin) && PropRowHits(world, rows[r], cx, cz))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Places what a rolled column stands for: one prop, or in the thick a trunk with its companions. Each of them looks for
    /// its own ground and leans on its own, and none asks for the others, so a chunk works out only those that can reach it.</summary>
    private void PlaceRolledProp(PropWorld world, int row, in PropKind kind, int x0, int z0, int dx, int dz, List<PropPlace> found)
    {
        int cx = WorldConstants.WrapX(x0 + dx, _circumference), cz = Wz(z0 + dz);
        bool group = false;
        if (kind.Stand != PropStand.None && !PropKept(world, kind, cx, cz, out group))
        {
            return;
        }

        bool company = group && StandsInCompany(kind.Stand);
        ulong hash = PropHash(world.Seed, kind.Salt, cx, cz);
        for (int k = 0, members = company ? CompanySize(hash) : 1; k < members; k++)
        {
            var (ox, oz) = CompanyOffset(hash, k, TrunkGroupNear);
            if (TryPlaceProp(world, row, kind, x0, z0, dx + ox, dz + oz, group && !company, out var place))
            {
                found.Add(place);
            }
        }
    }

    // ------------------------------------------------------------------ company

    /// <summary>The rows that stand together as several props of their own; a group of stones or shards is one prop.</summary>
    private static bool StandsInCompany(PropStand stand) => stand is PropStand.Trunk or PropStand.Log;

    /// <summary>The twelve sides a companion may stand on, in sixteenths of a block for each block of its distance.</summary>
    private static readonly (int X, int Z)[] CompanySides =
    {
        (16, 0), (14, 8), (8, 14), (0, 16), (-8, 14), (-14, 8), (-16, 0), (-14, -8), (-8, -14), (0, -16), (8, -14), (14, -8),
    };

    /// <summary>How many stand together, the rolled one included.</summary>
    private static int CompanySize(ulong hash) => 3 + (int)(StableHashing.Mix64(hash) & 1);

    /// <summary>Where the <paramref name="k"/>-th of them is rolled, from the first: <paramref name="near"/> to
    /// <see cref="PropGroupFar"/> blocks away, five twelfths of a turn from the one before.</summary>
    private static (int X, int Z) CompanyOffset(ulong hash, int k, int near)
    {
        if (k == 0)
        {
            return (0, 0);
        }

        ulong h = StableHashing.Mix64(hash);
        var (sx, sz) = CompanySides[((int)((h >> 1) % 12) + (5 * k)) % 12];
        int far = near + (int)(((h >> (8 * k)) & 0xFF) % (ulong)(PropGroupFar - near + 1));
        return (((sx * far) + 8) >> 4, ((sz * far) + 8) >> 4);
    }

    /// <summary>Whether a root <paramref name="reach"/> blocks wide touches the chunk column it is relative to.</summary>
    private static bool PropTouches(int dx, int dz, int reach)
        => dx >= -reach && dx < WorldConstants.ChunkSize + reach && dz >= -reach && dz < WorldConstants.ChunkSize + reach;

    /// <summary>Works out one prop whose rolled place is (<paramref name="dx"/>, <paramref name="dz"/>): its shape and its hash come from
    /// that column. False when it cannot stand there or does not reach the chunk column.</summary>
    private bool TryPlaceProp(PropWorld world, int row, in PropKind kind, int x0, int z0, int dx, int dz, bool group, out PropPlace place)
    {
        place = default;
        int cx = WorldConstants.WrapX(x0 + dx, _circumference), cz = Wz(z0 + dz), ground;
        ulong hash = PropHash(world.Seed, kind.Salt, cx, cz);
        if (kind.Stand == PropStand.None)
        {
            if (!PropRootsAt(world, x0 + dx, z0 + dz, out ground))
            {
                return false;
            }

            if (kind.Name == "coral-outcrop" && (ground > SeaLevel(world.Planet) + 2 || ground <= SeaLevel(world.Planet)))
            {
                return false; // #1648: coral outcrops sit on the dry strip right above the waterline only
            }
        }
        else
        {
            int reach = PropReachOf(kind.Stand);
            if (!PropTouches(dx, dz, reach + PropLeanOf(kind.Stand)) || !TryLean(world, kind.Stand, hash, reach, x0, z0, ref dx, ref dz, out ground))
            {
                return false;
            }
        }

        int shapeHash = (int)(Noise.Value01(world.Seed + 0x5E7D, cx, 41, cz) * 997); // the shape hash of every generation
        place = new PropPlace(row, dx, dz, ground, shapeHash, hash, group);
        return true;
    }

    private static ulong PropHash(long seed, long salt, int cx, int cz)
        => StableHashing.Mix64(unchecked((ulong)(seed + salt + PropPlaceSalt)) ^ (((ulong)(uint)cx << 32) | (uint)cz));

    /// <summary>How far a row's cells reach from its root.</summary>
    private static int PropReachOf(PropStand stand) => stand switch
    {
        PropStand.Stones => StoneGroupReach,
        PropStand.Log => 4,
        PropStand.Free => 0,
        _ => 1,
    };

    /// <summary>How far a row's place moves at most to lean on something (<see cref="LeanSteps"/>).</summary>
    private static int PropLeanOf(PropStand stand) => stand switch
    {
        PropStand.Trunk or PropStand.Log => PropLeanReach - 2, // one step off a wall that is four blocks away at most
        PropStand.Free => 0,
        _ => PropLeanReach,
    };

    /// <summary>Whether a rolled place is taken, and by a group. Asked before any look at the land: a group in the thick stands for
    /// several rolled places, and a loose crystal makes room for the crystal groups of the growth pass.</summary>
    private bool PropKept(PropWorld world, in PropKind kind, int cx, int cz, out bool group)
    {
        group = false;
        if (kind.Stand is not (PropStand.Stones or PropStand.Shards) && !StandsInCompany(kind.Stand))
        {
            return true;
        }

        if (kind.Stand == PropStand.Shards && GrowthTakesCrystalColumn(world.Planet, cx, cz))
        {
            return false;
        }

        group = LandStandAt(world.Seed, cx, cz) >= PropThick;
        return !group || Noise.Value01(world.Seed + PropGroupSalt, cx, kind.Row, cz)
            < (kind.Stand == PropStand.Stones ? StoneGroupShare : kind.Stand == PropStand.Shards ? ShardGroupShare : TrunkGroupShare);
    }

    // ------------------------------------------------------------------ where it stands

    /// <summary>Whether anything may root at a column whose ground is <paramref name="sy"/>: dry ground, never on a seep's tar
    /// (#2371), never in a rune shrine or a reserved site (#3416), never over a cave mouth (#4402).</summary>
    private bool PropGroundOk(PlanetType planet, int wx, int wz, int sy, int fluidLevel)
        => sy + 1 > fluidLevel && SurfacePondDepth(planet, wx, wz) <= 0 && SurfaceRiverDepth(planet, wx, wz) <= 0
            && SurfaceGen1WaterDepth(planet, wx, wz) <= 0 && !OilSeepNear(planet, wx, wz)
            && !RuneShrineClaims(planet, wx, wz, PropWidestReach) && !TunnelOpensGround(planet, wx, wz, sy);

    private bool PropRootsAt(PropWorld world, int x, int z, out int ground)
    {
        ground = SurfaceHeight(world.Planet, x, z);
        if (world.Wonder.DaylightHalls && DaylightHallFloorAt(world.Planet, world.Wonder, x, z, out int hallFloor))
        {
            ground = hallFloor; // generation 21 (#2340): under a skylight the props lie on the hall floor
        }

        return PropGroundOk(world.Planet, x, z, ground, world.FluidLevel);
    }

    /// <summary>The same for a row of the stands, which also leaves sand seas and vents alone. (The giant cacti stay on the sand sea: on
    /// most of its worlds there is hardly any other sand.)</summary>
    private bool StandRootsAt(PropWorld world, int x, int z, out int ground)
        => PropRootsAt(world, x, z, out ground) && !IsSandSeaAt(world.Planet, x, z)
            && !(world.Ground.K.Geysers && GeyserRollsAt(world.Seed, x, z))
            && !(world.Wonder.Blowholes && BlowholeAt(world.Planet, world.Wonder, x, z));

    /// <summary>Moves a rolled place to the spot it leans on. The rolled column has to carry the prop by itself: a place that is lost
    /// to water stays lost, or the banks would get more than their share. False when nothing of it touches the chunk column.</summary>
    private bool TryLean(PropWorld world, PropStand stand, ulong hash, int reach, int x0, int z0, ref int dx, ref int dz, out int ground)
    {
        int x = x0 + dx, z = z0 + dz;
        ground = SurfaceHeight(world.Planet, x, z);
        if (ground + 1 <= world.FluidLevel)
        {
            return false;
        }

        var (mx, mz) = LeanOffset(world, stand, hash, x, z, ground);
        bool here = PropTouches(dx, dz, reach), there = PropTouches(dx + mx, dz + mz, reach);
        if ((!here && !there) || !StandRootsAt(world, x, z, out ground))
        {
            return false;
        }

        if ((mx != 0 || mz != 0) && StandRootsAt(world, x + mx, z + mz, out int leaned) && System.Math.Abs(leaned - ground) <= PropLeanRise)
        {
            (dx, dz, ground, here) = (dx + mx, dz + mz, leaned, there);
        }

        return here;
    }

    /// <summary>How far a place moves, (0, 0) when nothing near is worth it. It looks four blocks out on the four sides, takes the
    /// side with the greatest difference in height and walks to the step there.</summary>
    private (int X, int Z) LeanOffset(PropWorld world, PropStand stand, ulong hash, int x, int z, int ground)
    {
        int most = 1, side = -1;
        for (int i = 0; i < GrowthSides.Length && stand != PropStand.Free; i++)
        {
            int s = (i + (int)(hash & 3)) & 3; // no side is favoured where two are alike
            int rise = SurfaceHeight(world.Planet, x + (PropLeanReach * GrowthSides[s].X), z + (PropLeanReach * GrowthSides[s].Z)) - ground;
            int worth = stand == PropStand.Cairn ? rise : System.Math.Abs(rise);
            if (worth > most)
            {
                (most, side) = (worth, s);
            }
        }

        if (side < 0)
        {
            return stand is PropStand.Shards or PropStand.Crystals ? BareRockOffset(world, x, z) : (0, 0);
        }

        var (sx, sz) = GrowthSides[side];
        int steps = LeanSteps(world.Planet, stand, x, z, sx, sz, ground);
        return (steps * sx, steps * sz);
    }

    /// <summary>How many steps a place walks along one side: rubble to the foot of the wall, or below the drop it lies above; a
    /// crystal to the edge itself; a trunk to one block before it; a cairn to the highest spot. A slope without a wall has its foot
    /// where it begins.</summary>
    private int LeanSteps(PlanetType planet, PropStand stand, int x, int z, int sx, int sz, int ground)
    {
        System.Span<int> line = stackalloc int[PropLeanReach + 1];
        line[0] = ground;
        int wall = 0, slope = 0, top = 0;
        for (int i = 1; i <= PropLeanReach; i++)
        {
            line[i] = SurfaceHeight(planet, x + (i * sx), z + (i * sz));
            int step = System.Math.Abs(line[i] - line[i - 1]);
            wall = wall == 0 && step >= GrowthWallStep ? i : wall;
            slope = slope == 0 && step == 1 ? i : slope;
            top = line[i] > line[top] && line[i] <= ground + PropLeanRise ? i : top;
        }

        bool rubble = stand is PropStand.Stones or PropStand.Bones;
        int edge = wall != 0 ? wall : rubble ? slope : 0;
        if (stand == PropStand.Cairn || edge == 0)
        {
            return stand == PropStand.Cairn ? top : 0;
        }

        return rubble ? (line[edge] < line[edge - 1] ? edge : edge - 1)
            : stand is PropStand.Trunk or PropStand.Log ? edge - 2 : edge - 1;
    }

    /// <summary>The nearest bare rock of five columns, for a crystal on even ground.</summary>
    private (int X, int Z) BareRockOffset(PropWorld world, int x, int z)
    {
        if (world.Rock.Contains(GrowthColumn(world.Ground, x, z).SurfaceId.Value))
        {
            return (0, 0);
        }

        foreach (var (sx, sz) in GrowthSides)
        {
            if (world.Rock.Contains(GrowthColumn(world.Ground, x + (3 * sx), z + (3 * sz)).SurfaceId.Value))
            {
                return (3 * sx, 3 * sz);
            }
        }

        return (0, 0);
    }

    // ------------------------------------------------------------------ what is written

    /// <summary>What writing one prop needs: the chunk, and the prop's name, material and root column.</summary>
    private readonly struct PropPen
    {
        public PropPen(PropWorld world, ChunkData chunk, Vector3i origin, string name, BlockId material, bool stands, int x, int z)
        {
            (World, Chunk, Origin, Name, Material) = (world, chunk, origin, name, material);
            (Stands, X, Z) = (stands, x, z);
        }

        public readonly PropWorld World;
        public readonly ChunkData Chunk;
        public readonly Vector3i Origin;
        public readonly string Name;
        public readonly BlockId Material;
        public readonly bool Stands; // a row of the stands
        public readonly int X, Z;
    }

    private static bool InChunk(Vector3i origin, int wx, int wz)
        => wx >= origin.X && wx < origin.X + WorldConstants.ChunkSize && wz >= origin.Z && wz < origin.Z + WorldConstants.ChunkSize;

    /// <summary>One cell a prop's shape asks for. The shapes know the surface heights only, so a row of the stands, which often lies
    /// at a wall, writes nothing into a cave behind the wall, nor beside its root over a bed or a hall that lies deeper than the surface.</summary>
    private void SetPropCell(in PropPen pen, int wx, int wy, int wz, BlockId block)
    {
        if (!InChunk(pen.Origin, wx, wz))
        {
            return;
        }

        if (pen.Stands)
        {
            int ground = GrowthColumn(pen.World.Ground, wx, wz).SeabedY; // a column of this chunk: its profile is remembered
            if (wy <= ground || ((wx != pen.X || wz != pen.Z) && ground != SurfaceHeight(pen.World.Planet, wx, wz)))
            {
                return;
            }
        }

        WritePropCell(pen, wx, wy, wz, block, pen.X, pen.Z);
    }

    /// <summary>Writes a cell of one of this chunk's columns: into air, or for a row of the stands into the cell of a small wild
    /// plant — the older rows left the plant and stood on it. Never over a cave mouth (#4415).</summary>
    private void WritePropCell(in PropPen pen, int wx, int wy, int wz, BlockId block, int rootX, int rootZ)
    {
        int lx = wx - pen.Origin.X, ly = wy - pen.Origin.Y, lz = wz - pen.Origin.Z;
        if (ly < 0 || ly >= WorldConstants.ChunkSize)
        {
            return;
        }

        var cell = pen.Chunk.Get(lx, ly, lz);
        if ((cell.IsAir || (pen.Stands && IsWildSmallPlant(cell))) && !PropOverCaveMouth(pen.World.Planet, wx, wy, wz))
        {
            pen.Chunk.Set(lx, ly, lz, block);
            PropCellWrittenForTest?.Invoke(pen.Name, rootX, rootZ, new Vector3i(wx, wy, wz));
        }
    }

    private void StampPlacedProp(PropWorld world, PropRow row, ChunkData chunk, Vector3i origin, PropPlace place)
    {
        var kind = PropKinds[row.Kind];
        int x = origin.X + place.DX, z = origin.Z + place.DZ;
        var pen = new PropPen(world, chunk, origin, kind.Name, row.Material, kind.Stand != PropStand.None, x, z);
        if (!place.Group)
        {
            kind.Shape(new PropStamp(this, world.Planet, x, place.Ground, z, place.ShapeHash, row.Material, world.Cache,
                (wx, wy, wz, block) => SetPropCell(pen, wx, wy, wz, block), row.Secondary, chunk));
        }
        else if (kind.Stand == PropStand.Stones)
        {
            StampStoneGroup(pen, x, z, place.Ground, place.Hash);
        }
        else
        {
            StampShardGroup(pen, x, z, place.Ground, place.Hash);
        }
    }

    /// <summary>One column of a group, filled up from its own ground, so nothing of it ever hangs. <paramref name="height"/> counts
    /// from the ground of the group's part (<paramref name="root"/>): on a rising slope the part sinks into the ground. With
    /// <paramref name="own"/> it counts from the column's ground. A column whose ground lies far off, or that something else has,
    /// is left out.</summary>
    private void StandPropColumn(in PropPen pen, (int X, int Z, int Ground) root, int dx, int dz, int height, bool own)
    {
        int x = root.X + dx, z = root.Z + dz;
        if (height <= 0 || !InChunk(pen.Origin, x, z))
        {
            return;
        }

        var col = GrowthColumn(pen.World.Ground, x, z); // a column of this chunk: its profile is remembered
        int ground = col.SeabedY, top = (own ? ground : root.Ground) + height;
        if (ground < root.Ground - 2 || ground >= top || (own && ground > root.Ground + 1) || ground + 1 <= col.WaterTop
            || col.OilSeepLo != int.MaxValue || col.OilPuddle || GrowthKeepsOut(pen.World.Ground, col, x, z))
        {
            return;
        }

        for (int y = ground + 1; y <= top; y++)
        {
            WritePropCell(pen, x, y, z, pen.Material, root.X, root.Z);
        }
    }

    /// <summary>Where the small stones may lie round a large one. Taken five apart, so they are spread and never in a row.</summary>
    private static readonly (int X, int Z)[] StoneRing =
    {
        (3, 0), (3, 2), (2, 3), (0, 3), (-2, 3), (-3, 2), (-3, 0), (-3, -2), (-2, -3), (0, -3), (2, -3), (3, -2),
    };

    /// <summary>The small stones as columns (x, z, height); two of a group are never alike.</summary>
    private static readonly (int X, int Z, int Height)[][] SmallStones =
    {
        new[] { (0, 0, 1) },
        new[] { (0, 0, 1), (1, 0, 1) },
        new[] { (0, 0, 2), (0, 1, 1) },
        new[] { (0, 0, 1), (1, 0, 1), (0, 1, 1) },
        new[] { (0, 0, 2), (1, 0, 1), (1, 1, 1) },
    };

    /// <summary>A group of stones: a large one and two or three small ones close by, on ground about as high.</summary>
    private void StampStoneGroup(in PropPen pen, int x, int z, int ground, ulong hash)
    {
        StampLargeStone(pen, (x, z, ground), hash);
        ulong h = StableHashing.Mix64(hash);
        int wanted = 2 + (int)(h & 1), start = (int)((h >> 1) % 12), shape = (int)((h >> 8) % 5), step = 1 + (int)((h >> 16) % 4);
        for (int k = 0, laid = 0; k < StoneRing.Length && laid < wanted; k++)
        {
            var (rx, rz) = StoneRing[(start + (k * 5)) % StoneRing.Length];
            uint turn = (uint)(h >> (24 + (3 * k))) & 7;
            if ((turn & 1) != 0)
            {
                (rx, rz) = (rx + System.Math.Sign(rx), rz + System.Math.Sign(rz)); // some a step farther out
            }

            int there = SurfaceHeight(pen.World.Planet, x + rx, z + rz);
            if (System.Math.Abs(there - ground) > 2)
            {
                continue; // up on the wall or down in the gorge: the next place of the ring
            }

            foreach (var (sx, sz, height) in SmallStones[(shape + (laid * step)) % SmallStones.Length])
            {
                int px = (turn & 2) != 0 ? -sx : sx, pz = (turn & 4) != 0 ? -sz : sz;
                StandPropColumn(pen, (x + rx, z + rz, there), px, pz, height, own: false);
            }

            laid++;
        }
    }

    /// <summary>The large stone: three to five blocks wide, two or three high, rounded, its middle a little off its root.</summary>
    private void StampLargeStone(in PropPen pen, (int X, int Z, int Ground) root, ulong hash)
    {
        static double Part(ulong h, int shift) => ((h >> shift) & 0xFF) / 255.0;

        double rx = 1.4 + (0.9 * Part(hash, 8)), rz = 1.4 + (0.9 * Part(hash, 16));
        double ox = 0.8 * (Part(hash, 24) - 0.5), oz = 0.8 * (Part(hash, 32) - 0.5);
        int high = 2 + (int)((hash >> 40) & 1);
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dz = -2; dz <= 2; dz++)
            {
                double ex = (dx - ox) / rx, ez = (dz - oz) / rz, e = (ex * ex) + (ez * ez);
                if (e >= 1.0)
                {
                    continue;
                }

                int height = (int)((high * (1.0 - (e * e))) + 0.5);
                bool chipped = e > 0.4 && height > 1 && ((hash >> (41 + ((((dx + 2) * 5) + dz + 2) % 11 * 2))) & 3) == 0;
                StandPropColumn(pen, root, dx, dz, chipped ? height - 1 : height, own: false);
            }
        }
    }

    /// <summary>A group of crystal shards leaning together: the tallest in the middle, one beside it on the side they lean to, one
    /// across, now and then a small one between them.</summary>
    private void StampShardGroup(in PropPen pen, int x, int z, int ground, ulong hash)
    {
        ulong h = StableHashing.Mix64(hash);
        var planet = pen.World.Planet;
        bool Level(int dx, int dz) => System.Math.Abs(SurfaceHeight(planet, x + dx, z + dz) - ground) <= 1;

        var root = (x, z, ground);
        int tall = 3 + (int)(h & 1), turn = (int)((h >> 1) & 3);
        StandPropColumn(pen, root, 0, 0, tall, own: true);
        for (int i = 0; i < GrowthSides.Length; i++)
        {
            var (sx, sz) = GrowthSides[(turn + i) & 3];
            if (!Level(sx, sz))
            {
                continue; // a wall or an edge on this side
            }

            StandPropColumn(pen, root, sx, sz, tall - 1 - (int)((h >> 4) & 1), own: true);
            var (ax, az) = ((h >> 5) & 1) != 0 ? (sz, sx) : (-sz, -sx);
            (ax, az) = Level(ax, az) ? (ax, az) : (-ax, -az);
            StandPropColumn(pen, root, ax, az, 1 + (int)((h >> 6) & 1), own: true);
            if (((h >> 7) & 1) != 0)
            {
                StandPropColumn(pen, root, sx + ax, sz + az, 1, own: true);
            }

            return;
        }
    }

    // ------------------------------------------------------------------ the giant flora

    /// <summary>The giant flora of generation 62: the rows and shapes of <see cref="StampGiantFloraGen1"/>, gathered in the stands.</summary>
    private void StampGiantStands(PlanetType planet, long seed, ChunkCoord coord, List<BiomeResolved> biomes, int fluidLevel,
        System.Action<int, int, int, BlockId, bool> set)
    {
        var world = PropWorldFor(planet, seed, fluidLevel);
        var origin = WorldConstants.ChunkOrigin(coord);
        if (world.Giants.Get(coord.X, coord.Z) is not { } places)
        {
            places = PlaceGiants(world, biomes, origin.X, origin.Z);
            world.Giants.Set(coord.X, coord.Z, places);
        }

        foreach (var place in places)
        {
            if (place.Ground + 1 < origin.Y + WorldConstants.ChunkSize && place.Ground + MaxStampRise >= origin.Y)
            {
                ref readonly var row = ref GiantFloraKinds[place.Row];
                GiantFloraGrowsHere(row, biomes, out _, out var stemId, out var capId);
                BuildGiantFloraRow(row, seed, origin.X + place.DX, place.Ground, origin.Z + place.DZ, stemId, capId, set);
            }
        }
    }

    /// <summary>Every giant plant that reaches into a chunk column. Those just outside are worked out as well: where two stand too near
    /// to each other, the one with the lower hash falls away, whichever chunk asks.</summary>
    private PropPlace[] PlaceGiants(PropWorld world, List<BiomeResolved> biomes, int x0, int z0)
    {
        var found = new List<PropPlace>();
        for (int r = 0; r < GiantFloraKinds.Length; r++)
        {
            ref readonly var row = ref GiantFloraKinds[r];
            if (!GiantFloraGrowsHere(row, biomes, out var hostId, out _, out _))
            {
                continue;
            }

            int reach = GiantFloraReach + GiantRoom + PropLeanOf(row.Stand), margin = reach + PropGroupFar;
            for (int dx = -margin; dx < WorldConstants.ChunkSize + margin; dx++)
            {
                int cx = WorldConstants.WrapX(x0 + dx, _circumference);
                for (int dz = -margin; dz < WorldConstants.ChunkSize + margin; dz++)
                {
                    int members = GiantsRolledAt(row, world.Seed, cx, Wz(z0 + dz), out ulong hash);
                    for (int k = 0; k < members; k++)
                    {
                        var (ox, oz) = CompanyOffset(hash, k, GiantGroupNear);
                        if (PropTouches(dx + ox, dz + oz, reach) && TryPlaceGiant(world, r, biomes, hostId, x0, z0, dx + ox, dz + oz, out var place))
                        {
                            found.Add(place);
                        }
                    }
                }
            }
        }

        return found.Count == 0 ? System.Array.Empty<PropPlace>()
            : found.FindAll(p => PropTouches(p.DX, p.DZ, GiantFloraReach) && !found.Exists(o => o.Hash > p.Hash
                && System.Math.Abs(o.DX - p.DX) <= GiantRoom && System.Math.Abs(o.DZ - p.DZ) <= GiantRoom)).ToArray();
    }

    /// <summary>How many giant plants of a row a canonical column stands for: none, one, or in the thick a group. The ground is not
    /// asked.</summary>
    private int GiantsRolledAt(in GiantFloraKind row, long seed, int cx, int cz, out ulong hash)
    {
        const double most = PropOpenShare + ((1.0 - PropOpenShare) / LandStandMean);
        hash = 0;
        double roll = Noise.Value01(seed + row.Salt, cx, 17, cz);
        if (roll >= row.Density * most || roll >= row.Density * LandStandFactor(seed, cx, cz, PropOpenShare))
        {
            return 0;
        }

        hash = PropHash(seed, row.Salt, cx, cz);
        return LandStandAt(seed, cx, cz) < PropThick ? 1
            : Noise.Value01(seed + row.Salt + PropGroupSalt, cx, 17, cz) < GiantGroupShare ? CompanySize(hash) : 0;
    }

    private bool TryPlaceGiant(PropWorld world, int row, List<BiomeResolved> biomes, BlockId hostId, int x0, int z0, int dx, int dz, out PropPlace place)
    {
        bool Roots(int x, int z, int ground)
            => GiantFloraRootsAt(world.Planet, world.Seed, biomes, hostId, x, z, ground, world.FluidLevel);

        int x = x0 + dx, z = z0 + dz, sy = SurfaceHeight(world.Planet, x, z);
        place = default;
        if (!Roots(x, z, sy))
        {
            return false;
        }

        ulong hash = PropHash(world.Seed, GiantFloraKinds[row].Salt, WorldConstants.WrapX(x, _circumference), Wz(z));
        var (mx, mz) = LeanOffset(world, GiantFloraKinds[row].Stand, hash, x, z, sy);
        int there = mx == 0 && mz == 0 ? sy : SurfaceHeight(world.Planet, x + mx, z + mz);
        if ((mx != 0 || mz != 0) && System.Math.Abs(there - sy) <= PropLeanRise && Roots(x + mx, z + mz, there))
        {
            (dx, dz, sy) = (dx + mx, dz + mz, there);
        }

        place = new PropPlace(row, dx, dz, sy, 0, hash, group: false);
        return !EyeCatcherClaims(world.Planet, x0 + dx, z0 + dz, EyeFoot + 2); // a tor or a crystal group stands there
    }
}
