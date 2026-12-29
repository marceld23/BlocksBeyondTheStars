# Ship Type Editor — Plan

> **Status (2026-06-19): IMPLEMENTED.** This is no longer a future plan — the ship editor is built and
> shipped. `client/.../ShipEditor.cs` is the menu-launched free-fly build room (palette of hull/glass/
> lights/doors/engine/hatch/station markers/weapons + a metadata/stats/craft-cost panel + a LOAD button to
> re-open saved designs); it exports a `{ship.json, layout.json}` bundle to
> `persistentDataPath/ship_exports/<key>/` — and **Submit** (#3262) sends the same bundle to the developers' inbox
> (`tools/pull_submissions.py --kind ship` unpacks it again, see REPORT_HOST.md; a build that is still a shipped ship
> block for block is not sent, and `ship.json` keeps the shipped ship it started from as `basedOn` — #4064, #4065,
> see PLAYER_FEEDBACK.md). `tools/merge_ship.py` folds a bundle into `data/ships.json` +
> `data/ship_layouts/<key>.json`, and the server stamps the real voxel layout when a ship type has one
> (`GameServerSpaceStructure.BuildShipStructureFrom` / `data/ship_layouts/` ships scout/corvette/hauler).
> Phases P1–P3 below are done; P2's new elements (hatch/lights/engine) and P4 polish (LOAD + a richer
> palette inc. dye/glow/shape per cell) also landed via the editor-palette upgrade. The follow-on work —
> runtime user-content ingestion, the full block palette, dye/glow/shape brushes, and per-world structure
> selection — is described in
> [EDITORS_WORLDGEN_AND_DEV_LABELLING_ANALYSIS.md](EDITORS_WORLDGEN_AND_DEV_LABELLING_ANALYSIS.md)
> (also IMPLEMENTED). The text below is retained as the original design record. Some specifics differ from
> what shipped (e.g. the placeholder `light` block was replaced with the real light blocks, and the editor
> palette is now built from the full `GameContent` catalogue rather than a fixed handful).
>
> **Update (2026-08-30, #1394–#1399):** P4's "load-an-existing-type-to-edit" is done — LOAD lists the shipped
> ships (from the loaded content) next to the user's exports (`EditorLoadPicker`). Two conventions the layouts
> already followed are now explicit in the editor: the **interior origin** sits at `ShipLayout.EditorOriginX/Z`
> = (8, 8) in the 48×32×48 room so exterior cells at negative x/z fit (#1397; `ShipLayoutEditorRoomTests` guards
> every shipped layout), and the **interior size** (`width/height/length` = the cabin the server floors, roofs
> and hatches) is an explicit stepper triple with a cyan frame in the room, not the bounding box of every placed
> cell (#1396). `ship.json` now carries `startModules`; `tools/merge_ship.py` keeps them (plus the existing
> entry's) instead of deriving from station tiles only (#1399).
>
> **Update (2026-11-14, #3625, #3606):** the **giant ships** (up to 256 blocks a side) are not ship types and are not made
> in this editor: they are authored templates (`data/giant_ships/`, the village editor's *Use as → Giant ship*) that exist
> only as wrecks — see [GIANT_SHIPS.md](GIANT_SHIPS.md). And a shipped ship type without a `requiredBlueprint` (the
> starter) can no longer be crafted: the server refuses the request (a user ship keeps its own `craft` rule).

A menu-launched, in-engine **ship designer**: an empty build room where the user flies/walks in 3D
(like in-game) and places blocks to design a spaceship — hull, viewports, **all ship stations**, an
**exterior hatch**, **ship lights** and the **engine/thruster** — then names the design, sets its
stats and its blueprint + crafting costs, and **saves it as a ship type** that a developer can drop
into the game with minimal effort.

Referenced from [TODO.md](../../TODO.md) ("ship-type editor", M27+ tooling). Honour the project's
UX principles (clarity, preview-before-commit, explain blocks); the original `plans/` specs were
consolidated into [TODO.md](../../TODO.md) and these docs.

---

## 1. Goal & scope

- **In:** a main-menu entry "Ship Editor"; a free-build sandbox (3D movement + place/remove blocks);
  a palette of all ship-relevant blocks + station markers + hatch + lights + engine; a metadata panel
  (name, stats, blueprint cost, craft cost, required blueprint); **save/export** the design as a
  ship-type bundle (definition JSON + voxel layout); a **merge tool** so the saved type becomes a real,
  playable ship.
- **Out (later):** in-game player-facing ship building/expansion (separate feature); multiplayer
  co-design; sharing/upload.

---

## 2. How it fits the current ship system

Today a ship type (`data/ships.json` → `ShipDefinition`) is **parametric**: `interiorWidth/length/
height` + `startModules` + stats; the server's `StampShip` builds a hollow **box** from those dims and
drops station markers inside. There is **no freeform voxel layout**.

The editor introduces an **optional voxel layout** per ship type:
- `ShipDefinition` gains an optional `Layout` reference (a voxel blueprint: size + a list of placed
  cells `{x,y,z, block/marker}`), stored next to `ships.json` (e.g. `data/ship_layouts/<key>.json`).
- `StampShip` **uses the layout when present** (stamps the exact design, derives the hatch/markers/
  spawn from it), and falls back to the parametric box when absent (all existing ships keep working).
- Stats (hull/shield/flightSpeed/handling/cargo) stay explicit values the designer sets — they are not
  derived from the geometry (keeps balance in the designer's hands).

This keeps backward compatibility (every existing ship still stamps as before) while letting designed
ships stamp their real shape.

---

## 3. Placeable palette

Grouped, icon-labelled, searchable. Reuses the existing block atlas textures + UI icons.

- **Hull / structure:** `iron_wall` (hull), `glass` (viewport), maybe a few decorative blocks.
- **Stations (markers):** cockpit, reactor, life_support, workshop, medbay, quarters, cargo (the
  existing ship station types) + hangar. Each is a single placeable cell that also adds the matching
  logical module to the ship.
  - **Stacked stations (#4434).** A station need not stand on the cabin floor: stations may sit on top of one another,
    like the Guardian drone's column of medbay, cockpit and cargo on its front wall (y = 1, 2, 3). The server places
    each at its layout height; the crosshair picks the station whose block it hits (`Client.Core/StationPick`), so each
    block of a column answers for itself. A station's free-standing decor (the cockpit console with its hologram, the
    heal capsule, a terminal, the workshop sparks) stands in the cell **above** its marker block, so a station whose
    cell above is another station or a solid cell gets **no decor** in game (`StationDecorForms.HasRoomAbove`) — only
    its block and its function. Leave the cell above free where the decor matters. The editor's own preview silhouettes
    (`MarkerSilhouettes`) do not apply that rule yet and still draw the decor shape over a stacked station.
- **New placeable elements (need new block/marker kinds):**
  - **Hatch / airlock** — the exterior entry door (drives the open hatch in the stamped hull).
  - **Ship lights** — emissive light blocks (a new `light` block; ties into the lit-shader/emissive
    work; for the editor an emissive cube is enough).
  - **Engine / thruster** — the rear engine block (drives the visible thruster + "engines off on the
    ground" look).

New content (blocks + locale keys + icons) is added in `data/` so the palette and the stamped ship
share one source of truth.

---

## 4. Editor mode (client)

- **Launch:** AppShell phase `ShipEditor` (main menu → Editors → enter; the header's Back leaves — since #3690 Esc / pad B only close a picker or the pad build view, see UI_LAYOUT.md §3 "The editor shell").
- **Build room:** a small flat platform in an empty starfield (reuse `MenuBackground`/`Sky` ambiance);
  a bounded build volume (**48×32×48**, `ShipEditor.MaxW/MaxH/MaxL`) with a faint grid + origin marker.
- **Movement:** reuse a trimmed `PlayerController` (walk + jump, or a free-fly toggle) with no vitals/
  combat — just look + move + place/remove. Block selection box + place/remove like in-game (MiningFx /
  the place path), but client-only (no server).
- **Palette UI:** a side panel (uGUI, per the sci-fi theme) with the grouped palette + current
  selection; scroll/click to pick; hotbar-style quick slots.
- **Turning a form (#4761):** a cell stores the whole shape descriptor: form, quarter turn and up-face. The selected part has
  two steppers, *Turn* (**R**, the four quarter turns) and *Tip over* (**T**, which of the six sides the form's top points
  to). The ghost and the placed cell show both. The brush tips only a form chosen by hand; a bed, a seat and a block's own
  automatic form stand upright (`EditorPlacementRules.TryPlaceBlock`, `upFace`). The forms for hulls, the corner ramps and the
  small ship parts, are described in [CUSTOM_SHAPES.md](CUSTOM_SHAPES.md).
- **Metadata panel:** name (bilingual handled by the dev later), description, and editable stats:
  base hull, base shield, flight speed, handling, cargo slots; **blueprint cost** (required blueprint +
  unlock cost) and **craft cost** (item + count rows, add/remove). Live "ship card" preview of the
  values.
- **Validation/preview (UX):** show a derived summary (bounding box, block count, has-cockpit?,
  has-hatch?, has-engine?) and warn on missing essentials (no cockpit / no hatch / not enclosed),
  mirroring the "always show what's missing" principle — but **don't hard-block saving** (designers may
  iterate).

---

## 5. Save / export format

On **Save**, the editor writes a self-contained bundle to a known export folder (e.g.
`%USERPROFILE%/…/Blocks Beyond the Stars/ship_exports/<key>/`):
- `ship.json` — a `ShipDefinition` (key, name, description, stats, cargo, required blueprint, craft
  cost) + a `layout` pointer.
- `layout.json` — the voxel design: `{ width, height, length, cells: [ {x,y,z, kind, block|station} ] }`.

The format is plain JSON so a developer can read/diff it. The key must be unique + slug-safe.

**User ships (#3520).** Save also writes the ship as ONE file to the user-content folder,
`usercontent/ship_types/<key>.json` (`UserShipFile`): `key`, `name`, `description` (literal texts, no locale keys),
`baseHull`, `baseShield`, `flightSpeed`, `handling`, `requiredBlueprint`, `craftCost`, `startModules`, `uses`, `pack`,
`weight` and the `layout` embedded as `{ width, height, length, cells }`. The local server reads that folder at start
(`ContentLoader.LoadUserShips` → `GameContent.SetUserShips`), so the ship turns up in your worlds without a merge or a
rebuild. A key the game reserves — `custom` (the self-built ships), `starter`, or the key of a shipped ship or layout,
any letter case — is never written: the copy goes under the first free `<key>_2`, `_3`, … and the status line says so
(`UserShipFileRules`, Client.Core). LOAD lists these files in a section of their own. A re-save keeps a file's `uses`
(an empty list too: the raw text decides whether the field is there), `pack` and `weight`; a new file gets `["npc"]`.

The server checks each file and drops a broken one with a warning, never failing the load. It drops a file for a
malformed or reserved key (`GameContent.IsReservedUserShipKey`: `custom`, `starter`, shipped ships and layouts,
case-insensitive) or one an earlier file took, an empty layout, an unknown block or
element, a cell outside the editor room, an unknown module, item or blueprint, or a craftable hull wider than the
17 × 17 landing square. It clamps the stats to the editor's ranges and fills the same defaults as `merge_ship.py`: the
interior from the layout, the layout under the ship's key, and start modules from the station tiles when the file names
none. User ships are kept in `GameContent.UserShips`, never in `Ships`. The wreck pools of existing worlds and the
creative "all ships" grant enumerate `Ships`, so a new file cannot change them. `GetShip`/`GetShipLayout` resolve user
ships after the shipped ones. Each consumer opts in through `uses` (no `uses` field = `["npc"]`), and only a ship whose
`pack` the world enables joins a pool:

- `npc`: bandit raiders and trader flights. User ships are appended after the shipped designs, so a server without
  user ships draws the same ships as before. A hull wider than a pad never lands.
- `wreck`: wrecks of new worlds — opt-in, because a planet wreck can be repaired and claimed into the fleet.
- `craft`: crafting by a `CraftShipIntent`. This also needs the server option `allowUserShipCrafting`, off by default,
  because otherwise any client could craft a free ship. **This version's build menu does not offer user ships** (the
  client's content has none), so in practice a user ship reaches a fleet only as a repaired, claimed wreck.

An owned user ship carries its name and flight values on `NetOwnedShip` (the #949 pattern), because the client's own
content does not know it; the name is also stored with the ship (`ShipState.DisplayName`). When its file is removed or
no longer loads, the ship keeps its type (it comes back whole with the file), shows its stored name, and flies on its
stored cells if the fleet entry has them — else on the starter hull WITHOUT its persisted edits (they belong to the other
hull), with a warning in the log.

---

## 6. Developer integration (merge)

A tool `tools/merge_ship.py` (uv) folds an export bundle into the game:
1. Validates the bundle (unique key, known blocks/stations/items, sane stats).
2. Appends/updates the `ShipDefinition` entry in `data/ships.json`.
3. Copies `layout.json` to `data/ship_layouts/<key>.json`.
4. Adds placeholder en/de locale strings (`ship.<key>.name/.desc`) if missing.
5. Deletes `data/ship_trims/<key>.json` when there is one ([SHIP_TRIMS.md](SHIP_TRIMS.md)): LOAD puts a shipped ship on the
   grid with its slopes, stripe and small parts already in the cells, so an edited layout brings its own look.
6. Prints a summary; the next server build/run picks up the new craftable ship type.

(Consistent with the planned content-editor + merge-script workflow; later this can extend to a unified
merge for ships + items + recipes.)

---

## 7. Phases

1. **P1 — Editor MVP (client):** ShipEditor phase + build room + movement + place/remove + palette
   (existing hull/glass + station markers) + metadata panel (name + stats + costs) + **export** to
   `ship.json` + `layout.json`. No game integration yet — the designer can build + save.
2. **P2 — New elements:** hatch, lights, engine as new blocks/markers (content + icons) in the palette.
3. **P3 — Integration:** `merge_ship.py` + `StampShip` uses the saved layout (the designed ship becomes
   a real, craftable, switchable ship that stamps its true shape, with the hatch/markers from the
   layout). Tests for layout stamping + merge validation.
4. **P4 — Polish:** copy/mirror/fill tools, undo, symmetry, a rotating 3D preview on the ship card,
   load-an-existing-type-to-edit, controller support.

---

## 8. Open questions (to confirm before/at P1)

1. **Movement:** walk-on-platform (like in-game) **or** free-fly (6-DoF, easier to build all sides)?
   Recommend a **free-fly toggle** (default fly) for building, with walk as an option.
2. **Layout fidelity in-game:** confirm the designed **voxel layout should be the actual ship shape**
   when stamped (P3), not just a preview. (Assumed yes.)
3. **Where to save / how to integrate:** export to a user folder + `merge_ship.py` into `data/` (the
   recommended path), or write straight into `data/` from the editor (simpler for a solo dev, but mixes
   tool output with source). Recommend **export + merge script**.
4. **Build-volume bounds + block budget:** ships are bounded to **48×32×48** (`ShipEditor.MaxW/MaxH/MaxL`);
   structures (station/settlement editor) to **128×128×128**. The editor renders the build as a chunked
   combined mesh (`EditorVoxelChunkView`) so large volumes stay performant.
