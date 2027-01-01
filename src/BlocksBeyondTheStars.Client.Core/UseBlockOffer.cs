// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Which <c>usable</c> blocks offer the Use key right now (#4924). Most always do; a Grand Technician's white eye
    /// only while the player carries red fluid. Without it the eye stays a quiet piece of the ruin: no prompt that leads
    /// nowhere. The server decides what the press does.</summary>
    public static class UseBlockOffer
    {
        /// <summary>The white eye.</summary>
        public const string Eye = "gt_eye";

        /// <summary>What wakes it.</summary>
        public const string Fluid = "gt_fluid";

        /// <summary>True when the HUD shows the prompt and E sends the use.</summary>
        /// <param name="block">The definition of the aimed block; null while there is none.</param>
        /// <param name="pack">The player's own pack, as the server sent it; null before the first update.</param>
        public static bool Offers(BlockDefinition? block, NetItemStack[]? pack)
            => block is { Usable: true } && (block.Key != Eye || Carries(pack, Fluid));

        private static bool Carries(NetItemStack[]? pack, string item)
        {
            if (pack is null)
            {
                return false;
            }

            foreach (var stack in pack)
            {
                if (stack is not null && stack.Count > 0 && stack.Item == item)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
