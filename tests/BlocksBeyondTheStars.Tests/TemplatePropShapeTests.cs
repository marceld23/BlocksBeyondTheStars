// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration.Sources;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4026: the battleship's and the ark's rugs stood in their cabins as full carpet cubes — the ship scripts wrote
/// <c>Mat("rug")</c> without a shape, and the landmark stamp places a cell's shape exactly as the template gives it (it
/// never applies <see cref="PropShapes.DefaultPlaceShape"/>, which a player's placement does). This test reads the shipped
/// giant ships and landmarks: a prop with a placement form of its own (rug → sheet, flower pot → pot, stretcher → table, …)
/// never sits in a template as a plain cube, except for the few cells listed in <see cref="Exceptions"/>.
/// #4462: the settlement templates too — the city services' and city buildings' flower pots (supermarket, town hall,
/// pharmacy, garage and the Earth districts that paste them) stood as dirt-filled cubes: the settlement stamp writes a
/// cell's shape exactly as the template gives it, like the landmark stamp.
/// </summary>
public sealed class TemplatePropShapeTests
{
    private static readonly Lazy<GameContent> Shipped = new(() => TestContent.Shared);

    /// <summary>The (template key, block key) pairs allowed to carry a prop as a plain cube on purpose.</summary>
    private static readonly HashSet<(string Template, string Block)> Exceptions = new()
    {
        // The carrier's rec room lays its rug INTO the floor row (tools/giant_ships/carrier.py `_rec`): an inlaid
        // carpet, flush with the floor around it — a sheet there would leave a hole under a thin plate.
        ("carrier", "rug"),
    };

    /// <summary>Block keys exempt in every template: a cube bed is the giant wrecks' authored "short bed" marker, which the
    /// abandoned-bed pass (<c>AbandonedBeds.Apply</c>, docs/developer/GIANT_SHIPS.md §4) turns into a two-cell bed laid out
    /// in the room — the script cannot know which way the foot fits. Old worlds keep the cube on purpose (AbandonedBedTests).
    /// A cube ladder is drawn by its key: the mesher hangs its plate on the first wall beside it (#803,
    /// <see cref="PropShapes.DeriveLadderMount"/>'s heuristic), so a template ladder never shows as a cube.</summary>
    private static readonly HashSet<string> AnyTemplate = new(StringComparer.Ordinal) { "bed", "ladder" };

    private static IEnumerable<StructureTemplate> Templates()
        => Shipped.Value.GiantShips.Concat(Shipped.Value.Landmarks).Concat(Shipped.Value.SettlementTemplates);

    [Fact]
    public void NoShippedGiantShipLandmarkOrSettlement_PlacesAPropWithAFormOfItsOwn_AsAPlainCube()
    {
        var offenders = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int props = 0;
        foreach (var t in Templates())
        {
            TemplateBody.ForEachPlain(t, p =>
            {
                if (p.Cavity || p.Air || string.IsNullOrEmpty(p.Id) || PropShapes.DefaultPlaceShape(p.Id) == 0)
                {
                    return;
                }

                props++;
                if (ShapeCode.ShapeOf(p.Shape) == 0 && !AnyTemplate.Contains(p.Id) && !Exceptions.Contains((t.Key, p.Id)))
                {
                    string key = $"{t.Key}: {p.Id}";
                    offenders[key] = offenders.TryGetValue(key, out int n) ? n + 1 : 1;
                }
            });
        }

        Assert.True(props > 0, "no prop at all in the shipped templates — the scan reads nothing");
        Assert.True(offenders.Count == 0,
            "props stamped as plain cubes (give them their place shape in the generator script and regenerate): "
            + string.Join(", ", offenders.Select(kv => $"{kv.Key} ×{kv.Value}")));
    }

    [Fact]
    public void TheBattleshipsAndTheArksRugs_LieFlat_AndTheirFlowerPotsArePots()
    {
        foreach (string key in new[] { "battleship", "ark" })
        {
            var ship = Shipped.Value.GetGiantShip(key);
            Assert.NotNull(ship);
            var rugs = new List<int>();
            TemplateBody.ForEachPlain(ship!, p =>
            {
                if (p.Id == "rug")
                {
                    rugs.Add(ShapeCode.ShapeOf(p.Shape));
                }
            });
            Assert.NotEmpty(rugs);
            Assert.All(rugs, s => Assert.Equal((int)BlockShape.Sheet, s));
        }

        var pots = new List<int>();
        TemplateBody.ForEachPlain(Shipped.Value.GetGiantShip("ark")!, p =>
        {
            if (p.Id == "flower_pot")
            {
                pots.Add(ShapeCode.ShapeOf(p.Shape));
            }
        });
        Assert.NotEmpty(pots);
        Assert.All(pots, s => Assert.Equal((int)BlockShape.Pot, s));
    }

    [Theory]
    [InlineData("city_supermarket_1")]
    [InlineData("city_town_hall_1")]
    [InlineData("city_pharmacy_1")]
    [InlineData("city_garage_1")]
    [InlineData("earth_civic_square_1")]
    [InlineData("earth_pharmacy_1")]
    [InlineData("earth_garage_1")]
    public void TheCityBuildingsFlowerPots_ArePots(string key)
    {
        var template = Shipped.Value.SettlementTemplates.FirstOrDefault(t => t.Key == key);
        Assert.NotNull(template);
        var pots = new List<int>();
        TemplateBody.ForEachPlain(template!, p =>
        {
            if (p.Id == "flower_pot")
            {
                pots.Add(ShapeCode.ShapeOf(p.Shape));
            }
        });
        Assert.NotEmpty(pots);
        Assert.All(pots, s => Assert.Equal((int)BlockShape.Pot, s));
    }

    /// <summary>Sources whose cube beds the server turns into real ones while it stamps them (#4701, #1941).</summary>
    private static readonly HashSet<string> FormsItsBedsLater = new(StringComparer.Ordinal) { "wreck" };

    public static TheoryData<string> CodeBuiltSources()
    {
        var data = new TheoryData<string>();
        foreach (var source in StructureSources.All)
        {
            data.Add(source.Key);
        }

        return data;
    }

    /// <summary>#4721: the same for what is built in code. A lodge in the wild gave its beds, table and bench their form and forgot
    /// the campfire, which stood as a cube with the fire's picture on every side; the templates above could not show it.</summary>
    [Theory]
    [MemberData(nameof(CodeBuiltSources))]
    public void NoStructureBuiltInCode_PlacesAPropAsAPlainCube(string key)
    {
        var content = Shipped.Value;
        var source = StructureSources.Get(key)!;
        var requests = new List<(string Name, StructureBuildRequest Request)>();
        foreach (long seed in new[] { 20_261_227L, -987_654_321_987L, 0x5EED_1234_ABCDL })
        {
            requests.Add(($"seed {seed}", new StructureBuildRequest(content, seed)));
        }

        foreach (var parameter in source.GetParams(content).Where(p => p.Type == StructureParamType.Choice && p.Options.Count <= 16))
        {
            foreach (var option in parameter.Options)
            {
                requests.Add(($"{parameter.Key}={option}", new StructureBuildRequest(content, 20_261_227L)
                {
                    Params = new Dictionary<string, string> { [parameter.Key] = option.ToString()! },
                }));
            }
        }

        var offenders = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (name, request) in requests)
        {
            var built = source.Build(request);
            for (int i = 0; i < built.Blocks.Length; i++)
            {
                string? id = built.Blocks[i] == 0 ? null : content.BlockById(new BlockId(built.Blocks[i]))?.Key;
                if (id is null or "ladder" || PropShapes.DefaultPlaceShape(id) == 0 || (id == "bed" && FormsItsBedsLater.Contains(key)))
                {
                    continue;
                }

                int z = i % built.Length, y = i / built.Length % built.Height, x = i / built.Length / built.Height;
                if (ShapeCode.ShapeOf(built.GetShape(x, y, z)) == 0)
                {
                    offenders.Add($"{id} ({name})");
                }
            }
        }

        Assert.True(offenders.Count == 0, $"{key} stamps props as plain cubes: " + string.Join(", ", offenders));
    }

    [Fact]
    public void TheExceptionList_StillNamesSomethingReal()
    {
        foreach (var (template, block) in Exceptions)
        {
            var t = Templates().FirstOrDefault(x => x.Key == template);
            Assert.NotNull(t);
            bool found = false;
            TemplateBody.ForEachPlain(t!, p => found |= p.Id == block && ShapeCode.ShapeOf(p.Shape) == 0);
            Assert.True(found, $"exception ({template}, {block}) no longer matches any cube cell — drop it from the list");
        }
    }
}
