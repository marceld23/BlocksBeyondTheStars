// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: what the Unity side makes of the ways between space, air and ground. The scripts and the shader are read as
/// text; the rules themselves are <see cref="AirRouteRunTests"/> and <see cref="EntryReadinessTests"/>.</summary>
public sealed class AtmosphereEntryWiringTests
{
    private static readonly string Entry = Script("AtmosphereEntry.cs");
    private static readonly string Bank = Script("EntryCloudBank.cs");
    private static readonly string InSpace = Script("SpaceView.Entry.cs");
    private static readonly string Shader = File.ReadAllText(Path.Combine(Assets, "Shaders", "EntryCloud.shader"));

    private static string Assets => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars");

    private static string Script(string file) => File.ReadAllText(Path.Combine(Assets, "Scripts", file));

    private static string Method(string source, string signature) => LandingPadChooserWiringTests.Method(source, signature);

    private static void InOrder(string text, params string[] parts)
    {
        int at = -1;
        foreach (string part in parts)
        {
            int next = text.IndexOf(part, at + 1, StringComparison.Ordinal);
            Assert.True(next > at, part);
            at = next;
        }
    }

    /// <summary>The loading screen and the descent ask whether the server has moved the player, never how far the clouds are.</summary>
    [Fact]
    public void OnlyTheServersWord_TakesTheLoadingScreenAway()
    {
        Assert.Contains("public bool OwnsWorldChange => Game.Air.EntryPhase == EntryPhases.Switching || Game.Air.Airborne;", Entry);
        Assert.Contains("public bool OwnsSpaceExit => OwnsWorldChange;", Entry);
    }

    /// <summary>The space view closes in a frame in which the player flies over the planet already.</summary>
    [Fact]
    public void TheSpaceView_ClosesOnlyIntoAFlight()
    {
        Assert.Contains("public bool HoldsSpaceExit => Game.Air.AwaitsFlight;", Entry);
        InOrder(Method(Script("SpaceView.cs"), "private void Update()"), "if (!Game.InSpace && !Game.AwaitingRespawnConfirm)", "HoldsSpaceExit: true", "return;",
            "OwnsSpaceExit: true", "Exit();");
    }

    /// <summary>The land is ready as far as the sight says. That is measured early in a frame, so the frame in which the space view
    /// closes does not count: its sight is still the one from space.</summary>
    [Fact]
    public void TheClouds_AskTheSight_FromTheSecondFrameOn()
    {
        Assert.Contains("public float FinishedRadius => Game.FarSightNow;", Entry);
        InOrder(Method(Entry, "private void StepReadiness("), "WorldOpen = Game.Airborne && _over,", "ReadyRadius = FinishedRadius,");
        Assert.DoesNotContain(".ReadyRadius(", Entry);
        InOrder(Method(Entry, "private void Update()"), "StepReadiness(dt);", "_over = Game.Airborne;");
    }

    /// <summary>The player and the space view have to take the server's word first, and the loading screen asks last.</summary>
    [Fact]
    public void TheEntry_RunsBetweenTheViewsAndTheLoadingScreen()
    {
        int entry = Order("AtmosphereEntry.cs");
        Assert.InRange(entry, 1, Order("WorldLoadingOverlay.cs") - 1);
        Assert.True(entry < Order("TransitionDirector.cs"));
        Assert.DoesNotContain("[DefaultExecutionOrder", Script("SpaceView.cs"));
        Assert.DoesNotContain("[DefaultExecutionOrder", Script("PlayerController.cs"));
    }

    private static int Order(string file)
    {
        var order = Regex.Match(Script(file), @"\[DefaultExecutionOrder\((?<order>\d+)\)\]", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2));
        Assert.True(order.Success, file);
        return int.Parse(order.Groups["order"].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public void AFrame_HearsTheServerFirst_AndShowsLast()
        => InOrder(Method(Entry, "private void Update()"), "Listen();", "FollowServer();", "TakeOverFlight();", "StepReadiness(dt);", "StepRoute(dt);", "NotifyWorldReady();",
            "ShowGlow(dt);", "HideBody();", "ShowBank(dt);", "ShowWait();");

    /// <summary>A paused world holds the way, a frozen browser is no long wait, and without a connection the clouds still open.</summary>
    [Fact]
    public void TheClocks_AreTheWorlds()
    {
        Assert.Contains("Mathf.Min(Game.CanFlyOverPlanets ? Game.WorldDeltaTime : Time.deltaTime, LongestStep)", Entry);
        Assert.Single(Regex.Matches(Entry, @"Time\.", RegexOptions.None, TimeSpan.FromSeconds(2)));
        Assert.Contains("Game.WorldDeltaTime * (FxKit.CameraMotion ? 1f : LessMotion)", Bank);
        InOrder(Method(InSpace, "private void EntryFly()"), "if (Game.WorldPaused)", "return;", "TurnByHand();", "FlightStep(");
        InOrder(Method(Entry, "private void FollowServer()"), "!Game.CanFlyOverPlanets", "_run.Abort();");
    }

    /// <summary>Every dive ends with the world called ready, also the one whose clouds never closed here.</summary>
    [Fact]
    public void InTheAir_TheWorldIsAlwaysCalledReady()
        => Assert.Contains("if (Game.Airborne && !Game.WorldReady && (Route != AirRoute.SpaceToAir || _ready.WorldReady))", Entry);

    [Fact]
    public void ThePlayersOwnStart_IsNoArrival()
        => Assert.Contains("air.Airborne && !_flew && air.Source != AirborneSources.LiftOff && Route != AirRoute.PadToAir", Entry);

    /// <summary>It is called at every ordinary change of world, and must not open the clouds of a dive that has arrived.</summary>
    [Fact]
    public void TurningBack_LeavesAnArrivedDiveAlone()
        => InOrder(Method(Entry, "public void TurnBack()"), "Route != AirRoute.SpaceToAir || !Game.Air.Airborne", "_run.Abort();");

    [Fact]
    public void TheServer_IsAskedOnlyWhenTheWaySaysSo()
    {
        InOrder(Method(Entry, "private void StepRoute("), "if (_run.TakeAsk())", "SendEntryCoverClosed();", "SendClimbToOrbit(_orbit);");
        InOrder(Method(Entry, "private void StepReadiness("), "_ready.GiveUp && !Game.Air.Airborne", "SendCancelEntry();", "\"vega.hint.air_back\"", "Game.Air.GiveUpEntry();", "_run.Abort();");
        Assert.Equal(3, Regex.Matches(Entry, @"Network\?\.Send", RegexOptions.None, TimeSpan.FromSeconds(2)).Count);
    }

    /// <summary>The film takes the camera, so the body has to stand in its ship first.</summary>
    [Fact]
    public void TheLandingFilm_WaitsForTheBody()
    {
        Assert.Contains("SetDown = _setDown && !Game.RespawnTarget.HasValue", Entry);
        InOrder(Method(Entry, "private void StepRoute("), "_run.WantsFilm", "director.BeginAirTouchdown(_drop)", "_run.FilmBegan();");
        string touchdown = Script("TransitionDirector.Touchdown.cs");
        InOrder(Method(touchdown, "internal bool BeginAirTouchdown(float drop)"), "_stage != Stage.Idle || !BeginTouchdown(drop)", "return false;", "HoldScreen(true);", "return true;");
        Assert.Contains("_drop = drop > 0f ? drop : TransitionFlightPath.TouchdownDrop(_hullBox.size.y);", touchdown);
    }

    /// <summary>Another world is loading first: the ring says so, with the server's own text.</summary>
    [Fact]
    public void TheRingBehindTheClouds_SaysWhatItWaitsFor()
    {
        string wait = Method(Entry, "private void ShowWait()");
        InOrder(wait, "OwnsFlight && Stage == AirStage.Waiting", "_ring.Hide();", "RingWidget.Create(Space._ui.transform)", "_ring.Show(air.LoadShare,",
            "Game.ServerTokenText(air.EntryReason)", "\"ui.air.dive_wait\"");
    }

    /// <summary>No sparks and no flashing light: the glow only grows and goes, and with "fewer flashes" it stands still.</summary>
    [Fact]
    public void TheGlow_IsCalm()
    {
        foreach (string source in new[] { Entry, InSpace, Bank })
        {
            Assert.DoesNotContain("PlasmaRibbons", source);
            Assert.DoesNotContain("FxKit.Flash", source);
            Assert.DoesNotContain("Random.value", source);
            Assert.DoesNotContain("AddTrauma", source); // a shake that lasts is not made of jolts: they fade faster than they add up
        }

        Assert.Contains("FxKit.ReduceFlashes ? CalmHeat :", Method(Entry, "private void ShowGlow("));
        string glow = Method(InSpace, "internal void EntryGlow(");
        Assert.Contains("_engineLight != 0 && FxKit.Rich", glow); // the light is Medium's and High's
        Assert.True(glow.IndexOf("_phase != Phase.Cruise", StringComparison.Ordinal) < glow.IndexOf("_descentHeat = heat;", StringComparison.Ordinal));
    }

    /// <summary>How long it glows is asked in one place and handed over with the dive; the heat is full half-way.</summary>
    [Fact]
    public void TheGlowsLength_ComesWithTheDive()
    {
        Assert.Contains("Begin(AirRoute.SpaceToAir, GlowSecondsFor(start.BodyId))", Method(Entry, "public void BeginDive("));
        Assert.Contains("Heat / (0.5f * _run.GlowSeconds) * dt", Method(Entry, "private void ShowGlow("));
        Assert.Contains("public float StageTime => _run.StageTime;", Entry);
    }

    [Fact]
    public void TheHiddenBody_ComesBack()
        => InOrder(Method(Entry, "private void HideBody()"), "OwnsFlight && _run.Density >= BodyGone", "Space.EntryHideBody(_hiddenBody, false);",
            "Space.EntryHideBody(hide, true);", "_hiddenBody = hide;");

    [Theory]
    [InlineData("lightDevice ? 12")] // the browser, whatever its level
    [InlineData("QualityPreset.High => 40,")]
    [InlineData("QualityPreset.Medium => 24,")]
    [InlineData("QualityPreset.Low => 16,")]
    [InlineData("_ => 8,")]
    public void EveryLevel_HasItsNumberOfCards(string line) => Assert.Contains(line, Bank);

    /// <summary>One small program for the browser: no variants, no depth picture.</summary>
    [Fact]
    public void TheShader_IsOneSmallProgram()
    {
        Assert.DoesNotContain("multi_compile", Shader);
        Assert.DoesNotContain("shader_feature", Shader);
        Assert.DoesNotContain("SampleSceneDepth", Shader);
        Assert.DoesNotContain("AtmosphereCommon", Shader);
        Assert.Contains("ZWrite Off", Shader);
        Assert.Contains("ZTest LEqual", Shader); // the ship stands before the clouds behind it
    }

    /// <summary>WebGPU keeps no value of a material, so everything that changes is a global written every frame.</summary>
    [Fact]
    public void WhatChanges_IsAGlobal()
    {
        string show = Method(Bank, "public void Show(");
        foreach (string id in new[] { "Cloud", "Drift", "Bright", "Shade", "Ship" })
        {
            Assert.Contains($"SetGlobalVector({id}Id,", show);
            Assert.Contains($"_Sc_Entry{id}", Shader);
        }

        Assert.DoesNotContain("_mat.Set", Bank);
        Assert.DoesNotContain("EnableKeyword", Bank);
    }

    /// <summary>The clouds close behind the ship that is there, at the distance the camera really has from it.</summary>
    [Fact]
    public void TheClouds_CloseRoundTheRealShip()
    {
        string close = Method(Entry, "private void CloseRoundShip(");
        InOrder(close, "Camera.transform.position", "Space.EntryShip(out var middle, out float size)", "EntryBankShape.Reach(to.magnitude, size)", "SystemBodyLayout.KeepOutMargin",
            "EntryBankShape.NoGround", "flight.ShipTransform", "flight.HullHeight * 0.5f", "EntryBankShape.Reach(to.magnitude, flight.HullRadius)",
            "EntryBankShape.Depth(eye.y - ship.position.y, flight.HeightOverGround)");
        Assert.Contains("CloseRoundShip(dt);", Method(Entry, "private void ShowBank("));
        Assert.Contains("_Sc_EntryDrift.w / max(-dir.y, 0.01)", Shader);
    }

    /// <summary>A card between the eye and the ship is a wisp, never a wall; the ship is veiled a little while the bank is closed.</summary>
    [Fact]
    public void BeforeTheShip_TheCardsAreThin()
        => Assert.Contains("* ShownBeforeShip(i.dir);", Shader);

    /// <summary>Which of the two asks first in the frame of the change is not laid down, and the ship must not be gone for a frame.</summary>
    [Fact]
    public void TheShipOverThePlanet_IsThereInTheFrameTheSpaceViewCloses()
        => InOrder(Method(Entry, "private void TakeOverFlight()"), "Game.Airborne && Game.Views.AirFlight is { ShipTransform: null } flight", "flight.RunFrame();");

    /// <summary>The drift moves the cards through a box: both sides must mean the same one.</summary>
    [Fact]
    public void TheBox_IsTheSameInBoth()
    {
        Assert.Contains("Box = new Vector3(90f, 60f, 90f)", Bank);
        Assert.Contains("Box = float3(90.0, 60.0, 90.0)", Shader);
    }

    [Fact]
    public void TheShader_IsReadyBeforeTheFirstDive() => Assert.Contains("\"BlocksBeyondTheStars/EntryCloud\"", Script("ShaderPrewarm.cs"));

    /// <summary>In the air the body goes to the flight's pose, and the land is built round it from the first frame.</summary>
    [Fact]
    public void ArrivingInTheAir_TakesTheFlightsPlace()
    {
        InOrder(Method(Script("PlayerController.Air.cs"), "private bool TakeAirArrival()"), "SpawnSettleGate.AirArrival(Game.Air.Airborne, _spawned, _settling)",
            "SnapTo(Game.ScenePos(Game.Air.X, Game.Air.Y, Game.Air.Z));", "Game.PlayerPosition = transform.position;", "_spawned = true;", "_settling = false;", "return step.LeaveSnaps;");
    }

    [Fact]
    public void AListThatWaits_HearsOfTheLoad_AndStopsHearingWhenItCloses()
    {
        string chooser = ClientTestPaths.ScriptPartsText("LandingPadChooser");
        InOrder(Method(chooser, "public void Open("), "Close();", "WorldLoadProgressReceived += OnWorldLoad;", "SendRequestLandingPads(");
        InOrder(Method(chooser, "private void OnWorldLoad("), "PadListWait.StartsAnew(m.BodyId, m.Failed, _choosePadBody)", "_padRequestAt = Time.time;");
        Assert.Contains("WorldLoadProgressReceived -= OnWorldLoad;", Method(chooser, "private void Close()"));
    }
}
