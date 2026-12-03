// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Bio;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// What eating or drinking an item does beyond its two numbers (#4187, #4188): the sound it makes and the status effect
/// a drink may start. One place the server and the client both read, so the sound a player hears and the effect the
/// server starts come from the same data (<see cref="ItemDefinition.Drink"/>, <see cref="ItemDefinition.ConsumeEffect"/>).
/// <para><b>Balance.</b> A drink's effect is a mild first taste of the bio lab's effects, never a replacement for a
/// preparation or for insulated gear: leaf tea gives cold ward 3 (about 15 % less suit stress from the cold) for two
/// minutes, hot cocoa cold ward 4 (about 19 %) for three, iced tea heat ward 3 for two — where a preparation goes up to
/// level 15 (40 %). It takes one of the three effect slots like any other effect.</para>
/// </summary>
public static class ConsumableRules
{
    /// <summary>The sound of eating (and of taking a preparation).</summary>
    public const string EatCue = "eat";

    /// <summary>The sound of drinking.</summary>
    public const string DrinkCue = "drink";

    /// <summary>The sound the client plays when the player consumes <paramref name="item"/>.</summary>
    public static string CueFor(ItemDefinition? item) => item is { Drink: true } ? DrinkCue : EatCue;

    /// <summary>The status effect consuming <paramref name="item"/> starts, fresh and at full time — or null for an item
    /// without one. It carries no catch and does not take the weather.</summary>
    public static ActiveEffect? EffectOf(ItemDefinition? item)
        => item is { ConsumeEffect: not BioEffect.None, ConsumeEffectLevel: > 0, ConsumeEffectSeconds: > 0f }
            ? new ActiveEffect { Effect = item.ConsumeEffect, Level = item.ConsumeEffectLevel, SecondsLeft = item.ConsumeEffectSeconds }
            : null;

    /// <summary>Content validation: only something that is eaten or drunk is a drink or starts an effect, and an effect
    /// names a known kind, a level and a time inside the bounds every status effect keeps.</summary>
    public static void Validate(ItemDefinition item, List<string> problems)
    {
        bool hasEffectValues = item.ConsumeEffectLevel != 0 || item.ConsumeEffectSeconds != 0f;
        if (!item.Drink && item.ConsumeEffect == BioEffect.None && !hasEffectValues)
        {
            return;
        }

        if (item.Category != ItemCategory.Consumable)
        {
            problems.Add($"Item '{item.Key}' is a drink or starts an effect but is not a consumable.");
        }

        if (item.Drink && item.ConsumeHunger <= 0f)
        {
            problems.Add($"Item '{item.Key}' is a drink but fills nothing (consumeHunger).");
        }

        if (item.ConsumeEffect == BioEffect.None)
        {
            if (hasEffectValues)
            {
                problems.Add($"Item '{item.Key}' has consumeEffectLevel/consumeEffectSeconds but names no consumeEffect.");
            }

            return;
        }

        if (!BioRules.IsKnown(item.ConsumeEffect)
            || item.ConsumeEffectLevel < 1 || item.ConsumeEffectLevel > BioRules.MaxLevel
            || item.ConsumeEffectSeconds < BioRules.MinDuration || item.ConsumeEffectSeconds > BioRules.MaxDuration)
        {
            problems.Add($"Item '{item.Key}': consumeEffect needs a known effect, a level 1…{BioRules.MaxLevel} and "
                + $"{BioRules.MinDuration}…{BioRules.MaxDuration} seconds.");
        }
    }
}
