// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Client.People;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4759 — a person's tool never sticks in the leg, the body or the ground. Calculated, not looked at: the figure's joints
/// as <c>PlayerAvatar</c> builds them (shoulder 0.32 / 1.5, elbow 0.42 below, hand 0.44 below that, hip 0.13 / 0.92, knee 0.46
/// below), the arm and leg angles of its gait (<see cref="HumanGait"/>) and of its work swing, and the surface of every part
/// against the boxes of the body. A tool without a carried pose rides with the hand, as it does in the game.
/// </summary>
public sealed class PeopleToolPoseTests
{
    private const float Deg = (float)(Math.PI / 180.0);

    private readonly record struct Pose(string Name, float Arm, float Elbow, float Out, float Leg, float Knee);

    public static TheoryData<string> CarriedHints
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (string held in PeopleTools.Hints)
            {
                if (held != NpcWorkTools.CrateSeat && held != NpcWorkTools.Bow) // the bow has a pose of its own
                {
                    data.Add(held);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(CarriedHints))]
    public void ATool_StaysOutOfTheLegTheBodyAndTheGround(string held)
    {
        var surface = new List<Vector3>();
        foreach (var part in PeopleToolTests.Drawn(held))
        {
            AddSurface(surface, part);
        }

        foreach (var pose in Poses())
        {
            foreach (var local in surface)
            {
                var at = InTheWorld(local, pose);
                Assert.True(at.Y > 0.05f, $"{held}, {pose}: {local} is in the ground ({at.Y:0.00})");
                string? hit = BodyPartAt(at, pose);
                Assert.True(hit == null, $"{held}, {pose}: {local} sticks in the {hit}");
            }
        }
    }

    [Fact]
    public void TheCalculation_FindsAToolThatDoesStickInTheLeg()
    {
        // The hand hangs 0.32 beside the middle and a little forward, the thigh ends at 0.24: 0.15 inwards is in it.
        var standing = new Pose("standing", 0f, -10f, 2f, 0f, 0f);
        Assert.Equal("thigh", BodyPartAt(InTheWorld(new Vector3(-0.15f, 0.05f, -0.1f), standing), standing));
        Assert.Null(BodyPartAt(InTheWorld(new Vector3(-0.07f, 0.05f, -0.1f), standing), standing));
    }

    /// <summary>The night watch's light sits at the lantern's glass (it used to hang at the elbow, 0.67 above it).</summary>
    [Fact]
    public void TheLanternsLight_SitsAtItsGlass()
    {
        var glass = PeopleToolTests.Drawn(NpcWorkTools.Lantern).First(p => p.Glow);
        foreach (var pose in Poses().Where(p => p.Name.StartsWith("standing", StringComparison.Ordinal)))
        {
            var at = InTheWorld(glass.Position, pose);
            Assert.True(Vector3.Distance(at, PeopleTools.LanternGlass) < 0.1f, $"{pose}: the glass is at {at}");
        }

        Assert.Contains("new Vector3(PeopleTools.LanternGlass.X, PeopleTools.LanternGlass.Y, PeopleTools.LanternGlass.Z)",
            ClientTestPaths.ScriptPartsText("NpcView"), StringComparison.Ordinal);
    }

    private static IEnumerable<Pose> Poses()
    {
        foreach (float armOut in new[] { 2f, 6f }) // the least and the most of GaitStyle.ArmOut
        {
            foreach (float bent in new[] { 0f, 1f }) // the knees bend while the standing pose comes in (RestPose)
            {
                yield return new Pose("standing", 0f, -HumanGait.Elbow(0f, 0f, 0f, 0f), armOut, bent * RestPose.Thigh, bent * RestPose.Knee);
                yield return new Pose("standing, bent", 0f, -HumanGait.Elbow(0f, 0f, 0f, 8f), armOut, bent * RestPose.Thigh, bent * RestPose.Knee);
            }

            // The free leg of the idle weight shift (PlayerAvatar.StandBody).
            yield return new Pose("standing at ease", 0f, -HumanGait.Elbow(0f, 0f, 0f, 4f), armOut, RestPose.Thigh - 3f, RestPose.Knee + 9f);

            foreach (var (moving, run) in new[] { (0.1f, 0f), (0.4f, 0f), (1f, 0f), (1f, 1f) })
            {
                float amp = 2f + (38f * moving);
                foreach (float swing in new[] { 0.66f, 1.4f }) // the smallest and the largest arm swing of a look
                {
                    for (int i = 0; i < 16; i++)
                    {
                        float p = i / 16f;
                        float arm = (amp * swing * HumanGait.Hip(p - 0.03f)) - (2f * moving);
                        yield return new Pose($"walking {moving}/{run}", arm, -HumanGait.Elbow(-arm / (amp * swing), moving, run, 4f),
                            armOut * (1f - (0.5f * run)), amp * HumanGait.Hip(p + 0.5f), HumanGait.Knee(p + 0.5f, moving, run));
                    }
                }
            }

            for (int i = 0; i <= 42; i++) // PlayerAvatar.PoseSwing
            {
                float c = i / 42f, eased = c * c * (3f - (2f * c));
                yield return new Pose("swinging", -115f + (145f * eased), -(20f + (45f * (float)Math.Sin(c * Math.PI))), armOut, RestPose.Thigh, RestPose.Knee);
            }
        }
    }

    private static Vector3 InTheWorld(Vector3 local, Pose pose)
    {
        var v = local + new Vector3(0f, -0.1f, 0.06f) + new Vector3(0f, -0.44f, 0f); // held → hand → elbow
        v = AboutX(v, pose.Elbow) + new Vector3(0f, -0.42f, 0f);
        float s = (float)Math.Sin(pose.Out * Deg), c = (float)Math.Cos(pose.Out * Deg);
        v = new Vector3((c * v.X) - (s * v.Y), (s * v.X) + (c * v.Y), v.Z);
        return AboutX(v, pose.Arm) + new Vector3(0.32f, 1.5f, 0f);
    }

    private static string? BodyPartAt(Vector3 at, Pose pose)
    {
        if (Inside(at, new Vector3(0f, 0.98f, 0f), new Vector3(0.46f, 0.20f, 0.26f))
            || Inside(at, new Vector3(0f, 1.18f, 0f), new Vector3(0.46f, 0.26f, 0.26f))
            || Inside(at, new Vector3(0f, 1.45f, 0f), new Vector3(0.58f, 0.40f, 0.30f)))
        {
            return "body";
        }

        if (Inside(at, new Vector3(0f, 1.85f, 0f), new Vector3(0.40f, 0.40f, 0.40f)))
        {
            return "head";
        }

        var thigh = AboutX(at - new Vector3(0.13f, 0.92f, 0f), -pose.Leg);
        if (Inside(thigh, AvatarArmourFit.UpperLeg))
        {
            return "thigh";
        }

        var shin = AboutX(thigh + new Vector3(0f, 0.46f, 0f), -pose.Knee);
        return Inside(shin, AvatarArmourFit.LowerLeg) ? "shin" : Inside(shin, AvatarArmourFit.KneeJoint) ? "knee" : null;
    }

    private static bool Inside(Vector3 at, AvatarBox box)
        => Inside(at, new Vector3(box.X, box.Y, box.Z), new Vector3(box.Width, box.Height, box.Depth));

    private static bool Inside(Vector3 at, Vector3 centre, Vector3 size)
    {
        var d = Vector3.Abs(at - centre) - (size * 0.5f);
        return d.X < 0f && d.Y < 0f && d.Z < 0f;
    }

    // Unity's turn about x: a positive angle takes forward down and a hanging hand back.
    private static Vector3 AboutX(Vector3 v, float degrees)
    {
        float s = (float)Math.Sin(degrees * Deg), c = (float)Math.Cos(degrees * Deg);
        return new Vector3(v.X, (c * v.Y) - (s * v.Z), (s * v.Y) + (c * v.Z));
    }

    /// <summary>Points on the part's box, at most 4 cm apart.</summary>
    private static void AddSurface(List<Vector3> into, HeldItemShapes.Part part)
    {
        int nx = Steps(part.Size.X), ny = Steps(part.Size.Y), nz = Steps(part.Size.Z);
        for (int x = 0; x <= nx; x++)
        {
            for (int y = 0; y <= ny; y++)
            {
                for (int z = 0; z <= nz; z++)
                {
                    if (x == 0 || x == nx || y == 0 || y == ny || z == 0 || z == nz)
                    {
                        into.Add(part.Position + (part.Size * new Vector3(((float)x / nx) - 0.5f, ((float)y / ny) - 0.5f, ((float)z / nz) - 0.5f)));
                    }
                }
            }
        }
    }

    private static int Steps(float side) => Math.Max(1, (int)Math.Ceiling(side / 0.04f));
}
