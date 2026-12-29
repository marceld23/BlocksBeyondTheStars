// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Client.People;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The driver in the standard vehicles (#4771). The figure stands in the middle of the seat's cell with its walk going on while the vehicle
/// moves, now and then in the air (a hop, a step in the ground) or with something in the right hand: no part of it may be inside a block in any of those poses, the steering bar must be in reach, and the view ahead must be free.
/// </summary>
public sealed class VehicleDriverTests
{
    private const string Speeder = "speeder", Boat = VehicleVoxels.BoatKind, Guardian = VehicleVoxels.GuardianSpeederKind;

    /// <summary>The hand hangs this far below the elbow, and its middle a little below that (PlayerAvatar.AddArm).</summary>
    private const float HandDrop = -0.44f, HandMiddle = -0.06f;

    /// <summary>The driver's feet in the frame of the hull box: the mesh offsets of SpeederView, turned around.</summary>
    private static Vector3 Feet(string kind)
        => new(-VehicleHull.OffsetX, -(kind == Boat ? VehicleHull.BoatOffsetY : VehicleHull.SpeederOffsetY), -VehicleHull.OffsetZ);

    [Theory]
    [InlineData(Speeder)]
    [InlineData(Boat)]
    [InlineData(Guardian)]
    public void NoPartOfTheDriver_IsInsideTheVehicle_InAnyPose(string kind)
    {
        var cells = VehicleBlocksTests.Cells(kind);
        var feet = Matrix4x4.CreateTranslation(Feet(kind));
        var inside = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (name, box, pose) in Poses())
        {
            var place = pose * feet;
            foreach (var spot in Skin(box))
            {
                var p = Vector3.Transform(spot, place);
                if (name == "boot" && p.Y < Feet(kind).Y)
                {
                    continue; // a rolling foot presses into the floor by a finger, as it does on any ground
                }

                if (VehicleSolids.Contains(cells, p.X, p.Y, p.Z))
                {
                    inside.Add($"{name} in cell {(int)p.X} {(int)p.Y} {(int)p.Z}, micro {(int)(p.X * 8) % 8} {(int)(p.Y * 8) % 8} {(int)(p.Z * 8) % 8}");
                }
            }
        }

        Assert.True(inside.Count == 0, string.Join('\n', inside.Take(40)));
    }

    /// <summary>Points all over the outside of a box, closer together than half a micro cell of a form and two millimetres in from its
    /// faces: touching is not being inside.</summary>
    private static IEnumerable<Vector3> Skin(AvatarBox box)
    {
        const float step = 0.04f;
        box = new AvatarBox(box.X, box.Y, box.Z, box.Width - 0.004f, box.Height - 0.004f, box.Depth - 0.004f);
        int nx = (int)MathF.Ceiling(box.Width / step), ny = (int)MathF.Ceiling(box.Height / step), nz = (int)MathF.Ceiling(box.Depth / step);
        for (int i = 0; i < (nx + 1) * (ny + 1) * (nz + 1); i++)
        {
            int x = i % (nx + 1), y = i / (nx + 1) % (ny + 1), z = i / ((nx + 1) * (ny + 1));
            if (x == 0 || x == nx || y == 0 || y == ny || z == 0 || z == nz)
            {
                yield return new Vector3(box.X + (box.Width * (((float)x / nx) - 0.5f)), box.Y + (box.Height * (((float)y / ny) - 0.5f)),
                    box.Z + (box.Depth * (((float)z / nz) - 0.5f)));
            }
        }
    }

    /// <summary>Both hands reach the bar without a step: from the shoulder to the bar's end is no more than the whole arm with its
    /// hand.</summary>
    [Theory]
    [InlineData(Speeder)]
    [InlineData(Boat)]
    [InlineData(Guardian)]
    public void TheSteeringBar_IsInReachOfBothHands(string kind)
    {
        float arm = -(AvatarArmourFit.ElbowDrop + HandDrop + (2f * HandMiddle)) + 0.03f; // to the end of the hand's box
        var cells = VehicleBlocksTests.Cells(kind);
        Assert.Equal(kind == Boat ? VehicleForms.BoatHelm : VehicleForms.SteeringBar, ShapeCode.ShapeOf(cells.Shapes[new Vector3i(1, 1, 3)]));
        foreach (int side in new[] { -1, 1 })
        {
            var shoulder = Feet(kind) + new Vector3(side * AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY, 0f);
            var grip = new Vector3(1.5f + (side * 0.375f), kind == Boat ? 1.9f : 1.3f, 3.5f);
            Assert.True(VehicleSolids.Contains(cells, grip.X, grip.Y, grip.Z + 0.03f), $"no grip at {grip}");
            Assert.InRange(Vector3.Distance(shoulder, grip), 0.5f, arm + 0.1f); // the shoulders turn with the arms
        }
    }

    /// <summary>From the driver's eye nothing but the glass stands above the horizon, and the ground ahead shows from 9 degrees down.</summary>
    [Theory]
    [InlineData(Speeder)]
    [InlineData(Boat)]
    [InlineData(Guardian)]
    public void TheViewAhead_IsFree(string kind)
    {
        var eye = Feet(kind) + new Vector3(0f, 1.6f, 0f);
        var cells = VehicleBlocksTests.Cells(kind);
        for (int yaw = -60; yaw <= 60; yaw += 2)
        {
            for (int down = -10; down <= (Math.Abs(yaw) <= 20 ? 9 : 0); down++)
            {
                double y = yaw * Math.PI / 180.0, p = down * Math.PI / 180.0;
                var along = new Vector3((float)(Math.Sin(y) * Math.Cos(p)), -(float)Math.Sin(p), (float)(Math.Cos(y) * Math.Cos(p)));
                for (float t = 0.1f; t < 4f; t += 0.03f)
                {
                    var at = eye + (along * t);
                    bool glass = cells.Shapes.TryGetValue(new Vector3i((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y), (int)MathF.Floor(at.Z)), out int form)
                        && ShapeCode.ShapeOf(form) == VehicleForms.Windscreen;
                    Assert.False(!glass && VehicleSolids.Contains(cells, at.X, at.Y, at.Z), $"{kind}: something at {at}, yaw {yaw}, {down} down");
                }
            }
        }
    }

    /// <summary>The figure's boxes in the frame of its feet: standing, then through a whole stride from a walk to a full run, posed with the
    /// same curves as the figure itself (PlayerAvatar.Animate, WalkLimbs, PoseAnkles). Limbs are a centimetre thicker all round for the small
    /// turns of the hips and shoulders, which are left out here.</summary>
    private static IEnumerable<(string Name, AvatarBox Box, Matrix4x4 Pose)> Poses()
    {
        foreach (var hold in new[] { Hold.Nothing, Hold.Item, Hold.Holster })
        {
            foreach (var part in Pose(0f, 0f, 0f, 0f, hold).Concat(Pose(0f, 0f, 0f, 0f, hold, rest: true)).Concat(Pose(0f, 0f, 0f, 0f, hold, air: true)).Concat(Pose(1f, 1f, 0f, 0f, hold, air: true)))
            {
                yield return part;
            }

            foreach (var (moving, run) in new[] { (0.4f, 0f), (1f, 0f), (1f, 0.5f), (1f, 1f) })
            {
                for (int step = 0; step < 24; step++)
                {
                    foreach (var part in Pose(moving, run, step / 24f, 40f * moving, hold))
                    {
                        yield return part;
                    }
                }
            }
        }
    }

    /// <summary>What the right arm does: swing with the walk, carry the item of the hotbar, or reach to the hip to change it.</summary>
    private enum Hold
    {
        Nothing,
        Item,
        Holster,
    }

    private static IEnumerable<(string Name, AvatarBox Box, Matrix4x4 Pose)> Pose(float moving, float run, float phase, float swing,
        Hold hold, bool air = false, bool rest = false)
    {
        var gait = GaitStyle.Neutral;
        float drop = moving > 0f ? HumanGait.BodyDrop(phase, swing, HumanGait.LegLength, moving, run, gait.Bounce, 1f) : 0f;
        var root = Matrix4x4.CreateTranslation(0f, -drop, 0f);
        float lean = moving > 0f ? gait.Lean + (2f * moving) + (8f * run) : 0f;
        var upper = Matrix4x4.CreateRotationX(lean * MathF.PI / 180f, new Vector3(0f, 1.07f, 0f)) * root;
        yield return ("pelvis", AvatarArmourFit.Pelvis, root);
        yield return ("belly", AvatarArmourFit.Abdomen, upper);
        yield return ("chest", AvatarArmourFit.ChestPlate, upper);
        yield return ("pack", new AvatarBox(0f, 1.4f, -0.24f, 0.4f, 0.5f, 0.24f), upper);
        yield return ("head", new AvatarBox(0f, 1.85f, 0f, 0.44f, 0.44f, 0.44f), upper);
        foreach (int side in new[] { -1, 1 })
        {
            float p = side < 0 ? phase : phase + 0.5f;
            float hipTurn = air ? -38f : swing * HumanGait.Hip(p), fold = air ? 55f : HumanGait.Knee(p, moving, run); // in the air the knees come up
            if (rest)
            {
                (hipTurn, fold) = (RestPose.Thigh, RestPose.Knee); // the vehicle waits, its driver stands at ease
            }

            var hip = Turn(hipTurn) * Matrix4x4.CreateTranslation(side * AvatarArmourFit.HipX, AvatarArmourFit.HipY, 0f) * root;
            var knee = Turn(fold) * Matrix4x4.CreateTranslation(0f, AvatarArmourFit.KneeDrop, 0f) * hip;
            float level = air ? 22f : Math.Clamp(HumanGait.FootPitch(p, moving, run) - hipTurn - fold, -35f, 55f);
            var foot = Matrix4x4.CreateRotationX(level * MathF.PI / 180f, new Vector3(0f, -0.41f, 0f)) * knee;
            yield return ("thigh", Thicker(AvatarArmourFit.UpperLeg), hip);
            yield return ("shin", new AvatarBox(0f, -0.2f, 0f, 0.27f, 0.38f, 0.27f), knee);
            yield return ("boot", new AvatarBox(0f, -0.41f, 0.06f, 0.26f, 0.1f, 0.34f), foot); // the sole's last two centimetres may press into the floor

            float arm = (swing * HumanGait.Hip(p + 0.5f)) - (2f * moving);
            float bend = -HumanGait.Elbow(swing > 0f ? -arm / swing : 0f, moving, run, gait.ElbowRest);
            float outward = air ? 0f : side * gait.ArmOut * (1f - (0.5f * run)) * MathF.PI / 180f;
            if (air)
            {
                (arm, bend) = (-48f, -35f);
            }

            if (side > 0 && hold != Hold.Nothing)
            {
                (arm, bend) = hold == Hold.Item ? ((arm * 0.3f) - 12f, -48f) : (24f, -6f); // PlayerAvatar's carry and holster angles
            }

            var shoulder = Turn(arm) * Matrix4x4.CreateRotationZ(outward) * Matrix4x4.CreateTranslation(side * AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY, 0f) * upper;
            var elbow = Turn(bend) * Matrix4x4.CreateTranslation(0f, AvatarArmourFit.ElbowDrop, 0f) * shoulder;
            yield return ("upper arm", Thicker(AvatarArmourFit.UpperArm), shoulder);
            yield return ("forearm", Thicker(AvatarArmourFit.LowerArm), elbow);
            yield return ("hand", new AvatarBox(0f, HandDrop + HandMiddle, 0f, 0.22f, 0.18f, 0.22f), elbow);
        }
    }

    private static AvatarBox Thicker(AvatarBox box) => new(box.X, box.Y, box.Z, box.Width + 0.02f, box.Height, box.Depth + 0.02f);

    /// <summary>A joint's turn as the figure writes it: a negative angle brings the limb forward.</summary>
    private static Matrix4x4 Turn(float degrees) => Matrix4x4.CreateRotationX(degrees * MathF.PI / 180f);
}
