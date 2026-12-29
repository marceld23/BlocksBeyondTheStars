# Guardian ships — the drone and the UFO as ships a player can fly

Package `guardian ships 2026-12` (#4433–#4438), an idea of Justus. The Guardian's space drone and the Guardian UFO are
two real ship types. A player finds one as a wreck — crashed on a planet or drifting in space — repairs it block by
block, pays a price and flies it. The hostile drones and UFOs in space fly the same two hulls.

This page is the overview. The parts that belong to an existing system are described there:

| Part | Where |
|---|---|
| A ship without a boost, built-in modules, the patrols' truce | [SPACE_COMBAT_CONCEPT.md](SPACE_COMBAT_CONCEPT.md) |
| Stations stacked up a wall (crosshair pick, decor) | [SHIP_TYPE_EDITOR.md](SHIP_TYPE_EDITOR.md) |
| The Guardian scanner (tier 4) | [SHIP_SCANNER.md](SHIP_SCANNER.md) §5a |
| Repairing and claiming a wreck in space | [DEBRIS_FIELDS.md](DEBRIS_FIELDS.md) §5a |

## 1. The two ships

Both are entries of `data/ships.json` with `"faction": "guardian"` and a `wreck` object (§3). Neither has a blueprint
or a craft cost: a Guardian ship is never built at a shipyard.

| | Guardian drone (`guardian_drone`) | Guardian UFO (`guardian_ufo`) |
|---|---|---|
| Hull / shield | 60 / 40 | 230 / 80 |
| Speed / handling | 1.9 / 1.9 | 0.65 / 0.6 |
| Boost | 2.0 × for 5 s | none (`"noBoost": true`) |
| Weapon damage | × 1.3 | × 1.2 |
| Cargo | 12 slots (`cargo_hold_small`) | 72 slots (`cargo_hold_basic` + `cargo_hold_1`) |
| Weapons from the start | `laser_cannon_2`, `ion_pulse` | `laser_cannon_2`, `scatter_cannon`, `point_defense` |
| Scanner | `guardian_scanner` (tier 4) | `guardian_scanner` (tier 4) |
| Claim price | 12 titanium ore + 6 Guardian plates | 20 titanium ore + 10 Guardian plates |
| World rule | space enemies on | UFOs on |

Two modules exist only in these ships: `guardian_scanner` and `cargo_hold_small`. They carry `"builtIn": true`
(`ShipModuleDefinition.BuiltIn`): no workshop builds one, no tuning garage fits one, and it cannot be removed. Every
other module can be built into a Guardian ship as into any ship — a bigger hold too. A ship with `noBoost` refuses a
module that only changes the boost (the afterburner).

## 2. The hulls

The layouts `data/ship_layouts/ship_guardian_drone.json` and `ship_guardian_ufo.json` are written by a script, not by
hand:

```
uv run --no-project python tools/ships/guardian_hulls.py
```

Change the script and run it again; do not edit the JSON files it writes. Both hulls use existing blocks only (dyed
`metal_panel` and `steel_floor`, `cable_tray`, glass, red lights, engine nozzles), so the package adds no block and no
save version.

- **The drone** is the smallest hull the game can fly: a box 3 wide, 5 long and 5 high with an engine pod on each
  flank. Inside there are two cells to stand in. The three stations are **stacked up the bow wall**: medbay on the
  floor, cockpit above it, cargo on top. Three rows are the least a stack of three needs, and the doorway rule (two
  free cells behind every door, `ShipStructureTests`) needs the two cells.
- **The UFO** is a rounded cabin 7 by 7 with a rim of 9 by 9 at half height, a glass dome and five stations on the
  floor (cockpit, medbay, workshop, quarters, cargo). The rim ends before the stern wall: the plane of the rear door is
  the door frame alone. The client guesses a hull's hatch from its stern wall where the server sends no hatch cells
  (`ShipHatch`, the landing and launch cinematics), and takes the lowest plane that is a mostly filled face for it —
  `ShipHatchTests.EveryAuthoredLayout_GuessesItsRearDoor_InsideTheHull` holds every authored layout to that.

- **The commander's hull** (#4449, `ship_guardian_drone_commander.json`, from the same script) is **no ship**: a closed
  shell 5 wide, 4 high and 6 long in dark grey with a big red eye on the bow (rim and pupil red lights, the iris dyed
  panel), two wings that span 17 cells with red tips, a dorsal fin and four engines. It has no stations, no door and no
  `ShipDefinition` — see §4.

Both layouts carry `"roomAccents": false` (`ShipLayout.RoomAccents`): the server does not paint the 3 × 3 accent pad
under each station, because these hulls author their own deck. The accent pass also skips a station that stands on
another station, and never repaints a station tile.

The cable trays are part of the hull. A wreck's missing cable tray has to go back in like any block, so the cable
tray has an item now (`cable_tray`, workshop: 2 cables + 1 iron plate → 2). A mined tray still drops a cable or a
wire at best, as it always did, so the recipe cannot breed cables.

## 3. The `wreck` object of a ship

`ShipDefinition.Wreck` (`ShipWreckRules`), all fields optional:

| Field | Meaning |
|---|---|
| `only` | The ship exists as a wreck only: it is left out of the raider pool, the trader pool and the box wrecks of old worlds (planet and space). The creative "all ships" grant (`GameServer.GrantedInCreative`) leaves it out of the Creative head start but hands it out, whole, in a Sandbox world (`GameMode.Creative`), whatever its `rule` says (#4443); the grant runs at every join, so an older Sandbox world gets it at the next one. |
| `origin` | The origin every wreck of this ship has (`guardian`) instead of the drawn `human` / `alien`. A Guardian wreck is never an alien hull of crystal. |
| `rule` | The world rule that must be on for the ship to join a wreck pool: `space_enemies` (`GameRules.SpaceNpcEnemies`) or `ufos` (`GameRules.AlienUfos`). |
| `claimCost` | What claiming the repaired wreck costs on top of the blocks. |
| `lootCaches`, `moduleCaches` | The least number of caches in the wreck (default two and one). The drone has one free floor cell, so it asks for one cache and no module. |
| `breachRadius` | The largest radius of a breach the decay tears (default two or three). A ball that size takes everything a five-block hull has above the ground; the drone asks for 1. |

`GameContent.ValidateShipWrecks` rejects an unknown rule or origin, a claim cost without a known item, and a
wreck-only or rule-bound ship without a hull layout.

### How a Guardian wreck is drawn

- `WreckGenerator.LayoutDesigns(content, claimable, packs, ruleOn)` builds the pool. A ship with a `rule` joins only
  when `ruleOn(rule)` is true. The server passes `GameServer.WreckRuleOn`; a caller that passes nothing draws without
  such ships.
- A planet has one wreck slot, and a Guardian wreck shares it with every other design: it is one more entry in the
  pool, not a second wreck.
- The design is pinned when the wreck is first stamped (the placement record) or first parked (`SpaceWreckDesigns`).
  So the package needs **no new terrain generation**: a planet nobody has visited can already draw a Guardian wreck in
  an existing world, and a wreck that stands keeps its design, whatever the rule says later.
- The box wrecks of worlds older than the layout wrecks draw from `content.Ships` without the wreck-only ships
  and those with an [open cockpit](OPEN_COCKPIT_SHIPS.md), so
  their draw — and every name and loot roll after it — is what it was.

### Repair and claim

- **Planet:** unchanged (`GameServerWrecks.cs`), plus the price. `ClaimWreck` calls `PayWreckClaimPrice` after the
  repair check: free where crafting costs nothing (creative, instant build), otherwise taken from backpack and hold;
  a refusal names the price and what is missing (`srv.wreck.price_missing`). `WreckRepairStatus.Price` carries the
  price to the repair card.
- **Space:** a wreck in space is claimable when its ship is wreck-only. It is repaired on a spacewalk, cell by cell,
  and claimed there — see [DEBRIS_FIELDS.md](DEBRIS_FIELDS.md) §5a. Every other space wreck stays salvage.

## 4. The enemies fly the same hulls

`GuardianShips` maps the space drone to `guardian_drone` and the UFO to `guardian_ufo`. Every spawn of those two
kinds goes through `GameServer.AddGuardianMachine`, which builds the ship's hull with `BuildNpcShipStructure` and
sends it like a raider's ship (`ship:bandit:<entity id>`, a `ship_remote` design). A claimed drone and a hostile one
are the same shape and size. Content without the ship or its layout builds no hull, and the client keeps its
hand-built model.

**The commander space drone** (#4449) flies a hull of its own: `GuardianShips.EnemyOnlyHull` names the layout
`ship_guardian_drone_commander`, and `BuildGuardianHull` builds it from the layout alone (a throw-away `ShipDefinition`
that is never added to the content). The client draws whatever cells it is sent, so the wire did not change. Because
there is **no ship** of that key, nothing a player can get ever reaches it: every ship list, the Creative and Sandbox
grants, the wreck pools, the raider and trader pools, the shops and the ship tests walk `content.Ships`, and a layout
file without a ship is in none of them (`GuardianCommanderTests.TheCommandersHull_IsNoShip_…`). Content without the
layout gives the commander the drone's hull. Keep it so: a commander hull must never become a `ships.json` entry.

## 5. The truce

A pilot in a ship with `faction: guardian` is spared by the ambient patrols (`GuardianTruceSystem`) until that
pilot's own shot hits a Guardian machine; the next flight starts with the truce back. Story fights (the finale's
gauntlet, the escort cruiser, the hunter shuttle) are not patrols and attack as always. Details in
[SPACE_COMBAT_CONCEPT.md](SPACE_COMBAT_CONCEPT.md).

### Peaceful Guardian ships keep their distance (#4675)

Two rules make a Guardian machine in space peaceful toward a pilot: Sandbox (`PlayerTakesDamage` is false) and the truce.
Both end in `SpaceQuarry(pilotId, hostile)` = false. While a machine (drone, UFO, cruiser, hunter shuttle) hunts nobody,
`PeacefulGuardianSystem` flies it past every pilot it leaves alone. The glue is `GameServerPeacefulGuardians.cs`, the hook
is the patrol branch of `MoveSpaceHostiles`.

- **Distance:** three lengths of the larger of the two ships (`DistanceFor`), at least 18 and at most 54. The ceiling keeps
  every machine inside the starter laser's 60, so a pilot who wants the fight can still shoot.
- **Course:** `KeepAwayCourse` is pure math. It looks four seconds ahead and moves aside in time, on a side that is fixed
  for each machine; the speed changes at a limited rate, so the course is a curve and the nose turns evenly. A pilot who
  flies straight at the machine pushes it along at the pilot's own speed (up to 60 units a second, above every player ship).
  A machine that is already too close, for example right after the switch to Sandbox, leaves at 20 at most.
- **Solid bodies win:** planets and moons (radius plus `SystemBodyLayout.KeepOutMargin`) and station hulls are never
  entered. A machine between a pilot and a planet slides out sideways.
- **Then the patrol goes on** round the same post. With no peaceful pilot in the flight the old patrol runs unchanged, and
  as soon as a machine hunts another pilot it fights as always.
- **Not touched:** raiders, traders and the ships of other players. There is no collision damage.
- **VEGA explains it once per player**, when such a machine is first near (70 units, or one and a half times the
  distance): `vega.hint.guardians_sandbox` in Sandbox (an ordinary once-per-save hint), otherwise
  `vega.sys.guardian_truce` (milestone `vega:hint:guardian_truce`; it came once per flight before). A god-mode pilot
  outside Sandbox hears nothing. Neither line has a recorded voice.

## 6. The AI's eyes (#4676)

In first person a Guardian ship shows no cockpit but what its AI sees: `Scripts/GuardianSightView.cs`, driven by
`FlightCockpitView` (the cockpit of the other ships and the rule of when either shows: [LOOK.md](LOOK.md) §27). Which ship
it is decides `GuardianSight.IsGuardianShip`: the active ship's design has `faction: "guardian"` in `ships.json`, the same
rule as the truce. A new Guardian design therefore has it without a code change.

- **Plain UI, no screen effect.** One overlay canvas (sorting order 5) under the flight HUD: a soft dark-red edge, scan
  lines, corner frames, a ring round the crosshair, up to eight brackets, two columns of digits. The three small textures
  are painted at the first use. While the visor draws the on-foot HUD, that HUD's picture lies under every overlay canvas;
  the red edge is weaker then.
- **Calm.** Nothing blinks. The lines drift 9 units a second at 4.5 % opacity, the ring turns 7° a second, digits and
  labels change four times a second. With reduced motion the lines, the ring and the digits stand still.
- **Brackets** (`GuardianSight.Marks`, `GuardianSightTargets`): the eight nearest ships, stations, wrecks, rocks and life
  pods in the picture, with distance and hull percent; hostile ones brighter. The ships of other pilots and of traders
  count too (`SpaceView._remotePlayers`); they show the distance only, because their hull is not on the wire. The object
  the target lock or the scanner frames is left out, so nothing wears two frames.
- **Digits** (`GuardianSightLayout.Column`): each column takes the tallest free stretch of its edge — free of the status
  block, VEGA's place, the radar and what stacks under it, the key hint and all touch controls. Without 90 free units
  there is no column.

## 7. Tests

| Test class | Covers |
|---|---|
| `GuardianShipWreckTests` | values, pools, the world rule, origin, decay of a tiny hull, caches, repair and the claim price |
| `GuardianShipRulesTests` | no boost, built-in modules |
| `GuardianHullTests` | the enemies' hulls |
| `GuardianCommanderTests` | the commander's own hull, and that it is no ship (#4449) |
| `GuardianTruceTests` | the truce |
| `PeacefulGuardianTests` | the keep-away course, its distance, the two lines of VEGA |
| `GuardianScannerTests`, `StructureScanRulesTests` | the scanner |
| `SpaceWreckClaimTests` | repair and claim in space |
| `StationPickTests` (client) | picking a station in a stack |
| `GuardianSightTests` (client) | which ships see through the AI, the brackets, the digits and their place |

The tests that walk every shipped layout (`WreckLayoutGenerationTests`, `WreckLayoutStampTests`,
`ShipLayoutEditorRoomTests`, `ShipStructureTests`) cover both hulls too.
