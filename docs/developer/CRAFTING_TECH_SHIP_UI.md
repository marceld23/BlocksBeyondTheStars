# Crafting · Tech · Ship menu — how it works

Status: implemented (see TODO.md for live Done/Open status) · 2026-06-19

## Overview

The Tab menu's **Crafting**, **Tech** and **Ship** screens are a polished uGUI redesign built around
five guiding questions: *what can I do · why (not) · what's missing · what's next · what's the
benefit*. They share one screen (`CraftingTechShipUI`) with a card/list/detail layout, are bound to
their in-world station, and surface "why blocked" before you click. The three tabs share layout, card
components, a category sidebar and blueprint state.

## How it works

- **One uGUI screen.** `CraftingTechShipUI` (new Canvas UI, not IMGUI) hosts Crafting, Tech, Ship and
  the other menu tabs it now owns (Inventory, Map, Missions, Story, Companions, Alliances, and
  Character — `Mode.Character`, labelled "Character" since #2505, key `ui.tab.settings`; it was "Settings" before and
  holds the character page, "People you know" and the in-world options; graphics, sound, controls and language live
  in the separate Settings screen, `UiSettings`). A
  `Mode`/tab header selects the view; the canvas scales with screen size (reference 1920×1080,
  `ScreenMatchMode.Expand`), so cards and text stay readable on 4K and unshrunk on small displays.
  It does **not** follow the player's `ClientSettings.UiScale` setting: this screen lays out in
  absolute 1920 coordinates, so scaling the canvas up would push content off-screen. Only HUD
  canvases are user-scalable (`UiKit.CreateCanvas(..., userScalable: true)`) — see #483.
  The pane heights in the code are those of a 16:9 screen. On a taller one (16:10, 3:2) the panes and their lists reach
  further down and the two footer lines stay at the bottom edge: `ReachTheBottom` binds them once they are built,
  `ApplyPaneLayout` binds the list pane anew on every page. Read a pane's height from its `rect`, never from the constants
  — see [UI_LAYOUT.md § Screens that are not 16:9](UI_LAYOUT.md#screens-that-are-not-169).
- **Header: 8 main tabs, sub-tab bars (#3671).** `CraftingTechShipUI.Header.cs` holds the `Groups` table: Inventory,
  Crafting, Blueprints, Ship, Map, **Logbook** (Missions · Journal · Achievements), **Knowledge** (Codex · Creatures ·
  DataQubes — the two browsers open as before) and **Me** (Character · Photos · Alliances). The selected tab is drawn
  `ButtonTier.Primary`; a group with several pages shows them as a segmented bar under the tabs, the Inventory shows its
  pages there too (no sidebar column), and the station gate row moved into that row for the four station tabs. Pause and
  Close are icon buttons at the top right; LB/RB walk the main tabs. The backdrop is opaque (0.96), and VEGA's
  objective chip steps aside while the console is open ([UI_LAYOUT.md](UI_LAYOUT.md)). With nothing picked, the
  Inventory's detail column shows the player's figure beside non-clickable status rows (#4285,
  `CraftingTechShipUI.InventoryFigure.cs` + `.InventoryPages.cs`; the page bar is the only navigation). The figure is the
  Me tab's `AvatarPreviewRig` — ONE rig shared by both tabs, brought up to date by `SyncAvatarPreview(wearGear)`: the
  Inventory dresses it in the worn `GearLook` mask (#4286), Me shows the skin alone. On the Suit page it stays above a
  picked piece's details (#4287). Potato and the browser / mobile class render it every third frame (`RenderEvery`).
  The ship paint rig lives on the Ship tab only, so the "one preview rig at a time" rule (B53) still holds.
- **Card → detail flow.** Lists show cards (icon, name, status, cost row); selecting one fills a detail
  pane with ingredients (have/need, pooled from inventory + ship cargo), required station/blueprint,
  the effect/benefit, and the action button with a reason when disabled. A "craftable now" filter,
  search and the category sidebar narrow the list.
- **List order and filters (#826, #2563, #2566).** Crafting sorts by reach tier (`ReachTier`: craftable, materials
  missing, factory terminal out of reach, blueprint locked), then **A–Z by the card title** (`RecipeTitle`, before
  the factory suffix), then bench before factory twin. The **Market** page under Extras lists no deals any more
  (#4235): a line and an **Open the trade screen** button (`MarketPage` → `GameMenu.OpenMarket(0)`) where trading works
  today (`GameBootstrap.MarketAvailable`) — buying and selling for credits is the trade screen's (barter until
  v2026.12.3; credits since — see [ECONOMY.md](ECONOMY.md)); no recipe has the station `market` any more. The Blueprints
  tab sorts by tree tier, then A–Z; the Sandbox catalog by its first build category, then A–Z. Every A–Z uses
  `LocaleCollation.Comparer(game locale)` (Client.Core) — the game language's collation, never the OS culture —
  which probes the platform's culture comparer once and falls back to an accent-folding comparer where collation
  data is missing (invariant globalization, a stripped IL2CPP/WebGL player). The Blueprints tab's **"Researchable
  now"** toggle (`ui.tech.researchable_now`; "Enough knowledge" before) keeps only the nodes whose
  `BlueprintResearch.StateOf` (Client.Core) is `Researchable` — the same test as the card status, the header's
  "next" line and the Tech badge, mirroring the server's unlock gates (prerequisites, knowledge, materials).
- **The badge names the first real reason (#4861).** `CraftGate.BadgeOf` / `BadgeKey` answer for recipes, modules and ships, in
  the order: blueprint missing → only at a factory terminal → materials missing → station out of reach → backpack full →
  craftable. "Craftable" stands on a recipe card exactly when one craft would go through now. Before, only blueprint and materials
  were looked at, so a card could promise what the button refused.
- **The menu keeps its place (#4862).** `MenuChoices` (Client.Core, tested headless) holds the page, the filter and the folded groups of each
  of the three tabs for the session. A jump ("Go to blueprint") is not remembered. The prerequisites of a blueprint are buttons that
  lead there, and an empty filtered page says why it is empty.
- **My path (#4869).** A guided player finds **My path**, **Build** (Blueprints: **Researched**) and **Later** in front of **All**, and the
  categories only under **All**. `CraftingTechShipUI.Path.cs` draws, `GuidedMenu` (Client.Core) sorts: `GuidedMenuPath` reads the server's
  message and works out what the steps ask for and why something is later, `GuidedMenuSorter` deals out the cards. Every card stands in
  exactly one group, so My path + Build + Later = All (`GuidedMenuTests`). A search typed on one of these pages looks through
  everything. A new step brings the tab back to My path the next time it is opened, never while a page is open. See
  [GUIDED_PATH.md](GUIDED_PATH.md).
- **Hidden blueprints (#3350).** A blueprint with `hiddenUntil` (a story condition, e.g.
  `milestone:snd:disc:song_disc_builders` — the Sounders' blueprints appear when the Song Disc that carries them is decoded)
  is not in the tree for a player until the condition holds for them: the server refuses to research it
  (`HandleUnlock` → `@srv.unlock.unknown`, `BlueprintHiddenFor`) and tells the client which hidden blueprints this player may
  see (`BlueprintVisibility`, tag 328 — after the join and whenever the set changes, from the 1 Hz story pass). The client
  lists one only when that message names it or the player owns it (Client.Core `HiddenBlueprints.IsShown`, through
  `NetworkClient.IsBlueprintShown`): the tree, its "done/total" header, "next", the Tech badge, the cross-tab search,
  "Leads to" and the "you now know enough for …" toast all skip it. VEGA's blueprint hints skip it on the server. Since #4863 its
  recipes and items stay out of sight too (`HiddenBlueprints.IsRecipeShown` / `IsItemShown`): crafting list, categories, search, "Needed
  for" and the Codex. Free building shows every recipe.
- **Always show "why".** A disabled action states the reason — missing material (with have/need
  counts), needs a station, needs a blueprint, or disabled by a server rule. The blocking reason is
  computed client-side so cards explain *before* you click; server reject text is still surfaced.
- **Location-bound — server-published (#1070/#1074).** The server sends `StationsInReach` (the crafting
  stations usable right now + `ResearchOk` + `ShipBuildOk`) on join and on change; the client never guesses
  from ship markers any more. Crafting gates **per recipe** (`StationAvailable(r.Station)`), Tech binds to
  the **cockpit** (`HandleUnlock` enforces it too), Ship to **aboard + workshop module**. The Tab still opens
  anywhere; a dimmed-but-clickable tab (`IsTabAvailable`) carries the icon of the block it waits for, and
  the **gate row** under the tab bar names that block, asks the server where the nearest one is
  (`LocateStationIntent` → `StationLocation`, live distance + arrow), offers **Show** (compass waypoint)
  and **Craft one →** (jump to the recipe that produces the block). Closing the menu drops a through-wall
  marker on the located block (`OreScanView.ShowStationMarker`). Vocabulary rule (#1071): the UI names the
  **block** (Workbench, Forge, Cockpit …), never an abstract "workshop/lab/console".
- **Aboard, the module comes first (#2585).** Aboard a ship the server counts only a fitted **module** for a station
  (`StationAvailable`; a station block built into a ship is decoration, #2248). So aboard (`AboardShipNow`) the reason
  line, the gate-row hint and the recipe page's "Station:" line name the module and the **Ship** tab
  (`ui.craft.need_module_aboard` — since #4908 it also says that the block works on a world —, `ui.craft.hint_need_module`, `ui.craft.station_module`, with the module's icon), a
  station no module provides (the algae tank; the campfire until #4343, see the stove below) reads "only on a world" (`ui.craft.need_world_only` /
  `hint_world_only`), "no station in reach" names the workshop module instead of a workbench
  (`ui.craft.hint_hand_only_aboard`), and **Craft one →** is not offered aboard for either kind — that offer is how a
  forge ended up beside the cabin's workbench. The factory keeps its own wording everywhere (a player-placed terminal
  never produces, #1265). The text choice is `CraftStationText` (Client.Core, tested headless). The server's refusal
  says the same: `@srv.craft.need_module:<module>` / `@srv.craft.world_only:<block>` aboard (off the ship, and for the
  factory, `@need_station:<station>` as before), and a material refusal names the items with have/need
  (`@srv.craft.missing_named:Titanium Ore (0/2)`);
  `GameBootstrap.CraftFailMessage` resolves every `@srv.*` reason through `ResolveServerToken`. The long reason lines
  wrap and push the rows below down (`AddWrappedDetailLine`).
- **The stove: a station block that works aboard (#4340, #4343).** The campfire's recipes have a second station block,
  the **stove** (`KitchenBath.SecondStationBlock`, Shared): off the ship a stove in reach counts like a campfire
  (`StationAvailable`, `LocateStation` falls back to it, the Crystal Net fabricator cooks beside one too). Aboard, no
  module cooks — instead the campfire station is available while **the hull the player stands in holds a stove cell**
  anywhere: the own ship parked on a world or as the walkable interior in space, or the friend's ship a guest is
  visiting (`GameServerHullFurniture.cs`: `HullAroundPlayer` = `VisitedShipOf` else the placed hull around the position,
  `HullAt`). Nothing is stored: `SpaceStructure.Holds(block)` reads the cells and caches the answer on the structure's
  `Revision`, so the half-second station scan stays cheap and building or mining the stove changes `StationsInReach` at
  the next scan. In flight (the pilot at the helm, not walking the interior, not on a spacewalk) no hull is placed;
  there the own ship's structure in the space instance counts (`FlownHull`, #4344) — the one `EnterSpace` builds from
  the design or blob plus the stored edits, so its cached `Holds` answer costs nothing either. The refusal aboard is
  `@srv.craft.need_block_aboard:<Stove>`; the client mirrors it (`CraftStationText.AboardBlockKey`): aboard the reason
  line and the hint name the stove (`ui.craft.need_block_aboard` / `hint_need_block_aboard`), the gate row names the
  stove with its icon (`CraftingTechShipUI.StationBlockHere`) and **Craft one →** offers the stove. (The "where is the
  nearest one" search reads the world grid only, so it does not point at a stove inside a hull.) The algae tank stays
  the one station that works on a world only.
- **Other furniture in a hull (#4343).** A hull's cells never enter the world grid, so each furniture reader that looks
  at the grid needs the hull as well. Covered: a shaped item built into an authored ship keeps its form
  (`HandleLandedShipEdit` → `HullFormDescriptor`, packed like a hand placement on the ground) and mines back as the shaped
  item (`HullCellDrops`); the server's seat check accepts a seat form in a placed hull (`HullSeatAt`) and the client's
  aim, seat frame and facing read the hull's shape (`PlayerController.KitchenBath.cs`, `SeatDescriptorAt`); the wardrobe
  and the toilet resolve an aimed hull cell like a world cell. The holo computer and the light switch (below) do too: their
  intents name the hull. Not covered: containers and every other use of a block (`UseBlockIntent` without a frame) read
  the world grid only.
- **The holo computer (#4583).** One block per display (`HoloComputer.Keys`, Shared: title, "The Floor Is Lava", painting
  app, "Space GPT"), so the world itself keeps which one shows — everybody sees the same and a restart keeps it, without
  any extra state. They are pictures, no programs. The use key sends `UseBlockIntent`; the server swaps the block for
  `HoloComputer.NextKey` and keeps its form, front, dye and glow (`GameServerTwinSwap.cs`). Only the first block has an
  item, and all four drop it. Aboard, `UseBlockIntent.Frame` names the parked ship by its structure id (`ship:<player>`)
  and the cell is ship-local; an authored hull keeps the swap as a structure edit, a self-built one in `BuiltCells`.
  Whoever is in reach may press it, like a door; only mining is protected. A fifth display is a block with the same
  fields, an entry in `HoloComputer.Keys`, a `ui.holo_computer.display.<n>` text and a picture.
- **Door keys (#4620).** `DoorKeys` (Shared): the item `door_key` is a blank key; linked, its item key carries the lock's id
  (`door_key#x<8 hex>`), so it moves through crates, trades and saves like any item. `DoorLockSystem` (GameServer, behind
  `IDoorLockHost`) has the rules.
  - *State.* The named document `door_locks` holds id, name and owner of every lock ever made; the door row holds `lock_id`
    and `locked`. Entries are never deleted, so an id is never used twice and an old key fits no new door. No save-version
    bump: old rows read 0, unlocked. A door whose lock is not in the book loads without one.
  - *Trust.* A client may know every id; the server believes only the key in the hand's slot of the server-side inventory.
    The Sandbox catalog and the give command hand out blanks (`DoorKeys.WithoutLock`).
  - *Which doors.* Every `PlayerBuilt` door, since #4743 the sliding and energy ones too. Ship doors and stamped doors are not
    saved as doors, so they take none. An automatic door obeys `Locked` in `TickDoors`; unlocked it opens by itself.
  - *Leaves side by side* share a lock (`DoorPairing.AreLeavesBeside`, any kind; the whole row of a wide gate). E swinging both
    leaves (`IsPartner`) stays a matter of hand doors.
  - *The press* is the ordinary `DoorInteractIntent`; only linking has its own intent (`LinkDoorKeyIntent`, 384), because it
    brings a name. `DoorList.Locks` tells the clients about the hung doors, `DoorLockNames` (385) names the locks for
    the keys. No protocol bump: an older client sees a door that refuses, as with a crystal signal.
  - *People* (`KeepsNpcsOut`): a locked door is a wall to the route search and is never swung open.
  - *Client.* `DoorLockState` (Client.Core) decides the line over the door and whether E opens `DoorKeyDialog`;
    `DoorLockFace` draws the names and plays the click. An automatic door is an E target only while the crosshair is on its
    doorway and the hand holds a blank for it or its key (`WorksAutomaticDoor`); otherwise it only shows a line when it is
    locked. The doorway counts, not the leaf, because the door stands open for whoever is near. The aim ray runs through
    doors: `InteractFacts.DoorFirst` puts a shut door, or one the held key is for, before what stands behind it.
  - *Taking a door down* (`PlayerDoorRefusal`, #4617) follows the protection of the cell it hangs in; a locked one needs its
    owner or an admin on top, also from a spacewalk (`StationDoorLockRefusal`).
- **The light switch (#4587).** `LightSwitchRules` (Shared) says what it switches: every light with an unlit `_off` twin, up
  to 16 lamps within 16 blocks. `LightSwitchSystem` (GameServer, behind `ILightSwitchHost`) owns the links and works in
  one *frame* at a time — the world, or a parked ship's hull with ship-local cells, the frame the ship's Crystal Net uses.
  - *The lamps decide.* A switch stores no on/off state: when one of its lamps is lit a press turns them all off, else all
    on. A lamp on two switches, or switched some other way, therefore never gets out of step.
  - *Left alone:* a lamp on a Crystal Net (it follows its net and is not counted) and a lamp in an unloaded chunk (it keeps
    its link and its light; a press loads nothing). A mined lamp drops out at once, one that went some other way at the
    next press. A mined switch forgets its lamps.
  - *Rights.* Anyone in reach may press. Connecting needs the right to build at the switch **and** at the lamp,
    disconnecting only at the switch; aboard, only the ship's owner connects. Pick and drop are also accepted from beside
    the lamp, within the switch's range (#4745); everything else needs the switch in reach.
  - *Wire.* `LightSwitchIntent` (flip, list, pick, drop) and the answer `LightSwitchLamps`: the lamps around the switch, the
    picked ones first, at most 64. A press on a switch without lamps answers with the list. No protocol bump: an older
    side drops the tags.
  - *Save.* Table `light_switch`: scope (location id or the ship's store id), cell, and the lamps as `x,y,z;…`. When a
    self-built hull grows toward −X/−Y/−Z its rows move with it.
  - *Client.* `LightSwitchUi` shows the list; its words, directions and order come from `LightSwitchRows` (Client.Core,
    tested headless). E flips the lamps; the second key is the one that packs up a vehicle (X), and pad and tablet find
    "Connect lamps" in the Actions list. Right beside an own parked vehicle that key and E still mean the vehicle, as
    everywhere.
  - *Pointing (#4745).* `LampPointer` runs the mode the panel starts: no menu owner, the player walks. `LampPointing`
    (Client.Core, tested headless) says what E does with the aimed lamp and when the mode ends; the pick is
    `InteractKind.PointedLamp`, so prompt and key agree and E stays free for everything that is no lamp. The answers of the
    server update the mode instead of opening the panel. Its board lies above the touch layer on a tablet, or the look pad
    would take the taps on Done. `LampFrames` draws the frames of panel and mode: one mesh of bars,
    one draw call, the same on every preset.
- **Hull looks: form, facing, dye and glow in every hull (#4344).** One value type, `HullCellLook(Shape, Tint, Glow)`
  (`GameServerHullLooks.cs`), is what a hull cell wears beyond its block — the values a world cell keeps. Where it is
  stored, all additive:
  - *Authored hull:* the `structure_edit` row has `shape`, `tint` and `glow` columns (the last two added by #4344 as
    `ALTER TABLE … ADD COLUMN … NOT NULL DEFAULT 0` in SQLite and PostgreSQL; the in-memory save's `StructureEditRow`
    gained `Tint`/`Glow`, absent = 0). `ApplyPersistedShipEdits` applies a row AS STORED, so a row written before reads
    as the undyed block it showed.
  - *Self-built hull:* `ShipState.BuiltCells` keeps a cell as `x:y:z:block` (the only form written before) or
    `x:y:z:shape[:tint[:glow]]:block`. The block id stays the LAST field, so both block-id remaps
    (`BlockPaletteMigration.RemapCellString`, `HullRepairSystem.RemapHullCells`) carry the look untouched; a cell
    without a look is written byte for byte as before (`SerializeCustomCells`). `ParseCustomCells` reads a cell whenever
    its coordinates and block read — a look field that does not read counts as 0 and extra fields are ignored, so no
    cell is ever dropped. Every edit re-reads the looks from the stored blob (`SerializeEditedHull`) and moves them with
    the normalisation shift, so no edit path can lose the looks of the cells it did not touch. No save-version bump.

  Placement: `HullPlacementShape` (crafted form, else a prop's stamp, else the front of a faced block via
  `CubeFacing.FrontForPlacement`) and `HullDye` (a tintable block only, as on the ground); a self-built hull adds
  `CustomHullPlacementLook` (a door keeps nothing, a two-cell bed becomes the one-cell bed). Every write sends the look
  (`StructureBlockChanged`, `HullCellChanged`, the whole-hull `LandedShipState` arrays), and the client already applies
  it. Mining composes the look onto the drop (`HullCellDrops`: a dyed `_off` twin drops the dyed lit item; a stamped prop
  form drops plain). The hull repair restores a cell with the design's look (`CommitShipRepairCell`). A spacewalk edit
  keeps the dye too; mining on a spacewalk gives the look back for cells the player built (an authored design's own cells
  drop plainly, as before).

  Three rules keep the looks from making material or air: (1) the per-cell repair of a cell the owner took out of a
  self-built hull costs the item that cell gave (`RepairItemForCell`, the mirror of `EvaHullCellYield`) — damage and
  authored hulls are paid with the plain block as before — and a blob cell that is already out of the live hull is
  nothing to mine on foot (`HandleLandedShipEdit`); (2) a form over several blocks becomes a plain cube in a hull
  (`HullFormDescriptor`), as before #4343; (3) only a full cube seals a self-built hull (`AirtightProblem`), the rule of
  a base room.
- **Blueprint state on the client.** The server's `PlayerState.UnlockedBlueprints` is synced to the
  client (on join, on unlock, on resync) so cards can show "craftable now", grey locked recipes, and
  blueprint status without round-tripping.
- **Shared build categories (#3102–#3111).** One category set for every list, in `data/categories.json`: groups
  (sidebar headings) and categories with explicit item / blueprint / module / ship lists plus named rules — `weapon`,
  `vehicle`, `suitGear`, `consumable`, `materials` (item rules), `fromBlueprints` (every item a recipe
  makes behind one of the category's own blueprints: the whole Crystal Net from its 18 nodes), `allModules`,
  `allShips`. **A thing may sit in several categories.** An item no list or rule names falls back by its item category
  (`fallbackFor`), a blueprint no list names inherits the categories of what it unlocks — so new content is never
  homeless. `ContentCategories` (Shared, built lazily as `GameContent.Categories`) resolves it all; presentation
  only, no server rule reads it; a missing file means no categories (every list shows "All").
  `ContentCategoriesTests` guard the keys (`ContentCategories.Problems`), that every item, blueprint, module and
  ship has a category, that every category has something to craft, and the names in en + de. The menu side lives
  in `CraftingTechShipUI.Categories.cs`: the grouped sidebar of the Crafting and Blueprints tabs (only categories
  with members in that tab; an entry shows its `iconItem`'s real icon), the Ship tab's module kinds (sidebar key
  `kind:<category>`), `MatchesSearchIn` (a search also matches the names of a thing's categories) and the
  "Belongs to" row (`BelongsToRow`, one button per category, picking it). The raw `BlueprintDefinition.Category`
  stays in the data (toasts and tests read it) but no longer drives a sidebar.
- **Links between the tabs (#3105, #3106, #3112)** — `CraftingTechShipUI.Links.cs`: `JumpToRecipe` /
  `JumpToBlueprint` / `JumpToModule` / `JumpToShipBuild` open the tab, select the entry and scroll the list to its
  card (`AddCard` records the selected card's row). A blueprint's **Unlocks** (`BlueprintUnlocks.For`, now with the
  ships whose `requiredBlueprint` it is) is a set of buttons without the old six-name cut; a recipe's, module's or
  ship's blueprint line (`BlueprintLine`) carries **Go to blueprint**; an item's detail shows **Needed for**
  (`ItemUses.For`, Shared: the recipes that take it — group ingredients count —, the blueprints whose
  research costs it, the modules and ships built from it), eight buttons per kind and "… and N more".
- **Where to find it (#4845)** — the line under a missing raw ingredient and the section on an item's page
  (`CraftingTechShipUI.Sources.cs`). The facts come from **`GameContent.Sources`** (`OreSources`, Shared), built once from
  the existing definitions: planet veins and ground, flora, enemies' and chests' loot, space salvage, market counters. The
  Codex reads the same source, so the two cannot disagree. `ItemSourceText` (Client.Core) picks the words (`ui.where.*`):
  three worlds (two when it also names a tool) and three other ways under an ingredient, six worlds and every way on the
  page; worlds that never come up by chance (`OreSources.IsSpecial`) are not named. From tool tier 2 on the lines name the
  tool (`MiningRules.FirstToolFor`; for every liquid that is the fluid pump) and keep the other ways, for a player who has no such tool yet. A new ore or drop
  needs no entry. Rules that code owns are shared, not copied, where that is possible: the obsidian worlds (`HoldsObsidian`,
  asked by the generator too) and what rocks in space pay (`AsteroidRocks`, paid by the server). Any other source that code,
  not data, places goes into the small table in `OreSources`; `OreSourcesTests` fails for a needed raw material without a
  source. Water and salt (`IsAlsoMade`) read "craftable" and show their breakdown and their source line; the breakdown
  shows a recipe without a blueprint (`CraftGate.BreakdownRecipe`: the item's own, else the first that needs no pumped
  liquid, else the first), while disassembly keeps the server's first recipe. What only newer saves have (`minTerrainGeneration`)
  says so (`ui.where.older_save`) instead of leaving a blank. When exactly one wild plant of the save gives an item, its
  block name stands in for "plants and trees" (salt: finger coral).
- **Inventory search and filter (#3110, #3111)** — `CraftingTechShipUI.InventoryFilter.cs`: the backpack, cargo
  hold and Sandbox catalogue pages get a search box and a "◀ category ▶" selector stepping through "All" and the
  categories present on the page (read at click time); the hold adds an order button (as stored, category, A–Z,
  amount). The hold's list and the catalogue narrow; the backpack grid keeps every slot in place and dims the ones
  that don't match. Presentation only — no intent, no slot moves.
- **Per tab.** Crafting: category cards + ingredient have/need + disassemble. Tech: a
  per-category/tier blueprint tree with node status colours, prerequisite display, unlock cost
  have/need. Ship: module cards with stat deltas, the fleet as ship cards (stats, Active badge,
  Switch), and craftable ship types as cards (stats + cost + required blueprint).
- **Bilingual** via `Localizer` (`ui.craft.*` / `ui.tech.*` keys, en/de parity).

## Key files & classes

- `client/Assets/BlocksBeyondTheStars/Scripts/CraftingTechShipUI.cs` — the screen's shell: header/tabs, the
  category sidebar, the list/detail dispatch and the craft-result feedback. `CraftingTechShipUI` is a sealed
  partial class; each tab or page lives in its own `CraftingTechShipUI.<Part>.cs` (Inventory, Samples, Suit,
  Crafting, Tech, Ship — with the ship preview rig —, Map, Missions, Character — with the world-rules rows —,
  Alliances, Companions, Photos, Notes, Achievements, Journal), and three partials hold what the tabs share:
  `.Recipes` (ingredient rows, costs, the catalog gate and the wrappers over `CraftGate`), `.Stations` (station gates
  and the "Where?" locator) and `.Scaffolding` (uGUI cards, scroll views, search boxes and the text helpers);
  `.Categories`, `.Links` and `.InventoryFilter` hold the shared build categories, the jumps between the tabs with
  "Needed for", and the inventory search/filter; `.Path` draws the path pages, `.Cards` the cards of recipes, modules and ships, and
  `.Celebrate` with its class `UnlockCelebration` the moment after a research.
- `src/BlocksBeyondTheStars.Client.Core/CraftGate.cs` — the crafting rules, engine-free (#2932). `Check` names the
  first gate that blocks an order of N crafts as a `CraftBlock`, in the order of the reason line: in Creative only the
  room for the result; otherwise blueprint, materials, then the factory terminal or the recipe's station, and last
  the room for the result (the market gates left with the barter recipes, epic #4243). Materials and room are checked for the whole
  ×N order, as the server's `HandleCraft` does (#2937): the detail page asks for the stepper's count, the list cards
  for one craft. The menu maps each value to its `ui.craft.*` line. Beside it: `ResultFits` (the client's dry-run of
  the server's `MaterialPool.CanFit` over the scaled outputs), `Owned` / `HasAll` (what `MaterialPool.Count` / `Has`
  count: backpack, hold while aboard and the worn gear, each with the pieces the bio lab changed — the variant rule is
  the shared `ItemMods.IsChangedVariant`, #2937), `MaxCraftable`, `ReachTier` and `DisassembleRecipe`. The menu hands
  it a `CraftGateInput` (plain values plus two answers only Unity can give — the factory terminal and the station —
  as delegates bound once).
  `CraftGateTests` (Client.Tests) pins the order and checks `ResultFits`, `Owned` and `HasAll` against the server's
  `MaterialPool`.
- **Item groups (#2958).** An ingredient or a research cost may name an item group —
  `{ "item": "wood_log", "group": "logs", "count": 2 }` takes any log (`wood_log`, the pale `wood_log_b`). Members carry
  `"group"` in `data/items.json`; `GameContent.GroupMembersOf` lists them in item order. `item` stays the representative:
  the name a row falls back to, the crafting depth, what a disassembly gives back — and it is used up first, the other
  members after it. `MaterialPool.Count/Has/Remove/CanFitAfterRemoving(ItemAmount)` and `CraftGate.Owned(ItemAmount)` read
  the group the same way (`CraftGateTests` pins the parity); the ingredient rows name it as the group
  (`itemgroup.<group>.name`, "Logs (any kind)"). Wish templates carry `group` too, and the coined objective keeps it
  (`MissionObjective.TargetGroup`). The validator rejects an unknown group and a representative outside its group.
- Data sources: `ItemDefinition` (category/tool/effects), `RecipeDefinition`
  (station/blueprint/inputs/outputs), `BlueprintDefinition` (category/prerequisites/costs),
  `ShipModuleDefinition` / `ShipDefinition` (stats/cost/blueprint), `Game.OwnedShips`, and the build categories of
  `data/categories.json` (`GameContent.Categories`).
- A recipe card and its detail page are titled with the output item's name — unless the recipe carries its own
  optional `nameKey` / `descriptionKey` (#2544, `RecipeTitle`): a second recipe of the same item that must read
  differently, like the hand-built **Wooden boat** (`boat_wood`) next to the workshop's **Boat**. The search box
  matches that title too. A factory twin keeps its "· Factory terminal" suffix.
- Every detail pane's description (crafting, catalog, inventory, tech, ship module) is one block that grows with its
  text (`AddDetailDescription`, #2545: at least 80 px, else `preferredHeight`) — a fixed 80 px box let long texts run
  into the ingredient rows below.
- Backend: blueprint sync (unlocked-blueprints push → client `Unlocked` set); station gates + locator in
  `GameServerStationAffordances.cs` (`StationsInReach`, `LocateStationIntent`/`StationLocation`); the ship
  structure emits station markers (`medbay / cockpit / workshop / cargo / quarters / console` — see
  `GameServerSpaceStructure.cs`; the phantom `lab` marker was retired in #1074, research lives at the
  cockpit). Client mapping station → block: `StationBlockKey` in `CraftingTechShipUI.Stations.cs`; station → module:
  `CraftStationText.ModuleKey` (Client.Core, mirrors the server's `StationModuleFor`); the world-side look-at prompt
  is `Game.AimedStationBlock` (#1073).

## Design notes

- **uGUI over IMGUI** for these screens to get polished cards/tree and DPI-independence; other legacy
  tabs migrated into the same screen over time.
- **Material source is the pool** of inventory + ship cargo, shown explicitly, so have/need reflects
  what you can actually use.
- **Inventory ↔ cargo transfer** lives in the Inventory mode tabs. The *Inventory* tab offers a
  bulk **"Stow all materials in cargo"** button (loose materials/components only — the server filters
  by item category, like a storage crate) and a per-item **"Move to cargo hold"** in the detail pane;
  the *Cargo Hold* tab shows a **used/total** capacity readout, **"Take all out"**, and per-item
  **"Move to inventory"**. All of it is gated on `AboardShipNow()` client-side and re-validated by the
  server (`MoveCargoItemIntent` → `GameServerCargo.MoveCargo`, which requires `AboardShip`). On foot the
  cargo tab shows a "step aboard" hint instead of dead controls. Capacity comes from
  `InventoryUpdate.CargoSlotCount`. The optional *auto-stow on boarding* comfort toggle is purely
  client-side: `GameBootstrap` watches the not-aboard→aboard edge and fires the same bulk intent.
  **Single stacks and amounts (#2729):** the intent carries the contractless-additive `FromSlot` (a slot of the
  source side; -1 = none) and `Count` (0 = whole stack / every stack). The server moves exactly that stack
  (`MoveSlot`, optionally a part of it) or `Count` items across the item's stacks (`MoveCount`, last source stack
  first; the destination tops up its stacks before opening new ones, `maxStack` respected), and rejects with
  `@srv.cargo.full` / `@srv.cargo.backpack_full` when nothing fit. An older client sends neither field (every stack,
  as before); an older server ignores them. On the *Cargo Hold* tab each card has a **"Take"** button (that stack;
  Shift = every stack of the kind); the detail pane offers **This stack / All of this kind / How many? (1, 5, half)**
  in the page's direction, the slot remembered in `_stackSlot` and resolved by `Client.Core`'s
  `CargoStackPicker` (which also computes the amounts). The crate screen's `MoveContainerItemIntent` gained the same
  `FromSlot`, so a click stores the clicked backpack stack rather than the first one of that item.
- **Tech-tree layout** is a simple per-category column/tier layout (no physics) — deliberately chosen
  to stay legible as blueprint count grows.

## Known gaps / deferred

- The full **3D ship-expansion preview** is deferred; the Ship tab uses cards + a stat-delta preview.
- Have/need rows now carry a source tag — *craftable* (`GameContent.CraftDepth > 0`) vs *raw resource* —
  and a craftable ingredient the player is short of lists the materials for the missing amount one recipe
  level deep (`IngredientRow`, #1016). A deeper "which planet? cargo? reward?" popover remains deferred.
- Inventory (#2110): the **Backpack** page is a nine-wide slot grid — the backpack rows (slots 9..35) and, under a
  line, the quick-bar row (0..8, numbered); aboard, **Stow all** sits on top. Click-to-pick / click-to-place
  (`_pickKind`/`_pickIndex`), the hotbar swap's model, so mouse, touch and gamepad behave alike: two clicks →
  `MoveItemIntent`. The detail pane offers **Wear / Take off** for a wearable item. The Cargo page stays a card list.
  Gear works only while worn (`GameBootstrap.Wears`).
- Suit page (#2288): a **paper doll** (`BuildSuitPage`) — the armour / oxygen / insulation status line, a simple figure
  drawn from holo shapes with thin lines to its slots (head, chest, legs, feet on the left; back, tank, liner on the
  right; the four module slots of #2293 in a row under it), the passive hint, and **Can be used actively**: the worn
  lamp (light stones included), jetpack, glider, rocket hang glider and stealth suit with their real controls (`HudUi.GlyphText` / `HudUi.JumpGlyph`; the ACT list on
  a tablet). The slots are `AddGridSlot` buttons, so the pad walks them by geometry. Clicking any slot opens the
  **slot picker** (#2289, `ShowSlotPicker`) and a worn piece also fills the detail pane (Take off there too).
- Disc socket (#3354): the twelfth slot, `EquipSlot.Disc` (`equipSlot: "disc"` — the Song Discs Hearing, Calm and Light).
  The paper doll shows it under the liner, its line pointing at the chest, while the obsidian chest is worn — or while a
  disc still sits in it after the chest came off, so it can be taken out (`ShowDiscSocket`). The server refuses a disc
  there without the obsidian chest (`@srv.equip.disc_needs_obsidian`), raises `disc:inserted` when one goes in, and a disc
  works only while the chest is worn (`GameServer.HasActiveSocketDisc`): Hearing shows the Echoes, Calm makes Soundraks
  ignore the wearer, Light is the glow above. The whole obsidian set also gives quiet steps — a hunter notices its wearer
  only within half its range (`GameServerObsidianArmour.cs`).
- Hidden blueprints (#3350, the Sounders): `sounder_spindle`, `sounder_resonance`, `sounder_obsidian` and `sounder_voice`
  carry `hiddenUntil: milestone:snd:disc:<disc>` — each shows in the research screen only once the Song Disc that carries
  it is decoded (the note-key minigame, [MINIGAMES_AND_WIKI.md](MINIGAMES_AND_WIKI.md)). They cost obsidian, crystal and
  rune stone; `sounder_voice` unlocks no item but the melody block's Sounder instruments (a `features` line).
- Slot picker (#2289): its own canvas at sort 61 over the menu (`UiKit.AddModalOverlay`, `UiNav` on it, the menu's
  nav suspended while it is open; Esc / pad B close it first — `GameMenu` asks `CloseSlotPicker()` before closing the
  menu). One row per fitting stack (`EquipSlots.Accepts`) from the backpack and, aboard (`AboardShipNow()`), the cargo
  hold — icon, name, an effect summary from the item definition (`EffectSummary`, `ui.equip.effect.*`) and a
  Backpack / Cargo hold badge; a module already worn in another module slot is left out. The piece worn there now sits
  on top, marked Worn, with Take off (`UnequipItemIntent`). A row sends `EquipItemIntent { FromSlot, Slot, FromCargo }`
  (the server validates slot and hold). With nothing to wear the picker offers **Show recipe** (the first
  recipe for the slot whose blueprint is known → `JumpToRecipe`) or names where to research it; on foot a line says more
  may wait in the hold. `JumpToRecipe` switches the page itself (`ShowMode(Crafting)`) so a jump from another tab keeps
  its selection.
- Worn gear on the body (#2294–#2297): `PlayerAvatar.SetGear(int)` takes the `GearLook` mask — the local player builds it
  from the worn slots (`GearLook.Mask(Game.Wears)`, rebuilt only when it changes), `RemotePlayers` passes the worn part of
  the presence's `Gear` (`GearLook.Worn`, #4917; the states lamp lit, carrying and lying are read from the whole mask). Titanium pieces use the `avatar_armor_titan` texture in blue-silver plus a helmet crest,
  shoulder pads and knee guards; the spring boots stand on a silver coil (`SpringStretch` on every jump, `SpringCompress`
  on a landing — remotes derive both from their interpolated height; the coils' state is `AvatarBoots`); the grav boots (#4918,
  `BuildGravBoots`, boots style 6) are dark boots on a thick turquoise sole that lights itself, so it is bright on every preset;
  the glow round it is the bloom of Medium and High; the glider is a folded pack whose wings
  (`avatar_glider`, orange) unfold over 0.3 s on `SetGliding(true)` (local `PlayerController.Gliding`, remote
  `PlayerPresence.Gliding`) and replaces the jetpack on the back; the rocket hang glider (#4919, below) is its own shape; the suit battery is a pulsing cyan cell on the belt.
  #3290–#3292: three bits per slot above the old ones (`GearLook.HeadStyle`/`ChestStyle`/`LegsStyle`, bits 16–24; 0 =
  classic, 1 guardian, 2 robber, 3 flower; the generic Helmet/Chest/Legs bit stays set) pick a set's look, drawn in
  `PlayerAvatar.GearSets.cs` instead of the classic plates of that slot: guardian = dark plates with small self-lit blue
  accents (#4502: the escort wing's blue, `EscortGuardLook.LightRgb`; red is the enemy machines' colour) and a helmet closed at the front with a blue slit (#4679: the boxes are plain data in
  `GuardianHelmet`, Client.Core, held by `GuardianHelmetTests`; the face under it is not drawn), robber = cloth mask with filter canisters and grille
  (the mouth hides under it and comes back) and a black jacket with a collar, flower = a blossom wreath and bracelets.
  #3337: style 4 = the Ressaw diving suit — milky white plates with the G.D.S. purple (#4B2A78) and red (#8A1C24) trim: a
  round, stepped dome helmet with an octagonal porthole that keeps the face visible (the avatar shader is opaque-only), a
  chest plate with a glowing air gauge and a red belt, thigh and shin plates, and the first set boots — their style took
  a fourth slot (`GearLook.BootsStyle`, bits 25–27; the generic Boots bit stays set, so older clients draw plain boots).
  The presence gained no field: a full-suit presence is still one uncompressed message (`RessawGearLookTests`).
  #4573: the mask's last free bit, the sign bit (`GearLook.LyingInBed`), is no gear but a state like `LampLit`: this
  player lies in a bed. Test it with `GearLook.Has`, never with "greater than 0" (see
  [NPC_ROUTINES.md](NPC_ROUTINES.md) § "A player in a bed").
  #3354, the Sounders' obsidian armour: style 5 (`GearLook.StyleObsidian`) in all three slots — near-black glassy plates
  with thin self-lit violet seams and two tall ear fins on the helmet (`PlayerAvatar.Obsidian.cs`); chest style 6
  (`StyleObsidianGlow`) is the obsidian chest with the light disc in its socket. The one new bit, `GearLook.SocketDisc`
  (bit 28, above the boots' style bits; only with the obsidian chest), draws a round disc on the chest; with the light disc it shines and a small
  violet-white point light (mirrored into the FX lights like a glowing creature) makes the wearer glow softly — other
  players see it too. The presence gains no field (#3234).
  #4446, the DISTRU protective suit: style 7 (`GearLook.StyleDistru`) in all four slots — the last value three style
  bits hold (the next ones use the fourth bit, below). A closed yellow hood (#F2C81E, folds #C79C12) with
  a black mask (#1C1C1F), a grey filter and cheek tubes (#3A3A40) and a glass eye strip (#9FE8FF); the chest plate, arm
  and waist cover in yellow, a black backpack that encloses the suit's own pack (left out under a jetpack or the glider)
  and a hose over the left shoulder; yellow leg and shin plates; black boots with a yellow rim
  (`PlayerAvatar.Distru.cs`). `PlayerAvatar` may not gain state (#4319), so its five materials are found again by name
  in the figure's own material list (`DistruMaterial`) instead of five new fields. An older client meets style 7 in the
  `default:` branch of each `Build…Set` and draws the plain piece of the slot (the generic bit stays set).
  **The fourth style bit (#4917):** all 32 bits of the mask are taken, so a slot's titanium bit doubles as the fourth bit
  of its style. Style bits 0 plus that bit = the titanium piece, as ever; any other value plus that bit = the value + 8.
  Every slot so holds 9–15 as well, with no new field and no new protocol version; a client from before reads the three
  bits and draws the set of the value minus 8 (titanium where the slot has none). `GearLook.Piece(slot, style)` writes a piece, `HeadStyle` … `BootsStyle` read
  it, and `GearLook.IsTitan(mask, titanBit)` asks for titanium (never test the titanium bit alone). Given away: 13 in all
  slots = the Aquaris armour (`StyleAquaris`; older clients draw obsidian), boots 6 = the grav boots (`StyleGrav`), the
  jetpack and the glider bit together = the rocket hang glider (`RocketGlider`), `LampLit` without `Lamp` = light stones that
  shine (`LightStonesLit`; the lamp's beam needs both bits). Still free: 9, 10, 11, 12, 14 and 15 in every slot, 2 and 3 for
  legs and boots, 6 for head and legs. The full table stands in `GearLook.cs`; `GearLookRoomTests` fails when two items of a
  slot share a code. A style a client does not know is drawn as the plain piece of the slot. There is no room left for
  another back item or another state: that takes a new layout of the 32 bits and a new protocol version.
  **Two kinds of lamp (#4928):** `SuitEquipment.IsLamp` is every worn lamp the lamp key switches, `IsBeamLamp` only those that
  throw a beam (the suit lamp and the Ressaw lamp). Light stones (`lightStones` in the item data) are a lamp without a beam;
  with both worn the **stones win** and the beam rests, because everybody starts with a suit lamp on. `SuitEquipment.ShineOf` is
  the one rule (dark, beam or stones) and `GearLook.WithShine` writes it into the mask: while the stones shine the `Lamp` bit is
  left out. The Ressaw lamp's night sight hangs on the lamp key alone, so it goes on beside the stones. The own player asks `PlayerController.LightStonesOn`, others are read from
  the mask with `GearLook.LightStonesLit`.
  **The Aquaris armour (#4930):** `SuitEquipment.AquarisSuitComplete` asks for all four pieces (`aquarisSuit`), and
  `AquarisSuitRules` holds what the full set does **in water only**: swimming at 0.90 of the walking speed instead of 0.62, half
  the air use (never below the floor of 0.45 that all air savers share), and 1.5 times the sight, at most 64 m
  (`UnderwaterView.FarFor`). Nothing on land, in a dense gas or in a glowing liquid. The client asks
  `GameBootstrap.WearsAquarisSuit()`, which keeps its answer until the worn gear changes.
  **Closed suits (#4747):** plates leave the joints free, but the DISTRU suit and the Ressaw diving suit are one piece.
  `Client.Core/ClosedSuit.cs` says from the mask which body part wears what: the chest piece closes shoulders, arms and
  elbows and gives the hands gloves, the leg piece closes pelvis, legs and knees; the feet are the boots' business.
  `PlayerAvatar.ClosedSuit.cs` lays that cloth on inside `ApplyBodyPaint`, after the figure's own colour or painting and
  before the cloak's glass, and `SetGear` runs those parts again when a closed piece comes on or goes off — so every order
  of clothes, dye, painting and cloak ends in the same look. The first-person hand asks `SuitSleeve` for the same
  colours. A new closed set is one more style in `ClosedSuit` and its two colours. Tests: `ClosedSuitTests`.
  **Aquaris stone armour (#4930):** style 13 (`GearLook.StyleAquaris`) in all four slots: 51 plates of glyph stone that hover
  about 3 cm off the suit (helmet 7, chest piece 28, legs 10, boots 6), no closed suit. `Client.Core/Aquaris/AquarisArmour.cs`
  holds every plate in the frame of its joint; the plates of one joint are one shared mesh on one shared material, so a whole
  armour is twelve draws and no figure makes a mesh or a material of its own (`AquarisPlates.cs`). They breathe 6 mm outward in
  four seconds by their transform alone; with Reduced effects they stand still. `AquarisArmourTests` measures the gap to the
  suit, and that no plate reaches into another one, a pack, the open glider, the rocket pods, the lamp or the battery while the figure stands,
  walks, runs (with `HumanGait`'s own stride) or sits. A new gear box on the trunk or the head belongs into that test.
  **Light stones (#4929):** worn stones with `lightStones` in `data/items.json` shine on the lamp key instead of a beam
  (`GearLook.LightStonesLit`; the stones win over a worn lamp). `LightStones.cs` sits on the figure, own or remote: one entry in the effect
  lights (`FxLights`, warm white, 14 m, on every graphics level; like all of them it shines through walls) and the stones, which
  circle the figure at 1 m, one round in twelve seconds. In first person the same stones hang still at the lower left of the
  view. Numbers and places: `Client.Core/Aquaris/LightStoneOrbit.cs`, tests: `LightStoneTests`.
  **Clearance (#3752):** no face of a plate may lie in the plane of a face of the body box it covers — two such faces
  flicker against each other and the skin's colour flashes through the plate. The body boxes under the plates (pelvis,
  abdomen, chest, shoulders, upper leg) and the two plate boxes every set draws (`ChestPlate`: back 2 cm behind the body's
  back, front at z 0.21 where the sets' trim sits; `LegPlate`: 5 mm deeper than the pelvis in front and behind, 5 mm
  behind a knee pad's front) live in `Client.Core/AvatarArmourFit.cs`; `AvatarArmourFitTests` holds the rule
  (`ShareAFace`) and that every set draws the shared boxes. A new set's plate goes through the same boxes — or gets its own
  box there and a line in that test. The suit's chest panel and its status light hide while a chest piece is worn
  (`PlayerAvatar.ArmourFit.cs`).
  The own stealth cloak (`Game.Stealthed`) turns the third-person figure into shimmering glass (`SetStealthShimmer`) —
  other players never see a cloaked player at all. Movement: the spring boots scale the ground jump's impulse by
  √(1 + `SuitEquipment.JumpBoost`), the grav boots have rules of their own ([GAME_FEEL.md](GAME_FEEL.md) §1.1); holding Jump while falling with the glider where there is air (an atmosphere, below
  its line, no spacewalk/zero-g) brakes the fall to a 2.5 m/s sink and sails forward at ~8 m/s along the view (W 10,
  S 4, A/D sideways, gales drift it), reported by edge with `SendSetGliding`; a menu keeps an open wing, every place that
  cuts the jetpack folds it, a server refusal ("glider") folds it until Jump is let go. The HUD energy bar's full mark is
  `GameBootstrap.SuitEnergyMax` (150 with the battery).
- **The rocket hang glider** (#4919, `rocket_glider`, an idea of Felix): one back item with the `thrust` **and** the `wing`
  property. Nothing asks for the jetpack or the glider by name any more: the server asks `EquipmentSystem.WearsThrust` /
  `WearsWing` (switching on, the Guardian train chase, taking gear off), the client `GameBootstrap.WearsThrust` /
  `WearsWing`. No new message and no presence field: thrust and wing travel as the jetpack's and the glider's do, and
  `PlayerController.SwitchFlight` always sends the old mode's "off" before the new one's "on".
  - **Rule:** `Client.Core/RocketGlide.cs`, Unity-free, one `Step` per airborne frame. Jump = rocket (the jetpack's push,
    top speed and 9 energy/s). The wing opens by itself in a **real fall** — the rocket burned 0.25 s since the last ground,
    or the feet are 1.5 blocks under the take-off — once the fall is faster than 2.5 m/s, Jump was free for 0.35 s (or the
    energy ran out), Crouch is free and more than 5 blocks are free below (one ray, asked only when all the rest says yes).
    Open: 2.5 m/s sink, 10 m/s forward, 3 m/s sideways, 6 m/s² to gain or lose speed, 12 with back held, a gale drifts
    2.5 m/s. In a real fall with air the body never falls faster than min(10, 0.9 × the world's safe landing speed), wing or
    not. An empty tank with Jump held latches the rocket off until Jump is let go (an ion storm would otherwise switch
    between rocket and wing every few frames). Without air only the rocket works.
  - **With the grav boots** (#4918): their jump comes first, the rocket waits until the rise is down to its own 6.5 m/s (`Thrown`).
    A flight the rocket or the wing carried ends standing, also when the wing was folded on the way (`RocketGlide.Carries`, read by
    `_grav.Air`). A short fall off an edge, too low for the wing, bounces as always, at the capped speed. `RocketGliderWithBootsTests`.
  - **World side:** `RocketFlight.cs` (air, wind, the ray, the wall loss, the first-person wing) behind the partial
    `PlayerController.RocketFlight.cs`. Anything that carries the body — ground, water, ladder, wall, rope, seat, train, free
    flight — calls `Rocket.Held` through `PlayerGlide.Held`.
  - **Calculated reach** at 0.35 / 0.8 / 1 / 1.6 g: 419 / 371 / 361 / 343 blocks with 100 energy, 616 / 553 / 539 / 514
    with the battery; `RocketGlideTests` flies them, together with the roof landing, the late Crouch and the storm.
  - **Figure:** `PlayerAvatar.Wing.cs` (`AvatarWing` holds the wings of both gliders) draws two pods and a rolled sail when
    folded and 16 boxes when open, hung from the back; `Client.Core/RocketWingPose.cs` holds the sizes, tilts the body from
    12° hanging to 78° at 8 m/s (`PlayerAvatar.SwimLevel`) and puts the hands on the bar, the elbows down and the
    struts outside them; a right hand with an item stays behind the bar (`RocketWingPose.ItemArm`).
    `AquarisArmourTests.RocketWing.cs` measures that no part of the open wing reaches into the figure or its stone armour. The
    tilt comes from the figure's real speed, so other players show it with no data of their own. The flames burn at both pods.
  - **First person:** `FirstPersonWing.cs` shows the front edge, the bar and the left hand on it; the right hand keeps its
    item (`Viewmodel.Wing.cs`, `LeftHandFree`). A rifle (#4920) stays in the right hand alone while a wing is open, in both views: its
    left hand lets go first (`LeftHandBusy`, `RifleHands.LeftOnGun`) and is then the one on the bar.
