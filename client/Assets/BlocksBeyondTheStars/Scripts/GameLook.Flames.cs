// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Which burning things the flame view draws flames for (#4518, #4521) — one bit each, shared by the flame view
    /// (<see cref="FlameView"/>, which puts the flame cards there) and the chunk mesher (<c>ChunkMesher.Fire.cs</c>, which
    /// then leaves the painted flame out: the burning cell's body instead of the flame cube, the torch's stick instead
    /// of the torch with its flame).
    /// <para>
    /// A thing keeps its classic look — and gets no flame card — when the flame shader does not run on this client, and
    /// when a PLAYER painted its tile (the local texture pack or the world's texture layer wins for its key,
    /// <see cref="GameTextures.ShowsPaintedTile"/>): a fire, a torch, a lantern or a campfire somebody drew themselves is
    /// shown exactly as drawn. The flame view works the bits out on the main thread — when it begins and after every
    /// change of a texture layer (<see cref="GameTextures.Changed"/>); the mesher reads them on its worker threads, and
    /// a change of the bits it uses has the loaded chunks meshed again (<see cref="MeshTierKey"/>).
    /// </para>
    /// </summary>
    public static partial class GameLook
    {
        /// <summary>The bits of <see cref="FlameLook"/>.</summary>
        public const int FlameFire = 1, FlameTorch = 2, FlameLantern = 4, FlameCampfire = 8;

        private static volatile int _flameLook;

        /// <summary>The burning things the flame view draws flames for; 0 where it draws none. Safe on any thread.</summary>
        public static int FlameLook => _flameLook;

        /// <summary>Works the bits out again (main thread): none without the flame shader, else every thing whose tile is
        /// the game's own.</summary>
        public static void RefreshFlameLook(bool shaderRuns)
        {
            int bits = 0;
            if (shaderRuns)
            {
                bits |= GameTextures.ShowsPaintedTile("fire") ? 0 : FlameFire;
                bits |= GameTextures.ShowsPaintedTile("torch") ? 0 : FlameTorch;
                bits |= GameTextures.ShowsPaintedTile("lantern") ? 0 : FlameLantern;
                bits |= GameTextures.ShowsPaintedTile("campfire") ? 0 : FlameCampfire;
            }

            _flameLook = bits;
        }
    }
}
