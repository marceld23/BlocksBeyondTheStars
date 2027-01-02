// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Aquaris
{
    /// <summary>The joints of the player figure that carry plates of the Aquaris armour; the plates of one joint are one mesh.</summary>
    public enum ArmourJoint
    {
        Head,
        Chest,
        ArmLeft,
        ArmRight,
        ForearmLeft,
        ForearmRight,
        ThighLeft,
        ThighRight,
        ShinLeft,
        ShinRight,
        FootLeft,
        FootRight,
    }

    /// <summary>One floating plate: its middle and its size in metres, in the frame of its joint (+z the figure's front).</summary>
    public readonly struct ArmourPlate
    {
        public ArmourPlate(ArmourJoint joint, float x, float y, float z, float width, float height, float depth)
        {
            Joint = joint;
            Box = new AvatarBox(x, y, z, width, height, depth);
        }

        public ArmourJoint Joint { get; }

        public AvatarBox Box { get; }
    }

    /// <summary>
    /// The Aquaris stone armour on the player figure (#4930): 51 plates of glyph stone that hover about 3 cm off the suit — helmet 7, chest
    /// piece 28, legs 10, boots 6 — and breathe outward together by 6 mm in four seconds. They hang on twelve joints, so a whole armour is
    /// twelve draws, and the suit's own colours show between them. The places are chosen around everything else a figure wears: the packs on
    /// the back, the glider's wings, the lamp on the helmet, the battery on the belt, the glove cuffs, and the limbs' own swing
    /// (<c>AquarisArmourTests</c> measures each of them).
    /// </summary>
    public static class AquarisArmour
    {
        /// <summary>The free space between the suit and a plate, and how thick a plate is.</summary>
        public const float Gap = 0.03f;

        public const float Thickness = 0.04f;

        /// <summary>How far the plates move outward with a breath, and how long one takes.</summary>
        public const float Breath = 0.006f;

        public const float BreathSeconds = 4f;

        /// <summary>The head is a cube of this size; its joint's frame is the middle of it, in metres.</summary>
        public const float HeadSize = 0.46f;

        private static readonly ArmourPlate[] All = Build();

        private static readonly (Vector3 Middle, Vector3 Half)[] Bounds = Enumerable.Range(0, Enum.GetValues(typeof(ArmourJoint)).Length)
            .Select(j => BoundsOf((ArmourJoint)j)).ToArray();

        /// <summary>Every plate; the plates of one joint stand together.</summary>
        public static IReadOnlyList<ArmourPlate> Plates => All;

        /// <summary>The middle of a joint's plates: their mesh is built and breathes about it.</summary>
        public static Vector3 Middle(ArmourJoint joint) => Bounds[(int)joint].Middle;

        /// <summary>The stretch of a joint's mesh at <paramref name="seconds"/>: 1 at rest, and at the height of a breath every outermost
        /// plate has moved <see cref="Breath"/> away from the suit. Never below 1, so the plates never come nearer than they are drawn.</summary>
        public static Vector3 Stretch(ArmourJoint joint, double seconds)
        {
            float deep = Breath * (0.5f - (0.5f * (float)Math.Cos(seconds / BreathSeconds * Math.PI * 2.0)));
            var half = Bounds[(int)joint].Half;
            return new Vector3(1f + (deep / half.X), 1f + (deep / half.Y), 1f + (deep / half.Z));
        }

        /// <summary>The plates of <paramref name="joint"/> as one mesh around its <see cref="Middle"/>.</summary>
        public static StoneMesh Mesh(ArmourJoint joint, float cut)
        {
            var mesh = new StoneMesh();
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Joint == joint)
                {
                    var b = All[i].Box;
                    mesh.AddStone(new Vector3(b.X, b.Y, b.Z) - Middle(joint), new Vector3(b.Width, b.Height, b.Depth), Quaternion.Identity, cut, i);
                }
            }

            return mesh;
        }

        private static ArmourPlate[] Build()
        {
            var plates = new List<ArmourPlate>(51);
            AddTrunk(plates);
            for (int side = -1; side <= 1; side += 2)
            {
                AddArm(plates, side);
                AddLeg(plates, side);
            }

            return plates.ToArray();
        }

        private static void AddTrunk(List<ArmourPlate> plates)
        {
            void Add(ArmourJoint joint, float x, float y, float z, float w, float h, float d) => plates.Add(new ArmourPlate(joint, x, y, z, w, h, d));
            void Pair(ArmourJoint joint, float x, float y, float z, float w, float h, float d)
            {
                Add(joint, -x, y, z, w, h, d);
                Add(joint, x, y, z, w, h, d);
            }

            // The helmet, outside the suit's own shell (0.285 m beside and behind, 0.294 above, the raised visor 0.267 before the middle).
            // The side plates end behind the lamp on the right of the helmet; the front stays open for the face.
            Add(ArmourJoint.Head, 0f, 0.345f, 0.12f, 0.34f, Thickness, 0.19f);
            Add(ArmourJoint.Head, 0f, 0.345f, -0.10f, 0.38f, Thickness, 0.20f);
            Pair(ArmourJoint.Head, 0.337f, 0.05f, -0.08f, Thickness, 0.26f, 0.22f);
            Pair(ArmourJoint.Head, 0.115f, 0.05f, -0.337f, 0.20f, 0.32f, Thickness);
            Add(ArmourJoint.Head, 0f, 0.255f, 0.317f, 0.34f, 0.08f, Thickness);

            // The chest: six plates between the arms and under the chin, four on the belly above the battery, and on the back two at the
            // shoulder blades and two on the belt — around every pack, and below the glider's wings.
            foreach (float y in new[] { 1.50f, 1.405f, 1.31f })
            {
                Pair(ArmourJoint.Chest, 0.118f, y, 0.22f, 0.20f, 0.08f, Thickness);
            }

            Pair(ArmourJoint.Chest, 0.105f, 1.215f, 0.22f, 0.18f, 0.07f, Thickness);
            Pair(ArmourJoint.Chest, 0.095f, 1.145f, 0.20f, 0.16f, 0.05f, Thickness);
            Pair(ArmourJoint.Chest, 0.25f, 1.47f, -0.22f, 0.05f, 0.09f, Thickness); // between the rocket pods and the arms
            Pair(ArmourJoint.Chest, 0.11f, 0.995f, -0.19f, 0.17f, 0.05f, Thickness); // the belt, under the rocket glider's nozzles
            Pair(ArmourJoint.Chest, 0.395f, 1.69f, 0f, 0.13f, Thickness, 0.18f); // beside the helmet, which reaches down between the shoulders
        }

        private static void AddArm(List<ArmourPlate> plates, int side)
        {
            void Add(ArmourJoint joint, float x, float y, float z, float w, float h, float d) => plates.Add(new ArmourPlate(joint, x, y, z, w, h, d));

            // The plates before and behind the arm sit outward, beside the chest, and low enough to swing under the shoulder block.
            var arm = side < 0 ? ArmourJoint.ArmLeft : ArmourJoint.ArmRight;
            Add(arm, side * 0.13f, -0.19f, 0f, Thickness, 0.24f, 0.13f);
            Add(arm, side * 0.045f, -0.21f, 0.13f, 0.09f, 0.18f, Thickness);
            Add(arm, side * 0.045f, -0.21f, -0.13f, 0.09f, 0.18f, Thickness);

            var forearm = side < 0 ? ArmourJoint.ForearmLeft : ArmourJoint.ForearmRight; // above the cuff of a climbing glove
            Add(forearm, side * 0.125f, -0.27f, 0f, Thickness, 0.16f, 0.12f);
            Add(forearm, side * 0.045f, -0.28f, 0.125f, 0.09f, 0.14f, Thickness);
            Add(forearm, side * 0.045f, -0.28f, -0.125f, 0.09f, 0.14f, Thickness);
        }

        private static void AddLeg(List<ArmourPlate> plates, int side)
        {
            void Add(ArmourJoint joint, float x, float y, float z, float w, float h, float d) => plates.Add(new ArmourPlate(joint, x, y, z, w, h, d));

            var thigh = side < 0 ? ArmourJoint.ThighLeft : ArmourJoint.ThighRight;
            Add(thigh, 0f, -0.26f, 0.16f, 0.17f, 0.10f, Thickness); // low enough to pass under the battery when the figure sits
            Add(thigh, 0f, -0.37f, 0.16f, 0.16f, 0.09f, Thickness);
            Add(thigh, 0f, -0.25f, -0.16f, 0.17f, 0.20f, Thickness);

            var shin = side < 0 ? ArmourJoint.ShinLeft : ArmourJoint.ShinRight;
            Add(shin, 0f, -0.165f, 0.15f, 0.16f, 0.16f, Thickness);
            Add(shin, side * 0.15f, -0.21f, 0f, Thickness, 0.20f, 0.14f); // not on the calf: a running heel comes up there

            var foot = side < 0 ? ArmourJoint.FootLeft : ArmourJoint.FootRight; // in the knee's frame, like every boot
            Add(foot, 0f, -0.435f, 0.27f, 0.20f, 0.09f, Thickness); // before the toes: over the instep a run would push it into the shin
            Add(foot, side * 0.17f, -0.44f, 0.06f, Thickness, 0.09f, 0.20f);
            Add(foot, 0f, -0.43f, -0.15f, 0.16f, 0.09f, Thickness);
        }

        private static (Vector3 Middle, Vector3 Half) BoundsOf(ArmourJoint joint)
        {
            var of = All.Where(p => p.Joint == joint).Select(p => p.Box).ToList();
            var low = new Vector3(of.Min(b => b.Left), of.Min(b => b.Bottom), of.Min(b => b.Back));
            var high = new Vector3(of.Max(b => b.Right), of.Max(b => b.Top), of.Max(b => b.Front));
            return ((low + high) * 0.5f, (high - low) * 0.5f);
        }
    }
}
