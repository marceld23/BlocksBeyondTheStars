# Station & Settlement Editors + Template World-Gen — Analysis & Plan

Status (2026-06-19): **IMPLEMENTED** (the "nothing implemented yet" header is obsolete — P1–P4 and the P5
procedural-enrichment slices in §3 are all shipped; server/shared tests green, client editors need a Unity
build to verify). Requested: build a **space-station editor** and a **town/village editor** (like the ship
editor), then make world generation pick from **lists of hand-designed station/village/town types** *in
addition to* procedural generation.

> **Update (2026-08-30, #1395 / #1398 / #1399):** LOAD now offers the shipped templates (from the loaded
> content) and the user-content templates as starting points, via the shared `EditorLoadPicker`. A shipped
> template loads as a **copy** (`<key>_2`): user-content templates are *added* to the pool (`ContentLoader`
> `AddRange`), never merged over a built-in, so a save under the original key would only clone it — and
> pinned worlds (#1115) keep the original by key anyway. The palettes gained the marker ids the shipped
> templates use (`npc`, `greenhouse`, `chest`, `data_terminal`); the settlement form carries `planetTypes`;
> `tools/merge_structure.py` preserves `legacyPool` / `planetTypes` on a re-merge.
>
> **Update (2026-08-30, #1400–#1402):** the editor renders real block textures (`EditorVoxelChunkView` writes
> atlas uvs + a per-vertex sample weight; `VertexColorOpaque` samples an optional `_MainTex`), offers the
> `colossal` station tier with a "procedural: …" size line from the generators' `Layout()` tables, and has a
> **Generate** button that runs `StationGenerator` / `SettlementGenerator` on the client for the chosen tier +
> seed and loads the result as editable cells — the intended way to author city / huge / colossal templates.

> **Update (2026-06-27) — large builds.** The structure editor's build volume is now **128×128×128**
> (`StructureEditor.MaxW/MaxH/MaxL`; the ship editor is 48×32×48). To keep large builds editable the editors
> render the placed cells as a chunked combined mesh with face culling (`EditorVoxelChunkView`) instead of one
> GameObject per cell. The settlement **placement** allocator scales with the footprint: the flatness
> tolerance grows with build size, the wet/flatness gates sample a denser grid, large footprints are excluded
> from floating-island seating, and the terrain carve is bounded to the actual relief height (so a 128-tall
> tower no longer carves a 2M-block column). Settlements also get a **stepped support plinth**: the flat floor
> stays level at `gy`, but each column is filled solid down to the natural surface (deep downhill, shallow
> uphill, depth-capped), so a big build on a slope meets the ground all the way round instead of a flat slab
> floating over a dip — a real multi-level foundation. Space stations live in void worlds, so they have no
> placement gate. There is no size cap in the data model or merge tools — the editor bound is the only limit.

What shipped differs from the design below in two notable ways:
- **One editor, two modes — not two editors.** Both the station and the settlement editor are the single
  `client/.../StructureEditor.cs` (`Mode.Station` / `Mode.Settlement`); the menu exposes both entries
  (`AppShell.OpenStationEditor` / `OpenSettlementEditor` → one `StructureEditor`). The `StationEditor` /
  `SettlementEditor` class names and the `StructureEditorCore` extraction in §2.2/§4 were **not** built as
  named here. What the ship and structure editors share — camera, floor and sun, cell picking, room bounds,
  brush tile, right panel, bottom hint, hex/slug helpers and the palette panel — lives in the static helpers
  `EditorSceneKit` / `EditorPaletteKit` (#2906), which both editors call; there is no common base class.
- **`StructureTemplate`, not `StationLayout`/`SettlementLayout`.** The shared model that shipped is a single
  `StructureTemplate` (`Key, Name, Tier, Kind, W/H/L, Cells[{X,Y,Z,Kind,Id,Tint,Glow,Shape}]`) with `Pack`
  + `Weight`, loaded by `ContentLoader` from `data/station_templates.json` / `data/settlement_templates.json`
  (both now shipped, non-empty) + a writable `usercontent/` folder; pools are tier-keyed and the placers
  call `GameContent.PickStationTemplate` / `PickSettlementTemplate`. The `LayoutCell`/`LayoutMarker`/
  `StationLayout`/`SettlementLayout` names + `TemplateStamp` helper in §2 are NOT the shipped shape.

For the authoritative, up-to-date account of the shipped pipeline (runtime user-content ingestion, tier-aware
weighted pack-filtered selection, the per-world structure picker, the editor dye/glow/shape/orient palette
upgrade, and dev-editor signposting) see
[EDITORS_WORLDGEN_AND_DEV_LABELLING_ANALYSIS.md](EDITORS_WORLDGEN_AND_DEV_LABELLING_ANALYSIS.md). This
document is retained as the original analysis (including the §1b size/variety assessment and the §3 P5
enrichment record, which IS accurate). Builds directly on the
[ship-type editor](SHIP_TYPE_EDITOR.md) (same editor → export → merge → stamp pattern).

---

## 1. What exists today (analysis)

Both structures are **procedurally generated voxel grids** stamped into the world, with interaction
markers — the same shape the editors must produce.

### Space stations
- [`StationGenerator`](../../src/BlocksBeyondTheStars.WorldGeneration/StationGenerator.cs) →
  `StationStructure` (`Width/Height/Length`, a flat `ushort[]` block grid, `SizeTier`,
  `IReadOnlyList<StationMarker>` and `StationModule`s).
- Built from a **seed + size tier** by laying out **module rooms** (`hub / hangar / market / mission /
  medbay / quarters / corridor`) on a 3D module grid via a seeded random walk; each module is a hollow
  `iron_wall` room; module count/types scale small→huge. Markers = vendor / mission board / heal-tank /
  hangar interaction points.
- Placed by [`GameServerSpaceStations.cs`](../../src/BlocksBeyondTheStars.GameServer/GameServerSpaceStations.cs):
  **`StationGenerator.Generate(station.SizeTier, sSeed, _content)`** → stamped into a space instance;
  markers drive vendors/boards; NPCs spawned separately (`SpawnStationNpcs`).

### Settlements (villages / towns)
- [`SettlementGenerator`](../../src/BlocksBeyondTheStars.WorldGeneration/SettlementGenerator.cs) →
  `SettlementStructure` (`Width/Height/Length`, `ushort[]`, `Tier` = `village|town`, `Ruined`,
  `Inhabitant` = `human|alien`, `SettlementMarker`s, `BuildingCount`).
- Built from a **seed** by laying **buildings on plots** (8-stride grid, 6×6 footprint): villages are
  single-storey in the **biome's surface material**, towns multi-storey iron/glass; one building hosts a
  vendor + mission board. Markers = vendor / mission_board / npc / loot.
- Placed by [`GameServerSettlements.cs`](../../src/BlocksBeyondTheStars.GameServer/GameServerSettlements.cs):
  **`SettlementGenerator.Generate(tier, ruined, sSeed, surface, _content)`** → stamped onto terrain.

### The ship-editor pattern we reuse
- `ShipLayout` (voxel cells: `Kind` block/station/element + `Id`) in Shared; loaded from
  `data/ship_layouts/*.json` by `ContentLoader`; `GameContent.GetShipLayout`.
- `ShipEditor.cs`: free-fly build room, palette, metadata panel, **Export** bundle to
  `persistentDataPath/ship_exports/<key>/{ship.json, layout.json}`.
- `tools/merge_ship.py` folds a bundle into `data/`; `StampShipLayout` stamps the real shape.

**Key insight:** stations and settlements already *are* voxel grids + markers. A hand-designed
station/settlement is just an authored grid + markers — exactly what an editor produces, and trivially
stampable next to the procedural path.

---

## 1b. Current procedural output — size & variety assessment

Measured from the generators (block units).

### Settlement size
`Plot = 8`, `Building = 6×6`, `FloorH = 4`. `Layout(tier)`:
| Tier | Plots | Floors | Footprint (W×L) | Height | Buildings |
|---|---|---|---|---|---|
| village | 2×2 | 1 | **17×17** | 5 | ≤4 (plots 2+ skipped with 18 % each → usually 3–4; plots 0/1 = vendor + mission board are never skipped, #1199) |
| town | 3×3 | 2 | **25×25** | 9 | ≤9 |

So a village is a tiny 17×17 hamlet of 3–4 huts; a town a 25×25 block of up to nine 2-storey boxes.
**Only two sizes exist**, and every instance of a tier has the **same footprint** (no size variation
between worlds).

### Settlement variety — **LOW**
- **All buildings are identical**: one `StampBuilding` makes a hollow 6×6 box, window band at `y%4==2`,
  one door in the −Z wall, a corner ladder if multi-storey. No variation in footprint, height, **roof**
  (always flat/open-topped), shape, or per-building material.
- Material is uniform per tier: village = the **biome surface block** (one material), town = iron/glass.
- The only randomness: a village's 18 % plot-skip (an open square; never the vendor/board plots), inhabitant human/alien (affects NPCs
  only, **not looks**), and the ruined decay pass (35% block removal + a little flora).
- No streets/paths, plaza, well, walls/palisade, fences, lamps, market stalls, signage, gardens,
  chimneys, or landmark building. Alien vs human settlements look **identical**.

### Station size
Room `7×6×7`, shared walls. `Layout(sizeTier)`:
| Tier | Modules | Floors |
|---|---|---|
| small | 3 | 1 |
| medium | 5 | 1 |
| large | 9 | 2 |
| huge | 14 | 3 |
Footprint depends on the random walk (e.g. small ≈ 13–19 wide; huge sprawls over 3 floors).

### Station variety — **MEDIUM (silhouette only)**
- The random-walk module layout gives **genuinely different exterior shapes** per seed — the strongest
  variety in the game's structures today.
- But **every module is the same hollow 7×6×7 shell** with one glass viewport band; the module *type*
  (hub/hangar/market/medbay/quarters/corridor) only changes the **marker**, never the interior or shape.
- **Profession markers (2026-09):** both palettes offer `doctor`, `grocer`, `arms_dealer`, `sage`, `tamer`, `blockfarmer`,
  `streamer` and `reporter` (`NpcProfessions`); a settlement template's room around one is furnished to fit, and the
  "use as" stepper offers the matching building functions (`clinic` … `newsroom`). The station editor's function list has
  `clinic, shop, armory, library, studio, newsroom` too (`StructureRoles.StationFunctions`, labels `ui.function.*`); a
  station module with a `cabin` marker docks on the hall deck only. See NPC_ROUTINES.md §11.
  Interiors are **empty** (no counters, tanks, bunks, consoles, props). The exterior has no antennae,
  solar panels, docking arms, or tubes — just stacked boxes.

### Can it be improved? — **yes, substantially.** Two complementary levers:
1. **Hand-designed templates (this plan's editors)** — the biggest, most direct win: drop authored,
   characterful stations/villages/towns into the world via the pools (§2.3). Memorable landmarks among
   the procedural filler, at zero generator risk.
2. **Procedural enrichment** (a separate pass; tracked here so it isn't forgotten):
   - **Settlements:** vary building footprint (4×4..8×8), height (1–3 storeys, even some village
     two-storeys), **roofs** (flat/pitched/domed), and per-building material; add a **central feature**
     (well / campfire / plaza / statue), **paths** between plots, a **perimeter wall/palisade** on some,
     **lamps**, **market stalls**, fences, gardens/flora; **theme by inhabitant** (alien = organic,
     non-grid, alien blocks; human = rectilinear) and by biome; add more size tiers
     (**hamlet → village → town → city**) with per-instance size variation.
   - **Stations:** **type-specific interiors** (market counters, medbay heal tanks, quarters bunks, hub
     control consoles, a docked shuttle in the hangar); **module shape variety** (long corridors, round
     observation domes); **exterior detail** (solar panels, antennae, docking arms, connecting tubes);
     more/with-purpose module types; bigger huge-tier sprawl.

This assessment feeds the phasing: **P1–P3 add the template lever** (highest ratio of variety to risk);
a later **P5 — procedural enrichment** pass tackles lever 2.

---

## 2. Design

### 2.1 Shared layout models (mirror `ShipLayout`)
Add to `BlocksBeyondTheStars.Shared.Definitions`:

```csharp
StationLayout    { Key, Width, Height, Length, SizeTier, List<LayoutCell> Cells, List<LayoutMarker> Markers }
SettlementLayout { Key, Width, Height, Length, Tier ("village"|"town"), string Inhabitant,
                   List<LayoutCell> Cells, List<LayoutMarker> Markers }
LayoutCell   { int X,Y,Z; string Id; }      // Id = block key (iron_wall, glass, light, …, or biome-relative "surface"/"wall")
LayoutMarker { int X,Y,Z; string Type; }    // vendor / mission_board / medbay / hangar / npc / loot …
```

- A `LayoutCell.Id` is a **block key**; settlements may use the sentinel `"surface"`/`"wall"` so a village
  re-tints to the host biome's material at stamp time (keeps the "village in the biome's material" look).
- Loaded by `ContentLoader` from `data/station_layouts/*.json` + `data/settlement_layouts/*.json`;
  exposed via `GameContent.GetStationLayout(key)` / `GetSettlementLayout(key)` (+ pools by tier, §2.3). *(Not built
  this way — see the note at the top: the shipped files are `data/station_templates.json` /
  `data/settlement_templates.json`, the lookups `GameContent.StationTemplateByKey` / `SettlementTemplateByKey` and the
  tier pools `PickStationTemplate` / `PickSettlementTemplate`, all forwarding to `StructureCatalog`.)*

### 2.2 The editors (one reusable core)
The ship editor is ~one self-contained `MonoBehaviour`. Extract its reusable bones into a shared
**`StructureEditorCore`** (free-fly camera, place/remove raycast, `Dictionary<Vector3i,Id>` grid, IMGUI
palette + metadata via `UiScale`, export via `JsonUtility`), then three thin editors configure it with a
palette + metadata fields + export schema:
- **ShipEditor** (exists) — refactor onto the core (optional, low risk to defer).
- **StationEditor** — palette: `iron_wall / glass / light / door / floor` + **markers** vendor / mission
  board / medbay / hangar / quarters; metadata: key, name, **sizeTier**, blueprint/are-spawn weighting.
- **SettlementEditor** — palette: `wall / surface (biome) / glass / roof / door / light` + markers vendor /
  mission_board / npc / loot; metadata: key, name, **tier** (village/town), **inhabitant** (human/alien),
  ruined-allowed flag, spawn weight.

Each **Export** writes `persistentDataPath/<kind>_exports/<key>/{meta.json, layout.json}`.
Movement = free-fly (same as ship editor). The built voxel layout **is** the real structure.

### 2.3 World-gen template integration (the core ask)
Add **template pools** the placers consult *before* falling back to procedural — minimal, surgical:

- `GameContent` builds pools at load: `StationLayoutsByTier[sizeTier]`, `SettlementLayoutsByTier[tier]`
  (each layout carries a spawn `Weight`).
- A small `TemplateStamp` helper turns a `StationLayout`/`SettlementLayout` into the **same**
  `StationStructure`/`SettlementStructure` the generators return (so the placers/markers/NPC code are
  unchanged downstream).
- At the two call sites, gate by a **seed roll** vs a configurable `templateChance` (e.g. 0.5):
  ```csharp
  // GameServerSpaceStations
  var tpl = _content.PickStationLayout(station.SizeTier, sSeed);   // weighted, null if pool empty / roll says procedural
  var structure = tpl != null ? TemplateStamp.Station(tpl, _content)
                              : StationGenerator.Generate(station.SizeTier, sSeed, _content);
  // GameServerSettlements — same shape, keyed by tier + honouring `ruined`
  ```
- Deterministic: the **same world seed → same choice**, so persistence/tests stay stable. Empty pools →
  always procedural (today's behaviour, zero regression).

### 2.4 Merge tooling
`tools/merge_structure.py <kind> <bundle>` (or two thin wrappers) folds a bundle into
`data/{station,settlement}_layouts/<key>.json` + bilingual name placeholders, mirroring `merge_ship.py`.

---

## 3. Phasing

- **P1 — models + load + template stamp + integration (highest value, no editor yet):**
  `StationLayout`/`SettlementLayout` + `ContentLoader` + `GameContent` pools + `TemplateStamp` +
  the two call-site gates + `merge_structure.py`. Ship a **sample hand-authored JSON** for each so the
  pools are non-empty and tests cover "a template world-gen picks the template, markers intact."
- **P2 — StationEditor** (palette + markers + metadata + export), main-menu entry + locale.
- **P3 — SettlementEditor** (village/town, inhabitant, biome-relative cells), main-menu entry + locale.
- **P4 — polish:** extract `StructureEditorCore` (refactor ShipEditor onto it), undo, mirror, a 3D
  preview, per-pool spawn-weight tuning, `templateChance` as a server rule.
- **P5 — procedural enrichment (separate from the editors; lever 2 from §1b):** lift the *procedural*
  generators. Independent of P1–P4; run in slices, each updating the stamp tests.
  - **DONE (slice 1):** settlements — per-instance size jitter (towns 3–4 plots, 2–3 storeys), per-building
    footprint/height/**roof** (flat parapet / pitched)/door-side/accent-band variety, a **central feature**
    (well / monument / garden plaza), **street paths**, lamp posts + gardens by doors, an optional
    **perimeter fence**, and **alien theming** (alien materials + denser growth). Stations — **type-specific
    interiors** (hub consoles, market counter, medbay heal tank, quarters bunks, hangar crates, corridor
    guide lights) + corner ceiling lights in every room.
  - **DONE (slice 2):** station **exterior detail** — a reserved hull margin + solar-panel wings on
    exposed faces, roof antennae with beacon tips, and a stepped **command dome** on the hub. Settlements
    gained **four size tiers** (hamlet → village → town → city) chosen weighted at the placement site,
    with tier-fitting name suffixes.
  - **DONE (slice 3):** station **module shapes** — round command hub, ~35% octagonal "round" modules
    (chamfered corners), glass **observation domes** on round tops, **connector conduits** along the
    roofs between adjacent top modules. Settlements got **biome theming** — biome-specific garden flora
    (cactus/frostflower/mushroom/fern/emberbloom; alien = crystal), biome-ground paths (sand/ice), and
    flat adobe roofs on desert worlds.
  - **Dropped:** genuinely different module *footprints* (long corridors) would need the shared-wall grid
    to flex — decided against (higher risk, low marginal payoff; the shape/greeble work above covers the
    visible variety). **P5 is complete.**

P1 delivers the requested **"world-gen picks from a list of hand-designed types in addition to
procedural"** even before the editors exist (author a couple of templates by hand / via the ship-editor-
style export). The editors (P2/P3) then make authoring them in-game easy.

---

## 3b. Building modules + procedural interiors (#1826 / #1827 / #1828, 2026-09-13)

A settlement template has two uses, selected by `StructureTemplate.Role` (`role` in the JSON, the editor's
**Use as** stepper, carried by `tools/merge_structure.py`):

| role | used by | envelope | markers it should carry |
|---|---|---|---|
| `""` (whole, default) | `PickSettlementTemplate` — the whole settlement, pinned per world (#1115) | — | as before |
| `house` / `market` / `board` / `greenhouse` | `SettlementGenerator.Generate(..., modules, chance)` — one plot of that role | `PlotModuleEnvelope(tier)`: 6 × (storeys·4 + 3) × 6 | `npc` / `vendor` / `mission_board` (+ `greenhouse`), `door_*`, `room` |
| `city_housing` / `city_market` / `city_hall` / `city_garden` / `city_tower` | `CityGenerator.Generate(..., modules, chance)` — one district | 32 × 19 × 32, tier `metropolis` | what the district needs |

- Style match: a plot module's tier picks the settlements it may enter (`hamlet`/`village` → village-style,
  `town`/`city` → town-style, `StructureRoles.IsTownStyleTier`). Pack + `planetTypes` filter like whole
  templates (`GameContent.SettlementModulesFor`). Modules are excluded from the whole-template pools
  (`GroupByTier` skips them), so a module never becomes a settlement on its own.
- The pick is a **hash** (`SettlementGenerator.PickModule`: `module:{tier}:{seed}:{plot}` → chance, then a
  weighted pick), never an rng draw — every plot / district that stays procedural is byte-identical with or
  without modules (`SettlementModuleTests.Plots_ThatStayProcedural_AreByteIdentical…`). The module is stamped
  centred in its plot (`StampModule`); a missing role marker is added in the first free cell over the centre
  column (`FreeCellAbove`), doors come only from the module's door markers.
- The chance roll is the **mixed** hash `StableHashing.Unit(key)` (#2690; the city's key is
  `citymodule:{seed}:{gx}:{gz}`). The historical roll — the low 24 bits of the raw `WorldGenerator.StableHash` — let
  neighbouring plots decide alike (83–92 % of the settlements took a module on every plot or on none, a city's
  district column always decided the same), because the plot index or the district's row ends the key. It survives
  only behind `legacyModuleRoll`, for a record from before #1872 (`Modules ≥ 1`, no `Composition`) that freezes the
  picks its blocks were stamped with (`GameServer.UsesLegacyModuleRoll`). A pinned composition replays without
  rolling. The weighted pick among the candidates (`…:pick`) is unchanged.
- The per-plot chance is `WorldDescription.SettlementTemplateUse.Probability()` (Rare 15 % by default; Off
  disables whole templates and modules). `StructurePlacementRecord.Modules` gates it per instance: a fresh stamp
  writes 1, records from older saves and legacy re-derives stay 0 — an existing world's layout never changes.
- **Interiors** (`RoomFurnisher`): every storey of a procedural building (`StampBuilding` with a palette + cell
  sink) and every authored floor under a `room` marker (`FurnishAuthoredRooms`: flood fill capped at 256
  cells, every other marker cell and the lane in front of each door reserved, role from the marker found
  inside) gets wall-hugging pieces — bed, table + chair (#805 shapes on the style's material), storage,
  plant, light, market counter, terminal — from a hash-seeded `Random` of its own; nothing is written into a
  deck row, the resident's cell, the door lane or the ladder corner. Palettes: village (wood/stone/torch),
  town (steel/crate/light), alien (iron/data cache). The G.D.S. houses light from the deck, so `CeilingLit`
  skips the floor lamp there.
- Shipped examples (`tools/gen_settlement_modules.py` → `data/settlement_templates.json`): `timber_cottage`
  (house, village, 6 × 7 × 6) and `iron_flat` (house, town, 6 × 9 × 6, two storeys, deck lights).

## 3c. Structure kits — modules that dock, kits that compose (#1873–#1876, 2026-09-13)

A template is either **complete** (rolled as one piece, as before) or a **module** of a **kit**:

| field | on | meaning |
|---|---|---|
| `kit` | template | the kit key every segment that fits together shares (`station_small_1`); a kit may also borrow a module of another kit by key |
| `function` | template | what the module is for — stations: `hub corridor cabins canteen bar market mission medbay hydro storage hangar room` (`StructureRoles.StationFunctions`); settlements: the plot roles; cities: `city_*`. Empty falls back to `role` |
| `pinOnly` | template | never rolled for a new structure; stays for the worlds that pinned it (the four original station templates) |
| `underground` | whole settlement template, settlement / city kit | #3333 (default `false`): never offered to the surface pools — only the underground stamper (#3334, the buried G.D.S. ruins) seats it, in a cavity carved at depth. See *Underground* below |
| `port` | block cell | `tag[:door]` — `door` (2 × 3 standard), `wide`, `ladder` (floor / ceiling) or any word; door option `slide` (default), `energy`, `hinge`, `open`. The wall block stays: it is the seal while nothing docks, and it is cut when a module docks |

**Kits** live in `data/structure_kits.json` and `usercontent/structure_kits/<key>.json` (`StructureKit`): `key`, `name`,
`kind` (`station` | `settlement` | `city`), `tier`, `pack`, `weight`, `planetTypes`, `modulesMin/Max`, `start`
(stations), `maxExtent`, `solarWings` / `antennas` / `domes` (stations, #1918; 0 = none),
`entries[] = { module, min, max, required, weight, rotate }`, and the grid: settlements
`colsMin/Max`, `rowsMin/Max`, `plotStride`, `building`, `storeys`, `modulesOnly`; cities `grid`, `districtSize`,
`street`, `height`, `roleMap` (one string per row, letters `P O M H G T R`), and `underground` (settlement / city kits,
#3333). `GameContent.SetStructureKits` validates (unknown module keys are dropped with a warning; a station kit needs an
entry) and `KitsFor(kind, tier, packs, planet)` returns them in pool order.

**Underground (#3333).** A settlement or city kit, or a WHOLE settlement template, may carry `underground: true`. Such a
kit or template is never drawn for the surface; only the underground stamper (#3334) composes / seats it, through
`GameContent.UndergroundKitsFor(packs, planet)` and `UndergroundTemplatesFor(packs, planet)` (not pin-only, pack- and
planet-filtered — an empty `planetTypes` = every world — in pool order; templates of every tier). What the flag keeps out:

| surface pool | rule |
|---|---|
| `KitsFor` (settlement and city kits, the city world's kit draw) | skips `StructureCatalog.IsUndergroundKit` |
| `CompleteTemplatesFor`, `PickSettlementTemplate` / `PickStationTemplate` (fresh structures) | skip a flagged template. A **legacy replay** (`legacyOnly`) still sees it — it reproduces what already stands, like `pinOnly` |
| `SettlementModulesFor` (the per-plot / per-district module pool) | skips an underground module (`IsUndergroundModule`): one flagged itself, or one whose home `kit` is an underground kit. A surface module an underground kit merely *borrows* by key stays a surface module |

Key lookups are untouched: `SettlementTemplateByKey` (pinned replays), `TemplateByKey` and the kit entries still resolve an
underground template or module. A **station** cannot be underground (it hangs in space): `SetStructureKits` and
`SetStructureTemplates` (both take the loader's warn callback) report a flagged station kit / station template and clear
the flag, so it stays a surface kit / template. Modules carry no editor toggle — a module is underground through its kit;
an author who wants one module kept out of the surface pool on its own may still write `"underground": true` into its
JSON.

**Ports** (`StructurePorts`): the tagged cells of one outer face, grouped into filled rectangles; the cell behind every
port cell must be air; a port on a corner or on a marker is an error. Two ports dock when tag and rectangle are equal
and the faces are opposite. **Seal** (`StructureSeal.FindLeaks`): a flood fill through air from every marker and every
port's inner cell must never reach the bounding box — the leak cells are returned for the editor. **Rotation**
(`TemplateTransform.RotateY`): cells, shape yaw + up-face, markers and ports turn together.

**Station composer** (`StationKitComposer`): the start module at the origin, then the required entries' minimum copies
(kit order), then weighted draws up to the target count; every module tries every open port × its ports × 4 rotations
(unless `rotate: false`) in a hash-shuffled order and takes the first fit (compatible ports, adjacent walls, no
bounding-box overlap, inside `maxExtent`); a required module that never fits restarts with the next hash lane (8
attempts), then the composer fails and the server uses the procedural generator. Baking opens both port walls of a
joint (a two-deep doorway with a `door_<option>` marker, a ladder column for vertical joints), joins ports that happen
to coincide, furnishes `room` / `cabin` markers by function (`RoomFurnisher.Style.Station`) and emits `lounge`
markers in canteens and bars. The composition (module, origin, turns) is pinned in `WorldMetadata.StationKits` and
`StationTemplates[id] = "kit:<key>"`; `Replay` bakes it without the kit. Selection for a FRESH station: one joint table
of complete templates (non-pinOnly) and kits of the tier, drawn by weight; `StationTemplateUse = Off` keeps the
procedural generator.

**Exterior detail (#1918)** (`StationKitExterior`): a kit's `solarWings`, `antennas` and `domes` are copied into the
composition and pinned in `StationKitRecord.Exterior`. A composition with detail bakes with a free margin of
`MarginXZ = 3` blocks around the modules and `MarginTop = 3` above them (the composer places the modules inside
`maxExtent − 6`, so the whole station stays within the extent). After furnishing, candidates are drawn from an rng seeded
by `kitexterior:<kit>:<seed>`: **solar wings** — a flat 3-deep wing (carbon strut row, glass cells tinted
`SolarTint`, a carbon frame every third cell) on a module's side wall, at the highest row that is solid all along (no
window, no doorway) with free space in front; **domes** — three stepped rings on a free roof (5 × 5 at least), the start
module first as a solid hull cupola, the others glass; **antennas** — a two-carbon-plus-light mast on a free roof corner
(roofs with a dome excluded). Nothing is placed inside a module's box or in the corridor in front of a force-field wall
(the hangar mouth) out to the structure's edge. The pieces depend only on the pinned composition, so `Replay` bakes the
same station. A kit station pinned before #1918 (`Exterior` null) gets its kit's current counts on its first replay; its
modules then bake `MarginXZ` further in, `StationStructure.ModuleShift` reports that shift, and the server stamps the
structure that much further out (`BoardableStation.Origin`), so every module, marker, door and crate keeps its world cell.

**Door lanes (#1901)** — one rule for every composer (`RoomFurnisher.DoorLaneAt`): a door marker (set at the doorway's
floor or up to two cells above it) is probed like the server hangs the door — the jamb beside it gives the wall axis, the
air run along the wall (≤ 3 each way) the gap, and the doorway extends across while its jambs continue (a kit joint is two
deep). `Gap` = the doorway cells (a flood fill reads them as the closed door, so the cabins off one corridor are separate
rooms); `Clear` = the doorway plus two rows on each side across the full gap width, a side ending at the grid edge or at a
three-high wall; `Keep` = `Clear` plus the first row's two corners. No furniture goes on `Keep` (`StationKitComposer.Bake`,
`FurnishAuthoredRooms` for settlements, cities and the editor preview; the station's fallback vendor / mission board
markers skip it too), and `Clear` must be air at foot and head height — at foot height a stair, ramp or floor plate still
passes (`RoomFurnisher.BlockedDoorLanes`: tested for every shipped template, every station kit, the modular settlement
kits and the G.D.S. city). A settlement's perimeter fence, garden flora and lamp posts step out of the lanes afterwards
(`ClearDecorationFromDoorLanes`), and a module's lamp post stands one step past its real door gap (`LampBesideDoor`). The
legacy procedural houses (template use Off) keep their own one-row door reservation. Existing kit stations: the stamp only
writes non-air cells, so `StationKitRecord.Revision` (0 in older saves) makes the next stamp remove — once — every station
furnishing piece (`RoomFurnisher.IsFurnishingPiece`: never a bed, light, wall, door or ladder) standing where the current
bake leaves air, skipping cells a player edited last and crates that hold a container.

**Settlement and city kits**: `SettlementLayoutSpec.FromKit` / `CityLayoutSpec.FromKit` shape the grid (pinned in
`StructurePlacementRecord.KitLayout`), `SettlementGenerator.AssignKitModules` fills the plots / districts — required
entries first onto the first free slot of the matching role, then weighted draws until `max` — and the per-slot picks are
pinned in `Composition` (`Modules = 2`, `Kit`). Replays read the record only, so a changed or deleted kit never morphs a
stamped settlement. Selection mirrors the stations (joint table via `RngFor(instSeed, "kitpick")`; the legacy roll on the
per-instance stream is still drawn so `ruined` / `island` never shift). Shipped: `tools/gen_station_modules.py`
(43 station modules, 5 station kits) and `tools/gen_settlement_modules.py` (the default settlement kits + the G.D.S.
city kit).

**The Earth city kit (#3983).** `city_earth_1` (pin-only, `planetTypes: [sol_earth]`) composes all nine metropolises of
Earth; `tools/gen_earth_city_modules.py` builds its fourteen district modules (pin-only, Earth-only): the landing plaza, two
market halls, the notice house, the inn and the workshop (function `city_hall`), three sizes of high-rise (glass curtain walls,
a light in every ceiling, roof gardens and masts — the large ones `city_tower`), a housing block, two parks and a quay. Two
district functions are new — `city_plaza` (map letter `P`: only a kit with a plaza module fills it, so every G.D.S. city keeps
its procedural plaza) and `city_quay` (`Q`) — and a metropolis's district map knows `L` (a landmark square: paving only) and
`S` (the rail hall's free square: paving and lamps), see [MAP_PLANETS.md](MAP_PLANETS.md) §8. The cities differ by their
palettes (the place's token → block and dye), not by kits. A world of terrain generation 52 composes them from
`city_earth_2` instead (#4220): the same fourteen entries plus three districts as random draws — the civic square
(`city_garden`), the pharmacy (`city_housing`) and the tuning garage (`city_tower`), see
[CITY_BUILDINGS.md](CITY_BUILDINGS.md) §7.

**Planned kits (#3602, generation 41).** A settlement kit's `layout` picks the composer: `""` the plot grid above, `grid`
a grown grid, `grown` road first (`forms`: street, green, round, cluster, cross, bank). `mainStreet`, `spacing` (largest
setback), `extent` (box side, 0 = by tier) and `flat` shape a planned layout; its entries are drawn like a station kit's
(required first, then by weight to a tier count; a school, a fire station and a scrapyard come on top — their weight is a chance
in per cent, and `required` or a `min` makes them certain) and placed along the roads by function — `StructureRoles.Ring`: market,
board and tavern at the plaza, fields, gardens, pens, greenhouses, stables and quarries at the edge. A module is turned so
its door faces its road; a module without a door names the road side with the `entrance` marker (a door or entrance on −Z
is the default front). `minTerrainGeneration` keeps a kit out of older worlds' fresh draws. A city kit with `grown` gets an
irregular outline (district map letter `.`), shifted rows, the wall along the outline and suburbs from `suburbKit`. Farm
modules and the planned kits come from `tools/gen_grown_settlement_modules.py`. The editor: the kit panel's *Layout*
stepper (its rows follow the layout), a clickable district map, the function pick list, and the `settlement` source's
`relief` / `form` preview parameters. Details in [WORLD_GENERATION.md](WORLD_GENERATION.md) §56.

**Lively places (generation 46).** A planned kit carries four more fields, read only by a plan of revision 2:
`dressing` (how richly the bake furnishes the place: 0 = the default 3, 1 none … 4 rich), `palette` (the place's colour: a
hex colour, `none`, or empty = one of ten by the seed), `noMirror` (no lot is mirrored) and `noLandmark` (the plan gets
none). `maxTerrainGeneration` is the upper bound of a kit's regular draw (the sixteen kits from before carry 45; a newer
world still builds about one settlement in twenty from them — they are not dead content); a station
kit's `purposes` name the purposes it is made for (trade, mining, research — empty = a station without one). The kit
panel shows *Dressing*, *Colour*, **☐ No mirroring** and **☐ No landmark** under a planned layout's rows and the three
purpose toggles under a station kit's exterior row, and carries the generation bounds unchanged — a kit saved in the
editor keeps every one of them. The modules of a lively place come from `tools/gen_lively_settlement_modules.py` (compact
bodies, expanded at load); the station rooms and kits made for a purpose — fifteen kits, forty rooms — from
`tools/gen_station_purpose_modules.py` (it copies the classic kit of a tier out of `data/structure_kits.json` and adds
the purpose's rooms, so it never rewrites a classic kit), and the training rooms with their twelve kits from
`tools/gen_station_training_room.py` (run it after the former, whose kits it copies). A station template's **`training`**
marker is the post of a harmless training Guardian ([GUARDIAN_VARIANTS.md](GUARDIAN_VARIANTS.md) §5); it works in
every inhabited station built from such a template, whatever the world's generation. Details in [LIVELY_PLACES.md](LIVELY_PLACES.md).

**Settlement modules (#1885–#1890).** Fields `style` (`""` | `alien`) and the plot functions `tavern` / `workshop`
(house slots; markers `tavern` / `workshop` name the room's furniture and the keeper's post). Block cells may carry a
material token (`@wall @accent @roof @floor @path`, `MaterialTokens`) instead of a block key — resolved at stamp time
(`ModuleMaterials`). Shipped modules follow the conventions in `tools/settlement_module_shapes.py`: entrance on −Z,
2-wide × 3-tall doorways with a door marker, storeys of four joined by a staircase along the west wall, a `room` marker in
every room and a bed in every building people live in; interior doorways carry door markers (they separate rooms for the
furnisher). The editor's town palette has the token section, the *Built for* stepper replaces the port-door stepper in
the village editor, *Kits…* sits on the *Use as* row and the kit panel's module rows have a picker (`OpenPicker`, fed with
the editor's module pool).

**Editor (#1877)** (`StructureEditor.cs`, `KitEditorPanel.cs`): *Use as* toggles whole structure / kit module in both
editors; module mode shows the kit field (+ **Kits…**), the function stepper (`StructureRoles.StationFunctions`, or the
plot / district roles — a known role is mirrored into `role` so the legacy per-plot composer still finds the module),
the port-door stepper (`StructurePorts.DoorOptions`), **Check seal** and **Assemble**. Port brushes are palette entries of
kind `port` (`door`, `wide`, `ladder`): left-click writes `tag[:door]` into `CellData.Port` of the hit block,
middle-click clears it; ports render cyan-tinted. Export builds a `StructureTemplate` from the room and refuses port
errors (`StructurePorts.Validate`), — station modules only — leaks (`StructureSeal.FindLeaks`, painted red) and, in both
editors, a block in a door lane (`RoomFurnisher.BlockedDoorLanes`, painted red; **Check seal** reports it too); cells
carry `port`, meta and template JSON carry `kit` / `function`. The kit panel lists shipped kits of the editor's kinds
(`station`, or `settlement` + `city`) overlaid by `usercontent/structure_kits/*.json`, edits every `StructureKit` field
(station kits: *Solar wings*, *Antennas*, *Domes* — #1920) and the entries table, and saves the user file plus
`<kind>_exports/<key>/kit.json`. **Assemble** (keeping a station's tints and shapes, so the solar cells show blue) composes the named
kit with the current seed (`StationKitComposer.Compose`, `SettlementGenerator.Generate` with `SettlementLayoutSpec.FromKit`,
`CityGenerator.Generate` with `CityLayoutSpec.FromKit`) over the shipped pool plus the user's template files and loads
the result as a whole structure. `tools/merge_structure.py` merges `kit.json` into `data/structure_kits.json` (defaults
stripped) and keeps `kit`, `function` and non-empty `port` fields.

*Underground toggles (#3333):* the kit panel shows **☐ Underground** (`ui.kit.underground`) beside the planet types of a
settlement or city kit (a station kit has none; Save clears the flag on a station kit), stored as `underground` in
`KitJson` → the user kit file and `kit.json`. The village editor's whole-structure form shows **☐ Underground (never on the
surface)** (`ui.struct.underground`) under the planet types — not in module mode (a module follows its kit) and not in
the station editor (stations hang in space); `MetaJson` / `TemplateJson` carry it into `structure.json`, the user
template file and the submission, and LOAD reads it back from all three sources (built-in, user file, export bundle).
`tools/merge_structure.py` writes `underground` when true and strips it when false — on a template re-merge a bundle
without the field keeps the pool's value, and a kit re-merge keeps every field of the existing entry the bundle does not
carry at all (`underground` from an older editor, `pinOnly`).

**Pre-built circuits (#2260, 2026-10-04).** A template cell may carry Crystal Net settings: `mode`, `config`
(`key=value;…`, e.g. `period=2;count=4`, `on=3;off=12`, `len=6`, `yaw=5`) and `label` (`TemplateCell.Mode` /
`Config` / `Label`, JSON `mode` / `config` / `label`). World-gen turns them into `crystal` markers that become
**world circuits** (owner `@world`: anyone uses them, only an admin re-wires them — see
[CRYSTAL_NET.md](CRYSTAL_NET.md) §17.6). In the editor:

- **Device tool** — the palette entry *Device settings* (kind `device`, in the markers group of both editors). A
  click on a placed Crystal Net device opens `EditorDevicePanel`: the mode picker (a switch: OFF / ON), the
  **direction** of a directional device (its brush-turn front, or `yaw=` 0..3, up, down), the **name** and the raw
  **settings line**. *Apply* writes the cell and remembers the settings for that block: the next one placed comes out
  alike. A conduit and a passive port (a lamp, a fire …) carry no settings (the status line says so).
- **Placement** — a block with a front placed as a cube stores the front the brush turn gives it
  (`EditorPlacementRules.TryPlaceBlock(..., facing)`), so a pre-built logic block points where its picture points; a
  trapdoor is placed as the closed hatch at the top of its cell, as the server places it.
- **Import** — a generated or assembled structure's `crystal` markers go back onto their block cells
  (`TakeDeviceMarker`), never into the marker palette.
- **Export validation** — settings travel only on blocks that carry them, the mode is clamped to the device's range
  and `|` (the marker data separator) is stripped.

The shipped demo circuits come from the generators: `tools/gen_station_modules.py` (`hall_light_switch`: a switch ON
beside the arrival hall's door, conduits up the wall and along the ceiling edge to two ceiling lamps) and
`tools/gen_settlement_modules.py` (the iron flat's light switch).

## 3d. Landmarks — a third use (#3491–#3493, 2026-11-11)

The village editor's **Use as** has a third value beside *Whole structure* and *Kit module*: **Landmark** — one giant building
that the landmark stamper seats on a planet on its own ([LANDMARKS.md](LANDMARKS.md)). What the editor adds for it
(`StructureEditor.Landmark.cs`, `EditorMarkerPanel.cs`):

- **Room.** The village editor's room is `LandmarkRules.MaxSize` = 256 blocks a side (a station keeps 128).
- **Form.** Ruin or as built, the ruin profile and strength, the conditions (*only on planets with air*, *only on
  inhabited planets*), the ground row, *inhabited* (protected, only when it is no ruin) and the name's locale key.
- **Ruin preview.** *Show as a ruin* builds the template from the room and runs `LandmarkGenerator.Build(…, ruin: true)`
  with the preview seed — the server's own pass — then shows the result in place of the design; *Back to the design*
  restores it, *Reroll* shows the next ruin. While the preview shows, placing, removing and saving are refused.
- **Tools** (palette, markers group): **Keep** toggles the keep flag of a block (drawn green; the ruin pass leaves it
  standing), **Cavity** places a cavity cell (pale blue; "this cell is air" below the ground row), **Marker settings**
  opens the panel for a chest, vendor, sound or den marker; the **Sound** and **Animal den** markers.
- **Save.** One compact file (`TemplateBody.Compact`, written with `JsonUtility`) to
  `usercontent/landmark_templates/<key>.json` — the content loader reads that folder — and to
  `landmark_exports/<key>/landmark.json` for `tools/merge_structure.py`. LOAD lists the shipped landmarks (as copies) and
  the user's own, marked ♜. A landmark is not submitted through the creation inbox yet.
- **No growth of the big file.** `StructureEditor.cs` only gained hooks (`ToolClick`, `ToolFits`, `MarkedColor`,
  `WithLandmarkTools`, `ExportLandmark`, `AddLandmarkItems`); it is eleven lines shorter than before.

## 3e. Every structure kind (#3523, 2026-11-12)

The editors now reach every kind of the structure pipeline ([STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md)): they generate
from any source, save generator entries, say what happens when a design is stamped and offer only the tools its target
reads. The design's **target** (`StampTarget` in Client.Core: the editor, *Use as*, the underground toggle, a city role, an
entry's pool) drives all of it.

- **Generate from any source** (`StructureEditor.Sources.cs`). *Generate* runs any source of `StructureSources` — the very
  build the server runs for a fresh instance — instead of the two fixed generators. The source picker lists them by where
  they stand (surface, underground, space); one the editor cannot bake says which editor it belongs in (the station editor
  bakes space sources, the village editor surface and underground ones; a ship source is never offered). The form shows the
  source's parameters (`IStructureSource.GetParams`: a number with − / +, a choice, a switch or a text; a `tier` parameter
  starts at the form's size), the **seed** with its reroll and, where the source has an intact form, **as in the world**
  (the generator's own decay at the current terrain generation) against intact. The result loads as editable cells:
  blocks by key with dye, glow and form, markers on the marker palette (a chest's or sound's settings kept), pre-built
  devices on their blocks, cavity cells as cavity. The classic Generate is the `settlement` / `station` source.
- **Generator entries** (`StructureEditor.Entry.cs`). *Use as → Generator entry* turns the form into an entry: the pool
  (the village editor: settlement, underground or landmark; the station editor: station), the source with its parameters and
  the seed. The room shows the source's build with that seed, read-only like a preview; a changed parameter does not
  rebuild it (stepping a number through − / + would rebuild the source and re-frame the camera on every click) — *Update
  the preview* does, and keeps the camera where it is. A landmark entry also shows the landmark conditions (*needs air*,
  *inhabited worlds only*). Save runs the registry's own check (`SourceTemplates.Problem`, so the server never drops it at
  start: an entry builds from its seed and parameters alone — a settlement or city entry without a kit, no `station_kit`,
  a metropolis entry only from the `city` source) and writes the entry to the user-content folder the loader reads for its
  pool (`settlement_templates` — an underground entry flagged —, `station_templates`, `landmark_templates`) plus
  `entry.json` in the export folder (`<kind>_exports/<key>/`, `landmark_exports/<key>/` for a landmark entry). Designs and
  entries share those folders: a save is **refused** when a file of the other kind already holds the key (a design is never
  overwritten by an entry, nor an entry by a design — `UserTemplateFiles` in Client.Core). The fields the form has no row
  for (`pinOnly`, `legacyPool`, the ruin settings, `groundRow`, `protected`, `nameKey`, `requires`) are written back as the
  loaded file had them. LOAD lists the shipped entries (as copies) and the user's own, marked ⚙; an entry whose source is
  unknown here or does not fit its pool says so in the status line and is not saved until a source is picked.
- **The "Stamping…" panel** (`StructureEditor.Stamping.cs`, `StampStepsDescriber` in Client.Core). A collapsible list of the
  stamp-time steps that apply to the target, in the order the server runs them, with this design's values: what builds it
  (an entry's source and weight), seat and foundation, material tokens (what each resolves to for the surface field and
  style), furniture, the quarter turn, the ruin pass (profile and strength), chests one by one (where, chance, contents),
  sounds and dens, residents and posts, keep-clear distances from `data/structure_types.json`. Unity-free, so the headless
  suite pins it against the server's code paths.
- **Previews** (`StructureEditor.Previews.cs`). **Quarter turn** shows the design turned the way the server turns a whole
  settlement template, a landmark or a station module (`TemplateTransform.RotateY`; four turns bring it back).
  **Materials** shows every material token as the block this target resolves it to. **Ruin** — a landmark or a whole
  settlement template — runs the server's own pass with the preview seed (`LandmarkGenerator.Build(…, ruin: true)`, or
  `SettlementGenerator.FromTemplate` with a ruined `TemplateStamp`: masonry, keep cells standing). **As in a new world** (#4820, a
  switch in the plain view under *Show as a ruin*) shows the design, its ruin or an entry's build with the look new worlds lay
  over it, see [STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) §7.1. Previews are read-only: placing, removing and saving are refused
  until *Back to the design* (or until the switch is off).
- **Honest tools** (`StructureStampRules` in Client.Core). The palette shows only what the target reads: the keep tool where a
  ruin pass runs (a whole settlement, a settlement module, a landmark), the cavity tool in a landmark only, marker settings,
  sound and den markers where generation 38 honours them, material tokens where a resolver runs, docking ports in a station
  kit module only, a chest marker in a station only as a whole template. A station kit module reads one marker with
  settings — its **sound** marker (the lively places: the kit composer carries it into the station, so a room has a sound
  of its own); its chests and dens are not read. The design keeps what it has — loading never drops a
  cell. **Save** names what the target will not read in the status line (keep, cavity, port cells, sound and den markers,
  marker settings) and goes ahead; it **refuses** material tokens in a station kit module, whose composer has no resolver
  (a token cell would stamp as air).
- **Ship editor user content** (`ShipEditor.UserContent.cs`, #3520). Save also writes the ship as one data-shaped file,
  `usercontent/ship_types/<key>.json` (definition + layout), which the local server reads at start — a designed ship can
  turn up as a raider or trader (and, with `wreck` added to its `uses`, as a wreck) without a merge or a rebuild. A key the
  game reserves (`custom`, `starter`, a shipped ship or layout) is never written: the copy goes under `<key>_2` and the status
  line says so. A file already there keeps its `uses` (an empty list too), pack and weight; a new one gets `["npc"]`. LOAD
  lists those files in a section of their own.
- **Merge** (`tools/merge_structure.py`). A bundle with `entry.json` goes to the pool the editor saved it for —
  `data/station_templates.json`, `data/settlement_templates.json` (with `underground: true` for an underground entry) or
  `data/landmarks/<key>.json` — replaced in place by key, else appended, the editor's defaults stripped (`pack: default`,
  `weight: 1`, empty planet types and parameters; a landmark entry drops tier and kind). Fields the editor does not write
  (`pinOnly`, a landmark's `requires`) survive a re-merge; cells and module fields never do (the loader would drop the entry).
  What the merge does with a building that wears the look of new worlds and with a template's hand list:
  [STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) §7.1.

## 3f. Giant ships — a fourth use (#3616, 2026-11-14)

The village editor's **Use as** cycles whole structure → kit module → landmark → **giant ship** → generator entry: a huge
spaceship (up to `GiantShipRules.MaxSize` = 256 a side, the landmark's room) that nobody can build — the game only shows it
as a wreck, crashed on a planet or drifting in space ([GIANT_SHIPS.md](GIANT_SHIPS.md)). What the editor adds for it
(`StructureEditor.GiantShip.cs`, `StructureStampRules` and `GiantShipEditorRules` in Client.Core):

- **Form.** A short hint (nobody builds it; mark the way in with an *Entrance*, the doorways with *Slide doors*, what must
  stand with *Keep*), the **style** (*Metal* / *Crystal (alien)* — an alien wreck breaks into crystal, not scrap), the
  **strength** of the decay (auto = the ruin pass's own), the **ground row** (on a planet the rows below it are sunk into
  the rock) and the name key; weight, pack and planet types are the rows every town template has. No protection picker —
  a wreck is always open — no zones, ports or devices. A loaded file's ruin zones and minimum terrain generation, which the
  form has no rows for, go back into the saved file unchanged.
- **Palette** (`StructureStampRules.ShowsInPalette`): exactly the giant ship's markers (`GiantShipRules.Markers`: entrance —
  labelled just *Entrance* here, a ship has no road side —, slide door, chest, sound, loot, data terminal, relic cache)
  plus the keep, cavity and marker-settings tools. Material tokens are refused on save (a giant ship names concrete blocks).
- **Show as a wreck: On a planet / In space** (the preview section, with the ruin seed and its reroll): builds the template
  from the room and runs the server's own `GiantShipGenerator.BuildPlanet` (with air, not turned — profile `crash`) or
  `BuildSpace` (profile `hull`) with the preview seed; the status line says how many of the cells are left. Read-only like
  the landmark's ruin preview; nothing of it is ever saved.
- **The *Stamping…* panel** describes a giant ship's steps: the seat (row N level with the ground on a planet, drifting
  on its own in space), the turn (0–3 quarter turns on a planet, never in space), always a wreck with its strength and
  kept cells, nobody aboard, open to players.
- **Save.** A slide door without an `axis` gets the one its walls tell (`GiantShipEditorRules.DoorAxis`: `axis=x` when
  the wall is a plane of constant x); a door whose walls tell none refuses the save and names its cell. Then the server's
  own check (`GameContent.GiantShipProblems` — size, entrance on a floor with headroom, markers, known blocks, loot tables,
  the device rule); the first problem is shown and nothing is written. A good ship goes as one compact file to
  `usercontent/giant_ship_templates/<key>.json` — the content loader reads that folder, so the local server offers it to
  the next new world — and to `giant_ship_exports/<key>/giant_ship.json` for `tools/merge_structure.py`. LOAD lists the
  shipped giant ships (as copies) and the user's own. A giant ship is not submitted through the creation inbox yet (the
  status line says so).
- **Merge.** `python tools/merge_structure.py giant_ship_exports/<key> [--data <folder>]` writes
  `data/giant_ships/<key>.json` (one line, the editor's defaults and `kind` stripped); `pinOnly` of a file already there is
  kept, and so are its `ruinZones` and `minTerrainGeneration` when the bundle has none. `--data` merges into another data
  folder (a copy, for a dry run) — it works for every bundle kind.

## 3g. Civilization templates (#3646, 2026-11-15)

A civilization's site or prop ([CIVILIZATIONS.md](CIVILIZATIONS.md)) is a landmark-style template that names a civilization,
so the village editor's landmark form edits it (`StructureEditor.Civilization.cs`; Unity-free rules in `CivilizationEditorRules`,
`CivilizationFields` and `MarkerCarves` in Client.Core, pinned by `UserTemplateFilesCivilizationTests`).

- **Load.** LOAD lists the shipped civilization templates (as copies; generator entries such as the maze ruins are not
  listed) and the user's own bundles from `civilization_exports/`, the civilization's name in the detail line. The fields the
  form has no rows for — `civilization`, `civPool`, `propPool`, the file's `protection` (a civilization site is never protected,
  so the form shows no protection picker) and the `seabed` seat (the server seats a site as its civilization lives, so the form
  shows no seat picker and no air / inhabited conditions) — go from the loaded file to the saved one unchanged. The form's title
  reads *Civilization building*.
- **Cells.** An air pocket (cell or palette kind `air`) loads as a cell of the **Air pocket** brush (design id `air_pocket`) and
  saves as `air` again — never as a block or a plain cavity; the giant ship load reads it the same way. The palette shows the air
  brush and the **Prop** marker for a civilization template only, and only the markers a lost civilization may carry
  (`CivilizationRules.LostMarkerAllowed`). The settings tool sets a prop marker's `pool=` or `template=` (`EditorMarkerPanel`).
- **Markers in a carve.** The design holds one cell per place, a template may hold a marker *and* a cavity or air pocket there
  (a chest in a carved tunnel or a diving bell). Loading used to give the place to the carve and skip the marker, so a save lost
  it (the old mine, the carrier, the giant dwelling). Now the marker keeps its place and the carve under it is written back on
  save — for landmarks and giant ships too.
- **Previews and the Stamping… panel.** The ruin preview builds the civilization's own way (its materials, rubble, overgrowth
  and props — `CivilizationLayouts`); the *Stamping…* panel (target `StampTarget.Civilization`) names the civilization and its
  pool first, then the seat: under water on the sea floor (the basin rule, how many air-pocket cells stay air) or on land, or —
  for a prop — at its marker; the civilization's materials, never staffed, never protected, its keep-clear distance.
- **Save.** Checked as the content loader checks it (`GameContent.CivilizationTemplateProblems`: the landmark checks, the
  civilization and pool, nobody home in a lost civilization, known blocks and loot tables); a good one goes as one compact file
  to `civilization_exports/<key>/civilization.json` only — never to `usercontent/landmark_templates/`, whose pool would offer it
  as a landmark. There is no user-content folder for civilization templates yet, so the local server does not offer it before
  it is merged. Air pockets in any other target are named in the save's status line (`ui.ed.warn.air`).
- **Merge.** `python tools/merge_structure.py civilization_exports/<key> [--data <folder>]` writes
  `data/civilizations/<civilization>/<key>.json` (one line; `key`, `name`, `kind: civilization`, `civilization`, `civPool`,
  `propPool` first, `landmark` and the editor's defaults stripped, `air` palette entries, `prop` markers and `seat: seabed` kept);
  a civilization without its `data/civilizations/<key>.json` is refused. `pinOnly` of a file already there is kept, and so are
  its `ruinZones`, `minTerrainGeneration` and `requires` when the bundle has none.
- **The maze source.** The Labyrinth Builders' `maze_ruin` source is in the *Generate* picker like any surface source (size,
  wall height, loops, halls, statues and the three blocks). Its bake loads the blocks, cavities and markers but not the
  source's kept wall rows (`BuiltStructure.Keep`, see [STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) §1) — a design started
  from it falls without them in the ruin preview (backlog).

## 4. Open questions
1. **Marker parity:** confirm the full marker vocabulary each editor must expose (vendor, mission board,
   medbay/heal-tank, hangar, quarters, npc spawn, loot) so authored structures are fully functional.
2. **Biome-relative cells:** keep the `"surface"`/`"wall"` sentinels (village re-tints to biome) or bake a
   fixed material per template? (Sentinels keep one village usable on any planet.)
3. **`templateChance`:** fixed constant, per-pool weight, or a server rule (admin-tunable)?
4. **Size/tier coverage:** do we require a template per size tier / per tier before enabling pools, or
   weight-mix templates with procedural per roll? (Plan assumes weighted mix, procedural fallback.)
5. **Validation:** how strict at merge time (must contain ≥1 vendor? a door? fit a max footprint)?
6. **Editor core refactor:** do P1–P3 first and refactor in P4, or extract `StructureEditorCore` up front?
   (Plan defers the refactor to reduce risk.)
