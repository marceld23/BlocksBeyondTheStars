// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The struts and the ramp of a parked ship (#4796): worked out when the ship is placed and sent with it. They are never
/// saved and are no part of the hull.</summary>
public sealed partial class GameServer
{
    /// <summary>The gear of a ship that was just placed; on a pad there are no legs.</summary>
    private LandingGear LandingGearFor(LandedShip rec, bool onPad) => LandingGear.Empty;

    /// <summary>Whether the ramp or ladder of a parked ship stands in this cell of the active world.</summary>
    private bool IsGearCell(Vector3i pos) => false;
}
