// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>
    /// How a figure stands (#4776): the knees a little bent instead of straight as a post. The arms hang a little away from the body already
    /// (<c>GaitStyle.ArmOut</c>), and no further: a driver's hands would be in the sides of the vehicle. Only
    /// for standing: walking, sitting, climbing, swimming and sleeping keep their own angles, and the body is not lowered (the feet come up a
    /// centimetre). Degrees.
    /// </summary>
    public static class RestPose
    {
        public const float Thigh = -9f;

        public const float Knee = 18f;

        /// <summary>A machine bends this share of it.</summary>
        public const float MachineShare = 0.5f;

        /// <summary>The share of the pose that shows while the standing pose is blended in by <paramref name="standing"/> (0 to 1).</summary>
        public static float Share(float standing, bool machine) => machine ? standing * MachineShare : standing;
    }
}
