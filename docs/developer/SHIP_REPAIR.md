# Own-ship repair (hull + EVA-carved cells) — how it works

Status: implemented (see [../../TODO.md](../../TODO.md) for live Done/Open status). Last updated 2026-10-09.

## Overview

The player's own ship had no repair path: combat dented only the numeric hull (which never regenerates and
was only free-restored on destruction), and EVA-carved hull cells were only refillable by placing each block
by hand. Ship repair gives one coherent action that restores **both** layers — the numeric hull stat and the
missing structural voxels — against the ship's design reference, paying a material cost. It generalizes the
existing wreck-repair mechanic (*restore toward a design reference, paying a manifest*) onto your own ship.

## How it works

**The unifying idea.** Ship integrity is the diff between a design reference and the current state, in two
layers; repair pays to close that diff:
- **Structure (voxels):** the reference is the ship's design — a pristine `BuildShipStructureFrom(persistEdits:false)`
  build whose cells equal the live structure's `Baseline`. Any baseline cell that is now air is a missing cell —
  except (#2121) a cell the **owner** took out on purpose (an own-ship spacewalk mine persists its air edit with
  `OwnerRemovedMark` in the shape field → `SpaceStructure.OwnerRemoved`) and a doorway the owner hung a door in
  (`PlacedDoorAxes`, #2119): those are the ship's new design, so the manifest skips them. A wreck's carve (and the
  test carve) writes a plain air edit and stays damage. A guided per-cell repair of an owner-removed cell still works
  and clears the mark.
- **The trim of the hull (#4762):** the design has sloped and dyed cells and a few small parts that come from its trim. A
  repaired cell shows them at once, but its row stores the plain look, and a stored row that equals the design with or without
  the trim is no edit of the owner's. A small part is decoration and never a missing cell; it comes back with the plate it stands on. See
  [SHIP_TRIMS.md](SHIP_TRIMS.md).
- **Doors (#4669):** the doors of a design are no cells and never appear in the manifest; they follow the hull. Every cell
  written on the rows of one (an edit, a repair, a carve) measures its doorway again — `HullHatches`, called from
  `SpaceStructure.AfterSet`; the stored edits of a rebuild are measured once, when all are applied. The hatch fills the
  opening between the blocks beside it, moves to the open part when its own cell is walled up, does not hang while no
  doorway is left, and is back when a repair or a block makes one again. When no block of the design is left in the floor
  row of its wall (furniture there does not count), a hatch that looks into space hangs in the outermost framed opening
  straight behind it, at most 7 cells wide, that a straight line leads out of: things on a deck outside do not matter, a
  closed outer wall does. It only goes where it makes the ship airtight (`HullHatches.Leaks`): not under the roof of an open
  deck, and not out of a stern rebuilt in other blocks when the room behind has a door of the player's own or cannot be
  closed. A hole in the hall does not move it out of the outer wall. The doors are always measured afresh, in the order
  hung by the owner, between cabins, rear hatch, so a flying ship and one built again from its edits agree.
  `SpaceStructure.DoorCells` always lists exactly the doors that hang; `PublishShipHatches` sends
  the change to the parked ship's world or to the orbit it flies in.
- **A hatch the owner took out or hung elsewhere** is one more row of the ship's cell edits (`HatchNote`): air at the
  hatch's design cell, 4096 cells below the ship (`HullHatches.RecordCell`). It is no save format of its own; a save
  without the row reads as "hatch still there". No repair touches it. Its shape says which: `OwnerRemovedMark` = taken
  out (tint 1), 1 or 2 = hung in an opening along X or Z with the cell packed into the tint, 0 = the hull decides. An
  energy door in its own doorway clears the note, one in another framed opening 2 to 7 cells wide moves the hatch there.
  A "taken out" row with tint 0 is from v2026.12.27, when the hatch could not leave its wall: it keeps the hatch out of
  the old doorway, and out of an opening the owner closed with doors of their own.
- **Hull (stat):** the reference is `_shipHullMax`; the deficit is the diff. (Modules / `StationCells` are
  protected and never appear in the manifest.)

**Material model** (`GameServerShipRepair.cs`). Hull is bought with **`iron_plate`** at **10 hull/plate**.
Each missing cell costs its placing item if one exists, else `iron_plate` — so lights/engine blocks (which
have no plain placing item) never block a repair. Materials are charged through the player inventory + ship
cargo, like crafting and wreck repair. Free-build parity holds (`!CraftingCostsMaterials` / `InstantBuild`);
there `ShipRepairStatus.Needs` (and a wreck's claim `Price`) is empty, so the cards name no cost (#4850).

**The two operations:**
- `RepairShipAll` is **greedy/partial**: hull first (the common combat case), then cells as far as the
  materials stretch — never a hard block when short.
- `RepairShipCell` does one **guided cell** (field/EVA): fill a specific missing baseline cell with its
  correct design block.

Cell fills persist via `SetStructureBlock` under the id of the ship they belong to (`StructureEditStoreId`: a player's
second ship has its own rows; per-cell deltas, survive restart) and broadcast
`StructureBlockChanged` so the landed/interior ship re-meshes. Hull persists in the ship snapshot.

**No passive hull regen** of any kind (not in combat, not docked). Hull rises only by spending materials.
The shield stays the only thing that recharges out of combat. Ship destruction under `KeepShipOnDeath` is the
soft-lock floor, so a broke player is never hard-locked: the ship is rescued, never grounded. Until 2026-12-17 the
rescue was a **free full restore**, which made being shot down the cheapest repair in the game (a school playtest:
"I crashed, but on the planet I could fly on at once"). Since #4427 the rescued ship comes home with **half its
hull** (`GameServer.RescuedHullFraction`, both paths through `SettleLostShip`) and its shield back — still above
VEGA's low-hull warning, still launchable at once, and the floor a ship can never fall below however often it is
lost. Repair's value is no longer only *avoiding* the destruction event; the rest of the hull has its price again.

**Surface.** The repair point is the ship's existing **cockpit** `StationCell` (no new station/medbay). At
the cockpit the server pushes a `ShipRepairStatus`; HudUi shows a "Repair ship" panel (hull bar + material
needs + a button → `RepairShipIntent{all}`). Field/EVA per-cell repair uses `RepairShipIntent{Mode="cell"}`.

**Where the materials come from (2026-10-09).** The panel names the bench behind each material
(`HudUi.RepairMaterialBench`: the station of the item's shallowest non-factory, non-market recipe — *Iron plate ×10 ·
Workbench*; one shared bench is named once, otherwise per item). Reason: a playtest concluded "the repair needs a
factory". The crafting list titles its cards by output item, so `iron_plate` (workbench) and its bulk twin
`factory_iron_plate` (factory terminal) were two identical "Eisenplatte" cards, and the factory one sorted first
whenever the player lacked ingots (the within-tier key prefers shallower inputs, and raw ore is shallower than an
ingot); its detail then said "Station: Fabrikterminal". The list now labels factory recipes "· Factory terminal" (card
and detail heading) and sorts them behind their bench twin while no terminal offering them is in reach
(`CraftingTechShipUI.ReachTier` tier 2 via `IsFactoryRecipeAway`). Bench proximity itself stays out of the order (#826).

**How the trigger is explained (2026-10-09, second round).** The client gates R on `Game.NearbyStation` being the
`cockpit` or `console` station cell (looked at within reach, else within 3 blocks) while the panel is up
(`PlayerController.CanRepairOwnShip`); the server itself accepts the intent wherever the own ship structure exists. The
panel's button only works on touch — the cursor is locked in play (#413 arbiter) and the HUD never frees it — so it is
hidden on keyboard/gamepad and the panel's first line says how from here: `ui.shiprepair.how_foot` / `how_helm` /
`how_flight` (the pilot seat: F steps inside first, R there is the target lock) with the device phrase
`key_press` ("press R") or `key_pad` ("Actions (L3) → Repair"). The station prompt at the terminal appends
"Repair ship (R)" while something needs repair (the static cockpit label lost its hard-coded "(R)"), R pressed
elsewhere with the panel up toasts `ui.shiprepair.go_to_console`, and the Actions list offers `RepairWreck`
(relabelled "Repair (ship / wreck)") at the own terminal, which gives pads and the touch list a way in. The server
pushes `ShipRepairStatus` on entering the floating interior (`LoadShipInteriorFor`), so a hull dented in flight has a
current readout at the helm. It pushes one after every lost ship too (#4428, `DisableShip` and
`TryDisableOneShipOfSeveral`): the keep-ship rescue used to send none, so the card kept the damage and the price
from before the loss — "hull 32/100, iron plate ×7" beside a hull bar that read something else — until the next
landing.

## Networking & persistence

- New messages (registered in `NetCodec`): `RepairShipIntent` (C→S: `all` | `cell(x,y,z,itemKey)`) at tag 151
  and `ShipRepairStatus` (S→C: hull/hullMax, missing-cell count, manifest cost, affordable) at tag 152.
- Reuses `StructureBlockChanged` (own-ship cells) and the ship snapshot (`SaveShip`) for the hull value. No
  new tables — structural fills ride the existing `SetStructureBlock` delta path.

## Design decisions (locked)

1. **Where can you repair?** Both a safe service point **and** field repair via EVA/interior guided per-cell.
2. **Service point identity?** The ship's `cockpit` station — no medbay, no new Repair-Bay.
3. **Passive hull regen?** None — hull is material-only.
4. **Destruction recovery?** A rescue, never a grounding — with half the hull since 2026-12-17 (#4427; it was a free
   full restore before).

The original wreck-repair concept (design reference + matching item) was deliberately generalized rather than
re-invented: wreck repair, own-ship voxel repair, and hull repair are three front-ends on one repair idea.

## Key files / classes

- Server: `GameServerShipRepair.cs` (manifest build, `RepairShipAll`, `RepairShipCell`, cockpit
  `ShipRepairStatus` push). Related: `GameServerSpaceCombat.cs` (`ApplyShipDamage`, `DisableShip`, hull cap),
  `GameServerSpaceStructure.cs` (`BuildShipStructureFrom` / `Baseline`), `GameServerWrecks.cs` (the wreck path).
- Tests: `ShipRepairTests.cs` (5) — hull restore + plate cost, partial when short, per-cell refill + item
  cost, combined hull+cells, free-build. Full suite 589/589.
- Client: HudUi "Repair ship" panel + `NetworkClient`/`GameBootstrap` wiring for messages 151/152.

## Known remaining gaps / deferred

- Needs a Unity client build (server + client wiring done; libs/locales synced).
- A client field/EVA **per-cell highlight UI**: the server already accepts `RepairShipIntent{Mode="cell"}`;
  only the in-world highlight/interact affordance is outstanding.
- Tuning of the plating item / hull-per-plate rate is data-level, not blocking.
