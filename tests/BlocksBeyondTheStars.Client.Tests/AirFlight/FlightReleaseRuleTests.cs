// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4794: nobody drops out of the sky between the last word of a flight and what follows it.</summary>
public sealed class FlightReleaseRuleTests
{
    [Theory]
    [InlineData(false, false, false, 0f, FlightRelease.Keep)]       // the place on the ground is still on its way
    [InlineData(false, true, false, 0f, FlightRelease.ToGround)]    // … and there it is
    [InlineData(false, false, false, 2.9f, FlightRelease.Keep)]
    [InlineData(false, false, false, 3f, FlightRelease.ToGround)]   // nobody is held for ever
    [InlineData(false, false, true, 0f, FlightRelease.Keep)]        // the space view waits for the clouds of a climb
    [InlineData(false, true, true, 60f, FlightRelease.Keep)]        // however long they take
    [InlineData(true, false, true, 0f, FlightRelease.ToSpace)]
    [InlineData(true, true, false, 9f, FlightRelease.ToSpace)]
    public void WhoComesNext_GetsTheFrame(bool spaceView, bool awaitsGround, bool inSpace, float held, FlightRelease expected)
        => Assert.Equal(expected, FlightReleaseRule.Decide(spaceView, awaitsGround, inSpace, held));
}
