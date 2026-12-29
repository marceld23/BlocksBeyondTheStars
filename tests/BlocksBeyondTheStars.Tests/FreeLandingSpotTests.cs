// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using BlocksBeyondTheStars.Shared.Flight;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The saved text of a ship's place on open ground (#4795).</summary>
public sealed class FreeLandingSpotTests
{
    [Theory]
    [InlineData("sys0-p1", 12, 64, -300)]
    [InlineData("guardian_finale-core", 0, -5, 0)]
    [InlineData("a|b", 5999, 200, 1499)] // the last bar parts the id from the cell
    public void Text_ThereAndBack(string bodyId, int x, int deckY, int z)
    {
        var spot = new FreeLandingSpot(bodyId, x, deckY, z);

        Assert.Equal(FormattableString.Invariant($"{bodyId}|{x},{deckY},{z}"), spot.ToString());
        Assert.Equal(spot, FreeLandingSpot.Parse(spot.ToString()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sys0-p1")]
    [InlineData("|1,2,3")]
    [InlineData("sys0-p1|")]
    [InlineData("sys0-p1|1,2")]
    [InlineData("sys0-p1|1,2,3,4")]
    [InlineData("sys0-p1|1,2,x")]
    [InlineData("sys0-p1|1.5,2,3")]
    [InlineData("sys0-p1|1, 2,3")]
    [InlineData("sys0-p1|1,2,99999999999")]
    public void BrokenText_IsNoSpot(string? text) => Assert.Null(FreeLandingSpot.Parse(text));

    [Fact]
    public void Text_IsTheSameInEveryCulture()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            var odd = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            odd.NumberFormat.NegativeSign = "~";
            CultureInfo.CurrentCulture = odd;
            var spot = new FreeLandingSpot("p", -1, -2, -3);

            Assert.Equal("p|-1,-2,-3", spot.ToString());
            Assert.Equal(spot, FreeLandingSpot.Parse("p|-1,-2,-3"));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
