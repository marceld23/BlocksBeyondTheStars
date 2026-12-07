// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4297: the flight scene's sphere shells and the station search, each once for the helm and the spacewalk (both
/// carried a copy before).
/// </summary>
public sealed class SpaceKeepOutTests
{
    [Fact]
    public void APointInside_GoesToTheSurface_StraightOutFromTheCentre()
    {
        var centre = new Vector3(10f, 0f, 0f);
        var pushed = SpaceKeepOut.PushOutOfSphere(new Vector3(12f, 0f, 0f), centre, 5f);
        Assert.Equal(new Vector3(15f, 0f, 0f), pushed);

        var diagonal = SpaceKeepOut.PushOutOfSphere(new Vector3(11f, 1f, 1f), centre, 3f);
        Assert.Equal(3f, (diagonal - centre).Length(), 4);
        Assert.Equal(diagonal.Y, diagonal.Z); // the direction is kept
    }

    [Fact]
    public void APointOutside_OnTheSurface_OrOnTheVeryCentre_StaysWhereItIs()
    {
        var centre = new Vector3(0f, 0f, 0f);
        Assert.Equal(new Vector3(7f, 0f, 0f), SpaceKeepOut.PushOutOfSphere(new Vector3(7f, 0f, 0f), centre, 5f));
        Assert.Equal(new Vector3(5f, 0f, 0f), SpaceKeepOut.PushOutOfSphere(new Vector3(5f, 0f, 0f), centre, 5f));
        Assert.Equal(centre, SpaceKeepOut.PushOutOfSphere(centre, centre, 5f)); // no direction to push along
    }

    /// <summary>The flight view's former inline arithmetic (component-wise, as Unity's Vector3 does it), replayed float
    /// for float.</summary>
    [Fact]
    public void ThePush_MatchesTheFormerInlineArithmetic()
    {
        var random = new Random(4297);
        for (int i = 0; i < 2000; i++)
        {
            var c = new Vector3(Next(random), Next(random), Next(random));
            var p = c + new Vector3(Next(random) * 0.02f, Next(random) * 0.02f, Next(random) * 0.02f);
            float r = 1f + (float)random.NextDouble() * 20f;

            float dx = p.X - c.X, dy = p.Y - c.Y, dz = p.Z - c.Z;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            var expected = dist < r && dist > 0.0001f
                ? new Vector3(c.X + dx / dist * r, c.Y + dy / dist * r, c.Z + dz / dist * r)
                : p;
            Assert.Equal(expected, SpaceKeepOut.PushOutOfSphere(p, c, r));
        }
    }

    [Fact]
    public void TheNearestInRange_IsStrictlyNearer_AndTheFirstOfTwoEqualStays()
    {
        var pick = new NearestInRange(100f);
        Assert.False(pick.Offer(100f)); // the range itself is out
        Assert.False(pick.Found);
        Assert.True(pick.Offer(60f));
        Assert.False(pick.Offer(60f));  // a tie keeps the first
        Assert.False(pick.Offer(80f));
        Assert.True(pick.Offer(20f));
        Assert.True(pick.Found);
        Assert.Equal(20f, pick.Best);
    }

    private static float Next(Random random) => (float)(random.NextDouble() * 2000.0 - 1000.0);
}
