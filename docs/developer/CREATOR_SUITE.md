# Creator suite — textures, forms and tool looks players make themselves

Epic #1950. Three menu editors whose results are **the player's at once, on any install** — no developer, no
rebuild, none of the original source assets: the **Texture Editor** (#1955), the **Form Editor** (#1960) and
**My Tools** (#1963). Around them: a texture source with three layers, world textures for multiplayer, forms
that span several blocks, tool models as data, and a way to send a texture to the maintainers.

In the WORLD nothing changed for the player: the shaping tool, its small editor and dyeing work as before.

```
                 Texture Editor ──┬─ "use for me"  ─► texture_overrides/  (local pack, PNG)
                                  ├─ publish (admin) ─► server registry ─► every client of that world
                                  ├─ export ─► texture_exports/<key>/ ─► tools/merge_texture.py ─► the game
                                  └─ submit ─► report inbox (category "texture") ─► pull tool ─► merge_texture.py
                 Form Editor ─────── custom_shapes/*.json  (the library the shaping tool reads)
                 My Tools ────────── settings (ToolLooks) ─► SetToolLookIntent ─► PlayerToolLook
```

## 1. One texture source, three layers (#1952)

`GameTextures` (client) answers "which pixels does key X have right now":

| Layer | Comes from | Wins over |
|---|---|---|
| Official | `Resources/textures/<key>.bytes` (+ `<key>__anim.bytes`) | — |
| Local | the player's pack, `AppPaths.Root/texture_overrides/` (`TexturePackFolder`: PNG or a PNG strip per key, `textures.json` for the speed, `icons/` for item icons) | official |
| World | what an admin of the running world published | local **and** official — *the world wins* (decision 2026-09-20) |

Since 2026-11-22 the official layer is the calm redrawn tile set of the game look ([LOOK.md](LOOK.md) §3). A tile from
the local or the world layer is a **painted** tile: the atlas exempts its slot from the look's calming mask
(`BlockTextureAtlas.CalmTiles.cs` with the rule in `Client.Core/Textures/CalmTileRule.cs`,
`GameTextures.ShowsPaintedTile`), and its ground and plant variants get only a small
brightness step — never mirrored, never cracked, a plant keeps its painted outline — so the world shows it as painted.
The same holds for face tiles, shaped blocks, animated tiles and painted creature hides.

Two per-player switches (`ClientSettings.UseTexturePack`, `ShowWorldTextures`) turn the upper layers off; the
second one is the safety valve against an unsuitable world texture. Every loader goes through
`GameTextures.TileBytes` / `LoadTileTexture`; a change raises `GameTextures.Changed` with the affected keys,
and the **block atlas repaints those slots in place** (`BlockTextureAtlas.OnTexturesChanged`, normals rebuilt,
icon caches dropped) — no chunk has to re-mesh.

**The alpha rule** lives once, in `Shared/Textures/TextureTiles.cs`, and is applied by the loader, the editor's
canvas model, the server and the client's world-texture inbox: a block tile is **opaque** (nobody paints
themselves an X-ray view), plants/leaves/fire/torch and the energy fence's gaps (#3085) are **cutout**,
creature/avatar/microfauna tiles are
**free**. Tiles are 64×64 RGBA32, rows bottom-up, up to 8 frames at 2/4/8/12 fps.

**Atlas bands** (`Client.Core/Textures/AtlasBands.cs`): slots 0–511 = blocks by numeric id
(`GameContent.AtlasTileCapacity`), 512–623 extras, 624–983 a dynamic band handed out in row-contiguous runs
by `AtlasSlotAllocator`, 984+ derived tiles (990+ before #2851 added the pale bark's end grain). Until #4268
the block band ended at 399; the room for 112 more blocks came out of the dynamic band, which still holds
45 eight-frame strips (world textures may use 40).

## 2. Texture Editor (#1955, icon mode #1962)

`TextureEditor` (MonoBehaviour) over `PixelCanvasModel` (Client.Core, unit-tested: tools, frames, snapshot
undo, alpha rule built in). `TextureCatalog` lists what the RUNNING game has — the content's blocks, the
non-block tiles under `Resources/textures`, and the item icons — never a developer folder.
`TexturePreviewRig` shows the result on a cube, on the real shaped mesh (both halves of the bed) or on crossed
cards. Hosts: `AppShell.OpenTextureEditor` (menu) and `GameMenu.OpenTextureEditor` (in a world, with
`ITextureEditorWorldHost` for publish / take back).

**The tool bar** (2026-11-22): the middle card holds Brush (B), Fill (G), Pick (I), Eraser (E), Line (L), Box (R); a
row with brush size, symmetry ↔ / ↕ and flip ↔ / ↕; a row with shift in four directions, light, contrast and colour;
the frame column with + / − frame, frame steps, speed, play, parts and fill everything. X swaps the colours, `[` / `]`
change the brush size, Alt+click picks, the right button erases.

**Soft tools and "calm when saving"** (`TextureEditor.Soft.cs`, `TextureEditor.Calm.cs`; the rules Unity-free in
`Client.Core/Textures/TileFilters.cs`, `SeamFft.cs`, `PixelCanvasModel.Soft.cs`): soft brush (S), smoothing brush (M),
smooth all, calm all (a quarter toward the mean per press), make seamless (the method of `tools/ai-assets/heal_seams.py`
without its grid alignment; alpha untouched; reports the seam before and after) and *brightness only* for the tiles the
world tints (plants, leaves, bark — the canvas shows grey). Each is one undo step. *Calm when saving* (0–100 %) never
touches the canvas model: what is saved, published, exported and submitted is the calmed copy. The draft carries the
value (older drafts read 0); because saving clears the draft, the original is kept in
`AppPaths.Root/texture_originals/<key>.json` — local only, never sent — and is reopened when the game still
shows exactly that saved version.

**Previews that show what the world shows** (`LookPreview.cs`, `LookPreviewLight.cs`, `LookBlockWall.cs`,
`LookPreviewAtlas.cs`, `TexturePreviewRig.Look.cs`, cells in `Client.Core/Textures/LookPreviewCells.cs`): a block tile
as a 3×3 wall from the real chunk mesher and block shader, a plant tile as three crossed pictures with a *World colour n
of 3* button for tinted tiles; one *As in the world / Pixels only* toggle for every editor and the session. The light
of the look is set per preview camera and restored after it. Details and tiers: [LOOK.md](LOOK.md) §16.

**Icon mode:** an item icon opens on the same 64×64 canvas — read back through the GPU
(`Graphics.Blit` → `ReadPixels`), because the build's icons are not CPU-readable and come in every size — with
free alpha and exactly one frame; saved to the pack's `icons/` folder, exported / submitted as kind `icon`.

**Pipeline safety (#1953):** `tools/ai-assets/texture_provenance.json` records who made a tile (`hand:<nick>`);
the generator scripts refuse to overwrite a hand-painted key and need `--only` for bulk modes. The calm tile set of
2026-11-22 and how to rebuild a tile of it: [tools/ai-assets/calm_tiles/README.md](../../tools/ai-assets/calm_tiles/README.md).
`tools/merge_texture.py` adopts an export bundle by **copying bytes** (no image library, no `out/` folder, no
API key), `tools/merge_material.py` adds a new block material.

**Animated tiles in the world (#1957).** An animated block keeps frame 0 in its own atlas slot (icons, the held
block, far terrain and the UI read that one) and gets all frames as a row-contiguous **strip** in the dynamic
band. Mesh UVs stay on the own slot; faces that show the block's own tile add
`16·frames + 256·speedIndex + 1024·stripStart` to their tint-mode float (`BlockTextureAtlas.AnimationCode`,
every term an exact float, the tint mode stays in the low four bits), and the **vertex stage** of
`BlockAtlas` / `BlockAtlasTransparent` moves the UV onto the strip cell of the current frame. A log's cap,
a furniture part dressed with another block's tile, a painted design and a variant tile do not carry the code.
A tile that becomes (or stops being) animated bumps `AnimationVersion` and the loaded chunks re-mesh once;
a plain repaint never needs a re-mesh. `BlockDefinition.Anim { fps }` is the speed of officially bundled
frames (`<key>__anim.bytes`). The first tile the build ships this way is the turning rotor of the `fan` block (#4269):
eight frames at 12 fps, drawn by `tools/ai-assets/calm_tiles/make_hives_gems_tiles.py`. The fan's sides, top and bottom
are dressed with other tiles, so only its front carries the code and only the front turns.

**Props (#1956).** Doors, factory machines and the station terminal are primitives with a hard-coded colour.
`PropTextures` gives each part a texture key (`prop_door_{slide,hinge,wood}_{panel,trim}`,
`prop_factory_{metal,dark,accent}`, `prop_decor_housing`) and ONE shared material per key, updated in
place when a layer gets a texture under it. No tile is shipped for these keys — the part keeps its colour and
the editor starts from it. Parts whose colour is animated every frame stay per-object and untextured.

**The Guardian's machines (#4902).** `EnemyTextureKeys` (Shared) names one key per machine and surface,
`enemy_<look>_{plates,joints,trim[,stripe|tank]}`; machines in the same plates share a look (`LookOf`: laser robot → robot,
legionary → hunter, Archive Guardian → core guard). `EnemyTextures` (client) holds the shared material of each: without a
texture the circuit plating `enemy_robot` under the look's tint (lifted by `CoatBake.Normalize` for the coloured variants) or a
flat colour, with one exactly that tile. `WorldEntities` and the Codex portraits take their materials from there, so a change
shows at once. No tile is shipped; `EnemyTextures.StartTile` gives the editor the surface as it is drawn now
(`TileTint.Multiply` multiplies as light, like the renderer). The preview builds `WorldEntities.BuildPortraitModel` and puts the
painted tile on the edited surface (`TexturePreviewRig.Enemy.cs`). The server lets a world publish exactly these keys.

## 3. World textures (#1958 server, #1959 client)

Per-save registry `world_texture(key PK, frames, fps, data, owner, owner_name, created_unix)` in all three
repositories. Payload = raw-deflated frames as base64 (`Shared/Textures/WorldTextureCodec`, hard stop on
inflate). Limits: 256 textures, 320 frame slots in total. Only **admins** publish
(`GameRules.WorldTextures`, world option *World textures: Admins / Off*; off also takes them away from every
client — they stay stored). Wire: extended tags 256–259 (`PublishWorldTextureIntent`,
`RemoveWorldTextureIntent`, `WorldTextureData`, `WorldTextureList`). The join list is **paged** (≤ 200 000
chars per page, one page per tick — a whole list can exceed the 1 MiB message cap and the browser's JSON
envelope has no compression). `/reporttexture <key>` (any player, travels as chat), `/texturewipe <key |
player | all>` (admin).

Client: `WorldTextureInbox` (Client.Core, tested) turns pages into ONE batch (one atlas repaint), lets a
publish/wipe that arrives while the list streams beat the older state in a later page, and checks key,
animation, size and the alpha rule again — a modified server cannot make terrain see-through. The world layer
is cleared with the world (the atlas is shared with the menu).

## 4. Extended message tags (#1951)

The one-byte tag space was full (243 used). Tag **254** now means "a two-byte id follows" (`NetCodec.ExtendedTag`,
ids from 256). An older peer reads tag 254 as an unknown tag, `NetCodec.Decode` returns null and the message
is dropped — exactly what happens to any message a peer does not know — so there is **no protocol bump**: an
old client on a new server simply sees no world textures and no tool looks. The golden list in `NetCodecTests` covers
both ranges. 256–259 world
textures, 260–261 tool looks.

## 5. Forms: the menu editor (#1960) and forms over several blocks (#1961)

`FormEditor` over `FormCanvasModel` (Client.Core, tested): the form as one voxel volume, layers, strokes as
single undo steps, mirror / copy below / fill / shift, footprint steppers, coarse/fine grid for one-block
forms, and `Problem()` — the same rules the server applies. It writes `CustomShapeLibrary`
(`AppPaths.Root/custom_shapes/`), the library the shaping tool reads. `FormEditor` and the tool-look editor
(§6) derive from one abstract `LayerCanvasEditor`, which owns the frame loop, the keys, layer stepping,
undo/redo, the status and hint lines and the preview stage; both canvas models implement `ILayerCanvas`
(Client.Core), so an editor keeps only its model, its paint rule and a few hooks.

**Multi-cell format** (`Shared/World/CustomShape.cs`): `"m1:WHL:"` + one 8³ bitmap per cell, footprint ≤ 3×3×3,
≤ 8 cells, every cell non-empty, box budget (48) **per cell**. It rides the existing `Voxels` string — no new
message, no new column; an older peer sees an unknown form → plain cube. **One registry slot per form.** A
placed block says which cell it is in **descriptor bits 27–29** (`ShapeCode.CellOf/WithCell/WithoutCell`; bits
30–31 carry the high bits of the 8-bit form index since #4334);
everything placed before reads cell 0. `CustomShape.CellOffset(voxels, cell, yaw)` turns cell positions exactly
like the mesher turns geometry inside a cell ((x, z) → (−z, x) per quarter turn) — server placement, sibling
removal, the ghost and the previews all go through it.

Server (`GameServerMultiCellForms.cs`): every footprint cell passes `IsFreePartnerCell` (shared with the bed's
foot half) **before** the item is consumed; the form turns but never tips. `ServerWorld.ShapedBlockReplaced`
(raised from `SetBlock` with what WAS in the cell) lets one subscriber clear the other cells — so the form falls
as one piece for the mining beam, fire, fluids, sand, bombs and stamps alike; repainting or dyeing does not
trigger it; a neighbour's cells are never touched. An N-cell form is made from N blocks and gives them back
("make one" from the crafting menu takes N; a hotbar stack becomes as many forms as it holds; form → form goes
via plain blocks; stencils stay 1:1). Not on ships/stations (a player form becomes a cube there, as before).
Client: mesher + geometry cache keyed by cell, ghost draws every block upright, the icon is the silhouette of
the whole form, the in-world `ShapeEditor` stays one-block and points to the menu editor.

**Colour slots and soft edges (2026-11-22).** Both form editors carry a five-button slot palette (`ShapeSlotPalette.cs`,
`ShapeEditor.Slots.cs`, `FormEditor.Slots.cs`): the cell value is the slot — 1 main, 2 second, 3 accent, 4 dark, 5 glow
(higher values read as main) — and `FormCanvasModel` keeps it through paint, mirror, shift, load, save and undo. The
canvas shows the slots in colour; the budget line counts the larger of the slot-merged and the slot-blind box count.
Format, server and wire are unchanged (every non-zero value is "filled" there), so an older client shows the form in one
colour. The previews (`LookShapePreview.cs`, `ShapeEditor.LookPreview.cs`, `FormEditor.LookPreview.cs`) draw the form
with its block's tile in the block shader — the in-world editor with the crafting window's material, stone without one.
What the slots and the chamfer do in the world: [LOOK.md](LOOK.md) §13.

## 6. Tool models as data (#1962) and player tool looks (#1963)

`ItemDefinition.HeldModel` (`data/items.json`, `heldModel`): boxes `{ p:[x,y,z], s:[w,h,d], c:"#rrggbb"|"tint",
g?:true, m?:"metal"|…, f?:"box"|"soft"|"chamfer"|"taper"|"cone"|"wedge"|"helix" }`, ≤ 32, validated
(`HeldModelPart.IsValid`); `f` only changes how the client draws the box, and may name a direction (`"taper-z"`,
`"wedge+z:y"`; [HELD_ITEMS.md](HELD_ITEMS.md) "Part forms"). The eleven tools that had a look of their own in code
carry it as data; `HeldItemShapes` keeps only the model every item of a KIND falls back to. `HeldItem` resolves
through `ModelResolver`, draws glowing parts fully lit and shares one material per (colour, glow).

Items without a cube model are held as **miniatures** (#2534, `HeldItemShapes.MiniatureFor` decides, the Unity side
is `HeldMiniatures.cs`): a vehicle item as the blocks `SpeederView` also draws (`VehicleVoxels`, see
VEHICLE_WORKSHOP.md), an item placing a plant or a slim prop as that one block meshed by `ChunkMesher`
(sway codes forced to the rigid prop's, so the plant does not whip about), and every other tool-less item as its
icon extruded into pixel voxels (`HeldIconVoxels`: crop → alpha-weighted downsample to 24² → front/back runs + edge
walls, vertex-coloured in `VertexColorOpaque`). The icons are imported unreadable, so their pixels come back once per
item through a blit + `GpuReadback`. Meshes are cached per vehicle kind / block / item and shared by every hand;
holders lease them (`HeldMiniatureLease`) so the LRU (64) only drops meshes nobody shows; `ReleasePartMaterials`
frees all at teardown.

A **tool look** (`Shared/State/ToolLook.cs`) is an 8×8×16 voxel model from a **fixed** palette of fifteen
colours with a glow mask (`"t1:GGGG:"` + 1024 hex digits), merged per colour into ≤ 256 `HeldModelPart`s
(`ToolLook.MaxParts`, #4912; an official model keeps its 32, `HeldModelPart.MaxParts`). It
follows the body-paint pattern: bound to the **player** and a base item key (never the item instance — some
twenty server rules compare exact item keys), `SetToolLookIntent` / `PlayerToolLook` (tags 260/261), shared
appearance throttle, ≤ 16 per player, persisted in the player snapshot, synced both ways on entering a
world.

**The appearance throttle (#2672)** is one token bucket per session (`GameServer.TakeAppearanceToken`) shared by
the face, the four body-paint parts and the tool looks: capacity **6** (also the start fill), one token back every
**2 s**. Only an accepted change takes a token — an unchanged or malformed payload returns before it. The join sends
colours, face and every painted part in one frame (`GameBootstrap`), so the burst must pass; before #2672 a single
2 s window let only the face through and the other players never saw the body paint (#2425). The long-run rate is
still one saved-and-relayed change per 2 s. `SetAppearanceIntent`/`SetFaceIntent`/`SetBodyPaintIntent`/
`SetToolLookIntent` are on the paused allow-list (`PausedMayHandle`): a player joining while the host alone holds
the world sends them in the join's poll, before the next tick lifts the hold. Client: `ToolLookEditor` (a
`LayerCanvasEditor`, §5) over `ToolLookCanvasModel` (tested); looks ride `GameMenu`'s paced appearance
queue after the join; `RemotePlayers` validates arriving looks again.

**In the hand (#4912).** `HeldItem.Build` draws a look with every box it has (`HeldItemShapes.LookParts`), also the preview of a
look over the budget. `HeldOwnLook` on the built model keeps the standard model's parts: the first-person hand grips the tool
where the standard one has its handle (`HeldHands.ForLook`), and a painted drill finds its turning bit there
(`HeldDrillBit.SpinParts(painted, standard)`) — when the painting has a clean cut between the bit and the housing; one colour
that runs through both stands still. A look of more than 32 boxes has plain edges on Low, Potato, in the browser and on phones
(`HeldMeshBudget.PlainEdges`), and a mesh that would need more than 65 535 vertices takes plain edges everywhere. The look is in
the hand on a spacewalk too. A game from before the 256 boxes drops a larger look and shows the standard tool.

**Giving a look up (#4912).** *Back to the standard look* removes it from the player's settings. On entering a world the server
sends the player the looks it holds for them (`SyncAppearance`), and `ToolLookSync` answers each one the settings no longer have
with an empty one, which the other players get. A server from before this tells nothing, so there the old look stays.

**The standard tool as a start (#4900).** `ToolLookTemplate.From(HeldItemShapes.Parts(…))` turns the parts of a tool's own model
into cells: it stays where the hand holds it, moves in along an axis where it sticks out, and is made shorter along an axis
where it is longer than the grid. Big parts first, small ones over them; every colour becomes the nearest of the fifteen; the
smallest parts go until the result needs at most 256 boxes. `ToolLookEditor.UseTemplate` puts it on the canvas as one undo step.

## 7. Reports and submissions (#1964–#1966)

Every F1 and client crash report carries `reportJson.texturePack` (replaced keys, capped — never pixels;
`GameTextures.ReportInfo` is an immutable snapshot because the crash path runs off the main thread).
"Submit to the developers" and the inbox side are described in [PLAYER_FEEDBACK.md](PLAYER_FEEDBACK.md) and
[REPORT_HOST.md](REPORT_HOST.md). **The consent wording** (`ui.tex.submit.check_1..3`) was approved as it
stands; changing what a sentence MEANS requires bumping `TextureSubmission.ConsentTextVersion`.

**Adopting a submission:** `tools/pull_submissions.py --kind texture --fetch` (the old
`tools/pull_texture_submissions.py` is a wrapper for exactly that; ships, station/town modules and avatar skins are
pulled with `--kind ship|structure|avatar`, #3262) → `tools/merge_texture.py <bundle>` →
credit the painter in `NOTICES.md` under the **nickname** they gave (never a real name) → answer the report
with *fixed in version* set (that also exempts it from the twelve-month deletion). School-club textures keep
their own rule: each one is released individually by the maintainer.

## 8. Gamepad

All three editors use `PadCanvasFocus` / `PadCanvasLogic` (#1954): Start toggles canvas mode, the stick walks a
cell cursor with repeat, A/X/Y act, the d-pad's up/down is a gated layer/frame step, RB undoes.
`PadCanvasFocus.OwnsCancel` keeps the B that leaves canvas mode from also closing the editor.

**A colour field is a button (#4899).** `UiKit.AddImage` makes pictures the pointer looks through (`raycastTarget = false`). A
`Button` on one works with the pad only: the colours of My Tools, the dyes of the Form Editor and the texture's own colours were
dead for mouse and finger that way. Use `UiKit.AddSwatchButton`; `ButtonHitGuardTests` reads the scripts for the mistake, and the
EditMode tests of the three editors check every button.

## 9. Testing

Unity-free models carry the rules: `PixelCanvasModelTests`, `FormCanvasModelTests`, `ToolLookCanvasModelTests`,
`LayerCanvasModelsTests` (both models behind the `ILayerCanvas` surface the editor base drives),
`WorldTextureInboxTests`, `TextureSubmissionTests`, `PadCanvasLogicTests`, `AtlasSlotAllocatorTests`,
`HeldItemShapesTests`, `ToolLookTemplateTests`, `EnemyTextureTests`, `ButtonHitGuardTests`, `TileFiltersTests`, `PixelCanvasSoftToolsTests`, `LookPreviewCellsTests`,
`ShapeColourSlotsTests`, `ShapeChamferTests` (Client.Tests); `TextureTilesTests`, `WorldTextureTests`, `MultiCellFormTests`,
`ToolLookTests`, `ReportHostTextureSubmissionTests`, `NetCodecTests` (Tests). PR CI never compiles
`client/Assets` — a **local Unity build** is part of every change there.

### Editor texts fit their boxes (#3263)

Every editor builds its buttons with `UiKit.AddFitButton` (or calls `UiKit.FitButtonLabel` on a label): one line
down to 14 px, else two lines broken only **between words** at 13 px or more, else a warning in the log — never the
11 px and the mid-word break ("Spiegel|n ↕") of `UiKit.AddButton`'s Best Fit, which the rest of the game keeps. The rule
is the Unity-free `ButtonLabelFit` (Client.Core); it is re-applied when a label's text changes. Hint lines and picked
values use `UiKit.FitLabelLines` with their own sizes, one-line labels `UiKit.FitLabelSingleLine(…, 13, max)`, and an
instruction under a control `UiKit.AddMeasuredText` (as tall as its lines). Words are 13 px or more everywhere in the
editors; instructions are in the normal text colour — dim cyan is for section labels and decoration only.

- **`EditorTextFitTests`** (Client.Tests, runs in PR CI): a catalogue of every editor text — its box as the code lays it
  out, its size and rule — checked in all 14 languages (a missing community key reads English) with glyph advances
  generated from the bundled fonts in their fallback order (`tools/gen_font_advances.py` → `UiFontAdvances.g.cs`;
  re-run it after changing or re-subsetting a font). It also covers this release's new texts outside the editors (world
  list, loading stages, chat window, the dark-visibility setting). **Moving or resizing a control means updating its
  entry**; `EveryKeyTheEditorsName_IsCatalogued` fails for a key an editor names without one.
- **`EditorTextFitEditModeTests`** (EditMode, local Unity run): builds each editor screen per language and measures
  every `Text` with Unity's own `TextGenerator` — words ≥ 13 px, no word broken, nothing cut or past its box.

## 10. Known limits

- Icons are painted at 64×64 (the editor's one canvas size).
- Forms over several blocks: planets and bases only; a blueprint copy that cuts through one leaves partial cells
  (they render, nothing crashes); player forms stay decorative (no sitting, no storage).
- A tool look is announced when a world is entered — looks are edited in the main menu only.
