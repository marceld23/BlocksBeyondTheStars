// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Floating;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The floating items (#4928) as the player sees them, measured instead of looked at: a weapon is an open frame that leaves the crosshair
/// free and hides next to nothing, a tool stays low at the right, and on a figure the stones are seen from behind without covering the
/// crosshair in any of the three views.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class FloatViewTests
{
    private static readonly float HalfView = MathF.Tan(30f * MathF.PI / 180f); // 60 degrees up and down: the view everything is scaled to

    public static TheoryData<string> Weapons => new TheoryData<string> { "aquaris_ring", "aquaris_triangle" };

    public static TheoryData<string> Tools => new TheoryData<string> { "aquaris_drill", "aquaris_pump", "aquaris_scanner" };

    public static TheoryData<string, ThirdPersonView> FigureViews
    {
        get
        {
            var all = new TheoryData<string, ThirdPersonView>();
            foreach (string item in new[] { "aquaris_ring", "aquaris_triangle", "aquaris_drill", "aquaris_pump", "aquaris_scanner" })
            {
                foreach (ThirdPersonView view in Enum.GetValues<ThirdPersonView>())
                {
                    all.Add(item, view);
                }
            }

            return all;
        }
    }

    private static Quaternion Euler(float pitch, float yaw)
        => Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw * MathF.PI / 180f) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch * MathF.PI / 180f);

    /// <summary>The stones as <c>FloatStones</c> places them, from the frame the place is given in.</summary>
    private static List<OrientedBox> Boxes(FloatMotion motion, FloatPlace place, float share = 1f, float look = 0f)
    {
        var turn = Euler(place.Pitch + look, place.Yaw);
        return Enumerable.Range(0, motion.Pattern.Stones.Count).Select(i =>
        {
            var pose = motion.Pose(i, 1f);
            return new OrientedBox((place.At + Vector3.Transform((motion.Middle + pose.At) * place.Scale, turn)) * share,
                motion.Pattern.Stones[i].Size * (0.5f * place.Scale * share), turn * pose.Turn);
        }).ToList();
    }

    private static IEnumerable<Vector3> Corners(OrientedBox b)
    {
        for (int i = 0; i < 8; i++)
        {
            yield return b.Centre + Vector3.Transform(b.Half * new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) / 2) - 1), b.Turn);
        }
    }

    /// <summary>The smallest angle between a line of sight and a box, by points all over the faces.</summary>
    private static float Free(IEnumerable<OrientedBox> boxes, Vector3 eye, Vector3 along)
    {
        float best = 180f;
        foreach (var b in boxes)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                for (int i = 0; i <= 4; i++)
                {
                    for (int j = 0; j <= 4; j++)
                    {
                        float u = (i / 2f) - 1f, v = (j / 2f) - 1f;
                        foreach (float w in new[] { -1f, 1f })
                        {
                            var p = axis == 0 ? new Vector3(w, u, v) : axis == 1 ? new Vector3(u, w, v) : new Vector3(u, v, w);
                            var to = Vector3.Normalize(b.Centre + Vector3.Transform(b.Half * p, b.Turn) - eye);
                            best = MathF.Min(best, MathF.Acos(Math.Clamp(Vector3.Dot(to, along), -1f, 1f)) * 180f / MathF.PI);
                        }
                    }
                }
            }
        }

        return best;
    }

    /// <summary>The share of a screen of <paramref name="aspect"/> that the boxes cover.</summary>
    private static float Covered(List<OrientedBox> boxes, float aspect)
    {
        const int rows = 120;
        int columns = (int)(rows * aspect), hit = 0;
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                var ray = new Vector3((((x + 0.5f) / columns) - 0.5f) * 2f * HalfView * aspect, (((y + 0.5f) / rows) - 0.5f) * 2f * HalfView, 1f) * 3f;
                hit += boxes.Any(b => b.Blocks(Vector3.Zero, ray)) ? 1 : 0;
            }
        }

        return hit / (float)(rows * columns);
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void AWeapon_IsAnOpenFrame_RoundAFreeCrosshair(string item)
    {
        var motion = FloatMotionTests.Motion(item);
        motion.Step(0.01f, calm: false);
        var rest = Boxes(motion, FloatPlaces.InView(motion.Pattern, 0f));
        Assert.True(Free(rest, Vector3.Zero, Vector3.UnitZ) >= 15f, $"{item}: only {Free(rest, Vector3.Zero, Vector3.UnitZ)} degrees are free");
        foreach (float aspect in new[] { 16f / 10f, 4f / 3f, 20f / 9f })
        {
            float covered = Covered(rest, aspect);
            Assert.InRange(covered, 0.004f, 0.025f);
            Assert.All(rest.SelectMany(Corners), p => Assert.True(MathF.Abs(p.X / p.Z) < HalfView * aspect && MathF.Abs(p.Y / p.Z) < HalfView, $"{item}: a stone leaves the screen"));
        }

        motion.Fire();
        for (int i = 0; i < 20; i++)
        {
            motion.Step(1f / 60f, calm: false);
            var used = Boxes(motion, FloatPlaces.InView(motion.Pattern, motion.Forward));
            Assert.True(Free(used, Vector3.Zero, Vector3.UnitZ) >= 13f, $"{item}: {Free(used, Vector3.Zero, Vector3.UnitZ)} degrees while it shoots");
            Assert.All(used.SelectMany(Corners), p => Assert.True(p.Z > 0.5f));
        }
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void ATool_StaysLowAtTheRight_ClearOfTheCrosshairAndTheQuickBar(string item)
    {
        var motion = FloatMotionTests.Motion(item);
        for (int i = 0; i < 90; i++)
        {
            if (i > 20)
            {
                motion.Work(0.2f);
            }

            motion.Step(1f / 60f, calm: false);
            var boxes = Boxes(motion, FloatPlaces.InView(motion.Pattern, motion.Forward));
            Assert.True(Free(boxes, Vector3.Zero, Vector3.UnitZ) >= 6f, $"{item}: {Free(boxes, Vector3.Zero, Vector3.UnitZ)} degrees");
            Assert.All(boxes.SelectMany(Corners), p =>
            {
                Assert.InRange(p.X / p.Z / HalfView, 0f, 4f / 3f);      // the right half, whole on the narrowest screen
                Assert.InRange(p.Y / p.Z / HalfView, -0.80f, 0f);       // over the quick bar, which is the lowest tenth
            });
            if (i % 30 == 0)
            {
                Assert.InRange(Covered(boxes, 16f / 10f), 0.004f, 0.03f);
            }
        }
    }

    [Theory]
    [InlineData("aquaris_ring")]
    [InlineData("aquaris_triangle")]
    [InlineData("aquaris_drill")]
    public void BeforeAWall_TheStonesShrinkTowardTheEye_AndLookTheSame(string item)
    {
        var motion = FloatMotionTests.Motion(item);
        motion.Step(0.01f, calm: false);
        var place = FloatPlaces.InView(motion.Pattern, 0f);
        var open = Boxes(motion, place).SelectMany(Corners).ToList();
        foreach (float wall in new[] { 5f, 0.8f, 0.6f, 0.35f })
        {
            float share = 1f;
            for (int probe = 0; probe < FloatPlaces.Probes; probe++)
            {
                var end = FloatPlaces.ProbeEnd(motion.Pattern, place, probe);
                share = MathF.Min(share, FloatPlaces.ShareBefore(wall / end.Z * end.Length(), end.Length())); // a flat wall across the view
            }

            Assert.Equal(wall > 1f, share == 1f);
            var near = Boxes(motion, place, share).SelectMany(Corners).ToList();
            for (int i = 0; i < near.Count; i++)
            {
                Assert.InRange(near[i].Z, 0.1f, wall);                                                     // before the wall, behind the near plane
                Assert.True(Vector2.Distance(new Vector2(near[i].X, near[i].Y) / near[i].Z, new Vector2(open[i].X, open[i].Y) / open[i].Z) < 1e-3f);
            }
        }
    }

    // ── on a figure ──────────────────────────────────────────────────────────────────────────

    private static readonly OrientedBox[] Body =
    {
        new OrientedBox(new Vector3(0f, 1.64f, 0f), new Vector3(0.23f), Quaternion.Identity),                      // the head
        new OrientedBox(new Vector3(0f, 1.10f, 0f), new Vector3(0.28f, 0.32f, 0.16f), Quaternion.Identity),         // the body
        new OrientedBox(new Vector3(-0.37f, 1.10f, 0f), new Vector3(0.09f, 0.34f, 0.10f), Quaternion.Identity),     // the arms
        new OrientedBox(new Vector3(0.37f, 1.10f, 0f), new Vector3(0.09f, 0.34f, 0.10f), Quaternion.Identity),
    };

    [Theory]
    [MemberData(nameof(FigureViews))]
    public void OnTheOwnFigure_TheStonesAreSeen_AndTheCrosshairIsFree_AtEveryPitch(string item, ThirdPersonView view)
    {
        var motion = FloatMotionTests.Motion(item, figure: true);
        motion.Step(0.01f, calm: false);
        var place = FloatPlaces.OnFigure(FloatBody.Free, view == ThirdPersonView.Shoulder, narrow: false)!.Value;
        for (float pitch = -40f; pitch <= 60f; pitch += 5f)
        {
            var eye = ThirdPersonRig.Eye(view, pitch);
            float p = pitch * MathF.PI / 180f;
            var boxes = Boxes(motion, place, look: pitch);
            float free = Free(boxes, eye, new Vector3(0f, -MathF.Sin(p), MathF.Cos(p)));
            Assert.True(free >= 1f, $"{item} in {view}, pitch {pitch}: only {free} degrees beside the crosshair");
            Assert.All(boxes, b => Assert.All(Body, part => Assert.True(b.Gap(part) > 0.02f, $"{item} in {view}, pitch {pitch}: a stone is in the body")));
            int seen = boxes.Count(b => !Body.Any(part => part.Blocks(eye, b.Centre)));
            Assert.True(seen >= boxes.Count * 0.75f, $"{item} in {view}, pitch {pitch}: only {seen} of {boxes.Count} stones are seen");
        }
    }

    [Theory]
    [InlineData(FloatBody.Free, true)]
    [InlineData(FloatBody.Busy, false)]
    public void InANarrowPlace_AndWhileTheFigureIsBusy_TheStonesStayInItsColumn(FloatBody body, bool narrow)
    {
        foreach (string item in FloatMotionTests.Held.Select(r => (string)r[0]))
        {
            var motion = FloatMotionTests.Motion(item, figure: true);
            foreach (bool overShoulder in new[] { false, true })
            {
                var place = FloatPlaces.OnFigure(body, overShoulder, narrow)!.Value;
                var boxes = Boxes(motion, place);
                Assert.All(boxes.SelectMany(Corners), p => Assert.True(MathF.Abs(p.X) < 0.62f && p.Z < 0.75f && p.Y < 2.12f, $"{item}: {p}"));
                Assert.All(boxes, b => Assert.All(Body, part => Assert.True(b.Gap(part) > 0f, $"{item}: a stone is in the body")));
            }
        }

        Assert.Null(FloatPlaces.OnFigure(FloatBody.Away, false, false));
    }
}
