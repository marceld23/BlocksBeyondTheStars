// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4247 — the content of <c>UiKit.AddScrollViewport</c> stretches across its viewport (anchors 0..1), so its
/// <c>sizeDelta.x</c> is how much WIDER than the viewport it is. A new <c>RectTransform</c> starts at 100 × 100: a content
/// that kept that x was 100 units too wide and, centred on its pivot, hung every row 50 units out to the left — the trade
/// screen's lists and the tuning garage cut off their pictures and the start of their names. This guard reads the client
/// scripts as text (PR CI never compiles Unity; the EditMode test <c>ScrollViewportEditModeTests</c> measures the rects):
/// the helper zeroes the content's size, and no script that uses it writes a rect's own <c>sizeDelta.x</c> back when it
/// sets the content's height.
/// </summary>
public sealed class ScrollViewportWidthGuardTests
{
    private static string ScriptsDir()
        => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    /// <summary><c>x.sizeDelta = new Vector2(x.sizeDelta.x, …)</c> — the height set, the (inherited) width kept.</summary>
    private static readonly Regex KeepsOwnWidth = new(@"(?<rect>\w+)\.sizeDelta\s*=\s*new\s+Vector2\(\s*\k<rect>\.sizeDelta\.x\s*,",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2));

    [Fact]
    public void TheScrollViewport_StartsItsContentAtTheViewportsWidth()
    {
        string uiKit = File.ReadAllText(Path.Combine(ScriptsDir(), "UiKit.cs")).Replace("\r\n", "\n", StringComparison.Ordinal);
        int start = uiKit.IndexOf("public static RectTransform AddScrollViewport(", StringComparison.Ordinal);
        Assert.True(start >= 0, "UiKit.AddScrollViewport not found — did it move?");
        int end = uiKit.IndexOf("return content;", start, StringComparison.Ordinal);
        Assert.True(end > start, "AddScrollViewport no longer returns its content — did it change?");
        string body = uiKit.Substring(start, end - start);

        Assert.Contains("content.anchorMin = new Vector2(0f, 1f);", body);
        Assert.Contains("content.anchorMax = new Vector2(1f, 1f);", body);
        Assert.Contains("content.sizeDelta = Vector2.zero;", body);
    }

    [Fact]
    public void NoScrollViewportUser_KeepsTheContentsInheritedWidth()
    {
        string dir = ScriptsDir();
        var users = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !string.Equals(Path.GetFileName(f), "UiKit.cs", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f).Contains("UiKit.AddScrollViewport(", StringComparison.Ordinal))
            .Select(ClassOf)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToList();
        Assert.Contains("VendorTradeUI", users);
        Assert.Contains("TuningGarageUI", users);

        var offenders = new List<string>();
        foreach (string file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            if (!users.Contains(ClassOf(file), StringComparer.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal);
            foreach (Match m in KeepsOwnWidth.Matches(text))
            {
                int line = text.Take(m.Index).Count(c => c == '\n') + 1;
                offenders.Add($"{Path.GetFileName(file)}:{line}  {m.Value}");
            }
        }

        Assert.True(offenders.Count == 0,
            "A scroll view built with UiKit.AddScrollViewport stretches its content across the viewport, so sizeDelta.x is the "
            + "EXTRA width. Set the content's height with an x of 0 (new Vector2(0f, height)) — keeping the rect's own x "
            + "makes the rows wider than the list and shifts them out to the left (#4247):\n" + string.Join("\n", offenders));
    }

    /// <summary>The class a script belongs to: <c>VendorTradeUI.Layout.cs</c> → <c>VendorTradeUI</c> (partial parts share
    /// their fields, so a part may size the content another part built).</summary>
    private static string ClassOf(string file)
    {
        string name = Path.GetFileName(file);
        int dot = name.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? name : name.Substring(0, dot);
    }
}
