// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the cockpit reads from the helm it stands at: the flight in space (<see cref="SpaceView"/>) or the flight over
    /// a planet (<see cref="AtmosphereFlight"/>, #4794).</summary>
    internal interface IHelmSource
    {
        GameBootstrap Game { get; }

        Camera Camera { get; }

        /// <summary>Where the pilot looks, degrees; pitch is positive downwards.</summary>
        float HelmYaw { get; }

        float HelmPitch { get; }

        /// <summary>-1 to 1, 0 while nobody steers.</summary>
        float HelmThrottle { get; }

        /// <summary>The speed the instruments show.</summary>
        float ShownSpeed { get; }

        bool BoostActive { get; }

        /// <summary>Seconds of boost left, and how many a full meter holds.</summary>
        float BoostCharge { get; }

        float BoostSeconds { get; }

        /// <summary>From the ship to the sun, or zero while no sun shines on it.</summary>
        Vector3 SunDirection { get; }
    }
}
