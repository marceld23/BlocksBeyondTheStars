# ADR 0022 — Credits: one currency as a number on the player, one shared market per world, values from the tech tree

- **Status:** Accepted
- **Date:** 2026-12-05 (decided by the maintainer on 2026-12-04; recorded with the package that implements it)
- **Context source:** epic #4243 and its parts #4227–#4242; [vision.md](../../strategy/vision.md) (no monetization,
  kid-friendly, small hardware, new content connects to existing loops); the golden rule of [ARCHITECTURE.md](../ARCHITECTURE.md)
  (the server is the truth of the game world); [ECONOMY.md](../ECONOMY.md) (how it works and how to tune it).

## Context

Until v2026.12.3 the game had no currency. A vendor was a set of crafting recipes with the station `market`: give
these materials, get those. A hundred such trades existed, in nineteen vendor themes. Only two dozen goods were accepted
as payment, nothing could be *sold*, a vendor's stock and means were unlimited, and prices never moved. Each new vendor
needed its own hand-balanced swaps against the same few ores.

The maintainer asked for a universal currency that replaces the means of payment without replacing crafting and
blueprints: vendors shall buy goods at rates that move, a rate shall fall after a large sale, and vendors shall not have
unlimited money. His decisions of 2026-12-04: replace every barter trade (no mixed mode); iron ore is worth 10 credits;
one market per world shared by all players; small trade routes between places are fine; bandits keep demanding items
and the wallet is safe; a player who posts a mission may stake credits beside the item reward and gets them back only
once somebody has completed it; and values shall rise with complexity in jumps, following the blueprints and what
depends on what — the higher in the tech tree, the more building it yourself shall pay off.

## Decision

1. **Credits are a number on the player.** `PlayerState.Credits`, saved with the player and sent only to its owner. Not
   an item: no slot, nothing to drop, nothing to lose on death, nothing for a bandit to take, nothing that drains over
   time. A character from before the currency gets the starting balance once.
2. **No real money, ever.** Credits are earned and spent inside the game only. This restates the strategy's
   no-monetization rule for the one feature that could be mistaken for a step towards it.
3. **Credits replace the means of payment, not the making of things.** Crafting, stations, blueprints and knowledge are
   unchanged. Knowledge cannot be bought. A blueprint is for sale only now and then, and buying replaces only the
   materials of unlocking — the knowledge threshold and the prerequisites stay.
4. **Every barter trade is gone.** No recipe with the station `market` is left; the wire protocol version rises (14),
   because a client without the market messages would face empty counters.
5. **Values come from the data and the tech tree.** Found, grown and looted goods carry a hand-set value in
   `data/market.json`. A crafted good is worth its ingredients times a factor that rises in steps with the depth of its
   recipe's blueprint (`tierFactors`), worked out in code (`MarketValues`), the cheapest recipe counting. A good without
   a value is not traded at all.
6. **One market per world.** Stock levels and a purse per place are shared by all players and saved with the world.
   Prices are the value times a slow daily swing per place and good times a factor of the place's stock; each unit of a
   bulk trade is priced at the step it moves the stock across; stock and purse drift back to normal over in-game days.
7. **No market simulation ticks.** Every level is worked out when somebody looks, from the last stored level and the
   time passed. Only what differs from normal is stored.
8. **The server decides every price.** The client shows the quote it is sent and previews quantities with the same
   shared functions (`MarketMath`); nothing a client sends carries a price.

## Consequences

- The guards against a loop that prints money are structural and tested: a vendor never pays more than 70 % of what it
  charges while the discount is at most 25 %; buying and selling back cross the same price steps; no recipe multiplies
  value beyond its tier's factor; the matter forge's conversions never set a value; terrain is never bought; and every
  payout comes out of a purse that refills only slowly. Crafting for sale pays from tier 2 on — on purpose.
- Money enters the world in three ways only: the starting balance, vendors' purses and mission rewards. Half of what is
  spent at a vendor leaves the world. The purse sizes and the starting balance are estimates from the data, not
  measured in play; they are tunables in `data/market.json`.
- A new vendor is now one counter entry in `data/market.json` (assortment and buy list) instead of a set of hand-balanced
  swaps; a new craftable good gets its price from its recipe without anybody setting one.
- The tutorial's trade steps, the vendor texts in all fourteen languages and about twenty-five test files moved from
  barter recipes to the buy and sell intents.
- Rejected: credits as an item (it would take slots, drop on death rules would apply, and bandits could take it);
  a market per player (no shared rates, no "the vendor is out of money", and a co-op world would have as many
  economies as players); a mixed mode with barter beside credits (two price systems to balance against each other);
  hand-set prices for every good (five hundred numbers that drift apart from the recipes).
