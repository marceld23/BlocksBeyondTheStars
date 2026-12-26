# Beehives and honey

How the beehive works on the server (#4270), how the base gardener harvests it (#4273), and the honey insect of a world
(#4271). Part of the hives & gems package (#4267, save version 27, terrain generation 53). Player-facing operation is in
[USER_MANUAL.md](../user/USER_MANUAL.md).

Status: implemented on the server; the client's honey insects, the wild hives of world generation and the village
beekeeper are described in the sections at the end.

## The two states

The hive is **one block in two states** (`data/blocks.json`):

| Block | What breaking it does |
|---|---|
| `beehive` (empty) | an ordinary break: the hive comes back as the `beehive` item |
| `beehive_full` | the **harvest**: its drops (`honey` ×2) are banked and the empty `beehive` is left standing |

Both are category `building` — neither flora, terrain nor a container, so no flora regrow, no NPC miner and no crate
logic touches them. The pure rules (the two keys, the constants, which plants count as flowers, the gathering rule) are
in `HiveRules` (`src/BlocksBeyondTheStars.Shared/World/HiveRules.cs`); everything that touches the world is in the
partial `src/BlocksBeyondTheStars.GameServer/GameServerHives.cs`.

## Harvest

`TryHarvestHive` is the first step of `BreakBlockCore` (`GameServer.cs`), the one break path every breaker uses: the
player, an area drill burst, the base gardener, an NPC, the Crystal Net drill and laser. For `beehive_full` it

1. banks every drop the way a break banks it — into the player's `MaterialPool`, else through the caller's `bank`
   callback — with the `ItemGained` game event;
2. maps each drop through `ToxicCounterpart` (`honey` → `toxic_honey`) when the world's honey insect is poisonous
   (`HoneyInsects.For(seed, locationId, planetKey).Toxic`, see below);
3. writes `beehive` into the cell with the cell's dye and form, broadcasts a `BlockChanged` and mirrors the cell into a
   player station's grid (`PutHiveState`);
4. returns — no air write, no flora regrow, no support or fluid wake (the cell stays solid), no mining stats.

So every caller gets the same behaviour, and a drill that meets a full hive takes the honey and leaves the hive.

### The harvest grace

The client sends a mine hit every 0.22–0.28 s while the button is held (0.55 s for the bare fist on a hard block), and an empty hive breaks by hand in one hit — so
a held button would take the honey and, a quarter of a second later, the hive. After a harvest the cell is therefore in a
short **grace** (`StartHiveGrace`, per world, by canonical cell): a player's hit on it is swallowed while the grace runs
(`HiveHitInGrace`, asked in `HandleMine` right after the ghost-block check and in `BreakAreaCell` for an area burst).

| Constant | Value | Meaning |
|---|---|---|
| `HiveGraceSeconds` | 0.8 s | the grace after a harvest |
| `HiveGraceExtendSeconds` | 0.6 s | every swallowed hit keeps the grace running until this long after it |

One continuous hold therefore never breaks the hive; letting go for longer than 0.6 s and pressing again breaks it and
gives the hive item. A swallowed hit is answered like a hard block's hit that does not break it yet — a `MiningProgress`
— with fraction 0 and no effort counted: no rejection, no ghost-block heal, no chunk re-stream, no hint. The grace is per
cell, not per player, so another player's hits during it are swallowed too. It ends early when the cell is no longer the
empty hive (a refill, a break), and the world's `TickHives` drops the graces that ran out. It runs on the server's own
clock (`_uptime`). Only players' hits ask it: the gardener, NPCs, the drill and the laser break through
`BreakBlockCore` directly.

## Ownership

Both swaps (full → empty at the harvest, empty → full at the refill) are **server writes with an empty owner**. The
block-edit store keeps a cell's last editor when a write carries no owner (`SqliteWorldRepository.SetBlock`), so:

- the player who placed a hive stays its owner through any number of harvests and refills — that is what the base
  gardener asks;
- a visitor who harvests a hive never becomes its owner;
- a wild hive (world generation, never in the store) gets a store row with no owner at its first harvest and stays
  nobody's.

## Refill

An empty hive joins its world's **gathering list** — `WorldMetadata.Hives` (location id → `HiveRecord` list: the cell
and the seconds of gathering still needed) — the moment a `beehive` block is set in a cell. The hook is
`ServerWorld.BlockSet` (`OnHiveCellSet`, wired next to the other `BlockSet` listeners in `GameServer.cs`), so a placed
hive, a harvested one and any stamped one all join the same way; a hive already on the list keeps its time. A list holds
at most `HiveRules.MaxPerWorld` (4096) hives; one more stays empty until a place frees up.

`TickHives` is a per-world step (registered right after `TickFlora` in `GameServerTickSchedule.cs`) that runs every
`HiveStepSeconds` (5 s) per world and moves every hive on by that much:

- **chunk not loaded** — the clock runs, nothing is swapped. A player who walks away and comes back finds honey.
- **chunk loaded, cell no longer an empty hive** (broken, built over) — the hive leaves the list.
- **chunk loaded** — the clock runs only while the hive **can gather**; at zero the cell becomes `beehive_full`
  (`PutHiveState`, owner empty) and the hive leaves the list. A full hive is not on the list.

The step runs only while the world is ticked (a player is on it), like every per-world step.

### Constants

| Constant | Value | Meaning |
|---|---|---|
| `HiveRules.FillSeconds` (= `GameServer.HiveFillSeconds`) | 300 | seconds of gathering from empty to full |
| `HiveRules.BlossomReach` | 6 | how far beside the hive (a square) a flower counts |
| `HiveRules.BlossomReachVertical` | 3 | how far above or below the hive a flower counts |
| `HiveRules.FrostBelowC` | 0 °C | below this the insects stay home |
| `HiveStepSeconds` | 5 | the gathering step per world |
| `HiveGatherCacheSeconds` | 30 | how long one hive's "can it gather" answer is kept |
| `HiveSaveSeconds` | 60 | coalesced metadata write after the list changed |

### Can it gather?

`HiveRules.CanGather`: **flowers near the hive** and then either

- the hive stands in a **sealed room** — a base's sealed room (`InSealedBaseRoom`) or a player station's sealed pocket.
  The air fill holds air cells only, so the cells next to the hive are asked (above first, then the sides, then below).
  Night, weather and an airless sky do not matter there: a greenhouse on an airless world works; or
- out in the open: the world has an **atmosphere** (`AtmospherePresent`), it is **day** at the hive (`IsNightAt`), no wet
  weather falls there (rain, storm, drizzle, blizzard, acid rain — the world's weather shifted for the hive's biome,
  `BiomeWeatherAt`) and it does **not freeze** (`CrystalTemperatureAt` < 0 °C, the air temperature with local fires).

**Flowers** are every flora species tagged `FloraTag.Floral` (wild flowers, the bell bloom in both states, the echo
flower, …) plus the planted marigold, which is a flower without the theme tag (`HiveRules.IsBlossomKey`). A flower in a
`flower_pot` or on a `hydro_tray` is the same flora block standing on its host, so it counts the same way; a bred plant
counts when its body or crown is a flower. The search reads the loaded cells of the box around the hive
(`GetBlockIfLoaded`), which is why the whole answer is cached per hive for 30 s rather than asked every step.

## Persistence

The gathering list lives in the world metadata, per world. A hive that **joins** the list (placed, or left empty by a
harvest) is written on the very next tick (`FlushHivesIfDue`, `_hivesAdded`; every hive that joins in one tick shares the
one write): the repository writes every block edit to disk at once, so without that a crash could keep the placed hive
but lose its list entry, and the hive would stay empty for good. A hive leaving the list (turned full, broken) is
written coalesced, at most once a minute. The countdown itself is not a change: it rides along with every full save
(autosave, checkpoint, shutdown), so a restart resumes every empty hive with the time it had at the last save.

## The poisonous twin

`HoneyInsects` (`src/BlocksBeyondTheStars.Shared/World/HoneyInsects.cs`) gives every body one honey insect — a winged
bee, a wingless energy orb or a giant bee (40/30/30 %), one of six colours, and poisonous honey on about 30 % of the
worlds. Form, colour and poison are three independent picks from the world seed and the body id; Earth (`sol_earth`)
always has the classic yellow bee with honey that is good to eat. The server and the client both call the function, no
message carries the answer. The answers are **bit-frozen**: `HoneyInsectsTests` pins known worlds, so a hive that gave
honey never turns poisonous after an update. The server asks it at every harvest (`HoneyIsToxicHere`); `toxic_honey` is
the existing `toxic_<item>` twin that `ToxicCounterpart` finds.

## The base gardener

The base gardener (`GameServerBaseGarden.cs`, `TendGardenSite` in `GameServerNpcJobs.cs`) counts `beehive_full` among its
garden blocks. A full hive is the owner's like a crop: when the base owner is the cell's last editor (`CellLastEditedBy`)
— which a hive the owner placed stays through every harvest and refill. A stranger's hive and a wild hive are left alone.
The gardener harvests through the same `BreakBlockCore`, so the hive stays standing (empty, no flora regrow), and the honey
goes where the rest of the garden goes: a base crate that takes it, else the core's yield store, with the same pacing
(one harvest per base every 90 s). The crate's room check uses the honey as it will really come (`HarvestDropItem` —
`toxic_honey` on a poisonous world). A hive turning full raises `BlockSet`, which marks the base index dirty, so the next
index rebuild offers the site again.

## The placement hint

A hive is never refused at placement. `ApplyBlockKindPlacementEffect` (`GameServerPlacement.cs`) calls `OnHivePlaced`:
with no flower in reach, VEGA says `vega.sys.hive_no_flowers` (advisor kind 1, which the client mutes with the hints
setting). At most one line per player every `HiveHintCooldownSeconds` (60 s), so a row of hives on bare rock gets one
line. Weather, night and the room are not part of the hint: they change on their own, flowers have to be planted.

## Tests

- `tests/BlocksBeyondTheStars.Tests/HiveTests.cs` — fills by day near flowers; stays empty at night, in a storm, in
  frost and without flowers; the harvest gives the honey and leaves the empty hive, which fills again; `toxic_honey` on
  a poisonous world; a visitor's harvest keeps the owner; a wild hive; a restart; the placement hint.
- `tests/BlocksBeyondTheStars.Tests/HiveGreenhouseAndGardenerTests.cs` — a sealed base room fills at night in a storm in
  frost; the gardener harvests the owner's hive into the crate and leaves a stranger's and a wild one alone.
- `tests/BlocksBeyondTheStars.Tests/HiveGraceTests.cs` — a held button after a harvest leaves the empty hive, a new press
  after a pause picks it up, another player's hits are swallowed too, a never-harvested hive breaks at once, a hive full
  again during the grace is harvested at once.
- `tests/BlocksBeyondTheStars.Tests/HiveWorldTests.cs` — a hive joining the list is on disk by the next tick; a wild hive
  generated on a generation-53 meadowlands world harvests and fills again.
- `tests/BlocksBeyondTheStars.Tests/HoneyInsectsTests.cs` — pinned answers, Earth, the shares and the independence of
  the three picks.

Test seams on `GameServer`: `HiveRemainingForTest`, `HivesForTest`, `StepHivesForTest` (one step, caches dropped),
`HiveCanGatherForTest`, `ForceHoneyToxicForTest`, `SetHiveTemperatureForTest`, `CellEditorForTest`.

## Honey insects (client)

`HoneyInsects.For(worldSeed, locationId, planetKey)` (`Shared/World/HoneyInsects.cs`) gives every body one honey insect:
a form (the winged **bee**, the wingless glowing **honey orb**, the **giant bee** — 40 / 30 / 30 %), one of six colours
(a body colour and an accent) and whether its honey is poisonous (30 %). The three picks are independent, and Earth
(`sol_earth`) always has the classic yellow bee with good honey. The function is bit-frozen like `StableHashing`
(`HoneyInsectsTests` pins known answers): a hive that gave honey must not turn poisonous after an update.

The server asks it for the honey (above). The client asks the same function what to draw — no message carries the
answer — and shows the world's insect in two places: wherever the micro-fauna roster says "bee", and round every hive
near the player (three round a full hive, two round an empty one, inside the micro-fauna cap). That part is client-only
cosmetics and is described in [MICRO_FAUNA.md](MICRO_FAUNA.md) § "The honey insects", together with the two quiet block
loops `hive_buzz` and `fan_hum`.

## Wild hives

World generation sets full hives (`beehive_full`) on worlds of terrain generation 53 and later: a gated row at the end
of the set-dressing table (`wild-hive`, `WorldGenerator.WildHivesGen53.cs`) puts one on living ground near trees or
flowers, never on a barren, airless or cratered body, and a world of an older generation keeps every block it had. The
hive stands in a free cell or takes the place of one small wild plant (so a meadow full of flowers gets its hives too),
never of a tree, a crop or anything built; the lush types carry about one hive per six chunks of living ground. The
rule, the measured density and the tests are in [WORLD_GENERATION.md](WORLD_GENERATION.md) §68.

A wild hive is a generated block: it is not in the block-edit store and not on the gathering list until somebody
harvests it. The harvest writes the empty hive (an ownerless write, so the cell has no editor and no base gardener ever
takes it for its owner's), the `BlockSet` hook puts it on the list, and from there it is a hive like any other
(`HiveWorldTests` harvests a really generated one and lets it fill again).

## The village beekeeper

On a generation-53 world about every second village, town or city with breathable air, plant life **and honey that is
good to eat** keeps bees: two or three full hives in a row on the yard beside a field, and a `beekeeper` marker at the
end of the row (settlement plan revision 3 — [LIVELY_PLACES.md](LIVELY_PLACES.md) §2.4). A world whose honey insect is
poisonous keeps no village hives (`SettlementBeesLiveHere`), so the hives beside the stall never give the poisonous kind.

The marker is staffed by the profession `beekeeper` (`NpcProfessions`, [NPC_ROUTINES.md](NPC_ROUTINES.md) §11): a vendor
of the `honey` counter in `data/market.json` (honey, honey bread, honey milk and a few hives; buys honey, blossoms and
flower seeds) who stands at the apiary by day. It is the one profession without a post block and without a building:
a hive placed at a base hires nobody — the owner's hives there are the base gardener's (above).

The village's hives are cells of the settlement layout: stamped once, never a player's edit, and protected by the
settlement rule like the houses. A visitor's mine attempt is refused before the harvest in a guarded village; in an
open settlement anyone may harvest them, and the emptied hive fills again by the rules above.
