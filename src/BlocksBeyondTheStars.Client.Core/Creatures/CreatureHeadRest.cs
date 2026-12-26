// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How far a lying animal lowers its head. The pitch was the same 34° for every body, which suits a head that is carried
    /// high. On a flat animal with a long snout it pushed the chin to the ground before the belly was down: the body hung over
    /// its folded legs (<see cref="CreatureRestPose.LieDownLimit"/> stops at the lowest part) or the chin went in. Such an
    /// animal lowers its head only as far as there is room and rests its chin on the ground.
    /// <para>An upright figure carries its head ON the neck instead of ahead of it, and the head is as big as its body: at that
    /// pitch, turned aside as well, the whole cube stood on one corner. It dozes with a nod (<see cref="Nod"/>).</para>
    /// Unity-free: <c>CreatureBuilder</c> measures the built head, <c>CreatureFacePoser</c> poses it.
    /// </summary>
    public static class CreatureHeadRest
    {
        /// <summary>The pitch of a head with room enough (degrees, + down).</summary>
        public const float Full = 34f;

        /// <summary>How far a lying animal turns its head to one side (degrees).</summary>
        public const float Aside = 26f;

        /// <summary>The pitch and the turn of an upright figure's head while it sleeps (degrees).</summary>
        public const float Nod = 12f, NodAside = 8f;

        /// <summary>One corner of a head in its build pose: the height of the head's joint, and where the corner is from
        /// there.</summary>
        public readonly struct Corner
        {
            public readonly float JointY, Up, Ahead;

            public Corner(float jointY, float up, float ahead)
            {
                JointY = jointY;
                Up = up;
                Ahead = ahead;
            }
        }

        /// <summary>The height of the lowest corner with the head lowered by <paramref name="pitchDeg"/>.</summary>
        public static float LowestAt(IReadOnlyList<Corner> head, float pitchDeg)
        {
            float sin = (float)Math.Sin(pitchDeg * Math.PI / 180.0), cos = (float)Math.Cos(pitchDeg * Math.PI / 180.0), lowest = float.MaxValue;
            for (int i = 0; i < head.Count; i++)
            {
                lowest = Math.Min(lowest, head[i].JointY + (head[i].Up * cos) - (head[i].Ahead * sin));
            }

            return lowest;
        }

        /// <summary>The largest pitch up to <see cref="Full"/> that leaves the head above the ground when the body has gone
        /// down as far as its belly (<paramref name="bellyY"/>, its height in the build pose) and its legs let it; 0 when the
        /// head is in the way even level.</summary>
        public static float PitchFor(IReadOnlyList<Corner> head, float bellyY, float legLength, bool giant, float unit)
        {
            float drop = CreatureRestPose.BodyDrop(1f, false, 0f, legLength, giant, CreatureRestPose.LieDownLimit(bellyY, unit));
            float floor = drop + CreatureRestPose.Margin(unit);
            float pitch = Full;
            while (pitch > 0f && LowestAt(head, pitch) < floor)
            {
                pitch -= 1f;
            }

            return pitch;
        }
    }
}
