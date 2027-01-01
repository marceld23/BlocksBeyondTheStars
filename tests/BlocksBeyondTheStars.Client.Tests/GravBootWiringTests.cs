// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4918: where the controller and the screens ask the grav boots — the rules and the way of a jump are tested headless
/// (<see cref="GravBootStateTests"/>, <c>GravBootRulesTests</c>), this holds the places that call them.</summary>
public sealed class GravBootWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static string Method(string text, string head)
    {
        int from = text.IndexOf(head, StringComparison.Ordinal);
        Assert.True(from >= 0, head);
        int to = text.IndexOf("\n        }\n", from, StringComparison.Ordinal);
        return text.Substring(from, to - from);
    }

    private static void InOrder(string text, params string[] parts)
    {
        int at = 0;
        foreach (string part in parts)
        {
            int next = text.IndexOf(part, at, StringComparison.Ordinal);
            Assert.True(next >= 0, "missing, or not in this order: " + part);
            at = next + part.Length;
        }
    }

    /// <summary>The comparison of the two ways in <see cref="GravBootStateTests"/> runs on these numbers.</summary>
    [Fact]
    public void TheController_StillHasTheNumbersTheTestsCalculateWith()
    {
        string all = Script("PlayerController.cs") + Script("PlayerController.Movement.cs") + Script("PlayerController.Gear.cs");
        Assert.Contains("JumpSpeed = 7f;", all);
        Assert.Contains("Gravity = 20f;", all);
        Assert.Contains("JetpackMaxRise = 6.5f;", all);
    }

    [Fact]
    public void AJump_TakesItsSpeedFromTheBoots_InOnePlace()
    {
        InOrder(Method(Script("PlayerController.Feel.cs"), "private void BeginJump(bool cue)"),
            "_verticalVelocity = _grav.JumpSpeed;", "_grav.Jumped();", "_jumpAssist.Jumped();");
        Assert.Contains("_grav.Reset();", Method(Script("PlayerController.Feel.cs"), "private void ResetFeel()"));
        Assert.Contains("_grav.Knocked();", Script("PlayerController.cs"));
    }

    [Fact]
    public void TheStep_JudgesTheLanding_BouncesInTheLandingFrame_AndCountsTheAirLast()
    {
        string move = Method(Script("PlayerController.Movement.cs"), "private void Move()");
        InOrder(move,
            "_grav.Step(held: grounded || inWater || onLadder || climbing || _flying || roped || _awaitingFloor",
            "float bounce = !_wasGrounded && MayBounceHere() ? _grav.Bounce(-prevVy, wantsJump) : 0f;",
            "_jumpAssist.Jumped();",
            "BeginJump(cue: tapped",
            "_verticalVelocity = _grav.Cut(_verticalVelocity - (_effGravity * Time.deltaTime), InputMap.JumpHeld());",
            "if (FlyRocketGlider(h, v, panel: false,", // #4919: after the cut, so its fall cap has the last word
            "CanJetpack() && _grav.JetpackMayFire(_verticalVelocity, JetpackMaxRise)",
            "ApplyReentryBrake();",
            "_grav.Air(carried: carried || _reentryBrake, leftTheJump: carried);",
            "_verticalVelocity = _grav.UnderCeiling(_verticalVelocity, _controller.Move(move * Time.deltaTime));");
        string where = Script("PlayerController.Movement.cs");
        Assert.Contains("private bool MayBounceHere() => !FeetInWater() && _train.Frame == null && _ridePart == null && _standIn.LandingIsReal;", where);
    }

    /// <summary>Everybody's rule: an own jump on flat ground is never reported. The safe speed alone decided before, and spring
    /// boots on an asteroid lost health with every jump.</summary>
    [Fact]
    public void OnlyALandingBelowTheTakeOff_IsReported()
    {
        InOrder(Method(Script("PlayerController.Movement.cs"), "private void Move()"),
            "LandingAudio(prevVy, soft);",
            "_grav.TouchDown(-prevVy, jumping: _verticalVelocity > 0f, Weapons);",
            "bool hurts = realFall && -prevVy > _effSafeFallSpeed && !_grav.FlatLanding;",
            "if (hurts)",
            "SendFallDamage(-prevVy);");
    }

    /// <summary>A player on a ladder and a creative flyer fell under gravity while a menu was open.</summary>
    [Fact]
    public void BehindAMenu_ALadderAndCreativeFlightHold()
    {
        string body = Method(Script("PlayerController.Movement.cs"), "private void ApplyGravityOnly()");
        InOrder(body,
            "_grav.Seen();",
            "if (Game != null && Game.WorldPaused)",
            "bool held = onLadder || (_flying && !inWater && Game != null && Game.CanFly);",
            "_grav.Step(held: grounded || inWater || held",
            "if (held)", "_verticalVelocity = 0f;",
            "else if (grounded)",
            "HangBehindPanel(inWater);",
            "if (StandInMayCarry && !inWater && !held)", "_standIn.Limit(ref move);");
        Assert.DoesNotContain("_grav.Bounce(", body); // no bounce with a menu open
        Assert.Contains("_grav.Air(carried: Gliding || RocketGliderCarries || _reentryBrake, leftTheJump: Gliding || RocketGliderCarries);", Script("PlayerController.Movement.cs"));
    }

    [Fact]
    public void TheSetting_IsOnByDefault_Applied_Shown_AndReset()
    {
        string feel = Script("ClientSettings.Feel.cs");
        Assert.Contains("public bool GravBootsBounce = true;", feel);
        Assert.Contains("PlayerGravBoots.BounceOn = GravBootsBounce;", feel);
        InOrder(Method(Script("UiSettings.Categories.cs"), "private void AccessibilityRows("),
            "L(\"ui.settings.grav_bounce\"), S.GravBootsBounce,", "S.Apply();", "L(\"ui.settings.grav_bounce_info\")");
        Assert.Contains("S.GravBootsBounce = d.GravBootsBounce;", Script("UiSettings.Reset.cs"));
        Assert.Contains("if (!Worn || !BounceOn || InputMap.DescendHeld())", Script("PlayerGravBoots.cs"));
    }

    [Fact]
    public void TheStripCell_TheTap_AndTheSuitTab_SayHowStrongThePullIs()
    {
        string strip = Script("HudUi.GearStrip.cs");
        Assert.Contains("\"stealth_suit\", PlayerGravBoots.ItemKey }", strip);
        Assert.Contains("cell.Key == PlayerGravBoots.ItemKey ? PullReading(loc, cell)", strip);
        Assert.Contains("Game.ShowMessage(GravBootsLine(loc, Game, _playerRig));", strip);
        string suit = Script("CraftingTechShipUI.Suit.cs");
        Assert.Contains("PlayerGravBoots.ItemKey => HudUi.GravBootsLine(", suit);
        Assert.Contains("[PlayerGravBoots.ItemKey] = \"ui.equip.effect.grav_boots\"", suit);
    }

    /// <summary>The line both places share fills exactly these gaps, in both languages every build ships complete.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void TheSharedLine_HasItsGaps(string language)
    {
        using var table = System.Text.Json.JsonDocument.Parse(
            File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "data", "locales", language + ".json")));
        string line = table.RootElement.GetProperty("ui.hud.gear_grav_hint").GetString()!;
        Assert.All(new[] { "{pull}", "{height}", "{key:Jump}", "{key:Crouch}" }, gap => Assert.Contains(gap, line, StringComparison.Ordinal));
        Assert.DoesNotContain("{", table.RootElement.GetProperty("ui.hud.gear_grav_floating").GetString()!, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFigure_WearsThem_AndBothSoundsExist()
    {
        InOrder(Script("PlayerAvatar.GearSets.cs"), "if (style == GearLook.StyleGrav", "BuildGravBoots();");
        string boots = Script("PlayerGravBoots.cs");
        string sounds = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources");
        foreach (string clip in new[] { "grav_jump", "grav_bounce" })
        {
            Assert.Contains("Cue(\"" + clip + "\"", boots);
            Assert.True(Directory.EnumerateFiles(sounds, clip + ".*", SearchOption.AllDirectories).Any(), clip);
        }

        Assert.Contains("if (FxKit.Preset > QualityPreset.Potato)", boots); // dust everywhere, the ring from Low up
    }
}
