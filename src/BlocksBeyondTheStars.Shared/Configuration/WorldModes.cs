// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Configuration;

/// <summary>
/// The world modes, in one place: their words, how a world's rules name one, and the rules each of them sets. The new-world
/// screen, <c>/gamemode</c>, the save's sidecar and the world list all read this table, so they never disagree.
/// <para>There is no stored mode: a world's mode is read back from its rules (<see cref="Of"/>).</para>
/// <list type="bullet">
/// <item><see cref="Sandbox"/>: everything is free, nothing hurts (<see cref="GameMode.Creative"/>).</item>
/// <item><see cref="Adventure"/>: like Explorer, but an empty stomach does no harm (<see cref="GameRules.HungerHurts"/>
/// off). The food bar stays and still runs down.</item>
/// <item><see cref="Explorer"/>: the whole game.</item>
/// <item><see cref="Hard"/>: Hard Survival, named by the death rule <see cref="DeathPenalty.Revive"/>.</item>
/// <item><see cref="Creative"/>: survival with a head start. The new-world screen no longer offers it; worlds that have it
/// keep it, and <c>/gamemode creative</c> still sets it.</item>
/// </list>
/// </summary>
public static class WorldModes
{
    public const string Explorer = "explorer";
    public const string Adventure = "adventure";
    public const string Creative = "creative";
    public const string Sandbox = "sandbox";
    public const string Hard = "hard";

    /// <summary>Every mode word.</summary>
    public static readonly IReadOnlyList<string> All = new[] { Sandbox, Adventure, Explorer, Hard, Creative };

    /// <summary>The modes the new-world screen offers, in its order.</summary>
    public static readonly IReadOnlyList<string> Offered = new[] { Sandbox, Adventure, Explorer, Hard };

    /// <summary>The locale key of a mode's name.</summary>
    public static string NameKey(string mode) => "ui.save.mode_" + mode;

    /// <summary>A typed mode word: English as on the new-world screen, the German words, and "survival" for Explorer. Null for
    /// an unknown word.</summary>
    public static string? FromWord(string? word) => (word ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "explorer" or "entdecker" or "survival" or "überleben" or "ueberleben" => Explorer,
        "adventure" or "abenteuer" => Adventure,
        "creative" or "kreativ" => Creative,
        "sandbox" or "sandkasten" => Sandbox,
        "hard" or "hardsurvival" or "überlebenskampf" or "ueberlebenskampf" => Hard,
        _ => null,
    };

    /// <summary>The mode a world's rules name. <paramref name="headStart"/>: one of the save's Creative options (all blueprints,
    /// all ships, the starter kit) is on. Sandbox wins over everything (nothing dies in a sandbox), then the death rule of Hard
    /// Survival; Creative comes before Adventure so that an existing world keeps its name.</summary>
    public static string Of(GameRules? rules, bool headStart)
    {
        if (rules?.GameMode == GameMode.Creative)
        {
            return Sandbox;
        }

        if (rules?.DeathPenalty == DeathPenalty.Revive)
        {
            return Hard;
        }

        if (headStart || rules?.CreativeFlight == true)
        {
            return Creative;
        }

        return rules is { HungerHurts: false } ? Adventure : Explorer;
    }

    /// <summary>Whether a mode comes with free flight, every blueprint, every ship and the starter kit.</summary>
    public static bool HasHeadStart(string mode) => mode is Sandbox or Creative;

    /// <summary>#4868: whether a new world of this mode shows its players the guided path unless they choose otherwise.</summary>
    public static bool StartsGuided(string mode) => mode == Adventure;

    /// <summary>
    /// Sets the rules a mode is made of on a running world that is in <paramref name="from"/> now.
    /// <para>Entering Hard Survival sets all of its levels, and switches space combat on where it was off (a hosted world):
    /// enemies nobody can hit are no difficulty. Leaving it puts back what still stands at Hard Survival's value; a level
    /// somebody changed by hand stays. The other modes share their levels, so switching between them touches none.</para>
    /// </summary>
    public static void Apply(GameRules rules, string mode, string from)
    {
        if (mode == Hard)
        {
            rules.PlanetEnemies = AlienActivity.Extreme;
            rules.Bandits = AlienActivity.Extreme;
            if (rules.SpaceNpcEnemies < AlienActivity.Frequent)
            {
                rules.SpaceNpcEnemies = AlienActivity.Frequent; // the one level that has a higher one: Extreme stays, also on the way back
            }

            rules.EnvironmentalHazards = HazardLevel.Hard;
            rules.OxygenConsumption = OxygenConsumption.Normal;
            rules.HungerConsumption = HungerConsumption.Normal;
            rules.DeathPenalty = DeathPenalty.Revive;
            AllowSpaceCombat(rules);
        }
        else if (from == Hard)
        {
            LeaveHard(rules);
        }

        rules.HungerHurts = mode != Adventure;
        rules.GameMode = mode == Sandbox ? GameMode.Creative : GameMode.Survival;
        rules.CreativeFlight = HasHeadStart(mode);
    }

    /// <summary>Lets the players' ships fight the enemies in space where the world had it switched off.</summary>
    private static void AllowSpaceCombat(GameRules rules)
    {
        if (rules.SpaceCombat == SpaceCombatMode.Off)
        {
            rules.SpaceCombat = SpaceCombatMode.PvE;
        }

        if (rules.ShipWeapons is ShipWeaponMode.Off or ShipWeaponMode.MiningOnly)
        {
            rules.ShipWeapons = ShipWeaponMode.NpcsOnly;
        }
    }

    /// <summary>Back to the ordinary levels where a rule still stands at Hard Survival's value. Slow oxygen and hunger count as
    /// its value too: that is what the mode set until 2026-12.</summary>
    private static void LeaveHard(GameRules rules)
    {
        if (rules.PlanetEnemies == AlienActivity.Extreme)
        {
            rules.PlanetEnemies = AlienActivity.Normal;
        }

        if (rules.Bandits == AlienActivity.Extreme)
        {
            rules.Bandits = AlienActivity.Normal;
        }

        if (rules.SpaceNpcEnemies == AlienActivity.Frequent)
        {
            rules.SpaceNpcEnemies = AlienActivity.Normal;
        }

        if (rules.EnvironmentalHazards == HazardLevel.Hard)
        {
            rules.EnvironmentalHazards = HazardLevel.Normal;
        }

        if (rules.OxygenConsumption == OxygenConsumption.Slow)
        {
            rules.OxygenConsumption = OxygenConsumption.Normal;
        }

        if (rules.HungerConsumption == HungerConsumption.Slow)
        {
            rules.HungerConsumption = HungerConsumption.Normal;
        }

        if (rules.DeathPenalty == DeathPenalty.Revive)
        {
            rules.DeathPenalty = DeathPenalty.Light;
        }
    }
}
