# ADR 0025 — Flying over planets happens in the real world, and a ship lands where the pilot wants

- **Status:** Accepted
- **Date:** 2026-12-29 (decided by the maintainer)
- **Context source:** the wish for one unbroken way from space to the ground;
  [#4789](https://github.com/marceld23/BlocksBeyondTheStars/issues/4789) to
  [#4802](https://github.com/marceld23/BlocksBeyondTheStars/issues/4802) and
  [#4804](https://github.com/marceld23/BlocksBeyondTheStars/issues/4804);
  [ATMOSPHERE_FLIGHT.md](../ATMOSPHERE_FLIGHT.md) (how it is built);
  [ADR 0006](0006-torus-world-topology.md) (worlds that wrap round), [ADR 0007](0007-multi-world-resident-instancing.md) (many
  worlds at once), [ADR 0019](0019-gameserver-subsystems.md) (subsystems), [ADR 0021](0021-graphics-tiers-desktop-high-potato-browser.md)
  (graphics tiers).

## Context

Space and planets were two scenes. A pilot picked a landing pad on a map, saw a film and stood on the ground. The land between the pads
was seen only on foot or by speeder, a pilot could not look at a place before landing there, and every ship on a world stood on one of 8
to 16 pads.

Four facts of the code decided what was possible:

- A body's world is flat and wraps round like a torus (ADR 0006); in space the same body is a small ball. The two do not have the
  same form anywhere.
- Loading a world for the first time took the server up to several seconds within one tick, for everybody on it.
- The chunks round a player are kept by their distance in space. A ship 200 blocks up would have been given air.
- "In space" was the server's word for "not on the ground". Some 190 places in the code asked it, and many more loops counted on nobody
  ever being over the ground.

The game also runs in a browser and on tablets, and children play it: a flight must not be able to go wrong.

## Decision

1. **One world.** The ship flies in the body's real block world, with the same chunks, far land, weather and players as on foot.
2. **The change hides in the clouds.** Space and air stay two scenes. A dive has a glow and closing clouds; the clouds open when the land
   below is finished. No loading screen, and the pilot can turn back.
3. **The server decides where the pilot is, the client flies.** A third state, *airborne*, lies between space and ground. The server
   checks speed and height of the reported pose and corrects it; it does not simulate the flight. There is one way into the air per
   direction and one way out.
4. **The new question is `OffGround`.** Every rule about people on the ground asks it, `InSpace` means space only, and a gate with
   three written lists decides for every message whether a pilot may send it. A test keeps the lists complete.
5. **The ship cannot crash, and nothing hurts in the air.** It rises over mountains by itself, hovers when the pilot lets go and stops
   in front of a wall. No fuel, no enemies, no hunger.
6. **A ship may land anywhere** the ground allows, on legs where it is uneven. The server finds the place. Buildings, cities, strangers' bases,
   water and lava stay closed. The place on open ground is a third kind of place for a parked ship, next to landing pad and base pad.
7. **Landing pads stay.** They are the choice in the list from space, the way out when no good place is near and the only place to land on gas
   worlds. The story gives them a reason: old pads of people who were here before.
8. **Worlds are prepared.** A body is calculated while the pilot heads for it and built in steps of a few milliseconds. One list of steps
   serves both ways of loading, and both give the same world, bit for bit.
9. **Seen is not visited.** Flying uncovers the map and shows places as question marks. A name, a discovery and a reward need feet on the
   ground. Towns nobody has been to disappear from the map, the compass and the station board.
10. **Slower machines fly lower and slower** (ADR 0021): from 250 blocks and 100 blocks per second on High to 120 and 45 in the browser. The
    flight exists on every tier.
11. **Everybody else is untouched.** The protocol version stays, a word in the handshake turns the flight on, and a server without it
    or a world without space flight works as before. World generation does not change.

### Rejected

- **A second view of the planet inside the space scene**, a detailed ball one flies over. It would show a land that is not the real one: no
  buildings of players, no weather, nobody else, and at the landing the cut would be there again.
- **Real ball-shaped worlds.** Block worlds on a ball need another grid, other world generation, other saves. Every existing world and base would
  be lost. The horizon that bends from the air gives most of the picture for the price of a shader.
- **A flight simulated by the server.** It would cost every small server time for something that gives no advantage to a cheater.
- **Taking the landing pads away.** Worlds, towns, traders, the tutorial and the browser rely on them.

## Consequences

- **A new trap for every feature.** A player in a body's world may be 200 blocks over it. Whoever loops over the players of a world
  must ask `OffGround`. The rule, the table and the checklist are in
  [ATMOSPHERE_FLIGHT.md](../ATMOSPHERE_FLIGHT.md#the-rule-for-every-feature-offground).
- **A new pass of world loading is a step in the list** and may not keep anything in the server between two steps.
- **Arriving stops the others less.** A dive builds its world beside the running game. A landing by the list still builds it in one go, but
  the slow calculation is mostly done before. In exchange a world built for a dive that was called off stays in memory for up to five minutes.
- **A first load can be cut off** by a crash, because it now runs over many ticks. The save keeps a record and takes the half world back.
- **Parked ships stand in the open.** They keep their place through world changes that would put them inside a hill or a building, or move
  with a word to their owner.
- **Players who knew their map lose names on it**, until they have been to a town. That is wanted: there is something to find again.
- **Costs that are not known yet:** frame times on every tier, the browser and small servers. They are listed in
  [ATMOSPHERE_FLIGHT.md](../ATMOSPHERE_FLIGHT.md#what-is-measured-and-what-is-not).
- The strategy rule against new big mechanics while Horizon 1 is open has one exception, written down in the
  [roadmap](../../strategy/roadmap.md).
