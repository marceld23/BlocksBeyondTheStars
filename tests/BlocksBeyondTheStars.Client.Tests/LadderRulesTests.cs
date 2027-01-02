// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The climber in front of a ladder (<see cref="LadderRules"/>): its plate has no collider, so pushing forward the eye was 13 cm from
/// it and both hands were inside (found while checking the player report of 2026-12-26 about hands inside the material).
/// </summary>
public sealed class LadderRulesTests
{
    private const float BodyRadius = 0.35f, Skin = 0.03f; // WorldRig's capsule
    private const float NearPlane = 0.1f;                 // WorldRig's camera
    private const float HalfHand = 0.1f;                  // the figure's hand and glove pads toward the wall

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void AtTheWall_TheEyeIsAsFarFromThePlateAsFromAWall()
    {
        float body = BodyRadius + Skin; // pushed against the wall behind the plate
        float eye = body + LadderRules.StandOff(body);
        Assert.Equal(ClimbFigurePose.WallDistance, eye - LadderRules.PlateThickness, 1e-4f);
        Assert.True(ClimbFigurePose.WallDistance - ClimbFigurePose.HandClear + HalfHand < eye - LadderRules.PlateThickness,
            "the figure's hands are in the plate");
    }

    /// <summary>The eye may not leave the room the body has: a wall may stand right behind the climber (a shaft one block wide).</summary>
    [Fact]
    public void TheEye_StaysInsideTheBody_AndTheLadderCell()
    {
        for (float body = BodyRadius + Skin; body <= 1f; body += 0.01f)
        {
            float off = LadderRules.StandOff(body);
            Assert.InRange(off, 0f, BodyRadius - NearPlane + 1e-4f);
            Assert.True(body + off <= MathF.Max(body, LadderRules.OffWall) + 1e-4f);
        }

        Assert.Equal(0f, LadderRules.StandOff(LadderRules.OffWall));
        Assert.Equal(0f, LadderRules.StandOff(0.95f)); // far from the plate nothing moves
        Assert.Equal(LadderRules.PlateThickness, LadderRules.StandOff(0f)); // coming through from behind
        Assert.True(LadderRules.OffWall + NearPlane < 1f);
    }

    /// <summary>How a ladder is climbed did not change: the hold is drawn, the body's movement does not know it.</summary>
    [Fact]
    public void TheBody_IsNotMoved()
    {
        string move = Script("PlayerController.Movement.cs");
        Assert.DoesNotContain("LadderPlate", move);
        Assert.DoesNotContain("LadderRules", move);
        Assert.DoesNotContain("_ladderBack", move);
    }

    [Fact]
    public void EyeFigureAndHands_AreDrawnInFrontOfThePlate()
    {
        Assert.Contains("+ transform.InverseTransformDirection(_ladderBack)", Script("PlayerController.View.cs"));
        Assert.Contains("(onWall ? Vector3.zero : Avatar.SwimTiltOffset) + transform.InverseTransformDirection(_ladderBack)", Script("PlayerController.Climb.cs"));
        Assert.Contains("r.Climbing ? LadderPlate.StandOff(Game, scene) : Vector3.zero", Script("RemotePlayers.cs"));
        Assert.Contains("LadderPlate.InReach(Game, eye, _plates)", Script("Viewmodel.Climb.cs"));
    }

    /// <summary>Nobody places the own figure while it drives, sits or lies dead: whoever boards a speeder out of a rocket glide (or a boat
    /// out of the water) would else see it up to a metre beside the seat for the whole ride (#4919).</summary>
    [Fact]
    public void TheFiguresShift_EndsWithTheClimbTheSwimAndTheGlide()
    {
        string climb = Script("PlayerController.Climb.cs");
        int at = climb.IndexOf("private void EndClimb()", StringComparison.Ordinal);
        string end = climb.Substring(at, climb.IndexOf("private void StartPullUp(", at, StringComparison.Ordinal) - at);
        Assert.Matches(@"if \(Avatar != null && \(_avatarTurned \|\| _ladderBack != Vector3\.zero\)\)\s+\{[^}]*PlaceFigure\(Vector3\.zero\);", end);
        Assert.True(end.IndexOf("PlaceFigure", StringComparison.Ordinal) < end.IndexOf("ResetAvatarTurn", StringComparison.Ordinal));
        Assert.Contains("Avatar.PlacedSwimOffset(shift);", climb); // or the way back reads as a step
    }

    /// <summary>The mesher draws the plate this thick, and picks the first wall in the same order as the lookup.</summary>
    [Fact]
    public void TheLookup_AgreesWithTheMesher()
    {
        Assert.Contains("case BlockShape.Panel: Box(faces, 0f, 0f, 0f, 1f, 0.25f, 1f);", Script("BlockShapeGeometry.cs"));
        Assert.Equal(0.25f, LadderRules.PlateThickness);
        string mesher = Script("ChunkMesher.cs");
        int at = mesher.IndexOf("private static int LadderMountUpFace(", StringComparison.Ordinal);
        string first = mesher.Substring(at, mesher.IndexOf("return -1;", at, StringComparison.Ordinal) - at);
        Assert.Equal(new[] { 2, 3, 4, 5 }, BlocksBeyondTheStars.Shared.World.ShapeCode.WallFaces);
        int last = -1;
        foreach (string step in new[] { "wx - 1, wy, wz", "return 2;", "wx + 1, wy, wz", "return 3;", "wx, wy, wz - 1", "return 4;", "wx, wy, wz + 1", "return 5;" })
        {
            int here = first.IndexOf(step, StringComparison.Ordinal);
            Assert.True(here > last, $"the mesher's order changed at '{step}'");
            last = here;
        }
    }

    /// <summary>A gesture keeps the arms it uses, and only those: the bow both, a wave the one that waves.</summary>
    [Fact]
    public void AGestureOnTheWall_KeepsItsArms()
    {
        string climb = Script("PlayerAvatar.Climb.cs");
        Assert.Contains("|| _bowRaise > 0f", climb);
        Assert.Contains("if (!waving || !_waveLeft)", climb);
        Assert.Contains("if (_swingTimer > 0f || (waving && !_waveLeft))", climb);
    }
}
