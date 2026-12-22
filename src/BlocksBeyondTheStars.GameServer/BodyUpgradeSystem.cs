// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="BodyUpgradeSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019).</summary>
internal interface IBodyUpgradeHost : IServerHost
{
    bool NearHealTankBlock(PlayerState player);

    bool IsVisitingShip(string playerId);

    ShipState ShipOf(PlayerSession session);

    void Advance(PlayerSession session, string counter, int amount);
}

/// <summary>
/// Bionics and cyberware (#4531) on the server: what the installed parts add up to, where they may be changed, and the
/// achievements. Installing and removing itself is the ordinary equip intent (<see cref="EquipmentSystem"/>) on the six body
/// slots of the equipment; the formulas and caps are <see cref="BodyUpgrades"/>.
/// </summary>
internal sealed class BodyUpgradeSystem
{
    private readonly IBodyUpgradeHost _host;
    private readonly GameContent _content;

    internal BodyUpgradeSystem(IBodyUpgradeHost host, GameContent content)
    {
        _host = host;
        _content = content;
    }

    /// <summary>What a player's installed parts add up to: six slot reads, nothing cached that could go stale.</summary>
    internal BodyStats Of(PlayerState p) => BodyUpgrades.Of(p.Equipment, _content.GetItem);

    /// <summary>Whether parts can be changed where the player stands: at a placed heal tank, or aboard the own ship with a
    /// medbay (a guest's or a spacewalker's own medbay is out of reach).</summary>
    internal bool ChangeHere(PlayerSession session)
    {
        var p = session.State;
        if (p.InEva)
        {
            return false;
        }

        if (p.AboardShip && !_host.IsVisitingShip(p.PlayerId) && _host.ShipOf(session).HasModule(BodyUpgrades.ShipModule))
        {
            return true;
        }

        return !_host.InSpace(p.PlayerId) && _host.NearHealTankBlock(p);
    }

    /// <summary>Refuses a change of a body place away from a tank or medbay; true when refused. Free building changes
    /// anywhere, like it crafts anywhere.</summary>
    internal bool ChangeRefused(PlayerSession session, int slot)
    {
        if (!EquipSlots.IsBody((EquipSlot)slot)
            || !_host.Rules.CraftingCostsMaterialsFor(session.State.ModeOverride)
            || ChangeHere(session))
        {
            return false;
        }

        _host.Reject(session, "equip", "@srv.body.need_heal_tank");
        return true;
    }

    /// <summary>A part went in: the achievements count it, and a complete body.</summary>
    internal void OnInstalled(PlayerSession session)
    {
        int filled = 0;
        int second = 0;
        foreach (var place in BodyUpgrades.Places)
        {
            if (session.State.Equipment.Slots[(int)place] is { IsEmpty: false } stack
                && _content.GetItem(ItemKey.Base(stack.Item))?.Body is { } part)
            {
                filled++;
                second += part.Tier >= 2 ? 1 : 0;
            }
        }

        _host.Advance(session, AchievementCounters.BodyInstalled, 1);
        if (filled == BodyUpgrades.Places.Count)
        {
            _host.Advance(session, AchievementCounters.BodyComplete, 1);
        }

        if (second == BodyUpgrades.Places.Count)
        {
            _host.Advance(session, AchievementCounters.BodyMaster, 1);
        }
    }
}
