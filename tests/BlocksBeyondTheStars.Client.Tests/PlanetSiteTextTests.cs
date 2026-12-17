// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4437: the Guardian scanner's structure block of a planet scan — one line per kind with the game's singular/plural pair,
/// "nobody has been here" for an unvisited body, nothing at all below tier 4 — and the settlements the landing chooser reads
/// from a body's pad list.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class PlanetSiteTextTests
{
    private static readonly Dictionary<string, string> Words = new(StringComparer.Ordinal)
    {
        ["ui.overview.sites_unvisited"] = "Nobody has been here yet.",
        ["ui.overview.sites_none"] = "No buildings out in the open.",
        ["ui.overview.sites.settlement_one"] = "1 settlement",
        ["ui.overview.sites.settlement_many"] = "{n} settlements",
        ["ui.overview.sites.factory_one"] = "1 factory",
        ["ui.overview.sites.factory_many"] = "{n} factories",
    };

    private static string L(string key) => Words.TryGetValue(key, out var text) ? text : key;

    [Fact]
    public void BelowTier4_OrFromAnOlderServer_ThereIsNoBlock()
    {
        Assert.Empty(PlanetSiteText.Lines(null, L));
        Assert.Empty(PlanetSiteText.Lines(new PlanetScanResult { Tier = 3 }, L));
    }

    [Fact]
    public void AnUnvisitedBody_SaysSo()
        => Assert.Equal(new[] { "Nobody has been here yet." },
            PlanetSiteText.Lines(new PlanetScanResult { SitesKnown = true, SitesVisited = false }, L));

    [Fact]
    public void AVisitedBody_ListsEachKind_WithItsSingularOrPlural_InTheServersOrder()
    {
        var report = new PlanetScanResult
        {
            SitesKnown = true,
            SitesVisited = true,
            Sites = new[]
            {
                new NetPlanetSite { Kind = "settlement", Count = 3 },
                new NetPlanetSite { Kind = "factory", Count = 1 },
                new NetPlanetSite { Kind = "newer_kind", Count = 2 },
            },
        };
        Assert.Equal(new[] { "3 settlements", "1 factory", "newer_kind: 2" }, PlanetSiteText.Lines(report, L));
    }

    [Fact]
    public void AVisitedBody_WithNothingInTheOpen_SaysThat()
        => Assert.Equal(new[] { "No buildings out in the open." },
            PlanetSiteText.Lines(new PlanetScanResult { SitesKnown = true, SitesVisited = true }, L));

    [Fact]
    public void TheLandingChooser_ReadsTheSitesOfTheBodyItShows()
    {
        var book = new LandingPadLists();
        Assert.Empty(book.SitesFor("moon"));
        book.Apply(new LandingPadList { BodyId = "moon", Sites = new[] { new NetLandingSite { Kind = "city", Name = "Harbour City", X = 5, Z = 6 } } });
        book.Apply(new LandingPadList { BodyId = "home" }); // an older server's list, or no Guardian scanner
        Assert.Equal("Harbour City", Assert.Single(book.SitesFor("moon")).Name);
        Assert.Empty(book.SitesFor("home"));
        Assert.Empty(book.SitesFor(null));
    }
}
