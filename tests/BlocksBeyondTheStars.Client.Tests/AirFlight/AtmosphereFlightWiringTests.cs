// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4794: the frame of a flight over a planet, read from the Unity scripts as text: what a rule without Unity cannot
/// say.</summary>
public sealed class AtmosphereFlightWiringTests
{
    private static readonly string Flight = ClientTestPaths.ScriptPartsText("AtmosphereFlight");

    private static readonly string Hull = ClientTestPaths.ScriptPartsText("FlyingShipHull");

    private static readonly string Controller = ClientTestPaths.ScriptPartsText("PlayerController");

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

    /// <summary>In a pause the world's time is zero, so the ship stands still; no part of the flight may count on another clock.
    /// </summary>
    [Fact]
    public void TheFrame_RunsOnTheTimeOfTheWorld()
    {
        string run = Method("internal bool RunFrame()");
        InOrder(run, "Air.TakeStateText()", "if (!Game.Airborne)", "Enter();", "TakeServerPose();", "Fly(Game.WorldDeltaTime);", "return true;");
        Assert.DoesNotContain("deltaTime", Method("private void Fly("));
        Assert.DoesNotContain("deltaTime", Method("private void MoveShip("));
    }

    /// <summary>Land, map, compass and sky ask these fields, not the transform.</summary>
    [Fact]
    public void ThePlayer_GoesWithTheShip_EveryFrame()
    {
        string place = Method("private void PlacePlayer()");
        Assert.Contains("Game.PlayerPosition = at;", place);
        Assert.Contains("Game.PlayerYaw = _pose.Yaw;", place);
        Assert.Contains("Game.PlayerVerticalVelocity = 0f;", place);
        Assert.Contains("Player.RideShip();", place);
        InOrder(Method("private void Fly("), "MoveShip(dt, held);", "GoRoundTheWorld();", "PlacePlayer();", "Show(dt);", "SendPose();",
            "if (!frozen && !held)", "TickLanding(_input, dt);", "TickClimb(_input, dt);");
    }

    [Fact]
    public void BehindAMenu_TheShipGetsNoInput_AndIsStillHeardOf()
    {
        string fly = Method("private void Fly(");
        Assert.Contains("bool frozen = Player.ControlFrozenByUi || Game.AwaitingRespawnConfirm;", fly);
        Assert.Contains("_input = frozen || held ? default : ReadPilot();", fly);
        string send = Method("private void SendPose()");
        Assert.Contains("Game.WorldPaused", send);
        Assert.DoesNotContain("ControlFrozenByUi", send);
        Assert.Contains("AtmosphereFlightRules.HoverPoseHz : AtmosphereFlightRules.PoseHz", send);
    }

    /// <summary>A lift-off and a landing fly as near to the ground as they like; the model would keep its distance.</summary>
    [Fact]
    public void AForeignPath_ComesBeforeTheModel_AndTheModelFollows()
        => InOrder(Method("private void MoveShip("), "DriveLiftOff(_input, dt, out var pose) || DriveLanding(_input, _ground, dt, out pose)",
            "_pose = pose;", "_model.Reset(pose);", "return;", "_model.Step(");

    /// <summary>Everything in the scene goes back by the same laps in the same frame; the chunks ask the player for the nearest
    /// copy, so he comes first.</summary>
    [Fact]
    public void AfterAWholeLap_TheSceneMovesAsOne()
        => InOrder(Method("private void GoRoundTheWorld()"), "LapShift.Wanted(", "_pose = new AirPose(", "_model.ShiftBy(", "_hull?.ShiftBy(",
            "_cameraAt += delta;", "PlacePlayer();", "Game.RepositionChunks();", "FarLand?.ShiftScene(delta);", "FlyingShips?.ShiftBy(delta);",
            "LandingRing?.ShiftBy(delta);", "FxKit.ClearWorldParticles();");

    [Fact]
    public void AfterTheFlight_TheFrameIsKept_UntilTheRuleLetsGo()
    {
        InOrder(Method("private bool HoldAfterTheFlight()"), "FlightReleaseRule.Decide(Game.SpaceViewActive, Player.AwaitsGround, Game.InSpace, _held)",
            "if (next == FlightRelease.Keep)", "PlacePlayer();", "return true;", "Leave(next == FlightRelease.ToSpace);", "return false;");
        InOrder(Method("private void Leave("), "Player.LeaveShip(toSpace);", "GiveCameraBackAt(", "DropShip();", "return;", "_hull?.SetDrawn(true);",
            "_lingerUntil = Time.time + FlightReleaseRule.LongestHold;");
        Assert.Contains("Game.Views.Transitions is { Busy: true }", Method("private void LateUpdate()"));
    }

    /// <summary>The landing light shines while there is a ship to shine from; the hull that waits for the landing film is none.</summary>
    [Fact]
    public void WithTheFlight_TheShipOfTheOthersEnds()
    {
        Assert.Contains("ShipTransform => _active && Game.Airborne ? _hull?.Transform : null;", Flight);
        Assert.Contains("HeightOverGround => _active ? _pose.Y - _ground.Here : 0f;", Flight);
    }

    /// <summary>What boarding switches off, leaving switches on again; in space the camera belongs to the space view.</summary>
    [Fact]
    public void TheBody_IsPutAwayAndGivenBack()
    {
        string ride = LandingPadChooserWiringTests.Method(Controller, "internal void RideShip()");
        Assert.Contains("_controller.enabled = false;", ride);
        Assert.Contains("Avatar.SetVisible(false);", ride);
        Assert.Contains("_viewmodel?.SetVisible(false);", ride);
        InOrder(LandingPadChooserWiringTests.Method(Controller, "internal void LeaveShip("), "_controller.enabled = true;", "if (intoSpace)",
            "return;", "Camera.fieldOfView = _baseFov;", "ApplyCameraMode();");
        foreach (string step in new[] { "UpdateJetpack(false);", "UpdateGlide(false);", "EndClimb();", "StandUp();", "EndCarry(tellServer: true);", "ClearAimReadouts();" })
        {
            Assert.Contains(step, LandingPadChooserWiringTests.Method(Controller, "internal void BoardShip()"));
        }
    }

    /// <summary>Shake and kicks are used up by whoever reads them: exactly one reader a frame.</summary>
    [Fact]
    public void TheCamera_TakesItsShakeOnce_InBothViews()
    {
        string place = Method("private void PlaceCamera(");
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(Flight, @"FxCamera\.Sample\(", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(2)));
        InOrder(place, "if (_firstPerson)", "else", "FxCamera.Sample(Time.deltaTime, out var shake, out float punch);", "look * Quaternion.Euler(shake)",
            "Camera.fieldOfView = _fov + punch;");
        Assert.Contains("if (Game == null || (!Game.SpaceViewActive && !Game.Airborne))", Controller);
        Assert.Contains("!Game.CinematicCameraActive && !GameBootstrap.CutsceneActive", Method("private void Show("));
    }

    [Fact]
    public void WithCameraMovementOff_NothingGrowsAndNothingTrails()
    {
        InOrder(Method("private float FieldOfView("), "if (!FxKit.CameraMotion", "return Player.BaseFov;", "SpeedFov * speedShare");
        Assert.Contains("if (_cameraKnown && FxKit.CameraMotion)", Method("private Vector3 Behind("));
        Assert.Contains("_model.Calm = !FxKit.CameraMotion;", Flight);
    }

    /// <summary>The landing film begins where this camera stands: less than forty blocks away, its trailing included.</summary>
    [Fact]
    public void TheCamera_StaysNearTheShip()
    {
        Assert.Contains("private const float FarthestCamera = 36f;", Flight);
        Assert.Contains("FarthestCamera - CameraLag)", Flight);
    }

    /// <summary>A swing moves the blocks alone: the root is the pose, and the eyes of an open cockpit stay.</summary>
    [Fact]
    public void ASwing_LeavesThePoseAlone()
    {
        Assert.Contains("public void Sway(Vector3 lift, Quaternion turn) => _hull?.Sway(lift, turn);", Flight);
        string place = LandingPadChooserWiringTests.Method(Hull, "internal void Place(");
        InOrder(place, "_root.transform.SetPositionAndRotation(at, turn);", "_lean.localPosition =", "_lean.localRotation = _sway;");
        Assert.DoesNotContain("_sway", LandingPadChooserWiringTests.Method(Hull, "internal Vector3 Eye("));
        Assert.DoesNotContain("_lift", LandingPadChooserWiringTests.Method(Hull, "internal Vector3 Eye("));
        Assert.Contains("_hull.Sway(Vector3.zero, Quaternion.identity);", Method("private void Enter()"));
    }
}
