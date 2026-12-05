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
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The village beekeeper (#4273): a profession without a post block or a building; settlement plan revision 3 (terrain
/// generation 53) gives about every second village or bigger place on a world with flowers and breathable air an apiary —
/// two or three full hives on the yard beside a field and the beekeeper's marker beside them — and the beekeeper who stands
/// there sells from the <c>honey</c> counter. Revisions 1 and 2 bake exactly as before; the hives are the village's blocks.
/// </summary>
public sealed class BeekeeperTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();
    private static readonly ushort Hive = Content.GetBlock(HiveRules.FullKey)!.NumericId.Value;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_beekeeper_" + Guid.NewGuid().ToString("N"));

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
            // best effort — a still-open SQLite handle on Windows
        }
    }

    /// <summary>The kits a generation-53 village, town or city draws (the third kits, generation 51).</summary>
    public static IEnumerable<object[]> Kits()
    {
        yield return new object[] { "village_grown_3", "village" };
        yield return new object[] { "village_grid_3", "village" };
        yield return new object[] { "town_grown_3", "town" };
    }

    private static SettlementPlan PlanFor(string kit, string tier, long seed, int revision, bool bees)
        => SettlementPlanner.Plan(new SettlementPlanRequest
        {
            Tier = tier,
            Seed = seed,
            Kit = Content.KitByKey(kit)!,
            Pool = Pool,
            Ground = SettlementPlannerTests.Hills,
            Revision = revision,
            Bees = bees,
        });

    private static SettlementStructure Bake(SettlementPlan plan, string tier, long seed, bool ruined = false)
        => SettlementPlanBaker.Bake(plan, tier, ruined, seed, "grass", Content, Pool);

    private static SettlementPlan Reparsed(string text)
    {
        Assert.True(SettlementPlan.TryParse(text, out var plan), text);
        return plan;
    }

    private static List<string> MarkerList(SettlementStructure s)
        => s.Markers.Select(m => $"{m.Type}@{m.LocalPos.X},{m.LocalPos.Y},{m.LocalPos.Z}|{m.Data}").ToList();

    /// <summary>The cells where two bakes of the same size differ (block, shape or modifier).</summary>
    private static List<Vector3i> Differences(SettlementStructure a, SettlementStructure b)
    {
        Assert.Equal((a.Width, a.Height, a.Length), (b.Width, b.Height, b.Length));
        var cells = new List<Vector3i>();
        for (int x = 0; x < a.Width; x++)
        {
            for (int y = 0; y < a.Height; y++)
            {
                for (int z = 0; z < a.Length; z++)
                {
                    if (a.Get(x, y, z) != b.Get(x, y, z) || a.GetShape(x, y, z) != b.GetShape(x, y, z)
                        || a.GetModifier(x, y, z) != b.GetModifier(x, y, z))
                    {
                        cells.Add(new Vector3i(x, y, z));
                    }
                }
            }
        }

        return cells;
    }

    // ---- the profession row ------------------------------------------------------------------------------

    [Fact]
    public void TheBeekeeper_IsAHoneyVendor_WithoutAPostBlock_OrABuilding()
    {
        var p = NpcProfessions.ByJob(NpcProfessions.BeekeeperJob)!;
        Assert.NotNull(p);
        Assert.Same(NpcProfessions.All[NpcProfessions.All.Count - 1], p); // appended: every older profession keeps its place in the staffing order
        Assert.Equal("beekeeper", p.Marker);
        Assert.Equal("vendor", p.Role);
        Assert.True(p.Trades);
        Assert.Equal("honey", p.Theme);
        Assert.Equal("npc_basket", p.Held);
        Assert.Equal("npc.activity.beekeeping", p.ActivityKey);
        Assert.False(p.WorksOutside); // it stands at the apiary, not at a quarry beyond the edge
        Assert.False(p.ShopOnly);

        // Works in the open: no post block, no building, no room.
        Assert.False(p.HasPostBlock);
        Assert.False(p.HasBuilding);
        Assert.DoesNotContain(p, NpcProfessions.WithPostBlock);
        Assert.DoesNotContain(p, NpcProfessions.WithBuilding);
        Assert.Null(NpcProfessions.ByPostBlock(string.Empty));
        Assert.Null(NpcProfessions.ByPostBlock(HiveRules.EmptyKey)); // a hive is no post: placing one hires nobody
        Assert.Null(NpcProfessions.ByPostBlock(HiveRules.FullKey));
        Assert.Same(p, NpcProfessions.ByFunction("apiary"));
        Assert.DoesNotContain(Content.SettlementTemplates, t => t.Function == p.Function); // no module houses it
        Assert.DoesNotContain(string.Empty, NpcFootings.NoFloorBlocks);
        Assert.True(NpcProfessions.IsTradeMarker(p.Marker));
        Assert.True(NpcProfessions.IsStaffedPostMarker(p.Marker));

        // The honey counter it sells from.
        var counter = MarketCounters.Of(Content.Market, p.Theme)!;
        Assert.Contains(counter.Sells, o => o.Item == "honey");
        Assert.All(counter.Sells, o => Assert.NotNull(Content.GetItem(o.Item)));
    }

    [Fact]
    public void TheBeekeeper_TalksAndIsNamed_InEnglishAndGerman()
    {
        var d = Assert.Single(Content.Dialogs, x => x.Job == NpcProfessions.BeekeeperJob);
        Assert.NotEmpty(d.Nodes[0].Choices);
        var keys = new List<string>
        {
            "npc.role.beekeeper", "npc.greet.beekeeper", "npc.activity.beekeeping", "ui.marker.beekeeper", "ui.role.apiary",
            "ui.role_short.apiary", "ui.vendor.theme.honey", d.Nodes[0].PromptKey,
        };
        keys.AddRange(d.Nodes[0].Choices.SelectMany(c => new[] { c.TextKey, c.ResponseKey }));
        foreach (string locale in new[] { "en", "de" })
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.DataDir(), "locales", locale + ".json")),
                new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var root = doc.RootElement;
            Assert.All(keys, k => Assert.True(root.TryGetProperty(k, out var text) && text.GetString() is { Length: > 0 }, $"{locale}.json lacks {k}"));
        }
    }

    // ---- the plan and the bake ---------------------------------------------------------------------------

    [Fact]
    public void Generation53_PlansWithTheApiaryRevision_AndOlderWorldsKeepTheirs()
    {
        Assert.Equal(3, SettlementPlan.ApiaryRevision);
        Assert.Equal(SettlementPlan.ApiaryRevision, SettlementPlan.RevisionFor(WorldDescription.HivesAndGemsGeneration));
        Assert.Equal(SettlementPlan.LivelyRevision, SettlementPlan.RevisionFor(WorldDescription.CityBuildingsGeneration));
        Assert.Equal(SettlementPlan.ClassicRevision, SettlementPlan.RevisionFor(WorldDescription.GrownSettlementsGeneration));

        // An older plan never grows an apiary, even with an `a=1` it never wrote.
        var old = PlanFor("village_grown_2", "village", 7, SettlementPlan.RevisionFor(WorldDescription.CityBuildingsGeneration), bees: true);
        Assert.False(old.Apiary);
        Assert.DoesNotContain("a=", old.Serialize().Split('|')[^1], StringComparison.Ordinal);
        Assert.False(Reparsed(old.Serialize() + ";a=1").HasApiary);
    }

    [Theory]
    [MemberData(nameof(Kits))]
    public void ARevision3PlanWithoutAnApiary_BakesBlockForBlock_AsRevision2(string kit, string tier)
    {
        for (long seed = 1; seed <= 8; seed++)
        {
            var lively = PlanFor(kit, tier, seed, SettlementPlan.LivelyRevision, bees: true); // bees, but revision 2: never
            var apiaryless = PlanFor(kit, tier, seed, SettlementPlan.ApiaryRevision, bees: false);
            Assert.False(lively.HasApiary);
            Assert.False(apiaryless.HasApiary);
            Assert.Equal(lively.Serialize(), apiaryless.Serialize().Replace("plan|3|", "plan|2|"));

            var a = Bake(lively, tier, seed);
            var b = Bake(apiaryless, tier, seed);
            Assert.Empty(Differences(a, b));
            Assert.Equal(MarkerList(a), MarkerList(b));
            Assert.Equal(a.ColumnFloors, b.ColumnFloors);
        }
    }

    [Theory]
    [MemberData(nameof(Kits))]
    public void AnApiary_IsTheOnlyChange_TwoOrThreeHivesOnTheYard_WithTheBeekeeperBesideThem(string kit, string tier)
    {
        int apiaries = 0;
        for (long seed = 1; seed <= 24; seed++)
        {
            var plan = PlanFor(kit, tier, seed, SettlementPlan.ApiaryRevision, bees: true);
            if (!plan.HasApiary)
            {
                continue;
            }

            string text = plan.Serialize();
            Assert.EndsWith(";a=1", text, StringComparison.Ordinal);
            Assert.True(Reparsed(text).HasApiary); // pinned with the plan
            var with = Bake(Reparsed(text), tier, seed);
            var without = Bake(Reparsed(text.Substring(0, text.Length - ";a=1".Length)), tier, seed);

            var changed = Differences(with, without);
            var keepers = with.Markers.Where(m => m.Type == NpcProfessions.BeekeeperJob).ToList();
            Assert.Equal(MarkerList(without), MarkerList(with).Where(m => !m.StartsWith("beekeeper@", StringComparison.Ordinal)).ToList());
            if (changed.Count == 0)
            {
                Assert.Empty(keepers); // no free row: no apiary and no beekeeper
                continue;
            }

            apiaries++;
            Assert.InRange(changed.Count, 2, 3);
            var keeper = Assert.Single(keepers).LocalPos;
            foreach (var c in changed)
            {
                Assert.Equal(0, without.Get(c.X, c.Y, c.Z));
                Assert.Equal(Hive, with.Get(c.X, c.Y, c.Z));
                Assert.Equal(SettlementPlan.Yard, plan.KindAt(c.X, c.Z)); // never a road, the plaza, a lot or the green
                Assert.Equal(plan.HeightAt(c.X, c.Z) + 1, c.Y);           // standing on the ground
                Assert.Equal(keeper.Y, c.Y);
            }

            // In a row, the beekeeper's free place at its end.
            Assert.True(changed.All(c => c.X == changed[0].X) || changed.All(c => c.Z == changed[0].Z), $"seed {seed}: not a row");
            Assert.Contains(changed, c => Math.Abs(c.X - keeper.X) + Math.Abs(c.Z - keeper.Z) == 1);
            Assert.Equal(SettlementPlan.Yard, plan.KindAt(keeper.X, keeper.Z));
            Assert.Equal(0, with.Get(keeper.X, keeper.Y, keeper.Z));
            Assert.Equal(0, with.Get(keeper.X, keeper.Y + 1, keeper.Z));

            // Every bake of the same plan sets the same apiary.
            Assert.Empty(Differences(with, Bake(plan, tier, seed)));
        }

        Assert.True(apiaries > 0, $"{kit}: no apiary in 24 seeds");
    }

    [Fact]
    public void TheApiary_StandsBesideAField_WhereTheVillageHasOne()
    {
        int apiaries = 0, besideField = 0;
        foreach (var args in Kits())
        {
            string kit = (string)args[0], tier = (string)args[1];
            for (long seed = 1; seed <= 24; seed++)
            {
                var plan = PlanFor(kit, tier, seed, SettlementPlan.ApiaryRevision, bees: true);
                var fields = plan.Lots.Where(l => l.Function == StructureRoles.Field).ToList();
                if (!plan.HasApiary || fields.Count == 0)
                {
                    continue;
                }

                var keeper = Bake(plan, tier, seed).Markers.Where(m => m.Type == NpcProfessions.BeekeeperJob)
                    .Select(m => (Vector3i?)m.LocalPos).FirstOrDefault();
                if (keeper is not { } k)
                {
                    continue;
                }

                apiaries++;
                besideField += fields.Any(f => k.X >= f.X - 1 && k.X <= f.X + f.W && k.Z >= f.Z - 1 && k.Z <= f.Z + f.L) ? 1 : 0;
            }
        }

        Assert.True(apiaries > 0, "no village with a field had an apiary");
        Assert.True(besideField * 2 > apiaries, $"only {besideField} of {apiaries} apiaries beside a field");
    }

    [Fact]
    public void AboutEverySecondVillage_KeepsBees_NeverAHamlet_ARuin_OrAWorldWithoutBees()
    {
        int kept = 0;
        for (long seed = 1; seed <= 60; seed++)
        {
            kept += PlanFor("village_grown_3", "village", seed, SettlementPlan.ApiaryRevision, bees: true).HasApiary ? 1 : 0;
            Assert.False(PlanFor("village_grown_3", "village", seed, SettlementPlan.ApiaryRevision, bees: false).HasApiary); // no flowers or no air
            Assert.False(PlanFor("hamlet_grown_1", "hamlet", seed, SettlementPlan.ApiaryRevision, bees: true).HasApiary);
        }

        Assert.InRange(kept, 15, 45);

        // A ruin is knocked down: no apiary, no beekeeper.
        for (long seed = 1; seed <= 12; seed++)
        {
            var plan = PlanFor("village_grown_3", "village", seed, SettlementPlan.ApiaryRevision, bees: true);
            if (plan.HasApiary)
            {
                var ruin = Bake(plan, "village", seed, ruined: true);
                Assert.DoesNotContain(ruin.Markers, m => m.Type == NpcProfessions.BeekeeperJob);
            }
        }
    }

    // ---- on a server ---------------------------------------------------------------------------------------

    [Fact]
    public void AWorldWithoutBreathableAir_KeepsNoBees_AndAMeadowWorldDoes_UnlessItsHoneyIsPoisonous()
    {
        foreach (var (planet, bees) in new[] { ("crystal", false), ("rocky", false), ("meadowlands", true) })
        {
            var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "bees_" + planet));
            using (repo)
            {
                var server = new SvGameServer(new ServerConfig
                {
                    WorldName = "bees_" + planet,
                    Seed = 4273,
                    StartPlanet = planet,
                    AutoSaveIntervalMinutes = 9999,
                    PlaceStarterShip = false,
                    PlaceSettlements = false,
                    PlaceWrecks = false,
                }, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
                server.Start();
                server.ForceHoneyToxicForTest(false); // the world's honey insect is rolled from the seed: pin it harmless
                Assert.True(bees == server.SettlementBeesLiveHereForTest, planet);
                server.ForceHoneyToxicForTest(true); // poisonous honey: no village keeps hives, wherever it is
                Assert.False(server.SettlementBeesLiveHereForTest, planet);
                server.Stop();
            }
        }
    }

    [Fact]
    public void AHiveAtABase_HiresNoBeekeeper()
    {
        using var w = new NpcLifeWorld(Content, "beekeeper_base");
        int baseId = w.FoundBase();
        w.Set(NpcLifeWorld.Cx + 4, w.Feet, NpcLifeWorld.Cz + 4, HiveRules.FullKey);
        w.Set(NpcLifeWorld.Cx + 6, w.Feet, NpcLifeWorld.Cz + 4, HiveRules.EmptyKey);
        w.Server.ScanBaseLifeForTest();

        Assert.DoesNotContain(w.Server.BaseResidentsForTest(baseId), r => NpcProfessions.ByJob(r.Job) is not null);
        Assert.DoesNotContain(w.Server.NpcJobsForTest, n => n.Job == NpcProfessions.BeekeeperJob);
    }

    [Fact]
    [Trait("Category", "Slow")]
    public void AFreshVillage_KeepsBees_WithABeekeeperWhoSellsHoney_AndTheHivesAreTheVillages()
    {
        for (long seed = 4273; seed < 4285; seed++) // about three worlds in ten have poisonous honey and keep no bees
        {
            var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "apiary_" + seed));
            using (repo)
            {
                var config = new ServerConfig
                {
                    WorldName = "apiary_" + seed,
                    Seed = seed,
                    StartPlanet = "meadowlands",
                    AutoSaveIntervalMinutes = 9999,
                    PlaceStarterShip = false,
                    PlaceWrecks = false,
                    LandmarkChance = 0.0,
                };
                config.World.Settlements = Frequency.Frequent;
                Assert.Equal(WorldDescription.HivesAndGemsGeneration, config.World.TerrainGeneration); // a new world
                var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
                server.Start();

                var apiaries = server.PlannedSettlementsForTest
                    .Where(p => p.Layout.Markers.Any(m => m.Type == NpcProfessions.BeekeeperJob)).ToList();
                if (apiaries.Count == 0)
                {
                    server.Stop();
                    continue;
                }

                foreach (var (min, groundY, layout) in apiaries)
                {
                    var hives = new List<Vector3i>();
                    for (int x = 0; x < layout.Width; x++)
                        for (int y = 0; y < layout.Height; y++)
                            for (int z = 0; z < layout.Length; z++)
                            {
                                if (layout.Get(x, y, z) == Hive)
                                {
                                    hives.Add(new Vector3i(min.X + x, groundY + y, min.Z + z));
                                }
                            }

                    Assert.InRange(hives.Count, 2, 3);
                    foreach (var cell in hives)
                    {
                        Assert.Equal(Hive, server.World.GetBlock(cell).Value);   // stamped
                        Assert.True(server.IsSettlementProtectedForTest(cell)); // the village's, like its houses
                    }

                    // Generated blocks of the settlement, never a player's edit.
                    Assert.False(server.NpcAreaHasPlayerEditsForTest(
                        new Vector3i(hives.Min(c => c.X) - 1, hives.Min(c => c.Y) - 1, hives.Min(c => c.Z) - 1),
                        new Vector3i(hives.Max(c => c.X) + 1, hives.Max(c => c.Y) + 1, hives.Max(c => c.Z) + 1)));
                }

                // One beekeeper per apiary marker, selling from the honey counter.
                int markers = server.SettlementMarkers.Count(m => m.Type == NpcProfessions.BeekeeperJob);
                var keepers = server.NpcJobsForTest.Where(n => n.Job == NpcProfessions.BeekeeperJob).ToList();
                Assert.Equal(markers, keepers.Count);
                Assert.All(keepers, k =>
                {
                    Assert.Equal("vendor", k.Role);
                    Assert.Equal("honey", k.Theme);
                    Assert.Equal("npc.role.beekeeper", k.NameKey);
                    Assert.Equal("npc_basket", k.Held);
                    Assert.NotEmpty(k.Settlement);
                });
                server.Stop();
                return;
            }
        }

        throw new Xunit.Sdk.XunitException("No fresh meadow world with an apiary across twelve seeds.");
    }
}
