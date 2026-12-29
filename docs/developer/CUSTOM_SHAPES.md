# Player-designed block forms ("Eigene Formen")

Issues #842–#847. A player sculpts a block form out of micro cubes, saves it under a name, and crafts it
from any material. This is the geometry counterpart of the paint designs in
[the paint feature](../../src/BlocksBeyondTheStars.GameServer/GameServerPaint.cs), and it deliberately
copies that feature's structure wherever it can.

## Why this needed no migration

The form already travelled as a number before this shipped. `ItemKey` carries a **2-hex shape index**
(`stone#s0d`) and `ShapeCode` reserves **6 descriptor bits** for it — of 64 possible values only 19 are
built-in forms, so **45 indices were free**. A player-designed form is simply one of those indices whose
geometry lives in a per-save registry. Crafting, the item key, placing, chunk storage, persistence, the wire
format and mining therefore needed no new field at all.

Since #1846 the top three indices (61–63) are built-in furniture forms, which left **42** player forms
(indices 19–60). Since #4334 (save version 28, protocol 15) the form index is **8 bits wide**: the low six bits
stay at descriptor bits 2–7, the two high bits moved to bits **30–31**, and the cell of a form over several
blocks shrank to bits **27–29** (cells 0–7; a form spans at most eight blocks, so bit 30 was never set). Every
descriptor an older save holds keeps its meaning bit for bit, so nothing is migrated — but a descriptor whose
form is 128 or more is **negative** as an `int`: "no shape" is `== 0`, never `<= 0`. The 256 values split up:

| index | meaning |
|---|---|
| 0–18 | built-in forms |
| 19–60 | player forms (the old range) |
| 61–63 | built-in furniture (bed foot, bed head, bench) |
| 64–149 | player forms (the new range) — **128** per save in all |
| 150–238 | reserved for future built-in forms, handed out from 255 downward |
| 239–244 | built-in bitmap ship parts (#4765): running light, pipe, antenna, gun muzzle, gun barrel, hull vent |
| 245–246 | the smooth corner ramps (#4762): inner, outer |
| 247–255 | built-in bitmap furniture (#4336): window frame … armchair, see below |

A reserved index that no built-in defines yet (`ShapeCode.DefinedReservedForms`, filled from
`BuiltInBitmapForms` plus the two corner ramps) is no form at all: it reads as a plain cube everywhere and never throws. `ShapeCode.CustomShapeIndices()` walks the two player ranges in
hand-out order (19..60, then 64..149). `ItemKey` already carried two hex digits (`stone#s95`), so item keys
needed no change either.

## The bitmap format (`Shared/World/CustomShape.cs`)

- A micro-voxel grid, **8×8×8** (default) or **4×4×4**, one lowercase hex char per cell, row-major with x
  fastest then z then y. Self-describing by **length**: 512 or 64 chars, no version byte.
- `'0'` = empty, anything else = filled. For the server, validation, the box budget and collision every non-zero
  value is the same. Since 2026-11-22 the client reads the value as a **colour slot** — `1` main, `2` second, `3`
  accent, `4` dark, `5` glow, `6..f` as main — and merges the cells per slot for drawing only
  (`Client.Core/Forms/ShapeColourSlots.cs`, `ShapeColourSlotRule.cs`; [LOOK.md](LOOK.md) §13). An older client draws such
  a form in one colour; a form authored by a newer client never fails validation on an older server.
- `IsValidVoxels` additionally rejects the two degenerate cases: an **empty** grid is nothing, a **full**
  grid is a cube. Neither may burn a registry slot.

### The greedy merge and the box budget

`Merge` collapses filled cells into axis-aligned boxes (grow +X, extend +Z, extend +Y). It is integer-only
and deterministic **on purpose**: the server validates the box count with exactly the code the client meshes
from, so the two can never disagree across platforms.

`MaxBoxes = 48` is the render/collider budget. Each box costs 6 quads / 24 vertices / **12 collider
triangles**, so the worst legal form is a bounded multiple of a plain cube. The chunk mesher feeds shaped
geometry into the collider stream and the synchronous `MeshCollider` cook is the most expensive thing a
remesh does — which is why the **server refuses** an over-budget form at registration rather than letting
clients discover it. `CustomShapeTests` pins the arithmetic; the frame-time half is a playtest measurement.

## Built-in bitmap forms (#4336)

Some built-in forms are drawn from a bitmap instead of hand-written geometry: the armchair (255), the left and right
sofa end (254, 253), the stool (252), the wall shelf (251), the bookcase (250), the counter (249), the planter box
(248) and the window frame (247). Their table is `Shared/World/BuiltInBitmapForms.cs`: one row per form with its
`BlockShape` member, its `ui.shape.*` key, whether it is a seat, how it stands in Auto, and an 8³ bitmap in exactly the player-form format
above (colour slots included — legs, plinths and soil use the dark slot `4`, the counter top the second slot `2`).

The same table holds six small **ship parts** (#4765), made to be put on a hull in dozens, so each is a handful of boxes
(4 to 8, pinned by `BuiltInBitmapFormsClientTests`):

| index | form | look, at yaw 0 and up-face 0 |
|---|---|---|
| 244 | `HullVent` | a full plate two micro cells high: a rim, a dark bed, three slats along X |
| 243 | `GunBarrel` | a round barrel along Z over the whole cell, a dark collar at its local −Z end |
| 242 | `GunMuzzle` | the same barrel ending in a square muzzle with a dark bore at local +Z |
| 241 | `Antenna` | a foot, a short mast and two thin rods up to the top of the cell |
| 240 | `PipeRun` | a round pipe along X on two dark feet, open to both cell sides |
| 239 | `RunningLight` | a flat dark housing with a glowing strip along X (colour slot 5) |

A gun fires toward its **local +Z**, which is the bow of a ship at yaw 0. A muzzle in the cell after a barrel of the same
yaw carries the barrel on; pipes in a row are one pipe.

- **Server:** they are ordinary built-in forms. `ShapeCode.IsBuiltIn` / `IsValidShape` accept them, so they are
  crafted (`HandleShapeCraft`), placed, stored, saved and mined by index like the chair. They never enter the
  per-save registry: never sent in a `CustomShapeList`, stored, edited, wiped or counted against the 128
  (`CustomShapeBook` and the registry take `IsCustomShape` indices only).
- **Client:** `ShapeCode.IsBitmapForm` (a player form or a defined bitmap form) routes them down the player-form path
  in `BlockShapeGeometry` — per-slot boxes, the collider, the soft edges on the tiers that soften player forms — with
  the bitmap read from the table instead of the registry. The icon factory draws their front silhouette and shades
  the columns whose front cell is the dark slot, so the legs read as legs. Right-clicking one with the shaping tool
  opens a copy in the form editor as the start of an own form; the built-in itself is never edited.
- **Behaviour:** the seats (armchair, both sofa ends, stool) are in `FurnitureShapes.IsSeat` and
  `FurnitureShapes.SeatForms` (the base index's seat list), so players and settlers sit on them with the chair's
  pose — seat top at 0.5, backrest toward local +Z. Every bitmap form is "no floor" for NPCs
  (`NpcFooting.IsFurnitureForm`), turns with the template like the chair (`TemplateTransform.PointsAlongYaw`), and a
  mirrored template swaps the two sofa ends (`BuiltInBitmapForms.MirrorOf`; every other form is symmetric across X).
  Only the counter fills its cell for `BlockShapeFacts.CanEnclosePlayer`.
- **Auto orientation:** unlike every other form, bitmap furniture never tips in Auto
  (`BuiltInBitmapForms.TryAutoOrientation`, the one rule both sides call). Against the side face of a block it stands
  upright with its back (local +Z) to that block; on a floor or ceiling face its yaw is the player's heading, as for the
  chair. The client's `PendingPlacement` applies it with the clicked face and sends the result as an explicit up-face
  and yaw, so the ghost and the placed block agree; the server applies it to an intent without an up-face
  (`GameServerPlacement.PlacedFormDescriptor`), where the surface its scan finds stands in for the clicked face (floor
  first, then the walls). A yaw or an up-face chosen on the rotate key wins, so all 24 orientations stay reachable.
  The ship parts have rules of their own (`BuiltInBitmapForms.AutoStand`): vent, antenna, pipe and light rest on the clicked
  face like a plate (`OnTheFace`, the general rule); a gun stands upright with its mouth away from the clicked block, or
  the way the player looks (`AwayFromWall`).
  A parked ship's structure edit stores no crafted form at all (a shaped item becomes its cube there), so there is no
  second path to keep in step.

**Adding a form:** take the next free index below the lowest one in the table (never at or below
`ShapeCode.LastHighCustom`), add the `BlockShape` member and a table row (the bitmap is written as readable layers:
one source line per depth row, back row first, layers y0..y7 side by side, `.` empty), its `ui.shape.*` key in
`en.json` + `de.json`, an entry in `BuiltInForms.Options`, and decide `BlockShapeFacts.CanEnclosePlayer`.
`ItemNames.BuiltInShapeKey`, the seat lists, NPC footing and template turning follow from the table. Extend the
hand-kept test lists (`CustomShapeTests.BuiltInShapeIndices`, `BlockShapeFactsTests`, `NpcFootingTests`,
`LowTechFurnitureTests`, the `EditorTextFitTests` form keys); `BuiltInBitmapFormsTests` holds the numbering (contiguous
from 255 down, the two corner ramps included), the 48-box budget and the mirror symmetry. A seat's top must stay at 0.5, since the sitting pose is the
same for every seat. Adding a form changes no block id, so it needs no save-version bump.

## Corner ramps (#4762)

`CornerRamp` (246) and `InnerCornerRamp` (245) close the corners of a ring of ramps. They are smooth like the ramp and built
face by face in `BlockShapeGeometry` (`CornerRamp`, `InnerCornerRamp`):

| form | height over the cell at yaw 0 | full sides | faces |
|---|---|---|---|
| `Ramp` | `z` | bottom, +Z | 5 |
| `CornerRamp` | `min(x, z)`, high only at the (+X, +Z) corner | bottom | 5 |
| `InnerCornerRamp` | `max(x, z)`, low only at the (−X, −Z) corner | bottom, +Z, +X | 7 |

On a shared cell side a corner has exactly the ramp's own side triangle. With a ramp of yaw `k` the outer corner stands at
its −X end and the inner corner at its +X end (both yaw `k`), and the ramp round the corner has yaw `k + 3`. Yaw and tilt
turn all three alike, so the joint holds in all 24 orientations, upside down included (`SlopeFormsTests` checks it by
calculation from the source). `TemplateTransform.MirrorShape` swaps their yaws in pairs (0 and 1, 2 and 3).
`BlockShapeFacts`: both can enclose a player like the ramp. No form but the cube seals air.

**Beside a cube and beside each other.** A cube cuts its edges with a bevel of 6 cm toward a formed neighbour. The full
side of a slab, a panel, a ramp, a low ramp or a corner ramp counts as closed, on planets, stations and ships: no face,
no bevel along it, no groove. Such a form leaves out its own full side toward a cube that fills its cell, and every side
that lies completely behind the side of the next form. A smaller side toward a cube is still drawn, because one would
look into the form past the cube's cut edge; only the collision mesh leaves it out. Glass, water, doors, painted forms,
formed devices and chunks that are not loaded close nothing: in doubt a face is drawn that nobody sees, never a hole.
Equal collision faces in a row become one inside a chunk. What each side of a turned form covers is in `FormSides`, the
joined collision faces in `FormColliderRuns` (both Shared); the mesher's part is `ChunkMesher.FormSides.cs`.

**Light on a form.** Under a closed cell each face of a form takes the light of the open neighbours it looks toward, so
the lamps of a room do not show on the outside of a wall one form thick; a face that looks at none takes the brightest.
A face that looks up borrows no more daylight than shade has (`SkylightRules.ShadeFloor`), so rain and snow stay off a
step under a roof.

Building materials have no `slope` entry in `data/blocks.json` on purpose: a roof of bricks or planks keeps its courses.

**Forms the world places.** From terrain generation 64 the structure generators set slopes, corner pieces, slabs and small
parts on their buildings ([STRUCTURE_LOOK.md](STRUCTURE_LOOK.md)). Mined, such a form gives the plain block; only a cell a
player has worked on returns the shaped item.

**Hull paint.** A shaped cell of a painted block carries paint mode 2 and the ship's colour like the cube beside it (#4761);
a dye still wins, and a painted design is its own surface.

## Registry lifecycle (`GameServerCustomShapes.cs`)

Mirrors `GameServerPaint`: register once per save, dedup by content hash, persist, broadcast to every joined
session, and push the full list to a newcomer **before the first chunk** so blocks carrying a form mesh
immediately instead of flashing as cubes.

Since protocol 15 (#4334) that push is **split into parts**: 128 multi-cell forms of eight 512-char bitmaps
would make one message of over half a megabyte, so `SendCustomShapes` sends one `CustomShapeList` per batch of at
most `MaxCustomShapeListChars` (200 000 chars of voxels + name + owner, in id order; a single larger form still
travels alone). The client **merges** every list it receives (`Client.Core/Forms/CustomShapeBook.cs` behind
`CustomShapeRegistry`) — a list never removes a form, a re-send overwrites in place, only an empty bitmap wipes.

Two deliberate differences:

| | paint designs | player forms |
|---|---|---|
| id space | 16 bit (65 535) | **128** (shape indices 19..60 and 64..149) |
| wipe | tombstone, id never reused | **frees the id** for the next designer |

Never-reuse is unaffordable at 128 slots — a long-lived world would strand. The consequence is documented for
operators: after a wipe, a block or item still holding that index adopts whatever form claims the slot next.
Forms are cosmetic geometry and a wipe is an explicit moderation act, so that trade is the right way round.

**The craft** runs through `ApplyShapeExchange`, the shared tail extracted from `HandleShapeCraft` — free
1:1, colour preserved — so the built-in forms and the player-designed ones cannot drift apart. Access is
gated on carrying `shape_tool`, checked **server-side**; a greyed-out client button is not a gate.

**Unknown indices** are treated identically everywhere: the server places a plain cube, the client meshes a
plain cube, the icon factory falls back to the block tile.

## Client rendering (`CustomShapeRegistry.cs`, `BlockShapeGeometry.cs`)

The chunk mesher runs **off-thread**, so the form bitmaps reach it as an immutable snapshot published
wholesale from the main thread — the same copy-on-write discipline `PaintDesignAtlas` uses for its UV map.
`BlockShapeGeometry` also caches built face lists per `(form, yaw, up-face, cell, soft)`; that cache is overdue on its
own, since `Build` used to allocate a fresh list for every shaped cell of every remesh. The key is built by
`Client.Core/Forms/ShapeGeometryKey.cs` (8-bit form, 17-bit key space) so its uniqueness is tested headless.

Micro faces carry **real per-vertex UVs** (the slice of the tile the box covers). Without them an 8³ form
renders as dozens of shrunken copies of the whole texture, and a degenerate UV comes out white on the
mipmapped atlas.

### Built-in forms: cut material and texture slots (#1900)

Since #1900 the **built-in** forms get the same treatment. `Face.Finish` projects every face's corners along its
dominant axis in the form's own frame — top/bottom by X,Z, faces toward ±X by Z,height, faces toward ±Z by
X,height — before yaw and tilt, so the mapping rotates with the form. A slab side shows the lower half of the tile, a
table leg a thin slice: material tiles look carved on every form. Before, each face got the whole tile, which is
how the two-cell bed ended up with two complete drawn beds on its mattress and a small bed on every board.

Some tiles are **pictures** of an object (the bed seen from above, the flower pot). A block declares that in
`data/blocks.json` with `"tileKind": "picture"` (default `"material"`) and dresses its form with **face slots**:

```json
"faces": [
  { "rect": [0.25, 0.844, 0.734, 0.766] },
  { "part": "bed_head", "side": "top", "rect": [0.156, 0.109, 0.844, 0.484] },
  { "part": "bed_foot", "side": "top", "rect": [0.156, 0.484, 0.844, 0.859] }
]
```

- `part`: a `ShapePart` name — `body`, `bed_head`, `bed_foot`, `pillow`, `headboard`, `footboard`, `rim`, `slope` — or
  `*` (default). The geometry tags each box (`Box(..., ShapePart)`); anything built face by face is `body`, except the
  slanted faces and cut side triangles of the four ramps, which are `slope` (#4761).
- `side`: `top`, `bottom`, `side` or `*` (default), in the form's own frame (a ladder plate's big face stays `top`).
- `tile`: another block key whose tile the face shows (default: the block's own tile).
- `rect`: `[x0, y0, x1, y1]` in fractions of the tile **image** (0,0 = top-left pixel as the PNG is drawn). The face is
  stretched onto it: `(x0, y0)` lands on the face's start corner, `(x1, y1)` on its end corner, where "start" is the
  lowest corner along the face's two projection axes above. For a side face `y0` is the row at its bottom edge and
  `y1` the row at its top edge; swap a pair to mirror. Without `rect` the face shows the slice of the tile it covers.
- The most specific match wins: part+side, part+`*`, `*`+side, `*`+`*` (`BlockFaceTextures.Resolve`).

The client resolves the slots once per content snapshot (`ShapeFaceTextures`) and the mesher reads a flat table.
`BlockFaceTextureTests` validates every shipped slot and fails when a block the server stamps with a form
(`PropShapes.DefaultPlaceShape`) declares no `tileKind`, or a `picture` block no slots — so a new prop cannot come
back with a picture on every face. Dedicated seamless tiles (a blanket, a board) can later replace a region by
editing only the data; inventory icons keep using the whole picture tile. The voxel view of the build editors uses
the same slots.

**Slopes on a hull (#4761).** A hull tile is a whole plate with seams and rivets, and a slope cut that picture. The hull
materials (iron, steel and insulated wall, steel floor, metal panel, titanium, both kinds of glass, the medbay, lab and
engine panel) therefore declare one `slope` slot with the calm middle of a plate. Their full sides and their cubes still show
the whole tile. A new hull tile needs its own region: pick one without a seam, a rivet or a sign.

### Cube faces, face tiles and fronts (#2124)

The same slots dress **plain cubes**, side by side — "still many blocks have the same texture on all sides". An object
block keeps its picture where it belongs and names tiles for its other faces:

```json
{ "key": "station_vendor", "tileKind": "picture", "facing": "toward",
  "faces": [ { "side": "side", "tile": "face_tech_side" }, { "side": "top", "tile": "face_tech_top" },
             { "side": "bottom", "tile": "metal_panel" } ] }
```

- A cube face is `top`, `bottom`, `side` or — for a block with `"facing"` — `front` (`FaceSide.Front`, cubes only; forms
  never produce it). A face without a slot shows the block's own tile, so a front-view picture sits on the front by
  default and a top-view picture (the workbench's tools, the hydro tray's seedlings) stays on top. `part` is `body` for
  a cube; `rect` only applies to forms (a cube face always shows its whole tile).
- `tile` names a block key **or a bundled texture that is no block** (`client/Assets/Resources/textures/face_*.bytes` —
  casings, lids, sides). `BlockFaceTextures.TextureOnlyKeys` lists those keys — plus the biome looks of #3289
  (`rune_stone_desert` …, see ART_BIBLE.md) — in ordinal order and `FaceTileBand`
  (Client.Core) deals them one slot each into the atlas's **extras band** (512..623); `BlockTextureAtlas` paints them
  and `ShapeFaceTextures` maps faces onto the same slots, both derived from the content alone. A key the band has no
  room for is logged as an error (and fails `AtlasSlotAllocatorTests`), never silently dropped. The derived band
  (984..1023 since #2851, variants + log end grain) logs when it is full instead of skipping quietly too.
- Shared casings keep the count low: `face_tech_*` (dark station machines), `face_crystal_*` (Crystal Net devices),
  `face_light_*` (clinic, press desk, bunk), `face_wood_*` (shop, tamer, quarry posts), `face_plastic_*` (gaming gear),
  `face_rust_*` (scrap machines), `face_industrial_*` (detox/decontamination, water spout, thumper), plus bespoke
  sides and tops (crate lids, forge, workbench, sage console, tank tops, the energy fence's emitter rail `face_energy_fence_top`
  on its top and bottom since #3085, …). The texture editor lists them under
  "Block sides and lids" (`TextureCatalog.GroupFaces`), and a local-pack or world override repaints the slot in place.

**The front.** `"facing": "toward"` turns the front to the player who places the block, `"away"` the way the player
looks (the watcher's and the Device Eye's eye, matching the Crystal Net direction they store). The server keeps the
front in the cube's descriptor (`CubeFacing`): a cube has no use for the **up-face** field, so a front cube stores its
front face there (2..5 = +X, −X, +Z, −Z) and the shape field stays 0 — every `ShapeCode.IsCube` check still sees a
plain cube (culling, collision, air, support, NPC footing), and the mined drop keeps only the shape index, so the
front never rides an item into a stack. **Descriptor 0 means "no front stored"**: world generation (station and
settlement templates, `RoomFurnisher`, ship layouts) and every block placed before #2124 write 0, so no generated
world changes; the mesher derives a front for those from the neighbours instead (`CubeFacing.DeriveFront`: the side
that is open with a wall behind it, then any open side, fixed order +Z, +X, −Z, −X). A stored yaw would not do —
yaw 0 is a real direction. Template rotation (`TemplateTransform.TurnShape`) turns the up-face field, so a stored
front turns with its building.

The intent's quarter turn for a front cube is a **look heading** (0 = +Z, 1 = +X, 2 = −Z, 3 = −X), not a form's
geometry yaw: in Auto the client sends the player's own heading, the rotate key walks the four headings
(`CubeFacing.FrontForPlacement`). That is the convention the Crystal Net's gates and watchers already stored, so the
drawn front and the wire direction cannot drift apart by the ±X mirror (`ShapeCode.YawFacingForward`). The placement
ghost (`PlacementGhost.ShowFacingCube`) draws the cube with an arrow on the face that will be the front, and the
top picture of a front cube is turned (`CubeFacing.TopUvTurns`) so it reads upright from in front. `BlockFaceTextureTests`
holds the data (every object block declares `tileKind`, a picture cube dresses its other faces, every tile key
resolves, face tiles are bundled and opaque); `CubeFacingTests` holds the mapping, placement, drop and the
watcher's eye.

**Devices drawn as forms (2026-11-22).** Many devices are now drawn as a form inside their cube (a client-side table of
boxes in this format's 8³ raster, `Client.Core/DeviceFormTable.cs`; [LOOK.md](LOOK.md) §12). They stay cubes for every
rule here — `ShapeCode.IsCube`, collision, culling of their own faces, the drop — and the form turns with the same front:
the stored one, or the derived one for descriptor 0. Five formed devices gained `"facing": "toward"` for it (#3936): the
workbench, `crate`, `wood_crate`, `transport_crate` and the thumper, whose top picture now turns with the front; formed
devices that look the same from all four sides store nothing. A neighbour's face toward such a device is drawn, as toward a player form.

**Outside the world (#2744).** Every other place that draws a block as a cube wears the same faces, through
`BlockCubeFaces` (client): the mesher's per-face lookup restated for one cube — own tile, cap tile, the
`ShapeFaceTextures.CubeTilesFor` slots, the `CubeFacing` front and top turn, the mesher's corner order and UV quarter
turns — plus a 24-vertex unit cube built from it (`BuildMesh`, optionally with the chunk shader's channels).
`ChunkMesher` itself is untouched (golden hashes); `BlockCubeFacesEditModeTests` holds every block with per-side or
cap tiles to the mesher's output face by face. The users:

- **The held block** (`HeldItem`, first person, the avatar's hand, other players): the cube with its front on −Z —
  the face the eye sees, since held models point along +Z — upright (the Unity primitive it used to be maps its −Z face
  turned by 180°, so a picture block stood on its head), in one shared LitColor material over the atlas. A block whose
  item key carries a dye, a glow, a form or a design — or a prop with a stamped form — is not this cube but the world's
  own mesh of it (#2776, see [HELD_ITEMS.md](HELD_ITEMS.md)).
- **Drop packets** (`DropPacketView`): the cube in the chunk material, front +Z, one mesh per block.
- **The ship and station/settlement editors** (`EditorVoxelChunkView`): a cell carries its block id; each exposed face
  takes its own tile, a front cube its stored front (`CubeFacing.Pack`, placed by the structure editor — such a cell
  is a cube now; it used to fall into the form path and draw nothing) or the open side away from its wall
  (`BlockCubeFaces.EditorFront`, the world's `DeriveFront`). A formed cell is drawn turned and tipped as stored
  (yaw and up-face, #4761), with the block's texture slots.
- **Icons** (`BlockCubeIcon`): a block whose faces differ (a cap or per-side tile) gets a small three-quarter cube —
  top, −Z front, +X side, shaded — painted on the CPU from the readable colour atlas, 64 px with 2×2 samples per
  pixel, cached per block for the life of its atlas and repainted in place when the atlas repaints (#1952). Every
  other block keeps its flat tile. The hotbar, inventory, crafting, crate and filter grids, the pickup feed, the
  editors' palettes and the form picker take it (`BlockCubeIcon.Apply` / `SpriteFor`).

**Torches and lanterns on walls and ceilings (#2683).** A light stores where it is fixed the way the ladder stores its
wall (#909): `PropOrientation.LightMount`, the form index `PropShapes.LightMountShape` (a `Post`, so any reader that does
not know the light path sees a slim stick, never a building form) and the mount in the **up-face** field, pointing away
from the block that holds it — 0 standing on the floor, 2..5 on the wall opposite that face, 1 hanging from the ceiling
(the lantern only). The client sends the face the player clicked as the intent's up-face; `PropShapes.LightForm` — run
by the server (`GameServer.LightFormAt`, the ship twin `StructureLightForm`) and by the placement ghost alike — turns it
into the descriptor when the block there can hold a light (`PropShapes.HoldsLight`: solid, not a fluid, not a slim prop),
refuses a torch under a real ceiling (`@srv.place.torch_ceiling`, before anything is consumed) and otherwise answers 0.
**Descriptor 0 means "unstamped"**: lights from older saves, worldgen and intents without a face stand upright and keep
the #2532 support reading (the floor, unless a wall beside or a block above could hold them); a stamped light falls
exactly when its own block goes (`GameServerPropSupport.LightLostItsHold`). The light's mesher path draws the stamped
wall and ceiling forms from `LightMountGeometry` (Client.Core) — cards on slices of the light's own tile, two-sided,
rigid cutout, flame/dye mode kept — before the shaped-block path is ever reached; the ghost (`PlacementGhost.ShowLight`)
draws the same cards. Nothing to rotate: a held light is not "rotatable" (no **R** cycle, no HUD hint). The mined drop
strips the form (`PropShapes.IsStampedForm`) and the Crystal Net's lit/unlit swap keeps it. `LightMountTests`
(server + shared), `LightMountGeometryTests` (Client.Core) and `ChunkMesherLightMountEditModeTests` pin it.

## Sharing (#846)

Three routes, all riding on things that already existed:

1. **Copy off a block** — right-clicking a shaped block with the tool opens the editor pre-loaded with that
   form. No message, no server change: every client already holds the whole registry.
2. **Stencil** — `shape_stencil#s<id>`. The item key carries the form index for a stencil exactly as it does
   for a block, so drop / trade / container / hotbar all work unchanged. Stamping one runs the same 1:1
   exchange a material does; the server allows the stencil as a craft source alongside shapeable materials.
3. **Share code** — `BBTS1-F-<base64 of "name\npayload">` (`Shared/World/ShareCode.cs`). Decoded through
   exactly the validation the server applies before registering, so a mistyped or hand-crafted code is
   rejected at the door. It is not a security boundary and does not pretend to be one.

The same file carries `BBTS1-D-…` for paint designs, which gained names, owner attribution and the same
export/import pair in this change.

## Moderation

`/reportshape` (player) and `/shapewipe <Player|#id>` (admin) mirror `/reportpaint` + `/paintwipe`. Reports
share the `paint_report` table with a `kind` column (`"paint"` — what every pre-existing row is — or
`"shape"`). A wipe blanks every instance of that form world-wide at once, which is the registry's advantage.

## Forms over several blocks (#1961)

A third payload next to the two legacy lengths — `"m1:WHL:"` + one 8³ bitmap per cell, footprint ≤ 3×3×3, ≤ 8
cells, one registry slot per form, the cell of a placed block in descriptor bits 27–29 (27–30 before #4334, but
no cell above 7 was ever stored). Format, server rules
(footprint check before the item is consumed, falling as one piece via `ServerWorld.ShapedBlockReplaced`, N
blocks of material for N cells) and the client side are described in
[CREATOR_SUITE.md](CREATOR_SUITE.md) §5. The small in-world editor stays a ONE-block editor; such forms are
designed in the main-menu Form Editor.

## Known limits (state these in the manual, not just here)

- Behaviour keyed on specific built-in forms — sitting, beds, campfires — does not extend to custom forms.
  They are decorative geometry. (The built-in bitmap seats above are built-ins, so they do sit.)
- Only a cube seals a room: the air fill (`GameServerAirSpace.cs`) counts an airtight block as a wall only in
  cube form, so any shaped block — a slab, a `Sheet`, a player form, however solid it looks — leaves the room
  open to the air beyond it (#3966).
- Paint works on a custom form, but a 64×64 design maps per face, so on a very fine form it reads as noise.
