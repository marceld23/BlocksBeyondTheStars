// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the star map and the flight chart call a body (<c>ui.map.kind_</c> + the word in lower case).</summary>
    public static class BodyKindWord
    {
        /// <summary>#4922: only the asteroid in the middle of a system's field is an "asteroid field"; every other landable rock
        /// is an "asteroid". All other bodies keep the word of their kind.</summary>
        public static string Of(NetBody? body)
            => body is null ? string.Empty : body.Kind == "AsteroidField" && !body.InAsteroidField ? "Asteroid" : body.Kind;
    }
}
