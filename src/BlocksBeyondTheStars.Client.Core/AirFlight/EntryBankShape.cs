// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>
/// Where the clouds round a ship close (#4793), measured from the eye in blocks: behind the far end of the ship, however far the
/// camera stands from it, and downward before the ground, however low it flies. So the closed clouds hide the world and never the
/// ship.
/// </summary>
public static class EntryBankShape
{
    /// <summary>They never close nearer than this, in space and in the air.</summary>
    public const float LeastInSpace = 12f, LeastInAir = 24f;

    /// <summary>A depth that no ray reaches: there is no ground.</summary>
    public const float NoGround = 10000f;

    private const float Behind = 4f;       // the engine flames and a hull that sways
    private const float Flat = 0.03f;      // the closing sphere is made of flat pieces, which lie a little inside of it
    private const float OverGround = 1f;

    /// <summary>How far beyond the middle of the ship the clouds close.</summary>
    /// <param name="toShip">From the eye to the middle of the ship.</param>
    /// <param name="hull">From there to the farthest corner of the hull.</param>
    public static float Reach(float toShip, float hull) => hull + Behind + (Flat * (toShip + hull));

    /// <summary>How deep under the eye they close: just over the ground, which is always below the ship.</summary>
    /// <param name="eyeOverShip">How far the eye is above the underside of the ship; negative when it looks up at it.</param>
    /// <param name="shipOverGround">How far that underside is above the ground.</param>
    public static float Depth(float eyeOverShip, float shipOverGround)
        => Math.Max(OverGround, eyeOverShip + shipOverGround - OverGround);
}
