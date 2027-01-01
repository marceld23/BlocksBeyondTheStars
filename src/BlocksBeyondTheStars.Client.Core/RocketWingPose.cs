// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4919: how a figure hangs under the rocket hang glider, and where the sail, the bar and the hands are. The body's tilt
    /// comes from its real forward speed: nearly upright while it sinks on the spot or is stopped by a wall, lying flat from
    /// <see cref="FullSpeed"/> on. The sail stays level over it, so the bar moves round the body as it lies down, and the hands
    /// follow. The figure's frame: +z is its front, +y up, metres. Unity-free so the suite can check that the hands reach.
    /// </summary>
    public static class RocketWingPose
    {
        /// <summary>The tilt (degrees forward) on the spot and in full flight, and the speed (blocks/s) full flight begins at.</summary>
        public const float RestTilt = 12f, FullTilt = 78f, FullSpeed = 8f;

        /// <summary>The rocket pods' places beside the spine, and the height their flames leave at.</summary>
        public const float PodX = 0.15f, PodZ = -0.25f, NozzleY = 1.04f;

        /// <summary>One side of the sail: its length, its depth, and how far it is swept back (degrees).</summary>
        public const float SailSpan = 1.70f, SailDepth = 0.72f, Sweep = 10f;

        /// <summary>The sail's height over <see cref="Root"/>, in its own level frame.</summary>
        public const float SailLift = 0.90f;

        /// <summary>Half the control bar's length, and where the hands hold it (from the middle).</summary>
        public const float BarHalfWidth = 0.62f, GripX = 0.27f;

        /// <summary>Where the wing is fixed to the back.</summary>
        public static Vector3 Root => new Vector3(0f, 1.50f, -0.30f);

        /// <summary>The control bar's middle in the sail's level frame, from <see cref="Root"/>.</summary>
        public static Vector3 Bar => new Vector3(0f, -0.66f, 0.57f);

        /// <summary>The strut on <paramref name="side"/> (+1 right, −1 left), from the sail's front edge down to that end of the bar, in the
        /// sail's level frame. Outside the elbows: nearer to the middle it would go through the helmet or the arms.</summary>
        public static (Vector3 Top, Vector3 Foot) Strut(float side)
            => (new Vector3(side * 0.60f, SailLift + 0.075f, 0.22f), Bar + new Vector3(side * BarHalfWidth, 0f, 0f));

        // First person: metres in the camera's frame at a field of view of 60 degrees (the viewmodel's reference).

        /// <summary>The sail's front edge at the top of the picture.</summary>
        public static Vector3 ViewEdge => new Vector3(0f, 0.49f, 1f);

        /// <summary>The bar across the lower third, in front of which the held item stays.</summary>
        public static Vector3 ViewBar => new Vector3(0f, -0.26f, 0.72f);

        /// <summary>The left hand's place on the bar, and how its arm comes up to it (degrees).</summary>
        public const float ViewGripX = -0.24f, ViewArmPitch = -28f, ViewArmYaw = 14f;

        /// <summary>The tilt (degrees forward) for a speed along the way the figure faces.</summary>
        public static float Tilt(float forwardSpeed)
        {
            float t = Math.Clamp(forwardSpeed / FullSpeed, 0f, 1f);
            return RestTilt + ((FullTilt - RestTilt) * t * t * (3f - (2f * t)));
        }

        /// <summary>The head's nod (degrees, negative looks up) that keeps the eyes ahead while the body lies.</summary>
        public static float HeadLift(float tilt) => -0.8f * Math.Max(0f, tilt - RestTilt);

        /// <summary>A point of the level sail frame in the frame of a figure tilted by <paramref name="tilt"/> degrees.</summary>
        public static Vector3 InFigure(Vector3 level, float tilt)
        {
            double a = tilt * Math.PI / 180.0;
            float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
            return Root + new Vector3(level.X, (level.Y * cos) + (level.Z * sin), (level.Z * cos) - (level.Y * sin));
        }

        /// <summary>The right arm with an item in its hand: behind the bar, however far the body lies.</summary>
        public static ClimbFigurePose.Arm ItemArm => new ClimbFigurePose.Arm(Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(Math.PI / 18.0)), -50f);

        /// <summary>The arm on <paramref name="side"/> (+1 right, −1 left) with its hand on the bar and its elbow down and outside.</summary>
        public static ClimbFigurePose.Arm Arm(float side, float tilt)
            => ClimbFigurePose.Reach(GripFromShoulder(side, tilt), new Vector3(side * 0.7f, -1f, 0f));

        /// <summary>The grip on the bar, from that arm's shoulder.</summary>
        public static Vector3 GripFromShoulder(float side, float tilt)
            => InFigure(Bar + new Vector3(side * GripX, 0f, 0f), tilt)
                - new Vector3(side * AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY, 0f);
    }
}
