// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How one body gets its mouth to the ground. The old graze gesture was a fixed 52°, shared out over the neck: a short
    /// neck stopped half a block above the grass and a long one overshot. Here the whole chain — the joints of the neck, the
    /// head and a little of the body — is bent just so far that the mouth touches, worked out once per animal from the places
    /// of its own joints.
    /// <para>Everything happens in the plane through the animal's middle: Z forward, Y up, the ground at 0, the feet at the
    /// origin. The body may tip forward a little (the front knees give way); bodies that carry their belly low hardly do.
    /// A tipping body also comes down as a whole, so that the lifted hind feet still reach the ground
    /// (<see cref="CreatureLegSolve.TipRoom"/>) — on a long body that is more than the tip itself, and it is part of the way
    /// down here.</para>
    /// Unity-free, covered by plain .NET tests.
    /// </summary>
    public readonly struct CreatureGrazeReach
    {
        /// <summary>The most the head may point down against the body (degrees): it looks at the ground, not at its own feet.</summary>
        public const float MaxNoseDown = 74f;

        private const int Steps = 40;
        private const float MaxNeckJoint = 78f;
        private const float MaxNeckSum = 132f;
        private const double Rad = Math.PI / 180.0;

        /// <summary>Extra pitch of every neck joint with the head down (degrees).</summary>
        public readonly float NeckDeg;

        /// <summary>Extra pitch of the head — negative on a long neck, which would else roll the head under itself.</summary>
        public readonly float HeadDeg;

        /// <summary>How far the body tips forward (degrees).</summary>
        public readonly float BodyDeg;

        /// <summary>How high the mouth still is above its goal (0 = it reaches).</summary>
        public readonly float Missing;

        private CreatureGrazeReach(float neck, float head, float body, float missing)
        {
            NeckDeg = neck;
            HeadDeg = head;
            BodyDeg = body;
            Missing = missing;
        }

        /// <summary>Works out the bend.</summary>
        /// <param name="jointY">Heights of the neck joints from the shoulders up, the head's own pivot last.</param>
        /// <param name="jointZ">Their places along the body.</param>
        /// <param name="mouthY">Height of the mouth with the head level.</param>
        /// <param name="mouthZ">Its place along the body.</param>
        /// <param name="goalY">Where the mouth should get to, a little above the ground.</param>
        /// <param name="maxBodyDeg">How far this body may tip forward (<see cref="TipLimit"/>).</param>
        /// <param name="standDrop">How far the body stands below the pose it was built in.</param>
        /// <param name="hipReach">How far its hips are from its middle, to the front or back.</param>
        public static CreatureGrazeReach Solve(float[] jointY, float[] jointZ, float mouthY, float mouthZ, float goalY, float maxBodyDeg,
            float standDrop = 0f, float hipReach = 0f)
        {
            int joints = Math.Min(jointY?.Length ?? 0, jointZ?.Length ?? 0);
            if (joints == 0)
            {
                return default;
            }

            int necks = joints - 1;
            float neckMax = necks == 0 ? 0f : Math.Min(MaxNeckJoint, MaxNeckSum / necks);
            var best = default(CreatureGrazeReach);
            for (int i = 0; i <= Steps; i++)
            {
                float s = i / (float)Steps;
                float neck = neckMax * s;
                float body = Math.Max(0f, maxBodyDeg) * s * s; // the neck goes first, the body only for the last bit
                float head = (MaxNoseDown * s) - (neck * necks);
                double y = MouthHeight(jointY!, jointZ!, joints, mouthY, mouthZ, neck, head, body) - standDrop - CreatureLegSolve.TipRoom(hipReach, body);
                float missing = (float)Math.Max(0.0, y - goalY);
                if (i > 0 && y < goalY)
                {
                    return best; // one step further would be in the ground
                }

                best = new CreatureGrazeReach(neck, head, body, missing);
            }

            return best;
        }

        /// <summary>How far a body may tip forward without its front touching the ground: the front goes down by the tip itself
        /// and by what the whole body comes down for it.</summary>
        /// <param name="clearance">How far the body can go down before its lowest part reaches the ground.</param>
        /// <param name="front">How far its front is from its middle.</param>
        /// <param name="standDrop">How far it stands below the pose it was built in.</param>
        /// <param name="hipReach">How far its hips are from its middle, to the front or back.</param>
        /// <param name="most">The most it ever tips (degrees).</param>
        public static float TipLimit(float clearance, float front, float standDrop, float hipReach, float most)
        {
            double sine = ((0.85 * clearance) - standDrop) / Math.Max(0.05, front + CreatureLegSolve.TipRoom(hipReach, 90f));
            return sine <= 0.0 ? 0f : Math.Min(most, (float)(Math.Asin(Math.Min(1.0, sine)) / Rad));
        }

        /// <summary>Height of the mouth with the joints bent by these angles, the hips where they were built.</summary>
        public static double MouthHeight(float[] jointY, float[] jointZ, int joints, float mouthY, float mouthZ, float neckDeg, float headDeg, float bodyDeg)
        {
            double turned = bodyDeg * Rad;
            double y = Down(jointY[0], jointZ[0], turned).Y;
            double z = Down(jointY[0], jointZ[0], turned).Z;
            for (int i = 0; i < joints; i++)
            {
                bool head = i == joints - 1;
                turned += (head ? headDeg : neckDeg) * Rad;
                float nextY = head ? mouthY : jointY[i + 1];
                float nextZ = head ? mouthZ : jointZ[i + 1];
                var step = Down(nextY - jointY[i], nextZ - jointZ[i], turned);
                y += step.Y;
                z += step.Z;
            }

            return y;
        }

        /// <summary>A vector tipped nose-down.</summary>
        private static (double Y, double Z) Down(double y, double z, double angle)
            => ((y * Math.Cos(angle)) - (z * Math.Sin(angle)), (y * Math.Sin(angle)) + (z * Math.Cos(angle)));
    }
}
