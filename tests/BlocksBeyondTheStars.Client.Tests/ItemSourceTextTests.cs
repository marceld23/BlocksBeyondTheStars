// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4845: the words of "where do I find this?" — under a missing ingredient and on an item's page.</summary>
public sealed class ItemSourceTextTests
{
    private const int Generation = int.MaxValue;

    private static readonly GameContent Content = TestContent.Shared;

    private static Localizer Loc(GameLocale locale) => new(locale, Table(locale), Table(GameLocale.English));

    private static Dictionary<string, string> Table(GameLocale locale)
        => ContentLoader.ParseLocaleTable(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", locale.Code() + ".json")));

    private static string Line(string item, string? here, GameLocale locale = GameLocale.English, int generation = Generation)
        => ItemSourceText.Line(Content, item, here is null ? null : Content.GetPlanet(here), generation, Loc(locale).Get);

    [Fact]
    public void OnAWorldThatHasTheOre_TheLineSaysHowDeepToDig()
    {
        Assert.Equal("Here: dig, from 4 blocks deep.", Line("iron_ore", "varied"));
        Assert.Equal("Here: dig, from 6 blocks deep.", Line("copper_ore", "varied"));
        Assert.Equal("Hier: graben, ab 6 Blöcken Tiefe.", Line("copper_ore", "varied", GameLocale.German));
        Assert.Equal("Here: right at the surface.", Line("sand", "desert"));
    }

    [Fact]
    public void OnAWorldWithoutTheOre_TheLineNamesWorldsThatHaveIt()
    {
        string titanium = Line("titanium_ore", "varied");
        Assert.StartsWith("No veins on this world. Found on: Metallic Asteroid (from 4 deep), Crystal Asteroid (from 4 deep) and ", titanium);
        Assert.EndsWith(" more. You need: Titanium Drill. Also: your ship's trade console, rocks in space (ship's laser), traders.", titanium);
        Assert.StartsWith("No veins on this world. Found on: Ice Planet (from 8 deep), ", Line("nickel_ore", "varied"));
        Assert.StartsWith("No veins on this world. Found on: Metallic Asteroid (from 34 deep), Crystal Asteroid (from 38 deep) and ", Line("neodymium_ore", "varied"));
        Assert.StartsWith("Keine Adern auf dieser Welt. Zu finden auf: Metallasteroid (ab Tiefe 4), ", Line("titanium_ore", "varied", GameLocale.German));
    }

    [Fact]
    public void AnOreTheStartingToolsDoNotBreak_NamesTheTool_AndKeepsTheOtherWays()
    {
        Assert.Equal("Here: dig, from 12 blocks deep. You need: Titanium Drill. Also: your ship's trade console, rocks in space (ship's laser), traders.", Line("titanium_ore", "lava"));
        Assert.StartsWith("Hier: graben, ab 12 Blöcken Tiefe. Du brauchst: Titanbohrer. Auch: ", Line("titanium_ore", "lava", GameLocale.German));
        var page = ItemSourceText.Page(Content, "titanium_ore", Content.GetPlanet("lava"), Generation, Loc(GameLocale.English).Get);
        Assert.Equal(3, page.Count);
        Assert.EndsWith("You need: Titanium Drill.", page[0]);
        Assert.EndsWith("You need: Titanium Drill.", page[1]);
        Assert.DoesNotContain(" more", page[2]); // the page names every way
        Assert.DoesNotContain("You need", Line("iron_ore", "varied"));
        Assert.DoesNotContain("You need", Line("nickel_ore", "varied"));
    }

    [Fact]
    public void Obsidian_IsNamedLikeAnOre()
    {
        Assert.Contains("Found on: Lava Planet, ", Line("obsidian", "varied"));
        Assert.StartsWith("Here: right at the surface. You need: Titanium Drill.", Line("obsidian", "lava"));
        Assert.DoesNotContain("Lava Planet", Line("obsidian", "varied", generation: OreSources.ObsidianGeneration - 1));
    }

    [Fact]
    public void Oil_IsOnlyPromisedWhereTheSaveHasIt()
    {
        Assert.StartsWith("Here: dig, from 40 blocks deep.", Line("oil", "varied"));
        Assert.DoesNotContain("Here", Line("oil", "varied", generation: WorldDescription.OilGeneration - 1));
    }

    [Fact]
    public void ALiquid_NamesThePump_NeverTheDrill()
    {
        Assert.Equal("Here: dig, from 40 blocks deep. You need: Fluid Pump.", Line("oil", "varied"));
        Assert.StartsWith("Found on: ", Line("oil", null));
        Assert.EndsWith(" more. You need: Fluid Pump.", Line("oil", null));
        var page = ItemSourceText.Page(Content, "oil", Content.GetPlanet("varied"), Generation, Loc(GameLocale.English).Get);
        Assert.Equal(2, page.Count(l => l.EndsWith("You need: Fluid Pump.", StringComparison.Ordinal)));
        Assert.Equal("Comes from: lakes and seas. You need: Fluid Pump. Also: traders.", Line("water", "varied")); // a trader's needs none
        Assert.Equal("Comes from: the ground. You need: Fluid Pump.", Line("lava", "varied"));
        Assert.Equal("Quellen: alte Ruinen. Du brauchst: Flüssigkeitspumpe.", Line("ressaw", "varied", GameLocale.German));

        // Whatever liquid comes next: one that gives something names the pump.
        var liquids = Content.Blocks.Values.Where(b => b.Liquid && b.Drops.Count > 0).SelectMany(b => b.Drops).Select(d => d.Item).ToList();
        Assert.Contains("oil", liquids);
        Assert.All(liquids, item => Assert.Contains("Fluid Pump", Line(item, "varied")));
    }

    [Fact]
    public void DataFragments_NameTheirNearestSource()
    {

        Assert.Equal("Comes from: buried data caches, traders, hostile machines and 3 more.", Line("data_fragment", "varied")); // three ways, never six
        Assert.StartsWith("Quellen: vergrabene Datenspeicher", Line("data_fragment", "varied", GameLocale.German));
    }

    [Fact]
    public void WhereOnePlantGivesAnItem_ThatPlantIsNamed()
    {
        Assert.EndsWith(" Also: Finger coral.", Line("salt", "varied"));
        Assert.EndsWith(" Auch: Fingerkoralle.", Line("salt", "varied", GameLocale.German));
        Assert.Equal("Comes from: Gasbloom, animals.", Line("toxic_gland", "varied"));
        Assert.StartsWith("Found on: ", Line("salt", "varied", generation: 61)); // no finger coral before generation 62 ...
        Assert.DoesNotContain("Also", Line("salt", "varied", generation: 61)); // ... and no other plant gives salt
        Assert.StartsWith("Comes from: plants and trees", Line("plant_fiber", "varied")); // many plants
        Assert.StartsWith("Comes from: plants and trees", Line("wood_log", "varied")); // a tree
        Assert.StartsWith("Comes from: plants and trees", Line("pumpkin", "varied")); // "Pumpkin comes from: Pumpkin" says nothing
    }

    [Fact]
    public void ALineUnderAnIngredient_StaysShort()
    {
        foreach (string item in Content.Items.Keys)
        {
            string german = Line(item, "varied", GameLocale.German);
            Assert.True(german.Length <= 230, $"{item} ({german.Length}): {german}");
        }
    }

    [Fact]
    public void InSpace_TheLineOnlyNamesWorlds()
    {
        Assert.StartsWith("Found on: Metallic Asteroid (from 4 deep), ", Line("titanium_ore", null));
        Assert.StartsWith("Comes from: ", Line("guardian_plate", null));
        Assert.Equal(string.Empty, Line("no_such_item", null));
    }

    [Fact]
    public void ASpecialWorld_IsNotGivenAway()
    {
        var names = Content.Planets.Values.Where(OreSources.IsSpecial).Select(p => Loc(GameLocale.English).Get(p.NameKey)).Distinct().ToList();
        foreach (string item in Content.Items.Keys)
        {
            foreach (string line in ItemSourceText.Page(Content, item, null, Generation, Loc(GameLocale.English).Get))
            {
                // Whole words: the moon Titan is not in "Titanium Drill".
                Assert.DoesNotContain(names, n => Regex.IsMatch(line, $@"\b{Regex.Escape(n)}\b", RegexOptions.None, TimeSpan.FromSeconds(1)));
            }
        }

        Assert.StartsWith("Only on very rare worlds.", Line("tainted_iron_ore", "varied"));
        Assert.Equal("Here: dig, from 2 blocks deep.", Line("tainted_iron_ore", "toxica_maxima")); // but who stands on it reads it
    }

    [Fact]
    public void AnOlderWorld_IsNotToldAboutVeinsItLacks()
    {
        Assert.StartsWith("Here: ", Line("quartz", "rocky"));
        const string missing = "Your saved world is from an older version and does not have this. A newly created world does.";
        Assert.Equal(missing, Line("quartz", "rocky", generation: 52));
        Assert.Equal(missing, Assert.Single(ItemSourceText.Page(Content, "quartz", Content.GetPlanet("rocky"), 52, Loc(GameLocale.English).Get)));
        Assert.StartsWith("Dein Spielstand ", Line("quartz", null, GameLocale.German, generation: 52));
        Assert.EndsWith("Also: treasure chests.", Line("obsidian", "varied", generation: 1)); // no fields yet, but other ways: no dead end
    }

    [Fact]
    public void EveryRawMaterial_HasALine_WithoutAGap_InBothLanguages()
    {
        var needed = Content.Recipes.Values.SelectMany(r => r.Inputs).Concat(Content.Blueprints.Values.SelectMany(b => b.UnlockCost))
            .Select(a => a.Item).Distinct().Where(i => Content.CraftDepth(i) == 0 || Content.Sources.IsRaw(i)).ToList();
        var lost = new List<string>();
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            foreach (string item in needed)
            {
                foreach (var (here, generation) in new (string?, int)[] { (null, Generation), ("varied", Generation), ("varied", 17), ("varied", 1) })
                {
                    string line = Line(item, here, locale, generation);
                    if (line.Length == 0)
                    {
                        lost.Add($"{item} (generation {generation})");
                        continue;
                    }

                    Assert.False(Regex.IsMatch(line, @"[\[\]{}]", RegexOptions.None, TimeSpan.FromSeconds(1)), $"{item}: {line}");
                }
            }
        }

        Assert.True(lost.Count == 0, "no line for: " + string.Join(", ", lost.Distinct()));
    }

    [Fact]
    public void TheSourceTexts_ExistInEnglishAndGerman()
    {
        var english = Table(GameLocale.English);
        var german = Table(GameLocale.German);
        var keys = english.Keys.Where(k => k.StartsWith("ui.where.", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(keys);
        Assert.All(keys, k => Assert.True(german.TryGetValue(k, out string? text) && text.Length > 0, k));
        Assert.Equal(keys.Count, german.Keys.Count(k => k.StartsWith("ui.where.", StringComparison.Ordinal)));
    }
}
