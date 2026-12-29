// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The pad the player chose in the list.</summary>
    public struct PadPick
    {
        public string BodyId;

        /// <summary>A base's pad, named by its cell instead of <see cref="PadIndex"/>.</summary>
        public bool IsBase;

        public int PadIndex;
        public int CellX, CellY, CellZ;

        /// <summary>The world X of the pad: it tells the time of day there.</summary>
        public float X;
    }

    /// <summary>The map of a body with its landing pads (#4797), for the flight in space and the flight over a planet.</summary>
    public sealed class LandingPadChooser : MonoBehaviour
    {
        public GameBootstrap Game;

        public bool IsOpen => false;

        /// <summary>The body whose pads are shown, empty while closed.</summary>
        public string BodyId => string.Empty;

        /// <summary>Shows the pads of a body on this canvas; <paramref name="picked"/> gets the choice.</summary>
        public void Open(string bodyId, string bodyName, Transform canvasRoot, Action<PadPick> picked)
        {
        }

        /// <summary>Closes the list without a choice.</summary>
        public void Cancel()
        {
        }

        /// <summary>One frame of the open list; its owner calls it.</summary>
        internal void Tick()
        {
        }
    }
}
