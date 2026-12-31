# Ship trims: slopes, stripes and small parts over an unchanged hull

A shipped ship is built from its layout (`data/ship_layouts/`, the starter in code). Those cells are full cubes, and they
have to stay: saves store a player's changes by cell, a wreck is recorded with the fingerprint of its layout, and doors,
stations and cabin air all count on them. The look comes from a second file per hull, the **trim**. It says which cells are
sloped, dyed or carry a small part, and it is laid over the finished plain hull (#4762, #4764, #4765, #4767).

A trim is part of the design. Nothing of it is ever written into a save, no message knows it, and an existing ship shows it
the next time it is built. Deleting the file gives the plain hull back.

## The file

`data/ship_trims/<key>.json`. The key is the ship type's, `starter` for the starter ship, or a layout's key when no ship type
has the hull (the hull of the commander space drone). The `starter` file belongs to the starter as it is built in code; in a
content that gives the starter a layout it is not used.

```json
{ "cells": [
  { "x": 0, "y": 4, "z": 3, "form": 5, "yaw": 1, "tint": 3122848 },
  { "x": 1, "y": 5, "z": 1, "form": 244, "block": "iron_wall", "part": true }
] }
```

| Field | Meaning |
|---|---|
| `x`, `y`, `z` | the cell, in the coordinates of the layout |
| `form`, `yaw`, `up` | the form (`BlockShape`), its quarter turn and the side its top points to; absent = the hull's own form |
| `tint`, `glow` | dye and glow (`0xRRGGBB` as a number); absent = the hull's own |
| `block` | another block for this cell; absent = the hull's own. The rim of the floor uses it: the coloured floor of a room is hull again where it shows under the outer wall |
| `part` | true for a small part on a cell the hull leaves empty; needs `block` and `form` |

`ContentLoader` reads the folder, `GameContent.GetShipTrim(key)` hands it out, and `GameContent.Validate` names every line
that does not fit: no cell of the hull, a station, an unknown block or form, a part on a used cell or outside the ship's
extent, a cell named twice, a line that changes nothing. The browser build reads content from a fixed list, so a new file
also needs its line in `StreamingAssetsCache.cs`.

## One rule for everybody

`WorldGeneration/ShipTrims.Resolve` is the only code that lays a trim over a hull. The callers:

| Who | Where |
|---|---|
| every hull the server builds: players, traders, raiders, Guardians, parked and flying | `GameServerShipTrims.LayShipTrim` |
| the ship in the menu and the film, the hulls in the Codex | `ShowcaseMotif.DesignFromLayout` |
| wrecks | `WreckGenerator.LayTrim` |
| the ship editor, which loads a shipped ship with its trim written into the cells | `ShipTrims.TrimmedCells` |
| the check whether a design is still a shipped ship | `ShippedShipMatch`, `tools/pull_submissions.py` (both accept it with and without the trim) |

A small part is never hull: raiders count their hull points without it, a lost ship does not lose it as a hull cell, a space
wreck pays nothing for it (`WreckStructure.SmallParts`), and no livery stripe follows it. It is not in the ship's protected
design either (`SpaceStructure.Baseline`), so it is no hole to repair.

`ShipTrimChange.Support` names the hull cell that holds a part: the one it stands on, or for a piece without a cell under it
(a bit of wing) one beside it. A part is never there without its support, on a ship and on a wreck alike.

## What the owner did comes first

The order of a player's ship is plain hull, trim, own edits. `ShipTrimOverlay` keeps these rules:

- **A block or a door of the owner's beside a sloped cell** gives that cell its full side back, so the block stands against
  a wall and not over a gap. "Beside" means a shared face. The dye stays. A door counts only where it fills an empty cell.
- **A small part goes** when such a block or door stands beside it or anywhere straight in front of it. A block in front of it
  is the ceiling or the wall of a room the owner built onto the hull, and no antenna stands in the middle of its floor.
- **A small part goes with its plate**: taken out for a stair hole or a window, shot away, or lost with the ship.
- **A small part is the owner's to change.** On foot and on a spacewalk they take it out like a block of their own, and a block
  or a door built into its cell replaces it. It holds nothing: a block needs hull or another block beside it.
- **A poster, a sign or a frame** keeps the flat wall it hangs on, and no part stands in front of it.
- **A stored cell that looks like the design does or did is no block of the owner's.** Repairs are stored as cell edits. A
  plate repaired before the trims is stored as a plain cube, and it must not stay a cube for ever. Its row is skipped and the
  design's look counts. A new repair of a trimmed cell stores the plain look for the same reason.
- **Damage stays damage, and a cell the owner took out stays out.** A small part never appears on a cell the owner ever
  touched, and one that gave way is no hole to repair.
- While the ship is up, a cell only changes toward the plain form. When the owner takes the block away again, the slope
  comes back with the next build of the hull (a start, a landing). Only a repair brings parts back at once, with their plates.

**Air.** Only a full block holds the air, as everywhere. `SpaceStructure.DesignForms` remembers the design's own formed cells,
and such a cell holds the air as long as nobody changed it. A ramp that a player puts into the hull leaks as before.

Self-built and user ships have no trim. A design that was made from a shipped ship in the editor carries the slopes in its
own cells, because the special elements glass and light now carry form, dye and glow too (`ShipCellBlocks.Map`). An engine
carries them only as a gun (`GunBarrel`, `GunMuzzle`): any other engine stays the plain block its flame is placed on.

## Wrecks

The generator builds and decays the wreck without knowing the trim, then lays it over the result. So the blocks, the holes,
the loot and the list of what a repair needs are the same with and without it. A cell that still stands takes the form, a
scorched one too. The dye stays only where the cell still has its own block. An alien wreck of crystal takes the forms and no
dye. A small part is left only while the cell that holds it stands, and a lamp among them is gone.

A wreck stands in a world as blocks, so an old one must be rebuilt exactly as it was:

- on a planet, the wreck's record has `trim=1` in its layout line when it was made with a trim
- in space, `WorldMetadata.SpaceWreckTrims` lists the wrecks that have one

A wreck without that mark is rebuilt plain, for good. A claimed wreck becomes a ship of its type and shows the trim like any
other. If the trim file of a hull is changed later, a standing planet wreck keeps its blocks and forms and only its repair
would ask for the new form; keep that in mind when you change a trim that has shipped.

**Engines (#4891).** A crashed ship stands in the world as plain blocks, so nothing else tells the client where its stern is. Its
engine blocks store the side their exhaust leaves through, as the front of a cube (`StandingShipEngines`, `CubeFacing`), and the client
puts the round bell of a flying ship there ([LOOK.md](LOOK.md) §28). To every rule the block is still a whole cube, and mined it is
the plain item. The record says `engines=1`; one without it is a wreck from before and is rebuilt without. An engine the decay
took gets its side back with the repair. In space a wreck needs none of this: its hull has a plan like every ship in flight.

**Ships parked in a giant wreck (#4890)** wear their trims too, see [GIANT_SHIPS.md](GIANT_SHIPS.md) §4.2.

## Making a trim

```bash
uv run --no-project python tools/ships/gen_ship_trims.py            # writes all of them
uv run --no-project python tools/ships/gen_ship_trims.py scout      # one
uv run --no-project python tools/ships/gen_ship_trims.py --check    # changes nothing, fails when a file is out of date
uv run --no-project python tools/ships/gen_ship_trims.py --map      # where there is room for small parts
```

Most cells follow from rules: roof edge and belly edge, corners, thin wings, sloped lookouts, the dark line round the belly.
The `SHIPS` table in the script holds what a rule cannot know: the accent colour, a square roof edge, guns, small parts and
corrections by hand. The script checks what it writes, and `ShipTrimTests` checks it again against the hull the server builds:

- the cabin, its air, its doors and the ship's extent stay as they were; seen from above the outline is the same
- no station changes, no floor beside a way in, nothing stands behind a nozzle or in front of the hatch
- left and right look alike wherever the hull does
- parts stand on a flat plate, away from glass, nozzles and lamps, and there are few of them
- nothing hangs free: thin forms leave gaps that a full block did not, so a gun or a nav lamp beside the hull may need a joining
  piece (`joins` in the table). `ShipTrimPartsTests` checks the whole ship in eighths of a cell

### The Guardians

```bash
uv run --no-project python tools/ships/gen_guardian_trims.py            # the drone, the UFO and the commander drone
uv run --no-project python tools/ships/gen_guardian_trims.py --check
```

The same rules with two differences (#4766). A Guardian trim never dyes a cell, so the dark steel, the red band and the red
rim stay, and the lamps among its small parts are red. And these hulls are small: a slope on every edge would leave no flat
face for a raised plate ([LOOK.md](LOOK.md) §28). So the pods and flanks of the drone stay flat, and at most one small part
stands in a line with a flank (a second one at the other end closes the line, and the plate is gone). The corners of the UFO's
rim are upright ramps: from above the disc has eight straight sides instead of steps.

The size of a hull decides its frame, its aim and its collision. No part stands outside the box of the hull or farther from
its middle than the farthest hull cell; `NpcShipTrimTests` and `NpcHullLookTests` hold that.

## Ships without a trim file

- **The Guard Fighter** (`star_dart`, #4783) is made of formed and dyed cells from the start, so there is nothing to lay over it. Its
  layout is written by `tools/ships/star_dart.py` (`--check` says whether the file is up to date, `--map` prints the layers).
  The script's header lists what must stay true when a cell is changed; `StarDartHullTests` checks it on the built hull. A
  cell without a dye wears the owner's ship colour: the front hull and the fins.
- **Traders and raiders** fly the players' hulls and get their trims with them. A raider's livery also paints the small
  parts; its hull points still count the plain hull (`SpaceStructure.HullCellCount`).
- **The hunters' shuttle** is no layout. Its forms and parts are in code, `HunterShuttleHull.Shapes`: one table for the ship in
  flight and the one that stands at a camp. A camp that already stands is stored as blocks and stays as it is.
- **The giant ships and the escort cruiser** have thousands of edges and get theirs by rule: `GiantShipTrim`,
  [GIANT_SHIPS.md](GIANT_SHIPS.md) §4.1.

When a changed layout goes through `tools/merge_ship.py`, that hull's trim is deleted: a layout saved from the editor has the
slopes in its cells already.
