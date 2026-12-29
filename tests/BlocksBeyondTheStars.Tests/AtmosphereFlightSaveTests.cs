// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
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

    [Theory]
    [InlineData("left in the air", false)]
    [InlineData("left in the air", true)] // the body was visited on an earlier trip
    [InlineData("crash in the air", true)]
    [InlineData("left in orbit", true)]
    [InlineData("crash in orbit", true)]
    [InlineData("crash in orbit", false)]
    public void WhoeverHasYetToLandOnABody_StillHasToAfterComingBack(string how, bool visited)
    {
        var ada = _arena.Ada;
        if (visited)
        {
            ada.State.LandedBodies.Add(_arena.Near);
        }

        _arena.FlyOver(ada, _arena.Near);
        if (how.EndsWith("orbit"))
        {
            Climb(ada);
        }

        if (how.StartsWith("crash"))
        {
            ada = _arena.Restart(crash: true);
        }
        else
        {
            _arena.Server.DisconnectLocalPlayerForTest("Ada");
            ada = _arena.JoinAgain();
        }

        Assert.True(ada.Flight.BodyNotBooked);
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
    public void WhoeverQuitsInsideTheShip_WakesUpAtHome_AndHasNothingToLandOnAnyMore()
    {
        _arena.FlyOver(_arena.Ada, _arena.Near);
        Climb(_arena.Ada);
        _arena.Server.EnterShipInterior("Ada");

        var ada = _arena.Restart(crash: false);

        Assert.Equal(_arena.Home, ada.CurrentLocationId);
        Assert.False(ada.Flight.BodyNotBooked);
    }

    [Fact]
    public void AfterAClimb_TheSaveHoldsAPlaceOnTheGround()
    {
        var ada = _arena.Ada;
        _arena.FlyOver(ada, _arena.Near);
        float sky = Climb(ada);
        Assert.True(ada.State.Position.Y < sky - 20f);

        ada = _arena.Restart(crash: true);

        _arena.AssertAboardTheParkedShip(ada);
        Assert.False(ada.State.InAirFlight);
    }

    [Theory]
    [InlineData("climb")]
    [InlineData("jump")]
    public void WhoeverLeavesInOrbit_WhileAnotherShipStandsOnTheFirstPad_WakesUpAboardTheirOwn(string how)
    {
        var ada = _arena.Ada;
        if (how == "climb")
        {
            _arena.FlyOver(ada, _arena.Near);
            Climb(ada);
        }
        else
        {
            ada.Ships[ada.ActiveShipId].Modules.Add("jump_generator");
            _arena.Bea.Ships[_arena.Bea.ActiveShipId].Modules.Add("jump_generator");
            _arena.Launch(ada);
            _arena.Server.HyperjumpToSystem("Ada", _arena.SystemOf(_arena.Far));
        }

        Assert.True(_arena.Server.InSpace("Ada"));
        _arena.Server.Travel("Bea", ada.CurrentLocationId);
        _arena.Launch(_arena.Bea);
        _arena.Server.LandOnBody("Bea", string.Empty, 0);
        Assert.Equal((0, ada.CurrentLocationId), (_arena.Bea.AssignedPadIndex, _arena.Bea.CurrentLocationId));

        _arena.Server.DisconnectLocalPlayerForTest("Ada");
        ada = _arena.JoinAgain();

        Assert.NotEqual(0, ada.AssignedPadIndex);
        _arena.AssertAboardTheParkedShip(ada);
    }

    /// <summary>A trip on the map claims the pad it goes to at once. Who leaves while the ship is still going up wakes up where the trip
    /// began, aboard: neither at the ship's place on the planet before, nor where it stood before the pad of the trip was claimed.</summary>
    [Theory]
    [InlineData("in the air")]
    [InlineData("parked")]
    public void WhoeverLeavesAsATripBegins_WakesUpAboard(string from)
    {
        var ada = _arena.Ada;
        ada.State.LandedBodies.Add(_arena.Near);
        string goal = from == "parked" ? _arena.Near : _arena.Home;
        if (from != "parked")
        {
            _arena.FlyOver(ada, _arena.Near);
        }

        string start = ada.CurrentLocationId;
        _arena.Say(ada, new TravelIntent { DestinationBodyId = goal, PadIndex = 3 });
        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.Equal((3, start), (ada.AssignedPadIndex, ada.CurrentLocationId));

        ada = _arena.Restart(crash: true);

        Assert.Equal(start, ada.CurrentLocationId);
        _arena.AssertAboardTheParkedShip(ada);
    }

    /// <summary>From the top of the sky into orbit; returns how high that was.</summary>
    private float Climb(PlayerSession who)
    {
        FlightArena.Lift(who, who.Flight.Ceiling);
        float sky = who.State.Position.Y;
        _arena.Say(who, new ClimbToOrbitIntent());
        Assert.True(_arena.Server.InSpace(who.State.PlayerId));
        return sky;
    }
}
