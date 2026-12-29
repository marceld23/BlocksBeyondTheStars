// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Reflection;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The dive from space into a body's sky (#4793): the pilot stays in space while the world loads, the change waits for the
/// client's clouds, and nothing counts as a landing.
/// </summary>
public sealed class AtmosphereFlightEntryTests : IDisposable
{
    private readonly FlightArena _arena = new();
    private readonly PlayerSession _ada;

    public AtmosphereFlightEntryTests() => _ada = _arena.Ada;

    public void Dispose() => _arena.Dispose();

    [Fact]
    public void ADive_KeepsThePilotInSpace_UntilTheWorldIsThereAndTheCloudsAreClosed()
    {
        _arena.Launch(_ada);

        _arena.Dive(_ada, _arena.Near);

        var first = Assert.Single(Entries());
        Assert.Equal((EntryPhases.Loading, _arena.Near, string.Empty, false), (first.Phase, first.BodyId, first.Reason, first.SameWorld));
        _arena.Load(_arena.Near);
        _arena.Tick(1);
        Assert.Equal(AirFlightPhase.Entering, _ada.Flight.Phase);
        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.Equal(_arena.Home, _ada.CurrentLocationId);
        Assert.Empty(_arena.Transport.To<WorldReset>(_ada));

        _arena.Say(_ada, new EntryCoverClosedIntent());
        _arena.Tick(0.1);

        Assert.True(_ada.Flight.Airborne);
        Assert.False(_arena.Server.InSpace("Ada"));
        Assert.Equal(_arena.Near, _ada.CurrentLocationId);
        Assert.True(Assert.Single(_arena.Transport.To<WorldReset>(_ada)).Airborne);
        AssertOrder(typeof(AtmosphereEntryState), typeof(SpaceClosed), typeof(WorldReset), typeof(AirborneState), typeof(PlayerStateUpdate), typeof(WorldEnvironment));
        Assert.Equal(EntryPhases.Switching, Entries()[^1].Phase);
        Assert.Equal((_arena.Near, 1), (Assert.Single(_arena.Events.Of(GameEventKeys.AirEntered)).Arg, _arena.Events.Of(GameEventKeys.AirEntered).Count()));

        var air = Assert.Single(_arena.Transport.To<AirborneState>(_ada));
        Assert.True(air.Active);
        Assert.Equal((AirborneSources.Dive, 400.5f, 100.5f, 90f), (air.Source, air.X, air.Z, air.Yaw));
        Assert.Equal(air.Ceiling - AtmosphereFlightRules.EntryBelowCeiling, air.Y);
        Assert.Equal(new Vector3f(air.X, air.Y, air.Z), _ada.State.Position);
    }

    [Fact]
    public void WithoutTheWordOfTheClouds_TheChangeComes_AfterCoverWaitSeconds()
    {
        _arena.Launch(_ada);
        double begun = _arena.Server.UptimeForTest;
        _arena.Dive(_ada, _arena.Near);
        _arena.Load(_arena.Near);
        double waited = _arena.Server.UptimeForTest - begun;
        Assert.True(waited < AtmosphereFlightRules.CoverWaitSeconds - 1);

        _arena.Tick(AtmosphereFlightRules.CoverWaitSeconds - waited - 0.5);
        Assert.Equal(AirFlightPhase.Entering, _ada.Flight.Phase);
        _arena.Tick(1);

        Assert.True(_ada.Flight.Airborne);
    }

    [Fact]
    public void ADive_BooksNothing_AndGivesTheOldPadFree()
    {
        ExpectTravelTo(_arena.Near);
        int pad = _ada.AssignedPadIndex;

        _arena.FlyOver(_ada, _arena.Near);

        Assert.True(_ada.Flight.BodyNotBooked);
        Assert.DoesNotContain(_arena.Near, _ada.State.LandedBodies);
        Assert.Equal(0, TravelProgress());
        Assert.Empty(_arena.Events.Of(GameEventKeys.TravelLanded));
        Assert.Equal(new PadClaim(-1, string.Empty, string.Empty), _ada.Claim);
        Assert.False(_arena.ShipStands(_ada));
        _arena.Launch(_arena.Bea);
        _arena.Server.LandOnBody("Bea", string.Empty, pad);
        Assert.Equal(pad, _arena.Bea.AssignedPadIndex);
    }

    [Fact]
    public void ADiveBackOntoTheOwnBody_SendsNoWorldAnew_AndKeepsThePlace()
    {
        var place = _ada.Claim;
        _arena.Launch(_ada);

        _arena.Dive(_ada, string.Empty);
        Assert.True(Assert.Single(Entries()).SameWorld);
        _arena.Say(_ada, new EntryCoverClosedIntent());
        _arena.Tick(0.1);

        Assert.True(_ada.Flight.Airborne);
        Assert.False(_ada.Flight.BodyNotBooked);
        Assert.Equal(place, _ada.Claim);
        Assert.Empty(_arena.Transport.To<WorldReset>(_ada));
        Assert.True(_arena.Server.WorldResidentForTest(_arena.Home));
    }

    [Fact]
    public void ADiveOntoAVisitedBody_ThenAClimb_ThenAnotherDive_StillCountsTheLanding()
    {
        ExpectTravelTo(_arena.Near);
        _ada.State.LandedBodies.Add(_arena.Near);

        _arena.FlyOver(_ada, _arena.Near);
        FlightArena.Lift(_ada, _ada.Flight.Ceiling);
        _arena.Say(_ada, new ClimbToOrbitIntent());
        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.True(_ada.Flight.BodyNotBooked);
        _arena.FlyOver(_ada, _arena.Near);
        Assert.True(_ada.Flight.BodyNotBooked);
        _arena.Server.LandFromAirForTest(_ada, GameEventKeys.AirLandedPad);

        Assert.Equal(1, TravelProgress());
        Assert.False(_ada.Flight.BodyNotBooked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // with a walk through the ship in between
    public void AfterAJump_ADiveOntoAVisitedBody_CountsTheLanding(bool walk)
    {
        var system = _arena.Server.Galaxy.Systems.First(s => s.Id != _arena.SystemOf(_arena.Home)
            && s.Bodies.FirstOrDefault(b => !string.IsNullOrEmpty(b.PlanetType)) is { } first && FlightArena.IsLandable(first));
        string anchor = system.Bodies.First(b => !string.IsNullOrEmpty(b.PlanetType)).Id;
        _ada.State.LandedBodies.Add(anchor);
        ExpectTravelTo(anchor);
        _ada.Ships[_ada.ActiveShipId].Modules.Add("jump_generator");
        _arena.Launch(_ada);

        _arena.Server.HyperjumpToSystem("Ada", system.Id);
        Assert.Equal(anchor, _ada.CurrentLocationId);
        if (walk)
        {
            _arena.Server.EnterShipInterior("Ada");
            _arena.Server.ExitShipToFlight("Ada");
        }

        _arena.FlyOver(_ada, anchor);
        Assert.Equal(0, TravelProgress());
        _arena.Server.LandFromAirForTest(_ada, GameEventKeys.AirLandedPad);

        Assert.Equal(1, TravelProgress());
        Assert.False(_ada.Flight.BodyNotBooked);
    }

    [Theory]
    [InlineData("ship")]
    [InlineData("station")]
    public void AVisit_OverTheBodyOneIsAt_IsNoArrival(string where)
    {
        string station = _arena.Station;
        if (where == "station")
        {
            _arena.Server.Travel("Ada", station);
            _arena.Server.LeaveStation("Ada");
            string back = _ada.CurrentLocationId;
            Assert.Equal(back != _arena.Home, _ada.Flight.BodyNotBooked); // the way out may lead to another planet than the way in
            _arena.Server.LandOnBody("Ada", string.Empty);
            Assert.False(_ada.Flight.BodyNotBooked);
        }

        string body = _ada.CurrentLocationId;
        _arena.Launch(_ada);
        if (where == "station")
        {
            _arena.Server.Travel("Ada", station);
            _arena.Server.LeaveStation("Ada");
        }
        else
        {
            _arena.Server.EnterShipInterior("Ada");
            _arena.Server.ExitShipToFlight("Ada");
        }

        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.Equal(body, _ada.CurrentLocationId);
        Assert.False(_ada.Flight.BodyNotBooked);
        _arena.FlyOver(_ada, body);
        Assert.False(_ada.Flight.BodyNotBooked);
    }

    [Theory]
    [InlineData("rule", "@srv.space.flight_disabled")]
    [InlineData("spacewalk", "@srv.space.board_first")]
    [InlineData("on the ground", "@srv.flight.no_dive_here")]
    [InlineData("trip", "@srv.flight.no_dive_here")]
    [InlineData("unknown body", "@srv.flight.no_dive_here")]
    [InlineData("other system", "@srv.flight.no_dive_here")]
    [InlineData("station", "@srv.flight.no_dive_here")]
    [InlineData("wreck", "@srv.space.wrecked")]
    public void ADive_IsRefused(string why, string reason)
    {
        if (why != "on the ground")
        {
            _arena.Launch(_ada);
        }

        string body = why switch { "unknown body" => "nowhere", "other system" => _arena.Far, "station" => _arena.Station, _ => _arena.Near };
        Spoil(why);

        _arena.Dive(_ada, body);

        var answer = Assert.Single(Entries());
        Assert.Equal((EntryPhases.Refused, reason), (answer.Phase, answer.Reason));
        Assert.Equal(AirFlightPhase.None, _ada.Flight.Phase);
        Assert.False(_arena.Server.WorldResidentForTest(body));
        Assert.Null(_arena.Server.WorldLoadsForTest.Find(body));
    }

    [Theory]
    [InlineData("word")]
    [InlineData("spacewalk")]
    [InlineData("inside the ship")]
    [InlineData("landing from the list")]
    [InlineData("landing back home")]
    [InlineData("jump")]
    [InlineData("rule")]
    public void ADive_IsCalledOff(string how)
    {
        _ada.Ships[_ada.ActiveShipId].Modules.Add("jump_generator");
        _arena.Launch(_ada);
        _arena.Dive(_ada, _arena.Near);
        _arena.Say(_ada, new EntryCoverClosedIntent());

        switch (how)
        {
            case "word": _arena.Say(_ada, new CancelEntryIntent()); break;
            case "inside the ship": _arena.Server.EnterShipInterior("Ada"); break;
            case "landing from the list": _arena.Server.LandOnBody("Ada", _arena.Near); break;
            case "landing back home": _arena.Server.LandOnBody("Ada", string.Empty); break;
            case "jump": _arena.Server.HyperjumpToSystem("Ada", _arena.SystemOf(_arena.Far)); break;
            default: Spoil(how); break;
        }

        _arena.Tick(0.1);

        Assert.Equal(AirFlightPhase.None, _ada.Flight.Phase);
        Assert.Equal(EntryPhases.Cancelled, Entries()[^1].Phase);
        _arena.Tick(5);
        Assert.False(_ada.Flight.Airborne);
        Assert.Empty(_arena.Transport.To<AirborneState>(_ada));
        Assert.Equal(how == "landing from the list", _ada.State.LandedBodies.Contains(_arena.Near));
    }

    [Fact]
    public void ASecondWish_DuringADive_ChangesNothing()
    {
        _arena.Launch(_ada);
        _arena.Dive(_ada, _arena.Near);

        _arena.Dive(_ada, _arena.Home);

        Assert.Single(Entries());
        Assert.Equal(_arena.Near, _ada.Flight.EntryBodyId);
    }

    [Fact]
    public void AWorldThatCannotBeBuilt_EndsTheDive()
    {
        _arena.Launch(_ada);
        _arena.Server.WorldLoadsForTest.FailWorldLoadAtStepForTest = 0;
        _arena.Dive(_ada, _arena.Near);

        _arena.Until(() => _ada.Flight.Phase == AirFlightPhase.None);

        Assert.Equal((EntryPhases.Cancelled, "@srv.flight.entry_failed"), (Entries()[^1].Phase, Entries()[^1].Reason));
        Assert.True(_arena.Server.InSpace("Ada"));
    }

    [Fact]
    public void WhileAnotherWorldLoads_ThePilotHearsSoOnce_AndTheDiveGoesOnByItself()
    {
        var cem = _arena.Join("Cem");
        string other = _arena.Server.Galaxy.AllBodies().First(b => b.SystemId == _arena.SystemOf(_arena.Home) && b.Id != _arena.Home && b.Id != _arena.Near
            && AtmosphereFlightRules.CanDiveInto(b.Id, b.Kind.ToString(), TestContent.Shared.GetPlanet(b.PlanetType ?? string.Empty))).Id;
        _arena.Launch(cem);
        _arena.Launch(_ada);
        _arena.Dive(cem, other);
        _arena.Server.WorldLoadsForTest.StepBudgetMsForTest = 0; // one step per tick: the other world is not there after three, on any machine

        _arena.Dive(_ada, _arena.Near);
        _arena.Tick(0.03, 0.01);
        Assert.Equal((EntryPhases.Loading, "@srv.flight.busy"), (Assert.Single(Entries()).Phase, Entries()[0].Reason));

        _arena.Server.WorldLoadsForTest.StepBudgetMsForTest = null;
        _arena.Load(other);
        _arena.Load(_arena.Near);
        Assert.Equal(new[] { "@srv.flight.busy", string.Empty }, Entries().Select(e => e.Reason));
        Assert.Equal(AirFlightPhase.Entering, _ada.Flight.Phase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the load of another body goes on
    public void WithoutProgress_ForEntryStallSeconds_TheDiveEnds(bool anotherLoadGoesOn)
    {
        var host = DispatchProxy.Create<IAtmosphereFlightHost, StandstillHost>();
        var still = (StandstillHost)(object)host;
        still.SessionList[1] = _ada;
        still.Run = new WorldLoadRun("body", null, 0);
        var flights = new AtmosphereFlightSystem(host, TestContent.Shared, DispatchProxy.Create<IGameLogger, StandstillHost>());
        flights.Enter(_ada, new EnterAtmosphereIntent { BodyId = "body" });
        Assert.Equal(AirFlightPhase.Entering, _ada.Flight.Phase);

        still.Now = AtmosphereFlightRules.EntryStallSeconds - 1;
        flights.TickEntries(0.1);
        Assert.Equal(AirFlightPhase.Entering, _ada.Flight.Phase);
        still.ProgressAt = anotherLoadGoesOn ? still.Now : 0;
        still.Now = AtmosphereFlightRules.EntryStallSeconds + 1;
        flights.TickEntries(0.1);

        Assert.Equal(anotherLoadGoesOn ? AirFlightPhase.Entering : AirFlightPhase.None, _ada.Flight.Phase);
        if (!anotherLoadGoesOn)
        {
            Assert.Equal("@srv.flight.entry_failed", still.Said.OfType<AtmosphereEntryState>().Last().Reason);
        }
    }

    [Fact]
    public void AShipThatDives_TakesNoDamage_AndDoesNotMove()
    {
        _arena.Launch(_ada);
        var at = _arena.Server.ShipPoseForTest("Ada")!.Value;
        _arena.Server.SpawnSpaceHostileForTest("Ada", EnemyCatalog.SpaceDrone, CombatEntityKind.Drone, new Vector3f(at.X + 8f, at.Y, at.Z));
        var ship = _ada.Ships[_ada.ActiveShipId];
        float full = ship.Shield + ship.Hull;
        _arena.Tick(1);
        float before = ship.Shield + ship.Hull;
        Assert.True(before < full, "the drone does not shoot at all");

        _arena.Dive(_ada, _arena.Near);
        _arena.Tick(3);
        _arena.Say(_ada, new ShipMoveIntent { X = 900f, Y = 0f, Z = 0f });

        Assert.Equal(AirFlightPhase.Entering, _ada.Flight.Phase);
        Assert.True(ship.Shield + ship.Hull >= before);
        Assert.Equal(at, _arena.Server.ShipPoseForTest("Ada"));
    }
    private List<AtmosphereEntryState> Entries() => _arena.Transport.To<AtmosphereEntryState>(_ada);

    private void Spoil(string how)
    {
        switch (how)
        {
            case "rule": _arena.Rules.FreeSpaceFlight = false; break;
            case "spacewalk": _arena.Say(_ada, new SetEvaIntent { Active = true }); break;
            case "trip": _ada.Transit.AutomaticTransit = true; break;
            case "wreck": _ada.Ships[_ada.ActiveShipId].Downed = true; break;
        }
    }

    private void AssertOrder(params Type[] kinds)
    {
        var told = _arena.Transport.To(_ada);
        int from = told.FindIndex(m => m is AtmosphereEntryState { Phase: EntryPhases.Switching });
        Assert.True(from >= 0);
        int last = -1;
        foreach (var kind in kinds)
        {
            int at = told.FindIndex(from, m => m.GetType() == kind);
            Assert.True(at > last, $"{kind.Name} at {at}, the one before at {last}");
            last = at;
        }
    }

    private void ExpectTravelTo(string bodyId)
    {
        const string id = "test_travel";
        _arena.Server.AddMissionDefForTest(new MissionDefinition
        {
            Id = id,
            Source = MissionSource.System,
            Active = true,
            Objectives = { new MissionObjective { Type = MissionObjectiveType.Travel, Target = bodyId, Required = 1 } },
        });
        _ada.State.Missions.Add(new MissionProgress { MissionId = id, Status = MissionStatus.Active, ObjectiveProgress = { 0 } });
    }

    private int TravelProgress() => _ada.State.Missions.Single(m => m.MissionId == "test_travel").ObjectiveProgress[0];
}

/// <summary>A server on which a world load never gets anywhere.</summary>
public class StandstillHost : DispatchProxy
{
    internal Dictionary<int, PlayerSession> SessionList { get; } = new();

    internal List<object> Said { get; } = new();

    internal WorldLoadRun? Run { get; set; }

    internal double Now { get; set; }

    internal double ProgressAt { get; set; }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        switch (targetMethod!.Name)
        {
            case "get_Uptime": return Now;
            case "get_Sessions": return SessionList;
            case nameof(IAtmosphereFlightHost.FindWorldLoad): return Run;
            case nameof(IAtmosphereFlightHost.BeginWorldLoad): return true;
            case nameof(IAtmosphereFlightHost.LastWorldLoadProgressAt): return ProgressAt;
            case nameof(IAtmosphereFlightHost.WorldIdOf): return 1;
            case nameof(IAtmosphereFlightHost.EntryColumn): return (0, 0);
            case nameof(IServerHost.Send): Said.Add(args![1]!); return null;
            default: return null;
        }
    }
}
