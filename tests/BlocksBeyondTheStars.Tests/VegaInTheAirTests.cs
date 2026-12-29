// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>What VEGA says about flying over a planet and about the old landing pads, and the steps of the basic training a flight by
/// hand counts for (#4801).</summary>
public sealed class VegaInTheAirTests : IDisposable
{
    private const string Tutorial = SvGameServer.OfficialTutorialPackId;
    private const string V = StoryRegistry.DefaultStoryId;
    private const string First = "vega.hint.air_first";
    private const string Pads = "vega.hint.air_pads";
    private const string Neutral = "vega.hint.old_pads";
    private const string Puzzled = "story.vega.pads.puzzled";
    private const string Service = "story.vega.pads.service";
    private static readonly string[] Lines = { First, Pads, Neutral, Puzzled, Service };

    private readonly FlightArena _arena = new();
    private readonly PlayerSession _ada;

    public VegaInTheAirTests()
    {
        _ada = _arena.Ada;
        _ada.State.GodMode = true;
    }

    public void Dispose() => _arena.Dispose();

    [Fact]
    public void TheFirstFlight_BringsOneLineAfterTheOther_AndNoneOfThemTwice()
    {
        TrainingDone();
        _arena.LiftOff(_ada);
        StayOver(APad());
        Assert.Equal(new[] { First }, Said());

        Wait(SvGameServer.AirTalkPauseSeconds - 5);
        Assert.Equal(new[] { First }, Said());
        Wait(10);
        Assert.Equal(new[] { First, Pads }, Said());
        Wait(SvGameServer.AirTalkPauseSeconds - 5);
        Assert.Equal(new[] { First, Pads }, Said());
        Wait(10);
        Assert.Equal(new[] { First, Pads, Puzzled }, Said());

        Wait(SvGameServer.AirTalkPauseSeconds * 3);
        _arena.Server.LandFromAirForTest(_ada, GameEventKeys.AirLandedPad);
        Wait(60);
        _arena.LiftOff(_ada);
        Wait(60);
        Assert.Equal(new[] { First, Pads, Puzzled }, Said());

        var back = _arena.Restart(crash: false);
        _arena.Hush();
        Settle();
        _arena.LiftOff(back);
        StayOver(APad());
        Wait(60);
        Assert.Empty(Said());
    }

    [Fact]
    public void ThePads_AreOnlyTalkedAbout_WhenOneIsThere()
    {
        TrainingDone();
        _arena.LiftOff(_ada);
        StayOver(FarFromEveryPad(SvGameServer.OldPadsInSightRange));
        Wait(60);
        Wait(60);
        Assert.DoesNotContain(Puzzled, Said());

        StayOver(APad());
        Wait(30);
        Wait(30);
        Assert.Equal(1, Said().Count(k => k == Pads));
        Assert.Equal(1, Said().Count(k => k == Puzzled));
    }

    /// <summary>"One key takes you there" is only said about a pad the player may use.</summary>
    [Fact]
    public void APadSomebodyElseStandsOn_IsNoPadToLandOn()
    {
        TrainingDone();
        var (x, z) = APad();
        var at = new Vector3f(x, 0f, z);
        int circumference = _arena.Server.World.Circumference;
        foreach (var pad in _arena.Server.LandingPadsOfForTest(_ada).Where(p => WorldConstants.WrapDistanceSquared(
                     at, new Vector3f(p.CenterX, 0f, p.CenterZ), circumference) <= 600f * 600f).ToList())
        {
            var guest = _arena.Join("Guest" + pad.Index);
            guest.AssignedPadIndex = pad.Index;
            Assert.Equal(_ada.CurrentLocationId, guest.CurrentLocationId);
        }

        _arena.LiftOff(_ada);
        StayOver((x, z));
        Wait(60);
        Wait(60);
        Assert.DoesNotContain(Pads, Said());
        Assert.Contains(Puzzled, Said()); // old it is all the same
    }

    [Fact]
    public void TheBasicTraining_GoesFirst_InTheAirToo()
    {
        TrainingAt("b6.1");
        FlyLongOverAPad();
        Assert.DoesNotContain(SvGameServer.OldPadsPuzzledKey, _ada.State.Milestones);

        TrainingDone(); // time goes by in there, and she may say it at once
        Wait(30);
        Wait(60);
        Assert.Contains(SvGameServer.OldPadsPuzzledKey, _ada.State.Milestones);
    }

    [Fact]
    public void WhoeverKnowsTheService_HearsWhoBuiltThePads_AndNotTheRiddleAnyMore()
    {
        TrainingDone();
        _ada.State.Milestones.Add(StoryPackKeys.Beat(V, 2));
        FlyLongOverAPad();
        Assert.Equal(new[] { First, Pads, Service }, Said());
    }

    [Fact]
    public void WhoeverHeardTheRiddle_HearsTheAnswer_OnceTheirStoryKnowsTheService()
    {
        TrainingDone();
        FlyLongOverAPad();
        Assert.Equal(new[] { First, Pads, Puzzled }, Said());

        _ada.State.Milestones.Add(StoryPackKeys.Beat(V, 2));
        Wait(30);
        Wait(60);
        Assert.Equal(new[] { First, Pads, Puzzled, Service }, Said());
    }

    [Fact]
    public void AWorldWithoutHerStory_HasTheNeutralLine()
    {
        TrainingDone();
        Assert.True(_arena.Server.SetActiveStory(StoryRegistry.NoneStoryId));
        FlyLongOverAPad();
        Assert.Equal(new[] { First, Pads, Neutral }, Said());
    }

    [Fact]
    public void VegaIsQuiet_WhileSomethingDangerousGoesOn_AndSaysItAfterwards()
    {
        TrainingDone();
        _ada.LastCombatAt = double.PositiveInfinity; // a fight that does not end by itself
        FlyLongOverAPad();
        Assert.Empty(Said());

        _ada.LastCombatAt = double.NegativeInfinity;
        Wait(1);
        Assert.Equal(new[] { First }, Said());
        Wait(30);
        Wait(30);
        Assert.Equal(new[] { First, Pads, Puzzled }, Said());
    }

    [Fact]
    public void WithTheHintsOff_NothingIsSpent()
    {
        TrainingDone();
        _ada.Vega.VegaHintsMuted = true;
        FlyLongOverAPad();
        Assert.DoesNotContain(First, Said());
        Assert.DoesNotContain(Pads, Said());

        _ada.Vega.VegaHintsMuted = false;
        Wait(30);
        Wait(30);
        Assert.Contains(First, Said());
        Assert.Contains(Pads, Said());
    }

    [Fact]
    public void ALandingOnAnOldPad_TellsWhoeverNeverSawOneFromTheAir()
    {
        TrainingDone();
        _arena.LiftOff(_ada);
        _arena.Server.AdvanceUptimeForTest(40); // no second of the flight in between
        _arena.Server.LandFromAirForTest(_ada, GameEventKeys.AirLandedBase);
        Assert.DoesNotContain(Puzzled, Said()); // the pad of a base is not old

        _arena.LiftOff(_ada);
        _arena.Server.AdvanceUptimeForTest(40);
        _arena.Server.LandFromAirForTest(_ada, GameEventKeys.AirLandedPad);
        Assert.Equal(1, Said().Count(k => k == Puzzled));
    }

    [Fact]
    public void OverAMoon_ThePadsAreNotExplained()
    {
        TrainingDone();
        string system = _arena.SystemOf(_arena.Home);
        var moon = _arena.Server.Galaxy.AllBodies().First(b => b.Kind == CelestialKind.Moon && b.SystemId == system
            && AtmosphereFlightRules.CanDiveInto(b.Id, b.Kind.ToString(), TestContent.Shared.GetPlanet(b.PlanetType ?? string.Empty)));
        _arena.FlyOver(_ada, moon.Id);
        StayOver(APad());
        Wait(60);
        Wait(60);
        Assert.Contains(Pads, Said());
        Assert.DoesNotContain(Puzzled, Said());
    }

    // ---------------- The basic training ----------------

    [Fact]
    public void TheTraining_CountsAFlightByHand_ForTheWayIntoSpace_AndForTheNewWorld()
    {
        TrainingAt("b6.1");
        _arena.LiftOff(_ada);
        Assert.False(StepDone("b6.1")); // over the planet is not in space yet
        FlightArena.Lift(_ada, _ada.Flight.Ceiling);
        _arena.Say(_ada, new ClimbToOrbitIntent());
        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.True(StepDone("b6.1"));

        TrainingAt("b6.7");
        _arena.FlyOver(_ada, _arena.Near);
        Assert.False(StepDone("b6.7")); // a world only flown over is not visited
        _arena.Server.LandFromAirForTest(_ada, GameEventKeys.AirLandedFree);
        Assert.True(StepDone("b6.7"));
    }

    [Fact]
    public void TheTraining_CountsALandingAtHome_WhereNoWorldIsNewAnyMore()
    {
        string system = _arena.SystemOf(_arena.Home);
        foreach (var body in _arena.Server.Galaxy.AllBodies().Where(b => b.SystemId == system))
        {
            _ada.State.LandedBodies.Add(body.Id);
        }

        TrainingAt("b6.7a", without: "b6.7");
        _arena.LiftOff(_ada);
        Assert.False(StepDone("b6.7a"));
        _arena.Server.LandFromAirForTest(_ada, GameEventKeys.AirLandedPad);
        Assert.True(StepDone("b6.7a"));
    }

    // ---------------- Helpers ----------------

    private List<string> Said() => _arena.Transport.LineKeys(_arena.Ada).Where(Lines.Contains).ToList();

    private bool StepDone(string step) => _ada.State.Milestones.Contains(StoryPackKeys.StepDone(Tutorial, step));

    /// <summary>The basic training is over and nothing else waits to be said.</summary>
    private void TrainingDone()
    {
        _arena.Say(_ada, new StoryPackIntent { PackId = Tutorial, Action = StoryPackActions.SkipPack });
        Settle();
    }

    private void Settle()
    {
        for (int i = 0; i < 40 && (i < 4 || _arena.Ada.Story.CutsceneQueue.Count > 0); i++)
        {
            _arena.Server.AdvanceUptimeForTest(SvGameServer.CutsceneCooldownSeconds);
            _arena.Tick(1);
        }

        _arena.Server.AdvanceUptimeForTest(120);
        _arena.Hush();
    }

    /// <summary>Brings the training to one step: everything before it is done.</summary>
    private void TrainingAt(string step, string? without = null)
    {
        foreach (var chapter in TestContent.Shared.Stories[Tutorial].Chapters.Where(c => !c.Optional))
        {
            foreach (var before in chapter.Steps)
            {
                if (before.Id == step)
                {
                    _arena.Server.TickStoryPacksForTest(_ada);
                    Assert.False(StepDone(step));
                    return;
                }

                if (before.Id != without)
                {
                    _ada.State.Milestones.Add(StoryPackKeys.StepDone(Tutorial, before.Id));
                }
            }

            _ada.State.Milestones.Add(StoryPackKeys.ChapterDone(Tutorial, chapter.Id));
        }

        Assert.Fail($"the training has no step {step}");
    }

    /// <summary>Lets time go by; the ship stays where it is, and VEGA gets the last second of it.</summary>
    private void Wait(double seconds)
    {
        _arena.Server.AdvanceUptimeForTest(seconds - 1);
        _arena.Tick(1.1);
    }

    private void FlyLongOverAPad()
    {
        _arena.LiftOff(_ada);
        StayOver(APad());
        Wait(30);
        Wait(30);
        Wait(60);
    }

    private void StayOver((int X, int Z) at) => _arena.Ada.State.Position = new Vector3f(at.X + 0.5f, 170f, at.Z + 0.5f);

    private (int X, int Z) APad()
    {
        var pad = _arena.Server.LandingPadsOfForTest(_arena.Ada).First(p => !p.Wet && !p.Molten);
        return (pad.CenterX, pad.CenterZ);
    }

    private (int X, int Z) FarFromEveryPad(float least)
    {
        var pads = _arena.Server.LandingPadsOfForTest(_arena.Ada);
        int circumference = _arena.Server.World.Circumference;
        for (int x = 0; x < circumference; x += 100)
        {
            for (int z = -circumference / 6; z <= circumference / 6; z += 100)
            {
                var at = new Vector3f(x + 0.5f, 0f, z + 0.5f);
                if (pads.All(p => WorldConstants.WrapDistanceSquared(at, new Vector3f(p.CenterX, 0f, p.CenterZ), circumference) > (double)least * least * 1.2))
                {
                    return (x, z);
                }
            }
        }

        Assert.Fail("every place of this world has a pad in sight");
        return default;
    }
}
