// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4836: a text that sends the player into the menu names a place that exists. A text cannot take its words from the menu's
/// keys, so the words are copied — and this test reads every text of the game, the stories and the Codex in English and German,
/// finds the menu paths and compares them with the names the menu shows. The tabs and their pages come from the menu's own
/// source, so a rebuild of the menu turns this red until the texts follow. How a path is written: <c>menu ({key:UiMenu}) →
/// “Knowledge” → “Codex”</c>, both tabs, in the menu's words.
/// </summary>
public sealed class MenuPathTextTests
{
    private const string InventoryKey = "ui.inventory.title";

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    /// <summary>Tabs of other screens a text may name on its own: the flight chart, the bio lab, the crafting list, the admin and
    /// test pilot screens.</summary>
    private static readonly Dictionary<string, string[]> OtherScreens = new()
    {
        ["de"] = new[] { "Hyperraum", "Verändern", "Mischen", "Untersuchen", "Formen", "Spieler", "Testpilot" },
        ["en"] = new[] { "Hyperspace", "Change", "Mix", "Analyse", "Forms", "Players", "Test pilot" },
    };

    private static string MenuSource(string file)
        => File.ReadAllText(Path.Combine(TestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static Dictionary<string, string> Texts(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return doc.RootElement.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.String).ToDictionary(p => p.Name, p => p.Value.GetString()!);
    }

    /// <summary>The main tabs with their pages as locale keys, read from the menu's own source. A tab with one page has none.</summary>
    private static Dictionary<string, List<string>> MenuKeys()
    {
        string source = MenuSource("CraftingTechShipUI.Header.cs");
        int start = source.IndexOf("Groups =", StringComparison.Ordinal);
        Assert.True(start > 0, "the menu's group table moved");
        string table = source.Substring(start, source.IndexOf("};", start, StringComparison.Ordinal) - start);
        var groups = new Dictionary<string, List<string>>();
        foreach (Match m in Regex.Matches(table, "\\(\"(?<tab>ui\\.[\\w.]+)\", \"\\w+\", new\\[\\]|(?:Page\\(Mode\\.\\w+|Browser\\(\\w+), \"(?<page>ui\\.[\\w.]+)\"", RegexOptions.ExplicitCapture, Limit))
        {
            if (m.Groups["tab"].Success)
            {
                groups[m.Groups["tab"].Value] = new List<string>();
            }
            else
            {
                groups.Values.Last().Add(m.Groups["page"].Value);
            }
        }

        foreach (var pages in groups.Values.Where(p => p.Count == 1))
        {
            pages.Clear();
        }

        string inventory = MenuSource("CraftingTechShipUI.Body.cs");
        groups[InventoryKey].AddRange(Regex.Matches(inventory, "list\\.Add\\(\\(\"\\w+\", L\\(\"(?<page>ui\\.[\\w.]+)\"\\)", RegexOptions.ExplicitCapture, Limit).Select(m => m.Groups["page"].Value));
        return groups;
    }

    /// <summary>The menu in one language: each tab's name with its pages' names, and the page names that belong to one tab.</summary>
    private sealed class MenuNames
    {
        public MenuNames(string lang)
        {
            Lang = lang;
            var texts = Texts(Path.Combine(TestPaths.RepoRoot(), "data", "locales", lang + ".json"));
            foreach (var (tab, pages) in MenuKeys())
            {
                Tabs[texts[tab]] = pages.Select(p => texts[p]).ToList();
                if (tab == InventoryKey)
                {
                    Inventory = texts[tab];
                    continue;
                }

                foreach (string page in pages)
                {
                    TabOf[texts[page]] = texts[tab];
                }
            }
        }

        public string Lang { get; }

        public string Inventory { get; } = string.Empty;

        public Dictionary<string, List<string>> Tabs { get; } = new();

        public Dictionary<string, string> TabOf { get; } = new();
    }

    /// <summary>What is wrong with the menu paths of <paramref name="raw"/>; empty when every one exists.</summary>
    private static List<string> Problems(MenuNames menu, string raw)
    {
        const string quote = "[„“”\"]?";
        string text = Regex.Replace(raw, "<[^>]+>", string.Empty, RegexOptions.ExplicitCapture, Limit);
        var bad = new List<string>();
        foreach (Match m in Regex.Matches(text, "(?<from>[\\w-]+)( \\(\\{key:UiMenu\\}\\))?" + quote + "\\s*→\\s*" + quote + "(?<to>[\\w-]+)", RegexOptions.ExplicitCapture, Limit))
        {
            string from = m.Groups["from"].Value, to = m.Groups["to"].Value;
            if ((menu.Tabs.TryGetValue(from, out var pages) && pages.Count > 0 && !pages.Contains(to))
                || (menu.TabOf.TryGetValue(to, out string? tab) && tab != from)
                || (Regex.IsMatch(from, "^(Menü|[Mm]enu)$", RegexOptions.ExplicitCapture, Limit) && !menu.Tabs.ContainsKey(to)))
            {
                bad.Add($"no such path: {m.Value}");
            }
        }

        string tabName = menu.Lang == "de"
            ? "(Reiter|Tab|Seite) " + quote + "(?<tab>[A-ZÄÖÜ][\\w-]+)|(?<tab>[A-ZÄÖÜ][\\w-]+?)-(Tab|Reiter)\\b"
            : "(?<tab>[A-Z][\\w-]+)" + quote + " tab\\b|\\btab " + quote + "(?<tab>[A-Z][\\w-]+)";
        foreach (Match m in Regex.Matches(text, tabName, RegexOptions.ExplicitCapture, Limit))
        {
            string name = m.Groups["tab"].Value;
            if (menu.TabOf.TryGetValue(name, out string? tab))
            {
                bad.Add($"'{name}' is a page under '{tab}': name both");
            }
            else if (!menu.Tabs.ContainsKey(name) && !menu.Tabs[menu.Inventory].Contains(name) && !OtherScreens[menu.Lang].Contains(name) && name != "Menü")
            {
                bad.Add($"no tab is called '{name}'");
            }
        }

        if (Regex.IsMatch(text, "\\bMenü|\\bmenu\\b|\\{key:UiMenu\\}", RegexOptions.ExplicitCapture, Limit))
        {
            foreach (var (page, tab) in menu.TabOf.Where(p => Regex.IsMatch(text, "[„“\"]" + Regex.Escape(p.Key) + "[“”\"]", RegexOptions.ExplicitCapture, Limit)))
            {
                if (!Regex.IsMatch(text, Regex.Escape(tab) + quote + " → " + quote + Regex.Escape(page), RegexOptions.ExplicitCapture, Limit))
                {
                    bad.Add($"'{page}' without its tab '{tab}'");
                }
            }
        }

        if (menu.Lang == "de" && text.Contains("Codex", StringComparison.Ordinal))
        {
            bad.Add("the menu says 'Kodex'");
        }

        return bad;
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void EveryMenuPathInAPlayerText_NamesTabsTheMenuHas(string lang)
    {
        var menu = new MenuNames(lang);
        Assert.Equal(8, menu.Tabs.Count);
        Assert.Equal(9, menu.TabOf.Count); // Logbook, Knowledge and Me with three pages each

        string data = Path.Combine(TestPaths.RepoRoot(), "data");
        var files = new List<string> { Path.Combine(data, "locales", lang + ".json"), Path.Combine(data, "wiki", "locales", lang + ".json") };
        files.AddRange(Directory.GetDirectories(Path.Combine(data, "stories")).Select(d => Path.Combine(d, "locales", lang + ".json")).Where(File.Exists));
        var problems = new List<string>();
        int paths = 0;
        foreach (string file in files)
        {
            foreach (var (key, text) in Texts(file))
            {
                paths += text.Contains('→', StringComparison.Ordinal) ? 1 : 0;
                problems.AddRange(Problems(menu, text).Select(p => $"{key}: {p}"));
            }
        }

        Assert.True(paths > 50, "the texts were not read");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>The check itself: what the texts said before, and the ways a path can go wrong.</summary>
    [Theory]
    [InlineData("en", "Menu ({key:UiMenu}) → “Knowledge” → “Codex”.", true)]
    [InlineData("en", "Open the menu ({key:UiMenu}) and choose “Blueprints”.", true)]
    [InlineData("en", "Keep it in your Journal.", true)]
    [InlineData("en", "Use the report button in the player list (menu → “Ship” → “Alliances”).", false)]
    [InlineData("en", "Menu ({key:UiMenu}) → “Codex”.", false)]
    [InlineData("en", "Give it a name in the Creatures tab.", false)]
    [InlineData("en", "Open the menu ({key:UiMenu}) and pick “Missions”.", false)]
    [InlineData("en", "Ask someone in the Friends tab.", false)]
    [InlineData("de", "Menü ({key:UiMenu}) → „Logbuch“ → „Missionen“.", true)]
    [InlineData("de", "Menü ({key:UiMenu}), Reiter Baupläne.", true)]
    [InlineData("de", "Menü ({key:UiMenu}) → „Wissen“ → „Missionen“.", false)]
    [InlineData("de", "Er wartet im Reiter „Missionen“.", false)]
    [InlineData("de", "Öffne den Codex.", false)]
    public void TheCheck_TellsARightPathFromAWrongOne(string lang, string text, bool right)
        => Assert.Equal(right, Problems(new MenuNames(lang), text).Count == 0);
}
