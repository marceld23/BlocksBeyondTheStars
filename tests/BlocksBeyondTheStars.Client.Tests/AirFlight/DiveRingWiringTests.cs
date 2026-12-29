// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: when the ring offers a dive, what a full ring does, and how the pilot gets out again. The Unity scripts are
/// read as text.</summary>
public sealed class DiveRingWiringTests
{
    private static readonly string Ring = ClientTestPaths.ScriptPartsText("DiveRing");

    /// <summary>Decorative bodies stop a ship too, but nobody dives into them.</summary>
    [Fact]
    public void OnlyBodiesToLandOn_AreOffered()
    {
        Assert.Contains("foreach (var body in view.Landables)", Ring);
        Assert.DoesNotContain("_keepOut", Ring);
        Assert.Contains("AtmosphereFlightRules.CanDiveInto(", Ring);
        Assert.Contains("!Game.CanFlyOverPlanets", Ring); // an older server
    }

    [Fact]
    public void TheAutopilot_AndTheLandingLesson_NeverDive()
    {
        string note = LandingPadChooserWiringTests.Method(Ring, "public void Note(");
        Assert.Contains("!view.OnAutopilot", note);
        Assert.Contains("Offered(view, ship, out var body)", note);
        Assert.Contains("&& !LessonIsLanding();", Ring);
        Assert.Contains("\"b6.7\" or \"b6.7a\"", Ring);
        Assert.Contains("internal bool OnAutopilot => _autopilot;", ClientTestPaths.ScriptPartsText("SpaceView"));
    }

    /// <summary>The lesson's steps are the ones the game data teaches landing with.</summary>
    [Fact]
    public void TheLandingLesson_ExistsInTheData()
    {
        string stories = string.Join("\n", Directory.GetFiles(Path.Combine(ClientTestPaths.DataDir(), "stories"), "*.json", SearchOption.AllDirectories).Select(File.ReadAllText));
        Assert.Contains("\"b6.7\"", stories);
        Assert.Contains("\"b6.7a\"", stories);
    }

    /// <summary>The server's word about the dive must find the state ready, and the glow comes last: it reads the state.</summary>
    [Fact]
    public void AFullRing_TellsTheMeasure_TheState_TheServer_TheGlow()
    {
        string dive = LandingPadChooserWiringTests.Method(Ring, "private bool Dive(");
        int at = -1;
        foreach (string step in new[] { "Measure.SetFlying(true,", "Air.BeginEntry(id);", "SendEnterAtmosphere(id, x, z, heading);", "Entry.BeginDive(new DiveStart(" })
        {
            int next = dive.IndexOf(step, StringComparison.Ordinal);
            Assert.True(next > at, step);
            at = next;
        }
    }

    /// <summary>The ring is not hidden: it is there while the ship pushes against the body, empty at first.</summary>
    [Fact]
    public void TheRing_IsThere_AsSoonAsTheShipPushes()
    {
        string note = LandingPadChooserWiringTests.Method(Ring, "public void Note(");
        Assert.Contains("_pushes = counts;", note);
        Assert.Contains("if ((_pushes || _ring.Fill > 0f) && !_asked", Ring);
        Assert.Contains("new PressRing()", Ring); // the push that brought the ship here counts too, a second later
    }

    /// <summary>The pad list offers the same way down by the same rules, and takes the autopilot's hand off first.</summary>
    [Fact]
    public void ThePadList_LeadsDownToo()
    {
        Assert.Contains("return OffersBody(view, bodyId, out _) ? () => FlyDown(view, bodyId) : null;", Ring);
        Assert.Contains("Offered(view, view._ship.transform.localPosition, out body)", Ring);
        string fly = LandingPadChooserWiringTests.Method(Ring, "private void FlyDown(");
        Assert.True(fly.IndexOf("view.SetAutopilot(false);", StringComparison.Ordinal) < fly.IndexOf("Dive(view, body,", StringComparison.Ordinal));
        Assert.Contains("\"ui.air.no_answer\"", fly);
    }

    /// <summary>Nobody dives into a body without air: the ring says it differently there.</summary>
    [Fact]
    public void DivingIn_IsSaidOnlyWhereThereIsAir()
    {
        int air = Ring.IndexOf("AirRumble.ThicknessOf(Game, _knownId) > 0f", StringComparison.Ordinal);
        int dive = Ring.IndexOf("\"ui.air.dive_ring\"", StringComparison.Ordinal), down = Ring.IndexOf("\"ui.air.down_ring\"", StringComparison.Ordinal);
        Assert.True(air >= 0 && air < dive && dive < down);
    }

    [Fact]
    public void PullingBack_CallsItOff_OnlyWhileThatIsPossible()
    {
        string pull = LandingPadChooserWiringTests.Method(Ring, "private void WatchPull()");
        Assert.Contains("CanTurnBack: true", pull);
        Assert.Contains("InputMap.MoveYRaw() < -0.5f", pull);
        Assert.Contains("FlightInputAllowed", pull); // typing in the chat is no pull
        Assert.True(pull.IndexOf("SendCancelEntry();", StringComparison.Ordinal) < pull.IndexOf("Entry.TurnBack();", StringComparison.Ordinal));
        Assert.Contains("\"ui.air.dive_back\"", ClientTestPaths.ScriptPartsText("SpaceView"));
    }

    [Fact]
    public void ANo_OfTheServer_IsShown_AndTheMeasureIsOnTheGroundAgain()
    {
        string answer = LandingPadChooserWiringTests.Method(Ring, "private void WatchAnswer()");
        Assert.Contains("EntryPhases.Cancelled or EntryPhases.Refused", answer);
        Assert.Contains("Game.ServerTokenText(Game.Air.EntryReason)", answer);
        Assert.True(answer.IndexOf("Air.Airborne", StringComparison.Ordinal) < answer.IndexOf("SetFlying(false,", StringComparison.Ordinal));
        Assert.Contains("TurnBack();", answer);
    }

    /// <summary>Nothing about the ring moves by itself, so "fewer flashes" has nothing to switch off.</summary>
    [Fact]
    public void TheRing_OnlyFills()
    {
        string widget = ClientTestPaths.ScriptPartsText("RingWidget");
        Assert.DoesNotContain("Time.", widget);
        Assert.DoesNotContain("Mathf.Sin", widget);
        Assert.DoesNotContain("raycastTarget = true", widget);
    }
}
