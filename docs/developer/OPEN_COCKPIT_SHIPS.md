# Ships with an open cockpit: how the rules work

A ship with `"openCockpit": true` in `data/ships.json` has no cabin: its one pilot sits outside in the space suit (#4784).
The first one is the Guard Fighter (`star_dart`; it was called Star Dart up to v2026.12.30). This page is about the data and
the server. How its hull is made is in [SHIP_TRIMS.md](SHIP_TRIMS.md).

## What the hull must have

`GameContent.ValidateOpenCockpits` refuses the data when one of these is missing (`OpenCockpitRules.Problems`, in `Shared`):

- a hull layout, and no `wreck` rules
- exactly one `cockpit` station
- exactly one seat (a chair, a bench or a seat form) on the helm's deck, at most two cells from the helm, with nothing above it
- a free place two cells high, with a floor, beside the helm and inside the design box
- no door and no hatch

`OpenCockpitRules.SeatOf` and `HelmOf` find the two cells. The flag belongs to shipped ships. User ships and ships built block by block never have it.

## Where a pilot arrives (#4782)

`ShipArrival.CellOf` gives the one place of every ship for a landing, a respawn, a change of ships and the step inside in
space. It takes the first that fits:

1. beside the medbay
2. on top of the medbay
3. the middle of the design box, when a body has room there and a floor under it
4. a free cell beside the helm, inside the box
5. any cell inside the box where one can stand: the lowest deck, then the nearest to the middle

Without a place the middle is used, as before. Every ship from before the rule keeps its place to the cell (`ShipArrivalTests` holds the old rule next
to the new one). The Guard Fighter has no medbay and a solid middle, so its pilot stands between the seat and the helm.

A crash with `KeepShipOnDeath` off carves holes into the hull. It leaves alone the arrival place, its floor and the cells the
search went past (`ShipArrival.CellsToKeep`), and the seat of an open cockpit with the block under it.

## What stays the same

- **Air.** At the helm and inside the design box the ship feeds the suit like a cabin. On the wings, outside the box, there is no ship air.
- **Standing up in flight** is the walkable interior every ship has, so the pilot course counts it as its step inside.
- **Stepping off the hull** in space starts a spacewalk. Boarding from a spacewalk works as with any ship.

## Air, but no roof

"Aboard" (`AboardShip`, on the client `Game.Aboard`) only says that the ship gives air. The client used to take it for a roof as
well. Since an open ship has none, everything that shows or plays a room asks `Game.InCabin` instead: aboard, and not standing in a
hull with an open seat (`Client.Core/ShipShelter.cs`, `ShipShelterTests`). In the cockpit of a parked jet the sky scan therefore looks
at the sky, rain falls and sounds like rain and not like drumming on a hull, the light is the light outside, and on a world without
air sounds come through the suit. `LandedShipModel.OpenCockpit` reads the seat once per hull and again after a block changed, and
`LandedShipCovers` roofs only what lies under the blocks of such a ship. Out in space the shaded side of the ship keeps the soft fill
light of a cabin, because no ground throws light back there. Use `Aboard` for air, storage and the ship's machines, `InCabin` for
light, weather and sound.

## What is different

| Place | Rule |
|---|---|
| Raiders, traders, wrecks on planets and in space, the wreck structure source | An open ship is in no pool (`ShipDefinition.InSharedPools`, `WreckGenerator.LayoutDesigns`). It is taken out before the draw, so existing worlds keep their ships and wrecks. |
| A visit from a docked ship | Refused with `srv.visit.one_seat`. The pilot of an open ship may visit a ship with a cabin. |
| The stowaway incident | Never: there is no cabin to hide in. |
| The heal tank lead of the story | Not possible for this ship, so the story offers another lead. |
| The prompt beside a docked ship | "Go over" is not offered when the other hull has an open seat (`ShipVisitRules.Evaluate`, `oneSeat`). |
| The cyan marker on a spacewalk | It stands over the empty seat (`ShipHatch.ForOpenSeat`): there is no hatch, and the stern would show the engines. |
| The shots of a small laser | They leave the hull at its wing tips (`WingMuzzles`), because its pilot sees the own hull in first person too. |
| Lines | `srv.misc.stood_up` instead of "you step inside"; `srv.ship.open_outside` instead of the line about sealing an extension. |

The words of the pilot course (`c3.inside`, `c3.eva`, `c17.core.hint`) and the label of the F key ("Stand up") fit both kinds of ship.

**Quitting in space.** A player saved in the interior world (`shipint:<player>`) has that world's coordinates in the save. The
join puts them on a body, where those numbers mean nothing, so `EnsureSafeSpawn` places them at the heal tank of their parked
ship. This holds for every ship.

## Where it comes from (#4855)

The escort wing of the SPS flew these small ships beside its big ones ([LORE_STRUCTURE.md](LORE_STRUCTURE.md), C20). The ship's
description says so, and VEGA says it once per player: `vega.hint.guard_fighter`, sent from `GameServerGuardFighterHint.cs`. It is
one of her one-time hints (`ShipAiHintOnce`), so the hints switch keeps it back unspent. She says it when the player is in their
own Guard Fighter, parked or in flight, in a quiet moment and not right after another line of hers. That is why an owner from an
older save hears it too.

Tests: `GuardFighterTests`, `ShipArrivalTests`, `OpenCockpitPoolTests`, `OpenCockpitFlightTests`, `OpenCockpitReloadTests`
(quitting on the pad or while standing up in space, and opening the save again), `ShipShelterTests`.
