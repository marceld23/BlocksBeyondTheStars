// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The credit market on the server (epic #4243, docs/developer/ECONOMY.md): a counter's quote, buying and
/// selling.</summary>
public sealed partial class GameServer
{
    /// <summary>"Show me this counter" — answered with a <see cref="MarketQuote"/>.</summary>
    private void HandleMarketQuote(PlayerSession session, MarketQuoteIntent intent)
    {
    }

    /// <summary>Buy from or sell to a counter — answered with a <see cref="MarketTradeResult"/>, an inventory update and a
    /// fresh <see cref="MarketQuote"/>.</summary>
    private void HandleMarketTrade(PlayerSession session, MarketTradeIntent intent)
    {
    }
}
