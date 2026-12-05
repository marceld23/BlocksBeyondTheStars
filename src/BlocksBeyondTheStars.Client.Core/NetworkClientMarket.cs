// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The credit market on the wire (epic #4243): the trade screen asks for the quote of the counter it is bound
    /// to and buys or sells there; the server answers with the counter as this player sees it and with how a trade went.
    /// Every price is the server's — nothing sent here carries one.</summary>
    public sealed partial class NetworkClient
    {
        /// <summary>A counter as this player sees it right now (purse, lots, what it buys).</summary>
        public event Action<MarketQuote>? MarketQuoteReceived;

        /// <summary>How a purchase or sale went.</summary>
        public event Action<MarketTradeResult>? MarketTradeResultReceived;

        /// <summary>Asks for the quote of a counter: a vendor NPC (<paramref name="vendorId"/>), a trade machine in reach
        /// (<paramref name="machineTheme"/>), or the ship's own console (0 and empty).</summary>
        public void SendMarketQuote(int vendorId, string machineTheme)
            => Send(new MarketQuoteIntent { VendorId = vendorId, MachineTheme = machineTheme ?? string.Empty });

        /// <summary>Buys <paramref name="lots"/> lots of <paramref name="lot"/> units of <paramref name="item"/> at a counter.</summary>
        public void SendMarketBuy(int vendorId, string machineTheme, string item, int lot, int lots)
            => Send(new MarketTradeIntent { VendorId = vendorId, MachineTheme = machineTheme ?? string.Empty, Item = item, Lot = lot, Count = lots });

        /// <summary>Sells <paramref name="units"/> units of <paramref name="item"/> to a counter.</summary>
        public void SendMarketSell(int vendorId, string machineTheme, string item, int units)
            => Send(new MarketTradeIntent { VendorId = vendorId, MachineTheme = machineTheme ?? string.Empty, Sell = true, Item = item, Count = units });

        /// <summary>Buys the blueprint a counter has on offer.</summary>
        public void SendMarketBuyBlueprint(int vendorId, string machineTheme, string blueprint)
            => Send(new MarketTradeIntent { VendorId = vendorId, MachineTheme = machineTheme ?? string.Empty, Blueprint = blueprint });
    }
}
