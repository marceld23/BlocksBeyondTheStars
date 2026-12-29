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
        Assert.Contains("!LessonIsLanding()", note);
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
        string dive = LandingPadChooserWiringTests.Method(Ring, "private void Dive(");
        int at = -1;
        foreach (string step in new[] { "Measure.SetFlying(true,", "Air.BeginEntry(id);", "SendEnterAtmosphere(id, x, z, heading);", "Entry.BeginDive(new DiveStart(" })
        {
            int next = dive.IndexOf(step, StringComparison.Ordinal);
            Assert.True(next > at, step);
            at = next;
        }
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
