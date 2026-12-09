// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4320: the structures of the current world (<see cref="StructureClientState"/>, moved out of GameBootstrap) — the ridden
/// train and the driven speeder, the landing pads per body, the version counters, the arrival stamps, the speeder effect cap
/// and the world reset.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class StructureClientStateTests
{
    [Fact]
    public void RiddenTrain_IsTheTrainOfTheRiddenFrame()
    {
        var structures = new StructureClientState();
        var train = new NetTrain { Id = "line1-t0" };
        structures.OnTrains(new TrainList { Trains = new[] { new NetTrain { Id = "other" }, train } }, now: 4.5);
        Assert.Equal(4.5, structures.TrainsReceivedAt);
        Assert.Null(structures.RiddenTrain); // on foot

        structures.OnRide(inSpeeder: null, inTrain: RailRules.FrameId("line1-t0", 2), trainSeat: 1);
        Assert.Same(train, structures.RiddenTrain);
        Assert.Equal(1, structures.TrainSeat);

        structures.OnRide(null, "not-a-frame", 0);
        Assert.Null(structures.RiddenTrain);
        structures.OnRide(null, RailRules.FrameId("gone", 0), 0);
        Assert.Null(structures.RiddenTrain); // the train is not in the list
    }

    [Fact]
    public void Ride_LeavingATrainIsReported_OnlyOnThatEdge()
    {
        var structures = new StructureClientState();
        Assert.False(structures.OnRide(null, string.Empty, -1));
        Assert.False(structures.OnRide(null, "t:0", 0));
        Assert.False(structures.OnRide(null, "t:1", 0)); // changing wagons is no leaving
        Assert.True(structures.OnRide(null, null, -1));
        Assert.Equal(string.Empty, structures.InTrain);
        Assert.False(structures.OnRide(null, string.Empty, -1));
    }

    [Fact]
    public void DrivenSpeeder_IsTheOneInTheList()
    {
        var structures = new StructureClientState();
        var mine = new NetSpeeder { Id = "sp2" };
        structures.OnSpeeders(new SpeederList { Speeders = new[] { new NetSpeeder { Id = "sp1" }, mine } });
        Assert.Null(structures.DrivenSpeeder);

        structures.OnRide("sp2", null, -1);
        Assert.Same(mine, structures.DrivenSpeeder);
        structures.OnRide("sp9", null, -1);
        Assert.Null(structures.DrivenSpeeder);
        structures.OnRide(null, null, -1);
        Assert.Equal(string.Empty, structures.InSpeeder);
    }

    [Fact]
    public void LandingPads_TheLastListIsTheChoosers_TheBookKeepsOnePerBody()
    {
        var structures = new StructureClientState();
        var homePads = new[] { new NetLandingPad() };
        structures.OnLandingPads(new LandingPadList { BodyId = "sys0-p1", Pads = homePads, TimeOfDay = 0.5f });
        structures.OnLandingPads(new LandingPadList { BodyId = "sys0-p2", Pads = System.Array.Empty<NetLandingPad>(), TimeOfDay = 0.1f });

        Assert.Equal("sys0-p2", structures.LandingPadsBody);
        Assert.Empty(structures.LandingPads);
        Assert.Equal(0.1f, structures.LandingPadsTimeOfDay);
        Assert.Same(homePads, structures.LandingPadsFor("sys0-p1")); // the padless body's list did not overwrite it
        Assert.Null(structures.LandingPadsFor("sys1-p1"));

        Assert.Empty(structures.CurrentBodyPads(null)!); // no star map yet: the last list
        Assert.Same(homePads, structures.CurrentBodyPads(new StarMapData { ActiveLocationId = "sys0-p1" }));
        Assert.Null(structures.CurrentBodyPads(new StarMapData { ActiveLocationId = "sys9-p9" }));
    }

    [Fact]
    public void Versions_LandmarksAndPlacesCountEveryList()
    {
        var structures = new StructureClientState();
        structures.OnLandmarks(new LandmarkList { Landmarks = new[] { new NetLandmark() }, Emitters = null! });
        structures.OnLandmarks(new LandmarkList());
        Assert.Equal(2, structures.LandmarksVersion);
        Assert.Empty(structures.Landmarks); // an empty list clears the last world's
        Assert.Empty(structures.SoundEmitters);

        structures.OnPlaces(new PlaceList { Places = null! });
        structures.OnPlaces(new PlaceList { Places = new[] { new NetPlace() } });
        Assert.Equal(2, structures.PlacesVersion);
        Assert.Single(structures.Places);
    }

    [Fact]
    public void Lifts_AreStampedWithTheirArrival()
    {
        var structures = new StructureClientState();
        structures.OnLifts(new LiftList { Lifts = null! }, now: 2.5f);
        Assert.Empty(structures.Lifts);
        Assert.Equal(2.5f, structures.LiftsReceivedAt);
    }

    [Fact]
    public void SpeederFx_TheOldestDroppedPastTheCap()
    {
        var structures = new StructureClientState();
        var fx = Enumerable.Range(0, StructureClientState.SpeederFxCap + 1).Select(_ => new SpeederFx()).ToArray();
        foreach (var f in fx)
        {
            structures.OnSpeederFx(f);
        }

        Assert.Equal(StructureClientState.SpeederFxCap, structures.PendingSpeederFx.Count);
        Assert.Same(fx[1], structures.PendingSpeederFx[0]);
    }

    [Fact]
    public void Lists_AMissingListReadsEmpty()
    {
        var structures = new StructureClientState();
        structures.OnBeacons(new BeaconList { Beacons = null! });
        structures.OnBeams(new BeamList { Beams = null! });
        structures.OnBases(new BaseList { Bases = null! });
        structures.OnFactories(new FactoryList { Factories = null! });
        structures.OnDataCubes(new DataCubeList { Cubes = null! });
        structures.OnRails(new RailList { Lines = null! });
        Assert.Empty(structures.Beacons);
        Assert.Empty(structures.Beams);
        Assert.Empty(structures.Bases);
        Assert.Empty(structures.Factories);
        Assert.Empty(structures.DataCubes);
        Assert.Empty(structures.Rails);
    }

    [Fact]
    public void WorldReset_ClearsTheWorldScopedLists_KeepsTheRestForTheNewWorldsMessages()
    {
        var structures = new StructureClientState();
        var stations = new[] { new NetShipStation() };
        structures.OnStations(new ShipStations { Stations = stations });
        structures.OnContainers(new ContainerList { Containers = new[] { new NetContainer() } });
        structures.OnBeacons(new BeaconList { Beacons = new[] { new NetBeacon() } });
        structures.OnSpeeders(new SpeederList { Speeders = new[] { new NetSpeeder() } });
        structures.OnTrains(new TrainList { Trains = new[] { new NetTrain() } }, 1);
        structures.OnSpeederFx(new SpeederFx());
        structures.OnLandingPads(new LandingPadList { BodyId = "b", Pads = new[] { new NetLandingPad() } });

        structures.ResetWorld();
        Assert.Empty(structures.Containers);
        Assert.Empty(structures.Beacons);
        Assert.Empty(structures.Speeders);
        Assert.Empty(structures.Trains);
        Assert.Empty(structures.PendingSpeederFx);
        Assert.Same(stations, structures.Stations);
        Assert.Single(structures.LandingPads);
    }
}
