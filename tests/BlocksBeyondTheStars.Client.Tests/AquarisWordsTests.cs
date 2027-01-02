// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Shared.Content;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4925: what the woken Grand Technician and its people are called is a surprise — no text of the game has the words, except
/// what a player reads from its naming on, and the gear of its plans, which every list hides until the plan is known. And the
/// Codex page that comes with the name.
/// </summary>
public sealed class AquarisWordsTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly string[] Nobody = Array.Empty<string>();

    /// <summary>What a player reads from the naming on: the lines that say it, the page, the air beside it, the armour worn.</summary>
    private static readonly string[] AfterTheNaming =
    {
        "npc.aquaris.name", "dlg.aquaris_name.r_self", "dlg.aquaris_name.vega", "dlg.aquaris_name.r_you",
        "civ.grosstechniker.codex.aquaris.title", "civ.grosstechniker.codex.aquaris.text", "ui.hud.aquaris_air", "ui.suit.status_aquaris",
    };

    [Theory]
    [InlineData("en.json", "The Watch")]
    [InlineData("de.json", "Die Wache")]
    public void NoTextBeforeTheNaming_HasTheWordOrTheName(string file, string name)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", file)),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var found = doc.RootElement.EnumerateObject()
            .Where(e => e.Value.ValueKind == JsonValueKind.String && Says(e.Value.GetString()!, name))
            .Select(e => e.Name)
            .ToList();
        Assert.Contains("npc.aquaris.name", found);
        Assert.Empty(found.Where(key => !AfterTheNaming.Contains(key) && !HiddenThing(key)));
    }

    private static bool Says(string text, string name)
        => text.Contains(name, StringComparison.Ordinal)
           || text.Replace("quarium", string.Empty, StringComparison.Ordinal).Contains("quari", StringComparison.OrdinalIgnoreCase);

    /// <summary>The name or the description of an item or a blueprint no list shows to a player who does not know the plan.</summary>
    private static bool HiddenThing(string key)
    {
        string[] parts = key.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        return parts[0] switch
        {
            "item" => Content.GetItem(parts[1]) is not null && !HiddenBlueprints.IsItemShown(parts[1], Content, Nobody, Nobody),
            "blueprint" => Content.Blueprints.TryGetValue(parts[1], out var plan) && !HiddenBlueprints.IsShown(plan, Nobody, Nobody),
            _ => false,
        };
    }

    [Fact]
    public void TheLanguageMemory_IsInNoList_UntilItsPlanIsNoted()
    {
        const string key = AquarisMemory;
        Assert.False(HiddenBlueprints.IsShown(Content.Blueprints[key], Nobody, Nobody));
        Assert.False(HiddenBlueprints.IsRecipeShown(Content.GetRecipe(key)!, Content, Nobody, Nobody));
        Assert.False(HiddenBlueprints.IsItemShown(key, Content, Nobody, Nobody));
        Assert.True(HiddenBlueprints.IsItemShown(key, Content, new[] { key }, Nobody));
    }

    private const string AquarisMemory = "language_memory";

    /// <summary>The line before the trade window stays as long as it takes to read; the quartermaster's jobs open as quickly as ever.</summary>
    [Fact]
    public void TheLineBeforeTheTradeWindow_StaysAsLongAsItTakesToRead()
    {
        foreach (var locale in new[] { Shared.Localization.GameLocale.English, Shared.Localization.GameLocale.German })
        {
            string line = Content.CreateLocalizer(locale).Get("dlg.aquaris_name.r_plans");
            Assert.InRange(DialogReadTime.BeforeTrade(line), 4.5f, DialogReadTime.Longest);
        }

        Assert.Equal(DialogReadTime.Short, DialogReadTime.BeforeTrade("Here!"));
        Assert.Equal(DialogReadTime.Short, DialogReadTime.BeforeTrade(null));
        Assert.Equal(DialogReadTime.Longest, DialogReadTime.BeforeTrade(new string('x', 900)));

        string panel = ClientTestPaths.ScriptPartsText("NpcDialogUi");
        Assert.Contains("CloseAfterLine(DialogReadTime.BeforeTrade(m.Text))", panel, StringComparison.Ordinal);
        Assert.Contains("CloseAfterLine(DialogReadTime.Short)", panel, StringComparison.Ordinal);
    }

    /// <summary>The three places that print a system's name ask whether the NAME is known; what shows the worlds still asks whether
    /// the player has been there.</summary>
    [Fact]
    public void TheStarMaps_ShowTheNameOfASystemARumourNamed()
    {
        Assert.Contains("string name = Game.KnowsSystemName(sys.Id) ||", ClientTestPaths.ScriptPartsText("CraftingTechShipUI"), StringComparison.Ordinal);
        Assert.Contains("DisplayName(sys.Shown(), game.KnowsSystemName(sys.Id),", ClientTestPaths.ScriptPartsText("GalaxyChartStars"), StringComparison.Ordinal);
        Assert.Contains("DisplayName(sys.Shown(), Game.KnowsSystemName(sys.Id),", ClientTestPaths.ScriptPartsText("SpaceMap"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheCodexGetsAPageOfItsOwn_AndTheOldPageStaysAsItWas()
    {
        var texts = Content.CreateLocalizer(Shared.Localization.GameLocale.English);
        string? Text(string key) => texts.Get(key) is { } s && s != key ? s : null;
        const string page = "civ:grosstechniker:aquaris";
        Assert.Equal(CivilizationText.CodexGroup, CivilizationText.CodexKind(page));
        var line = CivilizationText.CodexLine(page, "recorded elsewhere", Content, Text);
        Assert.Equal(("The Aquaris", texts.Get("civ.grosstechniker.codex.aquaris.text")), line);
        Assert.Contains("The Aquaris", CivilizationText.NewDiscoveryLine(page, null, Content, Text), StringComparison.Ordinal);

        var old = CivilizationText.CodexLine("civ:grosstechniker", null, Content, Text);
        Assert.Equal((texts.Get("civ.grosstechniker.codex.title"), texts.Get("civ.grosstechniker.codex.text")), old);

        // A page this client does not know (a newer server): the recorded name, no text.
        Assert.Equal(("A page", string.Empty), CivilizationText.CodexLine("civ:grosstechniker:later", "A page", Content, Text));
    }
}
