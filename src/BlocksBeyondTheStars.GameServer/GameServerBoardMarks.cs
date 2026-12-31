// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>#4894: where the mission boards of the settlements on the player's map stand. A player asked to take a job looks
/// for a person; the board hangs behind the next house.</summary>
public sealed partial class GameServer
{
    /// <summary>The boards, for the compass and the map around the player. With the settlement itself: whoever has not been
    /// there learns nothing.</summary>
    private NetPoi[] MissionBoardsFor(PlayerSession session)
        => _settlements.Where(s => HasMissionBoard(s) && MapShowsSettlement(session, s))
            .SelectMany(s => s.Markers.Where(static m => m.Type == "mission_board").Select(m => (Town: s, At: m.Pos)))
            .Select(b => new NetPoi
            {
                Type = "mission_board",
                Name = SettlementNameFor(b.Town, session.Locale),
                X = b.At.X,
                Y = b.At.Y,
                Z = b.At.Z,
                HasY = true,
            }).ToArray();

    /// <summary>Test seam: the boards this player's map would get.</summary>
    internal NetPoi[] MissionBoardsForTest(PlayerSession session) => MissionBoardsFor(session);
}
