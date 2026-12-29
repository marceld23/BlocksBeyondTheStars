// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>The four ways between space, air and ground that play without a loading screen (#4793).</summary>
public enum AirRoute : byte
{
    None,

    /// <summary>The dive: out of the space scene into the air over a planet.</summary>
    SpaceToAir,

    /// <summary>The climb: out of the air into orbit.</summary>
    AirToSpace,

    /// <summary>The pilot's own lift-off.</summary>
    PadToAir,

    /// <summary>The landing: the flight hands over to the landing film.</summary>
    AirToGround,
}

/// <summary>Where a way between space, air and ground stands.</summary>
public enum AirStage : byte
{
    None,

    /// <summary>The hull glows; the ship still flies in the space scene.</summary>
    Glow,

    /// <summary>The clouds close.</summary>
    Closing,

    /// <summary>Closed clouds, until the world on the other side is there.</summary>
    Waiting,

    /// <summary>The clouds open again.</summary>
    Thinning,

    /// <summary>The landing film takes the ship over.</summary>
    Handover,

    /// <summary>Broken off: the clouds open where the ship came from.</summary>
    Returning,
}
