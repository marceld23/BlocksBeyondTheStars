// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The checks of an item's own blocks and values. Each rule stands with the values it guards.</summary>
public sealed partial class GameContent
{
    private static void ValidateItemRules(ItemDefinition item, List<string> problems)
    {
        BeamWeaponRules.Validate(item, problems); // #3898: a held beam's four values belong together
        DrawWeaponRules.Validate(item, problems); // #4182: a draw weapon is a ranged weapon with a draw the game can keep
        ConsumableRules.Validate(item, problems); // #4187/#4188: a drink and its effect
        HeldFloatProperties.Validate(item, problems); // #4917: floating stones the client can draw
        GravBootsProperties.Validate(item, problems); // #4917: boots whose bouncing ends
    }
}
