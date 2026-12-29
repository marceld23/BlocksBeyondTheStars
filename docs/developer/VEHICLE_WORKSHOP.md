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
  hull's height (`VehicleHull.DesignHeight`). The held miniature keeps the standard look. A vehicle without a design has its
  standard blocks: see the next section.
- **The box frame** — `VehicleWorkshopFrameView`: twelve unlit bars for the box (the bow end in a second colour) and a
  small frame for the seat, drawn for the workshop block the player last aimed at while it stands and the player is
  within 24 blocks. Render-only: no collider, no light source.
- **The window** — `VehicleWorkshopUI` (opened by `InteractKind.VehicleWorkshop`, E at the block): one row per kind
  with its status, *Build from the box* and *Reset*. A click sends the intent and closes the window, so the answer and
  the box are in view. It does not pause a singleplayer world (an in-world panel, like the tuning garage's).

## The standard vehicles (#4771)

The speeder, the boat and the Guardian speeder are built like the reworked ships: from the game's blocks and forms. Every part one
sees is **one block in one cell** of the 3 × 2 × 5 hull box, with that block's texture, an optional dye and one form that is turned
in quarter turns. There are no other parts but the engine bells and raised plates the ships get on such cells, the glows and the
light beam. The server knows nothing of it.

- **The cells** — `VehicleVoxels.Cells(kind, block)` (Client.Core) returns `VehicleCells`: blocks, dyes and forms by cell. It is the
  only source, for the vehicle in the world, its collider and the miniature in the hand. `VehicleCells.Turned` and `Corner` name a
  form's direction by where its top and its high side point ("upside down, high toward the bow") instead of by yaw and up-face.
- **The forms** — wherever a form of the game shows the part, it is used: ramps and corner ramps for the nose, the undercut stern,
  the fairings and the boat's slanted sides and shoulders, a hull vent on each side deck, a running light as tail light. For what none
  shows (steering bar, windscreen, seat, headlamp, the boat's thin sides, pointed bow, bench, helm, motor, the laser) `VehicleForms` has 8³
  bitmaps in the player forms' format, within the form editor's box budget, with colour slots. They are **not** forms of the game:
  no `BlockShape`, no name, no icon, nothing to craft, and no save or message holds their numbers. The numbers (from
  `ShapeCode.FirstReservedBuiltIn` upward) only exist inside a vehicle's own grid; `BlockShapeGeometry` looks them up beside the
  built-in and the player forms. A form handed out to the game takes the highest free number (from 255 downward), so the two ranges
  are far apart.
- **The mesh** — `ShipMeshBuilder.BuildVehicle`: the ships' hull paint, `HullDetails` plan and `worldShape` delegate, so a cube
  beside a cell with a form keeps the faces one can see. There is no mesher of its own. `BuildGrid` below it also meshes a workshop
  design, without paint and details.
- **Dyes** — the lamps, the tail light, the stripe and all of the Guardian speeder are dyed `iron_wall`: on a hull with a plan that
  block takes a dye as a coat of paint, while any other block keeps the brightness of its own picture and only changes its hue.
- **Paint** — the owner's hull colour is on the undyed `iron_wall` cells, with a form or without: the speeder's body and the hood of
  the boat's motor.
- **The place** — the box's middle is over the vehicle's root (`VehicleHull.OffsetX`/`OffsetZ` = −1.5/−2.5), for workshop designs too,
  so the driver stands in the middle of the seat's cell (1, _, 2). It was −1/−2 before, half a block off to the side and ahead. The
  server does not know the offset: getting on and off, the seat rule and the muzzle all count from the root. Two of its distances
  still depend on the hull's half width and half length: the cells it puts a driver on who gets off (two or three to the side, clear
  of the hull) and `SpeederDeployDistance` (3, the half length and half a block of room, so a speeder unfolds just ahead of the
  player and not around them).
- **When it turns solid** — `VehicleHull.IsSolidFor`: a hull the player's capsule still touches at that moment (its driver just got off, or it
  unfolded on somebody who had moved on) lets the player step out and becomes solid once they are clear of the box or stand on a deck. From then on
  it stays solid until somebody is really inside.
- **Standing on it** — the decks are lower than the box, so `VehicleHull.Encloses` alone would take somebody on the nose for somebody
  inside and switch the parked vehicle's collider off. `VehicleHull.StandsOn` asks `VehicleSolids` for the surface under the feet.
- **The driver.** The figure stands and its walk goes on while the vehicle moves. `VehicleDriverTests` moves the figure's boxes
  through a whole stride at four speeds with the same curves (`HumanGait`): no part may be inside a block, the steering bar must be
  in reach and the view ahead free. That leaves the seat five micro cells of its cell, the dashboard a room for the shins, and puts
  the bar at the front half of cell (1, 1, 3). Run it after every change of a cell.
- **The boat's floor** is at 0.75 in the frame of the box, the drawn water at 0.24 to 0.36. The floor is solid down to the keel, so
  no water shows in the boat.
- **Quality levels** — those of the ships: bells and plates by `HullDetails.LevelNow`, soft edges of the bitmaps on Medium and High
  only. Another preset builds the vehicle again.
- **The engine glows** of a standard speeder sit in the bells (`SpeederView.BellGlows`), those of a built one at the stern corners
  (`EngineGlows`).

**What they cost.** Vertices / triangles of the whole vehicle in the world, engine glows included, and the triangles of the parked
vehicle's collider:

| | High | Medium | Low | Potato | Collider |
|---|---|---|---|---|---|
| Speeder | 3,600 / 1,718 | 3,568 / 1,702 | 2,348 / 1,148 | 2,104 / 1,026 | 540 |
| Boat | 3,364 / 1,594 | 3,364 / 1,594 | 1,684 / 828 | 1,684 / 828 | 816 |
| Guardian speeder | 3,984 / 1,902 | 3,952 / 1,886 | 2,492 / 1,220 | 2,248 / 1,098 | 612 |

Before #4771 they had 686, 580 and 1,648 vertices on every level. Keep a standard vehicle under 4,000 vertices on High: the number
of boxes in the bitmaps decides, because on High and Medium each box also gets soft edges.

## Vehicle kinds of their own — the Guardian speeder (#4504)

A vehicle item's `vehicle.kind` is either a designable kind (`speeder`, `boat`, or empty in an old record) or, for an
authored vehicle, **the item's own key** — packing it up gives back the item its kind names (`VehicleSystem.VehicleItem`),
and the content check refuses a new kind that is not its key (`GameContent.VehicleValidation.cs`). The Guardian speeder
(`guardian_speeder`) is the first: a ground vehicle with its own speeds (15 / boost 23), `hoverOverWater`, and two new
`VehicleProperties` fields:

- **`hull`** (default `VehicleProperties.DefaultHull` = 120, the old fixed value for the speeder and the boat; the
  Guardian speeder 180) — `DeployVehicle` writes it into `DeployedSpeeder.Hull`/`HullMax`.
- **`weapon`** — a `ToolProperties` block (damage 30, range 28, cooldown 0.5 s, `energyPerUse` 1.5, `fx.color`
  `#3d8cff`). Null on every other vehicle.

**No workshop design** applies to it: `VehicleDesign.Designable(kind)` is false, so `DeployVehicle` and `ApplyDesign`
never copy a design onto it, and the client draws the speeder's cells in near-black `#16181C` with blue lights (`HasOwnLook(kind)`,
`VehicleVoxels.GuardianSpeederCells`), never in the owner's hull colour. In the place of the windscreen it has a gun: a shield, the
breech, and a barrel of two half forms in the cells (1, 0, 5) and (1, 1, 5), one cell ahead of the box, because the beam's line
(`VehicleWeaponRules.MuzzleUp`/`MuzzleAhead`) lies on the border between the two rows. `GuardianSpeederLook` (Unity) adds the blue
spot light and names the muzzle.

**The laser.** `VehicleFireIntent { SpeederId }` (codec tag **379**, client → server; refused on the Other Side). The
client's `VehicleLaserControl` sends it while the primary button is held and the weapon's cooldown has passed (touch:
the `SpeederFire` button). `VehicleSystem.HandleVehicleFire` (`VehicleSystem.Laser.cs`) checks the driver's seat and the
weapon, keeps the cooldown on the live vehicle (`ServerSpeeder.NextShotAt`), prices the shot with
`VehicleWeaponRules.ShotCost` (free where crafting is free or with instant build), refuses an empty cell with
`@srv.speeder.laser_empty` (at most every 3 s), and asks the host for a target: `GameServer.VehicleWeaponTarget` takes
the nearest hostile machine, fighting robber or hostile/provoked animal (the sentry's rules: never a player, companion,
giant, Quali or an animal in a duel) inside `VehicleWeaponRules.InFront` (±15°, or within 1.5 blocks sideways) and the
weapon's range, with the player's line of fire. The hit is a `SentryShot` tracer in the weapon's colour from the muzzle
(3.3 ahead, 0.8 up, `VehicleWeaponRules.Muzzle`) and then `LandHit` — so loot, story credit and events follow like any
player blow. Flat damage, no knockback, no block damage.

**The shot with no target (#4523).** With nothing valid in front the beam still shows:
`GameServer.FireVehicleWeaponFreely` marches level from the muzzle along the heading in quarter-block steps, up to
`weapon.Range − MuzzleAhead` (so the beam ends as far ahead of the seat as a hit reaches) or to the first solid block —
a block the player walks through (`WalkThroughBlocks`: leaves, flora, a torch) lets it pass, like the player's line of
fire. It broadcasts a `SentryShot` with **`Free = true`**, the end point **`EndX/EndY/EndZ`** in the muzzle's frame and
**`EndsOnBlock`**; `TargetId` stays empty. The beam is a picture only: no block, animal or fire is touched, it costs no
energy, and it starts the cooldown like every shot. An empty cell fires nothing, free beam included. The three fields
are additive (contractless), so there is no protocol step: an older client finds no target and draws nothing. The
client (`WorldEntities.SentryShotEnd`) draws the same tracer to the end point, with the impact flash only when the beam
ends on a block. `HandleVehicleFire` returns a `VehicleShot` (`None`, `Beam`, `Hit`) for the tests.

**The cooldown's slack (#4523).** The client repeats a held trigger once per cooldown by its own clock; the server
reads the presses once per tick. At the default 15 ticks a second half a second is 7.5 ticks, so the presses are read 7
and 8 ticks apart in turn, and every 7-tick press (0.47 s) was swallowed: one shot a second instead of two. The server
now lets a press through up to `VehicleWeaponRules.CooldownSlack` (0.15 s) early, and `NextReadyAt` then counts the
next cooldown from the time the weapon was due, not from the early press — the rate over time stays at one shot per
cooldown.

**The plan.** `guardian_speeder_plan` is a `component` with the new item field **`teachesBlueprint`**. Taking it from a
**world** container (`ContainerSystem.LootContainer`, every kind except a player's `crate`) calls
`GameServer.LearnFromTakenItem`, which unlocks the blueprint once (`CompleteBlueprintUnlock`); the finder keeps the plan.
Using it (`ConsumeItem` → `TryUsePlan`, before the consumable check) teaches a player who does not know the blueprint and
uses the plan up; a player who knows it hears `@srv.plan.known` and keeps it. The blueprint carries
`hiddenUntil: "blueprint:guardian_speeder"`, so it is never offered for research. The recipe is at the workshop:
speeder + guardian_plate ×8 + circuit_board ×2 + energy_cell_1 ×2 + light_blue ×2. The plan lies in the back room of the
old SPS garage landmark ([LANDMARKS.md](LANDMARKS.md), terrain generation 58).

No new block, no save-version or protocol change: an older client sees a `NetSpeeder` with an unknown kind and draws a
plain speeder.

## Tests

- `GuardianSpeederTests`, `VehicleLaserTests`, `GuardianSpeederPlanTests`, `SpsGarageLandmarkTests` — the Guardian
  speeder's data, deploy and pack-up, the laser's targets, cone, cooldown (with its slack) and cost, the free beam
  with its end point, the plan, and the garage's gate.
- `VehicleBlocksTests` (Client.Tests) — the standard vehicles: every cell in the box, left like right, the vehicles' own forms valid,
  within the budget and unknown to the game, no open side, the bells on the engines, the barrel at the muzzle, the paint, the
  Guardian speeder's dyes, the boat's floor above the water.
- `VehicleDriverTests` (Client.Tests) — the driver, standing, running, in the air or carrying something, is inside no block, reaches the bar and sees ahead.
- `VehicleHullTests` (Client.Tests) — the place of the box, and who counts as inside it, and when a new hull turns solid.
- `VehicleDesignTests` — the box for all four fronts, the seat, the code round trip and every malformed code.
- `VehicleWorkshopTests` — build, rebuild, reset, per-kind designs, dyes, restart, every refusal, protection, spill.
- `VehicleDesignClientTests` (Client.Tests) — code → cells, unknown blocks, hull height, the interact kind.

The block reuses the tech machine tiles (`face_tech_side`, `face_tech_top`, `metal_panel`); it has no texture of its
own.
