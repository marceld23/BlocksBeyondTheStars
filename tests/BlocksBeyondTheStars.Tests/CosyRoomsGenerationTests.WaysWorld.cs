// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The cosy rooms of whole structures against their generation-53 twins (#4341 review): the same settlement, plan, template,
/// city or kit station stamped at generation 53 and 54 differs only by the dressing, so every way through it that was open
/// stays open, every marker stands where it stood (the residents' fallback spot included), and no piece stands in front of
/// an authored fixture or leans on anything but a real wall.
/// </summary>
public sealed partial class CosyRoomsGenerationTests
{
    /// <summary>A structure's cells as the checks read them.</summary>
    private readonly record struct Cells(int Width, int Height, int Length, Func<int, int, int, ushort> Get, Func<int, int, int, int> Shape);

    private static Cells Of(SettlementStructure s) => new(s.Width, s.Height, s.Length, s.Get, s.GetShape);

    private static Cells Of(StationStructure s) => new(s.Width, s.Height, s.Length, s.Get, s.GetShape);

    /// <summary>A body passes the cell at foot (<paramref name="foot"/>) or head height: air, a block that is not solid, or at
    /// foot height a floor plate or a step.</summary>
    private static bool Passes(Cells c, int x, int y, int z, bool foot)
        => y >= c.Height || !IsSolid(c.Get(x, y, z)) || (foot && RoomFurnisher.WalkableAtFoot(c.Shape(x, y, z)));

    /// <summary>The 4-connected parts of the cells a body stands in at height <paramref name="y"/> — feet and head pass,
    /// and the cell below is solid in <paramref name="ground"/> (the generation-53 twin, so a stool is never a floor).</summary>
    private static Dictionary<(int X, int Z), int> WalkParts(Cells c, Cells ground, int y)
    {
        var walk = new HashSet<(int X, int Z)>();
        for (int x = 0; x < c.Width; x++)
        {
            for (int z = 0; z < c.Length; z++)
            {
                if (IsSolid(ground.Get(x, y - 1, z)) && Passes(c, x, y, z, foot: true) && Passes(c, x, y + 1, z, foot: false))
                {
                    walk.Add((x, z));
                }
            }
        }

        return Parts(walk, new HashSet<(int X, int Z)>());
    }

    /// <summary>The first way through the generation-53 twin that the generation-54 one has closed, or null.</summary>
    private static string? FirstClosedWay(Cells gen53, Cells gen54)
    {
        Assert.Equal((gen53.Width, gen53.Height, gen53.Length), (gen54.Width, gen54.Height, gen54.Length));
        for (int y = 1; y < gen53.Height; y++)
        {
            if (FirstCut(WalkParts(gen53, gen53, y), WalkParts(gen54, gen53, y)) is { } cut)
            {
                return $"at y {y}: {cut}";
            }
        }

        return null;
    }

    /// <summary>The cells of the generation-54 twin that hold a piece the generation-53 one does not.</summary>
    private static IEnumerable<(int X, int Y, int Z)> CosyPieces(Cells gen53, Cells gen54)
    {
        for (int x = 0; x < gen54.Width; x++)
            for (int y = 0; y < gen54.Height; y++)
                for (int z = 0; z < gen54.Length; z++)
                {
                    ushort b = gen54.Get(x, y, z);
                    if (b != 0 && IsSolid(b) && !RoomFurnisher.WalkableAtFoot(gen54.Shape(x, y, z))
                        && (b != gen53.Get(x, y, z) || gen54.Shape(x, y, z) != gen53.Shape(x, y, z)))
                    {
                        yield return (x, y, z);
                    }
                }
    }

    private static List<(string Type, Vector3i At)> MarkersOf(SettlementStructure s) => s.Markers.Select(m => (m.Type, m.LocalPos)).ToList();

    /// <summary>The generation-53 and generation-54 twins of the settlements, plans, templates and the city the cosy tests use.</summary>
    private static IEnumerable<(string Name, SettlementStructure Gen53, SettlementStructure Gen54)> SettlementTwins()
    {
        var pool = Pool();
        foreach (string tier in new[] { "village", "town", "city" })
        {
            foreach (long seed in new long[] { 1, 2, 3, 20261211 })
            {
                SettlementStructure Modules(int g) => SettlementGenerator.Generate(tier, false, seed, "sand", Content, pool, 0.5, null, terrainGeneration: g);
                yield return ($"modules:{tier}:{seed}", Modules(Gen53), Modules(Gen54));
            }
        }

        foreach (var (kit, tier) in new[] { ("village_grown_1", "village"), ("village_grown_3", "village"), ("town_grid_1", "town"), ("city_grown_1", "city") })
        {
            foreach (long seed in new long[] { 2, 9 })
            {
                SettlementStructure Baked(int g) => SettlementPlanBaker.Bake(SettlementPlanner.Plan(new SettlementPlanRequest
                {
                    Tier = tier,
                    Seed = seed,
                    Kit = Content.KitByKey(kit)!,
                    Pool = pool,
                    Ground = (x, z) => 64,
                    Revision = SettlementPlan.RevisionFor(g),
                }), tier, false, seed, "grass", Content, pool);
                yield return ($"plan:{kit}:{seed}", Baked(Gen53), Baked(Gen54));
            }
        }

        foreach (var t in Content.SettlementTemplates.Where(t => !t.IsModule).OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            foreach (int turns in new[] { 0, 1 })
            {
                SettlementStructure Whole(int g) => SettlementGenerator.FromTemplate(t, Content, null,
                    new TemplateStamp { Turns = turns, Seed = 5, Surface = "grass", TerrainGeneration = g });
                yield return ($"template:{t.Key}:{turns}", Whole(Gen53), Whole(Gen54));
            }
        }

        SettlementStructure City(int g) => CityGenerator.Generate(11, Content, Array.Empty<CityGenerator.OpenZone>(), pool, 0.5, null, null, terrainGeneration: g);
        yield return ("city:11", City(Gen53), City(Gen54));
    }

    /// <summary>Every way through a generation-53 settlement stays open at generation 54, and every marker — the residents'
    /// fallback spots seated after the rooms are furnished included — stands on the same cell.</summary>
    [Fact]
    public void Generation54Settlements_KeepEveryWayAndEveryMarkerOfTheirGeneration53Twins()
    {
        int cosy = 0;
        foreach (var (name, gen53, gen54) in SettlementTwins())
        {
            string? closed = FirstClosedWay(Of(gen53), Of(gen54));
            Assert.True(closed is null, $"{name}: {closed}");
            Assert.Equal(MarkersOf(gen53), MarkersOf(gen54));
            cosy += CosyPieces(Of(gen53), Of(gen54)).Count();
        }

        Assert.True(cosy > 100, $"only {cosy} cosy pieces in the settlements");
    }

    /// <summary>The same for kit stations, and no piece stands beside a ladder, a step, a door or a device the station's own
    /// furnisher never places (an authored vendor, a mission board, a machine).</summary>
    [Fact]
    public void Generation54KitStations_KeepEveryWay_AndLeaveTheirFixturesFree()
    {
        var palette = RoomFurnisher.PaletteFor(RoomFurnisher.Style.Station, Content, RoomFurnisher.CosyLevel);
        var levelOne = new HashSet<ushort> { palette.Bed, palette.Storage, palette.Terminal, palette.TerminalAlt, palette.Workbench, palette.Forge,
            palette.Light, palette.Plant, palette.PlantAlt, palette.TableMaterial, palette.ChairMaterial, palette.Counter };
        int pieces = 0;
        foreach (var (key, purpose) in new[] { ("station_small_1", ""), ("station_medium_1", ""), ("station_medium_trade_1", StationPurposes.Trade), ("station_large_research_1", StationPurposes.Research) })
        {
            var kit = Content.KitByKey(key)!;
            foreach (long seed in new long[] { 1, 2, 3, 4 })
            {
                int colour = purpose.Length > 0 ? StationPurposes.ColourFor(seed) : 0;
                StationStructure Station(int g) => StationKitComposer.Compose(kit, k => Content.TemplateByKey(StructureKit.KindStation, k), seed, Content,
                    out _, out _, purpose, colour, g)!;
                var (gen53, gen54) = (Of(Station(Gen53)), Of(Station(Gen54)));
                string? closed = FirstClosedWay(gen53, gen54);
                Assert.True(closed is null, $"{key}:{seed}: {closed}");
                foreach (var (x, y, z) in CosyPieces(gen53, gen54))
                {
                    var fixture = FixtureBeside(gen54, x, y, z, (nx, ny, nz) => !levelOne.Contains(gen54.Get(nx, ny, nz)));
                    Assert.True(fixture is null, $"{key}:{seed}: the piece at ({x},{y},{z}) stands in front of {fixture}");
                    pieces++;
                }
            }
        }

        Assert.True(pieces > 20, $"only {pieces} cosy pieces in the stations");
    }

    /// <summary>Every settlement template — module or whole — stamped on its own at both levels with several furnishing
    /// seeds: no cosy piece stands in front of an authored fixture, every piece with a back leans on an authored real wall (a
    /// solid plain cube that is no fixture), and no way through the template is closed.</summary>
    [Fact]
    public void EveryTemplatesCosyPieces_LeanOnRealWalls_AndLeaveTheAuthoredFixturesFree()
    {
        int pieces = 0;
        var cosyPalette = RoomFurnisher.PaletteFor(RoomFurnisher.Style.Village, Content, RoomFurnisher.CosyLevel); // the cushion is every style's
        foreach (var t in Content.SettlementTemplates.OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            var authored = t.Cells.Where(c => c.Kind == "block").Select(c => (c.X, c.Y, c.Z)).ToHashSet();
            foreach (long seed in new long[] { 1, 2, 3, 4 })
            {
                var one = StampAlone(t, RoomFurnisher.ClassicLevel, seed);
                var two = StampAlone(t, RoomFurnisher.CosyLevel, seed);
                string? closed = FirstClosedWay(one, two);
                Assert.True(closed is null, $"{t.Key}:{seed}: {closed}");
                foreach (var (x, y, z) in CosyPieces(one, two))
                {
                    var fixture = FixtureBeside(two, x, y, z, (nx, ny, nz) => authored.Contains((nx, ny, nz)));
                    Assert.True(fixture is null, $"{t.Key}:{seed}: the piece at ({x},{y},{z}) stands in front of {fixture}");
                    var w = new W(x, y, z, two.Get(x, y, z), two.Shape(x, y, z), 0, 0);
                    if (IsBacked(cosyPalette, w))
                    {
                        var d = Back(w);
                        Assert.True(IsRealWall(two, authored, x + d.X, y, z + d.Z), $"{t.Key}:{seed}: the {(BlockShape)Form(w)} at ({x},{y},{z}) leans on no wall");
                    }

                    pieces++;
                }
            }
        }

        Assert.True(pieces > 200, $"only {pieces} cosy pieces in the templates");
    }

    /// <summary>A template stamped on a grid of its own (origin 0) through the settlement's module stamper.</summary>
    private static Cells StampAlone(StructureTemplate t, int level, long seed, (int X, int Z)? residentSpot = null)
    {
        int w = Math.Max(1, t.Width), h = Math.Max(1, t.Height), l = Math.Max(1, t.Length);
        var blocks = new ushort[w * h * l];
        var shapes = new Dictionary<int, int>();
        var sink = SettlementGenerator.SinkFor(blocks, w, h, l, new Dictionary<int, (int Tint, int Glow)>(), shapes);
        bool In(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < w && y < h && z < l;
        ushort Get(int x, int y, int z) => In(x, y, z) ? blocks[(((x * h) + y) * l) + z] : (ushort)0;
        int Shape(int x, int y, int z) => In(x, y, z) && shapes.TryGetValue((((x * h) + y) * l) + z, out int s) ? s : 0;
        var palette = RoomFurnisher.PaletteFor(RoomFurnisher.StyleFor(t.Tier, t.IsAlienStyle), Content, level);
        SettlementGenerator.StampModule(t, 0, 0, 0, Content, Get, sink, new List<SettlementMarker>(), palette, seed, null, markerSettings: true,
            residentSpot: residentSpot);
        return new Cells(w, h, l, Get, Shape);
    }

    /// <summary>
    /// The resident's fallback spot (review finding 3): a module without its own resident marker gets one over its centre
    /// column, seated by <see cref="SettlementGenerator.FreeCellAbove"/> after its rooms are furnished. At generation 54 that
    /// column is exactly what it is at generation 53 — the dressing leaves it as level 1 left it — so the spot stands on the
    /// same cell (never on a carpet, a stool or a lamp), for the centre of a settlement plot and of a planned lot alike.
    /// </summary>
    [Fact]
    public void TheResidentsFallbackSpot_SitsWhereItSitsAtGeneration53()
    {
        int spots = 0, dressed = 0;
        foreach (var t in Content.SettlementTemplates.Where(t => t.IsModule && !SettlementGenerator.HasMarker(t, "npc")).OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            // The centre column of a settlement plot (ox + fp / 2) and of a planned lot (x + w / 2, z + l / 2).
            int c = Math.Max(t.Width, t.Length) / 2;
            foreach (var spot in new[] { (X: c, Z: c), (X: t.Width / 2, Z: t.Length / 2) })
            {
                foreach (long seed in new long[] { 1, 2, 3, 4 })
                {
                    var one = StampAlone(t, RoomFurnisher.ClassicLevel, seed);
                    var two = StampAlone(t, RoomFurnisher.CosyLevel, seed, spot);
                    int y53 = SettlementGenerator.FreeCellAbove(one.Get, one.Height, spot.X, spot.Z);
                    int y54 = SettlementGenerator.FreeCellAbove(two.Get, one.Height, spot.X, spot.Z);
                    Assert.True(y53 == y54, $"{t.Key}:{seed}: the resident's spot moved from y {y53} to y {y54}");
                    bool same = Enumerable.Range(0, one.Height).All(y => one.Get(spot.X, y, spot.Z) == two.Get(spot.X, y, spot.Z));
                    Assert.True(same, $"{t.Key}:{seed}: the kept column ({spot.X},{spot.Z}) was dressed");
                    dressed += CosyCells(one.Width, one.Height, one.Length, two.Get) > 0 ? 1 : 0;
                    spots++;
                }
            }
        }

        Assert.True(spots > 100 && dressed > 100, $"{spots} spots, {dressed} of them in a dressed module");
    }

    /// <summary>An authored solid plain cube of a building, terrain or ore block that is no fixture.</summary>
    private static bool IsRealWall(Cells c, HashSet<(int X, int Y, int Z)> authored, int x, int y, int z)
    {
        if (!authored.Contains((x, y, z)))
        {
            return false;
        }

        ushort b = c.Get(x, y, z);
        var def = Content.BlockById(new BlockId(b));
        return def is not null && def.Solid && ShapeCode.ShapeOf(c.Shape(x, y, z)) == (int)BlockShape.Cube
            && def.Category is "building" or "terrain" or "ore" && !IsFixture(b, c.Shape(x, y, z)) && !def.Usable;
    }

    /// <summary>The first used fixture (<see cref="IsFixture"/>) beside (x, y, z) at foot or head height on a cell that
    /// <paramref name="counts"/>, or null.</summary>
    private static string? FixtureBeside(Cells c, int x, int y, int z, Func<int, int, int, bool> counts)
    {
        foreach (var d in Steps4)
        {
            for (int dy = 0; dy <= 1; dy++)
            {
                int nx = x + d.X, ny = y + dy, nz = z + d.Z;
                if (nx < 0 || nz < 0 || nx >= c.Width || nz >= c.Length || ny >= c.Height)
                {
                    continue;
                }

                ushort b = c.Get(nx, ny, nz);
                if (b != 0 && counts(nx, ny, nz) && IsFixture(b, c.Shape(nx, ny, nz)))
                {
                    return $"{KeyOf(b)} at ({nx},{ny},{nz})";
                }
            }
        }

        return null;
    }

    /// <summary>A block somebody walks up to and uses (restated from the review, independent of the furnisher's rule): a
    /// container, furniture block or device, a machine or a door, a ladder, a flight of stairs or a ramp, a bed half.</summary>
    private static bool IsFixture(ushort block, int descriptor)
    {
        var def = Content.BlockById(new BlockId(block))!;
        int form = ShapeCode.ShapeOf(descriptor);
        return NpcFootings.NoFloorBlocks.Contains(def.Key) || def.Category is "machine" or "door" || def.Key is "ladder" or "stairs"
            || form is (int)BlockShape.Stairs or (int)BlockShape.Ramp or (int)BlockShape.LowRamp or (int)BlockShape.BedHead or (int)BlockShape.BedFoot;
    }
}
