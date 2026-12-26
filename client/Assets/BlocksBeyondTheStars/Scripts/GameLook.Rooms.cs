// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>What Medium and High on a desktop add to the light of lamps and windows on walls, floors and awnings.</summary>
    public static partial class GameLook
    {
        /// <summary>The mesher gives a face the direction of the lamp light corner by corner, as it gives the light itself, and a
        /// slab or a stair the light of its corners. With one direction per face every block of a wall took a window's light at
        /// another strength, and the pool stood there as squares. The daylight goes corner by corner with it
        /// (ChunkMesher.SkyCorners.cs). Low, Potato and the browser keep the one direction and one daylight per face.
        /// Goes with <c>brightglows=off</c>. Safe on any thread.</summary>
        public static bool SmoothLampLight => NearDrawersRun && !BrightGlowsOff;
    }
}
