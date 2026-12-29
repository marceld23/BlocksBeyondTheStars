// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using System.Text.Json;
using BlocksBeyondTheStars.Client.FlightCockpit;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.FlightCockpit;

/// <summary>How the first-person flight views hang in the Unity client (#4676), read from its source.</summary>
public sealed class FlightCockpitWiringTests
{
    private static string View => ClientTestPaths.ScriptPartsText("FlightCockpitView");

    private static string Model => ClientTestPaths.ScriptPartsText("FlightCockpitModel");

    private static string Sight => ClientTestPaths.ScriptPartsText("GuardianSightView");

    [Fact]
    public void TheSpaceView_OnlyCreatesIt_AndLeavesTheMotionBlurOff()
    {
        string space = ClientTestPaths.ScriptPartsText("SpaceView");
        Assert.Contains("FlightCockpitView.Attach(this);", space);
        Assert.Contains("SetMotion(cruising && !FlightCockpitView.CockpitShown ?", space);
        Assert.DoesNotContain("FlightCockpitView _", space); // no state of it in the space view
        Assert.DoesNotContain("GuardianSightView", space);
    }

    [Fact]
    public void TheCockpitStaysUnderF10_ItsDisplaysAndTheGuardianDisplayGoWithTheHud()
    {
        Assert.Contains("CockpitShown = scene && !guardian;", View);
        Assert.Contains("if (guardian && !GameBootstrap.HudHidden && !_view._confirmLand)", View);
        Assert.Contains("bool lit = !GameBootstrap.HudHidden;", Model);
        Assert.Contains("_displays.enabled = lit;", Model);
        int scene = View.IndexOf("bool scene =", System.StringComparison.Ordinal);
        string rule = View.Substring(scene, View.IndexOf(';', scene) - scene);
        Assert.DoesNotContain("HudHidden", rule);
        foreach (string owner in new[] { "ScreenMenuOpen", "CinematicCameraActive", "VegaPrologueActive", "CutsceneActive" })
        {
            Assert.Contains(owner, rule);
        }

        foreach (string state in new[] { "_view._viewMode == 1", "!_view._eva", "!_view._shipDestroyed" })
        {
            Assert.Contains(state, View);
        }
    }

    /// <summary>The flare lies on the HUD, over the cockpit: without this the star shines through struts and dashboard.</summary>
    [Fact]
    public void TheStarsLensFlare_AsksTheCockpitsWindow()
    {
        string hud = ClientTestPaths.ScriptPartsText("SpaceView");
        Assert.Contains("float window = FlightCockpitView.GlareAt(sun);", hud);
        Assert.Contains("col.a = a * window;", hud);
        Assert.Contains("_onScreen = CockpitShown ? _cockpit : null;", View);
        Assert.Contains("_layout.Window(hx - _lean.X, v - _lean.Y)", Model);
    }

    /// <summary>Other pilots and traders come with the players of the flight, not with the things in space.</summary>
    [Fact]
    public void TheGuardianDisplay_FramesTheShipsOfOtherPilotsAndTraders()
    {
        Assert.Contains("foreach (var other in view._remotePlayers)", Sight);
        Assert.Contains("view.TargetLock.IsLockedPilot(other.Key)", Sight); // the lock's frame is enough
        Assert.Contains("!pilot.Ship.activeInHierarchy", Sight); // no frame round a ship that is not drawn
    }

    [Fact]
    public void ItNeedsNoShaderOfItsOwn_NoLight_AndLeavesTheNearPlaneAlone()
    {
        Assert.Contains("BlocksBeyondTheStars/VertexColorOpaque", Model);
        Assert.Contains("BlocksBeyondTheStars/WorldText", Model);
        Assert.Contains("ShadowCastingMode.Off", Model);
        foreach (string text in new[] { View, Model, Sight })
        {
            Assert.DoesNotContain("AddComponent<Light>", text);
            Assert.DoesNotContain("FxLights.", text);
            Assert.DoesNotContain("nearClipPlane", text);
        }

        Assert.Contains("UiKit.ReducedMotion || !FxKit.CameraMotion", Model); // "reduce motion": it stands still
        Assert.Contains("if (UiKit.ReducedMotion)", Sight);
    }

    /// <summary>One cockpit for space and for the flight over a planet (#4794): it knows only the helm it stands at.</summary>
    [Fact]
    public void TheCockpit_ReadsAHelm_NotTheSpaceView()
    {
        Assert.Contains("internal void Show(IHelmSource", Model);
        Assert.DoesNotContain("SpaceView view", Model);
        Assert.Contains("_cockpit.Show(_air != null ? (IHelmSource)_air : _view);", View);
        Assert.Contains("public sealed partial class SpaceView : IHelmSource", ClientTestPaths.ScriptPartsText("SpaceView"));
        Assert.Contains("MonoBehaviour, IHelmSource", ClientTestPaths.ScriptPartsText("AtmosphereFlight"));
    }

    /// <summary>Nothing on the Guardian display may change its brightness faster than three times a second.</summary>
    [Fact]
    public void TheScanLines_PassSlowly()
    {
        Assert.True(GuardianSight.LineDrift / GuardianSight.LinePitch < 3f);
        Assert.True(GuardianSight.RingTurn < 30f);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void TheSwitch_HasItsTexts(string locale)
    {
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", locale + ".json")));
        foreach (string key in new[] { "ui.settings.flight_cockpit", "ui.settings.flight_cockpit_hint" })
        {
            Assert.False(string.IsNullOrWhiteSpace(table.RootElement.GetProperty(key).GetString()), key);
        }
    }
}
