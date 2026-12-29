// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4795, #4797: whatever the server answers to a landing, or if it does not answer: the pilot is never stuck.</summary>
[Trait("Suite", "ClientCore")]
public sealed class LandingRunTests : IDisposable
{
    private readonly RecordingClientTransport _wire = new();
    private readonly NetworkClient _client;
    private readonly LandingRun _run;

    public LandingRunTests()
    {
        _client = new NetworkClient(_wire);
        _client.Connect("scripted", 0);
        _wire.Sent.Clear();
        _run = new LandingRun(_client);
    }

    public void Dispose()
    {
        _client.Dispose();
        _wire.Dispose();
    }

    private static LandingGuide Spot(float x, float z, string reason = "")
        => new() { Kind = LandingGuideKinds.Spot, X = x, Y = 30f, Z = z, Reason = reason };

    private static PadReservation Yes(int pad, float x = 10f) => new() { Ok = true, PadIndex = pad, X = x, Y = 20f, Z = 5f };

    private T Last<T>() => Assert.IsType<T>(_wire.Sent[^1]);

    private void FlyTo(float x)
    {
        Assert.True(_run.AskSpot(x, 0f));
        Assert.Equal(LandingNewsKind.Way, _run.OnGuide(Spot(x, 0f)).Kind);
    }

    [Fact]
    public void OpenGround_FromTheWishToTheGround()
    {
        Assert.True(_run.AskSpot(12.5f, -3.5f));
        Assert.False(Last<LandHereIntent>().TouchDown);
        Assert.Equal(LandingPhase.Asking, _run.Phase);

        var news = _run.OnGuide(Spot(40f, 8f, "@srv.flight.guide_spot"));
        Assert.Equal((LandingNewsKind.Way, "@srv.flight.guide_spot"), (news.Kind, news.ServerText));
        Assert.Equal((LandingPhase.Flying, (40f, 30f, 8f)), (_run.Phase, _run.Rest));

        _run.AskTouchDown();
        var down = Last<LandHereIntent>();
        Assert.Equal((40f, 8f, true), (down.X, down.Z, down.TouchDown));
        Assert.Equal(LandingPhase.Asked, _run.Phase);
        Assert.False(_run.CanCancel);
        _run.AskTouchDown();
        Assert.Equal(2, _wire.Sent.Count);
    }

    [Fact]
    public void AnOldPad_AndABasePad_AreNamedInBothSteps()
    {
        _run.AskPad(LandingPadRef.Old(3));
        Assert.Equal((PadApproachKinds.Reserve, 3), (Last<PadApproachIntent>().Kind, Last<PadApproachIntent>().PadIndex));
        Assert.Equal(LandingNewsKind.Way, _run.OnReservation(Yes(3)).Kind);
        _run.AskTouchDown();
        Assert.Equal((PadApproachKinds.TouchDown, 3), (Last<PadApproachIntent>().Kind, Last<PadApproachIntent>().PadIndex));
        _run.Drop();

        _run.AskPad(LandingPadRef.Base(7, 8, 9));
        Assert.Equal(LandingNewsKind.None, _run.OnReservation(Yes(3)).Kind); // about another pad
        Assert.Equal(LandingNewsKind.Way, _run.OnReservation(new PadReservation { Ok = true, HasPadCell = true, PadCellX = 7, PadCellY = 8, PadCellZ = 9 }).Kind);
        _run.AskTouchDown();
        var down = Last<PadApproachIntent>();
        Assert.Equal((PadApproachKinds.TouchDown, true, 7, 8, 9), (down.Kind, down.HasPadCell, down.PadCellX, down.PadCellY, down.PadCellZ));
    }

    [Fact]
    public void ARefusedSecondStep_WithAnotherPlace_IsANewWay()
    {
        FlyTo(10f);
        _run.AskTouchDown();
        Assert.Equal(LandingNewsKind.Way, _run.OnGuide(Spot(60f, 0f)).Kind);
        Assert.Equal((LandingPhase.Flying, 60f), (_run.Phase, _run.Rest.X));
        _run.AskTouchDown();
        Assert.Equal(60f, Last<LandHereIntent>().X);
    }

    [Fact]
    public void ARefusedSecondStep_WithoutAPlace_GivesTheShipBack()
    {
        FlyTo(10f);
        _run.AskTouchDown();
        var news = _run.OnGuide(new LandingGuide { Kind = LandingGuideKinds.None, Reason = "@srv.flight.reason.nospot" });
        Assert.Equal((LandingNewsKind.Over, "@srv.flight.reason.nospot"), (news.Kind, news.ServerText));
        Assert.False(_run.Active);
        Assert.True(_run.AskSpot(1f, 1f));
    }

    /// <summary>The search on open ground may end on an old pad: from there on it is a landing on that pad.</summary>
    [Fact]
    public void NoGroundButAPad_GoesOnWithThePad()
    {
        _run.AskSpot(1f, 1f);
        Assert.Equal(LandingNewsKind.Way, _run.OnGuide(new LandingGuide { Kind = LandingGuideKinds.Pad, PadIndex = 6, X = 9f }).Kind);
        Assert.Equal(LandingPadRef.Old(6), _run.Pad);
        _run.AskTouchDown();
        Assert.Equal((PadApproachKinds.TouchDown, 6), (Last<PadApproachIntent>().Kind, Last<PadApproachIntent>().PadIndex));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALostReservation_EndsTheLanding(bool asked)
    {
        _run.AskPad(LandingPadRef.Old(3));
        _run.OnReservation(Yes(3));
        if (asked)
        {
            _run.AskTouchDown();
        }

        var news = _run.OnReservation(new PadReservation { Ok = false, PadIndex = 3, Reason = "@srv.land.pad_taken" });
        Assert.Equal((LandingNewsKind.Over, "@srv.land.pad_taken"), (news.Kind, news.ServerText));
        Assert.False(_run.Active);

        _run.AskPad(LandingPadRef.Old(4));
        Assert.Equal("ui.air.landing_off", _run.OnReservation(new PadReservation { Ok = false }).TextKey); // a no without a name or a word
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASilentServer_IsNotWaitedForForever(bool asked)
    {
        _run.AskSpot(1f, 1f);
        if (asked)
        {
            _run.OnGuide(Spot(1f, 1f));
            _run.AskTouchDown();
        }

        Assert.Equal(LandingNewsKind.None, _run.Tick(LandingRun.AnswerSeconds - 0.1f, false).Kind);
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(LandingNewsKind.None, _run.Tick(0f, false).Kind); // a pause is no silence
        }

        var news = _run.Tick(0.2f, false);
        Assert.Equal((LandingNewsKind.Over, LandingRun.NoAnswerKey), (news.Kind, news.TextKey));
        Assert.False(_run.Active);
        Assert.Equal(PadApproachKinds.Cancel, Last<PadApproachIntent>().Kind);
    }

    /// <summary>The world was held in the moment the ship asked: the server heard nothing.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AfterAPause_TheShipAsksOnceMoreToBePutDown(bool pad)
    {
        if (pad)
        {
            _run.AskPad(LandingPadRef.Old(3));
            _run.OnReservation(Yes(3));
        }
        else
        {
            FlyTo(10f);
        }

        int Downs() => _wire.Sent.Count(m => m is LandHereIntent { TouchDown: true } or PadApproachIntent { Kind: PadApproachKinds.TouchDown });
        _run.HearPause(true);
        _run.HearPause(false);
        Assert.Equal(0, Downs()); // on its way there is nothing to repeat
        _run.AskTouchDown();
        _run.HearPause(false);
        Assert.Equal(1, Downs());
        for (int i = 0; i < 5; i++)
        {
            _run.HearPause(true);
        }

        Assert.Equal(1, Downs());
        for (int i = 0; i < 5; i++)
        {
            _run.HearPause(false);
        }

        Assert.Equal(2, Downs());
        Assert.False(_run.CanCancel);
    }

    [Fact]
    public void ALongWay_KeepsItsPlace_AndTheAnswerChangesNothing()
    {
        FlyTo(10f);
        int sent = _wire.Sent.Count;
        _run.Tick((float)AtmosphereFlightRules.ReservationRenewSeconds + 0.1f, false);
        Assert.Equal(sent, _wire.Sent.Count); // on the last blocks nothing is asked any more
        _run.Tick(0.1f, true);
        Assert.Equal((10f, false), (Last<LandHereIntent>().X, Last<LandHereIntent>().TouchDown));
        Assert.Equal(LandingNewsKind.None, _run.OnGuide(Spot(10f, 0f)).Kind);
        _run.Tick(1f, true);
        Assert.Equal(sent + 1, _wire.Sent.Count);
        Assert.Equal(LandingNewsKind.Way, _run.OnGuide(Spot(20f, 0f)).Kind); // the place is no longer free, here is another
    }

    [Fact]
    public void AnswersThatComeTooLate_CountForNothing()
    {
        _run.AskSpot(1f, 1f);
        _run.Cancel();
        Assert.Equal(LandingNewsKind.None, _run.OnGuide(Spot(1f, 1f)).Kind);
        _run.AskPad(LandingPadRef.Old(2));
        Assert.Equal(LandingNewsKind.None, _run.OnGuide(Spot(1f, 1f)).Kind);
        Assert.Equal(LandingPhase.Asking, _run.Phase);
        _run.Drop();
        Assert.Equal(LandingNewsKind.None, _run.OnReservation(Yes(2)).Kind);
        Assert.False(_run.Active);
    }

    [Fact]
    public void ANewWish_ReplacesTheOldOne_ButNotWhileTheShipIsPutDown()
    {
        FlyTo(10f);
        Assert.True(_run.AskPad(LandingPadRef.Old(1)));
        Assert.Equal(new[] { PadApproachKinds.Cancel, PadApproachKinds.Reserve }, _wire.Sent.OfType<PadApproachIntent>().Select(p => p.Kind));
        _run.OnReservation(Yes(1));
        _run.AskTouchDown();
        Assert.False(_run.AskSpot(3f, 3f));
        Assert.Equal(LandingPhase.Asked, _run.Phase);
    }

    /// <summary>A server that sends the ship to the same place again and again would keep it for ever.</summary>
    [Fact]
    public void TheSamePlace_AgainAndAgain_EndsToo()
    {
        FlyTo(10f);
        int ways = 0;
        while (_run.Active && ways < 50)
        {
            _run.AskTouchDown();
            ways += _run.OnGuide(Spot(10f, 0f)).Kind == LandingNewsKind.Way ? 1 : 0;
        }

        Assert.False(_run.Active);
        Assert.Equal(LandingRun.MostTries - 1, ways);
    }

    [Fact]
    public void ACorrection_InTheLastMoment_FliesTheWayAgain()
    {
        FlyTo(10f);
        _run.AskTouchDown();
        _run.FlyAgain();
        Assert.Equal(LandingPhase.Flying, _run.Phase);
        _run.AskTouchDown();
        Assert.Equal(2, _wire.Sent.OfType<LandHereIntent>().Count(m => m.TouchDown));
    }
}
