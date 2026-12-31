// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>Every way a flight over a planet ends (#4790): the ship stands somewhere again or is in space, nobody else keeps seeing
/// it fly, and nothing the pilot carried is lost in the sky.</summary>
public sealed class AtmosphereFlightEndTests : IDisposable
{
    private readonly FlightArena _arena = new();
    private readonly PlayerSession _ada;

    public AtmosphereFlightEndTests()
    {
        _ada = _arena.Ada;
        _arena.Tick(0.1);
    }

    public void Dispose() => _arena.Dispose();

    [Theory]
    [InlineData("landing", "parked")]
    [InlineData("death", "parked")]
    [InlineData("climb", "in space")]
    [InlineData("trip", "in space")]
    [InlineData("instant trip", "parked")]
    [InlineData("jump", "in space")]
    [InlineData("station", "away")]
    [InlineData("snap", "parked")]
    [InlineData("coordinates", "parked")]
    [InlineData("to a player", "parked")]
    [InlineData("goto here", "parked")]
    [InlineData("goto there", "parked")]
    [InlineData("spectate", "gone")]
    [InlineData("leave", "gone")]
    public void AfterTheEnd_TheShipIsWhereItBelongs_AndNoGhostFlies(string how, string ship)
    {
        _ada.Ships[_ada.ActiveShipId].Modules.Add("jump_generator");
        _ada.State.LandedBodies.Add(_arena.Near);
        _ada.State.LandedBodies.Add(_arena.Station);
        _arena.LiftOff(_ada);
        FlightArena.Lift(_ada, _ada.Flight.Ceiling);
        _arena.Tick(0.2);
        Assert.Single(_arena.Transport.To<FlyingShips>(_arena.Bea)[^1].Ships);

        End(how);

        Assert.False(_ada.Flight.Airborne);
        Assert.Equal(how == "leave", _ada.State.InAirFlight);
        if (how != "leave")
        {
            Assert.Equal((false, AirborneSources.Ended), (Ended().Active, Ended().Source));
            Assert.Equal(ship == "in space", _arena.Server.InSpace("Ada"));
            Assert.Equal(ship == "parked", _arena.ShipStands(_ada));
        }

        if (ship == "parked")
        {
            AssertKnowsTheStations();
        }

        Assert.True(_ada.State.Position.Y < 1000f);
        _arena.Hush();
        _arena.Tick(0.5);
        Assert.Empty(Assert.Single(_arena.Transport.To<FlyingShips>(_arena.Bea)).Ships); // the one last word: the sky is empty
        Assert.Empty(_arena.Server.FlyingOverForTest(_arena.Home));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // over a body the pilot never landed on
    public void ADeathInTheAir_LeavesTheSalvageCapsuleAtTheParkedShip(bool elsewhere)
    {
        _arena.Rules.KeepInventoryOnDeath = false;
        _arena.Rules.DeathPenalty = DeathPenalty.Normal;
        ExpectTravelTo(_arena.Near);
        if (elsewhere)
        {
            _arena.FlyOver(_ada, _arena.Near);
        }
        else
        {
            _arena.LiftOff(_ada);
            _ada.State.Position = new Vector3f(_ada.State.Position.X + 300f, 180f, _ada.State.Position.Z);
        }

        _ada.State.Inventory.Add("stone", 12, 99);

        _arena.Server.KillPlayerForTest("Ada");

        _arena.AssertAboardTheParkedShip(_ada);
        _arena.Server.ServeForTest(_ada);
        var capsule = Assert.Single(_arena.Server.Containers, c => c.Kind == "salvage_capsule");
        _arena.AssertAtTheShip(_ada, new Vector3f(capsule.Position.X + 0.5f, capsule.Position.Y, capsule.Position.Z + 0.5f));
        Assert.Equal(elsewhere ? 1 : 0, _ada.State.Missions.Single(m => m.MissionId == "test_travel").ObjectiveProgress[0]);
        Assert.False(_ada.Flight.BodyNotBooked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // walking about in the ship meanwhile
    public void ADeathInOrbit_OverABodyOnlyFlownOver_CountsAsTheFirstLanding(bool insideTheShip)
    {
        ExpectTravelTo(_arena.Near);
        _arena.FlyOver(_ada, _arena.Near);
        FlightArena.Lift(_ada, _ada.Flight.Ceiling);
        _arena.Say(_ada, new ClimbToOrbitIntent());
        Assert.True(_arena.Server.InSpace("Ada"));
        if (insideTheShip)
        {
            _arena.Server.EnterShipInterior("Ada");
            Assert.NotEqual(_arena.Near, _ada.CurrentLocationId);
        }

        _arena.Server.KillPlayerForTest("Ada");

        Assert.Equal(_arena.Near, _ada.CurrentLocationId);
        _arena.AssertAboardTheParkedShip(_ada);
        Assert.Equal(1, _ada.State.Missions.Single(m => m.MissionId == "test_travel").ObjectiveProgress[0]);
        Assert.False(_ada.Flight.BodyNotBooked);
    }

    [Fact]
    public void ALandingOnTheListsWay_AfterAClimb_PutsThePilotOnTheGround()
    {
        _arena.FlyOver(_ada, _arena.Near);
        FlightArena.Lift(_ada, _ada.Flight.Ceiling);
        _arena.Say(_ada, new ClimbToOrbitIntent());

        _arena.Server.LandOnBody("Ada", string.Empty);

        _arena.AssertAboardTheParkedShip(_ada);
        Assert.Contains(_arena.Near, _ada.State.LandedBodies);
    }

    [Fact]
    public void InTheAir_NothingHurts_AndTheSuitFillsUp()
    {
        _arena.LiftOff(_ada);
        FlightArena.Lift(_ada, _ada.Flight.Ceiling);
        _ada.State.Oxygen = 40f;
        _ada.State.SuitEnergy = 40f;
        float hunger = _ada.State.Hunger;
        _arena.Hush();

        _arena.Tick(2);

        Assert.True(_ada.State.Oxygen >= 85f);
        Assert.True(_ada.State.SuitEnergy >= 75f);
        Assert.Equal(hunger, _ada.State.Hunger);
        Assert.False(_ada.State.AboveAtmosphere);
        Assert.True(_ada.Flight.Airborne);
        Assert.NotEmpty(_arena.Transport.To<PlayerStateUpdate>(_ada));
    }

    /// <summary>#4892: the lift-off emptied the list of the ship's stations; without a new one the client shows no console on the cockpit,
    /// and neither E nor the repair works there.</summary>
    private void AssertKnowsTheStations()
    {
        var cockpit = Assert.Single(_arena.Transport.To<ShipStations>(_ada)[^1].Stations, s => s.Type == "cockpit");
        _arena.AssertAtTheShip(_ada, new Vector3f(cockpit.X, cockpit.Y, cockpit.Z));
    }

    [Fact]
    public void AnObserverWhoStops_KnowsTheStationsOfTheShipThatStandsAgain()
    {
        Command("spectate", "on");
        Assert.False(_arena.ShipStands(_ada));
        _arena.Hush();

        Command("spectate", "off");

        Assert.True(_arena.ShipStands(_ada));
        AssertKnowsTheStations();
    }

    private AirborneState Ended() => _arena.Transport.To<AirborneState>(_ada)[^1];

    private void End(string how)
    {
        switch (how)
        {
            case "landing": _arena.Server.LandFromAirForTest(_ada, GameEventKeys.AirLandedPad); break;
            case "death": _arena.Server.KillPlayerForTest("Ada"); break;
            case "climb": _arena.Say(_ada, new ClimbToOrbitIntent()); break;
            case "trip": _arena.Say(_ada, new TravelIntent { DestinationBodyId = _arena.Near }); break;
            case "instant trip": _arena.Server.Travel("Ada", _arena.Near); break;
            case "jump": _arena.Server.HyperjumpToSystem("Ada", _arena.SystemOf(_arena.Far)); break;
            case "station": _arena.Server.Travel("Ada", _arena.Station); break;
            case "snap": Command("goto", _arena.Home + " 40 90 40"); break;
            case "coordinates": _arena.Server.HandleForTest(_ada, new AdminCommandIntent { Command = "teleport_to_location", X = 40f, Y = 90f, Z = 40f }); break;
            case "to a player": _arena.Server.HandleForTest(_ada, new AdminCommandIntent { Command = "teleport_to_player", TargetPlayer = "Bea" }); break;
            case "goto here": Command("goto", "Bea"); break;
            case "goto there": Command("goto", _arena.Near + " 0 120 0"); break;
            case "spectate": Command("spectate", "on"); break;
            case "leave": _arena.Server.DisconnectLocalPlayerForTest("Ada"); break;
            default: throw new ArgumentOutOfRangeException(nameof(how), how, null);
        }
    }

    private void Command(string command, string argument)
        => _arena.Server.HandleForTest(_ada, new AdminCommandIntent { Command = command, StringArg = argument });

    private void ExpectTravelTo(string bodyId)
    {
        _arena.Server.AddMissionDefForTest(new MissionDefinition
        {
            Id = "test_travel",
            Source = MissionSource.System,
            Active = true,
            Objectives = { new MissionObjective { Type = MissionObjectiveType.Travel, Target = bodyId, Required = 1 } },
        });
        _ada.State.Missions.Add(new MissionProgress { MissionId = "test_travel", Status = MissionStatus.Active, ObjectiveProgress = { 0 } });
    }
}
