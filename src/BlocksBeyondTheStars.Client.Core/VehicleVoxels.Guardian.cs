// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Guardian speeder (#4504): the speeder's own blocks in near-black dyes, with blue lights and a laser at the bow. Same
    /// hull box and seat as the speeder, so driving, the collider and the held miniature line up; the vehicle workshop's designs
    /// never apply to it, and it carries no hull paint. The barrel reaches one cell ahead of the box, to the place the beam starts
    /// (<see cref="Shared.Definitions.VehicleWeaponRules"/>).
    /// </summary>
    public static partial class VehicleVoxels
    {
        /// <summary>The Guardian speeder's vehicle kind (its item key).</summary>
        public const string GuardianSpeederKind = "guardian_speeder";

        /// <summary>The hull's near-black dye.</summary>
        public const int GuardianHullTint = 0x16181C;

        /// <summary>The gunmetal dye of its inside, its vents and its gun.</summary>
        public const int GuardianMountTint = 0x2A2E36;

        /// <summary>The escort wing's blue: the headlights, the tail light, the engines, the laser.</summary>
        public const int GuardianBlue = 0x3D8CFF;

        /// <summary>Whether vehicles of <paramref name="kind"/> have an authored look of their own (drawn from these cells
        /// with their dyes, never painted in the owner's hull colour and never replaced by a workshop design).</summary>
        public static bool HasOwnLook(string? kind) => kind == GuardianSpeederKind;

        /// <summary>The Guardian speeder's cells. Empty when the content has none of the hull blocks.</summary>
        public static VehicleCells GuardianSpeederCells(Func<string, BlockId?> block)
            => Speeder(block, new SpeederDyes(GuardianHullTint, GuardianHullTint, GuardianMountTint, GuardianBlue, GuardianBlue), guardian: true);
    }
}
