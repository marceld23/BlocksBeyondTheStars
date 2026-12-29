// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4747: the DISTRU suit and the Ressaw diving suit are closed — between their plates shows the suit's cloth, not skin. The
/// rule is tested here; the Unity wiring (figure and first-person hand) is guarded as source text.
/// </summary>
public sealed class ClosedSuitTests
{
    private static readonly string[] Upper =
    {
        "ShoulderL", "ShoulderR", "ShoulderCapL", "ShoulderCapR", "ArmLeftUpper", "ArmLeftElbowJoint", "ArmLeftLower", "ArmRightUpper", "ArmRightElbowJoint", "ArmRightLower",
    };

    private static readonly string[] Hands = { "ArmLeftHandMesh", "ArmRightHandMesh" };

    private static readonly string[] Lower =
    {
        "Pelvis", "LegLeftUpper", "LegLeftKneeJoint", "LegLeftLower", "LegRightUpper", "LegRightKneeJoint", "LegRightLower",
    };

    private static readonly string[] Never = { "Chest", "Abdomen", "LegLeftFoot", "LegRightFoot" };

    private static int ChestOf(int style) => GearLook.Chest | (style << GearLook.ChestStyleShift);

    private static int LegsOf(int style) => GearLook.Legs | (style << GearLook.LegsStyleShift);

    [Theory]
    [InlineData(GearLook.StyleDistru)]
    [InlineData(GearLook.StyleRessaw)]
    public void ChestPiece_ClosesShouldersArmsAndHands_LegPiece_TheLegs(int style)
    {
        foreach (string part in Upper)
        {
            Assert.Equal((SuitCloth.Suit, style), ClosedSuit.Over(ChestOf(style), part));
            Assert.Equal((SuitCloth.None, 0), ClosedSuit.Over(LegsOf(style), part));
        }

        foreach (string part in Hands)
        {
            Assert.Equal((SuitCloth.Glove, style), ClosedSuit.Over(ChestOf(style), part));
            Assert.Equal((SuitCloth.None, 0), ClosedSuit.Over(LegsOf(style), part));
        }

        foreach (string part in Lower)
        {
            Assert.Equal((SuitCloth.Suit, style), ClosedSuit.Over(LegsOf(style), part));
            Assert.Equal((SuitCloth.None, 0), ClosedSuit.Over(ChestOf(style), part));
        }

        foreach (string part in Never)
        {
            Assert.Equal((SuitCloth.None, 0), ClosedSuit.Over(ChestOf(style) | LegsOf(style), part));
        }
    }

    [Fact]
    public void OtherArmour_KeepsItsFreeJoints()
    {
        foreach (int style in new[]
                 {
                     GearLook.StyleClassic, GearLook.StyleGuardian, GearLook.StyleRobber, GearLook.StyleFlower, GearLook.StyleObsidian, GearLook.StyleObsidianGlow,
                 })
        {
            AssertBare(ChestOf(style) | LegsOf(style) | GearLook.TitanChest | GearLook.TitanLegs);
        }

        AssertBare(0);
        AssertBare(GearLook.Helmet | GearLook.Boots | (GearLook.StyleDistru << GearLook.HeadStyleShift) | (GearLook.StyleDistru << GearLook.BootsStyleShift));
    }

    [Fact]
    public void AMixedSuit_WearsEachPiecesOwnCloth()
    {
        int mask = ChestOf(GearLook.StyleDistru) | LegsOf(GearLook.StyleRessaw);
        Assert.Equal((SuitCloth.Suit, GearLook.StyleDistru), ClosedSuit.Over(mask, "ArmLeftUpper"));
        Assert.Equal((SuitCloth.Suit, GearLook.StyleRessaw), ClosedSuit.Over(mask, "LegLeftUpper"));
    }

    [Fact]
    public void NeverSet_IsBare_ButASleeperInTheSuit_IsNot()
    {
        AssertBare(-1); // no gear was ever set: every bit reads as set
        int asleep = ChestOf(GearLook.StyleDistru) | GearLook.LyingInBed;
        Assert.True(asleep < 0);
        Assert.Equal(GearLook.StyleDistru, ClosedSuit.ChestStyle(asleep));
    }

    /// <summary>Only a hood over the jacket of the same suit hides the own helmet: then the strip between the two wears the suit's tone.</summary>
    [Fact]
    public void HoodAndJacketTogether_CloseTheCollar()
    {
        foreach (int style in new[] { GearLook.StyleDistru, GearLook.StyleRessaw })
        {
            int hood = GearLook.Helmet | (style << GearLook.HeadStyleShift);
            Assert.Equal(style, ClosedSuit.HoodedStyle(hood | ChestOf(style)));
            Assert.Equal(0, ClosedSuit.HoodedStyle(hood));
            Assert.Equal(0, ClosedSuit.HoodedStyle(ChestOf(style)));
            Assert.Equal(0, ClosedSuit.HoodedStyle(GearLook.Helmet | ChestOf(style)));
        }

        Assert.Equal(0, ClosedSuit.HoodedStyle(-1));
        Assert.Equal(0, ClosedSuit.HoodedStyle(GearLook.Helmet | GearLook.Chest));
        Assert.Contains("_colours.Set(_shell, _torsoColor, suit == 0 ? (Color?)null", Script("PlayerAvatar.Clothes.cs")); // null and a painted figure: the own colour
        Assert.Contains("TintShell(); // the collar under a hood", Script("PlayerAvatar.ClosedSuit.cs"));
    }

    [Fact]
    public void TheRealItems_CarryTheClosedStyles()
    {
        int distru = GearLook.Mask(k => k is "distru_suit" or "distru_leggings"), ressaw = GearLook.Mask(k => k is "ressaw_suit" or "ressaw_leggings");
        Assert.Equal((GearLook.StyleDistru, GearLook.StyleDistru), (ClosedSuit.ChestStyle(distru), ClosedSuit.LegsStyle(distru)));
        Assert.Equal((GearLook.StyleRessaw, GearLook.StyleRessaw), (ClosedSuit.ChestStyle(ressaw), ClosedSuit.LegsStyle(ressaw)));
    }

    [Fact]
    public void Figure_WearsTheCloth_AfterItsOwnLookAndUnderTheCloak()
    {
        string avatar = Script("PlayerAvatar.cs");
        foreach (string cube in new[] { "\"Pelvis\"", "\"ShoulderL\"", "\"ShoulderR\"", "name + \"Upper\"", "name + \"Lower\"", "name + \"ElbowJoint\"", "name + \"HandMesh\"", "name + \"KneeJoint\"", "name + \"Foot\"" })
        {
            Assert.Contains("AddCube(" + cube, avatar); // the names the rule goes by
        }

        Assert.Contains("AddCube(x < 0f ? \"ShoulderCapL\" : \"ShoulderCapR\"", avatar);
        Assert.Contains("AddArm(\"ArmLeft\"", avatar);
        Assert.Contains("AddLeg(\"LegRight\"", avatar);

        // Every way to a new look ends here: the figure's own look, then the suit's cloth, then the cloak's glass.
        int own = avatar.IndexOf("            ApplyBodyPaintCore(part);", StringComparison.Ordinal);
        int suit = avatar.IndexOf("            CloseSuitOver(part);", StringComparison.Ordinal);
        int glass = avatar.IndexOf("            if (_shimmer)\n", suit, StringComparison.Ordinal);
        Assert.True(own > 0 && suit > own && glass > suit, $"{own} {suit} {glass}");

        // A piece put on or taken off dresses the body again, whatever was worn before.
        Assert.Contains("int before = _gearMask;\n            _gearMask = mask;\n            RedressBody(before);", avatar);
        string closed = Script("PlayerAvatar.ClosedSuit.cs");
        foreach (string part in new[] { "Torso", "Arms", "Legs" })
        {
            Assert.Contains($"ApplyBodyPaint(BodyPaint.{part});", closed);
        }

        Assert.Contains("ClosedSuit.Over(_gearMask, seg.Go.name)", closed);
    }

    [Fact]
    public void FirstPersonHand_WearsTheSameCloth()
    {
        string held = Script("HeldItem.cs");
        Assert.Contains("bool suit = SuitSleeve.Worn;", held);                       // the shaped hand
        Assert.Contains("suit ? SuitSleeve.ColorOf(cloth)", held);
        Assert.Contains("if (SuitSleeve.Worn || box.Piece == HeldHands.Piece.Cuff)", held); // the plain boxes
        Assert.Contains("PlayerAvatar.SuitClothColor(", Script("SuitSleeve.cs"));    // one source of colours
        Assert.Contains("SuitSleeve.TakeChange()", Script("PlayerController.View.cs")); // a change on foot …
        Assert.Contains("SuitSleeve.TakeChange()", Script("Viewmodel.cs"));             // … and on a spacewalk
        Assert.Contains("bool dirty = SuitSleeve.TakeChange() | newLook;", Script("PlayerController.View.cs"));
        Assert.Contains("if (!sameItem || newLook)\n            {\n                Game?.OnHeldItemChangedForSounders(key);", Script("PlayerController.View.cs")); // new sleeves open no melody bar
        string boot = Script("GameBootstrap.cs");
        Assert.Contains("SuitSleeve.Follow(this);", boot);
        Assert.Contains("HeldItem.ClearItemResolvers();", boot);
        Assert.Contains("SuitSleeve.Follow(null);", held); // … which lets the session go
    }

    private static void AssertBare(int mask)
    {
        foreach (string part in Upper.Concat(Hands).Concat(Lower).Concat(Never))
        {
            Assert.Equal((SuitCloth.None, 0), ClosedSuit.Over(mask, part));
        }
    }

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));
}
