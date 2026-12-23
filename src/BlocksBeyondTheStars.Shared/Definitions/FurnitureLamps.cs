// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The seven furniture lamps — table lamp, floor lamp, ceiling lamp and wall lamp (#4339), neon tube, light panel and
/// ring lamp (#4586) — and their unlit <c>_off</c> twins, which the Crystal Net and a light switch swap them to. They are
/// slim fixtures drawn as device forms, so they collide like the lantern: not at all. One list here feeds every place the
/// lantern is named for that reason — the walk-through props (<see cref="WalkThroughBlocks.IsProp"/>, which the client's
/// collision, the server's movement mirror, the weapon traces and NPC footing read), the mesher's collider
/// (<see cref="WalkThroughBlocks.CubeHasCollider"/>), the wet-cell rule (<see cref="World.WetCell.IsNonFullKey"/>) and
/// the airtightness exceptions in <c>GameContent</c>.
/// </summary>
public static class FurnitureLamps
{
    /// <summary>The suffix of the unlit twin, the same the Crystal Net uses for every switchable light.</summary>
    public const string OffSuffix = "_off";

    /// <summary>The seven lit lamp keys.</summary>
    public static readonly string[] LitKeys =
    {
        "table_lamp", "floor_lamp", "ceiling_lamp", "wall_lamp", "neon_tube", "light_panel", "ring_lamp",
    };

    /// <summary>True for a lit lamp key.</summary>
    public static bool IsLitKey(string? key)
        => key is "table_lamp" or "floor_lamp" or "ceiling_lamp" or "wall_lamp" or "neon_tube" or "light_panel" or "ring_lamp";

    /// <summary>True for a lamp key, lit or unlit (<c>table_lamp</c> and <c>table_lamp_off</c> alike).</summary>
    public static bool IsKey(string? key)
        => IsLitKey(key) || key is "table_lamp_off" or "floor_lamp_off" or "ceiling_lamp_off" or "wall_lamp_off"
            or "neon_tube_off" or "light_panel_off" or "ring_lamp_off";
}
