// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4435: the two Guardian ships of <c>data/ships.json</c> — the ones a player claims from their wrecks — and the space
/// enemies that fly them. Every hostile drone in space is the hull of <see cref="Drone"/>, every UFO the hull of
/// <see cref="Ufo"/>, at the same block scale as the player's own ship, so a claimed Guardian drone and a hostile one are the
/// same size and shape. The one place that names the two ship keys: the server builds the enemies' hulls with them, the
/// client the Codex portraits.
/// </summary>
public static class GuardianShips
{
    /// <summary>The Guardian drone (layout <c>ship_guardian_drone</c>).</summary>
    public const string Drone = "guardian_drone";

    /// <summary>The Guardian UFO (layout <c>ship_guardian_ufo</c>).</summary>
    public const string Ufo = "guardian_ufo";

    /// <summary>The ship whose hull a space enemy of this <c>data/enemies.json</c> key flies, or null for every enemy that
    /// keeps its own model.</summary>
    public static string? ForEnemy(string? enemyKey) => enemyKey switch
    {
        EnemyCatalog.SpaceDrone => Drone,
        EnemyCatalog.Ufo => Ufo,
        _ => null,
    };
}
