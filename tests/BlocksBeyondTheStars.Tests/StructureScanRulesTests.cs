// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// What the Guardian scanner shows (#4437, <c>data/scan_structures.json</c>): every structure kind the server can place is
/// decided — shown because it stands in the open, or hidden because the player is meant to find it — so a new kind cannot slip
/// into the scan undecided; the hiding places stay hidden; every shown kind has its words in English and German.
/// </summary>
public sealed class StructureScanRulesTests
{
    private static readonly StructureScanRules Rules = TestContent.Shared.StructureScan;

    /// <summary>The first argument of every placement-record call in the server whose value is no literal and no constant:
    /// the record kind (a sample of a prefix kind) it stands for, or "" for the helpers' own parameter.</summary>
    private static readonly Dictionary<string, string> NonConstantKinds = new(StringComparer.Ordinal)
    {
        ["CivilizationRules.RecordKind(civ.Key)"] = CivilizationRules.RecordKind("sample"),
        ["GameServerCivilizations.cs|kind"] = CivilizationRules.RecordKind("sample"),
        ["GameServerUniqueSites.cs|kind"] = "unique:sample",
        ["GameServerSounderWorld.cs|kind"] = SvGameServer.SounderSiteRecordPrefix + "sample",
        ["GameServerSettlements.cs|kind"] = string.Empty, // RecordPlacement / RecordPlacementSkip themselves
    };

    private static readonly Regex Call = new(
        @"\b(?:RecordPlacement|RecordPlacementSkip|PinnedCount)\(\s*(?<arg>[^,()]+(?:\([^()]*\))?[^,()]*?)\s*,",
        RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));

    private static readonly Regex DirectRecord = new(
        @"new StructurePlacementRecord\s*\{[^}]*?\bKind\s*=\s*(?<arg>[^,\r\n]+?)\s*,",
        RegexOptions.ExplicitCapture | RegexOptions.Singleline, TimeSpan.FromSeconds(5));

    /// <summary>A kind expression of the server's source as its value, or null when it cannot be told.</summary>
    private static string? Resolve(string file, string expr)
    {
        if (expr.Length >= 2 && expr[0] == '"' && expr[^1] == '"')
        {
            return expr[1..^1];
        }

        if (NonConstantKinds.TryGetValue(expr, out var known) || NonConstantKinds.TryGetValue(file + "|" + expr, out known))
        {
            return known;
        }

        const BindingFlags Consts = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var parts = expr.Split('.');
        var type = parts.Length == 1 ? typeof(SvGameServer)
            : parts.Length == 2 ? typeof(StructureTypeRules).Assembly.GetTypes().FirstOrDefault(t => t.Name == parts[0])
            : null;
        return type?.GetField(parts[^1], Consts) is { IsLiteral: true } field ? field.GetRawConstantValue() as string : null;
    }

    /// <summary>Every record kind the server can write, read from its source (calls of the record helpers and records built
    /// directly) — with the file and the expression, for the failure message.</summary>
    private static List<(string Kind, string Where)> PlaceableKinds()
    {
        string dir = Path.Combine(TestPaths.RepoRoot(), "src", "BlocksBeyondTheStars.GameServer");
        var kinds = new List<(string, string)>();
        foreach (string path in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
        {
            string file = Path.GetFileName(path);
            string src = File.ReadAllText(path);
            foreach (Match m in Call.Matches(src).Concat(DirectRecord.Matches(src)))
            {
                string expr = m.Groups["arg"].Value.Trim();
                if (expr.StartsWith("string ", StringComparison.Ordinal))
                {
                    continue; // the helper's own declaration
                }

                string? kind = Resolve(file, expr);
                Assert.True(kind != null, $"{file}: the placement kind '{expr}' is new to this test — tell it what kind that is "
                    + "(NonConstantKinds), then decide it in data/scan_structures.json");
                if (kind!.Length > 0)
                {
                    kinds.Add((kind, $"{file}: {expr}"));
                }
            }
        }

        return kinds;
    }

    [Fact]
    public void EveryKindTheServerCanPlace_IsShownOrDeliberatelyHidden()
    {
        var kinds = PlaceableKinds();
        Assert.True(kinds.Count > 20, "the source scan found too few placement calls — has the helper been renamed?");
        var undecided = kinds.Where(k => !Rules.IsDecided(k.Kind)).Select(k => $"{k.Kind} ({k.Where})").Distinct().ToList();
        Assert.True(undecided.Count == 0,
            "Placement kinds neither shown nor hidden in data/scan_structures.json — decide each one: " + string.Join("; ", undecided));
    }

    [Fact]
    public void EveryEntryOfTheFile_NamesAKindTheServerPlaces()
    {
        var kinds = PlaceableKinds().Select(k => k.Kind).Distinct().ToList();
        foreach (string entry in Rules.Shown.Concat(Rules.Hidden))
        {
            if (entry == StructureScanRules.CityKind)
            {
                continue; // read from the settlement record's template
            }

            bool prefix = entry.EndsWith(':');
            Assert.True(kinds.Exists(k => prefix ? k.StartsWith(entry, StringComparison.Ordinal) : k == entry),
                $"data/scan_structures.json names '{entry}', which the server never places (a typo?)");
        }

        Assert.All(Rules.LandingMap, k => Assert.Contains(k, Rules.Shown.Select(StructureScanRules.DisplayKind)));
    }

    [Theory]
    [InlineData("vault")]
    [InlineData("vault_frontier")]
    [InlineData("chest")]
    [InlineData("datacube")]
    [InlineData("guardian_core")]
    [InlineData("underground")]
    [InlineData("text_tablet")]
    [InlineData("unique:observatory")]
    [InlineData("sounder:mirun")]
    [InlineData("something_nobody_decided")]
    public void TheHidingPlaces_AndAnUndecidedKind_AreNeverShown(string kind)
        => Assert.Null(Rules.ShownKind(new StructurePlacementRecord { Kind = kind, Placed = true }));

    [Theory]
    [InlineData("settlement", "", null, "settlement")]
    [InlineData("settlement", "city:gds", null, "city")]
    [InlineData("settlement", "", true, "ruin")]
    [InlineData("ruin", "", null, "ruin")]
    [InlineData("lodge", "", null, "lodge")]
    [InlineData("outpost", "", null, "outpost")]
    [InlineData("factory", "", null, "factory")]
    [InlineData("banditcamp", "", null, "banditcamp")]
    [InlineData("spslab", "", null, "spslab")]
    [InlineData("sps_tower", "", null, "sps_tower")]
    [InlineData("monument", "", null, "monument")]
    [InlineData("wreck", "", null, "wreck")]
    [InlineData("civ:labyrinth_builders", "", null, "civ")]
    public void WhatStandsInTheOpen_IsShown(string kind, string template, bool? ruined, string shownAs)
    {
        var rec = new StructurePlacementRecord { Kind = kind, Template = template, Ruined = ruined, Placed = true };
        Assert.Equal(shownAs, Rules.ShownKind(rec));
        rec.Placed = false;
        Assert.Null(Rules.ShownKind(rec)); // "no spot here" records count nothing
    }

    [Fact]
    public void Visited_MeansSomethingWasPinnedForTheBody()
    {
        var meta = new WorldMetadata();
        Assert.False(StructureScanRules.Visited(meta, "sys0-p1"));
        meta.StructureCounts["sys0-p10|vault"] = 1; // another body whose id starts the same
        Assert.False(StructureScanRules.Visited(meta, "sys0-p1"));
        meta.StructureCounts["sys0-p1|vault"] = 0; // a pinned "none" is a visit too
        Assert.True(StructureScanRules.Visited(meta, "sys0-p1"));
        Assert.True(StructureScanRules.Visited(new WorldMetadata { Placements = { new StructurePlacementRecord { LocationId = "b" } } }, "b"));
    }

    [Fact]
    public void AKindBothShownAndHidden_StaysHidden_AndABrokenFile_ShowsNothing()
    {
        var warnings = new List<string>();
        var rules = StructureScanRules.Parse("{ \"shown\": [\"vault\", \"settlement\"], \"hidden\": [\"vault\"] }", warnings.Add);
        Assert.Null(rules.ShownKind(new StructurePlacementRecord { Kind = "vault", Placed = true }));
        Assert.Equal("settlement", rules.ShownKind(new StructurePlacementRecord { Kind = "settlement", Placed = true }));
        Assert.Single(warnings);

        Assert.Empty(StructureScanRules.Parse("{ not json", warnings.Add).Shown);
        Assert.Empty(StructureScanRules.Load(Path.Combine(Path.GetTempPath(), "no_such_scan_structures.json")).Shown);
    }

    [Fact]
    public void EveryShownKind_HasItsCountWords_InEnglishAndGerman()
    {
        foreach (string code in new[] { "en", "de" })
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.DataDir(), "locales", code + ".json")));
            var keys = doc.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            foreach (string kind in Rules.Shown.Select(StructureScanRules.DisplayKind))
            {
                Assert.Contains("ui.overview.sites." + kind + "_one", keys);
                Assert.Contains("ui.overview.sites." + kind + "_many", keys);
            }

            foreach (string key in new[] { "ui.overview.sites", "ui.overview.sites_unvisited", "ui.overview.sites_none", "ui.overview.tier_4" })
            {
                Assert.Contains(key, keys);
            }

            Assert.All(Rules.LandingMap, k => Assert.Contains("ui.source." + k, keys)); // a nameless site's caption
        }
    }
}
