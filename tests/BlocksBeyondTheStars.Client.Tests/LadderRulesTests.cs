// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The climber in front of a ladder (<see cref="LadderRules"/>): its plate has no collider, so pushing forward pressed the body
/// into it and both hands were gone (found while checking the player report of 2026-12-26 about hands inside the material).
/// </summary>
public sealed class LadderRulesTests
{
    private const float BodyRadius = 0.35f, Skin = 0.03f; // WorldRig's capsule
    private const float AtTheWall = BodyRadius + Skin;
    private const float HalfHand = 0.1f;                  // the figure's hand and glove pads toward the wall

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    /// <summary>Distances from the wall, frame by frame, for a climber who pushes toward it.</summary>
    private static List<float> Push(float from, float speed, float dt, float seconds)
    {
        var way = new List<float> { from };
        for (float t = 0f; t < seconds; t += dt)
        {
            way.Add(MathF.Max(AtTheWall, way[^1] - (LadderRules.Toward(speed, way[^1], dt) * dt)));
        }

        return way;
    }

    [Theory]
    [InlineData(1f / 240f)]
    [InlineData(1f / 60f)]
    [InlineData(1f / 20f)]
    [InlineData(0.2f)]
    public void PushingForward_StopsInFrontOfThePlate(float dt)
    {
        var way = Push(0.95f, 6f, dt, 2f);
        Assert.True(way.Min() >= LadderRules.BodyOffWall - 1e-4f, $"the body went to {way.Min()}");
        Assert.Equal(LadderRules.BodyOffWall, way[^1], 1e-3f);
    }

    /// <summary>The way up starts at the wall behind the plate, with the feet on the ground: the body moves out of the plate, softly
    /// and without swinging past its place.</summary>
    [Theory]
    [InlineData(1f / 240f)]
    [InlineData(1f / 60f)]
    [InlineData(1f / 20f)]
    public void AClimberInsideThePlate_MovesOutOfIt(float dt)
    {
        var way = Push(AtTheWall, 6f, dt, 1f);
        Assert.Equal(LadderRules.BodyOffWall, way[^1], 1e-3f);
        Assert.True(way.Max() <= LadderRules.BodyOffWall + 1e-4f, $"it swings out to {way.Max()}");
        for (int i = 1; i < way.Count; i++)
        {
            Assert.True(way[i] - way[i - 1] <= (LadderRules.StepBackSpeed * dt) + 1e-4f, "it jumps back");
        }
    }

    [Fact]
    public void LeavingTheLadder_IsNeverHeld()
    {
        Assert.Equal(-5f, LadderRules.Toward(-5f, 0.7f, 0.016f));
        Assert.Equal(-5f, LadderRules.Toward(-5f, AtTheWall, 0.016f)); // faster than the step back: the player's own speed stays
        Assert.Equal(3f, LadderRules.Toward(3f, 0.7f, 0f));            // a paused frame changes nothing
    }

    [Fact]
    public void ThePlace_ClearsTheHands_AndFitsAShaftOneBlockWide()
    {
        float plate = LadderRules.BodyOffWall - LadderRules.PlateThickness;
        Assert.True(ClimbFigurePose.WallDistance - ClimbFigurePose.HandClear + HalfHand < plate, "the figure's hands are in the plate");
        Assert.True(LadderRules.BodyOffWall + AtTheWall <= 1f, "no room for the body in a shaft one block wide");
    }

    /// <summary>At the top the ladder counts until the feet are 0.3 below its end, the hold only until the chest is over it. In
    /// between the body is back at the wall, so the step onto the ledge starts from where it always did.</summary>
    [Fact]
    public void AtTheTop_TheBodyIsBackAtTheWall_BeforeTheStepOntoTheLedge()
    {
        Assert.Contains("public float ClimbSpeed = 4f;", Script("PlayerController.cs"));
        float seconds = (1.1f - 0.3f) / 4f;
        Assert.True((LadderRules.BodyOffWall - AtTheWall) / seconds < 1.5f, "a slow walker would not reach the wall in time");
    }

    [Fact]
    public void TheScripts_KeepBodyAndHandsInFrontOfThePlate()
    {
        string move = Script("PlayerController.Movement.cs");
        int held = move.IndexOf("KeepOffLadder(ref move);", StringComparison.Ordinal);
        Assert.True(held > 0 && held < move.IndexOf("_controller.Move(move * Time.deltaTime);", StringComparison.Ordinal));
        Assert.Contains("if (onLadder && !grounded)", move); // walking past a ladder is not held
        Assert.Contains("LadderRules.Toward(toward, fromWall, Time.deltaTime)", Script("PlayerController.Ladder.cs"));
        Assert.Contains("LadderPlate.InReach(Game, eye, out var plate)", Script("Viewmodel.Climb.cs"));

        // The mesher draws the plate this thick, and picks the first wall in the same order as the lookup.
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
