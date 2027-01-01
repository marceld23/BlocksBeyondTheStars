// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What is left of a glide's speed after a frame (#2296, #4919): a wall or a ledge that stopped the body takes the speed, so a
    /// glider does not push on into it. Over ground that has not arrived the body is slowed from outside
    /// (<see cref="StandInGround.Share"/>, #4911). That is no wall: read as one it would be taken off again every frame, and the
    /// glide would nearly stop. Ground vectors are (x, z).
    /// </summary>
    public static class GlideMomentum
    {
        /// <summary>The speed the body would have had without the slow-down over missing ground.</summary>
        public static Vector2 Unslowed(Vector2 actual, float share) => share > 0f ? actual / share : actual;

        /// <summary>The glide's speed for the next frame. <paramref name="speed"/>: what it asked for; <paramref name="actual"/>:
        /// what the body did; <paramref name="share"/>: the slow-down in between.</summary>
        public static Vector2 Kept(Vector2 speed, Vector2 actual, float share)
        {
            var free = Unslowed(actual, share);
            return free.LengthSquared() < speed.LengthSquared() ? free : speed;
        }
    }
}
