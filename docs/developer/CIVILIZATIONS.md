# Civilizations — peoples whose ruins exist only where they lived

> Status: **framework implemented** (epic #3649, parts #3638–#3648, terrain generation **43**,
> `WorldDescription.CivilizationsGeneration`, save version 16). Two framework civilizations ship on it: **the Vanished
> People and the Grand Technicians** (one ocean world per galaxy, everything under water) and **the Labyrinth Builders**
> (procedural maze ruins on up to three toxic or airless bodies per galaxy). The G.D.S., the Sounders and the SPS carry
> the same tag as *legacy* civilizations — their structures keep their own stampers.

A **civilization** is a people with its own buildings, defined as data: where it lives (one body, bodies of one kind,
bodies of one system), what its sites are, what its ruins look like, what VEGA, the Codex and the settlers say about it.
Adding one needs no C#. Only **lost** civilizations exist so far — ruins, nobody home; living aliens can follow on the same
framework (a new `state`).

## 1. The civilization file

One file per civilization: `data/civilizations/<key>.json` (`CivilizationDefinition`, checked by
`CivilizationRules.Problems`; a broken file is reported and dropped, the load never fails).

| Field | Meaning |
|---|---|
| `key`, `nameKey`, `beingsKey` | key (default: the file name), locale key of the people's name, optional key of what its beings or machines are called |
| `state` | `lost` (the only state so far): no residents, no posts, no dens |
| `placement` | `framework` = stamped by the civilization stage from its own templates; `legacy` = a tag only |
| `minTerrainGeneration` | never below 43 for a framework civilization (raised at load). **A civilization added later must name a newer generation** — its homes and its guarantee then never touch an existing world |
| `scope` | where it lives: `count` `[min, max]` homes per galaxy with optional `countWeights`, `perSystem` (at most this many homes per system, 0 = no cap), `planetTypes`, `atmospheres` (`breathable`, `toxic`, `none`), `conditions` (`notAsteroid`, `notGas`, `notVoid`, `planet`, `moon`), `startSystem` (`allowed`, `never`, `only`), `underwater` |
| `homeBody.suppress` | structure kinds a home body gives up: `landmark`, `giant_wreck` (everything else — settlements, outposts, bandits, ruins — stays and keeps clear of the sites) |
| `guarantee.planetTypes` | a new galaxy without a planet of these types gets one (§3) |
| `materials` | material token (`@wall`, `@accent`, `@roof`, `@floor`, `@path`) → block, for its templates |
| `ruin` | `rubble` blocks, `overgrowth` block (`none` = no flora; under water only an explicit one, e.g. `flora_seagrass`) |
| `sites` | pools in stamp order: `{ "pool": "giant" \| "city" \| "small", "count": [min, max], "nameKey": map name }` |
| `vega` | VEGA lines, each once per player: `{ "trigger", "value", "key" }` — `first` (first site found), `inside` (inside a site), `block` (near a block; `value` with a trailing `*` = prefix), `prop` (near a prop of pool `value`), `air` (in an air pocket) |
| `codex` | `titleKey` + `textKey` of the Codex entry (only what players can know); `more`: later pages `{ "key", "titleKey", "textKey" }`, each a Codex row of its own (ledger key `civ:<civilization>:<page>`) that game logic adds (§9) |
| `rumours` | locale keys settlers on other worlds tell |
| `placeRumours` | #4926: rumours that lead there, `{ "key", "visibleIf" }`. The text may hold `{place}` and `{system}`; `visibleIf` takes the story conditions. They come before the other rumours and have no roll of their own (below) |

## 2. Tags and templates

Every block, item, structure kit, template and loot table has a `civilization` field. On blocks, items, kits and loot
tables it is a tag: the scanner, VEGA, the Codex and the editor group by it (`GameContent.CivilizationOfBlock`). A block,
item or loot table tag that names no loaded civilization is warned once at load (`LegacyCivilizationTagsTests` checks the
kits and templates too).

A framework civilization's **templates** live in `data/civilizations/<key>/*.json` (the civilization defaults to the
folder). They are landmark-style templates (compact body, ruin mode/profile/strength/zones, ground row, markers) with:

- `civPool`: `giant`, `city`, `small` (the site pools) or `prop` (a small piece placed by a `prop` marker, never a site);
- `propPool`: a prop's pool name (`remains`, `statue`, `statue_large` …);
- `seat`: `seabed` for an underwater site (only a civilization template may name it);
- cell/palette kind `air`: an **air pocket** (§4);
- generator entries (`source` + `sourceParams`, e.g. the `maze_ruin` source) are allowed in any site pool.

No other pool ever offers a civilization template. A lost civilization's template may carry chests, loot (incl. data terminals and relic caches), sounds,
props, doors and circuits — never a resident, a vendor or a den (`CivilizationRules.LostMarkerAllowed`).

## 3. Homes and the guarantee

`CivilizationHomes.Pick` (WorldGeneration) is a pure function of the seed over the galaxy's **fixed** systems
(`sys0 … sys(N−1)`; frontier growth appends systems and never moves a home): per framework civilization, in file order,
the candidates that pass its scope (never a type with `restrictStructures`, never a body an earlier civilization took),
the count rolled from `count`/`countWeights`, then the candidates in hash order with the per-system cap. The server pins
the answer the first time a generation-43 world starts (`WorldMetadata.CivilizationHomes`, an empty list = no home) and
only reads it afterwards.

`UniverseGenerator.Civilizations.cs`: in a generation-43 galaxy whose fixed systems hold no planet of a civilization's
`guarantee.planetTypes`, the eligible planet with the smallest hash takes the first of them (the rules of the guaranteed
planet types: not in the start system, not the first breathable planet, not a type's first planet, never a landmark type,
another guaranteed type, the gas giant or a world that keeps only its own structures). A type the player switched off is
never forced in. Older galaxies are untouched.

## 4. The stage and the sites

`GameServerCivilizations.cs`, boot stage **"civilizations"** right after the Sounder world and before the settlements:

- replays every placement record of kind `civ:<key>` on the body (index = the site), or — on a home body untouched at
  load — plans and stamps the sites: per pool a count from the seed, per site a weighted pick (up to four tries, each a
  different template when one finds no seat), the instance seed and the turn from their own hash lanes;
- builds the layout with the civilization's materials, ruin options and props (`CivilizationLayouts`), a generator entry
  through its source and the same ruin pass;
- seats it: the guaranteed search with the footprint registry (kind `civilization`, site rules like a landmark) on land —
  only a graded seat (flat, slope, shelf; never stilts over water, where nothing would clear a maze's passages) — and the
  **sea floor** under water (§5);
- records every site of the body first and saves the records together, then stamps them: a crash mid-stamp replays all of
  them (each overlay is written once, `FeatureStamped`);
- pins one record (`turns`, `rev`, `seed`, the source, `wt` = the water top of a sunken site, `rim` = its crater rim,
  `name`, `storage=overlay`), writes the cells once into one structure overlay (`civ:<key>:<index>`), registers the
  footprint (and a sunken site's rim reach around it), materializes the
  markers (chests on their own lane `civ`, container prefix `loot_civ_chest_`, sounds);
- the home body skips the `homeBody.suppress` kinds (`StampLandmarks`, `StampGiantWrecks` record a skip there).

A civilization site is never staffed (`LandmarkInstance.Staffed`). Every later load re-derives it from its record; a
template that left the content keeps its blocks and re-derives nothing.

**Props** (`CivilizationPropDress`): after the ruin pass every `prop` marker (`pool=<propPool>` or `template=<key>`) places a
prop of the same civilization standing on its cell — picked and turned by a hash of the seed and the cell, written only
into empty cells of the marker's own room (the columns its floor reaches from the marker, never through a wall) and never
into another marker's cell or the cell above it (a chest and its cover stone). A cavity cell is taken only from a marker that
stands in a cavity itself (#3701: the flooded bowl around the Grand Technicians' eye), an air pocket never; a filled cavity
cell stops being one. The marker stays in the layout so VEGA knows where the props stand.

## 5. Under water

An `underwater` civilization's sites take the **seabed seat** (`GameServerCivilizationStamp.cs`): of 480 draws, the
footprint fully under liquid water with the best score (`SeabedScore`): the shallowest **cut** — how far the site's ground
lies below the highest natural floor of the footprint, i.e. the wall the dig leaves (#3700: a footprint cutting at most 10
blocks always beats a deeper one; a sandbank, and equally a single trench under a shelf, cut deep) — then the least water
to spare above it (a site in a deep trench is never found); the ground row rests on the footprint's deepest floor, sunk further when the
sea is too shallow for the site plus 3 blocks of water over its top (at most 48 blocks) — the site lies in a basin.

**The crater rim** (#3700, `GameServerCivilizationRim.cs`): a basin dug into a shallow sea used to be a shaft with sheer
walls — the Grand Technicians' giant ruin on a 1–3 m sandbank stood 35–37 m deep, its cubes invisible at the bottom. Now
the natural seabed (`TryGetWaterSurface`, not `SurfaceHeight`, which over the sea is the water's surface) around the
footprint is lowered to a slope, one block down per block toward the footprint from the site's ground up (0–1 block of
unevenness), out to the rim pinned in the record (`SunkenRimFor`: the highest sampled floor of the footprint above the
ground, +4, at most 48). Only columns under liquid water are lowered — an island or a shore never — and never another
footprint or a pad; lowered cells become water, the new top keeps the floor's surface block (no cave below opens into the
sea) and the flora on the old floor goes. The rim's reach is registered with the footprint, so what is placed later keeps
clear of the slope (one owner for both boxes, the site's overlay key). The seat search prefers a footprint whose rim box
keeps clear of every registered box, and its latitude band leaves room for the widest rim, so a rim never reaches across
the seam. A site stamped before the rim has none (`rim` absent).

The writer then fills every column from the ground row up to the higher of its
top and the natural floor: the site's blocks as they are, every other cell **water** at and below the water top — never
air — except the template's **air pockets**, which stay air. Air pockets are built as **diving bells**: closed by blocks on
every side and on top, open only from below (water flows down and sideways, never up). A player whose head is in one
breathes (ocean worlds are breathable). Sunken sites cast no far silhouette.

## 6. The world

`GameServerCivilizationsWorld.cs`: a site goes on the map (POI type `civilization`, its name) when a player comes within 80
blocks (112 or 140 with Eagle Eyes, #4540); discovery, the Codex kind `civilization`, the scanner readout, VEGA's lines and the rumours on other worlds — see
#3642.

**A rumour that leads there** (`placeRumours`, `TryEmitPlaceRumour`): the first line whose conditions hold, once per player, on any
world but the home. It is told only to a player who can get there: same star system, a jump generator aboard, or a jump lane. It
charts the system on a hidden star map (`ChartNamedPlace`), puts its name on every star map (`StarMapData.NamedSystemIds`; the worlds
stay hidden until the player enters it) and puts the `giant` site on that player's planet map before anybody came
near it. The landing map shows it too (`LandingPadList.Signals`), from the placement record — so only once somebody has been on that
world: before that not even the server knows where the ruin lies. A world older than `minTerrainGeneration`, or one in which the
civilization has no home, never tells it; nor does one where nobody can find a ruin (`RuinsMayStand`: nothing found a place on the
home, or the kind is switched off and nobody has been there).

Admin (#3654, GameServerAdminTeleportSites.cs): `/tp civ [n]` lists and reaches every site of the current body in stamp
order, named like the map entry (`civilization`, `zivilisation`, `volk`, `grosstechniker`, `labyrinth`, `maze` and their
plurals also work). On land the spot is three blocks in front of the footprint like a landmark's, found by `StandSpot`:
from the generated ground up to the first two cells a body fits in, a liquid counting as passable. #3702: a sunken site's
natural surroundings can be a sandbank at the surface, so its spot lies **in the ruin on its floor** (`SunkenStandSpot`):
from the footprint's centre outward along −Z, the first column with a solid floor under two cells of water (never an air
pocket, never the red fluid) between 8 blocks under the site's ground and 3 over it, open to the sea above (not the
channel under the giant's eye) — for the giant dwelling the bowl
beside the eye; the spot in front of the footprint only when no such floor exists.

## 7. The shipped civilizations

| Civilization | Where | Sites |
|---|---|---|
| `grosstechniker` — the Vanished People; their machines are the Grand Technicians | one `ocean`/`rainbow_sea` body per galaxy (an ocean guaranteed), all under water (the sea worlds see 30 m under water, #3699); no landmark, no giant wreck there | the giant dwelling (eye, tank with red fluid and an air pocket, tipped glyph cubes, the mural, #3701: eight remains in the bowl around the eye 4–10 m from the tank), 2–3 sunken cities, 4–6 small sites, remains as props; one small Grand Technician can wake there (§9) |
| `labyrinth_builders` | 1–3 toxic or airless bodies per galaxy (weights 20/30/50 %), each in another system; no landmark, no giant wreck there | one `maze_ruin` (S/M/L ≈ 80/120/180 blocks, walls ~20 high, passages 2–3 to 8–10 wide, lowest wall rows kept), square-headed statues as props |
| `gds`, `sounders`, `sps` | legacy tags — placement unchanged | — |

Scripts: `tools/landmarks/civ_grosstechniker.py`, `tools/landmarks/civ_labyrinth_statues.py` (helpers in
`tools/landmarks/civ.py`; previews with `tools/landmarks/preview.py`). Lore: [LORE_STRUCTURE.md](LORE_STRUCTURE.md).

## 8. The living Grand Technician: its figure

The ruins show sleeping ones: an eye block and a few stones. One that is awake is an NPC with the look key `aquaris`
(`TechnicianBody.LookKey`); the server decides when and what it says, the client only draws it. Code: `Client.Core/Aquaris/`
(shape, motion and timetable, without Unity, tested by `AquarisTechnicianTests` and `AquarisStoneTests`) and the Unity side
`NpcView.Technician.cs`, `TechnicianFigure.cs`, `AquarisWakeScene.cs`, `GlyphStones.cs`.

- **Shape** (`TechnicianBody`): an eye of 0.60 m with its middle at 1.40 m, a ring of 10 stones, a halo of 12 and two wings of 5,
  after the mural; 1.68 m wide, 0.58–2.18 m above the ground. Five rigid groups, so five draws. No two stones come closer than
  1 cm however it moves.
- **Motion** (`TechnicianMotion`): a bob of 3 cm, the halo turns 10° a second, it blinks, its eye and then its body follow a player
  within 7 m. While it speaks the signs shine and the halo beats; a glad gesture sends the halo once around. With Reduced effects
  only the gaze is left, with Reduce flashes the light only swells.
- **Stone** (`GlyphStoneTile`, `GlyphStones`): the shipped `glyph_stone` tile, its carved signs found in the picture, painted red and
  given alpha 0; on a white `LitColor` material `_Glow` then lights the signs alone. No shader and no keyword of its own, and a
  texture pack's tile works too. Cut edges on a desktop from Medium up, plain boxes elsewhere.
- **Waking** (`AquarisWakeScene`, timetable `TechnicianWake`): nine seconds on
  the sound `aquaris_wake`: a hum, then eleven notes from 1.20 s on, one every 0.56 s, and with each note three stones rise out of
  the ground while the white eye turns pink; it closes, and with the chord at 7.36 s it opens, warm red. One calm second with Reduced
  effects. It starts on the server's `SoundFx` `aquaris_wake` (§9); the clip itself plays on the ordinary sound path, so it is heard
  once. The figure's place comes a moment later with the NPC list: the eye flies there and the stones gather there (at the eye until
  it is known). The figure and its name stay hidden until the scene ends, however it ends, and it takes over in exactly the last
  pose. Bubbles under water from Low up, a faint red light from Medium up. Whoever comes later or is over 90 m away sees no scene.

## 9. The one who wakes (#4924)

`GameServer/Aquaris/AquarisSystem.cs` (subsystem behind `IAquarisHost`, ADR 0019; facade `GameServerAquaris.cs`, commands in
`AquarisSystem.Admin.cs`, the spot search in `AquarisSpots.cs`). Code and data say *aquaris*; no text a player can read does
before the naming talk ([LORE_STRUCTURE.md](LORE_STRUCTURE.md) §C).

**Waking.** One is awake per save, for everybody. `gt_eye` is a `usable` block. The Use key on a **single** eye (no other eye cell touches it) on the people's home
world takes **6 `gt_fluid`** from the player's own pack. The checks, in this order, each with one friendly line and nothing
taken: one is already awake in this save (a ping, or its world), not the home world of the people (names it), part
of a big eye, inside a base zone, too little fluid. Creative worlds follow the same rule. An eye somebody put down on the home
world counts. The client offers the key only while the pack holds red fluid (`UseBlockOffer`).

**What changes.** Only the eye's cell: full still water when one of its six neighbours is water, air otherwise. The water
around it is **not** woken, so the air pocket of the giant dwelling stays dry when an eye between it and the sea opens. The figure
takes the eye's own 2×2×2 space or the nearest free one within 4 blocks that the eye reaches through open cells; when the eye is
walled in, the nearest free one at all.

**What clients see**, in this order, everyone on the world: `SoundFx` with the id `aquaris_wake` and the middle of the eye's
cell, then the `BlockChanged` of that cell, then the figure in the next `NpcList` (look `aquaris`, role `settler`, an empty name
and a name key: `civ.grosstechniker.beings`, or `npc.aquaris.name` for a player it told its name — each client gets its own; one of an older release, without `goals2`, gets that name as text).

**The record** is `WorldMetadata.AquarisAwake` (additive, save version unchanged): body, feet, when, by whom, speaks, who gave
the memory. The figure itself is never saved: once a second the system looks at the worlds players are on and puts a missing one
back from the record. Worlds without the people's ruins cost one list lookup.

**Living with it.** It never walks (leash 0), nothing targets or hurts it, and it is left out of greetings, startle lines,
waves and "welcome back" lines. When somebody walls it in, it moves to a free spot within 12 blocks. **8 blocks around it there is air** for everyone: life-support source 7, or 8 for a player who knows its
name (`aquaris:named`). Inside that range hostile creatures leave players alone. No base core can be set within 16 blocks. It
is on a player's map once that player has been within 12 blocks (`aquaris:met`), or was told of it by a rumour once it speaks.

**Talking** (`GameServerAquarisTalk.cs`, #4925). Written lines only, never AI wording. The dialogs carry `character: aquaris` in
`data/dialogs.json`; the first one whose conditions hold is the talk:

| Dialog | When | What happens |
|---|---|---|
| `aquaris_hum` | it cannot speak, the player has no plan | it hums; the first answer brings its order, and VEGA notes the plan `language_memory` — free, for every player (`aquaris:order`) |
| `aquaris_wait` | it cannot speak, the plan is known | waits. `aquaris:give_memory` checks distance, item and state again, takes exactly one `language_memory`, sets *speaks*, and the talk runs on in the next dialog. Was somebody quicker, nothing is taken and it runs on all the same |
| `aquaris_name` | it speaks, this player does not know its name | once per player: the people's own name, its name (`aquaris:named`), and the present: the blueprint `aquaris_light`, 3 `gt_fluid`, and the second Codex page. Putting it off starts it again next time |
| `aquaris_talk` | afterwards, again and again | its plans (`aquaris:plans`), eight questions, and the parts of a second memory back, exactly the recipe's inputs (`aquaris:return_memory`) |

Conditions: `world:aquaris_awake`, `world:aquaris_speaks`, `world:language_memory_carried`, `milestone:aquaris:met`,
`milestone:aquaris:named`. Node 1 of `aquaris_name` must stay the node with the questions: the hand-over jumps there. Dialog keys start
with `aquaris_` so the admin reset can clear who heard them.

**The word.** `AquarisWordsTests` reads every English and German text: what the people and the one awake are called may stand only
in the lines that say it, in what comes after them, and on things every list hides until their plan is known.

**Its plans** (#4927). After the naming it is a counter in the normal trade window (`aquaris` in `data/market.json`, `blueprintsAll`;
[ECONOMY.md](ECONOMY.md)): all its blueprints every day, no goods, no purse, buys nothing. A player it did not tell its name has
no counter there.

 Events: `aquaris:woken` and `aquaris:speaks`, for the one who did it and
everybody on foot within 24 blocks.

**Admin** (cheats on): `/technician where | here | move | speak | reset | refill`. `refill` puts the red fluid of the giant
dwelling's tank back from the template.

## 10. Adding a civilization

A standing site is re-derived on every load from its record AND the civilization file (materials, ruin look, props): change
those only with a new `minTerrainGeneration`, or the re-derived chests and VEGA's prop positions of existing sites may move
(the stamped blocks stay). The galaxy guarantee is pinned per world (`WorldMetadata.CivilizationGuarantees`), so a
changed or broken file never retypes a guaranteed body back.


1. Write `data/civilizations/<key>.json` (§1) with a new `minTerrainGeneration` if any world already exists at the current
   one; raise `WorldDescription.CurrentTerrainGeneration` with it.
2. Build its templates into `data/civilizations/<key>/` (hand-built with the tools, or a generator entry).
3. New blocks shift the block ids: raise `WorldMetadata.CurrentSaveVersion` (see DEVELOPER.md).
4. Texts in en + de (names, Codex, VEGA, rumours, site names), then the community languages.
