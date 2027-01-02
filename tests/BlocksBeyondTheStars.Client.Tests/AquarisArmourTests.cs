// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Aquaris;
using BlocksBeyondTheStars.Client.Feel;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The plates of the Aquaris armour on the player figure (#4930), by calculation: how many there are, that each hovers about 3 cm off the
/// suit, and that none reaches into another plate or into anything else a figure wears — at rest, walking, running and sitting. The boxes of
/// the other gear are the ones <c>PlayerAvatar.cs</c> draws. The Unity side is guarded as source text.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed partial class AquarisArmourTests
{
    private const float HeadY = 1.86f;
    private const double DeepestBreath = AquarisArmour.BreathSeconds / 2.0;

    private static readonly ArmourJoint[] Joints = Enum.GetValues<ArmourJoint>();

    /// <summary>The limbs' pitches in degrees, as the figure turns them: negative is forward, a knee bends with positive ones.</summary>
    private readonly record struct Pose(float ArmL = 0f, float ArmR = 0f, float ElbowL = 0f, float ElbowR = 0f, float LegL = 0f, float LegR = 0f,
        float KneeL = 0f, float KneeR = 0f, float AnkleL = 0f, float AnkleR = 0f, float ArmOut = 0f);

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static Matrix4x4 Pitch(float degrees) => Matrix4x4.CreateRotationX(degrees * MathF.PI / 180f);

    private static Matrix4x4 Shift(float x, float y, float z) => Matrix4x4.CreateTranslation(x, y, z);

    /// <summary>The frame of a joint in the figure's.</summary>
    private static Matrix4x4 Frame(ArmourJoint joint, Pose p)
    {
        bool left = joint is ArmourJoint.ArmLeft or ArmourJoint.ForearmLeft or ArmourJoint.ThighLeft or ArmourJoint.ShinLeft or ArmourJoint.FootLeft;
        float side = left ? -1f : 1f;
        var arm = Pitch(left ? p.ArmL : p.ArmR) * Matrix4x4.CreateRotationZ(side * p.ArmOut * MathF.PI / 180f)
            * Shift(side * AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY, 0f);
        var thigh = Pitch(left ? p.LegL : p.LegR) * Shift(side * AvatarArmourFit.HipX, AvatarArmourFit.HipY, 0f);
        var shin = Pitch(left ? p.KneeL : p.KneeR) * Shift(0f, AvatarArmourFit.KneeDrop, 0f) * thigh;
        return joint switch
        {
            ArmourJoint.Head => Shift(0f, HeadY, 0f),
            ArmourJoint.Chest => Matrix4x4.Identity,
            ArmourJoint.ArmLeft or ArmourJoint.ArmRight => arm,
            ArmourJoint.ForearmLeft or ArmourJoint.ForearmRight => Pitch(left ? p.ElbowL : p.ElbowR) * Shift(0f, AvatarArmourFit.ElbowDrop, 0f) * arm,
            ArmourJoint.ThighLeft or ArmourJoint.ThighRight => thigh,
            ArmourJoint.ShinLeft or ArmourJoint.ShinRight => shin,
            _ => Shift(0f, 0.41f, 0f) * Pitch(left ? p.AnkleL : p.AnkleR) * Shift(0f, -0.41f, 0f) * shin, // about the bottom of the shin
        };
    }

    private static OrientedBox Put(AvatarBox b, Matrix4x4 frame)
        => new(Vector3.Transform(new Vector3(b.X, b.Y, b.Z), frame), new Vector3(b.Width, b.Height, b.Depth) * 0.5f, Quaternion.CreateFromRotationMatrix(frame));

    private static OrientedBox Put(AvatarBox b) => Put(b, Matrix4x4.Identity);

    /// <summary>Every plate of a figure in <paramref name="pose"/>, <paramref name="seconds"/> into the breathing.</summary>
    private static List<(string Name, ArmourJoint Joint, OrientedBox Box)> Plates(Pose pose, double seconds) => PlatesAt(joint => Frame(joint, pose), seconds);

    private static List<(string Name, ArmourJoint Joint, OrientedBox Box)> PlatesAt(Func<ArmourJoint, Matrix4x4> frame, double seconds)
    {
        var all = new List<(string, ArmourJoint, OrientedBox)>();
        int i = 0;
        foreach (var plate in AquarisArmour.Plates)
        {
            var m = AquarisArmour.Middle(plate.Joint);
            var k = AquarisArmour.Stretch(plate.Joint, seconds);
            var b = plate.Box;
            var breathed = new AvatarBox(m.X + ((b.X - m.X) * k.X), m.Y + ((b.Y - m.Y) * k.Y), m.Z + ((b.Z - m.Z) * k.Z), b.Width * k.X, b.Height * k.Y, b.Depth * k.Z);
            all.Add(($"{plate.Joint} {i++}", plate.Joint, Put(breathed, frame(plate.Joint))));
        }

        return all;
    }

    /// <summary>A box of the head's own units (a cube of 1) in metres, in the figure's frame.</summary>
    private static OrientedBox OnHead(float x, float y, float z, float w, float h, float d)
    {
        const float S = AquarisArmour.HeadSize;
        return Put(new AvatarBox(x * S, (y * S) + HeadY, z * S, w * S, h * S, d * S));
    }

    /// <summary>The suited figure itself, standing.</summary>
    private static IEnumerable<(string Name, OrientedBox Box)> Body()
    {
        yield return ("pelvis", Put(AvatarArmourFit.Pelvis));
        yield return ("abdomen", Put(AvatarArmourFit.Abdomen));
        yield return ("chest", Put(AvatarArmourFit.Chest));
        yield return ("collar", Put(new AvatarBox(0f, 1.645f, 0f, 0.32f, 0.11f, 0.32f)));
        yield return ("helmet top", OnHead(0f, 0.56f, 0f, 1.16f, 0.16f, 1.16f));
        yield return ("helmet back", OnHead(0f, 0.04f, -0.55f, 1.16f, 1.2f, 0.14f));
        yield return ("helmet left", OnHead(-0.55f, 0.04f, 0.03f, 0.14f, 1.2f, 1.1f));
        yield return ("helmet right", OnHead(0.55f, 0.04f, 0.03f, 0.14f, 1.2f, 1.1f));
        yield return ("helmet chin", OnHead(0f, -0.56f, 0.03f, 1.16f, 0.14f, 1.1f));
        yield return ("visor", OnHead(0f, 0.36f, 0.52f, 1.0f, 0.3f, 0.12f));
        foreach (float side in new[] { -1f, 1f })
        {
            var cap = AvatarArmourFit.ShoulderCap;
            var c = new AvatarBox(-side * cap.X, cap.Y, cap.Z, cap.Width, cap.Height, cap.Depth);
            float x = side * AvatarArmourFit.ShoulderX, elbow = AvatarArmourFit.ShoulderY + AvatarArmourFit.ElbowDrop;
            yield return ("shoulder block", Put(ShoulderBlock(side))); // drawn in place of the cap under a chest piece
            yield return ("shoulder cap", Put(c.From(x, AvatarArmourFit.ShoulderY)));
            yield return ("upper arm", Put(AvatarArmourFit.UpperArm.From(x, AvatarArmourFit.ShoulderY)));
            yield return ("forearm", Put(AvatarArmourFit.LowerArm.From(x, elbow)));
            yield return ("elbow", Put(AvatarArmourFit.ElbowJoint.From(x, elbow)));
            yield return ("hand", Put(new AvatarBox(x, elbow - 0.50f, 0f, 0.2f, 0.16f, 0.2f)));
            float hip = side * AvatarArmourFit.HipX, knee = AvatarArmourFit.HipY + AvatarArmourFit.KneeDrop;
            yield return ("thigh", Put(AvatarArmourFit.UpperLeg.From(hip, AvatarArmourFit.HipY)));
            yield return ("shin", Put(AvatarArmourFit.LowerLeg.From(hip, knee)));
            yield return ("foot", Put(new AvatarBox(hip, knee - 0.44f, 0.06f, 0.24f, 0.12f, 0.32f)));
        }
    }

    private static AvatarBox ShoulderBlock(float side)
    {
        var s = AvatarArmourFit.Shoulder;
        return new AvatarBox(side * s.X, s.Y, s.Z, s.Width, s.Height, s.Depth);
    }

    /// <summary>What else the trunk and the head of a figure can wear, with the joint it hangs on.</summary>
    private static IEnumerable<(string Name, OrientedBox Box)> OtherGear()
    {
        yield return ("suit pack", Put(new AvatarBox(0f, 1.40f, -0.24f, 0.38f, 0.48f, 0.15f)));
        yield return ("suit tank", Put(new AvatarBox(0.09f, 1.42f, -0.33f, 0.10f, 0.34f, 0.06f)));
        yield return ("jetpack", Put(new AvatarBox(0f, 1.4f, -0.24f, 0.4f, 0.5f, 0.2f)));
        yield return ("tank", Put(new AvatarBox(0f, 1.42f, -0.22f, 0.22f, 0.56f, 0.18f)));
        yield return ("tank cap", Put(new AvatarBox(0f, 1.74f, -0.22f, 0.12f, 0.08f, 0.12f)));
        yield return ("glider pack", Put(new AvatarBox(0f, 1.40f, -0.23f, 0.34f, 0.48f, 0.12f)));
        yield return ("glider bundle", Put(new AvatarBox(0f, 1.42f, -0.31f, 0.30f, 0.40f, 0.06f)));
        yield return ("battery", Put(new AvatarBox(0.15f, 1.0f, 0.165f, 0.11f, 0.13f, 0.05f)));
        yield return ("battery light", Put(new AvatarBox(0.15f, 1.0f, 0.192f, 0.065f, 0.08f, 0.02f)));
        yield return ("lamp", OnHead(0.70f, 0.16f, 0.30f, 0.22f, 0.22f, 0.26f));
        foreach (float side in new[] { -1f, 1f })
        {
            yield return ("shoulder block", Put(ShoulderBlock(side)));
            yield return ("rocket pod", Put(new AvatarBox(side * 0.15f, 1.38f, -0.25f, 0.13f, 0.50f, 0.15f))); // the rocket hang glider, folded (#4919)
            yield return ("rocket nozzle", Put(new AvatarBox(side * 0.15f, 1.09f, -0.25f, 0.09f, 0.10f, 0.11f)));
            foreach (float tip in new[] { 5f, 8f, 11f }) // the open wing and its flutter
            {
                var wing = Matrix4x4.CreateRotationZ(side * tip * MathF.PI / 180f) * Shift(side * 0.10f, 1.56f, -0.31f);
                yield return ($"wing at {tip}", Put(new AvatarBox(side * 0.66f, 0f, -0.02f, 1.2f, 0.025f, 0.58f), wing));
                yield return ($"spar at {tip}", Put(new AvatarBox(side * 0.66f, 0.012f, 0.27f, 1.2f, 0.035f, 0.035f), wing));
            }
        }
    }

    /// <summary>Standing, a walk and a sprint through a whole stride with the figure's own gait, and sitting.</summary>
    private static IEnumerable<(string Name, Pose Pose)> Poses()
    {
        yield return ("standing", default);
        yield return ("sitting", new Pose(LegL: -90f, LegR: -90f, KneeL: 90f, KneeR: 90f, ArmL: -20f, ArmR: -20f, ElbowL: -40f, ElbowR: -40f));
        foreach (var (name, swing, moving, run) in new[] { ("walking", 30f, 1f, 0f), ("running", 45f, 1f, 1f) })
        {
            for (int i = 0; i < 40; i++)
            {
                float l = i / 40f, r = l + 0.5f;
                float legL = swing * HumanGait.Hip(l), legR = swing * HumanGait.Hip(r), kneeL = HumanGait.Knee(l, moving, run), kneeR = HumanGait.Knee(r, moving, run);
                float armL = (swing * HumanGait.Hip(r - 0.03f)) - 2f, armR = (swing * HumanGait.Hip(l - 0.03f)) - 2f;
                yield return ($"{name} {l:0.000}", new Pose(armL, armR,
                    -HumanGait.Elbow(-armL / swing, moving, run, 3f), -HumanGait.Elbow(-armR / swing, moving, run, 3f), legL, legR, kneeL, kneeR,
                    Math.Clamp(HumanGait.FootPitch(l, moving, run) - legL - kneeL, -35f, 55f), Math.Clamp(HumanGait.FootPitch(r, moving, run) - legR - kneeR, -35f, 55f),
                    4f * (1f - (0.5f * run))));
            }
        }
    }

    [Fact]
    public void TheArmourHas51Plates_OnTwelveJoints()
    {
        int On(params ArmourJoint[] joints) => AquarisArmour.Plates.Count(p => joints.Contains(p.Joint));
        Assert.Equal(7, On(ArmourJoint.Head));
        Assert.Equal(28, On(ArmourJoint.Chest, ArmourJoint.ArmLeft, ArmourJoint.ArmRight, ArmourJoint.ForearmLeft, ArmourJoint.ForearmRight));
        Assert.Equal(10, On(ArmourJoint.ThighLeft, ArmourJoint.ThighRight, ArmourJoint.ShinLeft, ArmourJoint.ShinRight));
        Assert.Equal(6, On(ArmourJoint.FootLeft, ArmourJoint.FootRight));
        Assert.Equal(51, AquarisArmour.Plates.Count);
        Assert.Equal(12, Joints.Length); // one draw each
        Assert.All(Joints, j => Assert.True(On(j) > 0, $"{j} has no plate"));
    }

    [Fact]
    public void EveryPlateHoversOffTheSuit_AboutThreeCentimetres()
    {
        var body = Body().ToList();
        foreach (var (name, _, box) in Plates(default, 0.0))
        {
            var (near, gap) = body.Select(b => (b.Name, box.Gap(b.Box))).MinBy(b => b.Item2);
            Assert.True(gap is >= 0.0245f and <= 0.065f, $"{name} is {gap * 100f:0.0} cm from the {near}");
        }
    }

    [Fact]
    public void NoPlateReachesIntoAnother_InAnyPose()
    {
        float closest = 1f;
        string where = string.Empty;
        foreach (var (pose, p) in Poses())
        {
            var plates = Plates(p, DeepestBreath);
            for (int i = 0; i < plates.Count; i++)
            {
                for (int j = i + 1; j < plates.Count; j++)
                {
                    float gap = plates[i].Box.Gap(plates[j].Box);
                    if (gap < closest)
                    {
                        (closest, where) = (gap, $"{pose}: {plates[i].Name} and {plates[j].Name}");
                    }
                }
            }
        }

        Assert.True(closest > 0.005f, $"{where}: {closest * 100f:0.00} cm");
    }

    [Fact]
    public void NoPlateReachesIntoOtherGear_InAnyPose()
    {
        float closest = 1f;
        string where = string.Empty;
        var gear = OtherGear().ToList();
        foreach (var (pose, p) in Poses())
        {
            foreach (var (name, _, box) in Plates(p, DeepestBreath))
            {
                foreach (var (other, b) in gear)
                {
                    float gap = box.Gap(b);
                    if (gap < closest)
                    {
                        (closest, where) = (gap, $"{pose}: {name} and the {other}");
                    }
                }
            }
        }

        Assert.True(closest > 0.005f, $"{where}: {closest * 100f:0.00} cm");
    }

    [Fact]
    public void TheArms_SwingPastThePlatesOfTheTrunk()
    {
        foreach (var (pose, p) in Poses())
        {
            var trunk = Plates(p, DeepestBreath).Where(b => b.Joint is ArmourJoint.Chest or ArmourJoint.Head).ToList();
            foreach (var (joint, limb) in new[]
                     {
                         (ArmourJoint.ArmLeft, AvatarArmourFit.UpperArm), (ArmourJoint.ArmRight, AvatarArmourFit.UpperArm),
                         (ArmourJoint.ForearmLeft, AvatarArmourFit.LowerArm), (ArmourJoint.ForearmRight, AvatarArmourFit.LowerArm),
                     })
            {
                var arm = Put(limb, Frame(joint, p));
                Assert.All(trunk, b => Assert.True(b.Box.Gap(arm) > 0.002f, $"{pose}: {b.Name} and the {joint}: {b.Box.Gap(arm) * 100f:0.00} cm"));
            }
        }
    }

    [Fact]
    public void TheForearmPlates_LeaveRoomForAGloveCuff()
    {
        foreach (var side in new[] { ArmourJoint.ForearmLeft, ArmourJoint.ForearmRight })
        {
            var cuff = Put(new AvatarBox(0f, -0.42f, 0f, 0.23f, 0.08f, 0.23f), Frame(side, default));
            Assert.All(Plates(default, DeepestBreath).Where(p => p.Joint == side), p => Assert.True(p.Box.Gap(cuff) > 0.01f, p.Name));
        }
    }

    [Fact]
    public void TheFaceStaysFree()
    {
        // Nothing before the face below the brow plate: the face's cube front is at 0.23, its features end at the brow.
        foreach (var plate in AquarisArmour.Plates.Where(p => p.Joint == ArmourJoint.Head && p.Box.Front > 0.24f))
        {
            Assert.True(plate.Box.Bottom > 0.20f, $"a plate reaches down to {plate.Box.Bottom}");
        }
    }

    [Fact]
    public void ABreathMovesThePlatesOutward_SixMillimetresInFourSeconds()
    {
        foreach (var joint in Joints)
        {
            Assert.Equal(Vector3.One, AquarisArmour.Stretch(joint, 0.0));
            Assert.True((AquarisArmour.Stretch(joint, AquarisArmour.BreathSeconds) - Vector3.One).Length() < 1e-4f);
            var of = AquarisArmour.Plates.Where(p => p.Joint == joint).ToList();
            float out0 = of.Max(p => p.Box.Front), m = AquarisArmour.Middle(joint).Z;
            Assert.Equal(AquarisArmour.Breath, ((out0 - m) * AquarisArmour.Stretch(joint, DeepestBreath).Z) - (out0 - m), 4);
            for (double t = 0; t < AquarisArmour.BreathSeconds; t += 0.1)
            {
                var k = AquarisArmour.Stretch(joint, t);
                Assert.True(k.X >= 1f && k.Y >= 1f && k.Z >= 1f);
            }
        }
    }

    [Fact]
    public void LeftAndRightAreMirrored()
    {
        var all = AquarisArmour.Plates.Select(p => p.Joint is ArmourJoint.Head or ArmourJoint.Chest ? p.Box : Put2(p)).ToList();
        foreach (var b in all)
        {
            Assert.Contains(all, o => Math.Abs(o.X + b.X) < 1e-4f && Math.Abs(o.Y - b.Y) < 1e-4f && Math.Abs(o.Z - b.Z) < 1e-4f && Math.Abs(o.Width - b.Width) < 1e-4f);
        }

        static AvatarBox Put2(ArmourPlate p)
        {
            var at = Frame(p.Joint, default).Translation;
            return p.Box.From(at.X, at.Y, at.Z);
        }
    }

    [Fact]
    public void TheMeshesHoldEveryPlate_AroundTheirMiddle()
    {
        foreach (var joint in Joints)
        {
            int stones = AquarisArmour.Plates.Count(p => p.Joint == joint);
            var mesh = AquarisArmour.Mesh(joint, 0f);
            Assert.Equal(stones * 12, mesh.Triangles.Count / 3);
            var middle = (mesh.Positions.Aggregate(Vector3.Min) + mesh.Positions.Aggregate(Vector3.Max)) * 0.5f;
            Assert.True(middle.Length() < 1e-4f, $"{joint}: {middle}");
        }
    }

    [Fact]
    public void TheFigureDrawsTheStyleInAllFourSlots()
    {
        string sets = Script("PlayerAvatar.GearSets.cs");
        Assert.Matches(@"case GearLook\.StyleAquaris:[^\n]*\s+BuildAquarisHelmet\(\);", sets);
        Assert.Matches(@"case GearLook\.StyleAquaris:[^\n]*\s+BuildAquarisChest\(\);", sets);
        Assert.Matches(@"style == GearLook\.StyleAquaris\)\s+\{\s+BuildAquarisLegs\(\);", sets);
        Assert.Matches(@"style == GearLook\.StyleAquaris\)\s+\{\s+BuildAquarisBoots\(\);", sets);
        string part = Script("PlayerAvatar.Aquaris.cs");
        Assert.All(Joints, j => Assert.Contains("ArmourJoint." + j + ",", part));
        Assert.Contains("_gear.Add(part.gameObject);", part); // the next change of gear takes the plates away
        Assert.Contains("ShimmerRenderer(part);", part);
        Assert.Contains("FxKit.ReducedEffects", Script("AquarisPlates.cs"));
    }
}
