// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions
{
    /// <summary>
    /// The bare fist on hard material in a Hard Survival world (#4621 — a young player's wish: "you should be able to hit
    /// hard material — but it should hurt you: not much, but the more cracks, the more damage"). Whoever has lost every tool
    /// still gets wood and stone, slower than with the wooden pickaxe and at the price of a little health per hit. Only what
    /// that weakest pickaxe could break too — titanium-class blocks keep asking for their drill — and never down to the last
    /// health: the fist is no way to die.
    /// </summary>
    public static class BareFistRules
    {
        /// <summary>The highest tool tier a block may ask for and still give way to the fist: the wooden pickaxe's.</summary>
        public const int MaxToolTier = 1;

        /// <summary>The effort of one hit — less than the wooden pickaxe's 0.6, so the first tool is worth making.</summary>
        public const float Power = 0.4f;

        /// <summary>Health a hit costs on an untouched block, and how much more it costs on one about to break.</summary>
        public const float HurtAtFirst = 0.5f;
        public const float HurtByCracks = 1.5f;

        /// <summary>A hit that would leave less health than this is refused.</summary>
        public const float HealthFloor = 10f;

        /// <summary>Whether <paramref name="block"/> is one the fist may break although it asks for a drill, with
        /// <paramref name="tool"/> being what the player holds: nothing, or a thing that is no tool.</summary>
        public static bool Covers(ToolProperties tool, BlockDefinition block)
            => tool.Kind == ToolKind.None && block.RequiredTool == ToolKind.Drill && block.MinToolTier <= MaxToolTier;

        /// <summary>The health one hit costs when it leaves the block cracked by <paramref name="cracked"/> (0 untouched …
        /// 1 broken).</summary>
        public static float Hurt(float cracked)
            => HurtAtFirst + (HurtByCracks * System.Math.Min(1f, System.Math.Max(0f, cracked)));

        /// <summary>Whether a held button keeps hitting with this much health: while even the dearest hit is still allowed.
        /// Below it only single clicks go out, so a held button never piles up refusals.</summary>
        public static bool KeepsHitting(float health) => health - Hurt(1f) >= HealthFloor;
    }
}
