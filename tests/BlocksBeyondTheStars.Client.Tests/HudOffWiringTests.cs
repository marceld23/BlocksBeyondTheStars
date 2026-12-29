// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4719: a player switched the HUD off for a clean view, and VEGA's task box stayed. She draws on a canvas of her own, and so do the
/// planet card, the chat lane and others that nobody had tied to the key. Pinned: each of them asks for the hidden HUD, and what a
/// player opened or has to answer stays. A new display outside the HUD's own canvas belongs in this list.
/// </summary>
public sealed class HudOffWiringTests
{
    private static string Read(string script)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", script)).Replace("\r\n", "\n");

    [Theory]
    [InlineData("PlanetOverviewCard.cs", "bool hide = _game == null || !_game.SpaceViewActive || _game.MenuOpen || GameBootstrap.HudHidden;")]
    [InlineData("PlayerInteractions.cs", "if (!dock && !trade && !tradeAsk && !Game.MenuOpen && !GameBootstrap.HudHidden)")]
    [InlineData("ChatUi.cs", "|| GameBootstrap.CutsceneActive || GameBootstrap.PlayerHudOff) && !WindowOpen;")]
    [InlineData("FinaleView.cs", "_overlay.Sync(WantsOverlay() && !GameBootstrap.HudHidden);")]
    [InlineData("MiningFx.cs", "_outline.SetActive(!GameBootstrap.HudHidden);")]
    [InlineData("PlayerController.Placement.cs", "if (GameBootstrap.HudHidden)\n            {\n                _placementGhost?.Hide();")]
    [InlineData("PlayerController.BasePad.cs", "if (GameBootstrap.HudHidden || !HoldsBasePad(held)")]
    [InlineData("SpaceView.Eva.cs", "if (_evaHasAim && !Game.MenuOpen && !GameBootstrap.HudHidden)")]
    [InlineData("SpaceView.Eva.cs", "|| t == null || GameBootstrap.HudHidden)")]
    [InlineData("CrystalNetView.cs", "UpdateHighlight(nets, visible && !GameBootstrap.HudHidden);")]
    [InlineData("HullBreachView.cs", "&& !Game.SpaceViewActive && !GameBootstrap.HudHidden")]
    [InlineData("VehicleWorkshopFrameView.cs", "if (GameBootstrap.HudHidden || Game.VehicleWorkshopCell is not")]
    [InlineData("CreatureView.Sleep.cs", "if (!c.Asleep || GameBootstrap.PlayerHudOff)")]
    [InlineData("NpcView.cs", "if (n.Pose != 2 || GameBootstrap.PlayerHudOff)")]
    [InlineData("HudUi.cs", "GameBootstrap.HudHidden")]
    [InlineData("SpaceRadar.cs", "GameBootstrap.HudHidden")]
    [InlineData("FlightHud.cs", "bool show = Game != null && Game.Airborne && !Game.MenuOpen && !GameBootstrap.HudHidden && Game.Localizer != null;")]
    [InlineData("ScreenLabelLayer.cs", "GameBootstrap.HudHidden")]
    public void ADisplayOutsideTheHudsOwnCanvas_GoesWithTheHud(string script, string rule) => Assert.Contains(rule, Read(script));

    /// <summary>VEGA goes with chip, speech and voice and her lines wait; her own prologue is a scene of hers and stays.</summary>
    [Fact]
    public void Vega_WaitsWithTheHud_ButNotInHerOwnPrologue()
    {
        string panel = Read("VegaPanel.cs");
        int hide = panel.IndexOf("bool hideAll = ", StringComparison.Ordinal);
        int yields = panel.IndexOf("if (yieldToScene)", StringComparison.Ordinal);
        int clause = panel.IndexOf("|| (GameBootstrap.PlayerHudOff && !_prologueStarted)", StringComparison.Ordinal);
        Assert.True(hide > 0 && clause > hide && yields > clause, "the clause belongs to hideAll, before the panel gives way");
        Assert.DoesNotContain("GameBootstrap.HudHidden", panel);
        Assert.Contains("LineShowing => _speechText != null && _current.Length > 0 && !GameBootstrap.PlayerHudOff;", panel);
        Assert.Contains("GameBootstrap.PlayerHudOff", Read("MemoryFlashback.cs"));
    }

    /// <summary>The opposite case: the landing-pad chooser lies on the flight HUD's canvas and holds the ship. Hidden, it looked like a
    /// frozen game.</summary>
    [Fact]
    public void TheLandingPadChooser_ShowsWithoutTheHud()
        => Assert.Contains("bool hud = !GameBootstrap.HudHidden || (_confirmLand && !GameBootstrap.Cutscenes.HudHidden);", Read("SpaceView.Hud.cs"));

    /// <summary>What needs an answer does not ask for the HUD: the admin's frame has its own rule, the note names the key.</summary>
    [Fact]
    public void WhatNeedsAnAnswer_Stays()
    {
        Assert.Contains("if (PlayerHudOff && Localizer != null)", Read("GameBootstrap.Feel.cs"));
        Assert.DoesNotContain("HudHidden", Read("TouchControlsUi.cs"));
    }
}
