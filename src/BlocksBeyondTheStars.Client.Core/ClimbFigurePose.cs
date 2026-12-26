// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The arms of a climbing figure (#2193), as third person and the other players see it. The climb used to set shoulder and
    /// elbow angles by hand: hanging, the hands were 8 cm inside the wall, the arm that pulls down had its hand 40 cm
    /// inside, and the reaching one pointed away from the wall (player report 2026-12-26, "the hands disappear in the material"). Now the hand's place on the wall is given and
    /// shoulder and elbow follow from it: the hand slides up and down right in front of the wall, and the elbow, which has no
    /// room in front of a climber, bends outwards.
    /// <para>The figure's frame: +z is its front (the wall), +y up, metres. An arm hangs along −y; a negative elbow angle bends
    /// the forearm forward (#3401). Unity-free so the suite can check it with the figure's own lengths.</para>
    /// </summary>
    public static class ClimbFigurePose
    {
        /// <summary>The wall's distance from the climber's middle: the body's radius (0.35) and its skin (0.03).</summary>
        public const float WallDistance = 0.38f;

        /// <summary>The upper arm, from the shoulder to the elbow.</summary>
        public const float UpperArm = -AvatarArmourFit.ElbowDrop;

        /// <summary>From the elbow to the middle of the hand.</summary>
        public const float LowerArm = 0.50f;

        /// <summary>How far in front of the wall the middle of the hand is: half a hand and the climbing gloves' pads.</summary>
        public const float HandClear = 0.125f;

        /// <summary>The hands' height above the shoulders while hanging still, and how far they travel up and down from there.</summary>
        public const float HangHeight = 0.68f, Travel = 0.17f, TiredTravel = 0.10f;

        /// <summary>One arm: the shoulder's turn and the elbow's angle in degrees.</summary>
        public readonly struct Arm
        {
            public Arm(Quaternion shoulder, float elbow)
            {
                Shoulder = shoulder;
                Elbow = elbow;
            }

            public Quaternion Shoulder { get; }

            public float Elbow { get; }
        }

        /// <summary>The arm on <paramref name="side"/> (+1 right, −1 left) with its hand at <paramref name="lift"/> of its way:
        /// 1 = reaching up, −1 = pulled down. <paramref name="active"/> 0..1 is how much the climber moves,
        /// <paramref name="strain"/> 0..1 how tired the grip is, <paramref name="sway"/> metres a small breath or tremble.</summary>
        public static Arm At(float side, float lift, float active, float strain, float sway)
        {
            float travel = Travel + ((TiredTravel - Travel) * strain);
            var hand = new Vector3(-side * 0.04f, HangHeight + (lift * travel * active) + sway, WallDistance - HandClear);
            return Reach(hand, new Vector3(side, -0.35f, -0.45f));
        }

        /// <summary>The arm whose hand is at <paramref name="hand"/> (from the shoulder) and whose elbow points toward
        /// <paramref name="elbowSide"/>. A hand out of reach is as far as the arm goes.</summary>
        public static Arm Reach(Vector3 hand, Vector3 elbowSide)
        {
            float far = Math.Clamp(hand.Length(), 0.15f, UpperArm + LowerArm - 0.005f);
            var toHand = Vector3.Normalize(hand);
            float cos = ((UpperArm * UpperArm) + (LowerArm * LowerArm) - (far * far)) / (2f * UpperArm * LowerArm);
            float bend = (float)(Math.PI - Math.Acos(Math.Clamp(cos, -1f, 1f)));

            // The bent arm before the shoulder turns it: the elbow straight down, the hand forward of it. Its three axes are the
            // hinge (x), the line to the hand, and the way the elbow stands off that line.
            var rest = Vector3.Normalize(new Vector3(0f, -UpperArm - (LowerArm * (float)Math.Cos(bend)), LowerArm * (float)Math.Sin(bend)));
            var restElbow = Vector3.Cross(Vector3.UnitX, rest);

            // The same three axes where they have to go.
            var elbow = Vector3.Normalize(elbowSide - (toHand * Vector3.Dot(elbowSide, toHand)));
            var hinge = Vector3.Cross(toHand, elbow);
            return new Arm(Turn(Vector3.UnitX, rest, restElbow, hinge, toHand, elbow), -bend * 180f / (float)Math.PI);
        }

        /// <summary>The rotation that takes the axes a, b, c to the axes u, v, w (both right-angled and of length 1).</summary>
        private static Quaternion Turn(Vector3 a, Vector3 b, Vector3 c, Vector3 u, Vector3 v, Vector3 w)
        {
            // Rows and columns of u·aᵀ + v·bᵀ + w·cᵀ, for a column vector.
            float m00 = (u.X * a.X) + (v.X * b.X) + (w.X * c.X), m01 = (u.X * a.Y) + (v.X * b.Y) + (w.X * c.Y), m02 = (u.X * a.Z) + (v.X * b.Z) + (w.X * c.Z);
            float m10 = (u.Y * a.X) + (v.Y * b.X) + (w.Y * c.X), m11 = (u.Y * a.Y) + (v.Y * b.Y) + (w.Y * c.Y), m12 = (u.Y * a.Z) + (v.Y * b.Z) + (w.Y * c.Z);
            float m20 = (u.Z * a.X) + (v.Z * b.X) + (w.Z * c.X), m21 = (u.Z * a.Y) + (v.Z * b.Y) + (w.Z * c.Y), m22 = (u.Z * a.Z) + (v.Z * b.Z) + (w.Z * c.Z);

            // System.Numerics multiplies row vectors, so its matrix is the transpose.
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                m00, m10, m20, 0f,
                m01, m11, m21, 0f,
                m02, m12, m22, 0f,
                0f, 0f, 0f, 1f)));
        }
    }
}
