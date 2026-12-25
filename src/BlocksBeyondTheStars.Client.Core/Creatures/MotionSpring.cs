// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A damped spring for the parts of an animal that lag behind the rest of it — a tail that swings on after a turn, ears
    /// that lie back on the start. Solved implicitly, so it stays calm at any frame time: the far animals bank three frames of
    /// time and pose once, and an explicit spring would fling their tails off. Unity-free, covered by plain .NET tests.
    /// </summary>
    public struct MotionSpring
    {
        /// <summary>Where the part is now.</summary>
        public float Value;

        /// <summary>How fast it moves (units per second).</summary>
        public float Speed;

        /// <summary>Moves the part toward <paramref name="target"/> and returns the new value.</summary>
        /// <param name="target">Where it wants to be.</param>
        /// <param name="hertz">How quickly it swings by itself — light parts fast, heavy ones slow.</param>
        /// <param name="damping">1 = settles without swinging over, 0.35 = swings over once or twice.</param>
        /// <param name="dt">Seconds since the last step.</param>
        public float Step(float target, float hertz, float damping, float dt)
        {
            if (dt <= 0f)
            {
                return Value;
            }

            float w = 2f * (float)Math.PI * Math.Max(0.01f, hertz);
            float stiff = w * w * dt;
            float drag = 2f * Math.Max(0f, damping) * w;
            Speed = (Speed + (stiff * (target - Value))) / (1f + (dt * (drag + stiff)));
            Value += Speed * dt;
            return Value;
        }

        /// <summary>Stands still at <paramref name="value"/> — after a teleport or a jump of the clock.</summary>
        public void Reset(float value = 0f)
        {
            Value = value;
            Speed = 0f;
        }
    }
}
