// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// What a broken block counts as for the achievements (#4749). "Mine 10 blocks" means blocks: a picked plant or a pumped
/// liquid keeps its own counter, but is no mined block.
/// </summary>
public static class MinedBlockRules
{
    /// <summary>The item the crystal achievement is about; <c>AchievementCounters.Mine(CrystalItem)</c> is its counter.</summary>
    public const string CrystalItem = "crystal";

    /// <summary>True for a block that counts as mined: every block but the plants (<see cref="FloraCatalog.IsPlantKey"/>: what
    /// never fills its cell, saplings and bred plants included) and the liquids. Logs, leaves and the stems and caps of the
    /// giant mushrooms are blocks, and so are the two growths that are stone or coral and no plant
    /// (<see cref="GrowthForms.IsMineral"/>). An unknown block counts.</summary>
    public static bool CountsAsBlock(BlockDefinition? def)
        => def is null || GrowthForms.IsMineral(def.Key)
            || !(FloraCatalog.IsPlantKey(def.Key) || def.Liquid || def.Key is "water" or "lava");

    /// <summary>True when what a block gave holds crystals, dyed ones too. A crystal of another kind is another item.</summary>
    public static bool GivesCrystal(IEnumerable<ItemAmount> given)
        => given.Any(g => g.Count > 0 && ItemKey.Base(g.Item) == CrystalItem);
}
