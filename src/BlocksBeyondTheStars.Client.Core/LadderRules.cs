// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How a climber stands to a ladder on a wall. The ladder is a plate without a collider (#803: it has to be walked into), so
    /// nothing kept the body out of it: pushing forward, the usual way up, the climber stopped at the wall BEHIND the plate, with
    /// the plate 13 cm from the eye and both hands and half the body inside it (player report 2026-12-26). While climbing the body
    /// now keeps the same distance from the plate as from a wall. Unity-free; <c>PlayerController.Ladder.cs</c> moves the body and
    /// <c>LadderPlate.cs</c> finds the plate.
    /// </summary>
    public static class LadderRules
    {
        /// <summary>The plate's thickness: the mesher draws a ladder on a wall as a <c>BlockShape.Panel</c>.</summary>
        public const float PlateThickness = 0.25f;

        /// <summary>The climber's middle from the wall behind the plate, metres. A hair less than plate + body, so that a shaft one
        /// block wide still has room for the body (0.35 and its 0.03 skin) on the other side.</summary>
        public const float BodyOffWall = 0.615f;

        /// <summary>How fast a climber who comes from the wall moves back off the plate, metres per second.</summary>
        public const float StepBackSpeed = 1.5f;

        /// <summary>The speed toward the ladder's wall that is left of <paramref name="toward"/> for a body
        /// <paramref name="fromWall"/> metres from it: it stops in front of the plate, and one that is inside moves out of it. Away
        /// from the wall (negative) nothing is taken.</summary>
        public static float Toward(float toward, float fromWall, float dt)
        {
            if (dt <= 0f)
            {
                return toward;
            }

            return Math.Min(toward, Math.Max((fromWall - BodyOffWall) / dt, -StepBackSpeed));
        }
    }
}
