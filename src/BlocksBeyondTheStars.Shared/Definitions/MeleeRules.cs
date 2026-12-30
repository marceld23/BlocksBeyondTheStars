// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// One rule for server and client (#2280): what a punch with the bare hand does. Fists are the weakest way to fight —
/// 5 damage at most once every 1.2 s (≈ 4.2 per second) sits just under the machete (7 damage, 1.5 s ≈ 4.7 per
/// second), so the first crafted weapon is always an upgrade. Fists used to hit for 15 with no cooldown at all, which
/// out-damaged the machete and most early weapons when clicked fast. The server applies the damage and holds back a
/// punch thrown too early; the client gates its own swing on the same cooldown so the animation never promises a hit
/// the server drops. A tool that is not a weapon (a drill, a scanner, a gadget) hits exactly like the bare hand too
/// (#2306) — <b>tools dig, weapons fight</b>. Before that rule a drill hit for 15 + tier · 10 with no cooldown and no
/// energy cost, so the starting drill was a better weapon than the machete; now every non-weapon shares the fist's
/// damage, the fist's cooldown and the fist's cooldown timer (switching from the drill to the fist does not reset it),
/// and no suit energy is charged for the punch.
/// </summary>
public static class MeleeRules
{
    /// <summary>Damage of one bare-hand punch, before the bio lab's strength factor.</summary>
    public const float FistDamage = 5f;

    /// <summary>Seconds between two bare-hand punches, before the bio lab's reflex factor.</summary>
    public const float FistCooldownSeconds = 1.2f;

    /// <summary>Seconds between two swings of a weapon whose data names no cooldown and that costs no suit energy (B44).</summary>
    public const float DefaultWeaponCooldownSeconds = 1.5f;

    /// <summary>How much earlier than <see cref="FistCooldownSeconds"/> the server still accepts a punch. The client gates
    /// its swing on the exact cooldown, but network jitter can deliver two punches closer together than they were thrown
    /// — without this slack the second one would be dropped although the client showed it. Even punching on the very
    /// edge of the slack stays weaker per second than the machete.</summary>
    public const float FistJitterToleranceSeconds = 0.1f;

    /// <summary>How much earlier than its cooldown the server still accepts a swing or shot of a weapon (#4526): the
    /// fist's value, one and a half server ticks. The client gates on the exact cooldown by its own clock, but the
    /// server reads the swings once per tick (15 a second), so two swings thrown one cooldown apart can be read up to
    /// a tick closer together. Without the slack the second one was dropped although the client had shown it — 5 to
    /// 10 % of the swings of a player who clicks fast.</summary>
    public const float WeaponJitterToleranceSeconds = 0.1f;

    /// <summary>Whether a weapon that is due at <paramref name="readyAt"/> may swing at <paramref name="now"/>
    /// (#4526) — from <see cref="WeaponJitterToleranceSeconds"/> before its cooldown ends.</summary>
    public static bool WeaponSwingDue(double now, double readyAt) => now >= readyAt - WeaponJitterToleranceSeconds;

    /// <summary>When a weapon that swings at <paramref name="now"/> is due again (#4526): one cooldown after the moment
    /// it WAS due, not after a swing that came in early. So the slack never adds up to more swings per second than
    /// the cooldown allows (the held beam and the speeder's laser count the same way).</summary>
    public static double NextWeaponSwingAt(double now, double readyAt, double cooldownSeconds)
        => System.Math.Max(now, readyAt) + System.Math.Max(0.0, cooldownSeconds);

    /// <summary>True when the held "tool" is the bare hand: nothing in the slot, or an item without tool properties
    /// (a block, food, a material) — the server resolves both to <see cref="ToolKind.None"/>.</summary>
    public static bool IsBareHand(ToolProperties? tool) => tool is null || tool.Kind == ToolKind.None;

    /// <summary>True when a hit with the held item is a punch (#2306): the bare hand, or any tool that is not a weapon
    /// — a drill, a scanner, a gadget. Server and client gate and damage such a hit by the <c>Fist*</c> rules above;
    /// only a <see cref="ToolKind.Weapon"/> brings its own damage, cooldown, reach and energy cost.</summary>
    public static bool IsPunch(ToolProperties? tool) => tool is null || tool.Kind != ToolKind.Weapon;

    /// <summary>The reach in blocks of a hit without a longer weapon — the bare hand, a tool, a melee weapon. A weapon whose
    /// <see cref="ToolProperties.Range"/> is longer fights at range (<see cref="IsRanged"/>).</summary>
    public const float MeleeReach = 6f;

    /// <summary>True for a weapon that fights at range (#2800): its range is longer than <see cref="MeleeReach"/> — the
    /// pistols and blasters, never a blade, a club or a spear. The server aims its hits by it; the client holds such a
    /// weapon as a gun (the recoil, not the slash) and falls back to a beam effect for it. The client used to guess it from
    /// the item key, and the plasma sword ("plasma") was held like a gun.</summary>
    public static bool IsRanged(ToolProperties? tool) => tool is { Kind: ToolKind.Weapon } && tool.Range > MeleeReach;

    /// <summary>The refusal of a shot when the suit is too empty.</summary>
    public const string NoEnergyToken = "@srv.attack.no_energy";

    /// <summary>The same refusal for a melee weapon. A blade does not shoot, so it reads <see cref="NoEnergyMeleeKey"/>;
    /// it is an argument and not a token of its own because an older client would show an unknown key as it is — this way
    /// it keeps the sentence it knows.</summary>
    public const string NoEnergyMeleeToken = NoEnergyToken + ":melee";

    /// <summary>The locale key of the melee weapon's sentence, which names the remedy — see <see cref="ReasonKey"/>.</summary>
    public const string NoEnergyMeleeKey = "srv.attack.no_energy_melee";

    /// <summary>The locale key a client shows for a server token's key and argument: the energy refusal of a melee weapon
    /// reads <see cref="NoEnergyMeleeKey"/>; every other token is its own key.</summary>
    public static string ReasonKey(string key, string? arg)
        => "@" + key + ":" + arg == NoEnergyMeleeToken ? NoEnergyMeleeKey : key;
}
