# Vehicle workshop — a speeder or boat built from blocks (#4260)

A player builds their own **speeder** or **boat** out of ordinary blocks. The `vehicle_workshop` block marks a build
box behind it; the player builds in that box and asks, at the block, to have the box built into their design for one
vehicle kind. The design is **cosmetic**: speed, hull points, energy, handling and the driver's seat stay the kind's.

The server is the truth, as everywhere: the client names the workshop's cell and the vehicle kind, the server reads the
box, decides, changes the world and the player record, and answers with a line of text.

## The box

`VehicleDesign` (Shared, `Definitions/VehicleDesign.cs`) holds the arithmetic both sides use.

- **Size:** 3 wide × 3 high × 5 long (`Width`, `Height`, `Length`; 45 cells). The axes are the vehicle's own, the
  same as the hand-authored designs in `VehicleVoxels` (Client.Core), one layer higher: `x` across (0 port … 2
  starboard), `y` up, `z` from the stern (0) to the bow (4).
- **Place in the world:** behind the workshop block. The block has `"facing": "toward"`, so its stored front
  (`CubeFacing.FrontOf`) looks at whoever placed it; the box's stern row touches the block's **back**, the bow points
  away from the front, the bottom layer is level with the block, and the box is centred on the block
  (`VehicleDesign.BoxCell`, `Axes`, `BoxBounds`). A block without a stored front reads as front −Z.
- **Left and right are kept:** `x` grows to the right of someone looking from the stern to the bow, so what is built
  on the right of the box drives on the right of the vehicle.
- **The seat:** the two cells above the middle of the floor, `(1, 1, 2)` and `(1, 2, 2)` (`IsSeat`), must stay empty —
  the driver sits on the vehicle's root there. The floor cell under them, `(1, 0, 2)` (`IsSeatFloor`), must be filled.
- **Minimum:** `MinBlocks` = 6.

## What may go into a vehicle

`GameServerVehicleWorkshop.cs` (a `GameServer` partial) reads every box cell. Air and fluid are empty cells. A filled
cell stops the build — the whole build, with a line that names the block — when any of these holds:

| Check | Why |
|---|---|
| it is a seat cell | the driver needs the room |
| `IsBreakProtected` for this player, or the block is not mineable | a build removes the block, like mining it |
| the save has no player edit on the cell (`HasPlayerBlockEdits`) | natural ground and generated buildings must not be mined by a box |
| the shape is not a whole cube, or the cell carries a paint design | a design stores block key and dye only — a cut shape or a painted picture would be lost |
| the block is not plain building material (`IsVehicleMaterial`) | see below |

Plain building material is a block of category `building` or `terrain` that an item places, with no emission, no
`facing`, no blast, that is not a container and not a blueprint-special block. That leaves out everything that
registers with a world system (machines, lamps, conduits, beacons, base cores, doors, crates) — a vehicle design is
decoration and hooks into none of them.

A known edge: a natural block a player dyed or reshaped counts as player-edited (the save has an edit on its cell).

## Build, rebuild, reset

A build is **refused as a whole or carried out as a whole**; nothing is ever lost.

1. The blocks the player's previous design for that kind held go into a `MaterialPool` — each as the item that places
   the block, with its dye (`ItemKey.Compose`).
2. Every box block leaves the world without a drop (`ConsumeVehicleBoxBlock`: set to air, broadcast, station
   write-back, registrations forgotten, fluid and support follow-ups as for a mined block).
3. The design code is stored in `PlayerState.VehicleDesigns[kind]`, copied onto the player's deployed vehicles of that
   kind (`VehicleSystem.ApplyDesign` → `DeployedSpeeder.Design`, broadcast as `NetSpeeder.Design`) and applied to
   every vehicle of that kind the player deploys later.
4. The player is saved; inventory and `VehicleDesignList` go out; what the inventory could not take is spilled on the
   ground at the workshop (`SpillPoolOverflow`).

A **reset** does steps 1, 3 (with an empty code) and 4; it is refused when the kind has no design. Requests are
throttled to one per second per player. The handler refuses on the Other Side, aboard a ship, in space, out of build
height, out of reach, or when the named cell is no workshop block.

The design belongs to the **player and the kind** — not to the workshop block and not to the vehicle item — so it
survives mining the block, packing the vehicle up and a server restart.

## The design code

`1;key~tint~glow,key,…;<45 symbols>` — a version, the list of distinct materials (tint and glow left out when 0),
and one symbol per cell in `Index` order (`.` empty, else the material's letter, 52 letters). Block **keys**, not
numeric ids: a later change of the block set needs no remap, and a key the content no longer has is simply not drawn
(and yields nothing on a refund). `TryDecode` rejects anything that is not a well-formed code — the client then draws
the standard design.

## Wire and storage

| What | Where |
|---|---|
| `BuildVehicleDesignIntent { X, Y, Z, Kind, Reset }` | codec tag 377, client → server |
| `VehicleDesignList { Kinds[], Codes[] }` | codec tag 378, server → the owner, on join and after every build or reset |
| `NetSpeeder.Design` | a new trailing field; an older client ignores it and draws the standard hull |
| `PlayerState.VehicleDesigns`, `DeployedSpeeder.Design` | in the player record (snapshot DTO) |

The three new blocks of this change (`cut_stone`, `stone_bricks`, `vehicle_workshop`) shift the numeric block ids:
save version **26**. The protocol version is unchanged — the join compares the content fingerprint.

## Client

- **Drawing the vehicle** — `SpeederView.BuildMesh`: `VehicleVoxels.TryDesignCells` turns the code into cells and
  dyes; a design is meshed without the hull paint (the blocks keep their own look), dyed cells get their modifier, and
  the engine glows are placed only where the stern corners are filled. The "player enclosed" test uses the built
  hull's height (`VehicleHull.DesignHeight`). The held miniature keeps the standard look.
- **The box frame** — `VehicleWorkshopFrameView`: twelve unlit bars for the box (the bow end in a second colour) and a
  small frame for the seat, drawn for the workshop block the player last aimed at while it stands and the player is
  within 24 blocks. Render-only: no collider, no light source.
- **The window** — `VehicleWorkshopUI` (opened by `InteractKind.VehicleWorkshop`, E at the block): one row per kind
  with its status, *Build from the box* and *Reset*. A click sends the intent and closes the window, so the answer and
  the box are in view. It does not pause a singleplayer world (an in-world panel, like the tuning garage's).

## Tests

- `VehicleDesignTests` — the box for all four fronts, the seat, the code round trip and every malformed code.
- `VehicleWorkshopTests` — build, rebuild, reset, per-kind designs, dyes, restart, every refusal, protection, spill.
- `VehicleDesignClientTests` (Client.Tests) — code → cells, unknown blocks, hull height, the interact kind.

The block reuses the tech machine tiles (`face_tech_side`, `face_tech_top`, `metal_panel`); it has no texture of its
own.
