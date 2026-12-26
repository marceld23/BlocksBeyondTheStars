// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The climbing hands (player report 2026-12-26: "sometimes the hands disappear in the material they climb on, and one sees a
/// floating piece of arm — the arm ends too early"). The scripts cannot load headless, so the view is rebuilt here from the
/// numbers of <see cref="ClimbHandPose"/> and <see cref="ClimbFigurePose"/> with Unity's own angle order, for every field of view
/// the settings offer, every phase of the climb and every way to look at the wall.
/// </summary>
public sealed class ClimbHandPoseTests
{
    private const float ItemScale = 0.72f;    // Viewmodel.ItemScale
    private const float ReferenceFov = 60f;   // Viewmodel.ReferenceFov
    private const float NearPlane = 0.1f;     // WorldRig's camera
    private const float WidestKick = 12f;     // walking + a blow widen the view a little past the setting
    private const float WidestAspect = 21f / 9f;

    private static readonly float[] FieldsOfView = { 50f, 60f, 80f, 100f };

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static float Tan(float degrees) => MathF.Tan(degrees * MathF.PI / 180f);

    /// <summary>Unity's <c>Quaternion.Euler(x, y, z) * v</c>: roll (Z) first, then pitch (X), then yaw (Y).</summary>
    private static Vector3 Turn(Vector3 euler, Vector3 v)
    {
        float x = euler.X * MathF.PI / 180f, y = euler.Y * MathF.PI / 180f, z = euler.Z * MathF.PI / 180f;
        v = new Vector3((v.X * MathF.Cos(z)) - (v.Y * MathF.Sin(z)), (v.X * MathF.Sin(z)) + (v.Y * MathF.Cos(z)), v.Z);
        v = new Vector3(v.X, (v.Y * MathF.Cos(x)) - (v.Z * MathF.Sin(x)), (v.Y * MathF.Sin(x)) + (v.Z * MathF.Cos(x)));
        return new Vector3((v.X * MathF.Cos(y)) + (v.Z * MathF.Sin(y)), v.Y, (-v.X * MathF.Sin(y)) + (v.Z * MathF.Cos(y)));
    }

    private static IEnumerable<(float Side, ClimbHandPose.Pose Pose)> Poses()
    {
        foreach (float side in new[] { 1f, -1f })
        {
            for (int i = 0; i < 16; i++)
            {
                float turn = i * MathF.PI / 8f;
                yield return (side, ClimbHandPose.Climb(side, turn, 1f, 0f, i * 0.7f));
                yield return (side, ClimbHandPose.Climb(side, turn, 1f, 1f, i * 0.7f));
                yield return (side, ClimbHandPose.Climb(side, turn, 0f, 0f, i * 0.7f));
                yield return (side, ClimbHandPose.Slide(side, i * 0.05f));
                yield return (side, ClimbHandPose.PullUp(side, i * 0.05f));
            }
        }
    }

    /// <summary>A point of the hand model in the camera's space, as <c>Viewmodel.PoseClimbHand</c> puts it there.</summary>
    private static Vector3 InView(Vector3 model, float side, ClimbHandPose.Pose pose, float fov)
    {
        float scale = Tan(fov * 0.5f) / Tan(ReferenceFov * 0.5f);
        var at = new Vector3(pose.Position.X * scale, pose.Position.Y * scale, pose.Position.Z);
        return at + Turn(pose.Euler, new Vector3(model.X * side, model.Y, model.Z) * (ItemScale * scale));
    }

    private static bool Visible(Vector3 p, float fov) => InPicture(p, fov + WidestKick, WidestAspect);

    private static bool InPicture(Vector3 p, float fov, float aspect)
    {
        float t = Tan(fov * 0.5f);
        return p.Z > NearPlane && MathF.Abs(p.Y) < p.Z * t && MathF.Abs(p.X) < p.Z * t * aspect;
    }

    /// <summary>The four corners of the open end of a climbing arm that is <paramref name="forearm"/> long.</summary>
    private static IEnumerable<Vector3> ArmEnd(float forearm)
    {
        var arm = HeldHands.Fist(ClimbHandPose.FistAt, forearm).First(b => b.Piece == HeldHands.Piece.Forearm);
        var half = arm.Size * 0.5f;
        foreach (float sx in new[] { -1f, 1f })
        {
            foreach (float sy in new[] { -1f, 1f })
            {
                yield return arm.Position + new Vector3(sx * half.X, sy * half.Y, -half.Z);
            }
        }
    }

    private static int EndsSeen(float forearm)
        => FieldsOfView.Sum(fov => Poses().Count(p => ArmEnd(forearm).Any(c => Visible(InView(c, p.Side, p.Pose, fov), fov))));

    [Fact]
    public void TheArm_RunsOutOfTheView_InEveryPose()
    {
        Assert.Equal(0, EndsSeen(ClimbHandPose.Forearm));
        Assert.True(EndsSeen(HeldHands.BareForearm) > 100, "the bare fist's short forearm was the bug: its open end hung in the view");
    }

    private const float OffLadder = LadderRules.BodyOffWall - LadderRules.PlateThickness; // the eye in front of a ladder's plate

    /// <summary>Points on the forearm's four edges, from the cuff to its open end.</summary>
    private static List<Vector3> ArmEdges()
    {
        var arm = HeldHands.Fist(ClimbHandPose.FistAt, ClimbHandPose.Forearm).First(b => b.Piece == HeldHands.Piece.Forearm);
        var half = arm.Size * 0.5f;
        var points = new List<Vector3>();
        for (float z = -half.Z; z <= half.Z; z += 0.03f)
        {
            foreach (var (sx, sy) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
            {
                points.Add(arm.Position + new Vector3(sx * half.X, sy * half.Y, z));
            }
        }

        return points;
    }

    /// <summary>The hand in front of a flat wall 38 cm from the eye, or a ladder's plate a little closer, looked at from every
    /// side.</summary>
    [Theory]
    [InlineData(ClimbFigurePose.WallDistance)]
    [InlineData(OffLadder)]
    public void TheHand_StaysInFrontOfTheWall_AndItsPictureDoesNotChange(float wall)
    {
        int insideBefore = 0;
        var arm = ArmEdges();
        float deepest = float.MinValue;
        float[] pitches = { -89f, -84f, -75f, -50f, -25f, 0f, 25f, 50f, 75f };
        foreach (float fov in FieldsOfView)
        {
            foreach (var (side, pose) in Poses())
            {
                for (int look = 0; look < pitches.Length * 5; look++)
                {
                    var view = new Vector3(pitches[look % pitches.Length], 40f * (look / pitches.Length), 0f); // and yaw away from the wall
                    var corners = ClimbHandPose.Probes.Select(c => InView(c, side, pose, fov)).ToList();
                    float fit = 1f;
                    foreach (var c in corners)
                    {
                        float into = Turn(view, c).Z; // how far toward the wall
                        insideBefore += into > wall ? 1 : 0;
                        if (into > 0f)
                        {
                            fit = MathF.Min(fit, ClimbHandPose.Fit(c.Length(), c.Length() * wall / into));
                        }
                    }

                    Assert.True(fit > ClimbHandPose.MinFit, $"fit {fit} at {fov}° looking {view}: the hand would have to come closer than it may");
                    foreach (var c in corners)
                    {
                        var moved = c * fit;
                        Assert.True(Turn(view, moved).Z < wall, $"in the wall at {fov}° looking {view}");
                        Assert.True(!Visible(c, fov) || moved.Z > NearPlane - 0.005f, $"cut off by the camera at {fov}° looking {view}: {moved.Z}");
                        Assert.Equal(c.X / c.Z, moved.X / moved.Z, 0.001f); // the same place on the screen
                        Assert.Equal(c.Y / c.Z, moved.Y / moved.Z, 0.001f);
                    }

                    foreach (var c in arm.Select(c => InView(c, side, pose, fov)).Where(c => InPicture(c, fov, 16f / 9f)))
                    {
                        deepest = MathF.Max(deepest, Turn(view, c * fit).Z - wall);
                    }
                }
            }
        }

        Assert.True(insideBefore > 1000, "without the fit the hands are inside the wall — the bug");
        Assert.True(deepest < 0.01f, $"the arm that is in view sinks {deepest} m into the wall");
    }

    [Fact]
    public void Fit_LeavesAHandAloneThatHasRoom()
    {
        Assert.Equal(1f, ClimbHandPose.Fit(0.5f, 0.5f + ClimbHandPose.Gap));
        Assert.Equal(1f, ClimbHandPose.Fit(0f, 0f));
        Assert.Equal((0.4f - ClimbHandPose.Gap) / 0.5f, ClimbHandPose.Fit(0.5f, 0.4f), 5);
        Assert.Equal(ClimbHandPose.MinFit, ClimbHandPose.Fit(0.6f, 0.01f)); // never so close that the camera cuts it
    }

    [Fact]
    public void TheProbes_CoverTheHandAndItsClimbingGear()
    {
        var min = ClimbHandPose.Probes.Aggregate(Vector3.Min);
        var max = ClimbHandPose.Probes.Aggregate(Vector3.Max);
        foreach (var b in HeldHands.Fist(ClimbHandPose.FistAt).Where(b => b.Piece == HeldHands.Piece.Hand))
        {
            Inside(b.Position, b.Size);
        }

        foreach (var p in HeldItemShapes.ClimbGear(gloves: true, claws: true))
        {
            Inside(p.Position, p.Size);
        }

        void Inside(Vector3 position, Vector3 size)
        {
            var low = position - (size * 0.5f);
            var high = position + (size * 0.5f);
            Assert.True(low.X >= min.X - 1e-4f && low.Y >= min.Y - 1e-4f && low.Z >= min.Z - 1e-4f, $"{position} {size} sticks out below");
            Assert.True(high.X <= max.X + 1e-4f && high.Y <= max.Y + 1e-4f && high.Z <= max.Z + 1e-4f, $"{position} {size} sticks out above");
        }
    }

    /// <summary>Third person: shoulder, elbow and hand from the figure's own lengths, for the whole rhythm.</summary>
    [Fact]
    public void TheFiguresHands_AreRightInFrontOfTheWall_AndItsElbowsToo()
    {
        foreach (float side in new[] { 1f, -1f })
        {
            for (int i = 0; i <= 40; i++)
            {
                float lift = -1f + (i / 20f);
                foreach (float strain in new[] { 0f, 1f })
                {
                    var arm = ClimbFigurePose.At(side, lift, 1f, strain, 0.02f);
                    Assert.InRange(arm.Elbow, -170f, 0f); // an elbow bends forward only (#3401)
                    var elbowAt = Vector3.Transform(new Vector3(0f, -ClimbFigurePose.UpperArm, 0f), arm.Shoulder);
                    var bend = Quaternion.CreateFromAxisAngle(Vector3.UnitX, arm.Elbow * MathF.PI / 180f);
                    var hand = elbowAt + Vector3.Transform(Vector3.Transform(new Vector3(0f, -ClimbFigurePose.LowerArm, 0f), bend), arm.Shoulder);

                    Assert.Equal(ClimbFigurePose.WallDistance - ClimbFigurePose.HandClear, hand.Z, 0.01f);
                    Assert.True(elbowAt.Z < ClimbFigurePose.WallDistance - 0.09f, $"the elbow is in the wall: {elbowAt} at lift {lift}");
                    Assert.True(elbowAt.X * side > 0f, $"the elbow bends outwards, not through the head: {elbowAt} at lift {lift}");
                    Assert.True(hand.Y > 0.35f, $"the hand stays above the shoulder: {hand}");
                }
            }
        }
    }

    [Fact]
    public void TheFiguresHands_TakeTurns_WithoutAJump()
    {
        static float HandHeight(float lift)
        {
            var arm = ClimbFigurePose.At(1f, lift, 1f, 0f, 0f);
            var elbowAt = Vector3.Transform(new Vector3(0f, -ClimbFigurePose.UpperArm, 0f), arm.Shoulder);
            var bend = Quaternion.CreateFromAxisAngle(Vector3.UnitX, arm.Elbow * MathF.PI / 180f);
            return (elbowAt + Vector3.Transform(Vector3.Transform(new Vector3(0f, -ClimbFigurePose.LowerArm, 0f), bend), arm.Shoulder)).Y;
        }

        Assert.True(HandHeight(1f) - HandHeight(-1f) > 0.3f, "a reach that is seen");
        for (int i = 0; i < 100; i++)
        {
            var a = ClimbFigurePose.At(1f, -1f + (i / 50f), 1f, 0f, 0f);
            var b = ClimbFigurePose.At(1f, -1f + ((i + 1) / 50f), 1f, 0f, 0f);
            Assert.True(MathF.Abs(Quaternion.Dot(a.Shoulder, b.Shoulder)) > 0.999f, $"the shoulder jumps at step {i}");
            Assert.True(MathF.Abs(a.Elbow - b.Elbow) < 5f, $"the elbow jumps at step {i}: {a.Elbow} to {b.Elbow}");
        }
    }

    [Fact]
    public void TheScripts_UseThePoses()
    {
        Assert.Contains("HeldHands.Fist(fist, ClimbHandPose.Forearm)", Script("HeldItem.cs"));

        string view = Script("Viewmodel.Climb.cs");
        Assert.Contains("ClimbHandPose.Climb(side, _climbPhase", view);
        Assert.Contains("float fit = HandFit(at, turn, side);", view);
        Assert.Contains("holder.localPosition = at * fit;", view);
        Assert.Contains("holder.localScale = Vector3.one * (_fovScale * fit);", view); // moved AND shrunk: the picture stays
        Assert.Contains("ResetHandSize();", Script("Viewmodel.cs"));                    // the held item gets its own size back

        string figure = Script("PlayerAvatar.cs");
        int elbow = figure.IndexOf("_elbowR.localRotation = Quaternion.Euler(elbowR", StringComparison.Ordinal);
        Assert.True(elbow > 0 && figure.IndexOf("PlaceClimbArms();", StringComparison.Ordinal) > elbow, "the wall has the last word on the arms");
        Assert.Contains("ClimbFigurePose.At(-1f, lift", Script("PlayerAvatar.Climb.cs"));
        Assert.Contains("ClimbFigurePose.At(1f, -lift", Script("PlayerAvatar.Climb.cs"));
    }
}
