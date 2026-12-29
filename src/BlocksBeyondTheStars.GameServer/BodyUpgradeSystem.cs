// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="BodyUpgradeSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019).</summary>
internal interface IBodyUpgradeHost : IServerHost
{
    bool NearHealTankBlock(PlayerState player);

    bool NearImplantShop(PlayerState player, float reach);

    bool IsVisitingShip(string playerId);

    ShipState ShipOf(PlayerSession session);

    void Advance(PlayerSession session, string counter, int amount);

    bool PoiRevealed(string revealKey);

    void RevealPoi(string revealKey);
}

/// <summary>
/// Bionics and cyberware (#4531) on the server: what the installed parts add up to, where they may be changed, and the
/// achievements. Installing and removing itself is the ordinary equip intent (<see cref="EquipmentSystem"/>) on the six body
/// slots of the equipment; the formulas and caps are <see cref="BodyUpgrades"/>.
/// </summary>
internal sealed class BodyUpgradeSystem
{
    /// <summary>How far (blocks) from the cyborg trader's post parts can be changed: the whole shop room, its armchair
    /// included.</summary>
    internal const float ImplantShopReach = 8f;

    private readonly IBodyUpgradeHost _host;
    private readonly GameContent _content;

    internal BodyUpgradeSystem(IBodyUpgradeHost host, GameContent content)
    {
        _host = host;
        _content = content;
    }

    /// <summary>What a player's installed parts add up to: six slot reads, nothing cached that could go stale.</summary>
    internal BodyStats Of(PlayerState p) => BodyUpgrades.Of(p.Equipment, _content.GetItem);

    /// <summary>Whether parts can be changed where the player stands: at a placed heal tank, in a city's implant shop (#4619 —
    /// the shop is the place, whether its trader is at the counter or asleep), or aboard the own ship with a medbay (a guest's
    /// or a spacewalker's own medbay is out of reach).</summary>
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

        return !_host.OffGround(p.PlayerId) && (_host.NearHealTankBlock(p) || _host.NearImplantShop(p, ImplantShopReach));
    }

    /// <summary>Refuses a change of a body place away from a tank, an implant shop or a medbay; true when refused. Free
    /// building changes anywhere, like it crafts anywhere.</summary>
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

    /// <summary>Whether a player finds a place that lies <paramref name="gap"/> blocks away and that plain eyes find from
    /// <paramref name="range"/> blocks (#4540: Eagle Eyes reach further).</summary>
    internal bool Finds(PlayerSession session, double gap, float range)
        => gap <= range || (gap <= range * 2.0 && gap <= BodyUpgrades.SightRange(range, Of(session.State)));

    /// <summary>Puts a place on everyone's map when one of <paramref name="players"/> finds it. When only Eagle Eyes made the
    /// find, that player reads what they saw (<paramref name="nameFor"/>, in their language) — a place found the ordinary
    /// way stays without a message, as before.</summary>
    internal void FindPlace(string revealKey, IEnumerable<PlayerSession> players, Func<PlayerSession, double> gapTo, float range,
        Func<PlayerSession, string> nameFor)
    {
        if (_host.PoiRevealed(revealKey))
        {
            return;
        }

        PlayerSession? eagle = null;
        foreach (var s in players)
        {
            double gap = gapTo(s);
            if (gap <= range)
            {
                _host.RevealPoi(revealKey);
                return;
            }

            if (eagle is null && Finds(s, gap, range))
            {
                eagle = s;
            }
        }

        if (eagle is not null)
        {
            _host.RevealPoi(revealKey);
            _host.Send(eagle, new ServerMessage { Text = "@srv.body.eyes_found:" + nameFor(eagle) });
        }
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
