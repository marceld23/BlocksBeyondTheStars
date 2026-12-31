// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4867: <c>data/guided_path.json</c> gives every blueprint one place along the story, and that place makes sense.</summary>
public sealed class GuidedPathDataTests
{
    private static readonly JsonDocumentOptions Lenient = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly GameContent _c = TestContent.Shared;

    private GuidedPathDefinition Path => _c.GuidedPath;

    [Fact]
    public void EveryBlueprint_StandsInExactlyOnePlace()
    {
        var placed = Path.Sections.SelectMany(s => s.Gear.Concat(s.Gifts))
            .Concat(Path.Quests.SelectMany(q => q.Blueprints))
            .Concat(Path.Themes.SelectMany(t => t.Blueprints))
            .Concat(Path.Secret).ToList();

        Assert.Empty(_c.Blueprints.Keys.Except(placed)); // a new blueprint needs a place: pick a theme
        Assert.Empty(placed.Except(_c.Blueprints.Keys));
        Assert.Empty(placed.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    [Fact]
    public void SecretIsExactlyTheHiddenBlueprints()
        => Assert.Equal(
            _c.Blueprints.Values.Where(b => b.HiddenUntil.Length > 0).Select(b => b.Key).OrderBy(k => k, StringComparer.Ordinal),
            Path.Secret.OrderBy(k => k, StringComparer.Ordinal));

    /// <summary>Recommended gear can always be researched: what it builds on comes before it. The one exception waits for a
    /// project and is only shown once that prerequisite is known.</summary>
    [Fact]
    public void GearNeverStandsBeforeItsPrerequisite()
    {
        var before = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in Path.Sections)
        {
            before.UnionWith(section.Gifts);
            foreach (string key in section.Gear)
            {
                if (key != "ion_pulse")
                {
                    Assert.All(_c.GetBlueprint(key)!.Prerequisites, p => Assert.True(before.Contains(p), $"{key} needs {p} first"));
                }

                before.Add(key);
            }
        }
    }

    /// <summary>Every chapter of VEGA's story lies in one section, in the story's order, and every order is a mission of its
    /// own section's chapter.</summary>
    [Fact]
    public void SectionsFollowTheStory()
    {
        using var story = JsonDocument.Parse(File.ReadAllText(PackFile("vega_protocol")), Lenient);
        var chapters = story.RootElement.GetProperty("chapters").EnumerateArray().ToList();
        Assert.Equal(chapters.Select(c => c.GetProperty("id").GetString()), Path.Sections.SelectMany(s => s.Chapters));

        foreach (var section in Path.Sections.Where(s => s.Order is not null))
        {
            string inChapters = string.Concat(chapters.Where(c => section.Chapters.Contains(c.GetProperty("id").GetString()!))
                .Select(c => c.GetRawText()));
            Assert.Contains($"\"{section.Order}\"", inChapters, StringComparison.Ordinal);
        }
    }

    /// <summary>Each mission of the crystal workshop gets exactly the blueprint it asks for.</summary>
    [Fact]
    public void WorkshopOrders_GiveTheBlueprintTheirMissionRequires()
    {
        var quest = Path.Quests.Single(q => q.Orders.Count > 0);
        Assert.Equal(quest.Blueprints, quest.Orders.Select(o => o.Gives));
        Assert.Equal(
            _c.Missions.Values.Where(m => m.ChainId == "crystal_workshop").OrderBy(m => m.Step).Select(m => m.Id),
            quest.Orders.Select(o => o.Mission));
        var known = new HashSet<string>(quest.StartGifts, StringComparer.Ordinal);
        foreach (var order in quest.Orders)
        {
            Assert.Equal(_c.Missions[order.Mission].RequiresBlueprint, order.Gives);
            known.Add(order.Gives);
            Assert.All(order.Build, r => Assert.True(
                string.IsNullOrEmpty(_c.GetRecipe(r)!.RequiredBlueprint) || known.Contains(_c.GetRecipe(r)!.RequiredBlueprint!), order.Mission + ": " + r));
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void ThemesHaveNames(string language)
    {
        using var texts = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(TestPaths.DataDir(), "locales", language + ".json")), Lenient);
        Assert.All(Path.Themes, t => Assert.True(texts.RootElement.TryGetProperty("path.theme." + t.Id, out _), t.Id));
    }

    private static string PackFile(string pack) => System.IO.Path.Combine(TestPaths.DataDir(), "stories", pack, "story.json");
}
