// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The wallet (#4227, docs/developer/ECONOMY.md): credits are a number on the player — never an item, never lost on death,
/// never demanded by bandits, never drained over time, and never sent to anybody but their owner (they ride in the
/// owner's <c>InventoryUpdate</c>). Every change of a balance goes through <see cref="GrantCredits"/> or
/// <see cref="TrySpendCredits"/>, so no path can push a wallet below zero or past <see cref="MaxCredits"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The most a wallet holds — far above anything play reaches; it only keeps the number from overflowing.</summary>
    public const int MaxCredits = 999_999_999;

    /// <summary>Hands a character that never had a wallet (a save from before the currency) the starting balance, once.
    /// Call it wherever a player record is loaded — a joining player, and an offline player who is paid.</summary>
    private void OpenWallet(PlayerState state)
    {
        if (state.Credits < 0)
        {
            state.Credits = Math.Clamp(_content.Market.Rules.StartingCredits, 0, MaxCredits);
        }
    }

    /// <summary>Adds <paramref name="amount"/> credits (0 or less: nothing) to a wallet and returns what was really added
    /// (less only at <see cref="MaxCredits"/>). The caller sends the inventory update.</summary>
    private int GrantCredits(PlayerState state, int amount)
    {
        OpenWallet(state);
        if (amount <= 0)
        {
            return 0;
        }

        int added = Math.Min(amount, MaxCredits - state.Credits);
        state.Credits += added;
        return added;
    }

    /// <summary>Takes <paramref name="amount"/> credits out of a wallet when it holds that much; false (and nothing
    /// taken) otherwise. A cost of 0 or less always succeeds. The caller sends the inventory update.</summary>
    private bool TrySpendCredits(PlayerState state, int amount)
    {
        OpenWallet(state);
        if (amount <= 0)
        {
            return true;
        }

        if (state.Credits < amount)
        {
            return false;
        }

        state.Credits -= amount;
        return true;
    }

    /// <summary>Test seam: a player's balance.</summary>
    internal int CreditsForTest(string playerId) => FindSessionByPlayerId(playerId)?.State.Credits ?? -1;

    /// <summary>Test seam: sets a player's balance (clamped to 0..<see cref="MaxCredits"/>).</summary>
    internal void SetCreditsForTest(string playerId, int credits)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            session.State.Credits = Math.Clamp(credits, 0, MaxCredits);
        }
    }
}
