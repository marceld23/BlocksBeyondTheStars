// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How much of the pilot in an open cockpit is drawn.</summary>
    public enum PilotDetail
    {
        /// <summary>Nothing: smaller on the screen than anybody could see.</summary>
        None,

        /// <summary>The body without its small parts, sitting still.</summary>
        Simple,

        /// <summary>The whole figure, which breathes and looks round.</summary>
        Full,
    }

    /// <summary>
    /// When the pilot sits in the open cockpit (#4785) and how much of the figure is drawn. A figure is drawn in some forty pieces,
    /// so far away its small parts (about a quarter) go first and then all of it; a weak device, a tablet and the browser do that
    /// sooner. Distances are in blocks of the ship and not in metres, because the flight scene draws ships at half size. The own
    /// ship in the chase camera (some 28 blocks away) shows the whole pilot everywhere.
    /// </summary>
    public static class OpenPilotRules
    {
        /// <summary>Up to where the whole figure is drawn, and up to where the simple one.</summary>
        public const float FullBlocks = 90f, SimpleBlocks = 240f;

        /// <summary>The same on a weak device.</summary>
        public const float WeakFullBlocks = 40f, WeakSimpleBlocks = 120f;

        /// <summary>How much farther a figure keeps what it has, so that it does not flicker at the edge.</summary>
        public const float Hold = 1.1f;

        /// <summary>The own pilot in the flight view: at the helm, seen from outside. On a spacewalk the seat is empty, after the
        /// ship blew up there is none, and in first person the player looks out of the pilot's eyes.</summary>
        public static bool OwnShown(bool spacewalk, bool destroyed, bool firstPerson) => !spacewalk && !destroyed && !firstPerson;

        /// <summary>Another pilot: not on a spacewalk, and not while the ship floats parked and its pilot walks about in it.</summary>
        public static bool OtherShown(bool spacewalk, bool parked) => !spacewalk && !parked;

        /// <summary>The own pilot in the pictures of a landing or a lift-off: in the shots from outside, and gone in the second half
        /// of the camera's way back into the player's eyes, because there the player already stands beside the seat.</summary>
        public static bool TransitionShown(bool outside, bool toTheEyes, float way) => outside && (!toTheEyes || way < 0.5f);

        /// <summary>How much of the figure to draw at a distance in blocks; <paramref name="now"/> is what it shows already.</summary>
        public static PilotDetail DetailAt(float blocks, bool weak, PilotDetail now)
        {
            float full = weak ? WeakFullBlocks : FullBlocks, simple = weak ? WeakSimpleBlocks : SimpleBlocks;
            if (blocks <= full * (now == PilotDetail.Full ? Hold : 1f))
            {
                return PilotDetail.Full;
            }

            return blocks <= simple * (now == PilotDetail.None ? 1f : Hold) ? PilotDetail.Simple : PilotDetail.None;
        }
    }
}
