// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The Unity half of the fixes for Justus' controller reports of 2026-12-23, guarded as source text (the Unity scripts cannot
/// load headless; the rules themselves are in <see cref="PadInputRulesTests"/>).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class PadInputWiringTests
{
    private static string Script(params string[] path)
        => File.ReadAllText(Path.Combine(new[] { ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts" }
            .Concat(path).ToArray()));

    /// <summary>#4564: every held control a menu's press could leak into asks the latch, and the latch is ticked before anything
    /// reads a control — after the touch controls, which feed the touch source.</summary>
    [Fact]
    public void TheHeldControls_AskWhomTheirPressBelongsTo()
    {
        string map = Script("InputMap.cs");
        foreach (var (getter, latch) in new[]
                 {
                     ("JumpHeld", "Jump"), ("JumpDown", "Jump"), ("DescendHeld", "Descend"), ("PrimaryDown", "Primary"),
                     ("PrimaryHeld", "Primary"), ("SecondaryDown", "Secondary"), ("SecondaryHeld", "Secondary"),
                     ("PadTriggerMineHeld", "Primary"), ("PadTriggerPlaceHeld", "Secondary"),
                 })
        {
            Assert.Contains($"public static bool {getter}() => !MenuPresses.{latch}.Owned && ", map);
        }

        Assert.Contains("return (CrouchToggle && keyboard)", map); // the crouch switch is a state, no press
        Assert.Contains("action == InputAction.FlightRoll && MenuPresses.Jump.Owned", map);

        string guard = Script("MenuPressGuard.cs");
        Assert.Contains("[DefaultExecutionOrder(-90)]", guard);
        Assert.Contains("[DefaultExecutionOrder(-100)]", Script("TouchControlsUi.cs"));
        Assert.Contains("InputMap.TickMenuPresses(_ownedAtFrameEnd || MenuOwnsInput())", guard);
        Assert.Contains("root.AddComponent<MenuPressGuard>().Game = boot;", Script("WorldRig.cs"));
    }

    /// <summary>#4565: the use control loots, the line names it, and VEGA's entry no longer leads the Actions list.</summary>
    [Fact]
    public void Looting_IsOnTheUseControl_AndTheLineSaysSo()
    {
        string target = Script("PlayerController.InteractTarget.cs");
        Assert.Contains("_facts.LootNear = InteractReach.UseLoots(", target);
        Assert.Matches(@"case InteractKind\.Loot:\s+LootNearestContainer\(\);", target);
        Assert.Contains("LootPrompt.Template(loc.Get(\"ui.hud.loot\")", Script("HudUi.Interact.cs"));

        string list = Script("ContextActionsUi.cs");
        Assert.True(list.IndexOf("new Entry(InputAction.LootContainer", StringComparison.Ordinal)
            < list.IndexOf("new Entry(InputAction.VegaContinue", StringComparison.Ordinal));
        Assert.Contains("PadStickClickIsFor(InputAction.Sprint)", Script("InputMap.cs")); // one click never opens the list AND runs
    }

    /// <summary>#4567: a pad reaches the pause menu and the feedback form, and B leaves the form.</summary>
    [Fact]
    public void ThePad_ReachesThePauseMenu_AndTheFeedbackForm()
    {
        string button = Script("GameMenu.MenuButton.cs");
        Assert.Contains("_menuButton.Tick(padPress && allowed, InputMap.PadHolds(InputAction.UiMenu), Time.unscaledDeltaTime)", button);
        Assert.Contains("OpenPauseMenuUnlessBlocked()", button);
        Assert.Contains("PauseFeedbackRowCount(boot);", Script("AppShell.cs"));
        Assert.Contains("AddPauseFeedbackRow(panel.transform, y, boot);", Script("AppShell.cs"));
        Assert.Contains("boot.Views.Feedback.OpenSoon();", Script("AppShell.Feedback.cs"));
        Assert.Contains("private static bool CancelPressed() => InputMap.Down(InputAction.UiCancel);", Script("FeedbackUi.cs"));
    }

    /// <summary>#4568 / #4571: the hotbar asks the guard, a menu's list does not; the triggers are read apart first; a report
    /// says what the pad did.</summary>
    [Fact]
    public void TheDpadIsGuarded_TheTriggersAreReadApart_AndAReportSaysSo()
    {
        string pad = Script("Input", "GamepadInputSource.cs");
        Assert.Contains("return step != 0f && DpadGuard.TakeStep() ? step : 0f;", pad);
        Assert.Contains("public static float PadDpadStep() => _pad.DpadStep();", Script("InputMap.cs"));
        Assert.Matches(@"XInputTriggers\.TryRead\(out float left, out float right\)\s+\? PadTriggers\.FromSeparate\(left, right\)\s+: PadTriggers\.FromCombined", pad);
        Assert.Contains("#if (UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN) && !UNITY_WEBGL", Script("Input", "XInputTriggers.cs"));

        string form = Script("FeedbackUi.cs");
        Assert.Contains("InputReportSampler.Sample();", form);
        Assert.Contains("InputReportSampler.Last?.WriteTo(reportJson);", form);
    }

    /// <summary>#4570: the stock pad breaches the core with its mine control — and does not dig meanwhile.</summary>
    [Fact]
    public void ThePadsMineControl_BreachesTheCore()
    {
        string finale = Script("FinaleView.cs");
        Assert.Contains("if (BreachAvailable && (InputMap.Held(InputAction.PrimaryFire) || PadBreaches))", finale);
        Assert.Contains("HudUi.ActionGlyph(Game?.Localizer, InputAction.PrimaryFire)", finale);
        Assert.Contains("Game.Views.Finale.PadHoldsBreach", Script("PlayerController.Interact.cs"));
        Assert.Contains("HudUi.ThrowControl(", Script("PlayerController.Carry.cs")); // RB does not throw a carried block
    }

    /// <summary>#4569: a start question that waited too long goes.</summary>
    [Fact]
    public void VegasPanel_DropsALateStartQuestion()
        => Assert.Contains("_queue.DropLateStartQuestion(", Script("VegaPanel.cs"));
}
