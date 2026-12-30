// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What VEGA says about better gear (#4829): the first weapon that beats the starting ones, the moment the radar scanner is
/// worth a word, and which of several possible blueprints she names first. Drills and weapons are compared through the item
/// data (<see cref="GearRules"/>), never by name. No state of its own: a tip's telling is a milestone like every other.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The context tip that names the gauss pistol and the vibro knife, once per save.</summary>
    internal const string BetterWeaponTip = "better_weapon";

    /// <summary>The same tip's line for a player who already knows the blueprint of a better weapon: build it.</summary>
    internal const string BetterWeaponBuildLine = "better_weapon_build";

    /// <summary>Wins (machines, robbers, animals) before VEGA talks about a better weapon.</summary>
    internal const int BetterWeaponAfterWins = 3;

    /// <summary>Whether the better-weapon tip fits now: the player fought a few times, owns nothing better than what they
    /// started with, has to build things at all, knows how crafting works — taught by the training, or done by themselves,
    /// so a player who left the training alone hears it too — and stands in a quiet moment (no fight, no scene, no
    /// journey).</summary>
    private bool BetterWeaponTipFits(PlayerSession session)
    {
        var p = session.State;
        return CounterOf(p, AchievementCounters.Defeat) >= BetterWeaponAfterWins
               && !p.Milestones.Contains("vega:hint:" + BetterWeaponTip)
               && Rules.CraftingCostsMaterialsFor(p.ModeOverride)
               && (OpportunityTipsOpen(session) || CounterOf(p, AchievementCounters.CraftAny) > 0)
               && BestWeaponDamage(session) <= GearRules.StarterDamagePerSecond(_content)
               && IncidentPersonRefusal(session) is null && IncidentDangerRefusal(session) is null
               && StagedMomentRefusal(session) is null && IncidentFlightRefusal(session) is null;
    }

    /// <summary>The localized name of the simplest weapon that beats the starting ones and whose blueprint the player knows
    /// already; empty when they know none.</summary>
    private string KnownBetterWeaponName(PlayerSession session)
    {
        float starter = GearRules.StarterDamagePerSecond(_content);
        var weapon = session.State.UnlockedBlueprints.SelectMany(bp => GearRules.BuiltWith(_content, bp))
            .Where(item => GearRules.DamagePerSecond(item.Tool) > starter)
            .OrderBy(item => GearRules.DamagePerSecond(item.Tool)).ThenBy(item => item.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        return weapon is null ? string.Empty : LocalizedName(session.Locale, weapon.NameKey, weapon.Key);
    }

    /// <summary>Whether the radar scanner is within reach for this player: they know the blueprint of a drill of the titanium
    /// drill's tier or own such a drill. Before that its parts cannot be had at all.</summary>
    private bool RadarScannerInReach(PlayerSession session)
        => OwnsGear(session, item => GearRules.IsDrillOfTier(item))
           || session.State.UnlockedBlueprints.Any(bp => GearRules.BuiltWith(_content, bp).Any(item => GearRules.IsDrillOfTier(item)));

    /// <summary>The order of VEGA's "you can unlock this now": a better drill, a better weapon, something for the ship, then
    /// the rest. A drill or weapon that is no better than what the player owns is one of the rest.</summary>
    private int BlueprintTipRank(PlayerSession session, BlueprintDefinition blueprint)
    {
        foreach (var item in GearRules.BuiltWith(_content, blueprint.Key))
        {
            if (item.Tool is { Kind: ToolKind.Drill } drill && !OwnsGear(session, own => IsDrillAsGood(own, drill)))
            {
                return 0;
            }

            if (GearRules.DamagePerSecond(item.Tool) is > 0f and var damage
                && damage > Math.Max(BestWeaponDamage(session), GearRules.StarterDamagePerSecond(_content)))
            {
                return 1;
            }
        }

        return blueprint.Category.StartsWith("Ship", StringComparison.Ordinal) ? 2 : 3;
    }

    /// <summary>Test seam: the blueprint VEGA would name next.</summary>
    internal string? NextBlueprintTipForTest(PlayerSession session) => AffordableBlueprint(session)?.Key;

    private static bool IsDrillAsGood(ItemDefinition own, ToolProperties drill)
        => GearRules.IsDrillOfTier(own, drill.Tier) && (own.Tool!.Tier > drill.Tier || own.Tool.MiningPower >= drill.MiningPower);

    /// <summary>Damage per second of the best weapon in the backpack and the ship's hold.</summary>
    private float BestWeaponDamage(PlayerSession session)
    {
        float best = 0f;
        foreach (var slot in session.State.Inventory.Slots.Concat(ShipOf(session).Cargo.Slots))
        {
            if (slot is { IsEmpty: false })
            {
                best = Math.Max(best, GearRules.DamagePerSecond(_content.GetItem(slot.Item)?.Tool));
            }
        }

        return best;
    }

    private bool OwnsGear(PlayerSession session, Func<ItemDefinition, bool> test)
        => GearRules.Holds(_content, session.State.Inventory, test) || GearRules.Holds(_content, ShipOf(session).Cargo, test);
}
