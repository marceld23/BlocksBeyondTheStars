// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The two halves of an arrival on a body (#4790): entering its world and booking a landing. The message orders pinned here were
/// written down from the server as it was before the two were taken apart — a landing from space, a landing back where one started
/// and a jump between the stars tell the client exactly what they always told it. The second half of the tests is the landing out
/// of the sky, which books what the dive left open, once.
/// </summary>
public sealed class BodyArrivalTests : IDisposable
{
    private readonly MemoryWorldRepository _repo = new(new SaveGamePaths(Path.GetTempPath(), "bbts_arrival_" + Guid.NewGuid().ToString("N")));
    private readonly RecordingTransport _transport = new();
    private readonly RecordingGameEventListener _events = new();
    private readonly SvGameServer _server;
    private readonly PlayerSession _ada;
    private readonly PlayerSession _bea;
    private readonly PlayerSession _cem;
    private readonly string _home;
    private readonly CelestialBody _near;
    private readonly CelestialBody _far;

    public BodyArrivalTests()
    {
        var config = new ServerConfig
        {
            WorldName = "arrival",
            Seed = 3,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
            ViewDistanceChunks = 1,
        }.Lean();
        config.Rules.FreeSpaceFlight = true;
        _server = new SvGameServer(config, TestContent.Shared, _transport, _repo);
        _server.Start();
        _ada = _server.AddLocalPlayer("Ada");
        _bea = _server.AddLocalPlayer("Bea");
        _cem = _server.AddLocalPlayer("Cem");
        _ada.Ships[_ada.ActiveShipId].Modules.Add("jump_generator");
        _home = _ada.CurrentLocationId;
        string system = _server.Galaxy.FindBody(_home)!.SystemId;
        _near = _server.Galaxy.AllBodies().First(b => IsLandable(b) && b.SystemId == system && b.Id != _home);
        _far = _server.Galaxy.AllBodies().First(b => IsLandable(b) && b.SystemId != system);
        _server.AddGameEventListener("*", _events);
    }

    public void Dispose()
    {
        _transport.Dispose();
        _repo.Dispose();
    }

    // --- The landings of today: nothing changed ---

    [Fact]
    public void ALandingOnAnotherBody_SaysWhatItAlwaysSaid_InTheSameOrder()
    {
        _server.Travel("Cem", _near.Id);
        _ada.State.Milestones.Add(SvGameServer.OldPadsPuzzledKey); // VEGA's one word about the old pads (#4801) has been said: VegaInTheAirTests
        Launch(_ada);

        _server.LandOnBody("Ada", _near.Id);

        Assert.Equal(
            "SpaceClosed InventoryUpdate AchievementUnlocked DiscoveryLog InventoryUpdate ExploredMapData LandedShipState DoorList WorldReset " + WorldAfterReset(ships: 2),
            Told(_ada));
        Assert.Equal("LandedShipState DoorList SpaceShipDesign ShipTransitFx LandingPadList", Told(_cem)); // was there already
        Assert.Equal(string.Empty, Told(_bea));                                                            // stayed at home
        Assert.Equal(new[] { "flight" }, _events.Of(GameEventKeys.TravelLanded).Where(e => e.Player == Id(_ada)).Select(e => e.Arg));
        Assert.Empty(_events.Of(GameEventKeys.AirLanded));
    }

    [Fact]
    public void ALandingBackWhereOneStarted_SaysWhatItAlwaysSaid_InTheSameOrder()
    {
        Launch(_ada);

        _server.LandOnBody("Ada", string.Empty);

        Assert.Equal(
            "SpaceClosed ExploredMapData LandedShipState DoorList LandedShipState ChunkDataMessage RespawnNotice PlayerStateUpdate LandingPadList " +
            "ShipPlacement ShipStations ShipCombatStatus WorldEnvironment FaunaRoster DoorList ShipRepairStatus",
            Told(_ada));
        Assert.Equal("LandedShipState DoorList LandingPadList SpaceShipDesign ShipTransitFx", Told(_bea));
        Assert.Equal(new[] { "flight" }, _events.Of(GameEventKeys.TravelLanded).Select(e => e.Arg));
    }

    [Fact]
    public void AJumpBetweenTheStars_BooksTheJump_BeforeTheVisit()
    {
        _server.BeginStoryForTest(); // #4830: a new system counts for the story once somebody has started it
        Launch(_ada);
        _server.LandOnBody("Ada", _near.Id);
        _transport.Sent.Clear();

        _server.Travel("Ada", _far.Id);

        Assert.Equal(
            "InventoryUpdate AchievementUnlocked StoryStateMessage ShipAiLine DiscoveryLog InventoryUpdate StoryStateMessage ShipAiLine " +
            "ExploredMapData LandedShipState DoorList ShipAiLine WorldReset " + WorldAfterReset(ships: 1),
            Told(_ada));
        Assert.Single(_events.Of(GameEventKeys.HyperjumpAny));
        Assert.Equal(_far.Id, _ada.Ships[_ada.ActiveShipId].CurrentLocationId);
    }

    // --- The change of world without a landing ---

    [Fact]
    public void EnteringAWorldInTheAir_TellsTheWorld_AndBooksNothing()
    {
        _server.Travel("Cem", _near.Id);
        ExpectTravelTo(_ada, _near);
        var place = _ada.Claim;
        Launch(_ada);

        Dive(_ada, _near.Id);

        var told = _transport.To(_ada);
        Assert.DoesNotContain(told, m => m is RespawnNotice or ChunkDataMessage);
        Assert.Equal(_near.Id, Assert.Single(told.OfType<ExploredMapData>()).BodyId);
        Assert.Single(told.OfType<WorldEnvironment>());
        Assert.Single(told.OfType<LandingPadList>());
        Assert.Empty(_transport.To<LandingPadList>(_cem)); // no pad was claimed
        Assert.Empty(_transport.To<ShipTransitFx>(_cem));
        Assert.Equal(_near.Id, _ada.CurrentLocationId);
        Assert.Equal(_near.Id, _ada.Ships[_ada.ActiveShipId].CurrentLocationId);
        Assert.False(_server.InSpace(Id(_ada)));
        Assert.Equal(place, _ada.Claim);
        Assert.DoesNotContain(_near.Id, _ada.State.LandedBodies);
        Assert.Equal(0, TravelProgress(_ada));
        Assert.DoesNotContain(_events.Events, e => e.Player == Id(_ada) && e.Key == GameEventKeys.TravelLanded);
    }

    [Fact]
    public void ShipsInTheSky_AreShownToANewcomer_WhoKnowsThem()
    {
        Launch(_ada);
        Dive(_ada, _near.Id);

        _server.Travel("Cem", _near.Id);
        _bea.ClientFeatures.Clear(); // a client from before
        _server.Travel("Bea", _near.Id);

        string ship = "ship:" + Id(_ada);
        Assert.Equal("ship_remote", Assert.Single(_transport.To<SpaceShipDesign>(_cem), d => d.Id == ship).Kind);
        Assert.DoesNotContain(_transport.To<SpaceShipDesign>(_bea), d => d.Id == ship);
        Assert.Equal(_near.Id, _bea.CurrentLocationId);
        Assert.Equal(_near.Id, _bea.Ships[_bea.ActiveShipId].CurrentLocationId);
    }

    // --- The landing out of the sky ---

    [Theory]
    [InlineData(GameEventKeys.AirLandedPad)]
    [InlineData(GameEventKeys.AirLandedFree)]
    [InlineData(GameEventKeys.AirLandedBase)]
    public void TheFirstLandingOutOfTheSky_BooksTheArrival_Once(string kind)
    {
        ExpectTravelTo(_ada, _near);
        Launch(_ada);
        Dive(_ada, _near.Id);
        _ada.HoldPad(1);

        _server.LandFromAirForTest(_ada, kind);

        Assert.False(_ada.Flight.Airborne);
        Assert.False(_ada.Flight.BodyNotBooked);
        Assert.Contains(_near.Id, _ada.State.LandedBodies);
        Assert.Equal(1, TravelProgress(_ada));
        Assert.Equal(new[] { "flight" }, _events.Of(GameEventKeys.TravelLanded).Select(e => e.Arg));
        Assert.Equal(new[] { kind }, _events.Of(GameEventKeys.AirLanded).Select(e => e.Arg));

        // A hop on the same body is a landing, not another arrival.
        ExpectTravelTo(_ada, _near);
        _ada.Flight.Phase = AirFlightPhase.Airborne;
        _server.LandFromAirForTest(_ada, kind);

        Assert.Equal(0, TravelProgress(_ada));
        Assert.Equal(2, _events.Of(GameEventKeys.TravelLanded).Count());
        Assert.Equal(2, _events.Of(GameEventKeys.AirLanded).Count());
    }

    [Fact]
    public void ALandingOutOfTheSky_SetsThePilotDownAtTheShip_AndKeepsTheWorldTheyHave()
    {
        _server.Travel("Cem", _near.Id);
        Launch(_ada);
        Dive(_ada, _near.Id);
        _ada.HoldPad(1);
        var place = _server.LandingPadForTest(1);
        var seen = WorldConstants.WorldToChunk(new Vector3i(place.X, place.Y + 40, place.Z)); // near enough to be kept
        _ada.Streaming.SentChunks.Add(seen);
        _transport.Sent.Clear();

        _server.LandFromAirForTest(_ada, GameEventKeys.AirLandedPad);

        var told = _transport.To(_ada);
        Assert.DoesNotContain(told, m => m is WorldReset);
        Assert.Single(told.OfType<RespawnNotice>());
        Assert.Contains(seen, _ada.Streaming.SentChunks);
        Assert.True(_ada.State.AboardShip);
        Assert.Equal(_ada.State.RespawnPoint, _ada.State.Position);
        var (origin, size) = _server.LandedShipBoundsForTest(Id(_ada));
        Assert.InRange(_ada.State.Position.X, origin.X, origin.X + size.X);
        Assert.InRange(_ada.State.Position.Z, origin.Z, origin.Z + size.Z);
        var pad = _server.LandingPadForTest(1);
        Assert.Equal(pad.X - size.X / 2, origin.X);

        Assert.True(Assert.Single(_transport.To<ShipTransitFx>(_cem)).Landing); // the others see the ship come down
        Assert.NotEmpty(_transport.To<LandingPadList>(_cem));
    }

    [Fact]
    public void ADive_ThenALandingFromTheList_BooksOnce()
    {
        ExpectTravelTo(_ada, _near);
        Launch(_ada);
        Dive(_ada, _near.Id);
        _ada.Flight.Phase = AirFlightPhase.None; // climbed again without having touched the ground
        Launch(_ada);

        _server.LandOnBody("Ada", string.Empty);

        Assert.Equal(1, TravelProgress(_ada));
        Assert.Contains(_near.Id, _ada.State.LandedBodies);
        Assert.False(_ada.Flight.BodyNotBooked);
        Assert.Single(_events.Of(GameEventKeys.TravelLanded));

        ExpectTravelTo(_ada, _near);
        Launch(_ada);
        _server.LandOnBody("Ada", string.Empty);
        Assert.Equal(0, TravelProgress(_ada));
    }

    [Fact]
    public void ABodyOnlyFlownOver_IsForgotten_WhenThePilotLandsElsewhere()
    {
        ExpectTravelTo(_ada, _near);
        Launch(_ada);
        Dive(_ada, _near.Id);
        _ada.Flight.Phase = AirFlightPhase.None;

        _server.Travel("Ada", _home);

        Assert.False(_ada.Flight.BodyNotBooked);
        Assert.DoesNotContain(_near.Id, _ada.State.LandedBodies);
        Assert.Equal(0, TravelProgress(_ada));
    }

    /// <summary>What a client hears of a world after its <c>WorldReset</c>, with so many parked ships in it (each has a Crystal Net).
    /// </summary>
    private static string WorldAfterReset(int ships)
        => "LandedShipState ChunkDataMessage PlayerStateUpdate RespawnNotice ShipCombatStatus ShipPlacement ShipStations StationsInReach "
            + "PlanetPoiList WorldEnvironment FaunaRoster CreatureList CompanionList DoorList DataCubeList NetFragmentList ShipAiLine "
            + "FactoryList LandmarkList PlaceList BeaconList MarkerList BeamList CrystalNetList CrystalDeviceList LiftList "
            + string.Concat(Enumerable.Repeat("CrystalNetList CrystalDeviceList ", ships))
            + "RailList TrainList BaseList LandingPadList ContainerList DropPacketList StarMapData SystemWeather ShipRepairStatus ServerMessage";

    private static bool IsLandable(CelestialBody b)
        => b.Kind == CelestialKind.Planet && !string.IsNullOrEmpty(b.PlanetType) && TestContent.Shared.GetPlanet(b.PlanetType!) is not null;

    private static string Id(PlayerSession who) => who.State.PlayerId;

    /// <summary>The kinds of message a player was sent since the last look, repeats in a row named once.</summary>
    private string Told(PlayerSession who)
    {
        var names = new List<string>();
        foreach (object message in _transport.To(who))
        {
            if (names.Count == 0 || names[^1] != message.GetType().Name)
            {
                names.Add(message.GetType().Name);
            }
        }

        return string.Join(' ', names);
    }

    private void Launch(PlayerSession who)
    {
        _server.EnterSpace(Id(who));
        Assert.True(_server.InSpace(Id(who)));
        _server.Tick(0.1);
        _transport.Sent.Clear();
        _events.Events.Clear();
    }

    /// <summary>What a dive does to a session, as far as an arrival cares: the world changes, nothing is booked.</summary>
    private void Dive(PlayerSession who, string bodyId)
    {
        who.Flight.Phase = AirFlightPhase.Airborne;
        who.Flight.BodyNotBooked = true;
        _server.EnterWorldForTest(who, bodyId, new Vector3f(8.5f, 150f, 8.5f), airborne: true);
    }

    private void ExpectTravelTo(PlayerSession who, CelestialBody body)
    {
        const string id = "test_travel";
        _server.AddMissionDefForTest(new MissionDefinition
        {
            Id = id,
            Source = MissionSource.System,
            Active = true,
            Objectives = { new MissionObjective { Type = MissionObjectiveType.Travel, Target = body.Id, Required = 1 } },
        });
        who.State.Missions.RemoveAll(m => m.MissionId == id);
        who.State.Missions.Add(new MissionProgress { MissionId = id, Status = MissionStatus.Active, ObjectiveProgress = { 0 } });
    }

    private static int TravelProgress(PlayerSession who) => who.State.Missions.Single(m => m.MissionId == "test_travel").ObjectiveProgress[0];
}
