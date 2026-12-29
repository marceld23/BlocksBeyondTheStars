// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary><see cref="StructureFootprints.FirstNear"/> (#4795): the building a landing ship would come too close to, over both seams of
/// the map.</summary>
public sealed class StructureFootprintNearTests
{
    private const int Around = 1000, Period = 500;

    private static StructureFootprints With(string kind, int minX, int minZ, int maxX, int maxZ)
    {
        var all = new StructureFootprints { Circumference = Around };
        all.Add(kind, minX, minZ, maxX, maxZ, margin: 0);
        return all;
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(40, false)]
    public void ABuilding_IsNearWithinTheMargin(int x, bool near)
        => Assert.Equal(near, With("tower", 0, 0, 10, 10).FirstNear(x, 5, 4, 4, Period, _ => 6) is not null);

    [Fact]
    public void BothSeams_AreClosed()
    {
        Assert.NotNull(With("tower", 990, 0, 999, 10).FirstNear(5, 5, 4, 4, Period, _ => 6));
        Assert.NotNull(With("tower", 0, 0, 5, 10).FirstNear(995, 5, 4, 4, Period, _ => 6));
        Assert.NotNull(With("tower", 100, 240, 110, 249).FirstNear(105, -246, 4, 4, Period, _ => 6));
        Assert.Null(With("tower", 100, 200, 110, 210).FirstNear(105, -246, 4, 4, Period, _ => 6));
    }

    [Fact]
    public void AKindWithANegativeMargin_IsNoObstacle()
    {
        var all = With("cellar", 0, 0, 10, 10);
        all.Add("tower", 0, 0, 10, 10, margin: 0);

        Assert.Equal("tower", all.FirstNear(5, 5, 4, 4, Period, kind => kind == "cellar" ? -1 : 6)?.Kind);
        Assert.Null(all.FirstNear(5, 5, 4, 4, Period, _ => -1));
    }
}
