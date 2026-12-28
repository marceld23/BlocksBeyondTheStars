// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The escort cruiser in a pilot's sights (#4739). One radius round its centre does not fit a ship almost three times as long
    /// as it is wide: seen from the bow it is small, seen from the side it is long. These rules measure what the pilot sees:
    /// which target the trigger picks, what lies ahead of the nose, and how wide the bracket frame is.
    /// </summary>
    public static class EscortCruiserSight
    {
        /// <summary>The points along the keel, stern to bow, that <see cref="AheadScore"/> looks at.</summary>
        private const int KeelPoints = 9;

        /// <summary>The auto-aim's score of a target inside the weapon's range (the highest wins): well aligned and close.
        /// With the nose on the cruiser's hull (<paramref name="onHull"/>) it counts as dead ahead, at the distance
        /// <paramref name="hullAt"/> where the nose meets it, however far off its centre lies.</summary>
        public static float FireScore(float align, float dist, float range, bool onHull, float hullAt)
            => onHull ? 1f - (Math.Min(1f, hullAt / range) * 0.25f) : align - ((dist / range) * 0.25f);

        /// <summary><see cref="SpaceTargeting.AheadScore"/> for the cruiser: the best score of the points along its keel, each as
        /// big as the ship is wide. So the nose is on it from bow to stern, and only there.</summary>
        /// <param name="toCentre">The way from the pilot's ship to the cruiser's centre.</param>
        /// <param name="bow">Where its bow points (length 1).</param>
        public static bool AheadScore(Vector3f toCentre, Vector3f bow, Vector3f halfSize, Vector3f nose, float coneDeg, out float score)
        {
            score = float.MaxValue;
            float keel = Math.Max(0f, halfSize.Z - halfSize.X);
            for (int i = 0; i < KeelPoints; i++)
            {
                float s = keel * ((2f * i / (KeelPoints - 1)) - 1f);
                if (SpaceTargeting.AheadScore(toCentre.X + (bow.X * s), toCentre.Y + (bow.Y * s), toCentre.Z + (bow.Z * s),
                        nose.X, nose.Y, nose.Z, halfSize.X, coneDeg, out float at) && at < score)
                {
                    score = at;
                }
            }

            return score < float.MaxValue;
        }

        /// <summary>The radius, at the distance of the cruiser's centre, of a square frame round the centre that holds the whole
        /// hull as the camera shows it: about 14 units bow first at its stand-off, about 26 from the side. All values in the
        /// model's own frame. Never more than <paramref name="most"/>, also when a part of the hull is beside or behind the camera.</summary>
        /// <param name="eye">Where the camera is.</param>
        /// <param name="right">The camera's right (length 1).</param>
        /// <param name="up">The camera's up (length 1).</param>
        public static float FrameRadius(Vector3f eye, Vector3f right, Vector3f up, Vector3f halfSize, float most)
        {
            var ahead = new Vector3f((right.Y * up.Z) - (right.Z * up.Y), (right.Z * up.X) - (right.X * up.Z), (right.X * up.Y) - (right.Y * up.X));
            float depth = -Dot(eye, ahead);
            if (depth <= 0f)
            {
                return most;
            }

            float x0 = -Dot(eye, right) / depth, y0 = -Dot(eye, up) / depth, widest = 0f;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3f((i & 1) == 0 ? -halfSize.X : halfSize.X, (i & 2) == 0 ? -halfSize.Y : halfSize.Y,
                    (i & 4) == 0 ? -halfSize.Z : halfSize.Z) - eye;
                float d = Dot(corner, ahead);
                if (d <= depth * 0.05f)
                {
                    return most;
                }

                widest = Math.Max(widest, Math.Max(Math.Abs((Dot(corner, right) / d) - x0), Math.Abs((Dot(corner, up) / d) - y0)));
            }

            return Math.Min(most, widest * depth);
        }

        private static float Dot(Vector3f a, Vector3f b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
    }
}
