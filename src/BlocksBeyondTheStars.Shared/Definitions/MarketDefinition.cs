// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The credit market's data (<c>data/market.json</c>, docs/developer/ECONOMY.md): what goods are worth, what every kind of
/// vendor sells and buys, how much money a place has, and the tunables of the price rules. Credits are the game's one
/// currency — a number on the player, never an item, and never real money.
/// </summary>
public sealed class MarketDefinition
{
    /// <summary>The tunables of the price rules.</summary>
    public MarketRules Rules { get; set; } = new();

    /// <summary>The value factor of a crafted good by the depth of its recipe's blueprint in the tech tree: index 0 for a
    /// recipe without a blueprint, 1 for a blueprint without prerequisites, and so on; a deeper blueprint than the list is
    /// long takes the last entry. The steps are deliberate jumps: complexity makes a good dearer, and building it yourself
    /// pays off more the higher the tier (<see cref="MarketValues"/>).</summary>
    public List<double> TierFactors { get; set; } = new() { 1.15, 1.3, 1.5, 1.8, 2.2, 2.6 };

    /// <summary>Hand-set reference values in credits per unit (iron ore = 10): everything that is found, grown or looted,
    /// and the few finished goods nobody can craft. A crafted good listed here keeps the listed value instead of the one
    /// worked out from its recipe.</summary>
    public Dictionary<string, double> Values { get; set; } = new();

    /// <summary>Ingredients that cost nothing (water): they add no value to what is made of them and are not traded.</summary>
    public List<string> Free { get; set; } = new();

    /// <summary>Goods no vendor ever buys although they have a value (terrain) — digging is not a money source.</summary>
    public List<string> NeverBought { get; set; } = new();

    /// <summary>Named lists of goods a buy list can refer to as <c>@name</c> (ores, farm goods, weapons …).</summary>
    public Dictionary<string, List<string>> Groups { get; set; } = new();

    /// <summary>What a vendor of a trade sells and buys, by its theme (<see cref="NpcProfession.Theme"/>, a trade machine's
    /// <see cref="BlockDefinition.TradeTheme"/>, a station purpose's exchange, <see cref="MarketCounters.ConsoleTheme"/>
    /// for the ship's own console).</summary>
    public Dictionary<string, MarketCounter> Counters { get; set; } = new();

    /// <summary>The most a place can pay out, by the kind of place (<see cref="MarketPurses"/>).</summary>
    public Dictionary<string, int> Purses { get; set; } = new();
}

/// <summary>What one kind of vendor sells and buys.</summary>
public sealed class MarketCounter
{
    /// <summary>The assortment, in the order the screen lists it.</summary>
    public List<MarketOffer> Sells { get; set; } = new();

    /// <summary>What this trade buys at the specialist share: item keys, or <c>@group</c> for a list of
    /// <see cref="MarketDefinition.Groups"/>.</summary>
    public List<string> Buys { get; set; } = new();

    /// <summary>Whether the counter also buys every other good that has a value, at the general share (the general
    /// trader).</summary>
    public bool BuysAll { get; set; }

    /// <summary>A factor on everything this counter charges (the ship console's surcharge). What it PAYS never rises with
    /// it: the buying side takes the smaller of this factor and 1, so a dear counter is no better place to sell and a
    /// cheap one cannot be bought from and sold back to at a gain.</summary>
    public double PriceFactor { get; set; } = 1.0;

    /// <summary>The share of the value this counter pays for the goods of <see cref="Buys"/>; 0 = the rules' specialist
    /// share.</summary>
    public double Share { get; set; }

    /// <summary>A factor on the normal stock levels of this counter (a station's exchange holds and takes more before its
    /// prices move).</summary>
    public double StockFactor { get; set; } = 1.0;

    /// <summary>Whether a counter of this trade may have a blueprint on offer now and then.</summary>
    public bool Blueprints { get; set; }

    /// <summary>#4446: the blueprints this counter sells as its own (the DISTRU counter: its protective suit and its atom
    /// blaster), by key. A counter that names some has one of them on offer EVERY day, in turn — instead of the random
    /// pick of <see cref="Blueprints"/> every few days. Empty = the classic rule.</summary>
    public List<string> BlueprintKeys { get; set; } = new();

    /// <summary>#4927: the counter has ALL of its <see cref="BlueprintKeys"/> on offer every day, in their order — and may name
    /// blueprints that stay hidden until the player owns them (the keeper tells who may look at the counter).</summary>
    public bool BlueprintsAll { get; set; }
}

/// <summary>One lot a counter sells.</summary>
public sealed class MarketOffer
{
    /// <summary>The good.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>How many units one lot holds.</summary>
    public int Count { get; set; } = 1;

    /// <summary>The shelf price of the lot at a normal stock and an even day; 0 = the good's value times
    /// <see cref="Count"/>. A shelf price is never below that value (a shop's markup), so nothing bought can be sold on
    /// for more.</summary>
    public int Price { get; set; }

    /// <summary>The normal stock in units; 0 = worked out from the value (<see cref="MarketCounters.NormalStock"/>).</summary>
    public int Stock { get; set; }

    /// <summary>The offer is in stock only every n-th in-game day (0/1 = always), on a day slot fixed by the theme and the
    /// good — "sometimes a bed and a stretcher".</summary>
    public int Rotation { get; set; }

    /// <summary>The offer belongs to its place and never travels with the travelling merchant's mixed stock.</summary>
    public bool Exclusive { get; set; }
}

/// <summary>The tunables of the price rules (<see cref="MarketMath"/>).</summary>
public sealed class MarketRules
{
    /// <summary>The credits a new character starts with (and a character saved before the currency existed).</summary>
    public int StartingCredits { get; set; } = 100;

    /// <summary>The share of the value a vendor pays for the goods of its own trade.</summary>
    public double SpecialistShare { get; set; } = 0.7;

    /// <summary>The share the general trader pays for everything else.</summary>
    public double GeneralShare { get; set; } = 0.5;

    /// <summary>The share paid for the good a place is seeking today.</summary>
    public double SoughtShare { get; set; } = 1.0;

    /// <summary>How far the day rate swings around 1 (0.15 = ±15 %).</summary>
    public double DayRateSwing { get; set; } = 0.15;

    /// <summary>The in-game days between two targets of the day rate.</summary>
    public int DayRateKnotDays { get; set; } = 4;

    /// <summary>The price factor of a full store (twice the normal stock).</summary>
    public double StockFactorFull { get; set; } = 0.6;

    /// <summary>The price factor of a low store (half the normal stock).</summary>
    public double StockFactorLow { get; set; } = 1.3;

    /// <summary>The share of the gap to normal that stock and purse close per in-game day.</summary>
    public double RecoveryPerDay { get; set; } = 0.25;

    /// <summary>The share of what a player spends at a place that flows into its purse; the rest leaves the world.</summary>
    public double PurseShareOfSpending { get; set; } = 0.5;

    /// <summary>The value a normal stock is worth: a good's normal stock is this budget divided by its value …</summary>
    public double StockBudget { get; set; } = 480;

    /// <summary>… but at least this many units …</summary>
    public int StockMin { get; set; } = 4;

    /// <summary>… and at most this many.</summary>
    public int StockMax { get; set; } = 256;

    /// <summary>A blueprint for sale costs this many times the value of its unlock materials …</summary>
    public double BlueprintPriceFactor { get; set; } = 3.0;

    /// <summary>… and at least this much.</summary>
    public int BlueprintPriceMin { get; set; } = 300;

    /// <summary>A counter that may offer blueprints has one every n-th in-game day.</summary>
    public int BlueprintOfferEveryDays { get; set; } = 3;

    /// <summary>The most credits a player may stake on a posted mission.</summary>
    public int MissionStakeMax { get; set; } = 200;
}

/// <summary>The kinds of place a purse is sized by (<see cref="MarketDefinition.Purses"/>).</summary>
public static class MarketPurses
{
    /// <summary>A wilderness lodge (a hermit's hut, a hunter's lodge).</summary>
    public const string Lodge = "lodge";

    /// <summary>The travelling merchant and a guest merchant.</summary>
    public const string Merchant = "merchant";

    /// <summary>A settlement by its size.</summary>
    public const string Hamlet = "hamlet";

    /// <summary>A settlement by its size.</summary>
    public const string Village = "village";

    /// <summary>A settlement by its size.</summary>
    public const string Town = "town";

    /// <summary>A settlement by its size.</summary>
    public const string City = "city";

    /// <summary>A shop aboard a space station.</summary>
    public const string Station = "station";

    /// <summary>A shop aboard a trading station.</summary>
    public const string TradeStation = "trade_station";

    /// <summary>A visiting trader's ship (docked or landed).</summary>
    public const string Visitor = "visitor";

    /// <summary>The trading post of a player's base.</summary>
    public const string Base = "base";

    /// <summary>A trade machine (the return machine pays from it).</summary>
    public const string Machine = "machine";

    /// <summary>The ship's own console.</summary>
    public const string Console = "console";

    /// <summary>#4927: a counter that only sells and never pays.</summary>
    public const string None = "none";

    /// <summary>The purse of a place of <paramref name="kind"/>: the most it ever holds; 0 for an unknown kind.</summary>
    public static int Of(MarketDefinition market, string kind)
        => market.Purses.TryGetValue(kind, out int purse) ? System.Math.Max(0, purse) : 0;
}
