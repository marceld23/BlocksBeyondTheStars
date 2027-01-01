// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Floating;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>Where the floating items (#4928) are wired in: every place that draws a held item, and what makes the stones shoot, work and
/// sound. The scripts cannot load headless, so the lines are held as source text.</summary>
[Trait("Suite", "ClientCore")]
public sealed class FloatStonesWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file)).ReplaceLineEndings("\n");

    private static void InOrder(string text, params string[] lines)
    {
        int at = -1;
        foreach (string line in lines)
        {
            int next = text.IndexOf(line, at + 1, StringComparison.Ordinal);
            Assert.True(next > at, $"missing or out of order: {line}");
            at = next;
        }
    }

    [Fact]
    public void WhatFloats_IsReadFromTheData_BeforeAnythingThatLiesInAHand()
    {
        string held = Script("HeldItem.cs");
        InOrder(held, "if (def.HeldFloat != null)", "return (Kind.Float, Color.white, null);", "switch (tool.Kind)");
        Assert.Contains("FloatStones.Build(parent, itemKey, figure: false)", held);
        InOrder(held, "held.TryGetComponent(out FloatStones stones)", "return stones.TryMuzzle(out world);", "EnergyBowString bowString");
        Assert.False(HeldItemShapes.IsShapedKind("Float")); // the tool-look editor cannot paint stones
        Assert.Equal(HeldFlourishKind.None, HeldFlourishes.ForKind("Float"));
    }

    [Fact]
    public void TheView_HasNoHandAndNoSwing_AndAsksForWalls()
    {
        string view = Script("Viewmodel.cs");
        InOrder(view, "if (mesh != null && kind != HeldItem.Kind.Float)", "HeldItem.AttachHand(");
        InOrder(view, "public void Swing()", "if (FloatSwing())", "_swingTimer = _swingDuration;");
        InOrder(view, "if (PoseFloat(dt))", "PoseJabOrChop(");
        string floats = Script("Viewmodel.Float.cs");
        Assert.Contains("FloatPlaces.ShareBefore(hit.distance, length)", floats);
        Assert.Contains("(1f - _swap.Drop) * (1f - climb)", floats); // a switch and a climb fly them apart
    }

    [Fact]
    public void TheFigure_KeepsTheStonesAsItsHeldItem_AndNeverChops()
    {
        string avatar = Script("PlayerAvatar.cs");
        InOrder(avatar, "if (_float.Stones != null)", "_float.Stones.Swing();", "_swingTimer = SwingDuration;");
        InOrder(avatar, "PoseSwing(dt, ref armR", "_float.PoseArm(dt", "if (_punchTimer > 0f)");
        InOrder(avatar, "PlaceRifle(dt);", "PlaceFloat(dt);");
        InOrder(avatar, "_held = FloatStones.Build(transform, itemKey, figure: true);", "_float.Take(_held);", "ApplyHeldVisible();", "ShimmerHeld();");
        InOrder(Script("FloatFigure.cs"), "Stones.transform.localRotation = Quaternion.identity;", "body == _body", "if (still && _still)"); // far away they rest, but never swing
        Assert.Contains("_held != null && _float.Stones == null && !_fightGloves", avatar); // no arm carries them
        Assert.Contains("SetSeenOverShoulder(ThirdPerson && ThirdPersonView == ThirdPersonView.Shoulder)", Script("PlayerController.cs"));
        Assert.Contains("(_float.Stones == null || _float.Reach > 0f)", Script("PlayerAvatar.Wing.cs")); // #4919: both hands at the bar of the rocket glider
    }

    [Fact]
    public void EveryOtherPlaceThatDrawsAHeldItem_KnowsThemToo()
    {
        InOrder(Script("CreatureView.RobotGear.cs"), "if (kind == HeldItem.Kind.Float)", "StonesBeside(entry.Root, weapon)", "HeldItem.Build(right", "FloatPlaces.Robot", ".HangAt(root.transform");
        Assert.Contains("kind == HeldItem.Kind.Float ? HeldItem.Kind.Icon : kind", Script("WorldEntities.ThrownBlocks.cs"));
        Assert.Contains("hand.FloatWork(", Script("SpaceView.Eva.cs")); // the drill turns on a spacewalk
        Assert.Contains("hand.SetHeldItem(kind, tint, block, item", Script("ClipDirector.HeldItems.cs")); // a clip goes through the view
    }

    [Fact]
    public void AShot_AsksForTheMuzzle_BeforeTheStoneIsSpent()
    {
        string gear = Script("PlayerController.AquarisGear.cs");
        InOrder(gear, "ShootStone(pause);\n            for (int i = 1", "HeldFloatShape != null ? Muzzle(Camera.transform)", "ShootStone(pause);", "Weapons.Fire(look, start,");
        InOrder(Script("PlayerController.Combat.cs"), "var from = Muzzle(ct);", "NoteShot(look, from,");
        InOrder(Script("FxRemote.cs"), "avatar.TryMuzzle(out var hand)", "bool samePress = hasAvatar && avatar.FloatUsed(", "if (!samePress)", "FloatCues.Shot(weapon?.HeldFloat)");
    }

    [Fact]
    public void TheToolsSayWhenTheyWork()
    {
        InOrder(Script("PlayerController.Scanner.cs"), "Game.Network.SendScan(", "WorkStones(");
        InOrder(Script("PlayerController.Interact.cs"), "Game.Network.SendUseGadget(key, target);", "WorkStones(");
        Assert.Contains("DrillTick(FloatCues.Digging(HeldFloatShape))", Script("PlayerController.Interact.cs"));
    }

    [Fact]
    public void EverySound_IsInTheGame()
    {
        string audio = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "audio");
        var items = TestContent.Shared.Items.Values.Where(i => i.HeldFloat != null).Select(i => i.HeldFloat!).ToList();
        var cues = items.Select(FloatCues.Shot).Concat(items.Select(FloatCues.Digging)).Append(FloatCues.Gather).Append(FloatCues.Click).Where(c => c != null).Distinct().ToList();
        Assert.Equal(5, cues.Count);
        Assert.All(cues, c => Assert.True(File.Exists(Path.Combine(audio, c + ".mp3")), c));
        Assert.Null(FloatCues.Shot(null));
        Assert.Null(FloatCues.Digging(new HeldFloatProperties { Pattern = HeldFloatProperties.Ring }));
        InOrder(Script("PlayerController.View.cs"), "kind == HeldItem.Kind.Float && !firstRefresh && !sameItem", "CueGather(key);");
        Assert.Contains("FloatCues.Shot(HeldFloatShape) is { } stones", Script("PlayerController.Combat.cs"));
    }

    [Fact]
    public void TheStones_BringNoShaderOfTheirOwn_AndStandStillWithReducedEffects()
    {
        string stones = Script("FloatStones.cs");
        Assert.DoesNotContain("Shader.Find", stones);
        Assert.DoesNotContain("EnableKeyword", stones);
        Assert.Contains("GlyphStones.NewMaterial(", stones);
        Assert.Contains("_motion.Step(dt, UiKit.ReducedMotion || FxKit.ReducedEffects);", stones);
        Assert.Contains("UiKit.ReducedMotion || FxKit.ReducedEffects", Script("FloatFigure.cs"));
    }
}
