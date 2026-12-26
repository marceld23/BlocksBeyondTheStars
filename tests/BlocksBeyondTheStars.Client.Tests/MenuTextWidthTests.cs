// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// A <c>UiKit.AddText</c> label does not wrap by itself: a sentence wider than its box runs on and is cut at the edge of its
/// panel (the travel screen's "Never landed here…" under the planet scan, the wreck paragraphs, the crew page). This guard
/// reads every such call with a literal width and size out of the Unity scripts and measures its texts in every language:
/// what is too wide for its box has to wrap (<c>HorizontalWrapMode.Wrap</c>, <c>AddWrappedDetailLine</c>,
/// <c>AddMeasuredText</c>) or shrink (<c>UiKit.Fit…</c>).
/// </summary>
public sealed class MenuTextWidthTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);
    private static readonly Regex Call = new(@"(?:(?<var>\w+)\s*=\s*)?UiKit\.AddText\(", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, Limit);
    private static readonly Regex Key = new(@"""(?<key>[a-z_]+\.[\w.]+)""", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, Limit);

    private readonly ITestOutputHelper _output;

    public MenuTextWidthTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void ATextWiderThanItsBox_WrapsOrShrinks_InEveryLanguage()
    {
        string scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        var languages = Enum.GetValues<GameLocale>().Select(l => (Locale: l, Text: TestContent.Shared.CreateLocalizer(l))).ToList();
        var failures = new List<string>();
        int labels = 0;
        foreach (string file in Directory.GetFiles(scripts, "*.cs").OrderBy(f => f, StringComparer.Ordinal))
        {
            string source = File.ReadAllText(file);
            foreach (Match call in Call.Matches(source))
            {
                var args = Arguments(source, call.Index + call.Length, out int end);
                if (args.Count < 7 || !TryNumber(args[3], out float width) || !TryNumber(args[6], out float size)
                    || WrapsOrShrinks(source, end, call.Groups["var"].Value))
                {
                    continue;
                }

                labels++;
                string where = $"{Path.GetFileName(file)}:{source.AsSpan(0, call.Index).Count('\n') + 1}";
                failures.AddRange(TooWide(args[5], width, (int)size, languages).Select(f => $"{where} | {f}"));
            }
        }

        _output.WriteLine($"{labels} one-line labels measured");
        Assert.True(labels > 300, $"only {labels} labels found — did the scripts move, or AddText change its arguments?");
        Assert.True(failures.Count == 0, "Cut at the edge of the panel:\n" + string.Join("\n", failures));
    }

    [Fact]
    public void TheReader_SeesAnUnwrappedLabel_AndAWrappedOne()
    {
        const string source = "var a = UiKit.AddText(p, 8, y, 620, 26, L(\"ui.a.b\", \"x, (y)\"), 18, c);\na.horizontalOverflow = HorizontalWrapMode.Wrap;";
        var call = Call.Match(source);
        var args = Arguments(source, call.Index + call.Length, out int end);
        Assert.Equal(new[] { "p", "8", "y", "620", "26", "L(\"ui.a.b\", \"x, (y)\")", "18", "c" }, args);
        Assert.True(WrapsOrShrinks(source, end, "a"));
        Assert.False(WrapsOrShrinks(source.Replace("Wrap;", "Overflow;", StringComparison.Ordinal), end, "a"));
        Assert.False(WrapsOrShrinks(source, end, string.Empty));
    }

    /// <summary>The texts of one label that are wider than its box, one line per key and language.</summary>
    private static IEnumerable<string> TooWide(string expression, float width, int size, IReadOnlyList<(GameLocale Locale, Localizer Text)> languages)
    {
        foreach (string key in Key.Matches(expression).Select(m => m.Groups["key"].Value).Distinct(StringComparer.Ordinal))
        {
            foreach (var (locale, text) in languages)
            {
                if (!text.Has(key))
                {
                    continue;
                }

                float needed = UiTextMeasure.WidestLine(UiTextMeasure.StripTags(text.Get(key)), size);
                if (needed > width)
                {
                    yield return $"{key} | {locale} | {needed:0} of {width:0} px";
                }
            }
        }
    }

    /// <summary>Whether the call's result is set to wrap, or handed to a helper that wraps or shrinks it, right after the call.</summary>
    private static bool WrapsOrShrinks(string source, int end, string variable)
    {
        string after = source.Substring(end, Math.Min(420, source.Length - end));
        if (Regex.IsMatch(after, @"^\)\s*\.horizontalOverflow\s*=\s*HorizontalWrapMode\.Wrap", RegexOptions.CultureInvariant, Limit))
        {
            return true;
        }

        return variable.Length > 0 && Regex.IsMatch(
            after,
            $@"\b{variable}\.horizontalOverflow\s*=\s*HorizontalWrapMode\.Wrap|(Wrap|Fit)\w*\({variable}\b",
            RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
            Limit);
    }

    /// <summary>The arguments of a call, split at its own commas; <paramref name="end"/> is the call's closing parenthesis.</summary>
    private static List<string> Arguments(string source, int start, out int end)
    {
        var args = new List<string>();
        int depth = 0, from = start;
        bool quoted = false;
        for (end = start; end < source.Length; end++)
        {
            char c = source[end];
            if (quoted)
            {
                if (c == '\\')
                {
                    end++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c is '(' or '[' or '{')
            {
                depth++;
            }
            else if (c is ')' or ']' or '}' && depth-- == 0)
            {
                args.Add(source[from..end].Trim());
                break;
            }
            else if (c == ',' && depth == 0)
            {
                args.Add(source[from..end].Trim());
                from = end + 1;
            }
        }

        return args;
    }

    private static bool TryNumber(string text, out float value)
        => float.TryParse(text.TrimEnd('f'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
