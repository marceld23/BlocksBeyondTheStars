// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Guardian speeder's authored look (#4504): black, with blue headlights and a laser at the bow. Same 3×2×5 hull box
    /// and seat as the speeder, so driving, the collider and the held miniature line up; the vehicle workshop's designs never
    /// apply to it. Its cells carry their own dyes (no hull paint): a near-black hull, a gunmetal gun mount, and the escort
    /// wing's blue on the headlights and the tail light.
    /// </summary>
    public static partial class VehicleVoxels
    {
        /// <summary>The Guardian speeder's vehicle kind (its item key).</summary>
        public const string GuardianSpeederKind = "guardian_speeder";

        /// <summary>The hull's near-black dye.</summary>
        public const int GuardianHullTint = 0x16181C;

        /// <summary>The gun mount's gunmetal dye.</summary>
        public const int GuardianMountTint = 0x2A2E36;

        /// <summary>The escort wing's blue: the headlights, the tail light, the laser.</summary>
        public const int GuardianBlue = 0x3D8CFF;

        private static readonly string[] GuardianHull = { "iron_block", "iron_wall", "metal_panel", "stone" };
        private static readonly string[] GuardianLight = { "light_blue", "glass" };

        /// <summary>Whether vehicles of <paramref name="kind"/> have an authored look of their own (drawn from these cells
        /// with their dyes, never painted in the owner's hull colour and never replaced by a workshop design).</summary>
        public static bool HasOwnLook(string? kind) => kind == GuardianSpeederKind;

        /// <summary>The Guardian speeder: the speeder's chassis, rails and backrest in near-black metal, a blue headlight on
        /// each bow corner, a gunmetal laser mount between them and a blue tail light in the backrest. The dye of every cell
        /// is in <paramref name="dyes"/>. Empty when the content has none of the hull blocks.</summary>
        public static Dictionary<Vector3i, BlockId> GuardianSpeederCells(Func<string, BlockId?> block, out Dictionary<Vector3i, (int Tint, int Glow)> dyes)
        {
            var cells = new Dictionary<Vector3i, BlockId>();
            var paint = new Dictionary<Vector3i, (int Tint, int Glow)>();
            dyes = paint;
            var hull = First(GuardianHull, block);
            if (hull == null)
            {
                return cells;
            }

            var light = First(GuardianLight, block) ?? hull.Value;
            void Put(int x, int y, int z, BlockId id, int tint, int glow)
            {
                var at = new Vector3i(x, y, z);
                cells[at] = id;
                paint[at] = (tint, glow);
            }

            // Floor (y=0): a 3×5 chassis.
            for (int x = 0; x <= 2; x++)
            {
                for (int z = 0; z <= 4; z++)
                {
                    Put(x, 0, z, hull.Value, GuardianHullTint, 0);
                }
            }

            // Side rails (y=1, x=0 and x=2) along the middle — the seat between them stays free.
            for (int z = 1; z <= 3; z++)
            {
                Put(0, 1, z, hull.Value, GuardianHullTint, 0);
                Put(2, 1, z, hull.Value, GuardianHullTint, 0);
            }

            // Backrest (y=1, z=0) with the blue tail light in its middle.
            Put(0, 1, 0, hull.Value, GuardianHullTint, 0);
            Put(1, 1, 0, light, 0, GuardianBlue);
            Put(2, 1, 0, hull.Value, GuardianHullTint, 0);

            // The bow (y=1, z=4): the two blue headlights on the corners, the laser's gunmetal mount between them.
            Put(0, 1, 4, light, 0, GuardianBlue);
            Put(1, 1, 4, hull.Value, GuardianMountTint, 0);
            Put(2, 1, 4, light, 0, GuardianBlue);
            return cells;
        }
    }
}
