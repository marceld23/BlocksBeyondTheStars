// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4795, #4797: the landing in the Unity scripts, read as text: what the rules without Unity cannot say.</summary>
public sealed class LandingWiringTests
{
    private static readonly string Flight = ClientTestPaths.ScriptPartsText("AtmosphereFlight");
    private static readonly string Entry = ClientTestPaths.ScriptPartsText("AtmosphereEntry");
    private static readonly string Ring = ClientTestPaths.ScriptPartsText("LandingRingView");
    private static readonly string Marks = ClientTestPaths.ScriptPartsText("PadMarksUi");
    private static readonly string Key = ClientTestPaths.ScriptPartsText("LandingCancelKey");

    private static string Method(string signature) => LandingPadChooserWiringTests.Method(Flight, signature);

    private static void InOrder(string text, params string[] steps)
    {
        int at = -1;
        foreach (string step in steps)
        {
            int next = text.IndexOf(step, at + 1, StringComparison.Ordinal);
            Assert.True(next > at, step);
            at = next;
        }
    }

    [Fact]
    public void AnAnswer_IsTakenEveryFrame_BeforeAnythingElse()
        => InOrder(Method("private bool DriveLanding("), "Game.Air.TakeGuide()", "Game.Air.TakeReservation()", "if (!Landing)", "_landing.OnGuide(guide)",
            "_landing.OnReservation(reservation)", "_landing.HearPause(Game.WorldPaused);", "_landing.Tick(dt, _approach.Step == ApproachStep.Travel)", "SteeredAway(input, dt)", "FlyThere(dt);");

    /// <summary>The server's yes may be read in the next frame, and the film must know of it by then.</summary>
    [Fact]
    public void TheFilm_IsAnnouncedBeforeTheServerIsAsked()
        => InOrder(Method("private void FlyThere("), "ApproachStep.Hang", "!Game.WorldPaused", "SendFlightPose(_approach.Pose)", "ClaimAirTouchdown(_approach.Drop)",
            "_landing.AskTouchDown();");

    /// <summary>Every end that leaves the ship in the air takes the announcement back, or the parked legs stay hidden.</summary>
    [Fact]
    public void AnEndInTheAir_TakesTheFilmBack()
    {
        Assert.Contains("EndFilmRoute();", Method("private void FlyOn("));
        Assert.Contains("EndFilmRoute();", Method("private void BeginApproach()"));
        Assert.Contains("entry.TurnBack();", Method("private void EndFilmRoute()"));
        Assert.DoesNotContain("EndFilmRoute", Method("private void ForgetLanding()")); // there the film goes on
    }

    [Fact]
    public void ThePadList_TicksEveryFrame_AndTheShipGetsNoInputMeanwhile()
    {
        InOrder(Method("private void Fly("), "Game.AwaitingRespawnConfirm;", "frozen |= TickPads();", "_input = frozen || held ? default : ReadPilot();");
        InOrder(Method("private bool TickPads()"), "SendRequestLandingPads(", "_pads.Update(", "list.Tick();", "return open;");
        Assert.Contains("?.Name ?? string.Empty, hud.Root, LandOnPicked)", Method("private void OpenPadList()"));
    }

    /// <summary>A server in a pause drops what it hears, so nothing about a landing is said to it then.</summary>
    [Fact]
    public void APickFromTheList_WaitsForTheWorldToRun()
    {
        Assert.DoesNotContain("Ask(", Method("public void LandOnPicked("));
        InOrder(Method("private void TickLanding("), "if (Game.WorldPaused", "return;", "Ask(pad, 0f, 0f);", "InputAction.Interact", "ShowLandingLine();");
    }

    [Fact]
    public void TheLineAndTheKey_AskTheSameRule()
    {
        Assert.Contains("if (Wanted() is { } mark)", Method("private void LandAsWanted()"));
        Assert.Contains("else if (Wanted() is { } mark)", Method("private void ShowLandingLine()"));
        Assert.Contains("HudUi.ExpandKeyTokens(loc, loc.Get(key))", Method("private void Say("));
    }

    [Fact]
    public void EscAndB_AreSpentOnTheLanding()
    {
        Assert.Contains("[DefaultExecutionOrder(-42)]", Key);
        InOrder(Key, "CanCancelLanding", "MenuInputHandledThisFrame", "InputMap.Down(InputAction.UiCancel)", "MarkMenuInputHandled();", "InputMap.TakeDescendPress();",
            "CancelLanding();");
    }

    /// <summary>However slow the machine is: a ship is in the picture until the film has its own, and never two of them.</summary>
    [Fact]
    public void TheShipInTheAir_WaitsForTheParkedOne()
    {
        InOrder(Method("private bool HoldAfterTheFlight(float dt)"), "FlightRelease.ToGround && AwaitsParkedShip()", "Player.RideShip();",
            "Game.PlayerPosition = Player.transform.position;", "return true;", "Leave(");
        Assert.Contains("AirTouchdownReady: false", Flight);
        InOrder(LandingPadChooserWiringTests.Method(Entry, "private void StepRoute("), "LetGoOfFlight();", "_run.Tick(", "HoldsCamera: true", "BeginAirTouchdown(");
        Assert.Contains("if (!_lingers)", Method("private void LateUpdate()"));
    }

    /// <summary>The entry looks a second time in the same frame; time counted twice would hold the picture for half as long.</summary>
    [Fact]
    public void TheHold_CountsEveryFrameOnce()
    {
        Assert.DoesNotContain("WorldDeltaTime", Method("private bool HoldAfterTheFlight(float dt)"));
        Assert.Contains("return HoldAfterTheFlight(Game.WorldDeltaTime);", Method("internal bool RunFrame()"));
        Assert.Contains("void LetGoIfReady() => HoldAfterTheFlight(0f);", Flight);
        string letGo = LandingPadChooserWiringTests.Method(Entry, "private void LetGoOfFlight()");
        Assert.Contains("flight.LetGoIfReady();", letGo);
        Assert.DoesNotContain("RunFrame", letGo);
    }

    /// <summary>A ship that hangs over a lost place while the server looks for another one says so.</summary>
    [Fact]
    public void TheWait_IsNamed_InBothPhases()
        => InOrder(Method("private void ShowRunningLanding()"), "LandingPhase.Flying", "else if (_landing.Waited >= LandingRun.SearchingAfter)", "ui.air.searching");

    [Fact]
    public void ThePlace_IsReachedOnTheCanonicalMap()
        => InOrder(Method("private void GoRoundTheWorld()"), "_approach.WantsHome(out dx, out dz)", "_model.ShiftBy(dx, dz);", "_approach.ShiftBy(dx, dz);");

    [Fact]
    public void TheRing_HasNoClockButItsLook_AndKnowsEveryLevel()
    {
        Assert.DoesNotContain("Mathf.Sin(Time", Ring);
        Assert.DoesNotContain("PingPong", Ring);
        Assert.Single(Regex.Matches(Ring, @"Shader|FxKit\.Cached\(", RegexOptions.None, TimeSpan.FromSeconds(2)));
        Assert.Contains("HighDetails.DesktopClass", Ring);
        Assert.Contains("QualityPreset.Potato", Ring);
        Assert.Contains("GameBootstrap.HudHidden", Ring);
        InOrder(LandingPadChooserWiringTests.Method(Ring, "private void OnDestroy()"), "Destroy(_mesh);", "Destroy(_root);");
    }

    [Fact]
    public void TheMarks_HangOnTheFlightDisplay_AndGoBehindMenus()
    {
        Assert.Contains("Build(Game.Views.FlightHud.Root);", Marks);
        Assert.Contains("UiKit.AddSubCanvas(go);", Marks);
        Assert.Contains("!Game.MenuOpen", Marks);
        Assert.Contains("!GameBootstrap.HudHidden", Marks);
        Assert.Contains("Destroy(_root.gameObject);", Marks);
        Assert.Contains("FarSightView.Bent(", Marks);
    }
}
