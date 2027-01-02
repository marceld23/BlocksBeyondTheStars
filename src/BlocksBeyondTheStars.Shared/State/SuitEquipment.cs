// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.State;

/// <summary>
/// Suit equipment effects derived from the gear a player <b>wears</b> in the suit's slots (#2110,
/// <see cref="EquipSlot"/>; until then a piece worked as soon as it was anywhere in the backpack, #1270). One
/// formula for both sides: the server applies it to vitals/combat, the client shows the same numbers in the
/// inventory's equipment row and sizes the HUD oxygen bar with it, so what the player reads can never drift from
/// what the server does. Data-driven via the item definitions (<c>equipSlot</c>, <c>armorResistance</c>,
/// <c>oxygenBonus</c>, <c>thermalInsulation</c>, <c>corrosionResistance</c>, <c>fallProtection</c>,
/// <c>climbGrip</c>, <c>jumpBoost</c>, <c>suitEnergyBonus</c>, <c>scanKnowledgeMultiplier</c>). The <c>carried</c>
/// predicates take "is this key worn".
/// </summary>
public static class SuitEquipment
{
    /// <summary>Fall protection adds up (the boots today), but the sum never goes above this. Only one worn piece that is
    /// better all by itself (the grav boots, #4918) raises the limit, and only to its own value.</summary>
    public const float MaxFallProtection = 0.75f;

    /// <summary>Total fall protection (0..0.75, with grav boots 0.95) of the worn gear (#2110). <paramref name="extra"/>: what
    /// a changed piece and a preparation add, under the same limit.</summary>
    public static float FallProtection(IEnumerable<ItemDefinition> items, Func<string, bool> worn, float extra = 0f)
    {
        float sum = 0f;
        float limit = MaxFallProtection;
        foreach (var item in items)
        {
            if (item.FallProtection > 0f && worn(item.Key))
            {
                sum += item.FallProtection;
                limit = Math.Max(limit, item.FallProtection);
            }
        }

        return Math.Min(limit, Math.Min(limit, sum) + extra);
    }

    /// <summary>Climbing gear never makes the grip endless.</summary>
    public const float MaxClimbGrip = 0.8f;

    /// <summary>The share of a wall climber's grip drain the worn gear takes away (#2192, 0..0.8) — the best worn piece
    /// counts, gloves and claws do not stack.</summary>
    public static float ClimbGrip(IEnumerable<ItemDefinition> items, Func<string, bool> worn)
    {
        float best = 0f;
        foreach (var item in items)
        {
            if (item.ClimbGrip > best && worn(item.Key))
            {
                best = item.ClimbGrip;
            }
        }

        return Math.Min(MaxClimbGrip, best);
    }

    /// <summary>Whether the worn gear holds on icy walls (#2192, the climbing claws).</summary>
    public static bool ClimbIce(IEnumerable<ItemDefinition> items, Func<string, bool> worn)
    {
        foreach (var item in items)
        {
            if (item.ClimbIce && worn(item.Key))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Spring gear never more than doubles a jump.</summary>
    public const float MaxJumpBoost = 1f;

    /// <summary>How much higher the worn gear lets the player jump (#2295, 0..1; 0.6 = about 60 % higher) — the best worn
    /// piece counts. The client scales its jump with it; the server keeps no jump of its own.</summary>
    public static float JumpBoost(IEnumerable<ItemDefinition> items, Func<string, bool> worn)
    {
        float best = 0f;
        foreach (var item in items)
        {
            if (item.JumpBoost > best && worn(item.Key))
            {
                best = item.JumpBoost;
            }
        }

        return Math.Min(MaxJumpBoost, best);
    }

    /// <summary>Suit energy without a battery (#2297) — what a fresh pilot starts with.</summary>
    public const float BaseSuitEnergy = 100f;

    /// <summary>Maximum suit energy (#2297) — base 100 plus the best worn battery's bonus. Like the oxygen tanks only the
    /// highest bonus counts; wearing several does not stack.</summary>
    public static float MaxSuitEnergy(IEnumerable<ItemDefinition> items, Func<string, bool> worn)
    {
        float bonus = 0f;
        foreach (var item in items)
        {
            if (item.SuitEnergyBonus > bonus && worn(item.Key))
            {
                bonus = item.SuitEnergyBonus;
            }
        }

        return BaseSuitEnergy + bonus;
    }

    /// <summary>#3292: the most a trader ever takes off — the whole flower set.</summary>
    public const float MaxTraderDiscount = 0.25f;

    /// <summary>The trader discount of the worn gear (#3292, 0..0.25): the worn pieces add up (the wreath and the bracelets),
    /// capped. What a player trades with is the best of this and the discount of an ally near them — the server's rule.</summary>
    public static float TraderDiscount(IEnumerable<ItemDefinition> items, Func<string, bool> worn)
    {
        float sum = 0f;
        foreach (var item in items)
        {
            if (item.TraderDiscount > 0f && worn(item.Key))
            {
                sum += item.TraderDiscount;
            }
        }

        return Math.Min(MaxTraderDiscount, sum);
    }

    /// <summary>#3291: whether the worn gear is the full robber disguise — a disguise piece for the head AND one for the
    /// chest. The mask alone or the jacket alone fools nobody.</summary>
    public static bool BanditDisguised(IEnumerable<ItemDefinition> items, Func<string, bool> worn)
    {
        bool head = false, chest = false;
        foreach (var item in items)
        {
            if (!item.BanditDisguise || !worn(item.Key))
            {
                continue;
            }

            head |= item.EquipSlot == EquipSlots.Head;
            chest |= item.EquipSlot == EquipSlots.Chest;
        }

        return head && chest;
    }

    /// <summary>#3337: whether the worn gear is the full Ressaw diving suit — a flagged piece in each of the head, chest,
    /// legs and feet slots. Three pieces are not enough: only the whole suit keeps Ressaw out.</summary>
    public static bool RessawSuitComplete(IEnumerable<ItemDefinition> items, Func<string, bool> worn)
        => FullSuit(items, worn, static item => item.RessawSuit);

    /// <summary>#4446: whether the worn gear is the full DISTRU protective suit — a flagged piece in each of the head, chest,
    /// legs and feet slots. Three pieces do nothing special: only the closed suit filters a toxic world's air.</summary>
    public static bool DistruSuitComplete(IEnumerable<ItemDefinition> items, Func<string, bool> worn)
        => FullSuit(items, worn, static item => item.DistruSuit);

    /// <summary>#4930: whether the worn gear is the full Aquaris armour — a flagged piece in each of the head, chest, legs and
    /// feet slots. Three pieces are ordinary armour; what the whole set does in water is in <see cref="AquarisSuitRules"/>.</summary>
    public static bool AquarisSuitComplete(IEnumerable<ItemDefinition> items, Func<string, bool> worn)
        => FullSuit(items, worn, static item => item.AquarisSuit);

    /// <summary>Whether a piece that belongs to the set is worn in each of the head, chest, legs and feet slots.</summary>
    private static bool FullSuit(IEnumerable<ItemDefinition> items, Func<string, bool> worn, Func<ItemDefinition, bool> ofTheSet)
    {
        bool head = false, chest = false, legs = false, feet = false;
        foreach (var item in items)
        {
            if (!ofTheSet(item) || !worn(item.Key))
            {
                continue;
            }

            head |= item.EquipSlot == EquipSlots.Head;
            chest |= item.EquipSlot == EquipSlots.Chest;
            legs |= item.EquipSlot == EquipSlots.Legs;
            feet |= item.EquipSlot == EquipSlots.Feet;
        }

        return head && chest && legs && feet;
    }

    /// <summary>#3339: the plain suit lamp — the lamp VEGA names when it is dark and the player has none.</summary>
    public const string SuitLampKey = "suit_lamp";

    /// <summary>#3339: whether a piece is a lamp the lamp key switches — the plain suit lamp, a lamp that keeps the night
    /// sight running while it shines (<see cref="ItemDefinition.NightSight"/>, the Ressaw lamp), or the floating light stones
    /// (<see cref="ItemDefinition.LightStones"/>, #4928). Server and client ask this one question, so they never disagree about
    /// which pieces the key switches. Which of them throws a beam: <see cref="IsBeamLamp"/>.</summary>
    public static bool IsLamp(ItemDefinition? def) => def != null && (IsBeamLamp(def) || def.LightStones);

    /// <summary>#4928: whether a lamp shines as a beam from the helmet. The light stones light all around instead.</summary>
    public static bool IsBeamLamp(ItemDefinition? def) => def != null && (def.Key == SuitLampKey || def.NightSight);

    /// <summary>#4928: what shines on a player whose lamp key is <paramref name="on"/>. Worn light stones win over every lamp with
    /// a beam: everybody starts with a suit lamp on, so putting the stones on is a choice, and it has to show. Only the beam
    /// rests then; a lamp's night sight goes on, the server keeps it running by the key alone. The one rule for the server's
    /// mask, the own view, the other players and the gear strip.</summary>
    public static LampShine ShineOf(bool on, bool stones, bool beamLamp)
        => !on ? LampShine.Dark : stones ? LampShine.Stones : beamLamp ? LampShine.Beam : LampShine.Dark;

    /// <summary>#4917: whether a worn piece has a rocket (<see cref="ItemDefinition.Thrust"/>). Takes the keys of the worn
    /// slots and looks at nothing else, so it may be asked every frame.</summary>
    public static bool WearsThrust(IEnumerable<string?> wornKeys, Func<string, ItemDefinition?> lookup)
        => WearsOne(wornKeys, lookup, static def => def.Thrust);

    /// <summary>#4917: whether a worn piece has a wing (<see cref="ItemDefinition.Wing"/>); see <see cref="WearsThrust"/>.</summary>
    public static bool WearsWing(IEnumerable<string?> wornKeys, Func<string, ItemDefinition?> lookup)
        => WearsOne(wornKeys, lookup, static def => def.Wing);

    /// <summary>#4918: the numbers of the worn grav boots, or null without them; see <see cref="WearsThrust"/>.</summary>
    public static GravBootsProperties? WornGravBoots(IEnumerable<string?> wornKeys, Func<string, ItemDefinition?> lookup)
    {
        foreach (string? key in wornKeys)
        {
            if (!string.IsNullOrEmpty(key) && lookup(key!)?.GravBoots is { } boots)
            {
                return boots;
            }
        }

        return null;
    }

    private static bool WearsOne(IEnumerable<string?> wornKeys, Func<string, ItemDefinition?> lookup, Func<ItemDefinition, bool> has)
    {
        foreach (string? key in wornKeys)
        {
            if (!string.IsNullOrEmpty(key) && lookup(key!) is { } def && has(def))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A rank for "the best piece for a slot" — what the one-time migration and a full backpack pick by.</summary>
    public static float Rank(ItemDefinition def)
        => def.OxygenBonus * 10f + def.SuitEnergyBonus * 10f + def.ThermalInsulation * 100f + def.CorrosionResistance * 100f
           + def.ArmorResistance * 100f + def.FallProtection * 100f + def.ClimbGrip * 100f + def.JumpBoost * 100f + 1f;

    /// <summary>The one-time migration of a save written before the slots existed (#2110): for every empty slot, the
    /// best wearable piece in the backpack moves into it (one of each — a second helmet stays in the pack). Deterministic,
    /// so the same save always migrates the same way. Returns how many pieces moved.</summary>
    public static int MigrateIntoSlots(Inventory backpack, Inventory equipment, Func<string, ItemDefinition?> lookup)
    {
        int moved = 0;
        for (int slot = 0; slot < equipment.SlotCount; slot++)
        {
            if (equipment.Slots[slot] is { IsEmpty: false })
            {
                continue;
            }

            int best = -1;
            float bestRank = -1f;
            for (int i = 0; i < backpack.SlotCount; i++)
            {
                if (backpack.Slots[i] is not { IsEmpty: false } stack)
                {
                    continue;
                }

                var def = lookup(ItemKey.Base(stack.Item));
                if (def?.EquipSlot is null || !EquipSlots.Accepts((EquipSlot)slot, def.EquipSlot))
                {
                    continue;
                }

                float rank = Rank(def);
                if (rank > bestRank)
                {
                    bestRank = rank;
                    best = i;
                }
            }

            if (best < 0)
            {
                continue;
            }

            var chosen = backpack.Slots[best]!;
            equipment.SetSlot(slot, new ItemStack(chosen.Item, 1));
            chosen.Count -= 1;
            if (chosen.Count <= 0)
            {
                backpack.SetSlot(best, null);
            }

            moved++;
        }

        return moved;
    }
    /// <summary>Armour pieces add up, but never block everything.</summary>
    public const float MaxArmorResistance = 0.75f;

    /// <summary>Hard ceiling for thermal insulation — even the best rig never makes the suit free to run.</summary>
    public const float MaxThermalInsulation = 0.9f;

    /// <summary>Suit oxygen without any tank.</summary>
    public const float BaseOxygen = 100f;

    /// <summary>Total physical-damage resistance (0..0.75): every carried armour piece counts, summed.</summary>
    public static float ArmorResistance(IEnumerable<ItemDefinition> items, Func<string, bool> carried)
    {
        float sum = 0f;
        foreach (var item in items)
        {
            if (item.ArmorResistance > 0f && carried(item.Key))
            {
                sum += item.ArmorResistance;
            }
        }

        return Math.Min(MaxArmorResistance, sum);
    }

    /// <summary>Maximum suit oxygen — base 100 plus the best carried tank's bonus. Tanks are tiered
    /// (I/II/III), so only the highest bonus counts; carrying several does not stack.</summary>
    public static float MaxOxygen(IEnumerable<ItemDefinition> items, Func<string, bool> carried)
    {
        float bonus = 0f;
        foreach (var item in items)
        {
            if (item.OxygenBonus > bonus && carried(item.Key))
            {
                bonus = item.OxygenBonus;
            }
        }

        return BaseOxygen + bonus;
    }

    /// <summary>Best carried thermal insulation 0..0.9 (#669): the fraction of heat/cold/vacuum suit stress
    /// the gear absorbs. Like the oxygen tanks, only the BEST piece counts — liners are tiered.</summary>
    public static float ThermalInsulation(IEnumerable<ItemDefinition> items, Func<string, bool> carried)
    {
        float best = 0f;
        foreach (var item in items)
        {
            if (item.ThermalInsulation > best && carried(item.Key))
            {
                best = item.ThermalInsulation;
            }
        }

        return Math.Min(MaxThermalInsulation, best);
    }

    /// <summary>Hard ceiling for corrosion resistance — corrosive air always bites a little (#2026).</summary>
    public const float MaxCorrosionResistance = 0.8f;

    /// <summary>Best carried corrosion resistance 0..0.8 (#2026): the fraction of a toxic world's corrosive-air damage the
    /// suit keeps out. Tiered like the thermal liners that carry it — only the BEST piece counts.</summary>
    public static float CorrosionResistance(IEnumerable<ItemDefinition> items, Func<string, bool> carried)
    {
        float best = 0f;
        foreach (var item in items)
        {
            if (item.CorrosionResistance > best && carried(item.Key))
            {
                best = item.CorrosionResistance;
            }
        }

        return Math.Min(MaxCorrosionResistance, best);
    }

    /// <summary>Best scanner knowledge multiplier from carried scanners (1 = no bonus).</summary>
    public static float ScanMultiplier(IEnumerable<ItemDefinition> items, Func<string, bool> carried)
    {
        float best = 1f;
        foreach (var item in items)
        {
            if (item.ScanKnowledgeMultiplier > best && carried(item.Key))
            {
                best = item.ScanKnowledgeMultiplier;
            }
        }

        return best;
    }

    /// <summary>Suit gear: armour / oxygen / insulation items plus the wearable suit modules (lamp, jetpack,
    /// extractors, stealth, teleporter, comms/scanners) — the crafting "Suit" filter and the inventory's
    /// Suit tab list exactly these.</summary>
    public static bool IsSuitGear(ItemDefinition def)
    {
        if (def.Body is not null)
        {
            return false; // #4532: bionics and cyberware are the body's, not the suit's
        }

        if (!string.IsNullOrEmpty(def.EquipSlot))
        {
            return true; // #2110: everything with a slot is suit gear
        }

        if (def.ArmorResistance > 0f || def.OxygenBonus > 0f || def.ThermalInsulation > 0f || def.CorrosionResistance > 0f)
        {
            return true;
        }

        switch (def.Key)
        {
            case "suit_lamp":
            case "jetpack":
            case "oxygen_extractor":
            case "stealth_suit":
            case "suit_teleporter":
            case "quantum_teleporter":
            case "comm_radio":
            case "radar_scanner":
                return true;
            default:
                return false;
        }
    }
}
