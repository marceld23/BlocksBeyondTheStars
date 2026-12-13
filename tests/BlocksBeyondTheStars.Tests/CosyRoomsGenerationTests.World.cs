// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The cosy rooms in the structures of a generation-54 world, and on a server (#4341).</summary>
public sealed partial class CosyRoomsGenerationTests : IDisposable
{
    private const int Gen53 = WorldDescription.HivesAndGemsGeneration;
    private const int Gen54 = WorldDescription.CosyRoomsGeneration;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_cosy_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // a leftover temp folder is harmless
        }
    }

    private static List<StructureTemplate> Pool() => Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    /// <summary>The cells of a structure that hold a cosy piece (carpet, cushion, lamp).</summary>
    private static int CosyCells(int width, int height, int length, Func<int, int, int, ushort> get)
    {
        var ids = CosyKeys.Select(Id).ToHashSet();
        int n = 0;
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                for (int z = 0; z < length; z++)
                {
                    if (ids.Contains(get(x, y, z)))
                    {
                        n++;
                    }
                }

        return n;
    }

    private static int CosyCells(SettlementStructure s) => CosyCells(s.Width, s.Height, s.Length, s.Get);

    [Fact]
    public void AGeneration54Settlement_IsCosy_AndAGeneration53OneAndARuinAreNot()
    {
        foreach (string tier in new[] { "village", "town" })
        {
            int cosy = 0;
            foreach (long seed in new long[] { 1, 2, 3 })
            {
                Assert.Equal(0, CosyCells(SettlementGenerator.Generate(tier, false, seed, "grass", Content, terrainGeneration: Gen53)));
                Assert.Equal(0, CosyCells(SettlementGenerator.Generate(tier, true, seed, "grass", Content, terrainGeneration: Gen54)));
                var modules = SettlementGenerator.Generate(tier, false, seed, "sand", Content, Pool(), 0.5, null, terrainGeneration: Gen54);
                cosy += CosyCells(SettlementGenerator.Generate(tier, false, seed, "grass", Content, terrainGeneration: Gen54)) + CosyCells(modules);
            }

            Assert.True(cosy > 0, $"no cosy {tier} at generation 54");
        }
    }

    [Fact]
    public void APlannedSettlement_IsCosyFromPlanRevision4_AndATemplateFromGeneration54()
    {
        var pool = Pool();
        foreach (var (kit, tier) in new[] { ("village_grown_1", "village"), ("town_grid_1", "town") })
        {
            int Baked(int revision) => CosyCells(SettlementPlanBaker.Bake(SettlementPlanner.Plan(new SettlementPlanRequest
            {
                Tier = tier,
                Seed = 2,
                Kit = Content.KitByKey(kit)!,
                Pool = pool,
                Ground = (x, z) => 64,
                Revision = revision,
            }), tier, false, 2, "grass", Content, pool));

            Assert.Equal(0, Baked(SettlementPlan.RevisionFor(Gen53)));
            Assert.True(Baked(SettlementPlan.RevisionFor(Gen54)) > 0, $"{kit}: no cosy room at plan revision 4");
        }

        int Templates(int generation) => Content.SettlementTemplates.Where(t => !t.IsModule)
            .Sum(t => CosyCells(SettlementGenerator.FromTemplate(t, Content, null,
                new TemplateStamp { Turns = 1, Seed = 5, Surface = "grass", TerrainGeneration = generation })));
        Assert.Equal(0, Templates(Gen53));
        Assert.True(Templates(Gen54) > 0, "no cosy template room at generation 54");
    }

    /// <summary>A kit station of a generation-54 world is cosy, and its replay — every session stamps it again — is the
    /// station it composed; a generation-53 station stays as it was.</summary>
    [Fact]
    public void AGeneration54KitStation_IsCosy_AndReplaysAsComposed()
    {
        int cosy = 0;
        foreach (string key in new[] { "station_small_1", "station_medium_1", "station_large_research_1" })
        {
            var kit = Content.KitByKey(key)!;
            StructureTemplate? Module(string k) => Content.TemplateByKey(StructureKit.KindStation, k);
            foreach (int generation in new[] { Gen53, Gen54 })
            {
                var s = StationKitComposer.Compose(kit, Module, 1, Content, out var composition, out var failure, terrainGeneration: generation);
                Assert.True(s != null, $"{key}: {failure}");
                var replay = StationKitComposer.Replay(composition, Module, Content, kit.Tier, out var replayFailure, generation);
                Assert.True(replay != null, $"{key} replay: {replayFailure}");
                Assert.Equal(StructureGoldens.Station(Content, s!), StructureGoldens.Station(Content, replay!));
                int n = CosyCells(s!.Width, s.Height, s.Length, s.Get);
                Assert.True(generation == Gen54 || n == 0, $"{key}: cosy at generation 53");
                cosy += generation == Gen54 ? n : 0;
            }
        }

        Assert.True(cosy > 0, "no cosy station room at generation 54");
    }

    [Fact]
    public void AGeneration54City_IsCosy()
    {
        var city = CityGenerator.Generate(11, Content, Array.Empty<CityGenerator.OpenZone>(), Pool(), 0.5, null, null, terrainGeneration: Gen54);
        Assert.True(CosyCells(city) > 0);
    }

    /// <summary>
    /// A fresh world's villages on a server: every cosy piece of the layout is stamped as it is (a lamp lit, not its unlit
    /// twin), the Crystal Net holds none of the generated lamps, and the residents still find their evening seats.
    /// </summary>
    [Fact]
    [Trait("Category", "Slow")]
    public void AFreshWorldsVillages_StandCosy_WithTheirLampsLit_AndTheResidentsSeated()
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "cosy"));
        using (repo)
        {
            var config = new ServerConfig
            {
                WorldName = "cosy",
                Seed = 4273,
                StartPlanet = "meadowlands",
                AutoSaveIntervalMinutes = 9999,
                PlaceStarterShip = false,
                PlaceWrecks = false,
                LandmarkChance = 0.0,
            };
            config.World.Settlements = Frequency.Frequent;
            Assert.Equal(WorldDescription.CurrentTerrainGeneration, config.World.TerrainGeneration); // later than Gen54: cosy still
            var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
            server.Start();
            try
            {
                var (cosy, lamps) = StampedCosyCells(server);
                Assert.True(cosy > 0 && lamps > 0, $"{cosy} cosy pieces, {lamps} lamps stamped");
                var seated = server.NpcFurnitureForTest.Where(n => n.Seat.HasValue).ToList();
                Assert.NotEmpty(seated);
                Assert.All(seated, n => Assert.True(FurnitureShapes.IsSeat(ShapeCode.ShapeOf(server.World.GetShape(n.Seat!.Value))),
                    $"resident {n.Id} sits on no seat"));
                var newSeats = new[] { BlockShape.Armchair, BlockShape.SofaLeft, BlockShape.SofaRight, BlockShape.Stool }.Select(f => (int)f).ToHashSet();
                Assert.Contains(seated, n => newSeats.Contains(ShapeCode.ShapeOf(server.World.GetShape(n.Seat!.Value)))); // the new forms count
            }
            finally
            {
                server.Stop();
            }
        }
    }

    /// <summary>Every cosy cell of every planned settlement's layout, checked against the world: the same block (a lamp lit,
    /// not its unlit twin) and no lamp a device of the Crystal Net (the world's own generated circuits may hold cells).</summary>
    private static (int Cosy, int Lamps) StampedCosyCells(SvGameServer server)
    {
        var ids = CosyKeys.Select(Id).ToHashSet();
        var lamps = new HashSet<ushort> { Id("table_lamp"), Id("floor_lamp") };
        int n = 0, lit = 0;
        foreach (var (min, groundY, layout) in server.PlannedSettlementsForTest)
        {
            for (int x = 0; x < layout.Width; x++)
                for (int y = 0; y < layout.Height; y++)
                    for (int z = 0; z < layout.Length; z++)
                    {
                        ushort b = layout.Get(x, y, z);
                        if (!ids.Contains(b))
                        {
                            continue;
                        }

                        var cell = new Vector3i(min.X + x, groundY + y, min.Z + z);
                        Assert.Equal(KeyOf(b), KeyOf(server.World.GetBlock(cell).Value));
                        n++;
                        if (lamps.Contains(b))
                        {
                            Assert.Null(server.CrystalDeviceModeForTest(cell));
                            Assert.Null(server.CrystalLevelAt(cell));
                            lit++;
                        }
                    }
        }

        return (n, lit);
    }
}
