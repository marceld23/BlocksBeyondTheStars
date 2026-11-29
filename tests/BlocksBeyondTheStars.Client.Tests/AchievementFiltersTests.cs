// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4114 (Marcel, 2026-11-29: "under Logbook → Achievements the bar shows only 'All', the categories and filters are
/// missing"): the tab had no case in the menu's sidebar. Now All / To do / Done and every category with its tally filter the
/// list, and a picked achievement shows its details and reward. The filter is Unity-free (<see cref="AchievementFilters"/>);
/// the menu's wiring is guarded as source text (the scripts cannot load headless).
/// </summary>
public sealed class AchievementFiltersTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static Dictionary<string, string> Locale(string code)
        => JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", code + ".json")))!;

    [Theory]
    [InlineData(AchievementFilters.All, "mining", false, true)]
    [InlineData(AchievementFilters.All, "mining", true, true)]
    [InlineData(AchievementFilters.Open, "mining", false, true)]
    [InlineData(AchievementFilters.Open, "mining", true, false)]
    [InlineData(AchievementFilters.Done, "story", true, true)]
    [InlineData(AchievementFilters.Done, "story", false, false)]
    [InlineData("cat:mining", "mining", false, true)]
    [InlineData("cat:mining", "mining", true, true)]
    [InlineData("cat:mining", "building", false, false)]
    [InlineData("cat:", null, false, true)]           // no category: the "" group
    [InlineData("something-else", "mining", true, true)] // an unknown filter shows everything
    [InlineData(null, "mining", false, true)]
    public void AFilter_ShowsWhatItNames(string? filter, string? category, bool earned, bool shown)
        => Assert.Equal(shown, AchievementFilters.Matches(filter, category, earned));

    [Fact]
    public void TheCategories_AreTalliedInTheDataOrder()
    {
        var achievements = new (string?, bool)[]
        {
            ("mining", true), ("mining", false), ("building", false), ("mining", true), (null, false), ("festival", true),
        };
        var t = AchievementFilters.Tally(achievements);
        Assert.Equal(new[] { "mining", "building", "", "festival" }, t.Select(c => c.Category));
        Assert.Equal(new[] { 2, 0, 0, 1 }, t.Select(c => c.Done));
        Assert.Equal(new[] { 3, 1, 1, 1 }, t.Select(c => c.Total));

        Assert.True(AchievementFilters.IsOffered(AchievementFilters.All, t));
        Assert.True(AchievementFilters.IsOffered(AchievementFilters.Open, t));
        Assert.True(AchievementFilters.IsOffered(AchievementFilters.Done, t));
        Assert.True(AchievementFilters.IsOffered(AchievementFilters.ForCategory("festival"), t));
        Assert.False(AchievementFilters.IsOffered(AchievementFilters.ForCategory("survival"), t)); // not in this list
        Assert.False(AchievementFilters.IsOffered("personal", t)); // another tab's page falls back to All
        Assert.StartsWith("head:", AchievementFilters.CategoriesHeading, StringComparison.Ordinal); // a heading, not selectable
    }

    /// <summary>The real data: every category has its name in English and German, and the bar would offer each one.</summary>
    [Fact]
    public void EveryCategoryOfTheData_HasAName_AndAnEntry()
    {
        var tallies = AchievementFilters.Tally(Content.Achievements.Select(a => ((string?)a.Category, false)));
        Assert.True(tallies.Count >= 8, $"{tallies.Count} categories");
        Assert.Equal(Content.Achievements.Count, tallies.Sum(t => t.Total));
        var en = Locale("en");
        var de = Locale("de");
        foreach (var t in tallies)
        {
            Assert.False(string.IsNullOrEmpty(t.Category), "every achievement names its category");
            Assert.True(en.ContainsKey("achv.category." + t.Category), $"en: achv.category.{t.Category}");
            Assert.True(de.ContainsKey("achv.category." + t.Category), $"de: achv.category.{t.Category}");
            Assert.True(AchievementFilters.IsOffered(AchievementFilters.ForCategory(t.Category), tallies));
        }

        // The detail pane names the reward from the client's own content (AchievementRewardText.RewardsOf); the few without
        // one (the first build, the first craft, graduating the tutorial) simply show no reward block.
        Assert.True(Content.Achievements.Count(a => AchievementRewardText.RewardsOf(Content, a.Key).Count > 0) > Content.Achievements.Count / 2);
    }

    [Fact]
    public void TheMenu_UsesTheFilters_AndShowsThePickedAchievement()
    {
        string menu = Script("CraftingTechShipUI.cs");
        Assert.Contains("case Mode.Achievements: AddAchievementCategories(list); break;", menu);
        Assert.Contains("case Mode.Achievements: y = DetailAchievement(); break;", menu);
        Assert.Contains("L(PickHintKey())", menu);

        string tab = Script("CraftingTechShipUI.Achievements.cs");
        Assert.Contains("AchievementFilters.Matches(_category, a.Category, a.Earned)", tab);
        Assert.Contains("if (everything)", tab); // the Progress block only under All
        Assert.Contains("_selected = key;", tab); // a row picks its achievement
        Assert.Contains("AchievementRewardText.RewardsOf(Game?.Content, key)", tab);

        // The category pictures name real items.
        var items = Regex.Matches(tab, "ItemIconPrefix \\+ \"(?<item>[a-z_]+)\\|", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1))
            .Select(m => m.Groups["item"].Value).ToList();
        Assert.NotEmpty(items);
        Assert.All(items, i => Assert.NotNull(Content.GetItem(i)));

        // The new texts exist in all 14 languages.
        foreach (var code in new[] { "en", "de", "es", "fr", "it", "ja", "ko", "nl", "pl", "pt", "ru", "tr", "uk", "zh" })
        {
            var loc = Locale(code);
            foreach (var key in new[] { "ui.achv.filter_open", "ui.achv.categories", "ui.achv.pick", "ui.achv.reward", "ui.achv.none_here" })
            {
                Assert.True(loc.ContainsKey(key) && loc[key].Length > 0, $"{code}: {key}");
            }
        }
    }
}
