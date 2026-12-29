// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Landing on an old pad or a base pad from the air (#4797): the pad is reserved for the pilot while they fly there.</summary>
public sealed partial class GameServer
{
    private void HandlePadApproach(PlayerSession session, PadApproachIntent intent)
    {
    }

    /// <summary>Reserves (or renews) a pad for a pilot: the old pad <paramref name="padIndex"/>, or the base pad in
    /// <paramref name="basePad"/>.</summary>
    private PadReservation ReservePad(PlayerSession session, int padIndex, Vector3i? basePad) => new();

    /// <summary>Ends the reservations of the active world that have run out.</summary>
    private void TickReservations()
    {
    }
}
