# City buildings

Four buildings a city may hold, the people who keep them, and a second giant restaurant (epic #4223, parts
#4207–#4222) — built from children's sketches: Theo's town hall and clock tower, the pharmacy of Verena and Marie from
the school club, and Jafar's restaurant in the shape of a bag of fries.

- a **town hall** (German "Bürgerhaus") whose **mayor** opens the feedback form;
- a **clock tower** with four running dials;
- a **pharmacy** with a pharmacist who sells the doctor's goods;
- a **tuning garage** — only beside a spaceport — whose mechanic fits a ship module without its blueprint;
- the landmark **Blocks Restaurant** with fries, order kiosks, and keepers who tease Blocks King's food (and are
  teased back);
- since generation 57 a **police station** whose officer — a settler who still believes in the SPS — sells police
  gear (§10, #4480);
- since generation 60 a **restaurant** whose waiter serves plates, roasts and house drinks (§11, #4592, #4593);
- since generation 61 an **implant shop** whose cyborg trader sells cyber parts and where body parts can be changed (§12,
  #4619);
- since generation 63 a **school** where a teacher gives lessons and the town's children sit in class in the morning (§13,
  #4682), a **scrapyard** whose dealer sells parts and buys scrap (§14, #4683) and a **fire station** with a red engine, whose
  firefighter sells water, drinks and first aid (§15, #4684).

The world-generation side is **terrain generation 52** (`WorldDescription.CityBuildingsGeneration`; see
[WORLD_GENERATION.md](WORLD_GENERATION.md) §67): only a body stamped for the first time in a world of that generation
holds any of it, and every building is a random draw. Two new blocks (`tuning_console`, `order_kiosk`) shift the block
ids, so the **save version is 25**. The **protocol is unchanged** (13): no new message and no new field — the garage
rides `BuildShipModuleIntent`, the clock is one new value of `PlacePointKinds`, and the client recognises the mayor by
the nameplate key. (The credits package that followed raised the protocol to 14 — [ECONOMY.md](ECONOMY.md).)

Related: [CITY_SERVICES.md](CITY_SERVICES.md) (generation 51: the spaceport and the supermarket the garage and the
kits build on), [STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) (kits, modules, the planner and the baker),
[LIVELY_PLACES.md](LIVELY_PLACES.md) (door signs, the place list, the people of a place),
[LANDMARKS.md](LANDMARKS.md) (the template body and the stamper), [PLAYER_FEEDBACK.md](PLAYER_FEEDBACK.md) (the form
the mayor opens), [MAP_PLANETS.md](MAP_PLANETS.md) (Earth's metropolises).

Every sale below is for credits, and the garage's mechanic is paid in credits too (barter and payment in materials
until v2026.12.3; credits since — see [ECONOMY.md](ECONOMY.md)).

## 1. Generation 52: the fourth city kits

A body stamped for the first time in a world of generation 52 draws the fourth city kits, `city_grown_4` and
`city_grid_4` (`minTerrainGeneration` 52); the third city kits `city_grown_3` / `city_grid_3` carry
`maxTerrainGeneration` 51. Towns, villages and hamlets keep their third kits — nothing changes for them. A standing
settlement replays its pinned plan, so nothing moves in an existing world.

The fourth kits are the third ones with two changes:

- the town's still clock landmark (`lively_town_landmark_clock`) is no entry — in a city the new clock tower replaces
  it (a town keeps it);
- the four city buildings are entries of their own, human and alien, each `min` 0, `max` 1, weight **3**. Every weight
  copied from the third kit is doubled, so the old entries keep their proportions among themselves and a building
  weighs 1.5 old units (weight 1 gave about 44 % of the cities, weight 2 gave 66–74 %; the weights must stay whole
  numbers).

| Function (`StructureRoles`) | Module | Size W × H × L | Ring | Keeper marker | Share of the cities (300 seeds per kit) |
|---|---|---|---|---|---|
| `town_hall` | `city_town_hall_1[_alien]` | 12 × 17 × 11 | 0 (plaza) | `mayor` | 61 % |
| `clock_tower` | `city_clock_tower_1[_alien]` | 7 × 22 × 7 | 0 (plaza) | — (a `clock` marker) | 59 % |
| `pharmacy` | `city_pharmacy_1[_alien]` | 12 × 11 × 10 | 1 | `pharmacist` | 64–66 % |
| `garage` | `city_garage_1[_alien]` | 15 × 7 × 12 | 1 | `mechanic` | 61–63 % of the cities with a seated spaceport |

`StructureRoles.CityBuildings` lists the four and `StructureRoles.IsCityBuilding(function)` asks. None is a
`landmark_` function, so the one-landmark rule never touches them and the clock tower may stand beside a settlement's
landmark.

The rare draw "from before" (`GameServer.KitsFromBeforeShare`, about one pick in twenty) works unchanged: in a world of
generation 52 the third city kits are outgrown and join the older kits in that pool, so such a city has a spaceport and
a supermarket but none of the four buildings.

### The modules

Family `settlement_city_buildings`, tier `city`. `tools/gen_city_buildings_modules.py` writes the eight modules and
the two kits (upsert by key, idempotent) and caps the third city kits; run it with
`uv run --no-project python tools/gen_city_buildings_modules.py`. Never edit its output by hand. (It and
`tools/gen_city_services_modules.py` rewrite the same two data files; the older script keeps a later
`maxTerrainGeneration` it finds.)

Every module has an `entrance` marker on its −Z edge (the road side), one front door within three rows of it, no
`room` marker (it is furnished by the script — the room furnisher's pieces include working blocks) and no `npc`
marker. Only plain blocks, lamps and beds — no workbench, forge, campfire, tank or Crystal Net device; the one working
block is the garage's console. The alien variant has the same shape with the city's crystal at the corners.

- **Town hall.** Two storeys under a gable roof whose ridge runs along the front; on the ridge two crossed flags in the
  city's accent and roof colours. A two-wide door between lantern posts. In the hall a desk with the `mayor` marker
  behind it at (5, 1, 7) and benches before it; a staircase to the mayor's flat with the bed.
- **Clock tower.** A 5 × 5 base with the door, a 3 × 3 shaft with slit windows, the **head — a closed cube of
  5 × 5 × 5** (rows 13..17) — then a narrower roof and a spire. The **`clock` marker stands at (3, 15, 3)**, the middle
  cell of the hollow head. Each side face of the head is flat and solid, its middle 3 × 3 is `travertine` (the dial
  plate), and its surface lies exactly 2.5 blocks from the marker cell's centre — where the client draws the dial.
  Nothing stands in front of a face, so the tower looks the same from all four sides however a lot turns it. Nobody
  lives there, and it has no door sign.
- **Pharmacy.** A shop behind a paved strip under an awning: the door between two display windows and, right above
  it, a green cross of `light_green` on a raised front. Inside a counter with the `pharmacist` marker behind it,
  shelves of pots and crates, and a back room with the bed.
- **Tuning garage.** A hall behind an apron: a gate four wide and three tall with one `door_slide` marker (one sliding
  door of width four, so the hall is a closed room). Exactly one `tuning_console` against the back wall at (5, 1, 10),
  its front looking out of −Z, the `mechanic` marker beside it. Tool shelves, tyre stacks, parts crates; a side room
  with the bed. On the flat roof a row of 13 lights along the front edge — red, green, blue and white in turn.

### The planner and the baker

Every new rule reacts only to the four new functions, so a kit without them (every kit before generation 52) plans
exactly as before — pinned by plan fingerprints of generation-51 cities and towns.

- **At most one of each** (`SettlementPlanner.OneOfEachCityBuilding`, after `OneLandmark`).
- **No spaceport, no garage.** `SettlementPlanBuilder.PlaceSpaceport` returns whether it seated the apron; when the
  plan holds no seated spaceport, every `garage` pick is removed before the lots grow.
- **Rings** (`StructureRoles.Ring`): the town hall and the clock tower at the plaza (0), the pharmacy and the garage
  in between (1). The garage would fit the edge (2), but ring 2 grows last, after every house — measured, a full
  grown city dropped about every third garage it had picked.
- **Door signs** (`SettlementPlanBaker`): the town hall, the pharmacy and the garage get a `sign` marker at their
  front door (`fn=town_hall` / `fn=pharmacy` / `fn=garage`); the clock tower gets none — its dials are its sign. The
  client hangs the icon `place_sign_<fn>`, and the place banner names a building by `ui.role_short.<function>`.
- **Who lives here:** the baker adds no extra resident marker for any of the four — the keeper is the building's one
  resident, and the clock tower has none. The garage's facade corners get crates and barrels like the other goods
  buildings.

## 2. The people: city posts

`CityPosts` (`src/BlocksBeyondTheStars.Shared/Definitions/CityPosts.cs`) is the table of the keepers (the police
officer joined in generation 57, §10; the waiter and the cyborg trader have their own sections, §11 and §12; the last three
rows joined in generation 63, §13–§15):

| Marker (= job) | Role | Market theme | Building function | Held | Nameplate |
|---|---|---|---|---|---|
| `mayor` | settler | — | `town_hall` | `npc_book` | `npc.role.mayor` |
| `pharmacist` | vendor | `medics` (the doctor's goods) | `pharmacy` | `npc_medkit` | `npc.role.pharmacist` |
| `mechanic` | settler | — | `garage` | `npc_hammer` | `npc.role.mechanic` |
| `police_officer` | vendor | `police` (police gear) | `police` | one of `guardian_sword`/`_spear`/`_laser` | `npc.role.police_officer` |
| `waiter` | vendor | `restaurant` | `restaurant` | — | `npc.role.waiter` |
| `cyborg_trader` | vendor | `implant_shop` | `implant_shop` | — | `npc.role.cyborg_trader` |
| `teacher` | settler | — | `school` | `npc_book` | `npc.role.teacher` |
| `scrap_dealer` | vendor | `scrap` | `scrapyard` | `npc_hammer` | `npc.role.scrap_dealer` |
| `firefighter` | vendor | `fire` | `fire_station` | — | `npc.role.firefighter` |

plus `CityPosts.Clock` = `"clock"` and `CityPosts.MayorNameKey` = `"npc.role.mayor"`.

The three are **not** professions: `NpcProfessions` needs a post block, an item and a recipe per entry and also
applies to bases and stations. A city post exists only where a settlement module carries its marker.

`SpawnCityPostResidents` (`GameServerCityPosts.cs`) runs inside `SpawnSettlementResidents`, after the profession
residents and before the children:

- one resident per marker, each from a generator of its own (`seed ^ StableHash("citypost:<settlement>:<index>")`) —
  never the shared world generator, so no other resident's name, look, bed or post moves, and the same three people
  come back after every restart (residents are derived at every boot; nothing is stored);
- standing at the post by day on the tight work leash, a free evening seat;
- **living in the building:** `ReserveCityPostBeds` sets the bed nearest each post marker (within
  `CityPostBedReach`, 12 blocks) aside before the resident count is taken and before anybody else picks a bed — so
  nobody else moves into the mayor's flat, and a place with few beds (an Earth metropolis below its cap) never leaves
  a keeper without one. A settlement without the markers reserves nothing. In a world from generation 63 on a keeper never
  takes a child's bed, and a bed on the keeper's own lot (`SettlementStructure.Lots`) goes before a nearer one next door;
- **on top of** `ResidentCap(tier)`, like the profession residents: a city at its cap still has its mayor;
- none in a ruin (a ruined settlement spawns nobody).

They keep their post like the professions: no errand rounds, no night watch (but the police officer walks along on most
nights, [POLICE.md](POLICE.md) §3), no pet, no rail trip, no base visit, no
wish. The mayor and the mechanic answer a talk with the ordinary residents' lines. The pharmacist is a vendor: the
trade screen shows the `medics` counter (sells the doctor's goods, buys medical goods), but the pharmacist does not
take the vendors' favour dialogues (`PickDialog` treats a trading city post like a profession).

In the place list (`GameServerPlaces.cs`) a city post marker names its building function (`PlaceTradeOf`), and the
`clock` marker becomes a place point (§4).

## 3. The mayor opens the feedback form

Client only. `MayorTalk` (`Client.Core/MayorTalk.cs`): a person is the mayor when `NetNpc.NameKey` is
`CityPosts.MayorNameKey`; `OpensFeedback(nameKey, formCanOpen)` is true only for the mayor while the form can open.

- **E** at the mayor calls `PlayerController.OpenMayorFeedback()` first; no talk intent is sent. When the form cannot
  open (a menu, chat typing, the respawn question, a cut-scene — `FeedbackUi.CanLaunchInWorld`, the very gate the
  feedback key uses), the ordinary talk goes out as before.
- `FeedbackUi.OpenForMayor()` opens the ordinary F1 form and writes the mayor's line `ui.mayor.feedback_intro` into
  its status row. Everything after that is the form of [PLAYER_FEEDBACK.md](PLAYER_FEEDBACK.md) — same fields, same
  inbox.
- The prompt reads `ui.mayor.interact` ("Tell the mayor what you think") in the talk prompt's form.

## 4. The clock tower runs

- **Server.** `PlacePointOf("clock")` = `PlacePointKinds.Clock` (10); the point carries the marker's exact cell.
  `PutClocksFirst` puts a place's clock points in front of its other points before the list is trimmed to
  `PlacePointCap` (64), so the cap cuts lanterns, never a clock. A place without a clock is byte for byte the list of
  before (pinned). An older client ignores the unknown kind.
- **Rule.** `CityClock` (`Client.Core/Places/CityClock.cs`): four faces (±X, ±Z), each with the viewer's right, so a
  hand turns clockwise as seen from the street on every face; the dial centre is the marker cell's centre plus the
  normal × 2.5. `HourAngle` makes two turns per planet day (twelve at midnight and noon), `MinuteAngle` one turn per
  planet hour (24 hours a day).
- **Time.** The hands follow the HUD's clock (`GameBootstrap.LocalTimeOfDay`: the server's day fraction shifted by the
  player's longitude), so tower and HUD always agree.
- **The season ring.** A ring round the dial takes the colour of the HUD's season label (`SeasonLook.DisplaySeason`);
  a marker on it shows the progress through the server's own season on a world whose year turns.
- **View.** `PlaceClockView` looks every 0.7 s for clock points within 96 blocks (at most six towers), builds the four
  dials of a new tower from primitives on the LitColor shader (no collider, no shadow) and destroys those out of
  reach. The hands turn every 0.25 s; nothing is allocated per frame. Face and ring glow softly, so the dial reads at
  night without a light. The same on every graphics tier and in the browser.

There is no chime and no new sound.

## 5. The tuning garage

A player on foot beside a `tuning_console` has a ship module fitted to their parked ship — **without the module's
blueprint and without a workshop module**, for **credits**: one and a half times the value of the module's build cost
(#4233; until v2026.12.3 the garage took one and a half times the materials). Nine modules can be fitted at a garage,
and each console offers four of them.

### The shared rules (`Shared/Definitions/TuningGarage.cs`)

Pure functions, so the server, the client screen and the tests agree without a stored value.

| Member | Meaning |
|---|---|
| `ConsoleBlock` = `"tuning_console"` | the console's block (and item) key |
| `OffersPerConsole` = 4 | modules one console offers |
| `PriceFactor` = 1.5 | the price as a factor on the value of the build cost |
| `ShipRange` = 256 | how far (horizontal blocks, the short way round the seams) the parked ship may stand |
| `Offers(modules, x, y, z)` | the four module keys the console on that canonical cell offers |
| `CreditPrice(module, values)` | the value of the build cost (`MarketValues`) × 1.5, as a readable price, at least 1; 0 for a build cost without a value (not on sale) |
| `InReach(...)` | the player stands at the console: the trade machines' box (3 cells sideways, 2 up or down) |
| `ShipInRange(...)` | the ship's footprint centre is within `ShipRange` of the console |

- **The nine modules** carry `"tuning": true` in `data/ship_modules.json` (`ShipModuleDefinition.Tuning`):
  `afterburner`, `hull_plating`, `ion_pulse`, `maneuvering_thrusters`, `point_defense`, `radar_array`,
  `scatter_cannon`, `shield_generator`, `tractor_beam`. None is mandatory and none is in an upgrade chain, so fitting
  one never skips a tier.
- **The pick.** The tuning modules are sorted by key, then a partial Fisher–Yates shuffle over
  `StableHashing.Index("tuning_garage_offer|x|y|z|i", …)` takes four. The console's cell alone decides (no world seed):
  the same console always offers the same four, and over many consoles every module is offered about equally often.
  The lane string is bit-frozen once shipped.
- **Why 256.** A city's box is 128 wide with the spaceport in one corner, and a metropolis district can lie further
  from its landing fields.

### The server (`GameServerTuningGarage.cs`)

`HandleBuildModule` asks `TryFitAtTuningGarage(session, module)` right after the unknown-module check. The garage path
runs only when the player is **not aboard** and a console stands within the machine box around the player (the nearest
of several). Aboard — or on foot with no console in reach — the workshop path runs exactly as before, with the same
refusals in the same order.

The garage's checks, in order:

1. the module is one of that console's offers → else `srv.garage.not_offered`;
2. the player's active ship is parked on this world (`LandedShips[playerId]`, `Placed`) with its footprint centre
   within `ShipRange` → else `srv.garage.ship_away`. A ship in flight, in the hangar or on another body is away; a keel
   under construction never counts;
3. already fitted → `srv.module.already`; a fitted higher tier → `srv.module.superseded` (the workshop's check,
   `FittedModuleRefusal`);
4. a module whose build cost has no value → `srv.garage.not_offered` (not on sale);
5. the price from the wallet (`TrySpendCredits`) → else `srv.garage.no_credits`, and nothing is taken. Free in
   creative and with instant build.

**Who pays:** the player's wallet; the backpack and the hold are not touched. On success the module is fitted by the
workshop path's own tail (`FitShipModule`: salvage of a superseded tier into the parked ship's pool
(`MaterialPool.WithParkedHold`), hold size, combat stats, the status messages, the `ModuleBuilt` event); the line is
`srv.garage.fitted`. The fit is saved with the fleet like any built module.

`BuildShipModuleIntent` is not in the paused-dispatch whitelist: while a singleplayer world is held the intent is
dropped, as before (nothing holds the world while the garage's screen is open).

A request the server cannot match to a console — the console was mined meanwhile, or the player stepped out of its
box — falls through to the workshop path and gets that path's refusal. Of several consoles in reach the nearest one
decides, whichever the player aimed at; a city's garage holds one.

### The console and the screen

- **The block.** `tuning_console` is modelled on the vending machine (category `machine`, a picture front, `facing:
  toward`) but has **no `tradeTheme`** — it is not a trade machine — and it **drops nothing**. Nothing crafts or sells
  it either, so a garage stays where a city built it: a console carried home would be a garage without a city, and
  every new cell would roll four new offers. (The server serves any console that stands in the world — one placed in
  creative mode or by an admin works too.)
- **Aim.** `TuningConsoleAim` sets `InteractKind.TuningConsole` (appended to the enum, in the aimed tier) when the
  aimed block is the console and the player stands within the server's box. Prompt: `ui.hud.use` +
  `ui.garage.interact`.
- **Screen.** `TuningGarageUI` (opened by `GameMenu.OpenTuningGarage`) is a UiKit modal on its own canvas, like the
  trade screen: one row per offer with picture, name, description, the price in credits (`TuningGarageScreen`, the
  shared `CreditPrice`; with `ui.market.no_credits` under it while the wallet does not cover it) and the **Fit**
  button, which sends `BuildShipModuleIntent`. It closes with Esc, Tab, pad B or Close, and when the player walks out
  of the console's reach.
- **What the client knows.** Every inventory update carries the wallet, so the client knows exactly whether a price is
  covered: the Fit button needs an unfitted module, a ship not known to be away and the credits
  (`TuningGarageScreen.CanFit`). When no own ship stands within range the screen shows `ui.garage.ship_away` and turns
  the buttons off. (Until v2026.12.3 the row listed a "have/need" line per price item, and a short count on foot was
  only a hint, since the client does not see the parked hold.)

## 6. The Blocks Restaurant

A landmark like Blocks King ([LANDMARKS.md](LANDMARKS.md)): `data/landmarks/blocks_restaurant.json`, written by
`tools/landmarks/blocks_restaurant.py` (`uv run --no-project python tools/gen_landmarks.py blocks_restaurant`).

| Header field | Value |
|---|---|
| `minTerrainGeneration` | 52 |
| `weight` | 1 (the same as `blocks_king`) |
| `ruin` / `protection` | `never` / `protected` |
| `requires` | `atmosphere`, `inhabited` |

- **Shape.** 73 × 73 × 45: a bag that is narrower at the foot than at the rim, in teal and white stripes four blocks
  wide, with about sixty hollow golden fries of eighteen heights standing out of the top. On the front a fry mascot in
  relief and a navy panel with **BLOCKS RESTAURANT** in glowing letters. No red, no arches, no letter "M".
- **Inside.** A closed order room with a counter, a fryer wall, bench tables and two guests; the vendor marker is
  `theme=fries;inside=1`. Three `order_kiosk` blocks stand in the room's back wall. Wooden floors above are reached by
  a spiral stair.
- **Older worlds stay as they were.** `GameServer.RemoveYoungerLandmarks` (`GameServerLandmarkGate.cs`) drops every
  candidate younger than the world's generation **before** the weighted pick, so a world of generation 51 or older
  picks the same landmark for every body as it did.

### Fries, kiosks and the two menus

- **`fries`** (`data/items.json`): a consumable lighter than a burger — health 10, hunger 45.
- **`order_kiosk`**: modelled on the vending machine, with `tradeTheme: fries` — a trade machine
  (`GameServerTradeMachines.cs`, [CITY_SERVICES.md](CITY_SERVICES.md) §6.1) that sells exactly the keeper's counter
  and buys nothing.
- **The menus** are the counters `fries` and `burgers` of `data/market.json` (lots, shelf prices in credits — see
  [ECONOMY.md](ECONOMY.md)). The fries counter sells one portion of fries and a bag of four (cheaper per portion), a
  burger, berry juice and fruit juice, all `exclusive`, so the travelling merchant's daily mix never carries them; it
  buys nothing. Blocks King's counter `burgers` adds iced tea and berry juice (`exclusive`) to its burgers and
  milkshake and buys creature meat; the two drinks work in every world that has a Blocks King.
- Until v2026.12.3 the menus were barter recipes in `data/recipes.json` (`market_fries_*`, `market_burger_iced_tea`,
  `market_burger_berry_juice`), priced in copper and iron ore.

### The banter

`KeeperBanter` (`GameServerKeeperBanter.cs`): `SideOf(theme)` gives `fries` or `burgers`, `KeyFor(side, turn)` gives
`npc.banter.<side>.<1..5>`. A **banter keeper** is a `vendor` with a `LandmarkKey` whose theme has a side — the
keepers of the two restaurants. A burger vendor without a landmark and a keeper of any other theme talk as before.

The line **stands in the place of the plain greeting line only** — the cached, stage or AI line a vendor says over the
head (`EmitGreeting` → `TrySayKeeperBanter`). Everything round it stays as for every NPC, also for a Blocks King
keeper of an existing world: the greeting cooldown, a story thread or a treasure hint (they come first), and the
vendor's own talk with its dialogues and the favour chain.

- **The trade window:** the keeper greets with its next line, paced by the ordinary greeting cooldown; the AI is never
  asked for a keeper's greeting.
- **Talk:** when the Talk opens a dialogue, the line is the bubble beside the panel (`SayKeeperBanterBesideTalk`, like
  the welcome-back bubble); when it opens none, the greeting above says it — a Talk is never silent and never carries
  two lines.
- The line goes out as an `NpcGreeting` with the `HeadShake` gesture.
- The lines are five fixed, written texts a side, about the rival's food only; every line names the rival, and one a
  side names the "Emsi Diner". The brand names "Blocks King", "Blocks Restaurant" and "Emsi Diner" are never
  translated. The turn counter lives per keeper in memory and is not saved.

## 7. Earth's metropolises

The nine metropolises of Earth ([MAP_PLANETS.md](MAP_PLANETS.md) §8) of a world of generation 52 may hold the same
four buildings. An older world's metropolises compose exactly as before, and the G.D.S. city is untouched.

- **The kit by generation.** `GameServer.EarthCityKitFor(terrainGeneration)`: 52 or later → `city_earth_2`, older →
  `city_earth_1`. The save's generation decides, so a city of an older world that is stamped only now (Sol revealed
  late) is the city it would have been; a stamped city replays the kit in its record.
- **`city_earth_2`** (`tools/gen_earth_city_modules.py`): the first kit's fourteen entries unchanged plus three
  districts of 32 × 32 as random draws — `min` 0, `max` 1, weight 2, on a draw lane of its own.

| District | Role | What stands there | Keeper marker |
|---|---|---|---|
| `earth_civic_square_1` | `city_garden` | the town hall at the back of a square with benches and trees, the clock tower on its east side | `mayor` (+ `clock`) |
| `earth_pharmacy_1` | `city_housing` | the pharmacy at the street, two town houses behind it | `pharmacist` |
| `earth_garage_1` | `city_tower` | the tuning garage on its apron, a fenced parts yard behind it | `mechanic` |

- **The buildings are the city modules' own.** The script imports the builders of
  `tools/gen_city_buildings_modules.py` and pastes them whole and unturned — no shape is drawn twice. The `entrance`
  marker (read only by the settlement planner) is left out, and the front door gets the `sign` marker the rolled
  city's baker would write (`fn=<function>;side=0` — a metropolis turns no district).
- **Why these roles.** A city's three `city_hall` districts are taken by the required notice house, inn and workshop,
  so each district goes to a role with room that suits it. Berlin has neither garden nor housing districts and never
  holds the civic square or the pharmacy; Tokyo rarely the pharmacy.
- **Shares** (200 world seeds × nine cities): civic square 67 %, pharmacy 61 %, garage 66 % of the cities.
- **On the server nothing is special.** A metropolis is a settlement of tier `metropolis`: the same `ToNetPlace`
  (clock points first, door signs), the same `SpawnSettlementResidents` (the three keepers, their beds set aside).
- **The garage's reach.** The garage district lands on a tower district next to the plaza. Over 200 seeds the
  farthest possible console lies 79–181 blocks from the city's landing field (Sydney is the farthest) — inside
  `TuningGarage.ShipRange` (256).

## 8. Assets and texts

| Asset | File | Made with |
|---|---|---|
| the tuning console's front | `client/Assets/Resources/textures/tuning_console.bytes` | `tools/ai-assets/gen_textures.py` |
| the order kiosk's front | `client/Assets/Resources/textures/order_kiosk.bytes` | `tools/ai-assets/gen_textures.py` |
| the fries' icon | `client/Assets/Resources/icons/item_fries.png` | `tools/ai-assets/gen_item_icons.py` |
| three door signs | `client/Assets/Resources/icons/place_sign_{town_hall,pharmacy,garage}.png` | see [NOTICES.md](../../NOTICES.md) |
| the police station's door sign (§10) | `client/Assets/Resources/icons/place_sign_police.png` | see [NOTICES.md](../../NOTICES.md) |
| the restaurant's door sign (§11) | `client/Assets/Resources/icons/place_sign_restaurant.png` | see [NOTICES.md](../../NOTICES.md) |
| the implant shop's door sign (§12) | `client/Assets/Resources/icons/place_sign_implant_shop.png` | see [NOTICES.md](../../NOTICES.md) |
| the three door signs of the town life (§13–§15) | `client/Assets/Resources/icons/place_sign_{school,scrapyard,fire_station}.png` | see [NOTICES.md](../../NOTICES.md) |

The buildings themselves are plain blocks, and the dials are drawn by the client — no texture. No new sound.

Forty new texts in all fourteen languages: the role names (`npc.role.*`), the building labels (`ui.role_short.*`),
the mayor's two lines (`ui.mayor.*`), the garage (`srv.garage.*`, `ui.garage.*`), the two blocks and the fries
(`block.*`, `item.*`), the landmark and its theme (`landmark.blocks_restaurant.*`, `ui.vendor.theme.fries`) and the
ten banter lines (`npc.banter.*`).

## 9. Tests

| Suite | What it pins |
|---|---|
| `EarthCityBuildingsTests` | the three districts by numbers, the kit by generation, **the planned districts of a generation-51 Earth and the G.D.S. city unchanged** (pinned), a generation-52 Earth end to end (keepers in their own beds, clock points, door signs, the garage in ship range, the same after a restart) |
| `CityBuildingsModuleTests` | the eight modules by numbers: doors, markers, beds reachable on foot, the closed head and free dial plates, the green cross, the console and the roof lights |
| `CityBuildingsPlanTests` | kits from 52, the shares, one of each, no garage without a seated spaceport, signs and keepers of a baked city, and the **generation-51 plan fingerprints** |
| `CityPostsTests` | the table, **the cast of older worlds unchanged** (pinned), the three people in a marked settlement, the same after a restart, a real generation-52 world end to end |
| `CityClockPlaceTests` | places without a clock byte for byte as before, the clock point first and past the cap |
| `TuningGarageRulesTests`, `TuningGarageServerTests` | the offers, the price, the ranges; every refusal and the fit through the real dispatch |
| `BlocksRestaurantLandmarkTests`, `FriesMenuTests`, `KeeperBanterTests` | the template, the generation gate over 2000 bodies, both menus, kiosk = keeper list, the banter's order and cooldown |
| `MayorTalkTests`, `CityClockTests`, `TuningGarageClientTests`, `InteractResolverTests` (client) | the mayor rule, the hands on all four faces, the aim rule and the screen rules |

## 10. The police station (generation 57, #4480)

A fifth city building, keeper included. Marcel's decisions: the officers are **settlers who still believe in the SPS**
and want to found it again — not SPS members — so they wear the old Guardian armour with **blue** lights and carry one
Guardian weapon; the station stands in some of the cities, never in a village; new worlds only.

- **The gate.** Terrain generation **57** (`WorldDescription.PoliceStationGeneration`, see
  [WORLD_GENERATION.md](WORLD_GENERATION.md) §74). No new block (the bars are `iron_block` posts), so the **save
  version is unchanged**; no new message or field, so the **protocol is unchanged**.
- **The fifth city kits** `city_grown_5` / `city_grid_5` (`minTerrainGeneration` 57) are the fourth kits as
  `tools/gen_city_buildings_modules.py` writes them plus `city_police_1` and `city_police_1_alien` (`min` 0, `max` 1,
  weight **2**); the fourth kits carry `maxTerrainGeneration` 56 (the older script keeps that cap when it is rerun).
  Weight 2 puts the station into about half of the cities (§1: weight 1 gave about 44 %, 3 gave six in ten among the
  other buildings) — measured over 160 seeds per kit: **48 % (`city_grown_5`), 51 % (`city_grid_5`)**. Towns,
  villages and hamlets never draw it.
- **The function** `StructureRoles.Police` = `"police"` is a city building (`StructureRoles.CityBuildings`): at most one
  per city, ring 1 like the pharmacy, a door sign `fn=police` (icon `place_sign_police`, banner text
  `ui.role_short.police`), and no extra resident marker — the officer is the building's one resident.

| Function | Module | Size W × H × L | Ring | Keeper marker | Weight |
|---|---|---|---|---|---|
| `police` | `city_police_1[_alien]` | 13 × 9 × 11 | 1 | `police_officer` | 2 |

### The module

Family `settlement_city_police`, tier `city`. `tools/gen_city_police_modules.py` writes the two modules, the fifth
kits, the Earth district and the kit `city_earth_3` (upsert by key, idempotent) and caps the fourth city kits; run it
with `uv run --no-project python tools/gen_city_police_modules.py` **after** the two city-building scripts. Never edit
its output by hand.

A flat-roofed station behind a paved front strip: a two-wide front door at x 5..6 with **two `light_blue` lamps right
above it**, display windows to both sides, and a raised front (rows 6..8) with a light bar of blue and white lamps in
turn across row 7; a toothed parapet runs round the rest of the roof. Inside, the front office: a two-plank counter (x 7..8, a table of
`wood_planks_light`) with the **`police_officer` marker behind it at (8, 1, 5)**, gear shelves along the left wall
(metal cabinets with crates and plates). A partition at z 6 closes the back: on the left the **holding cell behind
`iron_block` posts** (x 1..3, a plank-slab bench along its back wall, no bed, no seat) with its own door at x 4, on the
right the officer's back room through a door at x 9 — the bed, a table, a crate and a plant; a wall at x 6 parts the
two. The counter stops short of the back-room door so both door lanes stay free (`RoomFurnisher.BlockedDoorLanes`).
Only plain blocks, lamps and the bed; the alien variant has the same shape with the city's crystal at the corners and
in the parapet.

### The officer

`CityPosts` gains a fourth post: marker (= job) `police_officer`, role `vendor`, market theme `police`, building
function `police`, nameplate `npc.role.police_officer`, look `sps_police` (`CityPosts.PoliceOfficerLook`) and a held
choice `CityPosts.PoliceWeapons` = `guardian_sword`, `guardian_spear`, `guardian_laser`. `ApplyCityPost` takes the look
and picks the weapon from one more draw of the post's own generator (taken only for a post with choices, after
`MakeNpc`, so the mayor, the pharmacist and the mechanic — and every other resident — are exactly who they were).

- **The look.** The client (`EscortGuardLook`, `Client.Core`) dresses the `sps_police` look like the sleeper's escort
  guards: the Guardian armour with **blue** lights; the held Guardian weapon is drawn with its glow turned blue
  (`EscortGuardLook.WeaponItemFor` / `BlueParts`; since #4502 the items glow blue in the data, so `BlueParts` only turns
  a part that is still red). The look key differs from the sleeper's on purpose — the sleeper
  cleanup removes every NPC of the sleeper look.
- **The talk.** A talk answers with one of five lines about the SPS (`npc.police_officer.line.1..5`), in turn, with a
  nod — the keeper-banter path (`GameServerKeeperBanter.cs`). Like the pharmacist the officer trades but never takes
  the vendors' favour dialogues.
- **The counter** `police` (`data/market.json`): binoculars (stock 2), thermal binoculars (every second day, stock 1),
  shock gloves (stock 2), **shock cuffs** (stock 3, `exclusive`; a hand-set value of 60 Cr, the item has no recipe),
  a gauss pistol (stock 2) and a laser pistol (every second day, stock 1). It buys `@weapons` and `@armour`.
- **What the police do.** The shock cuffs that arrest a robber (#4481) and the "Wanted:" jobs on the board of a
  settlement with an officer (#4482) are mapped in [POLICE.md](POLICE.md), and so are the officer's nights on the round and
  the repaired Guardian that stands beside the counter in about one station of three (#4741, §3 there).

### Earth's metropolises

`city_earth_3` (from generation 57; `city_earth_2` stays for 52..56) is `city_earth_2` plus the district
`earth_police_1` (role `city_housing`, `min` 0, `max` 1, weight 2): the station at the street with its sign, two town
houses behind it, benches, a planter, lamps and trees. The district draws read a lane keyed by the kit, so a
generation-57 Earth draws all its districts afresh. Measured over 200 world seeds × nine cities: **59 %** of the cities.
The district carries `minTerrainGeneration` 57, and `CityGenerator`'s free district draw (`PickModule` of a procedural
city without a kit) skips a module of a later generation — so an older world's procedural city, whose unfiltered
module pool would otherwise hold the new metropolis district, draws exactly what it drew before
(`RoomFurnisherGoldenTests.Generation53PlannedSettlementsAndCities_StandAsBefore`).

| District | Role | What stands there | Keeper marker |
|---|---|---|---|
| `earth_police_1` | `city_housing` | the police station at the street, two town houses behind it | `police_officer` |

### Assets, texts, tests

- **Door sign** `client/Assets/Resources/icons/place_sign_police.png` (a blue shield with a golden star and a blue
  beacon on a wooden board; see [NOTICES.md](../../NOTICES.md)). No new texture, no new sound.
- **Texts** (English and German): `npc.role.police_officer`, `ui.role_short.police`, `ui.vendor.theme.police`,
  `npc.police_officer.line.1..5`; the activity reuses `npc.activity.trading`.
- **Tests:** `PoliceStationTests` (the modules by numbers, door lanes, the blue lights and the bars, the officer and the
  bed reachable on foot, the fifth kits and the share, no village, the post and the counter, the texts, the officer in
  the world — talk, trade, never a sleeper), `CityBuildingsPlanTests` (the fifth kits beside the fourth),
  `EarthCityBuildingsTests` (the kit by generation, a generation-57 Earth with its officers), `CityPostsTests` (the
  officer in a marked settlement; the older casts unchanged), `EscortGuardLookTests` (client).

## 11. The restaurant (generation 60, #4592, #4593)

A sixth city building with its keeper: a **restaurant** with a small terrace and a **waiter** in a white shirt, a dark
waistcoat and a bow tie. It serves the dishes and drinks of #4589 and #4590. It stands in about every second city of a new
world, never in a town, a village or a hamlet.

- **The gate.** Terrain generation **60** (`WorldDescription.RestaurantGeneration`, see
  [WORLD_GENERATION.md](WORLD_GENERATION.md) §77). The building uses no new block; no new message or field, so the
  **protocol is unchanged**.
- **The sixth city kits** `city_grown_6` / `city_grid_6` (`minTerrainGeneration` 60) are the fifth kits as
  `tools/gen_city_police_modules.py` writes them plus `city_restaurant_1` and `city_restaurant_1_alien` (`min` 0,
  `max` 1, weight **2**); the fifth kits carry `maxTerrainGeneration` 59 and since §12 the sixth ones 60 (the older
  scripts keep these caps when they are rerun). Measured over 160 seeds per kit: **47 % (`city_grown_6`), 50 % (`city_grid_6`)**. One more draw
  leaves a little less room for the others: the police station stands in 43 % and 45 % of the sixth kits' cities (48 % and
  51 % in the fifth), the first four buildings stay between 55 % and 68 %.
- **The function** `StructureRoles.Restaurant` = `"restaurant"` is a city building (`StructureRoles.CityBuildings`): at
  most one per city, ring 1 like the pharmacy, a door sign `fn=restaurant` (icon `place_sign_restaurant`, banner text
  `ui.role_short.restaurant`), and no extra resident marker — the waiter is the building's one resident. It has nothing
  to do with the landmark *Blocks Restaurant* (§6), which stands in open country.

| Function | Module | Size W × H × L | Ring | Keeper marker | Weight |
|---|---|---|---|---|---|
| `restaurant` | `city_restaurant_1[_alien]` | 15 × 9 × 13 | 1 | `waiter` | 2 |

### The module

Family `settlement_city_restaurant`, tier `city`. `tools/gen_city_restaurant_modules.py` writes the two modules, the sixth
kits, the Earth district and the kit `city_earth_4` (upsert by key, idempotent) and caps the fifth city kits; run it with
`uv run --no-project python tools/gen_city_restaurant_modules.py` **after** the police script. Never edit its output by hand.

A one-storey house behind a paved **terrace** two blocks deep: a table with two chairs and a lantern post on either side of
the path, plants at the ends, and a striped **awning** over it. The front has wide display windows either side of a two-wide
door at x 6..7, and its raised part (rows 6..8) shows a lit **white plate between a fork and a knife**. That sets it apart
from the pharmacy's green cross and the station's blue lights.

Inside, the **dining room** (z 3..7) has five tables with a lamp or a plant and nine chairs — real seats
(`GameServerSeats`). Behind it a counter of mahogany planks (z 8, x 1..6) with the **`waiter` marker at (4, 1, 9)** and
the way round it at x 7; along the back wall the **open kitchen**: a fridge, a sink, a dark hob under a hood, herbs and
crates. The kitchen is **scenery only** — no `stove`, no campfire, nothing a player could cook at. On the right a partition
parts off the waiter's **back room** with the bed, a table and a crate. Only plain blocks, lamps, tables, chairs and the bed;
the alien variant has the same shape with the city's crystal at the corners and in the parapet.

### The waiter

`CityPosts` gains a fifth post: marker (= job) `waiter`, role `vendor`, market theme `restaurant`, building function
`restaurant`, nameplate `npc.role.waiter`, look `waiter` (`CityPosts.WaiterLook`), nothing in the hands. Like the
pharmacist the waiter lives in the building, stands behind the counter by day and comes on top of the resident cap.

- **The look.** The client (`WaiterLook`, `Client.Core`; `PlayerAvatar.Waiter.cs`) builds the ordinary person — own skin,
  hair, beard, size and face — in the waiter's colours (white sleeves, dark waistcoat, dark trousers) and puts nine plain
  boxes on the chest: the shirt front, the bow tie, three buttons and a pocket cloth. No texture, nothing per frame. An older
  client shows the plain person.
- **The talk.** One of five lines about the food (`npc.waiter.line.1..5`), in turn, with a nod — the keeper-banter path
  (`GameServerKeeperBanter.cs`), like the police officer.
- **The counter** `restaurant` (`data/market.json`): steak plate, roast plate, steak, roast beef, roast poultry, ham;
  without meat (#4680) vegetable plate, veggie burger, noodles with tomato sauce, mushroom skewers, algae soup, pancakes;
  children's punch, star lemonade, comet cola and nebula smoothie. All `exclusive` (the travelling merchant never carries
  one of these lots), and it buys nothing. The innkeeper's counter `tavern` is described in
  [ECONOMY.md](ECONOMY.md).

### Earth's metropolises

`city_earth_4` (generation 60; `city_earth_3` stays for 57..59) is `city_earth_3` plus the district
`earth_restaurant_1` (role `city_housing`, `min` 0, `max` 1, weight 2). The district draws read a lane keyed by the kit, so
a generation-60 Earth draws all its districts afresh. Measured over 200 world seeds × nine cities: **53 %** of the
cities. The district carries `minTerrainGeneration` 60, so an older world's procedural city never draws it (§10).

| District | Role | What stands there | Keeper marker |
|---|---|---|---|
| `earth_restaurant_1` | `city_housing` | the restaurant at the street, two town houses behind it | `waiter` |

### Assets, texts, tests

- **Door sign** `client/Assets/Resources/icons/place_sign_restaurant.png`. No new texture, no new sound.
- **Texts** (English and German): `npc.role.waiter`, `ui.role_short.restaurant`, `ui.vendor.theme.restaurant`,
  `npc.waiter.line.1..5`; the activity reuses `npc.activity.trading`.
- **Tests:** `RestaurantTests` (the modules by numbers, door lanes, every seat, the counter and the bed reachable on foot, no
  block that works, the sixth kits and the share, no other tier, the post, the counter, the texts, the waiter in a real
  generation-60 city), `RestaurantGenerationPinTests` (generation-59 city plans, cast and Earth bit for bit as before),
  `CityBuildingsPlanTests`, `EarthCityBuildingsTests`, `CityPostsTests`, `WaiterLookTests` (client).

## 12. The implant shop (generation 61, #4619)

A seventh city building with its keeper: a small **implant shop** with a **cyborg trader** who sells the tier I cyber parts.
Inside it a player can change body parts, as at a heal tank. It stands in about every second city of a new world, never in a
town, a village or a hamlet.

- **The gate.** Terrain generation **61** (`WorldDescription.ImplantShopGeneration`, see
  [WORLD_GENERATION.md](WORLD_GENERATION.md) §78). No new block, no new message or field: save version and protocol stay.
- **The seventh city kits** `city_grown_7` / `city_grid_7` (`minTerrainGeneration` 61) are the sixth kits as
  `tools/gen_city_restaurant_modules.py` writes them plus `city_implant_shop_1` and `city_implant_shop_1_alien` (`min` 0,
  `max` 1, weight **2**); the sixth kits carry `maxTerrainGeneration` 60. Measured over 160 seeds per kit:
  **48 % (`city_grown_7`), 50 % (`city_grid_7`)**. The restaurant stands in 41 % and 43 % of the seventh kits' cities (47 %
  and 50 % in the sixth), the police station in 51 %, the first four buildings between 55 % and 59 %.
- **The function** `StructureRoles.ImplantShop` = `"implant_shop"` is a city building: at most one per city, ring 1, a door
  sign `fn=implant_shop` (icon `place_sign_implant_shop`, banner text `ui.role_short.implant_shop`). The trader is the
  building's one resident.

| Function | Module | Size W × H × L | Ring | Keeper marker | Weight |
|---|---|---|---|---|---|
| `implant_shop` | `city_implant_shop_1[_alien]` | 11 × 11 × 10 | 1 | `cyborg_trader` | 2 |

### The module

Family `settlement_city_implant_shop`, tier `city`. `tools/gen_city_implant_shop_modules.py` writes the two modules, the
seventh kits, the Earth district and the kit `city_earth_5` (upsert by key, idempotent) and caps the sixth city kits; run it
with `uv run --no-project python tools/gen_city_implant_shop_modules.py` **after** the restaurant script. Never edit its
output by hand.

One storey with display windows either side of a two-wide door. The raised front shows a big **robot eye**: a metal ring, a
glowing cyan iris, a white pupil. Behind the door lies the **shop** (z 2..5): a counter of light planks on the left with the
**`cyborg_trader` marker at (2, 1, 5)** behind it, glass cases on metal feet and a cushioned **armchair** (a real seat) under
a floor lamp on the right. A partition (z 6) parts off the trader's **back room** with the bed. Only plain blocks, lamps, a
seat and the bed; nothing in it works as a station.

### The trader

`CityPosts` gains a sixth post: marker (= job) `cyborg_trader`, role `vendor`, market theme and building function
`implant_shop`, nameplate `npc.role.cyborg_trader`, look `cyborg` (`CityPosts.CyborgLook`), nothing in the hands.

- **The look.** The client builds the ordinary person — own clothes, skin, hair, beard, size and face — and hangs the parts
  of `CyborgLook` (`Client.Core`; `PlayerAvatar.Cyborg.cs`) on the pivots of the limbs and the head, so they follow every
  pose: always one to three technical joints (elbows, knees), sometimes a metal forearm with its hand, a robot eye, or an
  antenna, a plate or a small lamp on the head. The person's face seed picks the parts, one of three metals and one of four
  light colours, so every trader is a different one and stays the same on every visit. One eye and the mouth always stay the
  person's own, no wounds, no red. Plain boxes: no texture, no light source, nothing per frame, the same on every graphics
  tier. An older client shows the plain person.
- **The talk.** One of five lines (`npc.cyborg_trader.line.1..5`), in turn, with a nod (`GameServerKeeperBanter.cs`).
- **The counter** `implant_shop` (`data/market.json`): Night Eyes, Eagle Eyes, Reflex Booster, Synthetic Muscles and Cyber
  Legs, all tier I, one of each in stock, each every third day (`rotation` 3) — two, one and two of them on the three days.
  No own `price`, so the ordinary value and rates count; `exclusive`, so the travelling merchant never carries one; it buys nothing.
  Why a researched part is for sale at all: [ECONOMY.md](ECONOMY.md), principle 2.
- **Changing parts.** `BodyUpgradeSystem.ChangeHere` is also true within 8 blocks (`ImplantShopReach`) of the trader's post
  — the whole shop room, armchair included. It measures to the post and not to the person, so it also works while the trader
  is asleep. The client learns it from the station-affordance word `body` as at a heal tank
  ([BIONICS_AND_CYBERWARE.md](BIONICS_AND_CYBERWARE.md) §4).

### Earth's metropolises

`city_earth_5` (from generation 61) is `city_earth_4` plus the district `earth_implant_shop_1` (role `city_housing`, `min` 0,
`max` 1, weight 2). The district draws read a lane keyed by the kit, so a generation-61 Earth draws all its districts afresh.
Measured over 200 world seeds × nine cities: **51 %** of the cities.

| District | Role | What stands there | Keeper marker |
|---|---|---|---|
| `earth_implant_shop_1` | `city_housing` | the implant shop at the street, two town houses behind it | `cyborg_trader` |

### Assets, texts, tests

- **Door sign** `client/Assets/Resources/icons/place_sign_implant_shop.png` (a waving robot hand and a robot eye on a wooden
  board). No new texture, no new sound.
- **Texts** (English and German): `npc.role.cyborg_trader`, `ui.role_short.implant_shop`, `ui.vendor.theme.implant_shop`,
  `npc.cyborg_trader.line.1..5`; the activity reuses `npc.activity.trading`.
- **Tests:** `ImplantShopTests` (the modules by numbers, door lanes, counter, bed and armchair reachable on foot, the seventh
  kits and the share, the counter's rotation and real prices, the texts, changing a part in the shop and nowhere else, the
  trader in a real generation-61 city), `ImplantShopGenerationPinTests` (generation-60 city plans, cast and Earth bit for bit
  as before), `CityBuildingsPlanTests`, `EarthCityBuildingsTests`, `CityPostsTests`, `CyborgLookTests` (client).

## 13. The school (generation 63, #4682)

A cheerful **school** with a **teacher**, a classroom for eight pupils and a fenced schoolyard. It stands in more than half of the new
cities and in some of the new towns. The same generation brings the scrapyard (§14), the fire station (§15) and the family houses
([LIVELY_PLACES.md](LIVELY_PLACES.md) §6).

- **The gate.** Terrain generation **63** (`WorldDescription.TownLifeGeneration`, see
  [WORLD_GENERATION.md](WORLD_GENERATION.md) §82.3). No new block, no new message or field: save version and protocol stay.
- **The kits.** `city_grown_8` / `city_grid_8` and `town_grown_4` / `town_grid_4` (`minTerrainGeneration` 63) are the seventh city and the
  third town kits plus the entries of the table; those carry `maxTerrainGeneration` 62.
- **Not a draw.** For these three functions the weight of an entry is the **chance in per cent** that a settlement has the building, on
  top of its other buildings (`SettlementPlanner.PickExtras`). So the older buildings keep their shares. An entry marked `required` (or with a
  `min`) always comes, whatever its weight.
- **The tool.** `uv run --no-project python tools/gen_town_life_modules.py` writes all modules of §13–§15, the family houses, the
  kits and Earth's districts (upsert by key, idempotent) and caps the kits before. Run it **after** the implant shop's script. Never edit
  its output by hand.

| Function | Module (each with `_alien`) | Size W × H × L | Ring | Keeper marker | Chance |
|---|---|---|---|---|---|
| `school` | `city_school_1` | 22 × 14 × 11 | 1 | `teacher` | 60 % |
| `school` | `town_school_1` | 19 × 14 × 11 | 1 | `teacher` | 38 % |
| `scrapyard` | `city_scrapyard_1` (house and yard) | 22 × 11 × 12 | 2 | `scrap_dealer` | 35 % |
| `scrapyard` | `city_scrapyard_2` (yard only) | 14 × 9 × 12 | 2 | none | 18 % |
| `fire_station` | `city_fire_station_1` | 17 × 15 × 13 | 1 | `firefighter` | 52 % |

Measured over 400 seeds per kit: a school in **63 %** of the cities and **43 %** of the towns, a fire station in **55 %** and a scrapyard in
**50 %** of the cities. The older city buildings keep their shares within one point. In a grown city three plain houses make room for each of
the new buildings; the numbers are in [WORLD_GENERATION.md](WORLD_GENERATION.md) §82.3.

**The house.** Two storeys in warm yellow with a band of bright colours between them, a gable roof and a brass bell beside the front
door. In the **classroom** the board hangs on the west wall: a dark panel with chalk-white lines. Two rows of four desks face it; a desk is a
table with a chair. A side door leads to the yard, the stairs at the back lead to the teacher's flat with the bed and the
books. The town's school is two columns narrower and its yard one.

**The yard.** A bright fence, grass, a sandpit, a climbing tower with a ladder and a slide, a bench and a tree.

**The markers.**

| Marker | Count | Where |
|---|---|---|
| `teacher` | 1 | in front of the board, (2, 1, 5) |
| `pupil` | 8 | the free cell behind each chair; the only chair beside it is its own. City x 6 and 9, town x 5 and 8, z 2, 4, 6, 8 |
| `schoolyard` | 4 | free cells in the yard |
| `entrance`, `door_slide` | 1, 2 | the front door with the sign, the side door to the yard |

The two kinds `pupil` and `schoolyard` (`SettlementPlanBaker.PupilMarker`, `SchoolyardMarker`) come out of the bake like every other
marker and mean nothing to an older reader.

### The teacher

`CityPosts` row `teacher`: a **settler** with a book in the hand, look `teacher`, who sells nothing. The teacher lives above the
classroom and stands at the board by day; the nameplate says so (`npc.activity.teaching`).

- **The look.** `TownLifeLook` (`Client.Core`; drawn by `PlayerAvatar.TownLife.cs`) keeps the person's own clothes and adds dark glasses
  frames and a teal scarf. The same class holds the looks of the scrap dealer and the firefighter: plain boxes on the pivots of the
  person, no texture, no light, nothing per frame, the same on every graphics tier. An older client shows the plain person.
- **The talk.** One of five lines about the class (`npc.teacher.line.1..5`), in turn, with a nod. The teacher is a resident like the
  mayor, so the ordinary talk of a settler opens beside the line.

### The school day

In a settlement with a school up to **six** children live (`SchoolDaySystem.SchoolChildCap`; two or three elsewhere), in the children's
beds nearest to the school. From about eight to noon they sit in class: one child per `pupil` marker, on the chair in front of it, **rain
or not**. At noon they run out into the yard, whose four spots stay places to play. A child without a free place, or one that lives more
than 56 blocks away, plays as everywhere else. The rules and the numbers: [NPC_ROUTINES.md](NPC_ROUTINES.md) §6b. A settlement without
`pupil` markers — every settlement of an older world — has no school day.

Every third answer of such a child is about school, by the time of day (`npc.child.school.<morning|afternoon|evening>.<1..2>`); the
morning ones are said in class only.

### The school in Earth's metropolises

`city_earth_6` (from generation 63) is `city_earth_5` with children's beds beside the notice house and the inn, plus three random
districts:

| District | Role | Weight | Share of the cities | What stands there |
|---|---|---|---|---|
| `earth_notice_house_2` | `city_hall` | required | all | the notice house on its square, two family houses (4 children's beds) |
| `earth_inn_2` | `city_hall` | required | all | the inn with its garden, a family house (2 children's beds) |
| `earth_school_1` | `city_housing` | 5 | 61 % | the school, two family houses (4 children's beds) |
| `earth_scrapyard_1` | `city_tower` | 2 | 55 % | the scrapyard with the dealer's house, two family houses (4) |
| `earth_fire_station_1` | `city_housing` | 4 | 55 % | the fire station, two family houses (4) |

The shares are measured over 200 world seeds × nine cities. The older random districts have higher weights in this kit (pharmacy, police,
restaurant and implant shop 4, garage 3), so they stand as often as before: 53 %, 53 %, 52 %, 54 % and 69 % (51 %, 52 %, 50 %, 51 %, 67 % in
`city_earth_5`). A small metropolis such as Berlin has no housing district, so it never has a school or a fire station.

## 14. The scrap dealer and the scrapyard (generation 63, #4683)

A city has at most one scrapyard, of one of two kinds. **Yard and house** (`city_scrapyard_1`): in the house the **scrap dealer** stands
behind a counter in the open front, with old parts on the shelf and a bed in the back room; a big cogwheel on the roof shows the way.
**The yard alone** (`city_scrapyard_2`): an open gate under an arch, nobody lives there, no door and so no door sign.

Both yards hold the wreck of a small ship, two heaps of scrap, stacks of old wheels and a crane with a piece of scrap on its hook. The
blocks a player can sell — scrap heaps, scrap metal, rusted plates — are **few on purpose** (between 8 and 20 per yard, `TownLifeModuleTests`); the big
shapes are plain metal, tinted like rust. The yard lies in the outer ring of a city.

**The dealer** (`scrap_dealer`): a vendor in an orange shirt and blue-grey overalls with knee patches, a cap with goggles, a wrench at the
belt and a hammer in the hand (`TownLifeLook`). Five lines (`npc.scrap_dealer.line.1..5`), in turn.

**The counter** `scrap` (`data/market.json`): parts of all kinds — iron plates, metal panels, wire, cable, gears, fittings, lubricant, a
magnet, energy cells, engine panels and a plain pickaxe every day; a hand scanner, a machete, a fan and a mine cart every second day; an
engine nozzle and a circuit board every third. It **buys** the group `@salvage` — scrap heaps, scrap metal, rusted panels, broken machines,
bones, robber cloth — for the same share as the return machine. Everything is `exclusive`.

**No money loop.** The dealer sells nothing it buys, and no recipe makes salvage. `TownLifePeopleTests` carries the dealer's goods to every
other counter and builds everything that can be built from them alone: with the largest discount nothing pays up to the first blueprints,
without a discount nothing up to the third step of the tech tree. Iron plates and cable carry a shelf price above their value for that reason.

## 15. The fire station (generation 63, #4684)

A red and white hall with a flame over a gate four blocks wide. In the hall stands a red **fire engine**: a cab with windows, a
white stripe, two blue lights and a ladder on top. The lights are ordinary lamp blocks: steady, **they never flash**. Like everything one can
ride in the game it has no wheels: its underside is upside-down half blocks, so it hovers half a block over the floor (the trains'
`RailRules.HoverHeight`), with a line of cyan light along both sides, dyed dark so that it does not colour the hall. A station stamped before that change
keeps its four black wheels. Beside the hall lies the
room of the **firefighter** (`firefighter`, at (7, 1, 4) beside the engine) with the bed, a table and lockers. On the back corner stands
the hose tower with hoses hanging in its open top.

The ladder on the engine is a fence laid on its back. Such a form has no mirror image, so the planner never mirrors this building.

**The firefighter** (`firefighter`): a vendor in a navy jacket with bright stripes and a red helmet with a yellow badge (`TownLifeLook`),
nothing in the hands. Five lines (`npc.firefighter.line.1..5`), in turn.

**The counter** `fire`: water (eight for a few credits), iced tea, star lemonade and berry juice; medpacks every day and a field medkit every
second; a helmet, a suit liner and, every second day, an alarm siren; hearty stew, bread and ham for the crew. All `exclusive`; it buys
nothing. Water is a free good, so its shelf `price` alone makes it one, and nobody pays for it. There is no bucket and no fire helmet among
the items; the helmet for sale is the ordinary protective one.

**Texts and signs of §13–§15** (English and German): `npc.role.*`, `ui.role_short.{school,scrapyard,fire_station}`,
`ui.vendor.theme.{scrap,fire}`, `npc.activity.{teaching,to_school,in_class}`, the lines above. Door signs: §8. No new sound.

**Tests for §13–§15.** `TownLifePeopleTests` (posts, texts, both counters, the money loop, a real generation-63 city with its keepers, its
children in class and a restart), `SchoolDayTests` (the school day by the clock), `TownLifeLookTests` (client), `TownLifeModuleTests` (sizes, doors, every bed, desk and post reachable on foot, the desks face the board, the count
of scrap, no block that works), `TownLifePlanTests` (kits, shares, children's beds), `TownLifeWorldTests` (a real
generation-63 world and Earth), `TownLifeGenerationPinTests` (generation 62 as before), `CityBuildingsPlanTests`, `EarthCityBuildingsTests`.
