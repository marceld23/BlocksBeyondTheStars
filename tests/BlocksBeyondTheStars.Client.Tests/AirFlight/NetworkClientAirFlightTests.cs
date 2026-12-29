// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4790: the flight's messages on the wire, seen from the client.</summary>
[Trait("Suite", "ClientCore")]
public sealed class NetworkClientAirFlightTests
{
    private static (NetworkClient Client, RecordingClientTransport Wire) Connected()
    {
        var wire = new RecordingClientTransport();
        var client = new NetworkClient(wire);
        client.Connect("scripted", 0);
        wire.Sent.Clear();
        return (client, wire);
    }

    [Fact]
    public void TheWord_CanBeTakenBack()
    {
        var (client, _) = Connected();
        using var owned = client;
        Assert.DoesNotContain(ClientFeatures.AtmosphereFlight1, client.Features);

        client.FliesOverPlanets = true;
        client.FliesOverPlanets = true;
        Assert.Single(client.Features, ClientFeatures.AtmosphereFlight1);

        client.FliesOverPlanets = false;
        Assert.DoesNotContain(ClientFeatures.AtmosphereFlight1, client.Features);
    }

    [Fact]
    public void EveryAnswerOfTheServer_RaisesItsEvent()
    {
        var (client, wire) = Connected();
        using var owned = client;
        var heard = new List<string>();
        client.AtmosphereEntryStateReceived += m => heard.Add(m.BodyId);
        client.AirborneStateReceived += m => heard.Add(m.Reason);
        client.FlyingShipsReceived += m => heard.Add(m.Ships[0].PlayerId);
        client.LandingSpotStateReceived += m => heard.Add("spot" + m.X);
        client.LandingGuideReceived += m => heard.Add("guide" + m.PadIndex);
        client.PadReservationReceived += m => heard.Add("pad" + m.PadIndex);
        client.SeenFromAirDataReceived += m => heard.Add("seen" + m.Cols);
        client.BodyLandInfoReceived += m => heard.Add("land " + m.Land.LocationId);
        client.WorldLoadProgressReceived += m => heard.Add("step" + m.Step);

        wire.Deliver(new AtmosphereEntryState { BodyId = "moon" });
        wire.Deliver(new AirborneState { Reason = "why" });
        wire.Deliver(new FlyingShips { Ships = new[] { new NetFlyingShip { PlayerId = "p2" } } });
        wire.Deliver(new LandingSpotState { X = 1 });
        wire.Deliver(new LandingGuide());
        wire.Deliver(new PadReservation { PadIndex = 3 });
        wire.Deliver(new SeenFromAirData { Cols = 4 });
        wire.Deliver(new BodyLandInfo { Land = new FarTerrainWorldInfo { LocationId = "moon" } });
        wire.Deliver(new WorldLoadProgress { Step = 5 });
        client.Poll();

        Assert.Equal(new[] { "moon", "why", "p2", "spot1", "guide-1", "pad3", "seen4", "land moon", "step5" }, heard);
    }

    [Fact]
    public void ThePoses_AreNumberedForTheWholeConnection()
    {
        var (client, wire) = Connected();
        using var owned = client;

        client.SendFlightPose(new AirPose(1f, 2f, 3f, 4f, 5f, 6f, 7f));
        client.SendFlightPose(new AirPose(1f, 2f, 3f, 4f));

        var poses = wire.Sent.Cast<FlightPoseIntent>().ToList();
        Assert.Equal((1f, 2f, 3f, 4f, 5f, 6f, 7f), (poses[0].X, poses[0].Y, poses[0].Z, poses[0].Yaw, poses[0].Pitch, poses[0].Roll, poses[0].Speed));
        Assert.Equal(new[] { 1, 2 }, poses.Select(p => p.Sequence));
        Assert.All(poses, p => Assert.Equal(client.CurrentWorldId, p.WorldId));
    }

    [Fact]
    public void DiveLiftOffAndClimb_SayWhatThePilotWants()
    {
        var (client, wire) = Connected();
        using var owned = client;

        client.SendAtmosphereApproach("moon", 11, -12);
        client.SendEnterAtmosphere("moon", 13, -14, 90f);
        client.SendEntryCoverClosed();
        client.SendCancelEntry();
        client.SendLiftOff();
        client.SendClimbToOrbit(null);
        client.SendClimbToOrbit(new OrbitPose(1f, 2f, 3f, 4f));

        var approach = Assert.IsType<AtmosphereApproachIntent>(wire.Sent[0]);
        Assert.Equal(("moon", 11, -12), (approach.BodyId, approach.X, approach.Z));
        var enter = Assert.IsType<EnterAtmosphereIntent>(wire.Sent[1]);
        Assert.Equal(("moon", 13, -14, 90f), (enter.BodyId, enter.X, enter.Z, enter.Heading));
        Assert.IsType<EntryCoverClosedIntent>(wire.Sent[2]);
        Assert.IsType<CancelEntryIntent>(wire.Sent[3]);
        Assert.IsType<LiftOffIntent>(wire.Sent[4]);
        Assert.False(Assert.IsType<ClimbToOrbitIntent>(wire.Sent[5]).HasOrbitPose);
        var climb = Assert.IsType<ClimbToOrbitIntent>(wire.Sent[6]);
        Assert.Equal((true, 1f, 2f, 3f, 4f), (climb.HasOrbitPose, climb.OrbitX, climb.OrbitY, climb.OrbitZ, climb.OrbitYaw));
    }

    [Fact]
    public void ALanding_NamesItsPlace()
    {
        var (client, wire) = Connected();
        using var owned = client;

        client.SendLandHere(1.5f, -2.5f, touchDown: true);
        client.SendPadApproach(PadApproachKinds.Reserve, 4);
        client.SendBasePadApproach(PadApproachKinds.TouchDown, 5, 6, 7);
        client.SendCancelLanding();

        var here = Assert.IsType<LandHereIntent>(wire.Sent[0]);
        Assert.Equal((1.5f, -2.5f, true), (here.X, here.Z, here.TouchDown));
        var pads = wire.Sent.Skip(1).Cast<PadApproachIntent>().ToList();
        Assert.Equal((PadApproachKinds.Reserve, 4, false), (pads[0].Kind, pads[0].PadIndex, pads[0].HasPadCell));
        Assert.Equal((PadApproachKinds.TouchDown, -1, true), (pads[1].Kind, pads[1].PadIndex, pads[1].HasPadCell));
        Assert.Equal((5, 6, 7), (pads[1].PadCellX, pads[1].PadCellY, pads[1].PadCellZ));
        Assert.Equal((PadApproachKinds.Cancel, -1, false), (pads[2].Kind, pads[2].PadIndex, pads[2].HasPadCell));
    }
}
