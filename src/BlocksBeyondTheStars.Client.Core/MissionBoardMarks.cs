// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Core
{
    /// <summary>
    /// #4894: which of a settlement's mission boards the compass and the planet map show — those around the player. From afar
    /// the settlement's own mark leads the way; in between the houses it is the board one is looking for.
    /// </summary>
    public static class MissionBoardMarks
    {
        /// <summary>How far a board shows, on the ground.</summary>
        public const float Range = 200f;

        /// <summary>The name a board goes by: the block's own, as on the board itself.</summary>
        public const string NameKey = "block.mission_board.name";

        /// <summary>The ground distance to a board, the short way round the world.</summary>
        public static float Distance(NetPoi board, float x, float z, int circumference)
        {
            double dx = board.X - x, dz = board.Z - z;
            if (circumference > 0)
            {
                dx = WorldConstants.WrapDeltaX(dx, circumference);
                dz = WorldConstants.WrapDeltaZ(dz, circumference);
            }

            return (float)Math.Sqrt((dx * dx) + (dz * dz));
        }

        public static bool Shows(NetPoi board, float x, float z, int circumference) => Distance(board, x, z, circumference) <= Range;

        /// <summary>The nearest board in range, or null. No allocation: the compass asks every frame.</summary>
        public static NetPoi? Nearest(NetPoi[]? boards, float x, float z, int circumference)
        {
            NetPoi? best = null;
            float nearest = Range;
            for (int i = 0; i < (boards?.Length ?? 0); i++)
            {
                float distance = Distance(boards![i], x, z, circumference);
                if (distance <= nearest)
                {
                    nearest = distance;
                    best = boards[i];
                }
            }

            return best;
        }
    }
}
