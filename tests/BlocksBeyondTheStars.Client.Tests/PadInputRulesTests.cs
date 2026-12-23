// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feedback;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The Unity-free rules behind Justus' controller reports of 2026-12-23: a menu's button press never reaches the game
/// (#4564), the Menu button's short and long press (#4567), a d-pad that never lets go (#4568), the two triggers read apart
/// (#4571), and the input data a report now carries (#4568).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class PadInputRulesTests
{
    // ---------------- MenuPressLatch (#4564) ----------------

    [Fact]
    public void APressThatBeganInAMenu_StaysTheMenus_UntilTheButtonComesUp()
    {
        var latch = new MenuPressLatch();
        latch.Tick(held: true, pressed: true, menuOwnsInput: true); // A picks a menu row, the menu closes on it
        Assert.True(latch.Owned);
        latch.Tick(true, false, false);                             // the next frame: still down, no menu any more
        latch.Tick(true, false, false);
        Assert.True(latch.Owned);

        latch.Tick(false, false, false);
        Assert.False(latch.Owned);
        latch.Tick(true, true, false);                              // the next press is the game's
        Assert.False(latch.Owned);
    }

    [Fact]
    public void AControlHeldBeforeTheMenuOpened_KeepsItsMeaning()
    {
        var latch = new MenuPressLatch();
        latch.Tick(true, true, false); // sneaking at an edge
        latch.Tick(true, false, true); // a panel opens …
        latch.Tick(true, false, false); // … and closes
        Assert.False(latch.Owned);
    }

    [Fact]
    public void AVeryShortTapInAMenu_IsOwnedForItsOneFrame()
    {
        var latch = new MenuPressLatch();
        latch.Tick(held: false, pressed: true, menuOwnsInput: true);
        Assert.True(latch.Owned);
        latch.Tick(false, false, false);
        Assert.False(latch.Owned);
    }

    [Fact]
    public void ClearingTheLatches_FreesEveryControl()
    {
        var latches = new MenuPressLatches();
        foreach (var latch in new[] { latches.Jump, latches.Descend, latches.Primary, latches.Secondary })
        {
            latch.Tick(true, true, true);
        }

        latches.Clear();
        Assert.False(latches.Jump.Owned || latches.Descend.Owned || latches.Primary.Owned || latches.Secondary.Owned);
    }

    // ---------------- TapOrHold (#4567) ----------------

    [Fact]
    public void AShortPress_CountsOnTheRelease()
    {
        var button = new TapOrHold();
        Assert.Equal(TapOrHoldResult.None, button.Tick(true, true, 0.1f));
        Assert.Equal(TapOrHoldResult.None, button.Tick(false, true, 0.1f));
        Assert.Equal(TapOrHoldResult.Tap, button.Tick(false, false, 0.1f));
        Assert.Equal(TapOrHoldResult.None, button.Tick(false, false, 0.1f));
    }

    [Fact]
    public void ALongPress_CountsOnce_WhileTheButtonIsStillDown_AndItsReleaseIsNoTap()
    {
        var button = new TapOrHold();
        button.Tick(true, true, 0f);
        Assert.Equal(TapOrHoldResult.None, button.Tick(false, true, TapOrHold.HoldSeconds - 0.01f));
        Assert.Equal(TapOrHoldResult.Hold, button.Tick(false, true, 0.02f));
        Assert.Equal(TapOrHoldResult.None, button.Tick(false, true, 5f));
        Assert.Equal(TapOrHoldResult.None, button.Tick(false, false, 0.1f));
    }

    [Fact]
    public void APressThatBeganElsewhere_OrWasDropped_DecidesNothing()
    {
        var button = new TapOrHold();
        Assert.Equal(TapOrHoldResult.None, button.Tick(false, true, 5f)); // the button that closed another menu
        Assert.Equal(TapOrHoldResult.None, button.Tick(false, false, 0.1f));

        button.Tick(true, true, 0f);
        Assert.True(button.Armed);
        button.Cancel();
        Assert.Equal(TapOrHoldResult.None, button.Tick(false, true, 5f));
        Assert.Equal(TapOrHoldResult.None, button.Tick(false, false, 0f));
    }

    [Fact]
    public void ATapWithinOneFrame_IsStillATap()
        => Assert.Equal(TapOrHoldResult.Tap, new TapOrHold().Tick(true, false, 0.02f));

    // ---------------- StuckDpadGuard (#4568) ----------------

    [Fact]
    public void AHeldDpad_GoesOnceRoundTheHotbar_AndThenRests()
    {
        var guard = new StuckDpadGuard();
        int steps = 0;
        for (int i = 0; i < 100; i++)
        {
            guard.Observe(1f);
            steps += guard.TakeStep() ? 1 : 0;
        }

        Assert.Equal(StuckDpadGuard.StepsUntilStuck, steps);
        Assert.True(guard.Stuck);
    }

    [Theory]
    [InlineData(0f)]   // back in the middle
    [InlineData(-1f)]  // pressed to the other side
    public void AStuckDpad_IsFreedByTheMiddle_OrTheOtherSide(float freedBy)
    {
        var guard = new StuckDpadGuard();
        for (int i = 0; i < 20; i++)
        {
            guard.Observe(1f);
            guard.TakeStep();
        }

        guard.Observe(freedBy);
        Assert.False(guard.Stuck);
        guard.Observe(1f);
        Assert.True(guard.TakeStep());
    }

    [Fact]
    public void SinglePresses_NeverCountAsStuck()
    {
        var guard = new StuckDpadGuard();
        for (int i = 0; i < 50; i++)
        {
            guard.Observe(1f);
            Assert.True(guard.TakeStep());
            guard.Observe(0f);
            Assert.False(guard.TakeStep()); // nothing pressed, nothing to step
        }
    }

    // ---------------- PadTriggers (#4571) ----------------

    [Theory]
    [InlineData(0f, 0f, PadTriggerPull.None)]
    [InlineData(0f, 1f, PadTriggerPull.Mine)]   // RT mines
    [InlineData(1f, 0f, PadTriggerPull.Place)]  // LT places — it drilled in the report
    [InlineData(1f, 1f, PadTriggerPull.Mine | PadTriggerPull.Place)] // the combined axis reads 0 here
    [InlineData(0.3f, 0.3f, PadTriggerPull.None)]
    public void TriggersReadApart_AreNeverMixedUp(float left, float right, PadTriggerPull expected)
        => Assert.Equal(expected, PadTriggers.FromSeparate(left, right));

    [Theory]
    [InlineData(-1f, PadTriggerPull.Mine)]
    [InlineData(1f, PadTriggerPull.Place)]
    [InlineData(0f, PadTriggerPull.None)]
    [InlineData(0.49f, PadTriggerPull.None)]
    public void TheCombinedAxis_KeepsItsOldReading(float axis, PadTriggerPull expected)
        => Assert.Equal(expected, PadTriggers.FromCombined(axis));

    // ---------------- LootPrompt (#4565) ----------------

    [Theory]
    [InlineData(true, false, false, "{key:LootContainer}: loot")]             // the keyboard's G
    [InlineData(true, true, true, "{key:LootContainer}: loot")]               // the player bound a pad button to looting
    [InlineData(false, true, true, "{key:Interact}: loot")]                   // the pad's use button loots here
    [InlineData(false, true, false, "{key:Interact}: loot")]                  // the tablet's USE button too
    [InlineData(false, false, true, "{key:ContextActions} → Actions: loot")]  // something else comes first: the list has it
    [InlineData(false, false, false, "{key:LootContainer}: loot")]            // a tablet's token already reads ACT
    public void TheLootLine_NamesAControlThatWorks(bool own, bool useLoots, bool pad, string expected)
        => Assert.Equal(expected, LootPrompt.Template("{key:LootContainer}: loot", own, useLoots, pad, "Actions"));

    // ---------------- The report's input node (#4568) ----------------

    [Fact]
    public void TheStepLog_CountsEachSource_AndForgetsAfterTheWindow()
    {
        var log = new HotbarStepLog();
        log.Add(HotbarStepSource.Wheel, 1f);
        log.Add(HotbarStepSource.Dpad, 20f);
        log.Add(HotbarStepSource.Dpad, 21f);

        Assert.Equal(1, log.CountOf(HotbarStepSource.Wheel, 30f));
        Assert.Equal(2, log.CountOf(HotbarStepSource.Dpad, 30f));
        Assert.Equal(0, log.CountOf(HotbarStepSource.Touch, 30f));
        Assert.Equal(0, log.CountOf(HotbarStepSource.Wheel, 1f + HotbarStepLog.WindowSeconds + 1f));

        for (int i = 0; i < 500; i++)
        {
            log.Add(HotbarStepSource.Touch, 40f);
        }

        Assert.Equal(HotbarStepLog.Capacity, log.CountOf(HotbarStepSource.Touch, 40f));
        Assert.Equal(0, log.CountOf(HotbarStepSource.Dpad, 40f));
    }

    [Fact]
    public void TheReportNode_CarriesThePadsState()
    {
        var report = new Dictionary<string, object>();
        new InputReportInfo
        {
            Device = "Gamepad",
            Pads = new[] { "Controller (Xbox One For Windows)", string.Empty, new string('x', 200), "c", "d", "e" },
            Glyphs = "Xbox",
            ButtonsDown = new[] { 4 },
            LeftX = 0.123f,
            DpadX = 1f,
            DpadStuck = true,
            LeftTrigger = 1f,
            RightTrigger = 0f,
            TriggerAxis = float.NaN,
            WheelSteps = 3,
            DpadSteps = 9,
        }.WriteTo(report);

        var node = Assert.IsType<Dictionary<string, object>>(report["input"]);
        var pads = Assert.IsType<List<string>>(node["pads"]);
        Assert.Equal(InputReportInfo.MaxPads, pads.Count); // no empty slots, and not more than the cap
        Assert.All(pads, p => Assert.InRange(p.Length, 1, InputReportInfo.MaxNameLength));
        Assert.Equal(new[] { 0.12, 0.0 }, Assert.IsType<List<double>>(node["leftStick"]));
        Assert.Equal(new[] { 1.0, 0.0 }, Assert.IsType<List<double>>(node["triggers"]));
        Assert.Equal(0.0, node["triggerAxis"]); // JSON has no word for NaN
        Assert.Equal(true, node["dpadStuck"]);
        var steps = Assert.IsType<Dictionary<string, object>>(node["hotbarSteps"]);
        Assert.Equal(3, steps["wheel"]);
        Assert.Equal(9, steps["dpad"]);
    }

    [Fact]
    public void WithoutAPad_TheNodeStaysShort()
    {
        var report = new Dictionary<string, object>();
        new InputReportInfo { Device = "KeyboardMouse", WheelSteps = 2 }.WriteTo(report);
        var node = Assert.IsType<Dictionary<string, object>>(report["input"]);
        Assert.Equal(new[] { "device", "hotbarSteps", "pads" }, new SortedSet<string>(node.Keys));
    }
}
