// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Content;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The status toast's box (#4384) and the guard that every message fits it in all 14 languages (#4387). The messages are
/// collected, not listed: every server message (<c>srv.*</c>) and every key the client scripts hand to the toast
/// (<c>ShowMessage(…)</c>, <c>LastMessage = …</c>), so a new message is measured without touching this test. Too long? Say it
/// in fewer words, or show it in a card of its own (the weather reading, #4086).
/// </summary>
public sealed class StatusToastTextTests
{
    private const int FontSize = (int)StatusToastLayout.FontSize;

    /// <summary>What TextMeshPro adds per character and em to a bold HUD line: the label's tracking (1.5) and the font asset's
    /// bold spacing (7), in hundredths.</summary>
    private const float BoldTrackingEm = 0.085f;

    /// <summary>What a placeholder stands for: a player's, a place's or an item's name.</summary>
    private const string Sample = "Marie Sonnenfels";

    /// <summary>An admin's read-out of a base's walls (<c>/basewalls</c>), written for the chat; its last line passes through the
    /// toast, which shrinks it.</summary>
    private const string BaseWallReport = "srv.basewalls.";

    private static readonly Regex Placeholder = new(@"\{[^{}]*\}", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    private static readonly Regex ToastCall = new(@"\b(ShowMessage\(|LastMessage = )", RegexOptions.Compiled | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

    private static readonly Regex KeyLiteral = new("\"(?<key>[a-z]+(\\.[a-z0-9_]+)+)\"", RegexOptions.Compiled | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

    private readonly ITestOutputHelper _output;

    public StatusToastTextTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void EveryMessage_FitsTheToast_InEveryLanguage()
    {
        var failures = new List<string>();
        var longest = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var (key, locale, text) in Messages())
        {
            bool report = key.StartsWith(BaseWallReport, StringComparison.Ordinal);
            int size = report ? (int)StatusToastLayout.MinFontSize : FontSize;
            int lines = Lines(text, size, out bool brokeWord);
            float room = report ? StatusToastLayout.MaxH - StatusToastLayout.PadH : ButtonLabelFit.LinesHeight(StatusToastLayout.TextLines, FontSize);
            longest[locale] = Math.Max(longest.GetValueOrDefault(locale), report ? 0 : lines);
            if (brokeWord || ButtonLabelFit.LinesHeight(lines, size) > room + 0.5f)
            {
                failures.Add($"{key} | {locale} | {lines} lines at {size} px | \"{text}\"");
            }
        }

        _output.WriteLine("most lines per locale: " + string.Join(", ", longest.Select(kv => $"{kv.Key} {kv.Value}")));
        Assert.True(failures.Count == 0,
            $"{failures.Count} message(s) need more than {StatusToastLayout.TextLines} lines in the status toast (say it in fewer words):\n"
            + string.Join("\n", failures.Take(60)));
    }

    /// <summary>#4388: while a crafting screen is open the HUD is hidden and its footer line shows the same messages —
    /// <c>UiKit.FitLabelLines(_feedback, 22, 18, 14)</c> in a 1840 × 44 box.</summary>
    [Fact]
    public void EveryMessage_FitsTheCraftingMenusFooter_InEveryLanguage()
    {
        string menu = File.ReadAllText(Path.Combine(ScriptsDir(), "CraftingTechShipUI.cs"));
        Assert.Contains("_feedback = UiKit.AddText(root, 40, 1011, 1840, 44,", menu);
        Assert.Contains("UiKit.FitLabelLines(_feedback, 22, 18, 14);", menu);

        var failures = Messages()
            .Where(m => !m.Key.StartsWith(BaseWallReport, StringComparison.Ordinal))
            .Where(m => !ButtonLabelFit.Fit(m.Text, 1840f, 44f, UiTextMeasure.Width, 22, 18, 14).Fits)
            .Select(m => $"{m.Key} | {m.Locale} | \"{m.Text}\"")
            .ToList();
        Assert.True(failures.Count == 0, $"{failures.Count} message(s) do not fit the footer's two lines:\n" + string.Join("\n", failures.Take(60)));
    }

    [Fact]
    public void TheMessagesAreReallyCollected()
    {
        var keys = ToastKeys(Tables.Value["en"]);
        Assert.Contains("srv.lift.motor_step", keys);       // the server's
        Assert.Contains("ui.hud.climb_wet", keys);          // a client message
        Assert.Contains("ui.station.air_lost", keys);       // … resolved from a token (GameBootstrap.Messages.cs)
        Assert.True(keys.Count > 1200, $"only {keys.Count} messages found — did the calls that show one change their name?");
        Assert.DoesNotContain("ui.scan.ore.title", keys);   // a card, not a toast (#4087)
    }

    [Fact]
    public void AMessageThatFitsOneLine_KeepsTheBoxItAlwaysHad()
    {
        var box = StatusToastLayout.Fit(400f, StatusToastLayout.LaneW, _ => 20.4f);
        Assert.Equal(StatusToastLayout.LaneW, box.Width);
        Assert.Equal(StatusToastLayout.LineH, box.Height, 0);
        Assert.False(box.Shrink);
    }

    [Theory]
    [InlineData(880f, 2)]   // just too long: without balancing one word would stand alone on the second line
    [InlineData(1600f, 2)]
    [InlineData(2215f, 3)]  // the longest German message
    public void ALongMessage_Wraps_AndItsLinesComeOutEven(float oneLine, int lines)
    {
        // A text of 20-unit words: the height at a width is the number of lines it needs there.
        float HeightAt(float width) => (float)Math.Ceiling(oneLine / (Math.Floor(width / 20f) * 20f)) * 20.4f;

        var box = StatusToastLayout.Fit(oneLine, StatusToastLayout.LaneW, HeightAt);
        Assert.False(box.Shrink);
        Assert.Equal((lines * 20.4f) + StatusToastLayout.PadH, box.Height, 1);
        Assert.True(box.Width <= StatusToastLayout.LaneW);
        Assert.Equal(lines * 20.4f, HeightAt(box.Width - StatusToastLayout.WrapSlack), 1); // still the same number of lines
        Assert.True(box.Width < (oneLine / lines) + 40f, $"{box.Width} wide for {oneLine / lines:0} a line: the last one is short");
    }

    [Fact]
    public void AMessageTooLongForTheTallestBox_ShrinksIntoIt()
    {
        var box = StatusToastLayout.Fit(6000f, StatusToastLayout.LaneW, width => (float)Math.Ceiling(6000f / width) * 20.4f);
        Assert.True(box.Shrink);
        Assert.Equal(StatusToastLayout.MaxH, box.Height);
        Assert.Equal(StatusToastLayout.LaneW, box.Width);
    }

    [Fact]
    public void TheTallestBox_StaysAboveTheCrosshair()
        => Assert.True(StatusToastLayout.Top + StatusToastLayout.MaxH < 432f - 40f);

    /// <summary>The Unity side: the text wraps, the box comes from the rule, and the toast has one place.</summary>
    [Fact]
    public void TheHud_WrapsTheMessage_AndStepsUnderTheTamingCard()
    {
        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("UiText.Wrap(_toast);", hud);
        Assert.Contains("StatusToastLayout.Fit(_toast.preferredWidth, lane.W,", hud);
        Assert.Contains("new Vector2(w, line.rect.height + ToastPlatePad)", hud); // the plate grows with the text's box
        Assert.Contains("_tamePanel.activeSelf ? TameY + TameH + HudZones.Gap : StatusToastLayout.Top", hud);
        Assert.Contains("FollowTamingCard();", hud);
    }

    /// <summary>Every message in every language, its placeholders filled; a community language's missing key reads English.</summary>
    private static IEnumerable<(string Key, string Locale, string Text)> Messages()
    {
        var english = Tables.Value["en"];
        foreach (string key in ToastKeys(english))
        {
            foreach (var (locale, table) in Tables.Value)
            {
                string raw = table.TryGetValue(key, out var own) && !string.IsNullOrEmpty(own) ? own : english[key];
                yield return (key, locale, Placeholder.Replace(raw, m => m.Value.StartsWith("{key:", StringComparison.Ordinal) ? "Space" : Sample));
            }
        }
    }

    private static int Lines(string text, int size, out bool brokeWord)
        => ButtonLabelFit.CountLines(text, StatusToastLayout.LaneW - StatusToastLayout.WrapSlack, size, Width, out brokeWord);

    private static float Width(string text, int size)
    {
        float width = 0f;
        foreach (var rune in text.EnumerateRunes())
        {
            width += ((UiTextMeasure.Advance(rune.Value) / 1000f) + BoldTrackingEm) * size;
        }

        return width;
    }

    private static string ScriptsDir() => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static HashSet<string> ToastKeys(Dictionary<string, string> english)
    {
        var keys = english.Keys.Where(k => k.StartsWith("srv.", StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(ScriptsDir(), "*.cs"))
        {
            string source = File.ReadAllText(file);
            if (Path.GetFileName(file) == "GameBootstrap.Messages.cs")
            {
                AddKeys(keys, english, source); // the tokens it resolves are all shown in the toast
                continue;
            }

            foreach (Match call in ToastCall.Matches(source))
            {
                int end = source.IndexOf(';', call.Index);
                AddKeys(keys, english, source.Substring(call.Index, (end < 0 ? source.Length : end) - call.Index));
            }
        }

        return keys;
    }

    private static void AddKeys(HashSet<string> keys, Dictionary<string, string> english, string source)
        => keys.UnionWith(KeyLiteral.Matches(source).Select(m => m.Groups["key"].Value).Where(english.ContainsKey));

    private static readonly Lazy<SortedDictionary<string, Dictionary<string, string>>> Tables = new(() =>
    {
        var tables = new SortedDictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(Path.Combine(ClientTestPaths.DataDir(), "locales"), "*.json"))
        {
            tables[Path.GetFileNameWithoutExtension(file)] = ContentLoader.ParseLocaleTable(File.ReadAllText(file, Encoding.UTF8));
        }

        Assert.Equal(14, tables.Count);
        return tables;
    });
}
