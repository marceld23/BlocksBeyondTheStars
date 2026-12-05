// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>
/// Server → client (#3292, the flower set): the trader discount this player trades with right now — the best of their
/// own worn discount and that of an ally wearing flowers near them on the same world. Pushed when it changes (looked at
/// once a second), so the trade screen shows the badge and whose flowers give it. The prices themselves come with the
/// quote, already discounted by the server (<c>MarketMath</c>).
/// </summary>
public sealed class TraderDiscountInfo
{
    /// <summary>The discount in whole percent, 0..25 (0 = none).</summary>
    public int Percent { get; set; }

    /// <summary>The ally whose flowers give it, or empty when the player's own gear does (or there is none).</summary>
    public string FromName { get; set; } = string.Empty;
}

/// <summary>
/// Client → server (the credit market, docs/developer/ECONOMY.md): "show me this counter" — the trade screen asks for the
/// quote of the counter it is bound to when it opens, after a trade, on a new market day and every few seconds while it
/// is open (other players move the same stock and purse). The server answers with a <see cref="MarketQuote"/>.
/// </summary>
public sealed class MarketQuoteIntent
{
    /// <summary>The vendor NPC the screen is bound to; 0 = no person (the ship's console, or a trade machine).</summary>
    public int VendorId { get; set; }

    /// <summary>The trade theme of the machine the screen is bound to, or empty (a vendor or the ship's console).</summary>
    public string MachineTheme { get; set; } = string.Empty;
}

/// <summary>
/// Client → server: buy from or sell to the counter named like in <see cref="MarketQuoteIntent"/>. The server works out
/// every price itself; nothing the client sends carries one. Answered with a <see cref="MarketTradeResult"/>, an
/// inventory update (the wallet rides in it) and a fresh <see cref="MarketQuote"/>.
/// </summary>
public sealed class MarketTradeIntent
{
    /// <summary>The vendor NPC; 0 = the ship's console or a trade machine.</summary>
    public int VendorId { get; set; }

    /// <summary>The machine's trade theme, or empty.</summary>
    public string MachineTheme { get; set; } = string.Empty;

    /// <summary>True: the player sells <see cref="Count"/> units of <see cref="Item"/>. False: the player buys
    /// <see cref="Count"/> lots of <see cref="Item"/> in lots of <see cref="Lot"/>.</summary>
    public bool Sell { get; set; }

    /// <summary>The good (a plain item key).</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Buying: the lot size of the offer meant (a counter may sell one burger and a meal of three).</summary>
    public int Lot { get; set; } = 1;

    /// <summary>Buying: how many lots. Selling: how many units.</summary>
    public int Count { get; set; } = 1;

    /// <summary>Buying the blueprint the counter has on offer: its key (then <see cref="Item"/> is empty).</summary>
    public string Blueprint { get; set; } = string.Empty;
}

/// <summary>
/// Server → client: one counter as this player sees it right now — the purse, today's lots with their prices, the goods
/// of the player that it buys with today's rates, and the blueprint on offer, if any. Prices already hold the day rate,
/// the stock and (for buying) the player's flower discount; the per-row curve numbers let the screen preview a larger
/// quantity with the shared <c>MarketMath</c> exactly as the server will settle it.
/// </summary>
public sealed class MarketQuote
{
    /// <summary>Echo of the counter asked for.</summary>
    public int VendorId { get; set; }

    /// <summary>Echo of the counter asked for.</summary>
    public string MachineTheme { get; set; } = string.Empty;

    /// <summary>The counter's trade theme (the header line), "mixed" for the travelling merchant, "console" aboard.</summary>
    public string Theme { get; set; } = string.Empty;

    /// <summary>Why the counter does not serve the player right now (a localization token such as
    /// <c>@srv.craft.shop_only</c>), or empty. With a refusal the lists are empty.</summary>
    public string Refusal { get; set; } = string.Empty;

    /// <summary>The in-game day the quote was worked out for.</summary>
    public long Day { get; set; }

    /// <summary>What the place can pay out right now.</summary>
    public int Purse { get; set; }

    /// <summary>The most the place ever holds.</summary>
    public int PurseMax { get; set; }

    /// <summary>#4248: this player trades for free here (creative mode). Every price of the quote is 0 and the server
    /// charges nothing, so the screen must not work out a price from the lots' curve numbers
    /// (<see cref="MarketOfferLine.UnitBase"/> still holds the survival price); the counter buys nothing, so
    /// <see cref="Buys"/> is empty. Contractless-additive: an older server never sets it, an older client ignores it.</summary>
    public bool Free { get; set; }

    /// <summary>The lots on offer today, in the counter's order.</summary>
    public List<MarketOfferLine> Offers { get; set; } = new();

    /// <summary>The goods in the player's backpack and hold that this counter buys, plus the sought good.</summary>
    public List<MarketBuyLine> Buys { get; set; } = new();

    /// <summary>The blueprint on offer today: empty, or one row.</summary>
    public List<MarketBlueprintLine> Blueprints { get; set; } = new();
}

/// <summary>One lot a counter sells (<see cref="MarketQuote.Offers"/>).</summary>
public sealed class MarketOfferLine
{
    /// <summary>The good.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Units per lot.</summary>
    public int Lot { get; set; } = 1;

    /// <summary>What the next lot costs this player (discount included).</summary>
    public int Price { get; set; }

    /// <summary>The same lot without the discount (the screen strikes it out when it differs).</summary>
    public int FullPrice { get; set; }

    /// <summary>How many lots are left.</summary>
    public int Left { get; set; }

    /// <summary>+1 dear today, -1 cheap today, 0 ordinary.</summary>
    public int Trend { get; set; }

    /// <summary>The price of one unit at a normal stock today (value × counter factor × day rate) — with
    /// <see cref="Level"/> and <see cref="Normal"/> the input of <c>MarketMath.BuyPrice</c>.</summary>
    public double UnitBase { get; set; }

    /// <summary>The stock level now.</summary>
    public double Level { get; set; }

    /// <summary>The normal stock level.</summary>
    public double Normal { get; set; }
}

/// <summary>One good a counter buys from this player (<see cref="MarketQuote.Buys"/>).</summary>
public sealed class MarketBuyLine
{
    /// <summary>The good.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>What the next unit pays.</summary>
    public int Price { get; set; }

    /// <summary>+1 pays well today, -1 pays little, 0 ordinary.</summary>
    public int Trend { get; set; }

    /// <summary>The place seeks this good today and pays its full value.</summary>
    public bool Sought { get; set; }

    /// <summary>What one unit pays at a normal stock today (value × share × day rate) — with <see cref="Level"/> and
    /// <see cref="Normal"/> the input of <c>MarketMath.SellPayout</c>.</summary>
    public double UnitBase { get; set; }

    /// <summary>The stock level now.</summary>
    public double Level { get; set; }

    /// <summary>The normal stock level.</summary>
    public double Normal { get; set; }
}

/// <summary>The blueprint a counter has on offer (<see cref="MarketQuote.Blueprints"/>). Buying it replaces only the
/// unlock materials — the knowledge threshold and the prerequisites still apply.</summary>
public sealed class MarketBlueprintLine
{
    /// <summary>The blueprint's key.</summary>
    public string Blueprint { get; set; } = string.Empty;

    /// <summary>Its price in credits (discount included).</summary>
    public int Price { get; set; }

    /// <summary>Why this player cannot buy it (a localization token), or empty.</summary>
    public string Refusal { get; set; } = string.Empty;
}

/// <summary>Server → client: how a <see cref="MarketTradeIntent"/> went.</summary>
public sealed class MarketTradeResult
{
    /// <summary>Whether anything was traded.</summary>
    public bool Success { get; set; }

    /// <summary>Echo: a sale (true) or a purchase.</summary>
    public bool Sell { get; set; }

    /// <summary>The good (or the blueprint's key for a blueprint purchase).</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>The units that changed hands (a sale may be cut short by the purse).</summary>
    public int Units { get; set; }

    /// <summary>The change of the wallet: negative for a purchase, positive for a sale.</summary>
    public int Credits { get; set; }

    /// <summary>Why not, or a note on a success that was cut short (a localization token); empty otherwise.</summary>
    public string Reason { get; set; } = string.Empty;
}
