// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4297: the helm's two visit picks (#2724) that feed <see cref="CruiseInteractRules.Choose"/> — go over to the docked
/// friend's parked ship when it is at least as close as the station and the body, ask the friend at the helm only with
/// nothing else in range. The flight view wrote them inline before; the last test replays that version.
/// </summary>
public sealed class CruiseVisitFlagsTests
{
    [Theory]
    // prompt, distance, station, stationSq, body, bodySq → goesOver, asks
    [InlineData(ShipVisitPrompt.GoOver, 10f, false, 0f, false, 0f, true, false)]
    [InlineData(ShipVisitPrompt.GoOver, 10f, true, 100f, false, 0f, true, false)]   // a tie: the friend's ship wins
    [InlineData(ShipVisitPrompt.GoOver, 10f, true, 99f, false, 0f, false, false)]   // the station is closer
    [InlineData(ShipVisitPrompt.GoOver, 10f, false, 0f, true, 50f, false, false)]   // the body is closer
    [InlineData(ShipVisitPrompt.PartnerFlying, 10f, false, 0f, false, 0f, false, true)]
    [InlineData(ShipVisitPrompt.PartnerFlying, 64f, false, 0f, false, 0f, false, true)] // the visit range, inclusive
    [InlineData(ShipVisitPrompt.PartnerFlying, 64.1f, false, 0f, false, 0f, false, false)]
    [InlineData(ShipVisitPrompt.PartnerFlying, 10f, true, 900f, false, 0f, false, false)] // any station in range: no asking
    [InlineData(ShipVisitPrompt.PartnerFlying, 10f, false, 0f, true, 900f, false, false)]
    [InlineData(ShipVisitPrompt.Docked, 10f, false, 0f, false, 0f, false, false)]
    [InlineData(ShipVisitPrompt.None, 10f, false, 0f, false, 0f, false, false)]
    public void VisitFlags_PickGoOverOrAsk(ShipVisitPrompt prompt, float distance, bool station, float stationSq, bool body,
        float bodySq, bool goesOver, bool asks)
    {
        CruiseInteractRules.VisitFlags(prompt, distance, station, stationSq, body, bodySq, out bool over, out bool ask);
        Assert.Equal(goesOver, over);
        Assert.Equal(asks, ask);
    }

    /// <summary>The flight view's former inline picks (SpaceView.Flight.cs before #4297), replayed in every state.</summary>
    [Fact]
    public void VisitFlags_MatchTheFormerInlinePicks()
    {
        float[] distances = { 0f, 5f, 10f, 63.9f, 64f, 64.1f, 200f };
        float[] squares = { 0f, 24.9f, 25f, 100f, 99.9f, 100.1f, 5000f };
        var prompts = new[] { ShipVisitPrompt.None, ShipVisitPrompt.Docked, ShipVisitPrompt.PartnerFlying, ShipVisitPrompt.GoOver };
        foreach (var prompt in prompts)
        {
            foreach (float distance in distances)
            {
                foreach (bool station in new[] { false, true })
                {
                    foreach (bool body in new[] { false, true })
                    {
                        foreach (float stationSq in squares)
                        {
                            foreach (float bodySq in squares)
                            {
                                float visitSq = distance * distance;
                                bool visitCloser = (!station || visitSq <= stationSq) && (!body || visitSq <= bodySq);
                                bool oldOver = prompt == ShipVisitPrompt.GoOver && visitCloser;
                                bool oldAsk = prompt == ShipVisitPrompt.PartnerFlying && distance <= ShipVisitRules.VisitRange
                                    && !station && !body;
                                CruiseInteractRules.VisitFlags(prompt, distance, station, stationSq, body, bodySq,
                                    out bool over, out bool ask);
                                Assert.Equal(oldOver, over);
                                Assert.Equal(oldAsk, ask);
                            }
                        }
                    }
                }
            }
        }
    }
}
