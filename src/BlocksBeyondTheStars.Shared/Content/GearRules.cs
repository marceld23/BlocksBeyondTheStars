// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>
/// How good a drill or a weapon is, read from the item data and never from an item's name (#4829): VEGA recommends the next
/// better thing with it, and whatever asks "do they own a drill of the titanium drill's tier" gets the same answer for a
/// drill that was built, found, tuned or added to the data later.
/// </summary>
public static class GearRules
{
    /// <summary>The titanium drill's tier: from here on a drill breaks the hard ores.</summary>
    public const int BetterDrillTier = 2;

    /// <summary>Whether the item is a drill of at least <paramref name="tier"/>.</summary>
    public static bool IsDrillOfTier(ItemDefinition? item, int tier = BetterDrillTier)
        => item?.Tool is { Kind: ToolKind.Drill } tool && tool.Tier >= tier;

    /// <summary>Whether the inventory holds a drill of at least <paramref name="tier"/>.</summary>
    public static bool HoldsDrillOfTier(GameContent content, Inventory inventory, int tier = BetterDrillTier)
        => Holds(content, inventory, item => IsDrillOfTier(item, tier));

    /// <summary>Whether any slot of the inventory holds an item the test accepts.</summary>
    public static bool Holds(GameContent content, Inventory inventory, Func<ItemDefinition, bool> test)
    {
        foreach (var slot in inventory.Slots)
        {
            if (slot is { IsEmpty: false } && content.GetItem(slot.Item) is { } item && test(item))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What a player gets to build once they know the blueprint: the outputs of every recipe that asks for it.</summary>
    public static IEnumerable<ItemDefinition> BuiltWith(GameContent content, string blueprintKey)
    {
        foreach (var recipe in content.Recipes.Values)
        {
            if (recipe.RequiredBlueprint != blueprintKey)
            {
                continue;
            }

            foreach (var output in recipe.Outputs)
            {
                if (content.GetItem(output.Item) is { } item)
                {
                    yield return item;
                }
            }
        }
    }

    /// <summary>Damage per second of a weapon used without a pause; 0 for everything that is no weapon. A weapon the suit's
    /// energy holds back instead of a cooldown counts one shot a second.</summary>
    public static float DamagePerSecond(ToolProperties? tool)
    {
        if (tool is not { Kind: ToolKind.Weapon })
        {
            return 0f;
        }

        float pause = tool.CooldownSeconds > 0f ? tool.CooldownSeconds
            : tool.EnergyPerUse <= 0f ? MeleeRules.DefaultWeaponCooldownSeconds : 1f;
        return tool.Damage / pause;
    }

    /// <summary>Damage per second of the best weapon every player starts with — what a better weapon has to beat.</summary>
    public static float StarterDamagePerSecond(GameContent content)
    {
        float best = 0f;
        foreach (string key in StarterKit.Items)
        {
            best = Math.Max(best, DamagePerSecond(content.GetItem(key)?.Tool));
        }

        return best;
    }
}
