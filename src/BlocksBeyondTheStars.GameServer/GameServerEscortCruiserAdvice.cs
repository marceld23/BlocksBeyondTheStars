// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// After a fight lost to the escort cruiser (#4740) VEGA gives the pilot one short piece of advice, once they are home:
/// repair the hull, and what makes the next try easier — hull plating, a second weapon or an ion pulse (#4833). The fight's
/// values are not touched. The flight's state is gone by then, so the callers ask <see cref="LosingToEscortCruiser"/> before they take the ship out of the flight.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>VEGA's line after a fight lost to the escort cruiser.</summary>
    internal const string CruiserLostLine = "vega.cruiser.lost";

    /// <summary>Whether a ship that is lost now is lost to the escort cruiser: one lives in this flight, and the pilot hurt it
    /// or is within the range it hunts in. A ship lost far away from it (a rock, another hostile) is not.</summary>
    private static bool LosingToEscortCruiser(SpaceInstance instance, string pilotId)
        => instance.BossId.Length > 0
           && instance.Entities.FirstOrDefault(e => e.Id == instance.BossId) is { Boss: { } fight } boss
           && (fight.Fighters.Contains(pilotId)
               || (instance.PlayerPoses.TryGetValue(pilotId, out var pose)
                   && pose.Pos.DistanceSquared(boss.Position) <= EscortCruiserRules.NoticeRange * EscortCruiserRules.NoticeRange));

    /// <summary>The advice, when the ship was <paramref name="lost"/> to the escort cruiser.</summary>
    private void AdviseAfterCruiserLoss(PlayerSession pilot, bool lost)
    {
        if (lost)
        {
            SendVegaLine(pilot, CruiserLostLine, 2);
        }
    }
}
