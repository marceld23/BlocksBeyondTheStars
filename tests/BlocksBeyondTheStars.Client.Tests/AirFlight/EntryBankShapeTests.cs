// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: the closed clouds hide the world and never the ship, whatever its size and wherever the camera stands.</summary>
public sealed class EntryBankShapeTests
{
    // The sphere of the bank is made of 24 x 12 flat pieces; the middle of a piece is this much nearer than its corners.
    private static readonly float Flattest = MathF.Cos(MathF.PI / 24f) * MathF.Cos(MathF.PI / 24f);

    [Fact]
    public void TheWholeHull_IsBeforeTheClosedClouds()
    {
        for (float toShip = 0f; toShip <= 40f; toShip += 2f) // the camera of the flight stands up to 36 blocks away
        {
            for (float hull = 1f; hull <= 80f; hull += 1f)
            {
                float closes = (toShip + EntryBankShape.Reach(toShip, hull)) * Flattest;
                Assert.True(closes > toShip + hull, $"{toShip} {hull}");
            }
        }
    }

    [Theory]
    [InlineData(12f, 3f)]    // low over a summit
    [InlineData(12f, 300f)]
    [InlineData(-6f, 8f)]    // the camera looks up at the ship
    public void TheyClose_BetweenTheShipAndTheGround(float eyeOverShip, float shipOverGround)
    {
        float depth = EntryBankShape.Depth(eyeOverShip, shipOverGround);
        Assert.True(depth > eyeOverShip);
        Assert.True(depth < eyeOverShip + shipOverGround);
    }

    /// <summary>On the ground, or with the eye in it, there is still a way to look down.</summary>
    [Fact]
    public void TheyNeverCloseInTheEye() => Assert.True(EntryBankShape.Depth(-5f, 0f) >= 1f);
}
