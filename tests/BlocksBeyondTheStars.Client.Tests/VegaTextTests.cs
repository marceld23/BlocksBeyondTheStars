// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The logic behind VEGA's speech-panel paging (#736) and the re-readable tips log (#737): pages must
/// never lose a character of the line, and the milestone → locale-key mapping must cover every id the
/// server persists — including the irregular bandit briefing.
/// </summary>
public sealed class VegaTextTests
{
    // ---- Compose (#2363 / #2364): key glyphs before the format, a format that never throws ----

    private static string Glyph(string action) => action switch
    {
        "FlightMap" => "M",
        "FlightAutopilot" => "F",
        "ToggleLamp" => "L",
        _ => action,
    };

    [Fact]
    public void Compose_ExpandsKeyTokens_BeforeFillingTheArgument()
    {
        // The 2026.10.8 line that threw FormatException out of the poll for every pilot in space (Hadewin's crash report).
        const string line = "A debris field, {0}, drifts somewhere in this system. Open the map with {key:FlightMap}, click it, then press {key:FlightAutopilot}.";
        Assert.Equal(
            "A debris field, Likorn, drifts somewhere in this system. Open the map with M, click it, then press F.",
            VegaText.Compose(line, "Likorn", Glyph));
    }

    [Fact]
    public void Compose_FillsEveryPackedArgument()
    {
        string packed = "iron ore" + VegaText.ArgSeparator + "drill";
        Assert.Equal("iron ore — what you need for drill", VegaText.Compose("{0} — what you need for {1}", packed, Glyph));
    }

    [Fact]
    public void Compose_MalformedFormat_NeverThrows_ShowsTheExpandedLine()
    {
        // A damaged community translation: a brace that belongs to no token. The glyphs still resolve, the slot stays.
        Assert.Equal("Press { to open {0} with L", VegaText.Compose("Press { to open {0} with {key:ToggleLamp}", "x", Glyph));
    }

    [Fact]
    public void Compose_WithoutArgument_NeutralisesTheSlot_ForTheTipsLog()
    {
        Assert.Equal("The wreck … drifts here. Map: M", VegaText.Compose("The wreck {0} drifts here. Map: {key:FlightMap}", null, Glyph));
        Assert.Equal("Night falls. L.", VegaText.Compose("Night falls. {key:ToggleLamp}.", "ignored", Glyph));
        Assert.Equal(string.Empty, VegaText.Compose(null, "x", Glyph));
    }

    public static TheoryData<string> Locales()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(ClientTestPaths.DataDir(), "locales"), "*.json"))
        {
            data.Add(Path.GetFileNameWithoutExtension(file));
        }

        return data;
    }

    /// <summary>Every VEGA line in every language composes with an argument and leaves no brace behind — the test
    /// that would have caught <c>debris_signal</c> at PR time instead of in the crash inbox.</summary>
    [Theory]
    [MemberData(nameof(Locales))]
    public void EveryVegaLine_InEveryLocale_Composes(string code)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", code + ".json")));
        string args = string.Join(VegaText.ArgSeparator.ToString(), "a", "b", "c", "d");
        var bad = new List<string>();
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (!prop.Name.StartsWith("vega.", StringComparison.Ordinal) || prop.Value.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            // The loader fills the range tokens (#3206) before any line is shown — a token it does not know stays and fails here.
            string composed = VegaText.Compose(RangeTokens.Fill(prop.Value.GetString()!), args, a => "K");
            if (composed.Contains('{') || composed.Contains('}'))
            {
                bad.Add(prop.Name + " → " + composed);
            }
        }

        Assert.True(bad.Count == 0, $"{code}: VEGA lines that do not compose:\n" + string.Join("\n", bad));
    }

    // ---- PageRanges (#736): grouping wrapped lines into panel-height pages ----

    [Fact]
    public void ShortLine_IsOnePage()
    {
        var pages = VegaText.PageRanges(new[] { 0, 10 }, new[] { 26f, 26f }, 20, 116f);
        Assert.Single(pages);
        Assert.Equal((0, 20), pages[0]);
    }

    [Fact]
    public void LongLine_SplitsOnWrapBoundaries_AndCoversEveryCharacter()
    {
        // Six wrapped lines of 26 px against a 116 px box → 4 lines fit per page → pages of 4 + 2 lines.
        var starts = new[] { 0, 50, 100, 150, 200, 250 };
        var heights = Enumerable.Repeat(26f, 6).ToArray();
        var pages = VegaText.PageRanges(starts, heights, 300, 116f);

        Assert.Equal(2, pages.Count);
        Assert.Equal((0, 200), pages[0]);   // lines 0–3
        Assert.Equal((200, 100), pages[1]); // lines 4–5
        Assert.Equal(300, pages.Sum(p => p.Length)); // nothing truncated — the point of the fix
    }

    [Fact]
    public void PageBreaks_AlwaysLandOnLineStarts()
    {
        var starts = new[] { 0, 40, 80, 120, 160, 200, 240 };
        var heights = Enumerable.Repeat(30f, 7).ToArray();
        var pages = VegaText.PageRanges(starts, heights, 260, 100f); // 3 lines per page

        foreach (var (start, _) in pages)
        {
            Assert.Contains(start, starts);
        }

        Assert.Equal(3, pages.Count);
        Assert.Equal(260, pages.Sum(p => p.Length));
    }

    [Fact]
    public void LineTallerThanTheBox_StillGetsItsOwnPage()
    {
        // Degenerate but must not loop or drop text: every line exceeds maxHeight on its own.
        var pages = VegaText.PageRanges(new[] { 0, 100 }, new[] { 200f, 200f }, 180, 116f);
        Assert.Equal(2, pages.Count);
        Assert.Equal(180, pages.Sum(p => p.Length));
    }

    [Fact]
    public void EmptyText_YieldsNoPages()
        => Assert.Empty(VegaText.PageRanges(new[] { 0 }, new[] { 26f }, 0, 116f));

    [Fact]
    public void MissingLayoutInfo_FallsBackToASinglePage()
    {
        var pages = VegaText.PageRanges(System.Array.Empty<int>(), System.Array.Empty<float>(), 42, 116f);
        Assert.Single(pages);
        Assert.Equal((0, 42), pages[0]);
    }

    // ---- JournalKeys (#737): milestones → locale keys ----

    /// <summary>A two-chapter tutorial pack with start and done lines, for the journal mapping.</summary>
    private static BlocksBeyondTheStars.Shared.Story.StoryDefinition TinyTutorial() => new()
    {
        Id = "tut",
        Kind = BlocksBeyondTheStars.Shared.Story.StoryRegistry.KindTutorial,
        Chapters =
        {
            new BlocksBeyondTheStars.Shared.Story.StoryChapter
            {
                Id = "a",
                Steps =
                {
                    new BlocksBeyondTheStars.Shared.Story.StoryStep { Id = "a.1", Explain = { StartKey = "t.a1.start", DoneKey = "t.a1.done" } },
                    new BlocksBeyondTheStars.Shared.Story.StoryStep { Id = "a.2", Explain = { StartKey = "t.a2.start" } },
                },
            },
            new BlocksBeyondTheStars.Shared.Story.StoryChapter
            {
                Id = "b",
                Steps = { new BlocksBeyondTheStars.Shared.Story.StoryStep { Id = "b.1", Explain = { StartKey = "t.b1.start" } } },
            },
        },
    };

    [Fact]
    public void TheOldOnboardingKeys_AreNoLongerListed()
    {
        // #2469: the basic training is the tutorial pack — the client's copy of the old nine-stage chain is gone, and the
        // legacy keys the server keeps double-writing for older builds map to nothing here.
        var legacy = new[] { "mine", "craft", "eat", "scan", "unlock", "launch", "dock", "trade", "land" }
            .Select(id => "vega:stage:" + id).Append("vega:intro");
        Assert.Empty(VegaText.JournalKeys(legacy));
        Assert.Empty(VegaText.JournalKeys(legacy, new[] { TinyTutorial() }));
    }

    [Fact]
    public void TutorialSteps_AppearInThePacksOrder_WithTheirStartAndDoneLines()
    {
        var keys = VegaText.JournalKeys(new[] { "story:tut:step:b.1", "story:tut:step:a.1" }, new[] { TinyTutorial() });
        Assert.Equal(new[] { "t.a1.start", "t.a1.done", "t.b1.start" }, keys);
    }

    [Fact]
    public void SkippedSteps_AndOtherPacks_AreNotListed()
    {
        var side = TinyTutorial();
        side.Id = "side";
        side.Kind = BlocksBeyondTheStars.Shared.Story.StoryRegistry.KindSide;
        var keys = VegaText.JournalKeys(new[] { "story:tut:step:a.2:skipped", "story:side:step:a.1" }, new[] { TinyTutorial(), side });
        Assert.Empty(keys);
    }

    [Fact]
    public void TheShippedTutorialPack_MapsADoneStep_ToItsLine()
    {
        var content = TestContent.Shared;
        var keys = VegaText.JournalKeys(new[] { "story:tutorial:step:b3.1", "vega:hint:night" }, content.Stories.Values);
        Assert.Equal(new[] { "story.tutorial.b3.mine.start", "vega.hint.night" }, keys); // the lessons first, then the hints
    }

    [Fact]
    public void Hints_MapToHintKeys_WithWorldFlavourAndBanditBriefing()
    {
        var keys = VegaText.JournalKeys(new[]
        {
            "vega:hint:cold",
            "vega:hint:world:ice",
            "vega:hint:bandit_brief", // burned directly by the bandit system — irregular line key
        });

        Assert.Equal(new[] { "vega.hint.cold", "vega.hint.world.ice", "vega.brief.bandits" }, keys);
    }

    [Fact]
    public void UnknownHintIds_MapGenerically_SoFutureServerHintsSurvive()
    {
        var keys = VegaText.JournalKeys(new[] { "vega:hint:jetpack", "vega:hint:world:crystal" });
        Assert.Contains("vega.hint.jetpack", keys);
        Assert.Contains("vega.hint.world.crystal", keys);
    }

    [Fact]
    public void MemoryFragmentsAndForeignMilestones_AreExcluded()
    {
        var keys = VegaText.JournalKeys(new[] { "vega:mem:3", "story:vega_protocol:beat:1", "vega:hint:o2" }, new[] { TinyTutorial() });
        Assert.Equal(new[] { "vega.hint.o2" }, keys);
    }

    [Fact]
    public void Journal_IsDeterministic_AcrossSetOrderings()
    {
        var milestones = new[]
        {
            "vega:hint:night", "vega:hint:o2", "story:tut:step:b.1", "story:tut:step:a.2",
            "vega:intro", "vega:hint:world:ocean", "vega:hint:zz_future", "vega:hint:aa_future",
        };

        var forward = VegaText.JournalKeys(milestones, new[] { TinyTutorial() });
        var reversed = VegaText.JournalKeys(milestones.Reverse(), new[] { TinyTutorial() });
        Assert.Equal(forward, reversed);
    }

    // ---- #2469: the pseudo-action tokens and the lessons the tutorial covers ----

    [Fact]
    public void PseudoActions_AreKnown_AndHaveTouchLabelsInEnglishAndGerman()
    {
        foreach (string pseudo in new[] { "Move", "Look", "Jump", "Crouch", "Mine", "Place", "Scan", "Hotbar" })
        {
            Assert.True(VegaText.IsPseudoAction(pseudo), pseudo);
            Assert.NotNull(VegaText.TouchControlLabel(pseudo, key => key));
        }

        Assert.False(VegaText.IsPseudoAction("Interact")); // a real InputAction resolves through the enum
        Assert.Equal(VegaText.TouchHotbarLabel, VegaText.TouchControlLabel("Hotbar", key => key));
        Assert.Equal("ui.touch.mine", VegaText.TouchControlLabel("Scan", key => key)); // scanning is the MINE button's use
    }

    [Fact]
    public void TheFlightLessons_AreCoveredByTheTutorial_TheOthersStayClientLessons()
    {
        Assert.True(VegaText.LessonCoveredByTutorial("vega.hint.chart_waypoint"));
        Assert.True(VegaText.LessonCoveredByTutorial("vega.hint.ship_scanner"));
        Assert.True(VegaText.LessonCoveredByTutorial("vega.hint.ship_scan_hold"));
        Assert.True(VegaText.LessonCoveredByTutorial("vega.hint.anomaly_scan"));
        Assert.False(VegaText.LessonCoveredByTutorial("vega.hint.planet_card"));
        Assert.False(VegaText.LessonCoveredByTutorial("vega.hint.climb"));
        Assert.False(VegaText.LessonCoveredByTutorial(null));
    }

    // ---- Context tips (#1077): repeat markers, packed args, {key:Action} tokens ----

    [Fact]
    public void JournalKeys_IgnoresContextTipRepeatMarkers()
    {
        var keys = VegaText.JournalKeys(new[]
        {
            "vega:hint:lamp_off", "vega:hint:lamp_off#2", "vega:hint:lamp_off#3", "vega:hint:lamp_off#done",
            "vega:hint:o2#2", "vega:hint:some_future_tip#4",
        });

        Assert.Single(keys, k => k == "vega.hint.lamp_off");
        Assert.DoesNotContain(keys, k => k.Contains('#'));
        Assert.DoesNotContain("vega.hint.o2", keys); // only the marker arrived, not the first occurrence
        Assert.DoesNotContain(keys, k => k.StartsWith("vega.hint.some_future_tip"));
    }

    [Fact]
    public void JournalKeys_ListsContextTips_InCanonicalOrder_AfterTheClassicHints()
    {
        var keys = VegaText.JournalKeys(new[] { "vega:hint:asteroid_near", "vega:hint:lamp_off", "vega:hint:night", "vega:hint:rare_ore_near" });
        Assert.Equal(new[] { "vega.hint.night", "vega.hint.lamp_off", "vega.hint.rare_ore_near", "vega.hint.asteroid_near" }, keys);
    }

    [Fact]
    public void JournalKeys_ListsTheWreckTips_WithTheSpaceTips_AndSkipsARetiredOne()
    {
        // #1882: reaching a wreck retires the tip outright (#done without a first occurrence) — nothing to list.
        var keys = VegaText.JournalKeys(new[]
        {
            "vega:hint:jump_ready", "vega:hint:wreck_signal", "vega:hint:station_near", "vega:hint:wreck_signal_manual#done",
        });
        Assert.Equal(new[] { "vega.hint.station_near", "vega.hint.wreck_signal", "vega.hint.jump_ready" }, keys);
    }

    [Fact]
    public void SplitArgs_UnpacksSeveralArguments()
    {
        Assert.Empty(VegaText.SplitArgs(""));
        Assert.Equal(new[] { "Gold" }, VegaText.SplitArgs("Gold"));
        Assert.Equal(new[] { "Copper", "Iron plate" }, VegaText.SplitArgs("Copper" + VegaText.ArgSeparator + "Iron plate"));
        Assert.Equal("Copper — for Iron plate.", string.Format("{0} — for {1}.", VegaText.SplitArgs("Copper" + VegaText.ArgSeparator + "Iron plate")));
    }

    [Fact]
    public void ExpandKeyTokens_ReplacesKnownActions_KeepsUnknownNames_LeavesPlainText()
    {
        string Glyph(string action) => action == "ToggleLamp" ? "(Y)" : action == "FlightMap" ? "M" : "";

        Assert.Equal("Your suit lamp is on (Y).", VegaText.ExpandKeyTokens("Your suit lamp is on {key:ToggleLamp}.", Glyph));
        Assert.Equal("(Y) then M", VegaText.ExpandKeyTokens("{key:ToggleLamp} then {key:FlightMap}", Glyph));
        Assert.Equal("Press Nonsense now", VegaText.ExpandKeyTokens("Press {key:Nonsense} now", Glyph)); // unresolved → the name, never raw braces
        Assert.Equal("Inventory full ({0}).", VegaText.ExpandKeyTokens("Inventory full ({0}).", Glyph)); // {0} placeholders untouched
        Assert.Equal("broken {key:ToggleLamp", VegaText.ExpandKeyTokens("broken {key:ToggleLamp", Glyph)); // unterminated token survives verbatim
        Assert.Equal("", VegaText.ExpandKeyTokens("", Glyph));
    }

    // ---- #2502: key tokens on HUD prompts and buttons ----

    [Fact]
    public void ExpandKeyTokens_KeepsOnePairOfParentheses_AroundAPadGlyphThatWearsItsOwn()
    {
        string Pad(string action) => action switch
        {
            "Interact" => "(X)",
            "UiMenu" => "Menu",
            "LootContainer" => "LS",
            _ => action,
        };

        Assert.Equal("Launch (X)", VegaText.ExpandKeyTokens("Launch ({key:Interact})", Pad)); // not "Launch ((X))"
        Assert.Equal("Launch (E)", VegaText.ExpandKeyTokens("Launch ({key:Interact})", _ => "E"));
        Assert.Equal("menu (Menu) → Crafting", VegaText.ExpandKeyTokens("menu ({key:UiMenu}) → Crafting", Pad));
        Assert.Equal("Take everything out (LS)", VegaText.ExpandKeyTokens("Take everything out ({key:LootContainer})", Pad));
        Assert.Equal("(X): rename base", VegaText.ExpandKeyTokens("{key:Interact}: rename base", Pad));
        Assert.Equal("((X) now)", VegaText.ExpandKeyTokens("({key:Interact} now)", Pad)); // only a pair that wraps the token alone
        Assert.Equal("(X)(X)", VegaText.ExpandKeyTokens("({key:Interact})({key:Interact})", Pad));
    }

    [Fact]
    public void InParentheses_AndCollapse_NeverDoubleAPadGlyphsPair()
    {
        Assert.Equal("(E)", LineText.InParentheses("E"));
        Assert.Equal("(X)", LineText.InParentheses("(X)"));
        Assert.Equal("(ACT)", LineText.InParentheses("ACT"));
        Assert.True(LineText.IsParenthesised("(Cross)"));
        Assert.False(LineText.IsParenthesised("("));
        Assert.False(LineText.IsParenthesised(null));
        Assert.Equal("Talk to Ana (X)", LineText.CollapseGlyphParentheses("Talk to Ana ((X))", "(X)"));
        Assert.Equal("Talk to Ana (E)", LineText.CollapseGlyphParentheses("Talk to Ana (E)", "E"));
        Assert.Equal("Ana（(X)）", LineText.CollapseGlyphParentheses("Ana（(X)）", "(X)")); // full-width pairs are the text's own
    }

    [Fact]
    public void TouchFallback_IsTheActButton_InAPrompt_AndTheActionMenu_InVegasLines()
    {
        var en = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", "en.json")))!;
        var de = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", "de.json")))!;

        Assert.Equal(VegaText.TouchPromptFallbackKey, VegaText.TouchFallbackKey(prompt: true));
        Assert.Equal(VegaText.TouchMenuFallbackKey, VegaText.TouchFallbackKey(prompt: false));
        Assert.Equal("ACT", en[VegaText.TouchPromptFallbackKey]); // the label the touch layout prints on that button
        Assert.Equal("AKTION", de[VegaText.TouchPromptFallbackKey]);
        // #4836: VEGA's sentence names the same button, in quotes, so it fits after "press" and after "with".
        Assert.Contains(en[VegaText.TouchPromptFallbackKey], en[VegaText.TouchMenuFallbackKey], StringComparison.Ordinal);
        Assert.Contains(de[VegaText.TouchPromptFallbackKey], de[VegaText.TouchMenuFallbackKey], StringComparison.Ordinal);
    }
}
