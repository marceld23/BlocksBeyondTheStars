// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>Taking off by hand and climbing into orbit (#4798), and the trips that begin in the air.</summary>
public sealed class LiftOffAndClimbTests : IDisposable
{
    private readonly FlightArena _arena = new();
    private readonly PlayerSession _ada;

    public LiftOffAndClimbTests()
    {
        _ada = _arena.Ada;
        _arena.Tick(0.1);
        _arena.Hush();
    }

    public void Dispose() => _arena.Dispose();

    [Fact]
    public void ALiftOff_ShowsThePilotTheirOwnShip_BeforeItIsInTheAir()
    {
        _arena.LiftOff(_ada);

        var told = _arena.Transport.To(_ada);
        var own = Assert.Single(told.OfType<SpaceShipDesign>());
        Assert.Equal(("ship:Ada", "ship", true), (own.Id, own.Kind, own.HatchKnown));
        Assert.NotEmpty(own.HatchX);
        Assert.True(told.IndexOf(own) < told.FindIndex(m => m is AirborneState));
    }

    [Fact]
    public void ALiftOff_TakesTheShipOffTheGround_AndKeepsItsPlace()
    {
        var place = _ada.Claim;
        _arena.Server.ServeForTest(_ada);
        var (origin, size) = _arena.Server.LandedShipBoundsForTest("Ada");

        _arena.LiftOff(_ada);

        Assert.False(_arena.ShipStands(_ada));
        Assert.Equal(place, _ada.Claim);
        Assert.True(_ada.State.AboardShip);
        Assert.False(_arena.Server.InSpace("Ada"));
        Assert.Empty(_arena.Transport.To<WorldReset>(_ada));
        var air = Assert.Single(_arena.Transport.To<AirborneState>(_ada));
        Assert.Equal((true, AirborneSources.LiftOff, 0f, 0f), (air.Active, air.Source, air.Yaw, air.Speed));
        Assert.Equal((origin.X + (size.X / 2f), (float)origin.Y, origin.Z + (size.Z / 2f)), (air.X, air.Y, air.Z));
        Assert.Equal(_arena.Home, Assert.Single(_arena.Events.Of(GameEventKeys.AirLiftOff)).Arg);
        Assert.Empty(_arena.Events.Of(GameEventKeys.SpaceEnter));
    }

    [Fact]
    public void ALiftOff_EndsWhatThePilotWasDoingOnTheGround()
    {
        _ada.State.Seated = true;
        _ada.State.Gliding = true;

        _arena.LiftOff(_ada);

        Assert.False(_ada.State.Seated);
        Assert.False(_ada.State.Gliding);
    }

    [Theory]
    [InlineData("rule", "@srv.space.flight_disabled")]
    [InlineData("on foot", "@srv.space.board_first")]
    [InlineData("in space", "@srv.flight.no_flight_here")]
    [InlineData("wreck", "@srv.space.wrecked")]
    public void ALiftOff_IsRefused(string why, string reason)
    {
        switch (why)
        {
            case "rule": _arena.Rules.FreeSpaceFlight = false; break;
            case "on foot": _ada.State.AboardShip = false; break;
            case "in space": _arena.Launch(_ada); break;
            default: _ada.Ships[_ada.ActiveShipId].Downed = true; break;
        }

        _arena.Say(_ada, new LiftOffIntent());

        var answer = Assert.Single(_arena.Transport.To<AirborneState>(_ada));
        Assert.Equal((false, AirborneSources.Ended, reason), (answer.Active, answer.Source, answer.Reason));
        Assert.Equal(AirFlightPhase.None, _ada.Flight.Phase);
        Assert.Equal(why != "in space", _arena.ShipStands(_ada));
    }

    [Fact]
    public void AClimb_BelowTheTopOfTheSky_IsRefused_WithAnAnswer()
    {
        _arena.LiftOff(_ada);
        _arena.Hush();

        _arena.Say(_ada, new ClimbToOrbitIntent());

        var answer = Assert.Single(_arena.Transport.To<AirborneState>(_ada));
        Assert.Equal((true, AirborneSources.Correction, "@srv.flight.climb_higher"), (answer.Active, answer.Source, answer.Reason));
        Assert.True(_ada.Flight.Airborne);
    }

    [Theory]
    [InlineData(false, 0f)]
    [InlineData(true, 5000f)] // far outside the shell
    [InlineData(true, 1f)]    // inside the body
    public void AClimb_OpensTheSpaceScene_AtAPlaceOverTheBody(bool proposal, float distance)
    {
        var place = _ada.Claim;
        _arena.LiftOff(_ada);
        FlightArena.Lift(_ada, _ada.Flight.Ceiling - AtmosphereFlightRules.ClimbBand);
        _arena.Hush();

        _arena.Say(_ada, new ClimbToOrbitIntent { HasOrbitPose = proposal, OrbitX = SystemBodyLayout.HomeX + distance, OrbitY = SystemBodyLayout.HomeY, OrbitZ = SystemBodyLayout.HomeZ, OrbitYaw = 33f });

        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.False(_ada.Flight.Airborne);
        Assert.False(_ada.State.InAirFlight);
        Assert.Equal(place, _ada.Claim);
        var told = _arena.Transport.To(_ada);
        int ended = told.FindIndex(m => m is AirborneState { Active: false });
        int space = told.FindIndex(m => m is SpaceState);
        Assert.True(ended >= 0 && space > ended);
        var state = (SpaceState)told[space];
        Assert.True(state.FromAir && state.SkipLaunch && state.HasResumePose);
        Assert.Equal(proposal ? 33f : 0f, state.ResumeYaw);
        var body = _arena.Server.Galaxy.FindBody(_arena.Home)!;
        double radius = ((IAtmosphereFlightHost)_arena.Server).HomeRadiusOf(body.Id);
        double away = Math.Sqrt(Math.Pow(state.ResumeX - SystemBodyLayout.HomeX, 2) + Math.Pow(state.ResumeY - SystemBodyLayout.HomeY, 2) + Math.Pow(state.ResumeZ - SystemBodyLayout.HomeZ, 2));
        Assert.InRange(away, radius + AtmosphereFlightRules.OrbitShellMin - 0.1, radius + AtmosphereFlightRules.OrbitShellMax + 0.1);
        Assert.Equal(GameEventKeys.SpaceLaunch, Assert.Single(_arena.Events.Of(GameEventKeys.SpaceEnter)).Arg);
        Assert.Equal(_arena.Home, Assert.Single(_arena.Events.Of(GameEventKeys.AirClimbed)).Arg);
        Assert.Equal(_ada.State.RespawnPoint, _ada.State.Position); // not the place in the sky
    }

    [Fact]
    public void AClimb_ThatSpaceRefuses_ParksTheShip()
    {
        _arena.LiftOff(_ada);
        _ada.State.AboardShip = false; // nothing in the air does this; the gate behind the climb says no

        ((IAtmosphereFlightHost)_arena.Server).ClimbIntoSpace(_ada, new SpacePlayerPose(new Vector3f(0f, 0f, 0f), 0f, false));

        Assert.False(_arena.Server.InSpace("Ada"));
        Assert.False(_ada.Flight.Airborne);
        _arena.AssertAboardTheParkedShip(_ada);
    }

    [Fact]
    public void WithSpaceFlightSwitchedOff_TheFlightGoesOn_AndTheClimbIsRefused()
    {
        _arena.LiftOff(_ada);
        FlightArena.Lift(_ada, _ada.Flight.Ceiling);
        _arena.Hush();
        _arena.Rules.FreeSpaceFlight = false;

        _arena.Say(_ada, new ClimbToOrbitIntent());

        Assert.Equal("@srv.space.flight_disabled", Assert.Single(_arena.Transport.To<AirborneState>(_ada)).Reason);
        Assert.True(_ada.Flight.Airborne);
    }

    [Fact]
    public void ATripOverTheMap_FromTheAir_ReachesItsGoal()
    {
        _ada.State.LandedBodies.Add(_arena.Near);
        _arena.LiftOff(_ada);
        _arena.Hush();

        _arena.Say(_ada, new TravelIntent { DestinationBodyId = _arena.Near });

        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.False(_ada.Flight.Airborne);
        Assert.True(Assert.Single(_arena.Transport.To<SpaceState>(_ada)).FromAir);
        _arena.Say(_ada, new TransitLaunchDoneIntent());
        Assert.Equal(_arena.Near, _ada.CurrentLocationId);
        _arena.AssertAboardTheParkedShip(_ada);
    }

    [Fact]
    public void ATripThatIsRefused_LeavesTheShipInTheAir_WithItsPlace()
    {
        var place = _ada.Claim;
        _arena.LiftOff(_ada);

        _arena.Say(_ada, new TravelIntent { DestinationBodyId = _arena.Far }); // never visited

        Assert.True(_ada.Flight.Airborne);
        Assert.Equal(place, _ada.Claim);
    }

    [Fact]
    public void ATripWhoseLaunchIsRefused_ParksTheShip_AtItsOldPlace()
    {
        var place = _ada.Claim;
        _ada.State.LandedBodies.Add(_arena.Near);
        _arena.LiftOff(_ada);
        _ada.State.AboardShip = false; // nothing in the game does this: the last check of the launch says no

        _arena.Say(_ada, new TravelIntent { DestinationBodyId = _arena.Near, PadIndex = 2 });

        Assert.False(_ada.Flight.Airborne);
        Assert.False(_ada.Transit.AutomaticTransit);
        Assert.Equal(place, _ada.Claim);
        Assert.Equal(_arena.Home, _ada.CurrentLocationId);
        _arena.AssertAboardTheParkedShip(_ada);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AJumpBetweenTheStars_FromTheAir_Arrives(bool takeOffFirst)
    {
        _ada.Ships[_ada.ActiveShipId].Modules.Add("jump_generator");
        _arena.LiftOff(_ada);

        _arena.Server.HyperjumpToSystem("Ada", _arena.SystemOf(_arena.Far), takeOffFirst);
        _arena.Say(_ada, new TransitLaunchDoneIntent());

        Assert.False(_ada.Flight.Airborne);
        Assert.False(_ada.State.InAirFlight);
        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.Equal(_arena.SystemOf(_arena.Far), _arena.SystemOf(_ada.CurrentLocationId));
    }

    [Fact]
    public void TheHelmsLaunch_AndTheWayBackDown_AreNothingInTheAir()
    {
        _arena.LiftOff(_ada);

        _arena.Say(_ada, new EnterSpaceIntent());
        _arena.Say(_ada, new LeaveSpaceIntent());

        Assert.True(_ada.Flight.Airborne);
        Assert.False(_arena.Server.InSpace("Ada"));
        Assert.False(_arena.ShipStands(_ada));
    }
}
