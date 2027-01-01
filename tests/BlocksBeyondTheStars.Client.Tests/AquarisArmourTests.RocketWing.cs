// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Aquaris;
using BlocksBeyondTheStars.Client.People;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The same figure under the open sail of the rocket hang glider (#4919), from nearly upright to lying flat: neither a plate of the
/// stone armour nor the suited figure itself reaches into the sail, the keel, the struts or the bar. The 0.3 s in which the wing unfolds
/// over the back are not measured.</summary>
public sealed partial class AquarisArmourTests
{
    private static Matrix4x4 Roll(float degrees) => Matrix4x4.CreateRotationZ(degrees * MathF.PI / 180f);

    /// <summary>The open wing as <c>PlayerAvatar.Wing.cs</c> builds it, in the frame of a figure tilted by <paramref name="tilt"/>.</summary>
    private static IEnumerable<(string Name, OrientedBox Box)> OpenRocketWing(float tilt)
    {
        var root = RocketWingPose.Root;
        var level = Pitch(-tilt) * Shift(root.X, root.Y, root.Z);
        float lift = RocketWingPose.SailLift, span = RocketWingPose.SailSpan, depth = RocketWingPose.SailDepth;
        var bar = RocketWingPose.Bar;
        yield return ("keel", Put(new AvatarBox(0f, lift + 0.02f, 0.02f, 0.05f, 0.05f, 0.95f), level));
        yield return ("bar", Put(new AvatarBox(bar.X, bar.Y, bar.Z, RocketWingPose.BarHalfWidth * 2f, 0.04f, 0.04f), level));
        foreach (float side in new[] { -1f, 1f })
        {
            foreach (float tip in new[] { 6.5f, 8f, 9.5f }) // its flutter
            {
                var wing = Roll(side * tip) * Matrix4x4.CreateRotationY(side * RocketWingPose.Sweep * MathF.PI / 180f) * Shift(side * 0.05f, lift, 0f) * level;
                float middle = side * ((span * 0.5f) + 0.06f);
                yield return ("sail", Put(new AvatarBox(middle, 0f, -0.02f, span, 0.025f, depth), wing));
                yield return ("spar", Put(new AvatarBox(middle, 0.012f, (depth * 0.5f) - 0.02f, span, 0.035f, 0.035f), wing));
            }

            var (top, foot) = RocketWingPose.Strut(side);
            yield return ("strut", StrutBox(top, foot, level));
        }
    }

    private static OrientedBox StrutBox(Vector3 top, Vector3 foot, Matrix4x4 level)
    {
        var along = Vector3.Normalize(top - foot);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(Vector3.UnitY, along)), MathF.Acos(along.Y));
        return new OrientedBox(Vector3.Transform((top + foot) * 0.5f, level), new Vector3(0.03f, (top - foot).Length(), 0.03f) * 0.5f,
            Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateFromQuaternion(turn) * level));
    }

    /// <summary>The joints of a figure that flies: the head looks ahead, the legs trail and sway, the hands are on the bar — or the right one
    /// has an item and stays behind it.</summary>
    private static Matrix4x4 Flying(ArmourJoint joint, float tilt, float sway, bool item)
    {
        bool left = joint is ArmourJoint.ArmLeft or ArmourJoint.ForearmLeft;
        switch (joint)
        {
            case ArmourJoint.Head:
                return Shift(0f, HeadY - HeadLimits.NeckY, -HeadLimits.NeckZ) * Pitch(HeadLimits.Pitch(RocketWingPose.HeadLift(tilt), HeadStance.Upright))
                    * Shift(0f, HeadLimits.NeckY, HeadLimits.NeckZ);
            case ArmourJoint.ArmLeft or ArmourJoint.ArmRight or ArmourJoint.ForearmLeft or ArmourJoint.ForearmRight:
                float side = left ? -1f : 1f;
                var arm = item && !left ? RocketWingPose.ItemArm : RocketWingPose.Arm(side, tilt);
                var upper = Matrix4x4.CreateFromQuaternion(arm.Shoulder) * Shift(side * AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY, 0f);
                return joint is ArmourJoint.ArmLeft or ArmourJoint.ArmRight ? upper : Pitch(arm.Elbow) * Shift(0f, AvatarArmourFit.ElbowDrop, 0f) * upper;
            default:
                return Frame(joint, new Pose(LegL: 14f + sway, LegR: 14f - sway, KneeL: 18f, KneeR: 18f, AnkleL: 22f, AnkleR: 22f));
        }
    }

    /// <summary>The suit under the plates, as far as it can meet the wing.</summary>
    private static IEnumerable<(string Name, OrientedBox Box)> FlyingBody(Func<ArmourJoint, Matrix4x4> frame)
    {
        yield return ("pelvis", Put(AvatarArmourFit.Pelvis));
        yield return ("abdomen", Put(AvatarArmourFit.Abdomen));
        yield return ("chest", Put(AvatarArmourFit.Chest));
        yield return ("helmet", Put(new AvatarBox(0f, 0.04f * AquarisArmour.HeadSize, 0f, 0.534f, 0.6f, 0.54f), frame(ArmourJoint.Head)));
        yield return ("lamp", Put(new AvatarBox(0.322f, 0.074f, 0.138f, 0.101f, 0.101f, 0.12f), frame(ArmourJoint.Head)));
        foreach (float side in new[] { -1f, 1f })
        {
            yield return ("shoulder block", Put(ShoulderBlock(side)));
            yield return ("upper arm", Put(AvatarArmourFit.UpperArm, frame(side < 0f ? ArmourJoint.ArmLeft : ArmourJoint.ArmRight)));
            yield return ("forearm", Put(AvatarArmourFit.LowerArm, frame(side < 0f ? ArmourJoint.ForearmLeft : ArmourJoint.ForearmRight)));
            yield return ("thigh", Put(AvatarArmourFit.UpperLeg, frame(side < 0f ? ArmourJoint.ThighLeft : ArmourJoint.ThighRight)));
        }
    }

    /// <summary>Everything that comes nearer than 1 cm, with the nearest it comes.</summary>
    private static Dictionary<string, (float Gap, string Where)> Nearest(Func<float, IEnumerable<(string Name, OrientedBox Box)>> wingAt)
    {
        var closest = new Dictionary<string, (float Gap, string Where)>();
        for (float tilt = RocketWingPose.RestTilt; tilt <= RocketWingPose.FullTilt; tilt += 3f)
        {
            var wing = wingAt(tilt).ToList();
            foreach (var (sway, item) in new[] { (-4f, false), (4f, false), (0f, true) })
            {
                Matrix4x4 At(ArmourJoint joint) => Flying(joint, tilt, sway, item);
                var figure = PlatesAt(At, DeepestBreath).Select(p => ("plate " + p.Name, p.Box)).Concat(FlyingBody(At)).ToList();
                foreach (var (part, box) in wing)
                {
                    foreach (var (name, b) in figure)
                    {
                        if (part == "bar" && name == "forearm")
                        {
                            continue; // its hand is on the bar
                        }

                        float gap = box.Gap(b);
                        string key = $"{part} - {name}";
                        if (gap < 0.01f && (!closest.TryGetValue(key, out var so) || gap < so.Gap))
                        {
                            closest[key] = (gap, $"{tilt:0} degrees{(item ? ", an item in hand" : string.Empty)}");
                        }
                    }
                }
            }
        }

        return closest;
    }

    private static string Told(Dictionary<string, (float Gap, string Where)> closest)
        => string.Join("\n", closest.OrderBy(c => c.Value.Gap).Select(c => $"{c.Key}: {c.Value.Gap * 100f:0.0} cm at {c.Value.Where}"));

    [Fact]
    public void NothingReachesIntoTheOpenRocketWing_HoweverFarTheBodyLies()
    {
        var closest = Nearest(OpenRocketWing);
        Assert.True(closest.Count == 0, Told(closest));
        string wing = Script("PlayerAvatar.Wing.cs");
        Assert.Contains("var ends = RocketWingPose.Strut(side);", wing); // the measured places are the drawn ones
        Assert.Contains("full ? RocketWingPose.ItemArm : RocketWingPose.Arm(1f, _swimTilt);", wing);
    }
}
