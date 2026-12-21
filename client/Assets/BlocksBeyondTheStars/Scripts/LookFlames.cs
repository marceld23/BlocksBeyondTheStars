// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The tiles of the burning things (#4519, #4521): the ember bed, the charred crown and the charred block the mesher
    /// draws under the flames of a fire cell, and the torch's stick without its painted flame
    /// (<c>ChunkMesher.Fire.cs</c>). None of them is a block, so each needs a slot in the atlas's extras band — dealt the
    /// way the geyser's hole gets its slot (<see cref="LookSod"/>): as the face of a part a cube never draws (the pot's
    /// rim) on the block the tile belongs to. That leaves how the <c>fire</c> and <c>torch</c> blocks themselves are drawn
    /// untouched and the data files, the server and the content it checks as they are — the client adds the faces to its
    /// content in memory, display only. The names are <see cref="FlameRules.Tiles"/> (Client.Core), where the headless
    /// guard of the band's room counts them.
    /// </summary>
    internal static class LookFlames
    {
        /// <summary>The bed of embers under a fire that burns something small (a cut-out).</summary>
        public const string EmbersTile = FlameRules.EmbersTile;

        /// <summary>The charred leaves of a burning crown (a cut-out).</summary>
        public const string CharredLeavesTile = FlameRules.CharredLeavesTile;

        /// <summary>The charred body of a burning block.</summary>
        public const string CharredTile = FlameRules.CharredTile;

        /// <summary>The torch's stick and glowing head, without the painted flame (a cut-out).</summary>
        public const string TorchStickTile = FlameRules.TorchStickTile;

        /// <summary>Gives the tiles their atlas slots — once per content snapshot, before the face table is built from it
        /// (<see cref="ShapeFaceTextures"/>).</summary>
        public static void Apply(GameContent content)
        {
            if (content == null)
            {
                return;
            }

            AddSlots(content.GetBlock("fire"), EmbersTile, CharredLeavesTile, CharredTile);
            AddSlots(content.GetBlock("torch"), TorchStickTile);
        }

        private static void AddSlots(BlockDefinition block, params string[] tiles)
        {
            if (block == null)
            {
                return;
            }

            block.Faces ??= new List<BlockFaceTexture>();
            foreach (string tile in tiles)
            {
                if (!block.Faces.Exists(f => f.Tile == tile))
                {
                    block.Faces.Add(new BlockFaceTexture { Part = "rim", Side = "top", Tile = tile });
                }
            }
        }
    }
}
