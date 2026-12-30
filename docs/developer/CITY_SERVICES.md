# City services

What a city offers that a town does not (epic #4201): a **spaceport** with six landing fields and a **supermarket**
with a grocer and three to five machines — and, with them, settlements that are bigger and mostly made of homes. The
world-generation side is terrain generation 51 (see [WORLD_GENERATION.md](WORLD_GENERATION.md) §66); the five machine
blocks work in every world, wherever one stands.

Related: [STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) (kits, modules, the planner and the baker),
[LIVELY_PLACES.md](LIVELY_PLACES.md) (plan revision 2, door signs, the people of a place),
[BASES_AND_TELEPORTS.md](BASES_AND_TELEPORTS.md) §8 (a base's landing pads, addressed by their cell — the machinery
the landing fields reuse), [NPC_TRADER_SHIPS.md](NPC_TRADER_SHIPS.md) (the planet's trader).

Every sale below is for credits, like every other trade (barter until v2026.12.3; credits since — see
[ECONOMY.md](ECONOMY.md)).

## 1. Bigger settlements (generation 51)

`WorldDescription.CityServicesGeneration` = 51 (`CurrentTerrainGeneration`). A body stamped for the first time in a
world of this generation draws the third planned kits, `<tier>_grown_3` and `<tier>_grid_3`
(`minTerrainGeneration` 51); the eight `_2` kits carry `maxTerrainGeneration` 50. A settlement that already stands
replays its pinned plan, so nothing moves in an existing world.

| Tier | Box side (`extent`) | Lots drawn (`modulesMin`–`modulesMax`) | Buildings placed, median of 300 seeds |
|---|---|---|---|
| hamlet | 48 | 5–8 | 5 |
| village | 72 | 12–17 | 10 |
| town | 96 | 20–28 | 18 |
| city | 128 | 36–48 | 36 (grown) / 37 (grid), never under 29 — plus the spaceport |

- The houses' draw weight is raised (×3 in a hamlet, ×4 elsewhere), so a settlement is mostly homes instead of one of
  every workshop. The resident caps of the tiers are unchanged: a bigger village has more roofs, not more people than
  the server budget allows.
- About one draw in twenty still takes a kit a world has outgrown (`KitsFromBeforeShare`), so a new world holds the odd
  small old-style city — without a spaceport or a supermarket.
- The kits, the modules and the three supermarket variants are written by `tools/gen_city_services_modules.py`
  (deterministic; it appends or replaces by key).
- **Since generation 52** a new city draws the fourth kits, `city_grown_4` / `city_grid_4`: the third city kits with
  four more buildings as random draws (town hall, clock tower, pharmacy, tuning garage). The third city kits carry
  `maxTerrainGeneration` 51 since then; hamlets, villages and towns still draw their third kits. See
  [CITY_BUILDINGS.md](CITY_BUILDINGS.md).

## 2. The planner's part

`SettlementPlanBuilder.Build()` runs `PickModules → TakeSpaceport → skeleton → PlaceSpaceport → PlaceCentre → GrowAll →
AddSquares → AssignHeights → ClaimYards`.

- **One of each service.** A city kit names `city_spaceport_1[_alien]` and `city_supermarket_1..3[_alien]`. They are
  not weighted draws: `SettlementPlanner.PickModules` takes exactly one module of each service function
  (`OneOfEachService`), so every city of these kits has one spaceport and one supermarket (one of the three variants).
- **The spaceport comes first** (`SettlementPlanBuilder.Spaceport.cs`). It is by far the biggest lot, so it does not
  wait for a free frontage: it is taken out of the lot list and seated right after the road skeleton in a **corner** of
  the box, its long side along either edge (eight ways). A way that would bury the plaza, a green or a main road is
  out, and so are the water-side corners of a bank village; of the rest the one that cuts the fewest road columns wins,
  a hash of the seed between equals (hash draws only — the random stream every older kit replays is untouched). Every
  road column in the corner region is taken back.
- **The apron road.** One lane column runs along the apron's two inner sides. Clearing a corner can cut a street whose
  only way round led through it; every cut street now ends at this lane, so no lot is left without a way to the plaza
  (300 of 300 seeds per kit).
- **The gate lane**, two columns wide, leads from the gate (the middle of the apron's inner long side) toward the
  plaza's row or column and on along it, until it meets a road that is not the spaceport's own (the step keeps a set of
  the columns it laid itself — the lane's own second column is not "a road it met").
- The apron is one level surface: it takes the height of the gate lane's first column, like every lot takes the height
  of its frontage.
- A box too small for the apron simply gets none; the 128-column city box always fits it.

## 3. The spaceport module

An apron of **59 × 40** with six landing fields of 17 × 17 (`BasePadRules.Size`), three by two, lanes of two columns
between and around them. Each field has a hazard border, a light in every corner and a cross in the city's colour; posts
with lanterns stand on the rim and green lights at the gate. A `landing_field` marker (`CityLandingFields.Marker`)
stands over the middle of every field — the only thing the server reads. A ruined city has no fields. The spaceport has
no door and therefore no door sign.

## 4. Landing fields on the server (`GameServerCityPads.cs`)

A field is a `ServerBasePad` without an owner (`Port` = the spaceport's key, `PortName` = the city's name, `PortCell` =
the middle of the apron; `IsCity`). It lives in its own list (`_cityPads`), so no base, no pad block and no base rule
ever sees it — but every landing path does, because they all ask the same few questions (`BasePadAt`, `HeldBasePad`,
`BasePadGroundAt`, `IsBasePadVolume`), which now also look at the city list (`CellPads`).

- **Registry.** `RegisterCityPads()` runs at the end of `CommitSettlements`: every `landing_field` marker of an intact
  settlement becomes a field whose cell is the floor block under the marker. The spaceport's key is
  `CityLandingFields.KeyOf(body, cornerX, cornerZ)` (`port|<body>|<x>|<z>`), kept on `SettlementInstance.Port`.
- **Storage.** The fields of all bodies are one named blob of the save (`city_pads`), rewritten only when a body's
  fields change — so a field stays known (and held by a parked ship) while its body is not loaded.
- **Found per player.** A spaceport appears in a player's landing chooser once they stood in the city: every two
  seconds `TickCityPortVisits` adds the key of the city a player is in to `PlayerState.DiscoveredBases` (the set that
  also holds the found bases), says so once (`srv.cityport.found`) and sends the pad list again. Landing on a field of
  a spaceport the player has not found is refused (`srv.cityport.unknown`), except for a pilot who flies within 48 blocks of it
  (`FliesOverField`): they see the field, may land there, and find the spaceport by that. See
  [ATMOSPHERE_FLIGHT.md](ATMOSPHERE_FLIGHT.md#landing-anywhere).
- **Open to everyone, held like any pad.** Access is `Everyone`; a landed ship holds its field, a second ship is sent
  to another one. Nobody can rename a field or change its access (`HandleSetBasePad` rejects a city pad).
- **Nothing is built there.** The field's volume (17 × 17, `BasePadRules.Clearance` high) is a landing-pad volume: no
  placing for non-admins. `IsBasePadProtected` also keeps the field's floor (the floor block and two under it) from
  being dug away; an admin may.
- **The planet's trader** takes the free field nearest to a present player within `TraderCityFieldReach` (the reach of
  a communal pad, 250) — after a market pad of a base, before a communal pad (`PickTraderPad`).
- **On the wire.** `NetLandingPad.City` (an appended contractless field — no protocol bump). A field goes out as a
  `Base` pad whose "base" is the city: `BaseName` the city's name, `BaseX/Y/Z` the middle of the apron, relation
  "other", access "everyone". An older client shows a stranger's open base pad and lands there just the same.

The client groups the fields like a base's pads and words them as a spaceport: `BasePadView.Group.City`,
`BasePadText` (`ui.cityport.title`, `ui.cityport.field`), `LandingPadChooser.BasePads` (`ui.cityport.list_hint`). The world map
and the pad panel treat them as base pads.

## 5. The supermarket module

A hall of 16 × 12 behind an awning: a glass front, a till with the grocer's counter, shelves, ceiling lights and a row
of machines along the back wall. The staff is one **grocer** who lives elsewhere (no bed in the hall). The door stands
within the baker's front-door depth, so the hall gets a door sign (`place_sign_supermarket`). The hall is furnished by
the module itself (no `room` marker — the room furnisher keeps out).

| Variant | Machines |
|---|---|
| `city_supermarket_1` | vending machine, return machine, parcel station |
| `city_supermarket_2` | vending machine, poster machine, arcade machine, parcel station |
| `city_supermarket_3` | all five |

An intact city protects its buildings, so the machines of a supermarket stay where they are; players use them there.

## 6. The five machines

All five are ordinary blocks (`category` machine, a picture tile on the front, `facing: toward`) with an item that
places them. Only the parcel station is for sale (a lot of the `grocer` counter in `data/market.json`: at the grocer
and the vending machine); the other four exist where a city put them — or where an admin places one.

### 6.1 Trade machines: vending, return, poster

A block with a `tradeTheme` (`BlockDefinition.TradeTheme`) is a counter of that theme (`counters.<theme>` in
`data/market.json`, [ECONOMY.md](ECONOMY.md)) for a player standing in the machine box: three cells sideways and two
up or down around the player's cell (`MarketStock.MachineReach`, `MachineReachUp` — the crafting stations' box, shared
by server and client, wrapped at the seam).

| Block | Theme | What it does |
|---|---|---|
| `vending_machine` | `grocer` | sells everything a grocer sells — also at night, when the grocer sleeps |
| `return_machine` | `returns` | buys scrap piles, scrap metal, rusted panels, broken machines and bones (the `@salvage` group) for credits, out of a machine purse; sells nothing |
| `poster_machine` | `posters` | sells blank posters |

(The order kiosk of the Blocks Restaurant, theme `fries`, is a trade machine of the same kind —
[CITY_BUILDINGS.md](CITY_BUILDINGS.md).)

- The trade screen bound to a machine sends the market intents with the machine's theme (`MachineTheme`), and
  `ResolveMarketPlace` (GameServerMarketPlaces.cs) accepts them while a machine of that theme stands in the box around a
  player who is not aboard a ship (`TradeMachineCellNear`). Every machine is a market place of its own (keyed by its
  cell, purse kind `machine`). There is no shop rule and no time of day, and nobody remembers the trade.
- Only the return machine buys (`ReturnsMachineTheme`, GameServerMarket.cs); the vending, poster and kiosk machines
  only sell. A machine never offers another theme's goods.
- The poster machine's lots are `exclusive`, so the travelling merchant's mixed stock never carries them.
- Aboard a ship no machine serves (the ship's own console trades).
- Client: E on the aimed machine (`InteractKind.TradeMachine`) opens the vendor trade screen bound to the machine's
  cell (`VendorTradeUI.Machine.cs`): the block's name as the title, `ui.vendor.theme.<theme>` as the header, the rows
  of the machine's quote. Outside the box the screen says "step closer".
- Until v2026.12.3 the machines bartered market recipes: `HandleCraft` asked `TradeGoesOverAMachine` (a vendor in
  reach served first), the return machine paid in iron ore, copper ore and carbon, and the poster trades were held
  above the hand recipe's cost.

### 6.2 Arcade machine

One fixed minigame per machine, playable without its data cube. Which game is a pure shared rule, so server, client
and tests agree without a stored value: `ArcadeMachines.GameFor(x, y, z, keys)` sorts the keys (ordinal) and takes
index `(x + 3z + 7y) mod n` — neighbours along x or z always differ. The keys are the games a data cube can hold, the
first 21 of the catalogue (`CityMachineAim.ArcadeGame`): the Start Sequence is the reward of its incident and never a
machine's game. E on the machine opens the Arcade
screen with the machine's game first on the rail ("on this arcade machine") — the same launcher, so keyboard, gamepad
and touch work as in the menu. The server needs no rule of its own: `HandleMinigameResult` banks the stars of any
catalogue game, so a game played at a machine counts like one played from the cube.

### 6.3 Parcel station

A personal locker of twelve slots (`PlayerState.ParcelLocker`, `ParcelLockers.Slots`) that opens at **every** parcel
station of the world — put something in at one, take it out at another.

- It rides the crate screen's messages under a pseudo container id, `parcel:x,y,z` (`ParcelLockers.IdFor`): no new
  message, no protocol bump. `GameServerContainers` hands every such id to `GameServerParcelLockers.cs`.
- Before every action the server checks that a parcel station stands at the id's cell, that the player is not aboard a
  ship and that they stand within `ParcelLockers.Reach` (6) of it.
- The locker is **no container**: it is not in the world's container store, so the Crystal Net (sensors, sorters,
  fabricators), explosions and the container broadcast never see it; its contents go out only to the player who has it
  open. Two players at one station each see their own. Mining a station drops the station and loses nothing.
- It is saved with the player record (`PlayerSnapshot.ParcelLocker`; absent in an older save ⇒ empty) and clamped on
  login like the other inventories.
- Client: `CrateUi` shows a locker id with the locker's own texts (`ui.parcel.*`) and without the filter button.

## 7. Compatibility

- **Save version 24** (`WorldMetadata.CurrentSaveVersion`): the five blocks shift the numeric block ids; the pinned row
  is in `SaveCompatibilityTests`.
- **Terrain generation 51**: server-side stamps only. Every chunk of every older generation stays bit-identical and
  every standing settlement replays its pinned plan; an older world gets no spaceport and no supermarket.
- **Protocol**: unchanged (one appended contractless field on `NetLandingPad`; the locker reuses the crate messages;
  three interact kinds are appended to a client-side enum).
- **Graphics tiers**: nothing here depends on the tier — High, Potato and the browser build show the same blocks,
  fields and screens.

## 8. Tests

`CityServicesPlanTests` (the kits, the modules, one spaceport and one supermarket per city, every lot reaches the
plaza, the medians, determinism), `CityLandingFieldTests` (found by a visit, a landing holds a field, strangers are
refused, no building on a field, the trader's field, the blob), `CityServicesWorldTests` (a real generation-51 world:
six level fields under open sky, the supermarket's machines and its hall as one closed room with the grocer — the
grocer's shop rule needs that —, a restart, and no spaceport in a generation-50 world), `CityServicesTests` (the five
blocks, the trades, the arcade mapping, the locker) and `CityMachinesClientTests` (the client-core aim, a machine's
game is a cube game, the wiring).
