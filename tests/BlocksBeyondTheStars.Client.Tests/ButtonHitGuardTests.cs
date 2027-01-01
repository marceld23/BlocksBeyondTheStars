// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4899 — <c>UiKit.AddImage</c> makes a picture the pointer looks through (<c>raycastTarget = false</c>). A button put on one
/// never hears a click or a tap; only the pad reaches it. The colours of My Tools, the dyes of the Form Editor and the texture's
/// own colours were dead that way from their first version on. This guard reads the client scripts as text (PR CI never compiles
/// Unity): whoever puts a button, a toggle or a pointer handler on such a picture switches its raycast target on in the same
/// method — or uses <c>UiKit.AddSwatchButton</c> / <c>UiKit.AddTierButton</c>.
/// </summary>
public sealed class ButtonHitGuardTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(2);

    /// <summary>A variable or field that takes one of the see-through pictures.</summary>
    private static readonly Regex Made = new(@"\b(?<name>[A-Za-z_]\w*)\s*=\s*(?:UiKit\.)?(?:AddImage|AddIcon|AddIconSprite)\(",
        RegexOptions.CultureInvariant, Limit);

    /// <summary>The next member declaration at class-member indent ends the method a match lies in.</summary>
    private static readonly Regex NextMember = new(@"\n {8}(?:public|private|internal|protected)\s", RegexOptions.CultureInvariant, Limit);

    private static string ScriptsDir()
        => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    /// <summary>The names in <paramref name="text"/> whose picture carries a control the pointer never reaches, with their line.</summary>
    private static (List<string> Dead, int Seen) Scan(string text)
    {
        var dead = new List<string>();
        int seen = 0;
        foreach (Match m in Made.Matches(text))
        {
            string name = m.Groups["name"].Value;
            var next = NextMember.Match(text, m.Index + 1);
            string method = text.Substring(m.Index, (next.Success ? next.Index : text.Length) - m.Index);
            var control = Regex.Match(method, @"\b" + name + @"\.gameObject\.AddComponent<(?:Button|Toggle|EventTrigger|\w*(?:Drag|Click|Hover)\w*)>",
                RegexOptions.CultureInvariant, Limit);
            if (!control.Success)
            {
                continue;
            }

            seen++;
            if (!Regex.IsMatch(method, @"\b" + name + @"\.raycastTarget\s*=\s*true", RegexOptions.CultureInvariant, Limit))
            {
                dead.Add($"{name} (line {text.Take(m.Index).Count(c => c == '\n') + 1})");
            }
        }

        return (dead, seen);
    }

    [Fact]
    public void EveryButtonOnAPicture_IsReachedByThePointer()
    {
        var dead = new List<string>();
        int seen = 0;
        foreach (string file in Directory.GetFiles(ScriptsDir(), "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            var (found, here) = Scan(File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal));
            dead.AddRange(found.Select(f => $"{Path.GetFileName(file)}: {f}"));
            seen += here;
        }

        Assert.True(seen >= 1, "not even the colour field of UiKit.Swatch.cs found — did the scripts move?");
        Assert.True(dead.Count == 0,
            "These pictures carry a control but let the pointer through (UiKit.AddImage sets raycastTarget = false), so no click or "
            + "tap ever arrives (#4899). Use UiKit.AddSwatchButton, or set raycastTarget = true:\n" + string.Join("\n", dead));
    }

    [Fact]
    public void TheScan_FindsADeadButton()
    {
        const string bad = "        private void A()\n        {\n            var sw = UiKit.AddImage(card, 0f, 0f);\n"
            + "            var b = sw.gameObject.AddComponent<Button>();\n        }\n";
        Assert.Single(Scan(bad).Dead);
        Assert.Empty(Scan(bad.Replace("            var b", "            sw.raycastTarget = true;\n            var b", StringComparison.Ordinal)).Dead);

        // The switch in the next method does not count for this one.
        Assert.Single(Scan(bad + "        private void B()\n        {\n            sw.raycastTarget = true;\n        }\n").Dead);
    }

    [Fact]
    public void TheColourField_CatchesThePointer()
    {
        string swatch = File.ReadAllText(Path.Combine(ScriptsDir(), "UiKit.Swatch.cs"));
        Assert.Contains("raycastTarget = true", swatch, StringComparison.Ordinal);
        foreach (string file in new[] { "ToolLookEditor.Ui.cs", "FormEditor.Ui.cs", "TextureEditor.Panels.cs" })
        {
            Assert.Contains("UiKit.AddSwatchButton(", File.ReadAllText(Path.Combine(ScriptsDir(), file)), StringComparison.Ordinal);
        }
    }
}
