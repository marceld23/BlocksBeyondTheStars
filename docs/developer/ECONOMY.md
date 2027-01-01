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
   Two counters sell the finished *thing* without its blueprint: the tuning garage fits a ship module (below), and a city's
   implant shop sells the tier I cyber parts (#4619). The buyer learns nothing — no blueprint, no recipe, no knowledge — and
   the price (about the part's value of 17,300 to 18,200 Cr, give or take the day rate of 15 %) keeps a
   cyber part a late purchase. Tier II and every bionic part stay research only.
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

Every change of a balance goes through `GrantCredits` / `TrySpendCredits` (`GameServerWallet.cs`); a balance never goes
below 0 or above 999 999 999. On the client the balance shows in the menu's title row and in the inventory overview, a
change shows as a line in the pickup feed ("+35 Cr"), and a small HUD tile can be switched on in the settings (off by
default). `CreditsText` (Client.Core) is the one place that writes an amount.

An admin gives, takes or sets credits with the chat command `/credits Player Amount` (`=Amount` sets) — the verb
`give_credits`, behind the cheats gate like `give_item`.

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
  water is free (`free`): it adds nothing to what is made of it. A counter may still sell a free good when it names a shelf
  `price` (the fire station's water); nobody buys it.
- **Terrain is never bought** (`neverBought`: stone, sand, dirt, basalt). The blockfarmer sells it; nobody pays for it,
  so digging is not a money source. **Algae soup** is on the same list (#4680): the restaurant sells it at a hand-set value,
  but algae grow from water alone, so a vendor who paid for the soup would pay for nothing.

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
- `blueprintKeys` — #4446: the counter's own blueprints (the DISTRU counter on Toxica-Maxima: `distru_suit`, `atom_blaster`);
  one of them is on offer every day, in turn. Each must exist, have valued unlock materials and not be hidden (checked at load).
- `blueprintsAll` — #4927: **all** blueprints of `blueprintKeys` are on offer every day, one row each. Only such a counter may name
  hidden blueprints: it opens only for a player who was told about it. The one user is `aquaris`, the woken Grand Technician
  ([CIVILIZATIONS.md](CIVILIZATIONS.md) §9) — no goods, no purse.

The travelling merchant has no counter of its own: every in-game day it carries one lot from each of four trades and
buys like a general trader. The ship's console is the counter `console`.

Two counters serve food and drinks (#4591, #4593). Both sell `exclusive` lots only and buy nothing:

- `tavern` — the **innkeeper** of every settlement's tavern, in worlds of every generation: hearty stew, bread, ham, steak,
  children's punch, berry juice, leaf tea.
- `restaurant` — the **waiter** of a city's restaurant ([CITY_BUILDINGS.md](CITY_BUILDINGS.md) §11): the two plates, the
  meats, six dishes without meat (#4680) and the four house drinks.

One counter sells body parts (#4619): `implant_shop`, the **cyborg trader** of a city's implant shop
([CITY_BUILDINGS.md](CITY_BUILDINGS.md) §12) — the five tier I cyber parts, one or two a day in turn (`rotation` 3), one of
each in stock, `exclusive`. A shelf with a normal stock of one always sells its last piece, so the stock factor below is 1.3
here; the counter's `priceFactor` of 0.77 takes that back, and a part costs about its value. It buys nothing.

Two counters came with the town life of generation 63, both `exclusive` ([CITY_BUILDINGS.md](CITY_BUILDINGS.md) §14, §15):

- `scrap` — the **scrap dealer** of a city's scrapyard (#4683): plates, wire, cable, gears, engine parts, plain tools. It buys
  `@salvage`, for what the return machine pays, and never sells a good it buys. Iron plates and cable carry a shelf price above their value, so
  that nothing built from the dealer's goods alone pays before the third step of the tech tree — with the largest trader discount: before
  the first blueprints (`TownLifePeopleTests`).
- `fire` — the **firefighter** of a city's fire station (#4684): water, drinks, first aid, a helmet, food for the crew. It buys nothing.

The innkeeper is **not** a vendor: role `settler`, theme and cast draw stay as they always were. The counter is one more
answer of the innkeeper's talk (`data/dialogs.json`, consequence `trade`); the closing line carries
`NpcDialogState.ActionTrade`, and the client opens the trade screen bound to that person. The server
(`GameServerTavernCounter.cs`) serves the counter only while the innkeeper is awake and stands at the post behind the bar.
`RestaurantFoodTests.CookingForMoney_NeverPays` holds that cooking a dish or mixing a drink from bought ingredients and
selling it never makes money.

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
- **Sought goods.** Every place seeks two goods a day and pays their full value — what makes a small trade route pay.
  Both are stable picks (world seed, place, day) and never a good the counter sells (`MarketCounters.SoughtGoods`):
  - the **sought good** comes from the whole buy list, so it is often a rare find;
  - the **everyday good** (#4251) comes from the cheaper half, by value, of that list — for a counter that buys almost
    everything, of its list plus every hand-valued found good. Terrain and free goods never count, and it is never the
    other pick. It is what most players carry: salt, sulfur or silicate at the miners, berries or wood at the general
    trader.

What the player pays is rounded to the nearest credit and is never below 1; what the player gets is rounded down.

The flower discount (wreath, bracelets, an ally nearby; up to 25 %) lowers what the player pays. It never raises what a
vendor pays.

## Stock, purse and recovery

The market is **shared**: every player of a world trades against the same stock and the same purse of a place.

A **place** is a counter at a location. Each has a key in the ledger and a kind of purse (`MarketLedger`,
`GameServerMarketPlaces.cs`):

| Counter | Place key | Purse (`purses`) |
|---|---|---|
| A settlement's vendor of a trade | the settlement and the theme | `hamlet` 250, `village` 400, `town` 600, `city` 1000 (a metropolis counts as a city) |
| A wilderness hut's keeper, a wanderer | the hut (or the person) and the theme | `lodge` 150 |
| A landmark's keeper (a restaurant) | the landmark and the theme | `village` 400 |
| A station's shop of a trade | the station and the theme | `station` 1200, on a trade station `trade_station` 2500 |
| A visiting trader (landed on a pad or docked) | the visit — a fresh place on every visit | `visitor` 500 |
| A base's trading post or profession post | the base and the theme | `base` 200 |
| The travelling merchant (at a base: keyed by the base, so a base is no money source) | the base, or the merchant | `merchant` 150 |
| A trade machine | the machine's cell | `machine` 100 (only the return machine pays anything out) |
| The ship's own trade console | the player | `console` 150 |

- **Purse.** The most a place can pay out.
- **A low purse** buys only as many pieces as it can pay for; an empty one buys nothing, and says so.
- **Spending refills it.** Half of what a player spends at a place (`purseShareOfSpending`) flows into its purse. The
  other half leaves the world — the economy's sink.
- **Recovery.** Stock and purse drift back to normal by a quarter of the gap per in-game day (`recoveryPerDay`; a day is
  ten minutes). After half an hour 42 % of a glut is left, after an hour 18 %.
- **Storage.** Only what differs from normal is stored — place, good, level, time. A recovered entry is dropped (a stock
  within half a unit of normal, a purse within one credit of full). The ledger is saved with the world as the named
  document `market_ledger` — after a trade at most every 30 seconds, and with every autosave and at shutdown — so a
  restart resets nothing. A visiting trader's place is the exception: its visit is not saved, so it starts fresh.

## A trade, step by step

The client asks for a quote (`MarketQuoteIntent`: a vendor, a trade machine in reach, or the ship's console) and gets a
`MarketQuote`: the purse, the lots on offer with the price of the next lot and what a preview of more lots needs, the
goods the player holds that this counter buys (the sought goods first, even when not carried) with the rate of the next
piece, and at most one blueprint. The Sell side's first line, *"Buys: ores, metals"* (#4250, `MarketBuysSummary`), is
worked out on the client from the market data it loads anyway — the counter's buy list with its `@groups`, and whether
it buys almost everything — so it needs no wire. While the trade screen is open the client asks again every three seconds, because other players move the same
stock and purse. A trade is a `MarketTradeIntent`; the server answers with the inventory, a `MarketTradeResult` and a
fresh quote. Nothing a client sends carries a price.

- **Who serves whom** follows the rules the barter had: a vendor within reach (6 blocks; 4 of a trading post), an innkeeper
  within the same reach while at the tavern's counter (#4591), a shop's vendor only inside the shop, a machine within its reach, the console aboard the ship or beside any trader. A counter
  that does not serve the player answers with a refusal and empty lists.
- **Buying** refuses, in this order: a good the counter does not sell (or not today), too little stock, no room in the
  inventory, too few credits. Nothing is taken on a refusal.
- **Selling** refuses a one-of-a-kind piece (a painted or named item), terrain, a good without a value, a good the
  counter does not buy, a good the player does not hold, and an empty purse. A purse that covers only part buys that
  part and says so; the rest stays with the player. Goods are taken from the backpack first, aboard the ship then from
  the hold; worn gear is never sold.
- **Creative mode:** buying costs nothing and moves neither stock nor purse; selling is switched off. The quote says so
  itself (`MarketQuote.Free`, #4248): every price is 0, no lot carries a trend, and it lists no goods to sell. The
  screen must not work out a sum from a lot's curve numbers then — `UnitBase` still holds the survival price — so
  `MarketScreen` takes the flag: every sum is 0, no lot is "not affordable" (only the stock and `MaxLotsPerTrade` limit
  the count), the purse is hidden and the empty Sell list reads the server's own refusal text (`srv.market.creative`).
  The flag is contractless-additive: an older server never sets it, an older client ignores it.
- **Afterwards** every purchase raises the game event `market:bought` and every sale `market:sold` (the good's or the
  blueprint's key, the units) — the ship's console included. Off the ship the event `trade:barter` is raised as well (it
  keeps its spelling; the tutorial's "trade with a vendor" steps wait for it), and a vendor remembers the customer. A
  machine remembers nobody.

## Why no loop prints money

| Loop | What stops it |
|---|---|
| Buy at a counter, sell straight back | A vendor pays at most 70 % of what it charges; the discount is at most 25 %; both directions cross the same price steps. Checked at load and by a test over every counter. |
| Buy ingredients, craft, sell | Below tier 2 a crafted good is worth at most 1.3 times its ingredients, less than the 30 % a vendor keeps. From tier 2 up crafting for sale pays — on purpose, and only with the blueprint. A test holds every recipe to its tier factor. |
| Convert matter (matter forge) | Conversions never set a value. |
| Dig and sell | Terrain is never bought. |
| Buy parts from the scrap dealer, build, sell | As with crafting above; nothing it sells is salvage, and no recipe makes salvage (#4683). |
| Flood one vendor | The stock factor: the rate falls to 60 %. |
| Any loop, however clever | The purse. Vendors pay out of purses only, and a purse refills only a quarter of its gap per in-game day. |
| Restart to reset the market | Stock and purse are saved. |

Small gains between places are allowed: buy where a good is cheap today, sell where it is sought. Stock and purse bound
them.

Money enters the world in three ways only: the starting balance, what vendors pay out of their purses, and mission
rewards (boards, bounties and the return on a posted mission), which the pace of missions and the caps bound. (An admin
can hand out credits by command.)

## Blueprints for sale

A counter with `blueprints` (the sage) has one blueprint on offer every third in-game day
(`blueprintOfferEveryDays`); a visiting trader ship brings one on about every second visit. The pick is a stable hash of
the world seed, the place and the day (for a visitor: of the visit), the same for every player.
A counter with its own list (`blueprintKeys`, #4446) offers those instead, one every day in turn; the start of the turn is a
stable hash of the world seed and the place. With `blueprintsAll` (#4927) it offers every one of them every day.

Buying needs everything unlocking needs **except the materials and the cockpit**: the knowledge threshold and every
prerequisite. The price is three times the value of the unlock materials (`blueprintPriceFactor`), at least 300 Cr
(`blueprintPriceMin`); the flower discount applies. On offer is only a blueprint with unlock materials that have a
value and that is not hidden behind the story. The quote names why a blueprint cannot be bought yet (already known,
knowledge, a prerequisite, too few credits).

## The tuning garage

The mechanic of a city's tuning garage is paid in credits: the value of the module's build cost times 1.5
(`TuningGarage.CreditPrice`). A module whose build cost has no value is not fitted. In creative mode the fit is free;
the garage has no quote, so its screen reads the player's effective mode from the rules the server sends
(`ServerRules.GameMode == "Creative"`) and prices every offer at 0 (`TuningGarageScreen.Offers(…, free)`, #4248).

## Players among themselves

- **Trade window.** Credits can be offered like items; they move with the items on commit, or nothing moves.
- **Posted missions.** A poster may stake up to `missionStakeMax` credits (200) beside the item reward — per mission, and
  in total per in-game day; a stake beyond what is left today is refused, never cut down. The stake is taken at posting
  and held with the mission. Whoever completes it receives the stake; the poster gets 1.5 times the stake back — the
  return rule of the staked items — only once somebody else has completed the mission. A poster who is offline then gets
  the whole return, items and credits, at the next login; items that find no room in the backpack (and the hold, when
  aboard) are not destroyed but wait for a later login, and the poster is told (#4252). The waiting returns and the day
  sums are the named document `mission_credits` (`GameServerMissionCredits.cs`). The cap keeps two players from
  printing money for each other without end.

## Missions that pay credits

Board missions and bounties pay credits on top of their item reward (`GameServerMissionCredits.cs`):

- a **board mission** (a settlement's, a station's, a base's or the own ship's board) pays half the value of the goods
  it asks for; a mission that asks for no goods, or for goods without a value, pays half the value of its item reward;
- a **bounty** pays half the value of its item reward;
- the result is rounded to a readable number and kept between 10 and 400 Cr;
- authored missions (story, tutorial, the chains of `data/missions.json`), wishes, incidents, admin and AI missions pay
  no credits.

The mission page and the board show the credits; the completion toast names what was paid.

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
| Wallet | `GameServer/GameServerWallet.cs` |
| Stock and purse per place | `GameServer/MarketLedger.cs`, `GameServerMarketLedger.cs` |
| Places, quote, buy, sell, blueprints | `GameServer/GameServerMarketPlaces.cs`, `GameServerMarket.cs`, `GameServerMarketTrade.cs`, `GameServerMarketBlueprints.cs` |
| Credits in the player trade | `GameServer/GameServerTrade.cs` |
| Credits on missions | `GameServer/GameServerMissionCredits.cs` |
| Messages | `Networking/Messages/MarketMessages.cs` (and the credit fields of the trade and mission messages) |
| The trade screen's logic (previews, states, when to ask again) | `Client.Core/MarketScreen.cs` |
| Wallet changes for the feed, the trade window's credits control, reward lines | `Client.Core/WalletTracker.cs`, `TradeCreditsControl.cs`, `MissionRewardText.cs` |
| Trade screen | `client/.../VendorTradeUI*.cs` |
| Wallet on screen | `client/.../HudUi.Credits.cs`, `CraftingTechShipUI.Credits.cs`, `PlayerInteractions.TradeCredits.cs` |
