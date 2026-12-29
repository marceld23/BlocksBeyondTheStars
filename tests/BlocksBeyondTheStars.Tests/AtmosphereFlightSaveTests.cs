// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A player who leaves in the air, or whose server dies while they fly, wakes up aboard the parked ship (#4790).</summary>
public sealed class AtmosphereFlightSaveTests : IDisposable
{
    private readonly FlightArena _arena = new();

    public void Dispose() => _arena.Dispose();

    [Theory]
    [InlineData("leave", false)]
    [InlineData("stop", false)]
    [InlineData("crash", false)]
    [InlineData("leave", true)] // over a body the pilot never landed on
    [InlineData("stop", true)]
    [InlineData("crash", true)]
    public void WhoeverWasInTheAir_WakesUpAboardTheParkedShip(string how, bool elsewhere)
    {
        var ada = _arena.Ada;
        ada.State.Inventory.Add("stone", 12, 99);
        int stones = ada.State.Inventory.CountOf("stone");
        if (elsewhere)
        {
            _arena.FlyOver(ada, _arena.Near);
        }
        else
        {
            _arena.LiftOff(ada);
        }

        ada.State.Position = new Vector3f(ada.State.Position.X + 200f, 190f, ada.State.Position.Z);

        if (how == "leave")
        {
            _arena.Server.DisconnectLocalPlayerForTest("Ada");
            Assert.True(ada.State.InAirFlight);
            ada = _arena.JoinAgain();
        }
        else
        {
            ada = _arena.Restart(crash: how == "crash");
        }

        Assert.Equal(elsewhere ? _arena.Near : _arena.Home, ada.CurrentLocationId);
        Assert.False(ada.State.InAirFlight);
        Assert.False(ada.Flight.Airborne);
        _arena.AssertAboardTheParkedShip(ada);
        Assert.Equal(stones, ada.State.Inventory.CountOf("stone"));
        Assert.Equal(elsewhere, ada.Flight.BodyNotBooked);
        _arena.Tick(0.5);
        _arena.AssertAboardTheParkedShip(ada);
    }

    [Fact]
    public void AfterACrashOverANewBody_TheNextLandingThere_IsStillTheFirst()
    {
        _arena.FlyOver(_arena.Ada, _arena.Near);
        var ada = _arena.Restart(crash: true);
        _arena.Server.AddMissionDefForTest(new MissionDefinition
        {
            Id = "test_travel",
            Source = MissionSource.System,
            Active = true,
            Objectives = { new MissionObjective { Type = MissionObjectiveType.Travel, Target = _arena.Near, Required = 1 } },
        });
        ada.State.Missions.Add(new MissionProgress { MissionId = "test_travel", Status = MissionStatus.Active, ObjectiveProgress = { 0 } });

        _arena.LiftOff(ada);
        _arena.Server.LandFromAirForTest(ada, GameEventKeys.AirLandedPad);

        Assert.Equal(1, ada.State.Missions.Single(m => m.MissionId == "test_travel").ObjectiveProgress[0]);
    }

    [Fact]
    public void AfterAClimb_TheSaveHoldsAPlaceOnTheGround()
    {
        var ada = _arena.Ada;
        _arena.FlyOver(ada, _arena.Near);
        FlightArena.Lift(ada, ada.Flight.Ceiling);
        float sky = ada.State.Position.Y;
        _arena.Say(ada, new ClimbToOrbitIntent());
        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.True(ada.State.Position.Y < sky - 20f);

        ada = _arena.Restart(crash: true);

        Assert.True(ada.State.Position.Y < sky - 20f);
        Assert.False(ada.State.InAirFlight);
    }
}
