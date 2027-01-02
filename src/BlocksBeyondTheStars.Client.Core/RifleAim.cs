// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Which target the aim help picks when nothing stands under the crosshair: everything inside a cone in front of the player
    /// is offered (<see cref="Better"/>), the best one is kept (<see cref="Take"/>). Something closer than
    /// <see cref="PointBlank"/> counts wherever it stands.
    /// <para>For every weapon but a rifle the <b>nearest</b> target wins. That is right at the range of a pistol, but 35 degrees
    /// are 29 blocks to the side at 42 blocks: a rifle would hit an animal nobody looked at (#4920). So a rifle's target stands at
    /// most <see cref="MostAside"/> blocks beside the aim line — up to about 12 blocks away that is the same cone — and the one
    /// <b>closest to the aim line</b> wins.</para>
    /// </summary>
    public struct RifleAim
    {
        /// <summary>A target this close needs no aim, blocks.</summary>
        public const float PointBlank = 1.5f;

        /// <summary>How far beside the aim line a rifle's target may stand, blocks.</summary>
        public const float MostAside = 7f;

        private readonly Vector3 _forward;
        private readonly float _cone;
        private readonly bool _rifle;
        private readonly float _reach;
        private float _best;

        /// <summary>A search along <paramref name="forward"/> (length 1) up to <paramref name="reach"/> blocks;
        /// <paramref name="cone"/> is the cosine of the widest angle.</summary>
        public RifleAim(Vector3 forward, float reach, float cone, bool rifle)
        {
            _forward = forward;
            _reach = reach;
            _cone = cone;
            _rifle = rifle;
            _best = float.MaxValue;
        }

        /// <summary>Whether a target at <paramref name="to"/> (from the eye) beats the best one so far.</summary>
        public readonly bool Better(Vector3 to) => Rank(to) < _best;

        /// <summary>The target at <paramref name="to"/> is the best one now.</summary>
        public void Take(Vector3 to) => _best = Rank(to);

        // Smaller is better; MaxValue = no target at all.
        private readonly float Rank(Vector3 to)
        {
            float far = to.Length();
            if (far >= _reach || far < 0.01f)
            {
                return float.MaxValue;
            }

            if (far <= PointBlank)
            {
                return far - PointBlank; // below every other rank
            }

            float along = Vector3.Dot(to, _forward);
            if (along < _cone * far)
            {
                return float.MaxValue;
            }

            if (!_rifle)
            {
                return far;
            }

            float aside = (float)Math.Sqrt(Math.Max(0f, (far * far) - (along * along)));
            return aside <= MostAside ? aside : float.MaxValue;
        }
    }
}
