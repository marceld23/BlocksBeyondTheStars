// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4820: a structure source asked for the look builds what its generator builds in a world of the same generation: nothing new in the
/// generation before, the look from the refined one on. Asked for nothing it stays plain, which is what the editor's Generate relies on.
/// </summary>
public sealed class StructureSourceLookTests
{
    private const int Refined = WorldDescription.RefinedStructuresGeneration;
    private const long Seed = 11;

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    /// <summary>A generator as a world of a generation calls it.</summary>
    private static readonly Dictionary<string, (string Settings, Func<int, BuiltStructure> Build)> Generators = new()
    {
        ["settlement"] = ("tier=village", g => Of(SettlementGenerator.Generate("village", false, Seed, "stone", Content, Content.SettlementModulesFor(new List<string>(), null),
            new WorldDescription().SettlementTemplateUse.Probability(), new List<string>(), terrainGeneration: g))),
        ["fallen_ruin"] = ("tier=town", g => Of(SettlementGenerator.Generate("town", ruined: true, Seed, "stone", Content, terrainGeneration: g))),
        ["monument"] = ("archetype=ziggurat", g => Of(MonumentGenerator.Generate("ziggurat", Seed, "stone", Content,
            new Random(unchecked((int)(Seed ^ (Seed >> 32)))).NextDouble() < 0.35, g, airless: false))),
        ["bandit_camp"] = (string.Empty, g => Of(BanditCampGenerator.Generate(Seed, "stone", Content, g))),
        ["lodge"] = ("alien=yes", g => Of(LodgeGenerator.Generate(Seed, Content.Lodges[0].Yard, "stone", new List<string>(), true, Content, terrainGeneration: g))),
        ["sps_lab"] = (string.Empty, g => Of(SpsLabGenerator.Generate(Seed, "stone", Content, g))),
        ["factory"] = ("machines=4", g => Of(FactoryGenerator.Generate(Seed, 4, Content, g))),
        ["rail_station"] = ("heading=2", g => Of(RailStationGenerator.Generate(2, Content, g))),
        ["rail_ruin"] = ("heading=3", g => Of(RailRuinGenerator.Generate(Seed, 3, "stone", Content, g))),
        ["landmark"] = ("template=porta_nigra", g => Of(LandmarkGenerator.Build(Content.LandmarkByKey("porta_nigra")!, Seed, 0, Content, "stone", null,
            LandmarkGenerator.RuinRevisionFor(g), StructureLook.For(g)).Structure)),
        ["station"] = ("tier=large", g => BuiltConvert.FromStation("station", StationGenerator.Generate("large", Seed, Content, g))),
        ["station_kit"] = (string.Empty, g => BuiltConvert.FromStation("station", StationKitComposer.Compose(FirstStationKit,
            key => Content.TemplateByKey(StructureKit.KindStation, key), Seed, Content, out _, out _, terrainGeneration: g)!)),
        ["ancient_ruin"] = (string.Empty, AncientRuin),
        ["pioneer_outpost"] = (string.Empty, g => Of(PioneerOutpostGenerator.Generate(Seed, "stone", Content, terrainGeneration: g).Structure)),
    };

    private static StructureKit FirstStationKit
        => Content.KitByKey(StructureSources.Get("station_kit")!.GetParams(Content).First(p => p.Key == "kit").Default)!;

    /// <summary>The sources that stay plain in every generation (their structures keep the look they were built with).</summary>
    private static readonly string[] Plain = { "wreck", "text_tablet", "derelict", "hunter_camp", "guardian_giant" };

    public static IEnumerable<object[]> Compared => Generators.Keys.Select(k => new object[] { k });

    public static IEnumerable<object[]> All => StructureSources.All.Select(s => new object[] { s.Key });

    private static BuiltStructure Of(SettlementStructure s) => BuiltConvert.FromSettlement("test", s);

    private static BuiltStructure AncientRuin(int generation)
    {
        var kit = Content.KitByKey("ruin_gds_1")!;
        Assert.True(CityLayoutSpec.TryParse(CityLayoutSpec.FromKit(kit).Serialize(), out var spec));
        var (i, j) = AncientRuinGenerator.EntranceCrossings(spec).OrderBy(c => StableHashing.Unit($"gds_ruin:cross:{c.I}:{c.J}", Seed)).First();
        var layout = AncientRuinGenerator.Compose(Seed, Content, spec, kit, Pool, new List<string>(), i, j, terrainGeneration: generation);
        var b = new BuiltStructure("test", layout.Width, layout.Height, layout.Length, 0);
        BuiltConvert.CopyGrid(b, layout.Width, layout.Height, layout.Length, 0, layout.Get, layout.GetModifier, layout.GetShape);
        return b;
    }

    private static BuiltStructure Source(string key, string settings, int generation, bool look)
    {
        var source = StructureSources.Get(key)!;
        Assert.True(StructureSources.TryParseParams(source, Content, settings, out var values, out string error), error);
        return source.Build(new StructureBuildRequest(Content, Seed) { Params = values, Generation = generation, Look = look });
    }

    [Theory]
    [MemberData(nameof(Compared))]
    public void SourceWithTheLook_IsItsGenerator_BeforeAndInTheRefinedGeneration(string key)
    {
        var (settings, build) = Generators[key];
        foreach (int generation in new[] { Refined - 1, Refined })
        {
            var expected = build(generation);
            var actual = Source(key, settings, generation, look: true);
            int shift = key is "ancient_ruin" or "pioneer_outpost" ? actual.GroundRow : 0; // they begin below the floor row
            Assert.Equal(expected.Width, actual.Width);
            for (int x = 0; x < expected.Width; x++)
                for (int y = 0; y < expected.Height; y++)
                    for (int z = 0; z < expected.Length; z++)
                    {
                        if (expected.Get(x, y, z) != actual.Get(x, y + shift, z) || expected.GetShape(x, y, z) != actual.GetShape(x, y + shift, z)
                            || expected.GetModifier(x, y, z) != actual.GetModifier(x, y + shift, z))
                        {
                            Assert.Fail($"{key} of generation {generation}: cell ({x},{y},{z}) differs from the generator's");
                        }
                    }
        }
    }

    [Theory]
    [MemberData(nameof(All))]
    public void EverySource_ShowsTheLookOnlyWhenAsked_AndOnlyInTheRefinedGeneration(string key)
    {
        ulong plain = Source(key, string.Empty, Refined, look: false).ContentHash();
        Assert.Equal(Source(key, string.Empty, Refined - 1, look: false).ContentHash(), Source(key, string.Empty, Refined - 1, look: true).ContentHash());
        Assert.Equal(!Plain.Contains(key), plain != Source(key, string.Empty, Refined, look: true).ContentHash());
    }
}
