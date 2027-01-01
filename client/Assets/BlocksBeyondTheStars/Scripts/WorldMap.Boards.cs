// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>#4894: the mission boards around the player on the planet map. They carry their name instead of a line in the
    /// legend and are not in the list of places: a board belongs to its settlement.</summary>
    public sealed partial class WorldMap
    {
        /// <summary>A board's colour on the map and the compass: a lighter shade of its settlement's green.</summary>
        public static readonly Color MissionBoardCol = new Color(0.78f, 1f, 0.70f);

        /// <summary>From this many blocks across the map is too wide: the boards would cover their settlement and each other.</summary>
        private const float BoardsUpTo = 1000f;

        private void DrawMissionBoards()
        {
            var boards = Game.MissionBoards;
            for (int i = 0; i < boards.Length; i++)
            {
                if (MissionBoardMarks.Shows(boards[i], Game.PlayerPosition.x, Game.PlayerPosition.z, Game.Circumference))
                {
                    Marker(boards[i].X, boards[i].Z, 28f, MissionBoardCol, "▤", MapSymbols.MissionBoardIcon, upTo: BoardsUpTo);
                    MarkerLabel(boards[i].X, boards[i].Z, L(MissionBoardMarks.NameKey), MissionBoardCol, BoardsUpTo);
                }
            }
        }
    }
}
