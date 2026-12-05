# Economy: credits, vendors and moving rates

The game has one currency, **credits** (Cr). Vendors sell and buy for credits; nothing is bartered any more. Crafting,
stations, blueprints and knowledge are untouched — credits replace the means of payment, not the making of things.

Credits are a number on the player. They are earned and spent inside the game only: **there is no real money, ever**
([strategy](../strategy/vision.md): no monetization).

This document explains how the economy works and how to tune it. The decisions behind it are in
[ADR 0022](adr/0022-credits-one-currency-shared-market.md).

## Principles

1. **Credits replace the means of payment only.** Making things stays the way to get things; a vendor is a convenience.
2. **Knowledge cannot be bought.** A blueprint is for sale only now and then, and buying replaces only its material cost.
3. **No pressure, no loss.** Credits are never lost on death, bandits never ask for them, nothing drains them over time
   and nothing vital costs money.
4. **Cheap for small hardware.** No market simulation ticks. Every price is worked out when somebody looks, from the last
   stored level and the time passed.
5. **The server decides every price.** The client shows the quote it is sent and previews quantities with the same
   shared functions.

## The wallet

`PlayerState.Credits` — an integer, saved with the player, sent to the owning client with every `InventoryUpdate`. It is
not part of `PlayerPresence`: nobody sees another player's balance.

A new character starts with `rules.startingCredits` (100). A character saved before the currency existed gets the same
balance once, on its first load.

## What things are worth

Everything about values lives in `data/market.json`; the rules that read it are `MarketValues` (Shared).

- **Found, grown and looted goods** carry a hand-set value in credits per unit (`values`). Iron ore is 10.
- **Crafted goods follow the tech tree.** A crafted good is worth its ingredients times the factor of its recipe's tier:

  | Tier | The recipe's blueprint | Factor |
  |---|---|---|
  | 0 | none | 1.15 |
  | 1 | a blueprint without prerequisites | 1.3 |
  | 2 | needs one blueprint before it | 1.5 |
  | 3 | two before it | 1.8 |
  | 4 | three before it | 2.2 |
  | 5+ | deeper | 2.6 |

  The **cheapest recipe** counts. The factors compound along a chain (a plasma blaster contains a laser pistol, which
  contains a gauss pistol), so complexity makes a good dearer in jumps, and building it yourself pays off more the higher
  the tier: a tier-3 good is worth 1.8 times what went into it.
- **Not everything has a value.** A good that is neither listed nor craftable from valued goods is not traded at all, so
  story items and keepsakes cannot be sold by accident. The matter forge's conversions never give a good its value, and
  water is free (`free`): it adds nothing to what is made of it.
- **Terrain is never bought** (`neverBought`: stone, sand, dirt, basalt). The blockfarmer sells it; nobody pays for it,
  so digging is not a money source.

Worked-out values are rounded to readable prices (tenths below 3, whole credits below 20, steps of 5 below 100, of 10
below 1000, of 50 above).

## Counters: who sells and buys what

A **counter** is what one kind of vendor sells and buys, keyed by its trade theme (`counters`):

- `sells` — the assortment: item, lot size (`count`), an optional shelf `price` for the lot (a shop's markup; never below
  the lot's value), an optional normal `stock`, `rotation` (in stock only every n-th day) and `exclusive` (never with the
  travelling merchant).
- `buys` — what the trade pays the **specialist share** for (70 %): item keys or `@group` names from `groups`.
- `buysAll` — the general trader also buys every other valued good at the **general share** (50 %).
- `priceFactor` — a surcharge on everything the counter charges (the ship's console). What a counter *pays* never rises
  with it.
- `stockFactor` — a station's exchange holds and takes more before its prices move.
- `blueprints` — the counter may have a blueprint on offer.

The travelling merchant has no counter of its own: every in-game day it carries one lot from each of four trades and
buys like a general trader. The ship's console is the counter `console`.

## Rates

The price of one unit is

```
value × counter factor × day rate × stock factor
```

- **Day rate** — ±15 % (`dayRateSwing`), wandering slowly: a stable hash of the world seed, the place and the good gives
  one target every 4 days (`dayRateKnotDays`), and the days between move in a straight line. A pure function: the same
  for every player, nothing stored.
- **Stock factor** — every place keeps a stock level per good around a normal level. At twice the normal level the factor
  is 0.6, at half it is 1.3, linear in between, capped beyond.
- **Bulk moves the price inside one trade.** Each unit is priced at the step it moves the stock across. Selling 32 iron
  ore at once pays less per piece towards the end; buying a lot gets dearer. The step between two levels has one price
  for both directions.
- **The normal stock** of a good is `stockBudget` (480) divided by its value, at least `stockMin` and three lots, at
  most `stockMax`, unless the lot names one. Iron ore: 48. A diamond: 4.
- **Sought goods.** Every place seeks one good a day — a stable pick from its buy list, never one it sells — and pays its
  full value for it. This is what makes a small trade route pay.

What the player pays is rounded to the nearest credit and is never below 1; what the player gets is rounded down.

The flower discount (wreath, bracelets, an ally nearby; up to 25 %) lowers what the player pays. It never raises what a
vendor pays.

## Stock, purse and recovery

The market is **shared**: every player of a world trades against the same stock and the same purse of a place.

A **place** is a counter at a location — a settlement's vendor of a trade, a station shop, a trade machine, a visiting
trader's ship (fresh on every visit), the trading post of a base, the ship's console (one per player).

- **Purse.** The most a place can pay out, by the kind of place (`purses`): a wilderness hut 150, a hamlet 250, a village
  400, a town 600, a city 1000, a station 1200, a trading station 2500, a visiting trader 500, a base's post 200, the
  console 150, the return machine 100.
- **A low purse** buys only as many pieces as it can pay for; an empty one buys nothing, and says so.
- **Spending refills it.** Half of what a player spends at a place (`purseShareOfSpending`) flows into its purse. The
  other half leaves the world — the economy's sink.
- **Recovery.** Stock and purse drift back to normal by a quarter of the gap per in-game day (`recoveryPerDay`; a day is
  ten minutes). After half an hour 42 % of a glut is left, after an hour 18 %.
- **Storage.** Only what differs from normal is stored — place, good, level, time. A recovered entry is dropped. The
  ledger is saved with the world, so a restart resets nothing.

## Why no loop prints money

| Loop | What stops it |
|---|---|
| Buy at a counter, sell straight back | A vendor pays at most 70 % of what it charges; the discount is at most 25 %; both directions cross the same price steps. Checked at load and by a test over every counter. |
| Buy ingredients, craft, sell | Below tier 2 a crafted good is worth at most 1.3 times its ingredients, less than the 30 % a vendor keeps. From tier 2 up crafting for sale pays — on purpose, and only with the blueprint. A test holds every recipe to its tier factor. |
| Convert matter (matter forge) | Conversions never set a value. |
| Dig and sell | Terrain is never bought. |
| Flood one vendor | The stock factor: the rate falls to 60 %. |
| Any loop, however clever | The purse. Vendors pay out of purses only, and a purse refills only a quarter of its gap per in-game day. |
| Restart to reset the market | Stock and purse are saved. |

Small gains between places are allowed: buy where a good is cheap today, sell where it is sought. Stock and purse bound
them.

Money enters the world in three ways only: the starting balance, what vendors pay out of their purses, and mission
rewards (boards, bounties and the return on a posted mission), which the pace of missions bounds.

## Blueprints for sale

A counter with `blueprints` (the sage) has one blueprint on offer every third in-game day; a visiting trader ship may
bring one per visit. The pick is a stable hash of the place and the day, the same for every player.

Buying needs everything unlocking needs **except the materials**: the knowledge threshold and every prerequisite. The
price is three times the value of the unlock materials, at least 300 Cr. Blueprints hidden behind the story are never
on offer.

## Players among themselves

- **Trade window.** Credits can be offered like items; they move with the items on commit, or nothing moves.
- **Posted missions.** A poster may stake up to `missionStakeMax` credits (200) beside the item reward — per mission, and
  in total per in-game day. The stake is taken at posting and held with the mission. Whoever completes it receives the
  stake; the poster gets it back, by the same return rule as for staked items, only once somebody else has completed the
  mission. A poster who is offline then is paid at the next login. The cap keeps two players from printing money for
  each other without end.

## Tuning

Everything is in `data/market.json`:

- a good is too cheap or too dear → its entry in `values`, or a shelf `price` on the lot;
- crafting pays too much or too little at a tier → `tierFactors`;
- vendors run dry too fast → `purses`, `recoveryPerDay`;
- prices move too fast when selling a lot → `stockBudget`, or a `stock` on the lot;
- too much money piles up → lower `purseShareOfSpending`.

The content check refuses a file with an unknown item, a missing value, a shelf price below the lot's value, or a
counter that could be bought from and sold back to at a gain.

The purse sizes and the starting balance are estimates. They were chosen from the data (ore hardness, drill power,
settlements per planet), not measured in play.

## Where the code lives

| What | Where |
|---|---|
| Data | `data/market.json` |
| Data classes, values, counter rules, price math | `Shared/Definitions/MarketDefinition.cs`, `MarketValues.cs`, `MarketCounters.cs`, `MarketMath.cs` |
| Reach of posts, vendors and machines; the mixed stock's constants | `Shared/Definitions/MarketStock.cs` |
| Stock and purse per place | `GameServer/MarketLedger.cs` |
| Quote, buy, sell, counter resolution | `GameServer/GameServerMarket*.cs` |
| Messages | `Networking/Messages/MarketMessages.cs` |
| Trade screen | `client/.../VendorTradeUI*.cs` |
