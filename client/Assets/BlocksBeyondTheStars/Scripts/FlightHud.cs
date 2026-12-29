// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The sign in front of the landing line: a shape, so the colour never says it alone.</summary>
    public enum FlightSymbol : byte
    {
        None,

        /// <summary>The answer is on its way.</summary>
        Wait,

        /// <summary>Good ground.</summary>
        Check,

        /// <summary>Good with the legs out.</summary>
        Legs,

        /// <summary>No landing here.</summary>
        Cross,

        /// <summary>A landing pad.</summary>
        Pad,
    }

    /// <summary>What a pilot over a planet reads (#4794): height, speed, the keys and the landing line.</summary>
    public sealed class FlightHud : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>The canvas other parts of the flight's display hang on, null while there is none.</summary>
        public Transform Root => null;

        /// <summary>The line about landing for this frame.</summary>
        public void LandingLine(FlightSymbol symbol, string text)
        {
        }
    }
}
