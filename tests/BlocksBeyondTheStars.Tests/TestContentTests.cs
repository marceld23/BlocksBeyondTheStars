// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The shared test content and its tripwire (#4295): one copy per process, a fresh copy on request, and a
/// checksum that sees a changed definition but not the caches that fill while tests read.</summary>
public sealed class TestContentTests
{
    [Fact]
    public void Shared_IsOneCopy_FreshIsANewOne()
    {
        var shared = TestContent.Shared;

        Assert.Same(shared, TestContent.Shared);
        Assert.NotSame(shared, TestContent.Fresh());
    }

    [Fact]
    public void Fingerprint_IsTheSameForTwoLoads()
    {
        Assert.Equal(TestContent.Fingerprint(TestContent.Shared), TestContent.Fingerprint(TestContent.Fresh()));
    }

    [Fact]
    public void Fingerprint_NoticesAChangedDefinition()
    {
        var content = TestContent.Fresh();
        var before = TestContent.Fingerprint(content);

        content.Blocks["stone"].Hardness += 1f;

        var after = TestContent.Fingerprint(content);
        Assert.Contains("_blocks", before.Keys.Where(k => before[k] != after[k]));
    }

    [Fact]
    public void Fingerprint_NoticesAnAddedListEntry()
    {
        var content = TestContent.Fresh();
        var before = TestContent.Fingerprint(content);

        var planet = content.Planets.Values.First(p => p.Biomes.Count > 0);
        planet.Biomes.Add(planet.Biomes[0]);

        Assert.NotEqual(before["_planets"], TestContent.Fingerprint(content)["_planets"]);
    }

    [Fact]
    public void Fingerprint_IgnoresTheCachesThatFillWhileTestsRead()
    {
        var content = TestContent.Fresh();
        var before = TestContent.Fingerprint(content);

        _ = content.Categories;
        _ = content.MarketValues;
        _ = content.LocaleCoverage(GameLocale.German);
        _ = content.GetPlanetMap("moon");

        Assert.Equal(before, TestContent.Fingerprint(content));
    }
}

/// <summary>The tripwire's last look (#4295): runs in the sequential collection, which xunit starts after every
/// parallel class has finished, and fails when any test of the run changed <see cref="TestContent.Shared"/>.</summary>
[Collection(RealTimeSensitiveCollection.Name)]
public sealed class TestContentEndOfRunTests
{
    [Fact]
    public void SharedContent_IsUnchangedAtTheEndOfTheRun()
    {
        string? failure = TestContent.VerifyNow();

        Assert.True(failure is null, failure);
    }
}
