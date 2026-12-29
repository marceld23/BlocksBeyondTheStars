// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: the four ways between space, air and ground, each from its beginning to its end, with everything the server and
/// the pilot can do in between.</summary>
public sealed class AirRouteRunTests
{
    private const float Dt = 0.05f;

    private readonly AirRouteRun _run = new();
    private AirRouteInput _in = new() { BankDensity = 1f };
    private int _asks;
    private int _noAnswers;

    private void Run(float seconds, float dt = Dt)
    {
        for (float t = 0f; t < seconds - (dt * 0.5f); t += dt)
        {
            _run.Tick(dt, _in);
            _in.Refused = false; // a word is heard once
            _asks += _run.TakeAsk() ? 1 : 0;
            _noAnswers += _run.NoAnswer ? 1 : 0;
        }
    }

    private void Is(AirRoute route, AirStage stage)
    {
        Assert.Equal(route, _run.Route);
        Assert.Equal(stage, _run.Stage);
    }

    private void Dive(AirStage until)
    {
        _in.InSpaceView = true;
        Assert.True(_run.Begin(AirRoute.SpaceToAir));
        for (int i = 0; i < 400 && _run.Stage != until; i++)
        {
            Run(Dt);
        }

        Is(AirRoute.SpaceToAir, until);
    }

    private void Climb(AirStage until)
    {
        _in.Airborne = true;
        Assert.True(_run.Begin(AirRoute.AirToSpace));
        for (int i = 0; i < 400 && _run.Stage != until; i++)
        {
            Run(Dt);
        }

        Is(AirRoute.AirToSpace, until);
    }

    /// <summary>The server's batch: out of space, over the planet.</summary>
    private void TheServerMovesHim()
    {
        _in.InSpaceView = false;
        _in.Airborne = _in.WorldChanges = true;
        _run.Arrive();
    }

    private void OpensAndEnds()
    {
        _in.BankDensity = 0f;
        Run(Dt * 2f);
        Is(AirRoute.None, AirStage.None);
        Assert.InRange(_run.Density, 0f, 0.01f);
    }

    [Fact]
    public void ADive_GlowsClosesAsksWaitsAndOpens()
    {
        Dive(AirStage.Glow);
        Run(3.9f);
        Is(AirRoute.SpaceToAir, AirStage.Glow);
        Assert.Equal(0f, _run.Density);
        Run(0.2f);
        Is(AirRoute.SpaceToAir, AirStage.Closing);
        Assert.Equal(0, _asks);
        Run(1.3f);
        Is(AirRoute.SpaceToAir, AirStage.Waiting);
        Assert.Equal(1f, _run.Density);
        Run(40f);
        Is(AirRoute.SpaceToAir, AirStage.Waiting); // as long as the world takes
        Assert.Equal(1, _asks);
        TheServerMovesHim();
        Run(1f);
        Is(AirRoute.SpaceToAir, AirStage.Thinning);
        Assert.Equal(1f, _run.Density);
        _in.BankDensity = 0.4f;
        Run(Dt);
        Assert.Equal(0.4f, _run.Density);
        OpensAndEnds();
        Assert.Equal(1, _asks);
    }

    /// <summary>Thin air takes less time than thick air.</summary>
    [Theory]
    [InlineData(2f)]
    [InlineData(7f)]
    public void TheGlow_LastsAsLongAsTheDiveSays(float seconds)
    {
        _in.InSpaceView = true;
        Assert.True(_run.Begin(AirRoute.SpaceToAir, seconds));
        Assert.Equal(seconds, _run.GlowSeconds);
        Run(seconds - 0.1f);
        Is(AirRoute.SpaceToAir, AirStage.Glow);
        Run(0.2f);
        Is(AirRoute.SpaceToAir, AirStage.Closing);
        Assert.InRange(_run.StageTime, 0f, 0.1f);
    }

    /// <summary>What a dive was told holds for that dive alone.</summary>
    [Fact]
    public void TheNextDive_HasTheUsualGlow()
    {
        _in.InSpaceView = true;
        Assert.True(_run.Begin(AirRoute.SpaceToAir, 7f));
        _run.Abort();
        Run(0.1f);
        Assert.True(_run.Begin(AirRoute.SpaceToAir));
        Assert.Equal(AirRouteRun.UsualGlowSeconds, _run.GlowSeconds);
    }

    /// <summary>The server waits for the clouds only so long, and its answer to a dive that was called off may be on its
    /// way already: the player is over the planet, so the clouds are closed at once and open as after any dive.</summary>
    [Theory]
    [InlineData(AirStage.Glow)]
    [InlineData(AirStage.Closing)]
    [InlineData(AirStage.Waiting)]
    public void TheServersWord_WinsInEveryStage(AirStage stage)
    {
        Dive(stage);
        TheServerMovesHim();
        Run(Dt);
        Is(AirRoute.SpaceToAir, AirStage.Thinning);
        Assert.Equal(1f, _run.Density);
        Assert.InRange(_asks, 0, 1);
        OpensAndEnds();
    }

    [Theory]
    [InlineData(AirStage.Glow)]
    [InlineData(AirStage.Closing)]
    [InlineData(AirStage.Waiting)]
    public void TheServersWord_AfterTheDiveWasCalledOff_BringsHimDownAllTheSame(AirStage stage)
    {
        Dive(stage);
        _run.Abort();
        Run(0.2f);
        TheServerMovesHim();
        Run(Dt);
        Is(AirRoute.SpaceToAir, AirStage.Thinning);
        OpensAndEnds();
    }

    /// <summary>The word comes when the turned-back dive is long over.</summary>
    [Fact]
    public void TheServersWord_WithoutAnyWay_IsAnArrivalToo()
    {
        TheServerMovesHim();
        Run(Dt);
        Is(AirRoute.SpaceToAir, AirStage.Thinning);
        Assert.Equal(0, _asks);
        OpensAndEnds();
    }

    /// <summary>The batch may be cut between two frames: the space view closes first, the flight begins a frame later.</summary>
    [Theory]
    [InlineData(AirStage.Glow)]
    [InlineData(AirStage.Closing)]
    [InlineData(AirStage.Waiting)]
    public void BetweenTheWorlds_TheCloudsAreClosed(AirStage stage)
    {
        Dive(stage);
        _run.WorldChanges();
        _in.WorldChanges = true;
        _in.InSpaceView = false;
        Run(5f);
        Is(AirRoute.SpaceToAir, AirStage.Waiting);
        Assert.Equal(1f, _run.Density);
        int asked = _asks;
        TheServerMovesHim();
        Run(1f);
        Is(AirRoute.SpaceToAir, AirStage.Thinning);
        Assert.Equal(asked, _asks); // it is there already: nobody asks for it
    }

    [Theory]
    [InlineData(AirStage.Glow)]
    [InlineData(AirStage.Closing)]
    [InlineData(AirStage.Waiting)]
    public void CalledOff_TheCloudsOpenInSpace(AirStage stage)
    {
        Dive(stage);
        _run.Abort();
        Is(AirRoute.SpaceToAir, AirStage.Returning);
        Assert.False(_run.Diving);
        Run(1.1f);
        Is(AirRoute.None, AirStage.None);
        Assert.InRange(_run.Density, 0f, 0.01f);
        Assert.Equal(stage == AirStage.Waiting ? 1 : 0, _asks);
    }

    [Fact]
    public void ASecondDive_RightAfterTheFirst_StartsAtItsBeginning()
    {
        Dive(AirStage.Waiting);
        _run.Abort();
        Run(0.3f);
        float left = _run.Density;
        Assert.InRange(left, 0.5f, 0.9f);
        Assert.True(_run.Begin(AirRoute.SpaceToAir));
        Is(AirRoute.SpaceToAir, AirStage.Glow);
        Run(Dt);
        Assert.InRange(_run.Density, left - 0.1f, left); // the old clouds go on opening
        Run(5.5f);
        Is(AirRoute.SpaceToAir, AirStage.Waiting);
        Assert.Equal(2, _asks); // one for each
    }

    /// <summary>The ship is lost, a jump begins, the connection goes: the space view closes and no world opens.</summary>
    [Fact]
    public void WhenTheSpaceFlightEnds_TheDiveEndsWithIt()
    {
        Dive(AirStage.Waiting);
        _in.InSpaceView = false;
        Run(Dt);
        Is(AirRoute.SpaceToAir, AirStage.Returning);
        Run(1.1f);
        Is(AirRoute.None, AirStage.None);
    }

    /// <summary>The flight ends while the clouds are still open only a little: they go in a second, whatever the land does.</summary>
    [Fact]
    public void WhenTheFlightEnds_NobodyIsLeftInTheClouds()
    {
        TheServerMovesHim();
        Run(1f);
        _in.Airborne = false;
        Run(1.2f);
        Is(AirRoute.None, AirStage.None);
    }

    [Fact]
    public void WhileAWayRuns_NoOtherBegins()
    {
        Dive(AirStage.Glow);
        foreach (var other in new[] { AirRoute.SpaceToAir, AirRoute.AirToSpace, AirRoute.PadToAir, AirRoute.AirToGround, AirRoute.None })
        {
            Assert.False(_run.Begin(other));
        }

        Is(AirRoute.SpaceToAir, AirStage.Glow);
    }

    /// <summary>The land still grows when the pilot wants to go down, or up again: his way comes first.</summary>
    [Theory]
    [InlineData(AirRoute.AirToGround)]
    [InlineData(AirRoute.AirToSpace)]
    public void OverThePlanet_TheOpeningClouds_HoldNobodyUp(AirRoute next)
    {
        TheServerMovesHim();
        Run(1f);
        Assert.True(_run.Begin(next));
        Assert.Equal(next, _run.Route);
    }

    [Fact]
    public void AClimb_ClosesAsksAndOpensInSpace()
    {
        Climb(AirStage.Closing);
        Assert.False(_run.PilotSteers);
        Run(0.4f);
        Is(AirRoute.AirToSpace, AirStage.Closing);
        Assert.Equal(0, _asks);
        Run(0.3f);
        Is(AirRoute.AirToSpace, AirStage.Waiting);
        Assert.Equal(1, _asks);
        _in.Airborne = false;  // the flight is over …
        Run(1f);
        Is(AirRoute.AirToSpace, AirStage.Waiting);
        Assert.Equal(1f, _run.Density);
        _in.InSpaceView = true; // … and the space view is there
        Run(Dt);
        Is(AirRoute.AirToSpace, AirStage.Thinning);
        Assert.True(_run.PilotSteers);
        Run(1f);
        Is(AirRoute.None, AirStage.None);
        Assert.Equal(1, _asks);
        Assert.Equal(0, _noAnswers);
    }

    /// <summary>"Climb a little higher": the ship is the pilot's again at once.</summary>
    [Theory]
    [InlineData(AirStage.Closing)]
    [InlineData(AirStage.Waiting)]
    public void ARefusedClimb_GoesOnFlying(AirStage stage)
    {
        Climb(stage);
        Run(0.3f);
        _in.Refused = true;
        Run(Dt);
        Is(AirRoute.AirToSpace, AirStage.Returning);
        Assert.True(_run.PilotSteers);
        Run(1.1f);
        Is(AirRoute.None, AirStage.None);
        Assert.Equal(0, _noAnswers);
    }

    [Fact]
    public void AClimbWithoutAnAnswer_EndsAfterEightSeconds_AndSaysSoOnce()
    {
        Climb(AirStage.Waiting);
        Run(7.8f);
        Is(AirRoute.AirToSpace, AirStage.Waiting);
        Run(0.3f);
        Is(AirRoute.AirToSpace, AirStage.Returning);
        Run(2f);
        Is(AirRoute.None, AirStage.None);
        Assert.Equal(1, _noAnswers);
        _in.InSpaceView = true; // the answer all the same: the view opens without clouds
        _in.Airborne = false;
        Run(1f);
        Is(AirRoute.None, AirStage.None);
    }

    /// <summary>He dies, or somebody puts him somewhere, while the clouds are closed.</summary>
    [Fact]
    public void AClimb_EndsWhenTheServerSetsThePlayerDown()
    {
        Climb(AirStage.Waiting);
        _in.Airborne = false;
        _in.SetDown = true;
        Run(Dt);
        Is(AirRoute.AirToSpace, AirStage.Returning);
        Assert.Equal(0, _noAnswers);
    }

    /// <summary>The flight ended before the clouds were closed: there is nothing left to ask for.</summary>
    [Fact]
    public void AClimb_AsksNothing_OnceTheFlightIsOver()
    {
        Climb(AirStage.Closing);
        _in.Airborne = false;
        Run(1f);
        Is(AirRoute.AirToSpace, AirStage.Waiting);
        Assert.Equal(0, _asks);
    }

    /// <summary>The player dives again while the clouds of his climb still open.</summary>
    [Fact]
    public void ADive_RightAfterAClimb_Begins()
    {
        Climb(AirStage.Waiting);
        _in.Airborne = false;
        _in.InSpaceView = true;
        Run(0.2f);
        Is(AirRoute.AirToSpace, AirStage.Thinning);
        Assert.True(_run.Begin(AirRoute.SpaceToAir));
        Is(AirRoute.SpaceToAir, AirStage.Glow);
    }

    [Fact]
    public void ALiftOff_HasNoClouds_AndEndsInTheAir()
    {
        Assert.True(_run.Begin(AirRoute.PadToAir));
        Run(2f);
        Is(AirRoute.PadToAir, AirStage.Waiting);
        Assert.Equal(0f, _run.Density);
        Assert.True(_run.PilotSteers);
        _in.Airborne = true;
        Run(Dt);
        Is(AirRoute.None, AirStage.None);
        Assert.Equal(0, _asks); // the start asks itself
        Assert.Equal(0, _noAnswers);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void ALiftOff_ThatDoesNotCome_Ends(bool refused, int noAnswers)
    {
        Assert.True(_run.Begin(AirRoute.PadToAir));
        _in.Refused = refused;
        Run(refused ? Dt : 8.1f);
        Is(AirRoute.None, AirStage.None);
        Assert.Equal(noAnswers, _noAnswers);
    }

    [Fact]
    public void ALanding_HandsTheShipToTheFilm_AndEndsWithIt()
    {
        _in.Airborne = true;
        Assert.True(_run.Begin(AirRoute.AirToGround));
        Run(20f); // the server still looks at the place
        Is(AirRoute.AirToGround, AirStage.Handover);
        Assert.False(_run.WantsFilm);
        Assert.True(_run.PilotSteers);
        _in.Airborne = false;
        Run(Dt);
        Assert.False(_run.WantsFilm); // the body is not in its ship yet
        _in.SetDown = true;
        Run(Dt);
        Assert.True(_run.WantsFilm);
        _run.FilmBegan();
        _in.FilmRuns = true;
        Run(6f);
        Is(AirRoute.AirToGround, AirStage.Handover);
        Assert.False(_run.WantsFilm);
        _in.FilmRuns = false;
        Run(Dt);
        Is(AirRoute.None, AirStage.None);
        Assert.Equal(0, _asks);
    }

    /// <summary>The parked ship never comes: the player stands in his ship, without a film.</summary>
    [Fact]
    public void ALandingWithoutAShip_EndsAfterThreeSeconds()
    {
        _in.Airborne = true;
        Assert.True(_run.Begin(AirRoute.AirToGround));
        Run(1f);
        _in.Airborne = false;
        _in.SetDown = true;
        Run(2.8f);
        Assert.True(_run.WantsFilm);
        Run(0.4f);
        Is(AirRoute.None, AirStage.None);
        Assert.False(_run.WantsFilm);
    }

    /// <summary>The server found the place taken and sends the ship to another: that landing begins like the first.</summary>
    [Fact]
    public void ALandingTheServerDidNotGrant_IsReplacedByTheNextWay()
    {
        _in.Airborne = true;
        Assert.True(_run.Begin(AirRoute.AirToGround));
        Run(4f);
        Assert.True(_run.Begin(AirRoute.AirToGround));
        Run(1f);
        Assert.True(_run.Begin(AirRoute.AirToSpace));
        Is(AirRoute.AirToSpace, AirStage.Closing);
    }

    [Fact]
    public void WhileTheFilmRuns_NothingElseBegins()
    {
        _in.Airborne = true;
        Assert.True(_run.Begin(AirRoute.AirToGround));
        _in.Airborne = false;
        _in.SetDown = _in.FilmRuns = true;
        Run(Dt);
        _run.FilmBegan();
        Run(1f);
        Assert.False(_run.Begin(AirRoute.PadToAir));
        Is(AirRoute.AirToGround, AirStage.Handover);
    }

    [Theory]
    [InlineData(AirRoute.PadToAir)]
    [InlineData(AirRoute.AirToGround)]
    public void AWayWithoutClouds_JustEnds(AirRoute route)
    {
        Assert.True(_run.Begin(route));
        _run.Abort();
        Is(AirRoute.None, AirStage.None);
    }

    /// <summary>It is called at every ordinary change of world.</summary>
    [Fact]
    public void CallingOffNothing_DoesNothing()
    {
        _run.Abort();
        Is(AirRoute.None, AirStage.None);
        Assert.Equal(0f, _run.Density);
        Assert.False(_run.TakeAsk());
    }

    /// <summary>The menu of a singleplayer game: the server drops what is asked meanwhile, so nothing may be asked.</summary>
    [Theory]
    [InlineData(AirRoute.SpaceToAir, AirStage.Closing)]
    [InlineData(AirRoute.AirToSpace, AirStage.Closing)]
    [InlineData(AirRoute.AirToSpace, AirStage.Waiting)]
    public void InAPausedWorld_TheWayStandsStill(AirRoute route, AirStage stage)
    {
        if (route == AirRoute.SpaceToAir)
        {
            Dive(stage);
        }
        else
        {
            Climb(stage);
        }

        float density = _run.Density;
        int asked = _asks;
        for (int i = 0; i < 1000; i++)
        {
            _run.Tick(0f, _in);
            Assert.False(_run.TakeAsk());
            Assert.False(_run.NoAnswer);
        }

        Is(route, stage);
        Assert.Equal(density, _run.Density);
        Assert.Equal(asked, _asks);
    }

    /// <summary>A browser at four frames a second goes through every stage and asks once.</summary>
    [Fact]
    public void LongFrames_SkipNoStage()
    {
        _in.InSpaceView = true;
        Assert.True(_run.Begin(AirRoute.SpaceToAir));
        var seen = new List<AirStage>();
        for (int i = 0; i < 40; i++)
        {
            Run(0.25f, 0.25f);
            if (seen.Count == 0 || seen[^1] != _run.Stage)
            {
                seen.Add(_run.Stage);
            }
        }

        Assert.Equal(new[] { AirStage.Glow, AirStage.Closing, AirStage.Waiting }, seen);
        Assert.Equal(1, _asks);
    }

    /// <summary>Whatever happens, a density is never outside its range and an ended way leaves no clouds.</summary>
    [Fact]
    public void AnyOrderOfEvents_EndsWithoutClouds()
    {
        var rng = new Random(4793);
        for (int round = 0; round < 300; round++)
        {
            var run = new AirRouteRun();
            var i = new AirRouteInput { BankDensity = 1f };
            for (int step = 0; step < 200; step++)
            {
                switch (rng.Next(12))
                {
                    case 0: run.Begin((AirRoute)rng.Next(5)); break;
                    case 1: run.Abort(); break;
                    case 2: run.Arrive(); i.Airborne = true; break;
                    case 3: run.WorldChanges(); break;
                    case 4: i.Airborne = rng.Next(2) == 0; break;
                    case 5: i.InSpaceView = rng.Next(2) == 0; break;
                    case 6: i.Refused = rng.Next(2) == 0; break;
                    case 7: i.SetDown = rng.Next(2) == 0; break;
                }

                run.Tick((float)rng.NextDouble() * 0.25f, i);
                run.TakeAsk();
                Assert.InRange(run.Density, 0f, 1f);
            }

            // The player stands somewhere, the server is quiet.
            i = default;
            for (int step = 0; step < 100; step++)
            {
                run.Tick(0.25f, i);
            }

            Assert.Equal(AirRoute.None, run.Route);
            Assert.Equal(0f, run.Density);
        }
    }
}
