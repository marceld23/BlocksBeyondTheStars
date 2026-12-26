// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The two climbing hands of the first-person view (#2287): where they are in the camera's space, how long their arms
    /// are, and how they stay in front of the wall. Unity-free so the suite can hold it; <c>Viewmodel.Climb.cs</c> draws it.
    /// <para>Two rules came from a player report (2026-12-26, "the hands disappear in the material, and the arm ends too
    /// early"):</para>
    /// <list type="bullet">
    /// <item><b>The arm runs out of the view.</b> The hands used the bare fist's 30 cm forearm, whose open end hung in the
    /// picture in every reach and in the whole slide. <see cref="Forearm"/> is long enough for every pose and field of view.</item>
    /// <item><b>The hands stay in front of the wall.</b> A climber's eye is 38 cm from the wall, the hands sit about 60 cm in
    /// front of the eye: looking straight at the wall they were inside it. <see cref="Fit"/> says how far a hand has to come
    /// toward the eye. It is moved and shrunk about the eye by the same factor, so the picture of the hand does not change
    /// at all — only the wall no longer cuts it off.</item>
    /// </list>
    /// </summary>
    public static class ClimbHandPose
    {
        /// <summary>One hand in the camera's space (right, up, forward; metres) at the 60° reference view, and its angles in
        /// degrees (pitch, yaw, roll).</summary>
        public readonly struct Pose
        {
            public Pose(Vector3 position, Vector3 euler)
            {
                Position = position;
                Euler = euler;
            }

            public Vector3 Position { get; }

            public Vector3 Euler { get; }
        }

        /// <summary>The fist's centre in the hand model: the bare hand's.</summary>
        public static Vector3 FistAt => new Vector3(0f, 0f, 0.07f);

        /// <summary>The forearm's length under the fist, model units — like the arms of the overhead carry
        /// (<see cref="BlockCarryPose.ViewForearm"/>), so its open end is never seen.</summary>
        public const float Forearm = 0.9f;

        /// <summary>The air left between the hand and the wall, metres.</summary>
        public const float Gap = 0.015f;

        /// <summary>The closest a hand may come: nearer than this the camera's near plane (0.1 m) would cut into it at the
        /// widest field of view.</summary>
        public const float MinFit = 0.28f;

        /// <summary>The corners of a right climbing hand that may touch a wall, in the hand model: the fist with its thumb,
        /// cuff and the climbing gloves' pads, the claws' tips, and the forearm up to where it leaves the view. A left hand mirrors X.</summary>
        public static readonly IReadOnlyList<Vector3> Probes = new[]
        {
            new Vector3(-0.10f, -0.076f, -0.055f), new Vector3(0.07f, -0.076f, -0.055f),
            new Vector3(-0.10f, 0.076f, -0.055f), new Vector3(0.07f, 0.076f, -0.055f),
            new Vector3(-0.10f, -0.076f, 0.156f), new Vector3(0.07f, -0.076f, 0.156f),
            new Vector3(-0.10f, 0.076f, 0.156f), new Vector3(0.07f, 0.076f, 0.156f),
            new Vector3(-0.05f, 0.02f, 0.196f), new Vector3(0.05f, 0.02f, 0.196f),
            new Vector3(-0.04f, -0.12f, -0.30f), new Vector3(0.08f, -0.12f, -0.30f),
            new Vector3(-0.04f, -0.005f, -0.43f), new Vector3(0.08f, -0.005f, -0.43f), new Vector3(0.08f, -0.12f, -0.43f), // looking up, the arm runs along the wall
        };

        /// <summary>How much closer to the eye a hand has to come for one of its points: <paramref name="reach"/> metres from
        /// the eye, with the wall <paramref name="wall"/> metres away in the same direction. 1 = it stays where it is.</summary>
        public static float Fit(float reach, float wall)
        {
            if (reach <= 1e-4f || wall - Gap >= reach)
            {
                return 1f;
            }

            return Math.Max(MinFit, (wall - Gap) / reach);
        }

        /// <summary>Hand over hand, or hanging still. <paramref name="side"/> is +1 for the right hand and −1 for the left,
        /// <paramref name="phase"/> the rhythm (it advances with the climb), <paramref name="active"/> 0..1 how much the climber
        /// moves, <paramref name="strain"/> 0..1 how tired the grip is: a tired climber reaches shorter and trembles.</summary>
        public static Pose Climb(float side, float phase, float active, float strain, float time)
        {
            float wave = (float)Math.Sin(phase);
            float lift = side < 0f ? wave : -wave; // the left hand reaches while the right one pulls, and back
            float reach = (0.10f + ((0.055f - 0.10f) * strain)) * active;
            float breath = (float)Math.Sin((time * 1.4f) + side) * 0.006f * (1f - active);
            var p = new Vector3(side * 0.24f, -0.07f + (lift * reach) + breath + (side < 0f ? 0.015f : 0f),
                0.47f + (Math.Max(0f, lift) * 0.04f * active));
            var e = new Vector3(-58f - (lift * 14f * active), -side * 8f, -side * 6f);
            if (strain > 0.01f)
            {
                float shake = strain * 0.005f;
                p += new Vector3((float)Math.Sin((time * 33f) + side) * shake, (float)Math.Sin((time * 37f) + (2f * side)) * shake, 0f);
            }

            return new Pose(p, e);
        }

        /// <summary>The spent grip: the palms scrape down the wall in short slips and catch again.</summary>
        public static Pose Slide(float side, float time)
        {
            float cycle = (time * 2.6f) + (side > 0f ? 0f : 0.5f);
            float slip = cycle - (float)Math.Floor(cycle);
            float jitter = (float)Math.Sin((time * 41f) + side) * 0.006f;
            return new Pose(new Vector3((side * 0.22f) + jitter, 0.02f - (0.08f * slip), 0.46f), new Vector3(-72f, -side * 6f, -side * 4f));
        }

        /// <summary>The pull-up: both palms flat on the ledge, pressing down as the body swings up and over.</summary>
        public static Pose PullUp(float side, float time)
        {
            float press = (float)Math.Sin(time * 7f) * 0.008f;
            return new Pose(new Vector3(side * 0.17f, -0.17f + press, 0.42f), new Vector3(14f, -side * 6f, 0f));
        }
    }
}
