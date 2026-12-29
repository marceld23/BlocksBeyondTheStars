// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4794: the client's copy of the flight over a planet, message by message.</summary>
[Trait("Suite", "ClientCore")]
public sealed class AirborneClientStateTests
{
    private static AirborneState Dive(float x = 10f) => new()
    {
        Active = true,
        Source = AirborneSources.Dive,
        WorldId = 3,
        BodyId = "moon",
        X = x,
        Y = 150f,
        Z = -20f,
        Yaw = 90f,
        Speed = 30f,
        Ceiling = 190f,
        ShipFactor = 1.1f,
        SmallBody = true,
        LandingMode = LandingModes.Anywhere,
    };

    [Fact]
    public void BeforeAnyWord_NobodyFlies()
    {
        var air = new AirborneClientState();

        Assert.False(air.CanFlyOver);
        Assert.False(air.Airborne);
        Assert.Equal(1f, air.ShipFactor);
        Assert.Equal(255, air.EntryPhase);
        Assert.Equal(0f, air.LoadShare);
        Assert.Null(air.TakeStateText());
        Assert.Null(air.TakeGuide());
        Assert.Null(air.TakeReservation());
        Assert.Null(air.Spot);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheJoin_SaysWhetherPlanetsCanBeFlownOver(bool supported)
    {
        var air = new AirborneClientState();
        air.OnState(Dive()); // left over from an earlier session

        air.OnJoin(new JoinAccepted { AtmosphereFlightSupported = supported });

        Assert.Equal(supported, air.CanFlyOver);
        Assert.False(air.Airborne);
    }

    [Fact]
    public void TheStart_BringsThePoseAndTheRules()
    {
        var air = new AirborneClientState();

        air.OnState(Dive());

        Assert.True(air.Airborne);
        Assert.Equal(AirborneSources.Dive, air.Source);
        Assert.Equal("moon", air.BodyId);
        Assert.Equal((10f, 150f, -20f, 90f, 30f), (air.X, air.Y, air.Z, air.Yaw, air.Speed));
        Assert.Equal((190f, 1.1f), (air.Ceiling, air.ShipFactor));
        Assert.True(air.SmallBody);
        Assert.Equal(LandingModes.Anywhere, air.LandingMode);
        Assert.Equal(1f, air.LoadShare);
    }

    [Fact]
    public void PoseSerial_RisesWithEveryPose_AndNotWithAnEnd()
    {
        var air = new AirborneClientState();
        air.OnState(Dive());
        Assert.Equal(1, air.PoseSerial);

        air.OnState(new AirborneState { Active = true, Source = AirborneSources.Correction, X = 4f });
        Assert.Equal(2, air.PoseSerial);
        Assert.Equal(4f, air.X);

        air.OnState(new AirborneState { Source = AirborneSources.Ended });
        Assert.Equal(2, air.PoseSerial);
        Assert.Equal(4f, air.X); // the last pose stays readable for the handover
    }

    [Fact]
    public void TheEnd_KeepsItsReason_AndDropsTheLanding()
    {
        var air = new AirborneClientState();
        air.OnState(Dive());
        air.OnSpot(new LandingSpotState { Grade = LandingGrades.Good });
        air.OnGuide(new LandingGuide());
        air.OnReservation(new PadReservation());

        air.OnState(new AirborneState { Source = AirborneSources.Ended, Reason = "@srv.flight.spot_moved" });

        Assert.False(air.Airborne);
        Assert.Equal("@srv.flight.spot_moved", air.EndReason);
        Assert.Null(air.Spot);
        Assert.Null(air.TakeGuide());
        Assert.Null(air.TakeReservation());

        air.OnState(Dive());
        Assert.Equal(string.Empty, air.EndReason);
    }

    [Fact]
    public void TakeStateText_GivesTheLastReasonOnce_WhetherTheFlightGoesOnOrNot()
    {
        var air = new AirborneClientState();
        air.OnState(Dive());
        Assert.Null(air.TakeStateText());

        air.OnState(new AirborneState { Active = true, Source = AirborneSources.Correction, Reason = "@srv.flight.climb_higher" });
        air.OnState(new AirborneState { Active = true, Source = AirborneSources.Correction }); // a word without a text takes none away
        Assert.Equal("@srv.flight.climb_higher", air.TakeStateText());
        Assert.Null(air.TakeStateText());

        air.OnState(new AirborneState { Source = AirborneSources.Ended, Reason = "@srv.space.board_first" }); // a refused lift-off
        Assert.Equal("@srv.space.board_first", air.TakeStateText());
        Assert.Null(air.TakeStateText());
    }

    [Fact]
    public void TheDive_FollowsTheServersWords_AndEndsWithTheFlight()
    {
        var air = new AirborneClientState();
        air.BeginEntry("moon");
        Assert.Equal(("moon", (byte)255), (air.EntryBodyId, air.EntryPhase));

        air.OnEntry(new AtmosphereEntryState { BodyId = "moon", Phase = EntryPhases.Loading, Reason = "@srv.flight.busy" });
        Assert.Equal(EntryPhases.Loading, air.EntryPhase);
        Assert.Equal("@srv.flight.busy", air.EntryReason);

        air.OnEntry(new AtmosphereEntryState { BodyId = "moon", Phase = EntryPhases.Switching });
        air.OnWorldReset(airborne: true);
        Assert.Equal(EntryPhases.Switching, air.EntryPhase); // the change of world belongs to the dive

        air.OnState(Dive());
        Assert.Equal(255, air.EntryPhase);
        Assert.Equal(string.Empty, air.EntryReason);
        Assert.Equal(2, air.EntryWords);
    }

    [Fact]
    public void ARefusal_StaysUntilTheNextDive()
    {
        var air = new AirborneClientState();
        air.BeginEntry("core");
        air.OnEntry(new AtmosphereEntryState { Phase = EntryPhases.Refused, Reason = "@srv.flight.no_dive_here" });
        Assert.Equal("core", air.EntryBodyId); // an answer without a name keeps it
        Assert.Equal((EntryPhases.Refused, "@srv.flight.no_dive_here"), (air.EntryPhase, air.EntryReason));

        air.BeginEntry("moon");
        Assert.Equal(((byte)255, string.Empty), (air.EntryPhase, air.EntryReason));
    }

    [Fact]
    public void LoadShare_BelongsToTheBodyOfTheDive_AndKnowsWhatTheApproachLearned()
    {
        var air = new AirborneClientState();
        air.OnProgress(new WorldLoadProgress { BodyId = "moon", Step = 1, Steps = 4 }); // during the approach
        air.OnProgress(new WorldLoadProgress { BodyId = "mars", Step = 3, Steps = 4 });

        air.BeginEntry("moon");
        Assert.Equal(0.25f, air.LoadShare);

        air.OnProgress(new WorldLoadProgress { BodyId = "moon", Step = 5, Steps = 4 });
        Assert.Equal(1f, air.LoadShare);

        air.OnProgress(new WorldLoadProgress { BodyId = "moon", Step = 3, Steps = 4, Failed = true });
        Assert.Equal(0f, air.LoadShare);

        air.OnProgress(new WorldLoadProgress { BodyId = "moon" }); // no steps known yet
        Assert.Equal(0f, air.LoadShare);
        Assert.Equal(5, air.EntryWords);
    }

    [Fact]
    public void ASecondDiveOntoTheSameBody_DoesNotStartAtTheOldShare()
    {
        var air = new AirborneClientState();
        air.BeginEntry("moon");
        air.OnProgress(new WorldLoadProgress { BodyId = "moon", Step = 4, Steps = 4 });
        air.OnState(Dive());
        air.OnState(new AirborneState { Source = AirborneSources.Ended });

        air.BeginEntry("moon");
        Assert.Equal(0f, air.LoadShare);
    }

    [Fact]
    public void Spot_GoesOutWithGradeZero()
    {
        var air = new AirborneClientState();
        air.OnSpot(new LandingSpotState { X = 5, Grade = LandingGrades.No, Reason = 2 });
        Assert.Equal(5, air.Spot!.X);

        air.OnSpot(new LandingSpotState { Grade = LandingGrades.Hidden });
        Assert.Null(air.Spot);
    }

    [Fact]
    public void TakeGuideAndTakeReservation_GiveTheNewestAnswerOnce()
    {
        var air = new AirborneClientState();
        var guide = new LandingGuide { Kind = LandingGuideKinds.Pad, PadIndex = 2 };
        air.OnGuide(new LandingGuide());
        air.OnGuide(guide);
        Assert.Same(guide, air.TakeGuide());
        Assert.Null(air.TakeGuide());

        var reservation = new PadReservation { Ok = true, PadIndex = 2 };
        air.OnReservation(reservation);
        Assert.Same(reservation, air.TakeReservation());
        Assert.Null(air.TakeReservation());
    }

    [Fact]
    public void OtherShips_AreKeptByPilot_UntilTheWorldChanges()
    {
        var air = new AirborneClientState();
        air.OnShips(new FlyingShips { Ships = new[] { new NetFlyingShip { PlayerId = "p2", X = 7f, Roll = 12f, Speed = 40f } } }, now: 1);

        Assert.True(air.Ships.Sample("p2", 1, 6000, out var pose));
        Assert.Equal((7f, 12f, 40f), (pose.X, pose.Bank, pose.Speed));
        Assert.False(air.Ships.Sample("p3", 1, 6000, out _));

        air.Ships.Drop(2.9);
        Assert.Single(air.Ships.All);
        air.Ships.Drop(3.1); // not named for two seconds
        Assert.Empty(air.Ships.All);

        air.OnShips(new FlyingShips { Ships = new[] { new NetFlyingShip { PlayerId = "p2" } } }, now: 4);
        air.OnWorldReset(airborne: true);
        Assert.Empty(air.Ships.All);
    }

    [Fact]
    public void AnOrdinaryChangeOfWorld_EndsTheFlight_ButNotTheServersLeave()
    {
        var air = new AirborneClientState();
        air.OnJoin(new JoinAccepted { AtmosphereFlightSupported = true });
        air.OnState(Dive());
        air.OnSpot(new LandingSpotState { Grade = LandingGrades.Legs });
        air.OnEntry(new AtmosphereEntryState { BodyId = "mars", Phase = EntryPhases.Loading });

        air.OnWorldReset(airborne: false);

        Assert.False(air.Airborne);
        Assert.True(air.CanFlyOver);
        Assert.Equal((string.Empty, (byte)255), (air.EntryBodyId, air.EntryPhase));
        Assert.Null(air.Spot);
    }

    [Fact]
    public void ALostConnection_ForgetsEverything_ButNeverCountsPosesBack()
    {
        var air = new AirborneClientState();
        air.OnJoin(new JoinAccepted { AtmosphereFlightSupported = true });
        air.OnState(Dive());
        air.OnState(new AirborneState { Active = true, Reason = "@x" });

        air.Reset();

        Assert.False(air.CanFlyOver);
        Assert.False(air.Airborne);
        Assert.Equal(string.Empty, air.BodyId);
        Assert.Equal(1f, air.ShipFactor);
        Assert.Null(air.TakeStateText());
        Assert.Equal(2, air.PoseSerial);
    }
}
