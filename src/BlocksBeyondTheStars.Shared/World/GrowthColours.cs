// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// The colour family of the growth forms (<see cref="GrowthForms"/>) in a world's harmony. Every other plant draws its family by
/// its key, and what a key draws is chance: the ball plant would wear the grass's own hue on every world with six families. These
/// have a part to play beside each other, so theirs is set.
/// </summary>
public static class GrowthColours
{
    /// <summary>How far round the colour wheel (0..1) a growth form's hue sits from the hue of the world's grass and crowns; null for
    /// every other block. <paramref name="neighbour"/> and <paramref name="contrast"/> are the world's own steps to its second and
    /// third family.</summary>
    public static float? HueOffset(string? blockKey, HarmonyScheme scheme, float neighbour, float contrast) => blockKey switch
    {
        // The thick tuft is grass, and the stems and leaves of the blossom vine are the crown's it hangs from. Its blossoms are the
        // block's accent, which the shaders turn a third of the wheel away from this hue.
        GrowthForms.BigTuftKey or GrowthForms.BlossomVineKey => 0f,

        // Opposite the grass on every world — also where all other plants share one hue — and clear of the grass clumps' family.
        GrowthForms.OrbClusterKey => scheme == HarmonyScheme.Rainbow ? 3f / 6f : contrast + neighbour,

        // Leaves on a wall belong to the crowns around them; one family on, so a curtain does not melt into the grass above it.
        GrowthForms.LedgeVineKey => scheme switch
        {
            HarmonyScheme.Monochrome => 0f,
            HarmonyScheme.Rainbow => 1f / 6f,
            _ => -neighbour,
        },

        // A coral stands out from the shore's green like the ball plant does, but in another tone than that one beside it.
        GrowthForms.FingerCoralKey => scheme switch
        {
            HarmonyScheme.Monochrome => 0.5f,
            HarmonyScheme.Rainbow => 4f / 6f,
            _ => contrast,
        },

        // The family of the crystal column (flora_crystal), so a world has one crystal colour.
        GrowthForms.PrismClusterKey => scheme switch
        {
            HarmonyScheme.Monochrome => 0f,
            HarmonyScheme.Rainbow => 2f / 6f,
            _ => contrast,
        },
        _ => null,
    };
}
