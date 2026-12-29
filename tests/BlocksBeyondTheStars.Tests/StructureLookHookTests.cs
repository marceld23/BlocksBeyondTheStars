// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4806: the look in every generator. With emptied profiles a world of the refined generation builds what the one before builds, cell by
/// cell; with a loud profile every generator shows it and still passes the proofs.
/// </summary>
public sealed class StructureLookHookTests
{
    private const int Before = WorldDescription.RefinedStructuresGeneration - 1;
    private const int Refined = WorldDescription.RefinedStructuresGeneration;

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    private static readonly LookProfile Loud = new()
    {
        RoofEdges = true,
        ThinRims = true,
        FillSteps = true,
        UnderSides = true,
        UprightEdges = true,
        HouseRuns = true,
        StrutsAsBeams = true,
        Sills = true,
        Bands = true,
        Tips = BlockShape.Pyramid,
        TipRows = 0,
        KeepRows = 1,
        RuinEdges = 0.25,
        Rubble = 0.5,
        ExtraBlocks = new[] { "crystal", "wood_log", "carved_obsidian" },
    };

    /// <summary>What a case builds: the structure for a generation, and whether it is a ruin (its blocks fell, so the ways of the intact
    /// building prove nothing).</summary>
    private sealed record Case(Func<int, LookView> Build, bool Ruin = false);

    private static readonly Dictionary<string, Case> Cases = AllCases();

    public static IEnumerable<object[]> Names => Cases.Keys.Select(k => new object[] { k });

    private readonly ITestOutputHelper _output;

    public StructureLookHookTests(ITestOutputHelper output) => _output = output;

    private static Dictionary<string, Case> AllCases()
    {
        var cases = new Dictionary<string, Case>();
        void Source(string name, string key, string settings = "", bool ruin = false, bool free = false, long seed = 5)
            => cases.Add(name, new Case(g => FromSource(key, settings, seed, g, free), ruin));

        foreach (string tier in new[] { "hamlet", "village", "town", "city" })
        {
            Source("grid " + tier, "settlement", "tier=" + tier);
            Source("grid ruin " + tier, "settlement", $"tier={tier};ruined=1", ruin: true);
            cases.Add("planned " + tier, new Case(g => LookView.Of(Planned(tier, g, ruined: false))));
            cases.Add("planned ruin " + tier, new Case(g => LookView.Of(Planned(tier, g, ruined: true)), Ruin: true));
        }

        Source("fallen town", "fallen_ruin", ruin: true);
        Source("camp", "bandit_camp");
        Source("lodge", "lodge");
        Source("outpost", "pioneer_outpost");
        Source("laboratory", "sps_lab", ruin: true);
        Source("factory", "factory");
        Source("rail station", "rail_station", "heading=2");
        Source("rail ruin", "rail_ruin", "heading=1", ruin: true);
        Source("ancient ruin", "ancient_ruin", ruin: true);
        Source("station", "station", free: true);
        Source("station kit", "station_kit", free: true);
        Source("vault", "vault");
        Source("shrine", "singing_shrine");
        Source("observatory", "sealed_observatory");
        Source("choir tower", SoaniriBuilder.ChoirTowerKey);
        Source("guardian core", "guardian_core");
        Source("maze", "maze_ruin", "size=S");
        foreach (string archetype in new[] { "gate", "watchtower", "arcade", "ziggurat", "fossil_skull" })
        {
            Source("monument " + archetype, "monument", "archetype=" + archetype, ruin: true);
        }

        cases.Add("guardian station", new Case(g => LookView.Of(GuardianStationGenerator.Generate(1, Content, g))));
        cases.Add("city", new Case(g => LookView.Of(CityGenerator.Generate(3, Content, new[] { new CityGenerator.OpenZone(112, 112, 143, 143) },
            Content.SettlementModulesFor(new[] { "default" }, "gds_desert"), 0.5, terrainGeneration: g))));
        cases.Add("grown city", new Case(g => LookView.Of(GrownCity(g))));
        AddTemplates(cases);
        AddLandmarks(cases);
        return cases;
    }

    private static void AddTemplates(Dictionary<string, Case> cases)
    {
        var whole = Content.SettlementTemplates.First(t => !t.IsModule && !t.IsSource && t.Width > 12);
        foreach (bool ruined in new[] { false, true })
        {
            cases.Add(ruined ? "fallen template" : "template", new Case(g => LookView.Of(SettlementGenerator.FromTemplate(whole, Content, null,
                new TemplateStamp { Turns = 1, Ruined = ruined, Seed = 4, Surface = "grass", TerrainGeneration = g })), ruined));
        }

        var station = Content.StationTemplates.First(t => !t.IsModule && !t.IsSource);
        cases.Add("station template", new Case(g => LookView.Of(StationGenerator.FromTemplate(station, Content, null, terrainGeneration: g))));
    }

    private static void AddLandmarks(Dictionary<string, Case> cases)
    {
        foreach (string key in new[] { "castle", "leaning_tower", "fire_station" })
        {
            if (Content.Landmarks.FirstOrDefault(t => t.Key.Contains(key, StringComparison.Ordinal)) is { } landmark)
            {
                // A hand list is laid whatever the profile says: these cases are about the rules, so the building goes without its list.
                landmark = JsonSerializer.Deserialize<StructureTemplate>(JsonSerializer.Serialize(landmark, ContentLoader.JsonOptions), ContentLoader.JsonOptions)!;
                landmark.Key = "test_" + key;
                cases.Add("landmark " + key, new Case(g => OfLandmark(LandmarkGenerator.Build(landmark, 9, 1, Content, "grass", null,
                    LandmarkGenerator.RuinRevision, g >= Refined)), LandmarkRules.IsRuin(landmark)));
            }
        }

        var tower = Content.SpsTowers[0];
        cases.Add("guide tower", new Case(g => OfLandmark(SpsTowerGenerator.Build(tower, 9, 1, Content, "grass", atmosphere: true, guardPost: true,
            look: g >= Refined)), Ruin: true));
        foreach (string key in new[] { "lb_statue_standing", "gt_giant_dwelling" })
        {
            var site = Content.CivilizationTemplates.First(t => t.Key == key);
            var civ = Content.Civilizations.First(c => c.Key == site.Civilization);
            cases.Add("civilization " + key, new Case(g => OfLandmark(CivilizationLayouts.Build(site, civ, 9, 1, Content, "sand", LandmarkGenerator.RuinRevision,
                airless: false, underwater: false, look: g >= Refined)), LandmarkRules.IsRuin(site)));
        }

        foreach (string source in new[] { "maze_ruin", "sps_lab" })
        {
            var entry = new StructureTemplate { Key = "test_entry", Landmark = true, Source = source, Ruin = LandmarkRules.RuinAlways, RuinStrength = 0.4 };
            cases.Add("fallen entry " + source, new Case(g => OfLandmark(BuiltConverters.ToLandmarkLayout(Entry(entry, g), entry, 9, Content, "stone",
                LandmarkGenerator.RuinRevision, look: g >= Refined)), Ruin: true));
            cases.Add("fallen settlement entry " + source, new Case(g => LookView.Of(BuiltConverters.ToSettlement(Entry(entry, g), "village", Content,
                ruined: true, entryKey: entry.Key, seed: 9, look: g >= Refined)), Ruin: true));
        }
    }

    private static BuiltStructure Entry(StructureTemplate entry, int generation)
        => SourceTemplates.Build(entry, Content, 9, "stone", null, generation, out string failure) ?? throw new InvalidOperationException(failure);

    private static LookView OfLandmark(LandmarkLayout l) => LookView.Of(l.Structure, LookGround.Row(l.GroundRow));

    private static LookView FromSource(string key, string settings, long seed, int generation, bool free)
    {
        var source = StructureSources.Get(key)!;
        Assert.True(StructureSources.TryParseParams(source, Content, settings, out var values, out string error), error);
        var b = source.Build(new StructureBuildRequest(Content, seed) { Params = values, Surface = "stone", Generation = generation, Look = true });
        return LookView.Of(b, free ? LookGround.Free : LookGround.Row(b.GroundRow));
    }

    private static SettlementStructure Planned(string tier, int generation, bool ruined)
    {
        var plan = SettlementPlanner.Plan(new SettlementPlanRequest
        {
            Tier = tier,
            Seed = 6,
            Kit = Content.KitByKey(tier + "_grown_1")!,
            Pool = Pool,
            Ground = SettlementPlannerTests.Hills,
            Revision = SettlementPlan.RevisionFor(generation),
        });
        return SettlementPlanBaker.Bake(plan, tier, ruined, 6, "grass", Content, Pool);
    }

    private static SettlementStructure GrownCity(int generation)
    {
        var kit = Content.StructureKits.First(k => k.KindOrDefault == StructureKit.KindCity && !k.Underground
            && CityLayoutSpec.FromKit(k) is { Grown: true, SuburbKit.Length: > 0 });
        return CityGenerator.Generate(2, Content, Array.Empty<CityGenerator.OpenZone>(), null, 0.0, new List<string>(), null, CityLayoutSpec.FromKit(kit), kit, Pool,
            terrainGeneration: generation, suburbPlans: new List<string>());
    }

    private static T With<T>(Func<LookProfile, LookProfile>? swap, Func<T> build, bool oldDecay = false)
    {
        LookProfiles.Swap = swap;
        StructureRuiner.Swap = oldDecay ? r => Math.Min(r, StructureRuiner.Revision) : null; // #4822: a ruin falls another way from 64 on
        try
        {
            return build();
        }
        finally
        {
            (LookProfiles.Swap, StructureRuiner.Swap) = (null, null);
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void EmptyProfiles_BuildWhatTheGenerationBeforeBuilds(string name)
    {
        var build = Cases[name].Build;
        Assert.Empty(StructureLookProof.Same(build(Before), With(_ => new LookProfile(), () => build(Refined), oldDecay: true)));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void LoudProfile_ShowsInTheGenerator_AndPassesTheProofs(string name)
    {
        var (build, ruin) = Cases[name];
        var before = With(_ => new LookProfile(), () => build(Refined));
        var after = With(_ => Loud, () => build(Refined));
        before = after.Grid.H > before.Grid.H ? before.Raised(after.Grid.H) : before; // an outpost's look needs two rows more
        Assert.NotEmpty(StructureLookProof.Changed(before, after));
        Assert.Empty(StructureLookProof.OnlyTheLookDiffers(before, after));
        if (!ruin)
        {
            Assert.Empty(StructureLookProof.WaysStay(before, after));
            Assert.Empty(StructureLookProof.DoorsStay(before, after));
            Assert.Empty(StructureLookProof.AirStays(before, after));
            Assert.Empty(StructureLookProof.NothingHangs(before, after, buried: name == "vault"));
            Assert.Empty(StructureLookProof.NoLonelySlope(before, after));
        }
    }

    [Fact]
    public void SourceBuiltWithoutTheLook_IsPlain_InEveryGeneration()
    {
        foreach (var source in StructureSources.All)
        {
            ulong Hash(int generation) => With(null, () => source.Build(new StructureBuildRequest(Content, 3) { Surface = "grass", Generation = generation }), oldDecay: true)
                .ContentHash();
            Assert.True(Hash(Before) == Hash(Refined), $"'{source.Key}' has a look nobody asked for");
        }
    }

    /// <summary>The whole chain with a profile of its own: a village from code, without a module.</summary>
    [Fact]
    public void VillageFromCode_HasCutRoofs_InTheRefinedGeneration()
    {
        var surfaces = new[] { "stone", "ice", "basalt" };
        var changed = new List<int>();
        for (int seed = 1; seed <= 30; seed++)
        {
            LookView Build(int g) => LookView.Of(SettlementGenerator.Generate("village", false, seed, surfaces[seed % 3], Content, terrainGeneration: g));
            var (before, after) = (Build(Before), Build(Refined));
            Assert.Empty(StructureLookProof.All(before, after, LookProfiles.Whole("village")));
            changed.Add(StructureLookProof.Changed(before, after).Count);
        }

        _output.WriteLine("cells of the look in 30 villages from code: " + string.Join(" ", changed));
        Assert.True(changed.Min() >= 10 && changed.Count(c => c >= 40) >= 20, string.Join(" ", changed));
    }
}
