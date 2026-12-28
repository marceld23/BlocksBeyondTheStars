// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4745: connecting the lamps of a light switch by looking at them — what E does with the aimed lamp, which answers of
/// the server belong to the mode, when it ends, and that the Unity half is wired.</summary>
public sealed class LampPointingTests
{
    private static readonly Vector3i Lamp = new(12, 20, 30), Connected = new(8, 20, 30);

    private static LightSwitchLamps List(int x = 10, int picked = 1, string frame = "") => new()
    {
        X = x,
        Y = 20,
        Z = 30,
        Frame = frame,
        Picked = picked,
        Lamps = new[]
        {
            new NetSwitchLamp { X = Connected.X, Y = Connected.Y, Z = Connected.Z, Block = "lantern", Picked = true },
            new NetSwitchLamp { X = Lamp.X, Y = Lamp.Y, Z = Lamp.Z, Block = "lantern" },
        },
    };

    private static LampPointing Begun(LightSwitchLamps? list = null)
    {
        var rules = new LampPointing();
        rules.Begin(list ?? List());
        return rules;
    }

    [Fact]
    public void ThePress_ConnectsAFreeLamp_AndLetsAConnectedOneGo()
    {
        var rules = Begun();
        Assert.Equal(LampAim.Connect, rules.AimAt(Lamp, string.Empty, true, 0));
        Assert.Equal(LampAim.Disconnect, rules.AimAt(Connected, string.Empty, true, 0));
        Assert.Equal(LampAim.None, rules.AimAt(Lamp, string.Empty, false, 0)); // a wall: E stays free
        Assert.Equal(LampAim.None, rules.AimAt(Lamp, "ship:Me", true, 0)); // a lamp aboard, a switch ashore
        Assert.Equal(LampAim.Connect, rules.AimAt(new Vector3i(10, 21, 30), string.Empty, true, 0)); // hung since the last list
        Assert.Equal(LampAim.TooFar, rules.AimAt(new Vector3i(10 + LightSwitchRules.Range + 1, 20, 30), string.Empty, true, 0));

        var full = Begun(List(picked: LightSwitchRules.MaxLamps));
        Assert.Equal(LampAim.Full, full.AimAt(Lamp, string.Empty, true, 0));
        Assert.Equal(LampAim.Disconnect, full.AimAt(Connected, string.Empty, true, 0));

        rules.End();
        Assert.Equal(LampAim.None, rules.AimAt(Lamp, string.Empty, true, 0));
    }

    [Fact]
    public void AcrossTheSeamOfTheWorld_ItIsTheSameLamp()
    {
        const int size = 512;
        var list = new LightSwitchLamps { X = 1, Y = 20, Z = 0, Lamps = new[] { new NetSwitchLamp { X = size - 2, Y = 20, Z = 0, Picked = true } } };
        var rules = Begun(list);
        Assert.Equal(LampAim.Disconnect, rules.AimAt(new Vector3i(-2, 20, 0), string.Empty, true, size));
        Assert.Equal(size - 2, rules.Press(new Vector3i(-2, 20, 0), size, 0).X); // named as the server listed it
        Assert.Equal(LampAim.Connect, rules.AimAt(new Vector3i(-3, 20, 0), string.Empty, true, size));
    }

    [Fact]
    public void TheServersAnswers_UpdateTheMode_AndDoNotOpenThePanel()
    {
        var rules = Begun();
        rules.Press(Lamp, 0, now: 10);
        var answer = List(picked: 2);
        Assert.True(rules.Take(answer, 10.2));
        Assert.Same(answer, rules.List);
        Assert.False(rules.Take(List(x: 99), 10.3)); // another switch: that is the panel's
        Assert.Same(answer, rules.List);

        rules.Press(Lamp, 0, now: 11);
        rules.End();
        Assert.False(rules.Active);
        Assert.True(rules.Take(List(), 11.5)); // the last answer comes late: no panel pops up in the player's face
        Assert.False(rules.Take(List(), 20));

        rules.Begin(List());
        rules.Press(Lamp, 0, now: 30);
        rules.End();
        rules.ExpectPanel(); // asked for with the second key
        Assert.False(rules.Take(List(), 30.5));
    }

    /// <summary>The server answers a press on a switch without lamps with its list: that one is for the panel.</summary>
    [Fact]
    public void APressOnTheSwitch_AsksForThePanel_OnlyWhileItHasNoLamps()
    {
        var at = new Vector3i(10, 20, 30);
        Assert.True(Begun(List(picked: 0)).IsEmptySwitch(at, string.Empty, 0));
        Assert.False(Begun(List(picked: 1)).IsEmptySwitch(at, string.Empty, 0));
        Assert.False(Begun(List(picked: 0)).IsEmptySwitch(Lamp, string.Empty, 0));
        Assert.False(Begun(List(picked: 0)).IsEmptySwitch(at, "ship:Me", 0));
        Assert.False(new LampPointing().IsEmptySwitch(at, string.Empty, 0));
    }

    [Theory]
    [InlineData(true, true, false, true, 5f, true)]
    [InlineData(true, true, false, true, LightSwitchRules.Range + 4f, true)] // beside a lamp at the end of the range
    [InlineData(false, true, false, true, 5f, false)] // in a vehicle, in space, on another world
    [InlineData(true, false, false, true, 5f, false)] // down
    [InlineData(true, true, true, true, 5f, false)]   // a menu opened
    [InlineData(true, true, false, false, 5f, false)] // the switch is gone
    [InlineData(true, true, false, true, LightSwitchRules.Range + 9f, false)] // walked away
    public void ItEndsByItself(bool onFoot, bool alive, bool menu, bool switchThere, float distance, bool goesOn)
        => Assert.Equal(goesOn, LampPointing.GoesOn(onFoot, alive, menu, switchThere, distance * distance));

    [Fact]
    public void EveryPrompt_HasAText()
    {
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            var loc = TestContent.Shared.CreateLocalizer(locale);
            foreach (var aim in Enum.GetValues<LampAim>().Where(a => a != LampAim.None))
            {
                Assert.True(loc.Has(LampPointing.PromptKey(aim)), aim.ToString());
            }
        }

        Assert.Empty(LampPointing.PromptKey(LampAim.None));
    }

    /// <summary>The Unity half, which no test can compile.</summary>
    [Fact]
    public void ThePanel_TheCrosshair_AndTheWayOut_AreWired()
    {
        string scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        string Script(string file) => File.ReadAllText(Path.Combine(scripts, file));
        string panel = Script("LightSwitchUi.cs");
        Assert.Contains("\"ui.light_switch.point\"", panel);
        Assert.Contains("Pointer.Take(", panel);
        Assert.Contains("AddComponent<LampFrames>()", panel);
        string player = ClientTestPaths.PlayerControllerSources();
        Assert.Contains("_facts.PointedLamp =", player);
        Assert.Contains("MakeWayForPanel()", player);
        string pointer = Script("LampPointer.cs");
        Assert.Contains("LampPointing.GoesOn(", pointer);
        Assert.Contains("InputMap.Down(InputAction.UiCancel)", pointer); // Esc and B on a pad
        Assert.Contains("_done.gameObject.SetActive(touch)", pointer);   // the button on a tablet
        Assert.Contains("touch ? TouchControlsUi.SortingOrder + 1", pointer); // above the look pad, which takes every tap below it
        Assert.Contains("canvas.sortingOrder = SortingOrder;", Script("TouchControlsUi.cs"));
        Assert.Contains("SwitchPressed(", player);
        Assert.Contains("InteractKind.PointedLamp", Script("HudUi.Interact.cs"));
    }
}
