// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The rules of the shock cuffs (#4481, a tool with <see cref="ToolProperties.Arrest"/>) and the police missions (#4482) —
/// one place for the numbers the server applies and the tests pin. A cuffs hit on a robber on foot (the Codex's
/// <c>bandit</c> and <c>bandit_gunner</c>) does no damage: the first one knocks him down — he lies on the ground for
/// <see cref="KnockDownSeconds"/>, neither moving nor fighting, then gets up again; a second one while he lies arrests him:
/// he is cuffed and led away, carrying nothing off and dropping nothing. Animals and machines are never knocked down.
/// </summary>
public static class ArrestRules
{
    /// <summary>How long a robber lies on the ground after the first cuffs hit (Justus: "he falls over and gets up again
    /// after 2 seconds").</summary>
    public const double KnockDownSeconds = 2.0;

    /// <summary>The objective target of a police mission: the wanted robber, caught with the cuffs (fighting does not count).</summary>
    public const string WantedTarget = "wanted_robber";

    /// <summary>How far outside the settlement's footprint a wanted robber hides, in blocks.</summary>
    public const float HideoutMargin = 22f;

    /// <summary>A wanted robber never appears with a player closer to his hideout than this (blocks).</summary>
    public const float SpawnClearance = 16f;

    /// <summary>Seconds a wanted robber beaten in a fight (or otherwise gone) stays away before he is back at his hideout.</summary>
    public const double ReturnSeconds = 60.0;

    /// <summary>Seconds between two tries to place a wanted robber that could not be placed (no free spot, a player on it).</summary>
    public const double RetrySeconds = 3.0;

    /// <summary>The funny robber nicknames (<c>mission.police.robber.1</c> … ): append only — a held mission names its
    /// robber by the number in its id.</summary>
    public const int NicknameCount = 12;

    /// <summary>The locale key of nickname <paramref name="index"/> (1-based; out of range wraps into the list).</summary>
    public static string NicknameKey(int index)
        => "mission.police.robber." + ((((index - 1) % NicknameCount) + NicknameCount) % NicknameCount + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
