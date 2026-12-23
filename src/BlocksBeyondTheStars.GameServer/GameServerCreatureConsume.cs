// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Eating and consuming (food heals, poison harms).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Player eats/uses a consumable item. Server applies its effect and consumes one.</summary>
    public void ConsumeItem(string playerId, string itemKey)
    {
        var session = FindSessionByPlayerId(playerId);
        if (session is null)
        {
            return;
        }

        // #2202: a preparation from the bio lab starts its effect instead of being eaten like food; #4504: a plan (the
        // Guardian speeder plan) teaches its blueprint; #4574: an energy cell recharges the suit.
        if (TryTakePreparation(session, itemKey) || TryUsePlan(session, itemKey) || TryUseEnergyCell(session, itemKey))
        {
            return;
        }

        var p = session.State;
        var item = _content.GetItem(itemKey);
        if (item is null || item.Category != ItemCategory.Consumable)
        {
            Reject(session, "consume", "@srv.misc.not_consumable");
            return;
        }

        if (!p.Inventory.Has(itemKey, 1))
        {
            Reject(session, "consume", "@srv.misc.no_item");
            return;
        }

        p.Inventory.Remove(itemKey, 1);
        ApplyConsumeValues(p, item);
        if (item.ConsumeHunger > 0f)
        {
            RaiseGameEvent(session, GameEventKeys.EatAny, itemKey); // #2465
        }

        StartConsumeEffect(session, item); // #4188: a warm drink warms, an iced one cools
        SendInventory(session);
        SendPlayerState(session);
        if (p.Health <= 0f)
        {
            RespawnPlayer(session, "@srv.death.poison");
        }
    }

    /// <summary>What an item does to the body that uses it up: health (or poison), hunger and the suit's energy.</summary>
    private void ApplyConsumeValues(PlayerState p, ItemDefinition item)
    {
        if (item.ConsumeHealth > 0f)
        {
            p.Health = System.Math.Min(100f, p.Health + item.ConsumeHealth);
        }
        else if (item.ConsumeHealth < 0f)
        {
            DamagePlayer(p, -item.ConsumeHealth * BodyUpgrades.ToxinPass(BodyOf(p))); // bad food — harmless in Sandbox (#2712); #4543: the toxin filter
        }

        if (item.ConsumeHunger != 0f)
        {
            p.Hunger = System.Math.Min(100f, System.Math.Max(0f, p.Hunger + item.ConsumeHunger));
        }

        if (item.ConsumeEnergy > 0f)
        {
            p.SuitEnergy = System.Math.Min(MaxSuitEnergy(p), p.SuitEnergy + item.ConsumeEnergy); // #4574
        }
    }

    /// <summary>#4574: an energy cell is used up and fills the suit by its energy, up to what the suit holds (a worn battery
    /// counts). A suit that is full keeps the cell in the pack. True when <paramref name="itemKey"/> is a cell at all.</summary>
    private bool TryUseEnergyCell(PlayerSession session, string itemKey)
    {
        var item = _content.GetItem(itemKey);
        if (!ConsumableRules.IsEnergyCell(item))
        {
            return false;
        }

        var p = session.State;
        if (!p.Inventory.Has(itemKey, 1))
        {
            Reject(session, "consume", "@srv.misc.no_item");
        }
        else if (!ConsumableRules.SuitTakesEnergy(p.SuitEnergy, MaxSuitEnergy(p)))
        {
            Reject(session, "consume", "@srv.misc.energy_full");
        }
        else
        {
            p.Inventory.Remove(itemKey, 1);
            ApplyConsumeValues(p, item!);
            SendInventory(session);
            SendPlayerState(session);
        }

        return true;
    }

    /// <summary>#4574: the localized name of the first energy cell in the pockets, or empty — VEGA's low-energy line names it.</summary>
    private string EnergyCellName(PlayerSession session)
    {
        foreach (var slot in session.State.Inventory.Slots)
        {
            if (slot is not null && ConsumableRules.IsEnergyCell(_content.GetItem(slot.Item)))
            {
                return ItemDisplayName(session, slot.Item);
            }
        }

        return string.Empty;
    }

    /// <summary>#4188: starts the status effect a food or a drink carries (<see cref="ConsumableRules.EffectOf"/>) — leaf
    /// tea's and cocoa's cold ward, iced tea's heat ward. It follows the rules of every status effect: with a stronger
    /// one of its kind running, or three effects already, it does not start, and the item has fed all the same (unlike a
    /// lab preparation, which is refused and kept — a drink is food first). The first effect a player ever gets is
    /// explained by VEGA, as with a preparation. True when the effect started; the caller sends the player state.</summary>
    private bool StartConsumeEffect(PlayerSession session, ItemDefinition item)
    {
        var p = session.State;
        if (ConsumableRules.EffectOf(item) is not { } effect
            || Shared.Bio.PlayerEffects.Check(p.Effects, effect.Effect, effect.Level)
                is not (Shared.Bio.EffectAddResult.Applied or Shared.Bio.EffectAddResult.Refreshed))
        {
            return false;
        }

        BioLabSystem.StartEffect(p, effect);
        ShipAiHintOnce(session, "first_effect");
        return true;
    }

    private void HandleConsume(PlayerSession session, ConsumeItemIntent intent)
        => ConsumeItem(session.State.PlayerId, intent.ItemKey);
}
