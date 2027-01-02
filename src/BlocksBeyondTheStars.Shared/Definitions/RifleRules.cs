// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Bio;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// Rifles (#4920, Justus: "every kind of pistol as a rifle too"): the long form of every handgun that fights. A rifle hits
/// harder and farther than its pistol and needs a short pause after every shot, so over time the two are worth about the same —
/// it is another way to fight, not the next step up. What makes an item a rifle is its data alone: a weapon with the stance
/// <see cref="HeldStanceKeys.Rifle"/>. The limits here hold the data inside what the game can carry; a test checks every rifle
/// against them.
/// </summary>
public static class RifleRules
{
    /// <summary>The pause between two shots, seconds: shorter is a pistol, longer feels broken.</summary>
    public const float MinPause = 1.0f, MaxPause = 2.0f;

    /// <summary>The farthest a rifle reaches, blocks.</summary>
    public const float MaxRange = 42f;

    /// <summary>The most one shot does: below the 75 of a Guardian legionary, so no rifle fells one with a single hit.</summary>
    public const float MaxDamage = 74f;

    /// <summary>How far past the rifle's reach the health bar of its target still shows, blocks.</summary>
    public const float BarBeyond = 4f;

    /// <summary>A rifle sounds like its pistol, a little deeper.</summary>
    public const float SoundPitch = 0.85f;

    /// <summary>Whether <paramref name="item"/> is a rifle.</summary>
    public static bool IsRifle(ItemDefinition? item)
        => item is { HeldStance: HeldStanceKeys.Rifle, Tool.Kind: ToolKind.Weapon };

    /// <summary>How far away (blocks) the health bar of the target a player shoots at still shows with
    /// <paramref name="item"/> in the hand; 0 for everything that is no rifle (the bars fade as they always did).
    /// <paramref name="itemKey"/> is the key of that very item: what the bio lab changed on its range rides in it.</summary>
    public static float BarReach(ItemDefinition? item, string? itemKey)
        => IsRifle(item) && ToolMods.Effective(item, itemKey) is { } tool ? tool.Range + BarBeyond : 0f;
}
