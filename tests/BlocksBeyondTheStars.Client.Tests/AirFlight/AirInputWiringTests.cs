// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>Every device can fly over a planet (#4794): keys, pad and touch buttons, the Actions list, and the question before a
/// browser page closes. The Unity scripts are read as text.</summary>
public sealed class AirInputWiringTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    // What the ship listens to over a planet.
    private static readonly string[] ReadInTheAir =
    {
        "AirAscend", "AirDescend", "FlightBoost", "Interact", "FlightTargetNext", "FlightPadChooser", "PlanetMap", "ToggleThirdPerson",
    };

    private static string Asset(params string[] path)
        => File.ReadAllText(Path.Combine(new[] { ClientTestPaths.RepoRoot(), "client", "Assets" }.Concat(path).ToArray()));

    private static string Script(params string[] path) => Asset(new[] { "BlocksBeyondTheStars", "Scripts" }.Concat(path).ToArray());

    [Theory]
    [InlineData("AirAscend", "Space", "ui.key.air_ascend", "BtnA")]
    [InlineData("AirDescend", "C", "ui.key.air_descend", "BtnB")]
    public void UpAndDown_HaveAKeyALabelAPadButton_AndCanBeRebound(string action, string key, string label, string button)
    {
        string map = Script("InputMap.cs");
        Assert.Contains($"InputAction.{action} => KeyCode.{key},", map);
        Assert.Contains($"InputAction.{action} => \"{label}\",", map);
        Assert.Contains($"InputAction.{action} => {button},", Script("Input", "GamepadInputSource.cs"));
        int group = map.IndexOf("InputAction[] FlightRemappable", StringComparison.Ordinal);
        Assert.Contains($"InputAction.{action},", map.Substring(group, map.IndexOf("};", group, StringComparison.Ordinal) - group));
    }

    [Fact]
    public void NoTwoControlsOfTheAir_ShareAKey()
    {
        string map = Script("InputMap.cs");
        var keys = ReadInTheAir.Select(a => Regex.Match(map, @"InputAction\." + a + @"\s*=>\s*KeyCode\.(\w+)", RegexOptions.None, RegexTimeout).Groups[1].Value).ToList();
        Assert.DoesNotContain(string.Empty, keys);
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.DoesNotContain("LeftControl", keys);
    }

    [Fact]
    public void Ctrl_NeverSinksInABrowser_WhereCtrlWClosesThePage()
    {
        string air = Script("InputMap.Air.cs");
        int guard = air.IndexOf("#if !UNITY_WEBGL || UNITY_EDITOR", StringComparison.Ordinal);
        int ctrl = air.IndexOf("KeyCode.LeftControl", StringComparison.Ordinal);
        Assert.True(guard >= 0 && ctrl > guard && ctrl < air.IndexOf("#else", guard, StringComparison.Ordinal));
        Assert.Equal(ctrl, air.LastIndexOf("KeyCode.LeftControl", StringComparison.Ordinal));
    }

    [Fact]
    public void ThePressThatClosedAMenu_IsNeitherUpNorDown()
    {
        string map = Script("InputMap.cs");
        string air = Script("InputMap.Air.cs");
        Assert.Equal(2, Regex.Matches(map, @"!AirPressIsMenus\(action\)", RegexOptions.None, RegexTimeout).Count); // Down and Held
        Assert.Contains("(action == InputAction.AirAscend && MenuPresses.Jump.Owned) || (action == InputAction.AirDescend && MenuPresses.Descend.Owned)", air);

        var latch = new MenuPressLatch();
        latch.Tick(held: true, pressed: true, menuOwnsInput: false);
        latch.Take(); // the B that stopped a landing
        Assert.True(latch.Owned);
        latch.Tick(held: true, pressed: false, menuOwnsInput: false);
        Assert.True(latch.Owned);
        latch.Tick(held: false, pressed: false, menuOwnsInput: false);
        latch.Tick(held: true, pressed: true, menuOwnsInput: false);
        Assert.False(latch.Owned);
    }

    [Fact]
    public void TheTriggers_RiseAndSink_OnlyThroughTheGettersBehindTheOption()
    {
        string air = Script("InputMap.Air.cs");
        Assert.Contains("Held(InputAction.AirAscend) || PadTriggerMineHeld()", air);
        Assert.Contains("Held(InputAction.AirDescend) || PadTriggerPlaceHeld()", air);
        Assert.Contains("!Settings.PadTriggersMinePlace", Script("Input", "GamepadInputSource.cs"));
    }

    [Fact]
    public void Boost_IsHeldOnAKeyboard_AndSwitchedByAButton()
    {
        var boost = new BoostSwitch();
        Assert.True(boost.Next(held: true, pressed: false, thrusting: true));
        Assert.False(boost.Next(held: false, pressed: false, thrusting: true));

        Assert.True(boost.Next(held: false, pressed: true, thrusting: true));
        Assert.True(boost.Next(held: false, pressed: false, thrusting: true));
        Assert.True(boost.On);
        Assert.False(boost.Next(held: false, pressed: true, thrusting: true));

        boost.Next(held: false, pressed: true, thrusting: true);
        Assert.False(boost.Next(held: false, pressed: false, thrusting: false)); // stopped: off, and it stays off
        Assert.False(boost.Next(held: false, pressed: false, thrusting: true));
        Assert.False(boost.Next(held: true, pressed: true, thrusting: false));
    }

    [Fact]
    public void ThePadsStickClick_BoostsWhileFlying_AndOpensTheListWhileItRests()
        => Assert.Contains("!InputMap.ContextPressIsBoost(Piloting || Flying)", Script("ContextActionsUi.cs"));

    [Theory]
    [InlineData("Interact, u => u.Flying, \"ui.air.act_land\"")]
    [InlineData("FlightTargetNext, u => u.Flying")]
    [InlineData("FlightPadChooser, u => u.Flying")]
    [InlineData("PlanetMap, u => u.Flying")]
    [InlineData("ToggleThirdPerson, u => u.Flying")]
    [InlineData("AirAscend, u => u.Flying")]
    [InlineData("AirDescend, u => u.Flying")]
    public void TheActionsList_HasEveryVerbOfTheAir(string entry)
        => Assert.Contains("new Entry(InputAction." + entry + ")", Script("ContextActionsUi.cs"));

    [Fact]
    public void TheTouchButtons_ShowOverAPlanet_BeforeTheSpeederIsAskedFor()
    {
        string layout = Script("TouchControlsUi.Layout.cs");
        int space = layout.IndexOf("Game.SpaceViewActive ? TouchCluster.Flight", StringComparison.Ordinal);
        int air = layout.IndexOf("Game.Airborne ? TouchCluster.Air", StringComparison.Ordinal);
        int speeder = layout.IndexOf("Game.DrivenSpeeder != null ? TouchCluster.Speeder", StringComparison.Ordinal);
        Assert.True(space >= 0 && space < air && air < speeder);
        Assert.Contains("_air.Show(cluster == TouchCluster.Air);", Script("TouchControlsUi.cs"));
    }

    [Theory]
    [InlineData("_actions", "Interact", "AirLand")]
    [InlineData("_actions", "FlightPadChooser", "AirPads")]
    [InlineData("_actions", "FlightTargetNext", "AirTarget")]
    [InlineData("_actions", "ToggleThirdPerson", "AirView")]
    [InlineData("_actions", "PlanetMap", "AirMap")]
    [InlineData("_heldActions", "AirAscend", "AirUp")]
    [InlineData("_heldActions", "AirDescend", "AirDown")]
    public void EveryTouchButton_DoesItsVerb_AndIsNamedThatWayInTexts(string list, string action, string control)
    {
        Assert.Contains($"{list}.Add((InputAction.{action}, MakeButton(root, TouchControl.{control})));", Script("TouchControlsUi.Air.cs"));
        string? key = AirTouchLabels.KeyFor(action) ?? VegaText.TouchControlLabel(action, k => k);
        Assert.Equal(TouchLayout.Of(Enum.Parse<TouchControl>(control)).LabelKey, key);
    }

    [Theory]
    [InlineData(1024f, 768f)]
    [InlineData(1920f, 1080f)]
    [InlineData(2340f, 1080f)]
    [InlineData(1080f, 1920f)]
    public void NoTwoTouchButtonsOfTheAir_Overlap(float screenW, float screenH)
    {
        var (w, h) = TouchLayout.ExpandCanvas(screenW, screenH, TouchLayout.RefW, TouchLayout.RefH);
        var bar = TouchBarButtons.Place(TouchCluster.Air, w, h, 1f, TouchBarState.None);
        var spots = TouchLayout.All
            .Where(s => s.Cluster == TouchCluster.Air || (s.Cluster == TouchCluster.Shared && s.Control != TouchControl.VegaNext))
            .Select(s => (s.Control, Rect: bar.TryGetValue(s.Control, out var moved) ? moved : TouchLayout.RectOnCanvas(s, w, h))).ToList();
        for (int i = 0; i < spots.Count; i++)
        {
            for (int k = i + 1; k < spots.Count; k++)
            {
                var (a, b) = (spots[i].Rect, spots[k].Rect);
                Assert.False(a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H, $"{spots[i].Control} lies on {spots[k].Control}");
            }

            Assert.True(spots[i].Rect.X >= 0f && spots[i].Rect.X + spots[i].Rect.W <= w && spots[i].Rect.W >= 88f);
        }
    }

    [Fact]
    public void ABrowserPage_AsksBeforeItCloses_OnlyWhileAWorldIsOpen()
    {
        Assert.Contains("PageCloseGuard.Watch(this);", Script("GameBootstrap.Airborne.cs"));
        string guard = Script("PageCloseGuard.cs");
        Assert.Contains("game.Network.JoinAccepted += _ => BbsPageCloseSet(1);", guard);
        Assert.Contains("game.Network.Disconnected += () => BbsPageCloseSet(0);", guard);
        Assert.Contains("private void OnDestroy() => BbsPageCloseSet(0);", guard);
        Assert.Contains("BbsPageCloseSet: function (inWorld)", Asset("Plugins", "BbsPageClose.jslib"));
        Assert.Contains("window.bbtsInWorld = inWorld !== 0;", Asset("Plugins", "BbsPageClose.jslib"));
        string page = Asset("WebGLTemplates", "BlocksBeyondTheStars", "index.html");
        int asks = page.IndexOf("window.addEventListener(\"beforeunload\"", StringComparison.Ordinal);
        Assert.InRange(page.IndexOf("if (window.bbtsInWorld)", StringComparison.Ordinal), asks, asks + 120);
        Assert.Contains("window.bbtsInWorld = false; location.reload();", page); // the button of the out-of-memory panel
    }
}
