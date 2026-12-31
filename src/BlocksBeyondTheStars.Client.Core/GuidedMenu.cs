// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the menu shows a guided player (#4869), worked out without Unity.</summary>
    public static class GuidedMenu
    {
        /// <summary>Whether a blueprint may announce itself — the "enough knowledge" toast, the dot on the tab, the "next" line.
        /// Without the path (or for a free player) every blueprint may; on it only the ones of the running steps and the
        /// section's gear.</summary>
        public static bool Announces(string blueprint, GuidedPathState? path, GameContent content)
        {
            if (path is not { Guided: true })
            {
                return true;
            }

            string word = PathTargets.Research(blueprint);
            string? opens = content.PathPlanner.TargetOf(blueprint);
            if (System.Array.IndexOf(path.Helpful, word) >= 0)
            {
                return true;
            }

            foreach (var order in path.Orders)
            {
                if (System.Array.IndexOf(order.Targets, word) >= 0 || (opens != null && System.Array.IndexOf(order.Targets, opens) >= 0))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
