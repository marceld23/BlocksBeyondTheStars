// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What VEGA gives a player: a blueprint (#4872) or items (#4876) — for a finished step, an order, a section.</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// VEGA gives the player a blueprint, whatever it builds on. That is no research: no <c>research:any</c>, nothing for the
    /// "Researcher" ladder. False when the player knows it already (or it does not exist).
    /// </summary>
    private bool GiveBlueprint(PlayerSession s, string key)
    {
        if (_content.GetBlueprint(key) is not { } blueprint || !s.State.UnlockedBlueprints.Add(key))
        {
            return false;
        }

        Send(s, new ServerMessage
        {
            Text = Localize(s.Locale, "srv.path.blueprint").Replace("{name}", LocalizedName(s.Locale, blueprint.NameKey, blueprint.Key)),
        });
        SendInventory(s);
        MarkJournalDirty(s);
        _repo.SavePlayer(s.State);
        return true;
    }

    /// <summary>
    /// Hands items over, all or nothing: into the backpack, what does not fit into the hold of the player's own ship. False
    /// when there is no room — then nothing was given and the caller keeps the debt. Never onto the ground.
    /// </summary>
    private bool HandOver(PlayerSession s, IReadOnlyList<ItemAmount> items)
    {
        var pool = MaterialPool.WithParkedHold(_content, s.State, ShipOf(s)); // the player's own ship, never the cursor's
        if (!pool.CanFit(items))
        {
            return false;
        }

        foreach (var item in items)
        {
            pool.Add(item.Item, item.Count);
        }

        SendInventory(s);
        _repo.SavePlayer(s.State);
        return true;
    }
}
