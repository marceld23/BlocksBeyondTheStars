// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.Feel;

namespace BlocksBeyondTheStars.Client.FlightCockpit
{
    /// <summary>
    /// The cockpit hangs a little behind the ship's turns and presses toward the pilot under thrust: a few centimetres and
    /// about a degree, smoothed. <see cref="CockpitLayout"/> leaves the room for it. With "reduce motion" it stands still.
    /// </summary>
    public sealed class CockpitLean
    {
        /// <summary>The furthest it goes: sideways and up (in half picture heights at depth 1), toward the eye (metres) and
        /// about the view axis (degrees).</summary>
        public const float MaxX = 0.028f, MaxY = 0.014f, MaxZ = 0.014f, MaxRoll = 1.1f;

        /// <summary>The turn rate (degrees a second) that leans it all the way.</summary>
        public const float FullTurnRate = 90f;

        /// <summary>On a touch screen the displays stand in a slim strip at the very edge: the cockpit leans less there.</summary>
        private const float TouchShare = 0.3f;

        private const float FollowRate = 5f;

        public float X { get; private set; }

        public float Y { get; private set; }

        public float Z { get; private set; }

        /// <summary>Degrees about the view axis, positive counter-clockwise (Unity's z).</summary>
        public float Roll { get; private set; }

        /// <summary>The furthest it goes in this picture: a narrow window has less room beside the free middle.</summary>
        public static (float X, float Y, float Z, float Roll) Limits(in CockpitView view)
        {
            float all = view.Touch ? TouchShare : 1f, side = all * Math.Min(1f, view.Aspect / 1.6f);
            return (MaxX * side, MaxY * all, MaxZ * all, MaxRoll * side);
        }

        /// <summary>One frame. <paramref name="yawRate"/> right and <paramref name="pitchRate"/> nose-down are positive;
        /// <paramref name="thrust"/> runs from −1 to 1, the boost up to 1.5; <paramref name="still"/> is "reduce motion".</summary>
        public void Step(float dt, float yawRate, float pitchRate, float thrust, in CockpitView view, bool still)
        {
            if (still)
            {
                X = Y = Z = Roll = 0f;
                return;
            }

            var most = Limits(view);
            float turn = Share(yawRate / FullTurnRate), nod = Share(pitchRate / FullTurnRate);
            float t = FlightFeel.Follow(FollowRate, dt);
            X += ((-turn * most.X) - X) * t;
            Y += ((nod * most.Y) - Y) * t;
            Z += ((-Share(thrust / 1.5f) * most.Z) - Z) * t;
            Roll += ((turn * most.Roll) - Roll) * t;
        }

        private static float Share(float value)
            => float.IsNaN(value) ? 0f : value < -1f ? -1f : value > 1f ? 1f : value;
    }
}
