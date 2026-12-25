// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How a rolled biped's arms hang at rest, as shares of its size: from narrow shoulders, a little away from the body — but
    /// only as far as the hands stay in the room the server gives it (<c>CreatureFootprint</c>: 0.3 to each side). A slim
    /// species has room to spare, a chubby one almost none, so its arms hang straighter. Unity-free and tested.
    /// </summary>
    public static class BipedArms
    {
        /// <summary>The arm's thickness, and the edge of the hand at its end.</summary>
        public const float Thick = 0.08f, HandSize = Thick * 1.35f;

        private const float Room = 0.3f, MostLean = 9f;

        /// <summary>From the shoulder down to the lower edge of the hand.</summary>
        private const float Reach = BipedRules.ArmShare + (Thick * 0.45f) + (HandSize * 0.5f);

        /// <summary>How far the shoulder sits from the middle; <paramref name="bodyWide"/> is the species' girth (0.9 to 1.15).</summary>
        public static float ShoulderX(float bodyWide) => (0.4f * 0.43f * bodyWide) + (Thick * 0.3f);

        /// <summary>How far the arm leans outwards, in degrees.</summary>
        public static float Lean(float bodyWide)
        {
            float free = Math.Max(0f, Room - (HandSize * 0.5f) - ShoulderX(bodyWide));
            return Math.Min(MostLean, (float)(Math.Asin(Math.Min(1f, free / Reach)) * 180.0 / Math.PI));
        }

        /// <summary>How far out the hand's lower outer corner is, with the arm at rest.</summary>
        public static float HandEdge(float bodyWide)
        {
            double lean = Lean(bodyWide) * Math.PI / 180.0;
            return ShoulderX(bodyWide) + (float)((Reach * Math.Sin(lean)) + (HandSize * 0.5f * Math.Cos(lean)));
        }
    }
}
