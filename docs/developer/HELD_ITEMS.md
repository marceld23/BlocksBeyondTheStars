# Held items — what the hand shows, how it holds it, how it changes

**Status:** current (2026-10-19). Covers #1033, #1427/#2755 (the painted hand), #1931/#1962 (tool models as data), #2278
(gloves), #2534 (miniatures), #2744 (block faces), #2776–#2778 (the block's own look, a hand on every item, the
holster and draw), #2798–#2800 (no shared planes, the scanners' handle, gun or blade by range), #2836–#2838
(materials on every part, a model for every gadget, ores held as a lump), #3898 (held-beam weapons, §7) and
#4181–#4185 (draw weapons: the energy bow, §8) and #4928/#4929 (tool values for the Aquaris gear, §10) — §7 to §10 are the
parts of this document the server decides.

The selected quick-bar item is shown in three places: the first-person view (`Viewmodel`, on the camera), the local
avatar's hand in third person and every other player's avatar (`PlayerAvatar`). All three build the same model through
`HeldItem.Build`; only the first-person view adds the suit hand and arm (an avatar has its own). It is all cosmetic and
client-side: the server only relays the held item key (`NetPlayer.Held`) and never reads any of it.

## 1. What is held (`HeldItem.For` → `HeldItem.Build`)

`HeldItem.For(content, itemKey)` maps the item to a `HeldItem.Kind` and a tint; `Build` turns that into a holder
pointing along +Z:

| Kind | Look | Where it comes from |
|---|---|---|
| `Drill`, `Gun`, `Blade`, `Scanner`, `Gadget` | cube parts | `heldModel` in `data/items.json` (#1962; every gadget has one since #2837) or the kind's model (`HeldItemShapes.Parts`; a gadget's is the compact emitter); a player's tool look (#1963) wins |
| `Tool`, `Hoe`, `Hammer`, `Axe`, `Bow` | cube parts | the people's tools (§ "What people carry" below): a model from `data/people_tools.json` (#4759), else the simple shapes of `HeldWorkTools` and `HeldItemShapes.NpcToolParts` (#1869, #2647). `Bow` is also a player's weapon whose item says `"heldStance": "bow"` (#4184, §8): its own `heldModel`, the hunter's bow as the fallback (`HeldItemShapes.BowParts`) |
| `Gloves` | one glove per hand | `heldGrip: "gloves"` + `heldModel` (#2278) |
| `Block` | the block's cube (#2744) — or the world's own mesh of it (#2776, below) | the block atlas |
| `Lump` | a small irregular lump of the block (#2838, below) | `HeldItemShapes.Lump` + the block's cube faces |
| `Float` | stones that hang before the player, in no hand (#4928, §11) | the item's `heldFloat` block: `FloatPattern`, drawn by `FloatStones` |
| `Vehicle`, `Plant`, `Icon` | miniatures (#2534) | `HeldMiniatures`: the vehicle's own blocks (`VehicleVoxels`), the placed plant, the extruded icon |
| `Hand` | the bare suit fist (#1033) | an empty slot, or an item without any picture |

Every cube part — of a data model, a kind's model, an NPC tool, a glove, the climbing gear or a player's look — is made
of a **material** with its own surface texture (#2836, below).

### Materials (#2836)

A `heldModel` part may name its material: `"m"` (C# `HeldModelPart.M`), one of the twelve in `HeldMaterials.All` —
`metal`, `darkmetal`, `wood`, `plastic`, `rubber`, `glass`, `energy`, `crystal`, `leather`, `stone`, `bone`, `carbon`.
A part without one (or with a name the client does not know — a content pack is not trusted) gets a guess from its
colour and glow, `HeldMaterialRules.Infer` (Client.Core), so nothing in the data had to be tagged:

1. it glows → `energy`;
2. a brown (hue 15–50°, saturation ≥ 0.3, value ≤ 0.75): saturation over 0.8 → `metal` (copper), value under 0.32 →
   `leather`, otherwise `wood`;
3. very dark (luminance under 0.18) → `rubber`;
4. a grey (chroma — max − min channel — under 0.25, so the blue-tinted steel greys count): luminance under 0.40 →
   `darkmetal`, otherwise `metal`;
5. anything else → `plastic`.

`glass`, `crystal`, `stone`, `bone` and `carbon` are never guessed; the data names them (the diamond drill's bit is
`crystal`, the wooden tools' heads `stone`, their lashings `leather`, the plasma blades `energy`). `HeldItemShapes.Part`
always carries a known `Material`; `Mirror` keeps it.

On the client, `HeldTextures` (modelled on `PropTextures`, #1956) gives each material a texture key `held_<material>`
(`HeldMaterials.TextureKey`), read through `GameTextures` like every tile (64×64 RGBA32, `Resources/textures/held_*.bytes`
for the build, then the local pack and the world's textures), point-filtered with `wrapMode = Repeat`:

- **The tile is multiplied over the part's colour.** It is meant to be light and mostly grey; `HeldMaterialRules.LiftTile`
  pulls a darker tile toward white until its mean is 0.88 (v′ = 1 − (1 − v)·d, the pattern only compressed), so a part
  does not come out much darker than its flat colour did. Without a tile in any layer the part keeps its flat colour.
- **One shared LitColor material per (colour, glow, material)** — the held models are rebuilt on every quick-bar switch,
  for every player in sight. A texture change (`GameTextures.Changed`: a pack, a world texture, the texture editor)
  updates those materials in place. A glowing part keeps `_Floor = 1`.
- **The tile repeats in metres** (`HeldMaterialRules.TileMetres` = 0.2 m per tile): each part is a unit cube scaled to
  its size, like the Unity primitive it replaces, but its UVs run as far as the part is long
  (`HeldMaterialRules.BuildCube`). A 52 cm blade shows 2.6 tiles, not one stretched one. Sizes are bucketed in eighths of
  a tile (`UvBucket`), so parts of about the same size share one mesh. The part GameObject is still named `Part` with its
  size as `localScale`, so `HeldBounds` (the hand) and `MuzzleOf` read it as before.
- The texture editor lists the twelve keys under their own group (`TextureCatalog.GroupHeld`, `ui.cat.tex_held`,
  labels `ui.tex.held.<material>`), whether the build ships their tiles or not; without one it starts from a light grey
  (`HeldTextures.BaseColor`).

### Part forms: rounded boxes, chamfered bars, the drill's cone (2026-11-22), tapers, wedges, threads (2026-12-25)

Since the game look ([LOOK.md](LOOK.md) §8) a cube part is drawn as a box with rounded edges (`RoundedCube`, the radius a
share of the part's thinnest side; very thin parts stay sharp), and some parts get a form of their own. The rule is
Unity-free (`Client.Core/HeldPartForms.cs`, meshes in `HeldFormMeshes.cs` and `HeldFormMeshes.Solids.cs`; client `HeldTextures.ToolPartMesh` /
`FormMesh`, `HeldItem.PartCube`): a part with an exactly square cross-section becomes a **chamfered bar** (flat 45° long
edges, an octagon seen end-on) when it is long against its thickness — barrels, shafts, handles, antennas, rods — or a
**chamfered plate** when it is thin against its width — flanges, lens rings, caps; the frontmost bar along a drill's
axis becomes a **cone**. Wide housings and screens stay rounded boxes. The simple hoe and hammer of `HeldWorkTools.cs`
run through the same rule (handles chamfered, blade and head boxes).

A `heldModel` part may name its form with `"f"` (`HeldModelPart.F`, read by `Client.Core/HeldFormWord.cs`), which overrides
the rule. Four of the forms are drawn only where the data asks for them:

| `"f"` | What it is | Use it for |
|---|---|---|
| `box` | the box with rounded edges | a part the rule would cut |
| `soft` | the box with all twelve edges cut flat (0.2 of the thinnest side) | housings, bodies, guards |
| `chamfer` | the four long edges cut flat (0.28 of the smaller cross side): an octagon seen end-on. Without a direction a part at most 0.6 as thick as wide is cut as a plate about its thin side | barrels, shafts, rings, caps |
| `taper` | the chamfered bar narrowing evenly to 0.6 of both cross sides | barrels, handles, noses |
| `cone` | a smooth cone narrowing to 0.3 | a drill's plain bit, a thread's core |
| `wedge` | the box closing one cross side to an edge (0.1 of it is left), the other side stays as wide as it is | a blade's point or cutting edge, a ramp, a fin |
| `helix` | a drill's bit with a flat-crested thread of 2 to 5 turns round an eight-sided core, in one part | drill bits (square across) |

**Directions.** A form that has a direction runs along the part's longest side and narrows toward the side of that axis its
centre lies on (toward + at the centre). Sign and axis name it instead: `"taper-z"`, `"chamfer+z"`, `"helix+z"`. A wedge
closes the thinner of its two cross sides to the middle; after a colon it takes the named one: `"wedge+z:y"` narrows toward
+z and closes its height to the middle, `"wedge+z:-y"` down onto its lower face, `"wedge+z:+y"` up onto its upper face.
A `box` and a `soft` have none. An unknown word is ignored and the part still drawn by the rule, which is also what a client
older than a word does.

**A drill bit in two colours** is a `helix` and a `"cone+z"` core on the same axis: the core 0.71 as wide and 0.88 as long,
its base 2 mm in front of the thread's. The thread turns so that it draws the chips back toward the hand while the bit spins.

All of them stay inside the part's box, and everything that measures a model (the hand, the muzzle, the spinning bit) reads
the box. A player's own tool look keeps its boxes (`ToolLook.ToParts` writes `box`), up to 256 of them where an official model has 32
([CREATOR_SUITE.md](CREATOR_SUITE.md) §6), and the wire format is unchanged. The
texture keeps tiling in metres as above. A formed part costs less than a rounded box (28 to 44 triangles against 300, a thread
170 to 370). Far away a part shows its plain cube, a form the longer the more it leaves its box (`RoundLod`, LOOK.md §7;
`HeldPartForms.LodShare`). On Potato every part stays a plain box (`GameLook.PlainFigures`, fixed for the run from the
start-up preset, #3934), so a model has to read as boxes too. Tests: `HeldPartFormsTests`, `HeldFormKitTests`.

### A model for every gadget (#2837)

A `Gadget` is a shaped kind (`HeldItemShapes.IsShapedKind`): it draws its `heldModel` like a drill or a gun. Before, all
21 gadgets were one four-cube emitter in another tint, and the remote control's own model was never drawn. Now each has a
model of up to 32 parts (`HeldModelPart.MaxParts`) in `data/items.json`: flared tubes with brass rings and leather
sleeves for the binoculars, one olive block with orange lenses and a heat picture for the thermal ones, a camera with a
stepped lens and a photo on its screen, a medkit case with straps, a glowing cross and a heartbeat line, the stasis
projector's octagonal ring on spokes, a cannon with glowing coils and a warning sign for the terrain blaster, a pump with a
half-full tank and its hose, a radar dish and a ground profile on the terrain scanner, a handset with animal ears and a
sound wave for the creature translator, a wind wheel, a barometer and a sun-and-rain screen on the weather scanner, a
paint sprayer with its jar and four colour buttons, a caliper that holds a form of micro cubes for the shaping tool, a framed
stencil, a tablet with a rolled plan and a small glowing building, a pistol-grip coupler with two glowing prongs for the
rail linker, a toy cab or wagon on its rail beam for the monorail items, a sampler pistol with a standing sample glass, the
folded bodyguard guardian (`hunter_robot`) looking at its carrier, the remote control on a handle with a big switch, the star bell on a wooden
handle. The compact emitter stays the model of a gadget without one (a content pack's, or a person's tool on Potato).
Conventions every gadget model keeps:

- **The fist closes round the origin, or round a pistol grip** (a part hanging below −0.06 that is taller than long,
  `HeldHands.HandlePoint`). A model without a grip is lifted so its screen, lenses or wagon stand above the fist
  (top at about 0.06) or reach out in front of it — inside the fist they would be hidden.
- **No two parts share a face plane facing the same way** (they z-fight, visibly so with two materials) —
  `HeldGadgetModelTests.NoTwoPartsOfAGadget_ShareAFacePlane` checks it; offset a face by a millimetre or two.
- **A device shows its picture on the side toward the player** (−Z): a dark glass plate with a few glowing bars 2 mm in front
  of it.
- `"tint"` is kept for the identity glow where `HeldItem.GadgetTint` gives one (medkit green, stasis cyan, blaster
  orange).

Because a gadget is a shaped kind, the tool-look editor (`ToolLookEditor`, #1963) offers the gadgets too; the server
already stored a look for any item with a tool.

### What people carry (#4758, #4759)

The server names a person's tool with a hint, `NetNpc.Held` (`npc_hammer`, `blade` …). `Client.Core/PeopleTools.cs` is the
one table of the hints; `NpcView.HoldPeopleTool` draws them. A hint shows one of

- **a player's item**: `blade` the machete, `npc_medkit` the field medkit, `npc_pickaxe` the wooden pickaxe, `npc_camera` the
  camera. The item's own `heldModel`, stance and colour are used, so a new model of the item reaches the people too;
- **a model only people have**: hammer, hoe, broom, basket, book, leash, microphone and lantern, in
  `data/people_tools.json`. An entry is `{ "key": "<hint>", "heldModel": [ … ] }` with the same part data as an item. It is no
  item: nobody can own it. A broken entry is reported at load and dropped;
- **a shape in code**: the woodcutter's axe and the hunter's bow (`HeldItemShapes.NpcToolParts`).

High, Medium, Low and the browser draw the full model (with the far stage every held tool has); Potato, and a content
without the data, draws the simple shape of the table's kind and tint. The hint never changes, so the swing's pace, the work
sounds, the sparks and the lantern's light (`NpcWorkTools`, `NpcView.Feel.cs`) do not depend on the model.

A person's arm hangs at the side and the tool rides with the hand, 8 cm beside the thigh. So a model may reach 8 cm from the
middle of the hand towards the leg (`PeopleTools.ReachInwards`); a wider one (the medkit) is moved outwards by the rest.
`PeopleToolPoseTests` calculates every tool against the leg, the body and the ground over standing, walking, sprinting and the
work swing. The striking side of a tool is −Y, the side that leads in the swing. **A new hint** needs a row in `PeopleTools`;
`PeopleToolTests` fails without one.

### The ore lump (#2838)

The 24 mined materials that share their key with the block they come from — the ores, silicate, carbon, the tainted
ores — have no icon and showed the bare fist, while the quick bar draws them as that block's cube (a block of the item's
key wins there). `HeldItemShapes.MiniatureFor(item, placed, own)` now returns `Miniature.Lump` for them
(`IsLumpOf`: a material without tool, vehicle or block to place whose key is a block's), and `HeldItem.For` hands out
`Kind.Lump` with that block. `HeldItemShapes.Lump(key)` builds the lump: a 10–13 cm core with 2–5 smaller knobs stuck
into its sides, top and ends (never under it), the shape seeded by an FNV-1a hash of the key — the same piece of iron ore
for every player, a different one for every ore. `HeldItem.BuildLump` puts the block's own cube mesh and the shared atlas
material (`TryBlockLook`, shared with the #2744 block cube) on every knob; without the atlas the knobs keep the block's
map colour. The lump rests on the open hand (`palm` grip).

A weapon is a `Gun` or a `Blade` by its range, the server's rule (`MeleeRules.IsRanged`: longer than the 6-block
`MeleeReach`, #2800) — never by its key: the key matcher before it held the plasma sword ("plasma") like a pistol. A
gadget whose key ends in `_gun` (the energy rope gun) is held as a `Gun` too.

### The block's own look (#2776)

A block's item key can carry a dye (`t`), a glow colour (`g`), a form (`s`) and a paint design (`p`) — see `ItemKey`.
`HeldBlockLook.For` (Client.Core) decides from the key and the block what the world would draw once it is placed:

- **dye / glow / design only** → a cube, meshed by the world's mesher with the cell's modifier and design;
- **a form** → that form, turned to its display orientation (`DisplayYaw` = 3: a ramp or staircase rises to the eye's
  right, the side view the hotbar icon draws) and upright; a player form over several blocks shows all its cells, the
  bed its head and foot;
- **a prop with a stamped form** (`PropShapes.DefaultPlaceShape`: bed, campfire, rug, flower pot, ladder, staircase,
  stretcher, trapdoor) → that form; the ladder shows its rungs to the eye (`LadderUpFace`);
- **nothing of that** → null, and the plain #2744 cube stays (cheaper, and unchanged).

It never promises more than the world draws: a form on a block that is not `Shapeable` is a cube (#1834), a player
form whose voxels have not arrived is a cube, a design that is not in the paint atlas yet is no design.

`HeldMiniatures.AttachBlock` meshes the cells in a one-chunk `ChunkData` (`SetShape` + `SetModifier`, the paint atlas's
`designUv`) with the chunk materials — opaque, transparent and the paint material (`HeldItem.PaintKitResolver`) — and
places it where the plain cube sits, at a block's scale (a slab is as wide as a block; anything longer than 1.6 blocks
is shrunk to fit). A form is turned a little (`FormTurn`) so its profile shows depth.

The mesh is cached under `HeldBlockLook.CacheKey` with the other miniatures (leased by the holders that show it). A
player form re-registered under a reused id drops the cached blocks (`HeldMiniatures.ForgetBlocks`; a mesh still in a
hand becomes an orphan and is freed when its last holder goes), and a new design or form sets
`GameBootstrap.HeldItemDirty`, so a block that waited for it is rebuilt.

## 2. The first-person hand (#2777)

`HeldItem.AttachHand` (called by `Viewmodel.BuildHeld`) builds the painted suit forearm and hand under the item. The
item stays exactly where it always sat; the hand is placed under it. The grip comes from `HeldHands.GripFor`: an item's
own `heldGrip` (`HeldGrips.Fist` / `Palm` / `Pinch` / `Stem`) wins, otherwise the kind decides:

| Grip | Kinds | Where the hand goes |
|---|---|---|
| `fist` | tools, weapons, scanner, gadgets | `HeldHands.HandlePoint`: on a pistol grip (a part hanging below the body, taller than long, within 10 cm of the palm along the item — `PistolGripReach`) just under the body, else the model's origin — where every held model already puts the palm. Both scanners have such a handle (#2799); before it the fist sat inside the scanner's body. Without the reach the lower point of the wooden pickaxe's head counted as one and the fist held the pick by its head (#4112). A model without a grip that the fist would hide by more than 46 % sits on top of the fist instead, its foot between the fingers (`HeldHands.FistPoint`): the flat remote control was gone altogether |
| `palm` | `Block`, `Vehicle`, `Lump` | under the item's bounds, reaching in from its inner (−X) edge, the thumb against that edge |
| `pinch` | `Icon` | a fist under the card's lower edge (1.5 cm of it in the fist) |
| `stem` | `Plant` | a fist round the plant's foot |

The bare hand, the gloves and the climb hands (#2287) keep their own hands. The item's bounds are measured from its
cube parts and its miniature mesh (`HeldItem.HeldBounds`); an icon whose pixels are still on their way back from the
GPU (WebGPU) is gripped at its nominal card size and re-gripped when its mesh arrives (`HeldItem.RefreshHand`).

### Sleeve, cuff and glove (2026-12-25)

**What the player sees.** On a desktop from Medium up the hand is no longer a stack of plain boxes: a sleeve that lies in
soft folds with a hem, a cuff with a sealing ring, and a glove with a palm, four fingers and a thumb that close round what
is held. Still small rounded blocks, like the avatar, and still in the avatar's colours and arm painting.

**How.** The boxes of `HeldHands` stay the measure of the hand — grip, swing pivot, `ClearOf`, and what Low, Potato, phones,
tablets and the browser draw. `Client.Core/HandForms.cs` (Unity-free) dresses them:

| `Curl` | When | Fingers |
|---|---|---|
| `Up` | the part inside the fist stands (a pistol grip, a stem), a sword in its upright stance, an item on top of the fist | one above the other round the front, the tips on the near side |
| `Forward` | the part runs forward (a shaft, a knife's handle) | one behind the other from below, the thumb along the top |
| `Palm` | the palm grip | flat under the item, a hair below its lower face; the thumb against its inner side |
| `Pinch` | the pinch grip | the fist behind the card, the thumb up its near side |
| `Bare` | the empty slot, the climb hands, the arms of the overhead carry | knuckles forward, the thumb across the fingers |

`HeldHandLook` turns the pieces into at most three meshes named "HandPart" (sleeve, cuff, glove), one draw each, about
4,000 triangles together. The meshes are kept by their pieces' shapes and shared; one that no hand shows goes once 48 are
kept. The forearm under the fight gloves is dressed too; the glove itself is the item's model.

**The painting.** The glove's box is laid over the avatar's hand. Sleeve, hem and cuff are one piece of the avatar's lower
arm, 30 cm of first-person arm for its whole length (`HandForms.PaintedForearm`) and the upper arm behind it, so a painted
trim has the width and place it has on the avatar whatever the length of the sleeve (`PlayerAvatar.PaintedArmUv`). There is
no plain cuff on a painted arm. Without a painting the sleeve and the glove wear the suit's arm colour, hem and cuff 0.7 of
it, in the tone the figure has: as chosen, or the darker one beside a painting on another part of the body
(`HeldItem.BodyPaintedResolver`, [AVATAR_RIG.md](AVATAR_RIG.md) §7). The glove shines a little (`ModelGloss.Glove`), the cloth does not. Under a closed suit (the DISTRU suit, the Ressaw
diving suit, #4747) every first-person hand, shaped or plain boxes, wears the suit's cloth and glove instead
(`SuitSleeve`), and is built again when that suit comes on or goes off.

**Switch.** `HeldHandLook.Off` (`hand=off`) draws the boxes again. Tests: `HandFormsTests`,
`AvatarPaintOrientationEditModeTests.TheShapedHand_WearsTheArmsPainting_OnTheRightSides`.

### Things that look small but matter

- **The forearm under an item is long** (`HeldHands.ItemForearm`, 0.60 m against the bare fist's 0.30): at the peak of a
  swing its far end would otherwise come into view — the flat end of an arm that stops in mid-air (the #1428 problem).
- **Swings turn round the forearm** (`HeldHands.SwingPivot`, 15 cm behind the hand toward the elbow), not round the
  item's origin: round the origin the forearm's far end swings up into the picture, round the elbow the item falls out
  of it. The jab and the blade's slash pitch a little less for it (34° and 40°). The gun's recoil and the bare fist's
  punch keep their own motion.
- **The hand never shares a plane with the item** (`HeldHands.ClearOf`, #2798). A hand face within 1 mm of a face of the
  item's cubes that faces the same way (and overlaps it) is pulled 2 mm back into the hand. Hand and item are both
  opaque `LitColor` under different transforms, so two faces in one plane z-fight: the hand scanner's 12 cm body round
  its origin and the 12 cm fist there shared their top and bottom, and the hand flickered through the scanner with every
  bob of the view. The item stays where it sat; the hand ends a hair under its surface. This covers the data models, the
  kinds' models, the gadgets' fixed cubes (the hand is measured from every `Part` child) and players' own looks. Faces
  that only touch the item from outside — the palm under a block, the thumb at its side — face the other way, one of
  the two is culled, and they stay. `HeldHandsTests` checks every model in the data and a grip-less look in all four
  grips.
- **An item in the hand sits 2 cm higher** than the old rest pose (`Viewmodel.GripLift`), so the hand shows.
- **One shared material per (colour, painting, glove or cloth)** for every hand part (`HeldItem.HandMaterial`); the hand is rebuilt on
  every quick-bar switch, and a material per part per rebuild (as the bare hand had before) would pile up.

## 3. Third person: carrying (#2777)

`PlayerAvatar` blends a player's right arm into a carry pose while it holds something (`CarryUpperArm`, `CarryElbow`,
a 30 % walk swing) and keeps the item level against the arm's pitch (`_held.localRotation`), so a tool points ahead
instead of at the sky. A swing, a blow, the bow, a gesture or the rope moves the arm and the item follows the hand
again. NPCs keep their tools at their side, and every pose with its own arms (asleep, climbing, seated, gliding) drops
the carry.

### Stances: blades, swords and the pick (#3763, #4112, #4113)

Every held model is built along +Z, and one rest pose for all of them made a sword point into the screen like a gun (a
narrow blade shrank to a short stick) and hid the pickaxe's head behind its handle. `HeldStances` (Client.Core) gives a
held kind its stance — `HeldStances.For(kind, itemStance)`, where the item's data can name one:

| Stance | Kinds | First person | Third person | Use |
|---|---|---|---|---|
| `Level` | guns, drills, scanners, gadgets, blocks, the hand | the shared rest pose | carried level | as before |
| `Raised` | `Blade`: machete, vibro knife, club, spear | tipped up 34° (`RestTurn`), a little lower and nearer (`RestShift`) | tipped up 38° in the hand (`CarryTip`) | the diagonal slash |
| `Upright` | `Blade` whose item says `"heldStance": "upright"`: the plasma and the Guardian sword | tipped up 60°: the tip in the upper middle of the view, leaning in; **the hand keeps the drill's pose** (below) | standing up in the fist, 75° | the diagonal slash, from the upper right through the lower middle to the upper left |
| `Pick` | `Pick` | tipped up 55° **and turned 70° to show its side**: the head across the handle's end at a right angle | tipped up 48° | a **chop** (`ChopPitch`: wind-up, strike at 55 % of the swing, back to rest), sweeping down and to the left in the view |
| `Bow` | `Bow` whose item says `"heldStance": "bow"`: the energy bow (#4184) | standing upright at the right of the view (tipped up 84°), its string toward the eye; the hand keeps the drill's pose | carried tipped up 70° | no swing: it is drawn and let go (§8) |
| `Rifle` | `Gun` whose item says `"heldStance": "rifle"`: the six rifles (#4920) | turned 2° up and out, a little lower and nearer; **the left hand under the fore-end** | **in both hands**: low across the body, at the shoulder for three seconds after a shot | three quarters of a pistol's kick, never a chop (§9) |

The 2026-11-29 reports ("the pickaxe looks held by its tip", "the sword points forward") showed the first numbers were
too shy. The pick's head lies across the handle along the model's Y, so tipping the handle up alone kept the head in
the plane of the view direction — seen end-on, 60° to the handle on screen, its top point leaning back over the hand —
and the fist closed round the head's lower point (the `HandlePoint` reach above). Third person keeps the pick unturned:
held at the handle with the head in the forward plane is how a pick is really carried, and it reads from the side. A
sword tipped up 34° still pointed at the crosshair. **A sword is marked in the data** (`ItemDefinition.HeldStance`,
`HeldStanceKeys.Upright`; cosmetic, the server never reads it): the machete has a guard too and the spear is longer, so
the model cannot tell. The suit hand is built along the item, so tipping the sword up 54° tipped its forearm down with
it (−72° on screen against the drill's −40°, hanging below the fist instead of reaching in toward the eye — Marcel's
acceptance: "the hand does not look like on the drill"). Where `HeldStances.HandKeepsRestPose` says so (the sword only),
`Viewmodel.KeepHandPose` turns the hand back round its palm (`HeldHands.PalmCentre`) by the stance's turn
(`HeldItem.TurnHand`, kept through every `RefreshHand`, the swing pivot turned with it): the hand sits like under every
level item and only the sword stands up in the fist. `HeldStanceViewTests` rebuilds the first-person rest poses with the view's maths (Unity's angle
order, the 60° reference field of view, 16:10) and checks what the player must see — the head across the handle's end,
the fist on the handle, the sword's tip in the upper part of the view and off the crosshair, and the forearm's open
end outside the view at rest and through the chop and the slash.

**A pick is its own held kind, recognised from the data — never from a key:** a drill-kind tool whose own `heldModel`
has no bit on its axis (`HeldStances.IsPickModel`, the `HeldDrillBit.SpinParts` rule that already kept its head from
spinning). The wooden pickaxe is the only one. It is drawn from its model like a drill (`HeldItemShapes.IsShapedKind`),
has **no flourish** and no `drill_spinup`, and mining with it does not keep the `drill_loop` alive
(`PlayerController._heldPick`). The server knows nothing of this: to it the pickaxe stays a tier-1 drill.

### A block carried over the head (#3766, #3828)

The carry is a pose of both views. Third person: `PlayerAvatar.CarryBlock.cs` raises both arms and puts the held
block above the head (`BlockCarryPose.ArmLift`, `BlockHeight`, `BlockEdge`). First person (`Viewmodel.Carry.cs`): the
right holder moves from its rest pose to the top middle of the view (`ViewBlockPos`), level (`ViewBlockPitch`) and
bigger (`ViewBlockScale`); the one palm under the block is hidden and two arms are built for the time the block is up
(`HeldItem.BuildCarryArm`: the suit fist on a long forearm, `ViewForearm`), posed at the block's lower corners
(`ViewArmPos`, `ViewArmEuler`; the left one mirrored), rising from below with the same ease as the block. #3828 was
the report "lifting looks odd from first person": the first version only shifted the one-handed rest pose by
(−0.27, 0.25, 0.06), which put the block on the aim point with the open end of its forearm in the middle of the view.
`BlockCarryViewTests` rebuilds the pose with the view's maths (Unity's angle order, the 60° reference field of view)
and checks what the player must see: the block's lower edge above the aim point, no part of an arm in the middle of
the view, the fists at the block's lower corners, the forearms' ends outside the view.

## 4. Putting it away and taking out the next one (#2778)

`HeldSwap` (Client.Core) is the one animation for every item, used by `Viewmodel` and `PlayerAvatar` alike:
holster (0.12 s, the item sinks and tips) → the waiting item is swapped in at the bottom → draw (0.2 s) → a small
settle (0.14 s). `Drop` is one smoothstep curve both ways, so a turn-round never jumps.

- `PlayerController.RefreshHeldItem` picks the kind of change: the first item and the same key rebuilt (a new arm
  painting) are `Instant`; a slot that just ran empty (the last block placed, the item dropped) is `DrawOnly`; any other
  switch is `Holster`. The `gear_equip` cue plays quietly on a holster switch, at most every 0.18 s; the gloves keep
  their `glove_charge` hum.
- Fast scrolling only replaces the item waiting at the bottom; a switch during the draw turns it round from where it is.
- It never delays anything: `Viewmodel.Swing` finishes the swap first, and a climb, a hidden hand (third person, the
  ship's view) or *Reduced effects* (`UiKit.ReducedMotion`) switch at once.
- In third person the right hand reaches down and back to the hip (`HolsterUpperArm`, `HolsterElbow`); other players
  see it, because a remote avatar animates every held-key change after the first one it sees.

## 5. Flourishes and the drill bit (#3095)

Once a draw has brought a drill, a gun or a blade into the hand, it plays a short flourish — `HeldFlourishes` and
`HeldFlourish` (Client.Core) hold the kinds, the curves and the timing; `Viewmodel.Flourish.cs` (first person) and
`PlayerAvatar.Flourish.cs` (third person, other players, robbers) lay them over their poses:

| Kind | Flourish | Length | Cue |
|---|---|---|---|
| `Drill` | lifted a little and turned toward the middle of the view; the bit spins up and winds down, a light buzz in the hand | 0.7 s | `drill_spinup` |
| `Gun` | tipped onto its side and up, racked once by the free hand (pulled back, snapped forward with a kick) — cosmetic, there is no ammunition | 0.75 s | `gun_reload` |
| `Blade` | the wrist flicks it up and rolls it outward while the blade spins once round its own length | 0.6 s | `blade_twirl` |

- **A draw starts it**: the frame `HeldSwap` goes from drawing to idle. A slot that runs empty and is drawn again
  (`DrawOnly`) plays it too; an `Instant` change (the first item, the same key rebuilt) and *Reduced effects* never do.
- **A blade repeats it** now and then while it is just held and the hand is idle (`HeldFlourish.IdleDue`, 9–18 s) —
  the player's, a villager guard's and a robber's that is not fighting.
- **It is never in the way**: any use (`Viewmodel.Swing`, the avatar's swing, blow, gesture, rope, a robber's stance),
  a switch, the climb or a hidden hand cuts it off at once. The server never hears of it.
- **The poses**: in first person the curve's offsets and turns are added to the right holder's rest pose before the
  holder is placed; on the avatar the right arm lifts the item to the chest (`FlourishUpperArm`/`FlourishElbow`) and
  keeps it level, like the carry.
- **The free hand racks the gun** (#3134): the pose's `OffHand` (0..1, in shortly before the pull, out before the gun
  goes back to level) and `OffHandPull` (0..1, the rack) — 0 for every other kind. In first person the left climbing
  hand (`Viewmodel.EnsureClimbHands`: the suit colour, the painting and the climbing gear) comes up on the left holder
  from below the view to a grip point on the gun holder's slide (`OffHandGrip`, gun frame) and is pulled back along the
  gun by `OffHandRack`; any cancel or the end of the flourish hands the left holder back to the gloves and the climb
  (`ApplyVisible`). On the avatar the left arm reaches forward and across to the gun (`OffHandUpperArm`/`OffHandElbow`/
  `OffHandYaw`) and draws back a little with the pull.
- **The moving parts** are the held model's own: `HeldSpin` (on the holder) turns the bit's boxes about the drill's
  axis and a blade's boxes round its long axis. A box on the axis keeps its position, which the grip, the hand and
  `HeldItem.MuzzleOf` read; a painted bit's boxes beside the axis go round it (#4912). `HeldDrillBit.SpinParts` finds the bit from the boxes alone: the
  foremost box on the axis, roughly square across, plus the other square boxes on the axis at or ahead of its back face
  (a chuck, a collar, the mining beam's emitter ring). A box off the axis that reaches into that length makes it a pick
  — the wooden pickaxe is a drill by its tool kind and has no bit — and then nothing spins; since #3763 such an item is
  the held kind `Pick` (see "Stances").
- **The bit spins while mining**: every swing (`Viewmodel.Swing`, `PlayerAvatar.Swing`, so other players' drills too)
  drives it for the swing's length; it spins up in 0.25 s to three turns a second and coasts down over 0.6 s
  (`HeldDrillBit.NextSpeed`). The component sleeps while the bit stands still.
- **The cue** plays at volume 0.45 — 2D for the viewmodel, 3D at the hand of a visible avatar; the own avatar in first
  person is hidden and plays nothing, so the sound is never doubled. See [SOUND_DESIGN.md](SOUND_DESIGN.md) §26.

## 6. The Sounders' items (#3352–#3354)

The Sounders story pack adds one held gadget and a handful of items the hand shows by the ordinary rules:

- **The Resonance Blaster** (`resonance_blaster`, *Musik-Dröhner* — never "Sound Blaster") is a `Gadget` with its own
  `heldModel` (14 parts): a violet stone body on a rubber pistol grip, a barrel with two metal resonance rings, a bell that
  opens toward the front with a metal rim and a glowing violet mouth (`energy`), a crystal wedge between two metal rails on
  top, a darkmetal back cap with a small light toward the player. It keeps every gadget convention (fist on the grip, no shared face planes, the bell well in front of
  the fist — `HeldGadgetModelTests` lists it). Its fx style is the shock gloves' `shock_push` ring in violet.
  **While it is held the melody bar is open for free play** (Sounder voice): `PlayerController.RefreshHeldItem` tells
  `GameBootstrap.OnHeldItemChangedForSounders`, which opens `MelodyBar.OpenFreePlay(4)` and closes only the bar it opened.
  Its hint row names the current Sounders task (#3679, `ui.melody.task` + the pack's chip line) while one runs.
  What the pulse does is the server's (`GameServerResonanceBlaster.cs`): a cone that pushes and dazes hostile creatures and
  machines for 3 s without harm, calms a Soundrak, and on a monument's rune stone opens its sound chamber
  (`GameServerSoundChambers.cs`). On the other side (#3908) the pulse does none of that: it shapes or dissolves a sound
  block, with the melody bar as the palette — see [OTHER_SIDE.md](OTHER_SIDE.md) § "The sound layer".
- **Song Discs** (`song_disc_*`, the collectible `song_disc`) are flat item icons — held as the extruded icon card
  (`Icon` miniature). **The Song Spindle** (`song_spindle`) is a block item, held as its cube.
- **The obsidian armour** is worn, not held: its look is the avatar's (see
  [CRAFTING_TECH_SHIP_UI.md](CRAFTING_TECH_SHIP_UI.md), "Worn gear on the body").

## 7. Held-beam weapons (#3898, the Guardian laser)

Every weapon fires once per press. A weapon whose `tool` block in `data/items.json` carries the four **beam values**
also fires a continuous beam while the fire control stays down:

| Field | Guardian laser | Meaning |
|---|---|---|
| `beamDamagePerSecond` | 55 | damage per second while held (0 = no beam) |
| `beamEnergyPerSecond` | 9 | suit energy per second — drained whether the beam meets anything or not |
| `beamRange` | 22 | the beam's own reach in blocks (the shot reaches 34) |
| `beamTick` | 0.25 | seconds between two resolved hits |

`BeamWeaponRules` (Shared) holds everything around those numbers — what counts as a hold (`HoldSeconds` 0.22), the
reserve (`ReserveFraction` 0.15 of the suit's maximum), the timeout, the cue ids, the content check — and the balance
note. `guardian_laser` and `guardian_rifle` (#4920: 40 damage and 6 energy a second over 32 blocks, the same tick) are the
only items with a beam. A shot does not stop the beam, so the rifle held through its pause comes to at most 93 damage a
second; counted the same way with one shot a second the laser comes to 115. `ToolMods.Apply` carries the values through a bio-lab change
(power → damage, energy → drain, range → reach).

**Tap and hold.** A press is always the shot — fired on the press itself by the code that fires every weapon
(`PlayerController.cs` for the fire key / pad / touch button, `PlayerController.Interact.cs` for the left click), so a
short press has the timing it always had. The Unity-free `BeamTrigger` (Client.Core) only watches the control stay
down: after `HoldSeconds` the beam comes on with its first tick, ticks follow at least one `beamTick` apart, and
letting go ends it — nothing fires on the release. It needs its own press (a control already down when the weapon came
into the hand starts nothing), it stops when the hand can no longer fire (another item, a menu, a seat, a carried
block) or the suit reaches its reserve, and after a stop for energy or by the server it waits for the release.
`PlayerController.BeamWeapon.cs` reads the control (`InputMap.Held(PrimaryFire)` — fire key, pad, touch — or
`InputMap.PrimaryHeld()` — left click, pad trigger), aims the beam along the camera ray every frame, and sends one
`BeamWeaponIntent` per tick: the entity under the beam (the crosshair's, else auto-aim's, asked once per tick), the ray,
and the block it ends on.

**The server decides everything** (`GameServerBeamWeapons.cs`). At most one tick per `beamTick` whatever arrives — a
schedule per player that moves on by whole ticks and survives a release, so neither a flood nor a press/release
flutter resolves hits faster (0.06 s of slack for network jitter). A tick runs down the shot's own path
(`AttackEntity`: the untouchable and companion refusals, the PvP rules, reach, line of fire, aim, `LandHit` with loot,
story credit and hit reactions) with the tick's numbers — `BeamWeaponRules.TickProfile` stands in for the held tool for
that one call (`ActiveTool`), so there is no second damage path. Every resolved tick drains its energy; a tick that
would take the suit below the reserve stops the beam and says so (`srv.attack.beam_reserve`, at most every 6 s). A
refused tick ("out of reach", "no clear line") is told once every 3 s, not four times a second. The beam also ends when
the item leaves the hand, the player sits, boards, goes down, changes world or crosses to the other side (the intent
is not on the other side's allow-list), and when no tick arrived for 0.6 s (`TickBeamWeapons`, per world). A tick that
ends on a block sets it alight like the weapon's shot does (`ignites`, the fire's own guards, never as a guest in a
friend's ship).

**The look.** `HeldBeamLine` is one rented line of the `FxBeam` shader the laser's shot uses, in the item's fx colours,
wider than the shot (0.11 against 0.075) and pulsing, with a glow at the muzzle, a bigger one where it ends, and sparks
and a short light where it hits. It starts at the same muzzle as every effect (the viewmodel's tip, the avatar's hand in
third person). **Other players** get one `ActionFx` of kind `WeaponBeam` per resolved tick along the line the server
validated and one `WeaponBeamEnd` when it is over (a client may send neither); `BeamWeaponView` keeps a line per
beaming player alive between ticks, from that avatar's hand, eased toward each new end point. The end message also
reaches the shooter when the server ended the beam, which takes the own beam away. Sounds: `guardian_beam_loop` while
held (2D for the own beam, positional for another's) and `guardian_beam_end`; a missing clip is silence.

## 8. Draw weapons (#4181–#4185, the energy bow)

A **draw weapon** is held to draw and shoots when the fire control is let go. It is a weapon whose `tool` block in
`data/items.json` carries a draw time:

| Field | Energy bow | Meaning |
|---|---|---|
| `drawSeconds` | 0.9 | seconds of holding for a full draw (0 = no draw weapon) |
| `drawMinFactor` | 0.3 | the share of damage and reach a tap has |
| `damage` / `range` | 60 / 36 | the values of a **full** draw |
| `energyPerUse` / `cooldownSeconds` | 1 / 0.4 | per arrow, whatever its draw; the shortest time between two arrows |

Damage and reach run in a straight line from the tap share to the full values: a tap is 18 damage over 10.8 blocks,
half a draw 39 over 23.4, a full draw 60 over 36 — as hard as the hardest shot a player carries (the Guardian laser's
60; the laser pistol does 35, the plasma blaster 55) and the farthest-reaching, paid for with time: the pistols have
no time between their shots at all. `DrawWeaponRules` (Shared) holds the rule (`Factor`, `Damage`, `Range` —
never down to the melee reach), the content check and the balance note. `energy_bow` is the only draw weapon; it is
made at the workshop from its own blueprint (after the laser pistol's), and `ToolMods.Apply` carries the two values
through a bio-lab change.

**The server decides** (`GameServerDrawWeapons.cs`). The client measures the draw and claims it with the shot
(`AttackEntityIntent.Charge`, an additive field — every other weapon sends 0, so there is no new message and no
protocol change). The server grants no more than its own clock can have drawn: the time since that player's last
arrow, plus 0.1 s for network jitter (`DrawWeaponRules.GrantedCharge`; a first arrow gets what it claims). The shot
then runs down the path every shot takes (`AttackEntity`: cooldown, reach, line of fire, aim, energy, the PvP rules,
`LandHit`) with `DrawWeaponRules.ShotProfile` standing in for the held tool for that one call (`ActiveTool`) — there is
no second damage path. Full draws cannot be claimed faster than they can be drawn; arrows at the shortest rhythm
(every 0.4 s) are 44 % draws.

**Hold and let go.** The Unity-free `DrawTrigger` (Client.Core) tells the press, the draw, the full draw, the release
and a dropped draw apart; `PlayerController.Bow.cs` reads the control (the fire key, the left click, the pad's button
or trigger, the touch attack button) and does what it says. Nothing fires on the press — the press-fire code of every
other weapon steps aside for a draw weapon (`HoldingDrawWeapon`). The draw fills over `drawSeconds` and stays full
while the control is held; the release sends the ordinary attack with the draw reached. A draw needs its own press (a
control already down when the bow came into the hand starts nothing), waits while the suit cannot pay for an arrow
(and says so), and is dropped without a shot when the hand can no longer shoot — another item, a menu, a seat, a
carried block, the other side. The next draw may begin the moment an arrow has left; an arrow let go before the
weapon's 0.4 s are over does not leave (the string only relaxes), which is exactly what the server's clock grants. The
reticle and the auto-aim count with the reach of the draw so far (`AimCharge`, `HeldReach`). The first time a bow is
in the hand a hint says how it is used (`ui.hud.bow_hold`).

**The bow.** Its `heldModel` is a rubber grip between two metal collars, two dark risers with a strip of light, two metal
limbs in two tapering pieces that bend toward the archer, a line of light along each, and an energy emitter on each limb
tip — and **no string**. `EnergyBowString` (a component on the held model, in every view) draws the
string as two lines of the `FxBeam` shader from the emitters to the nock: straight at rest, a V while drawn, with the
arrow of light as a third, brighter line that grows out of the nock as the bow is drawn and trembles at a full draw.
After the release the string swings through its rest line a few times and stands still (`BowPose.Snap`, 0.32 s). The
geometry — where the string runs on a model (`Tips`: the parts reaching farthest along ±Z), where it is held (`Nock`,
a little above the fist so the arrow passes over the hand), where the arrow's head lies (`ArrowHead`, beside the stave)
and the eased draw the eye sees (`Shown`) — is `BowPose` (Client.Core), pinned headless. Three pooled lines while a bow
is shown, no light and no new shader; a build without the `FxBeam` shader has a bow without a string. A shot leaves
from the arrow's head (`HeldItem.MuzzleOf`).

**First person** (`Viewmodel.Bow.cs`). At rest the bow stands upright at the right of the view (the `Bow` stance
above). While the control is held it comes up toward the middle (`BowPose.Aim`: the stave fully upright, leaning in
10°, the arrow level and within 4° of the view direction but off the crosshair), and the free hand — the left climbing
hand, like the hand that racks a gun (#3134) — comes up from below the view and holds the nock, moving back with the
draw. On the release the hand drops away, the bow tips forward a little (`BowPose.FollowThrough`) and sinks back to
rest after `AimHoldSeconds`. The faint tremble at a full draw and the follow-through are left out under reduced
motion. `EnergyBowViewTests` rebuilds these poses with the view's maths (Unity's angle order, the 60° reference field
of view, the near plane) and checks what the player must see: the bow at rest at the right, the arrow at the aim, no
forearm showing its open end or cut by the near plane at any moment of a draw and release, and the string hand on the
nock.

**Third person** (`PlayerAvatar.Bow.cs`). The arms are the hunters' bow shot (#2647, `AvatarGestures.BowShot`), driven
differently: the player's own figure **holds** the draw for as long as the control is held (the gesture's first part,
stopped where the draw is) and the release plays the rest from there. The bow is carried tipped up 70° and eases into
the hand's own turn as the arm comes up (`BowLevel`), so the stave is upright at the aim. **Another player's figure**
never hears of the draw, only of the shot (`FxRemote.RemoteBowShot`): it snaps through the whole short gesture, and
the arrow effect waits for the moment its string lets go. **The bodyguard guardian** can carry the bow like every weapon
(`RobotGear`, upright in its tool hand): it does not draw, so its shot takes the bow's full damage at the robot's
usual share (36) and its tracer the bow's violet.

**The arrow and the sounds.** The flight is the `energy_arrow` look ([VFX.md](VFX.md)), bigger for a longer draw.
Sounds ([SOUND_DESIGN.md](SOUND_DESIGN.md) §46): `energy_bow_draw` while the string is pulled (its own source, stopped
when the draw ends), `energy_bow_ready` once at a full draw, `energy_bow_shot` for the arrow leaving — 2D for the own
shot, positional for another player's; a missing clip is silence.

## 9. Rifles (#4920)

A rifle is a weapon whose item says `"heldStance": "rifle"` — that one word makes it one (`RifleRules.IsRifle`, Shared). Every
handgun that fights has its rifle; tools shaped like a pistol (signal pistol, rope, terrain blaster, Resonance Blaster) have none.

**The values** are data. A rifle has its pistol's tier, energy, shot style and colours, more damage and range, and a pause of its
own after every shot, so by `GearRules.DamagePerSecond` it is worth its pistol (never more than 2 % below). `RifleRules` holds the
limits (pause 1–2 s, range ≤ 42, damage ≤ 74: no rifle fells a 75-hull legionary in one hit), `RifleDataTests` checks them. No
recipe takes a pistol. The server knows nothing of rifles: cooldown, reach and damage are the ones every weapon has. The robot
companion shoots once a second whatever it carries, so `RobotGear.ShotDamage` divides by a pause longer than that.

**Aim help** (`RifleAim`, Client.Core). Auto-aim's cone is 35° wide — 29 blocks to the side at 42 blocks. A rifle's target stands at
most 7 blocks beside the aim line and the one closest to the line wins; other weapons still take the nearest.

**The remembered press** (`SwingClock`, Client.Core). A press in the last 0.4 s of a rifle's pause is kept and fires when the rifle is
ready (`PlayerController.Rifle.cs`), once. It is dropped when the item changes, a menu, a seat or a vehicle takes the input, the
hands carry a block, or the beam is on. The shot goes through the same action as a press, so every input device has it.

**The health bar** of the target in the crosshair or last hit stays visible up to the rifle's range plus 4 blocks
(`RifleRules.BarReach`); all other bars fade where they always did.

**Both hands.** `RiflePose` (Client.Core, no Unity) finds the places on the model itself: `ForeEnd` (the underside 0.28 m in front
of the palm, 0.27 m on the figure), `Magazine` and `Butt`. They come from the item's own model, also when the player painted one.

- First person: `RifleHands` hangs the plain left climbing hand on the gun's model, so bob, kick, switch and reload move it along.
  The child is named `Hand`, which keeps it out of `HeldItem.MuzzleOf`. While reloading (§5) it goes to the magazine; the other
  guns' free hand (`PoseOffHand`) is not used. When the player climbs, swims, sits or carries something it drops out of the view in
  0.15 s (`Viewmodel.SetLeftHandBusy`, from `PlayerAvatar.LeftHandBusy`).
- Third person: `RifleHold` places the gun in front of the body and bends both arms to it with `ClimbFigurePose.Reach`
  (`PlayerAvatar.PlaceRifle`, after every other pose set its angles). `PlayerAvatar.RifleShot` brings it to the shoulder, where it
  follows the look, and kicks; other players' shots and beam ticks do the same through `FxRemote` and `BeamWeaponView`. When the
  left hand is needed the hold eases out and the figure has the rifle in one hand, level, like a pistol.

**Sound**: the pistol's shot at pitch 0.85 (`RifleRules.SoundPitch`), for the shooter and for others.

## 10. Firing while held, several shots, a longer reach (#4928, #4929, the Aquaris gear)

Three more values in an item's `tool` block. Each works for any item that carries it; no code asks for an item key.

| Field | Used by | Meaning |
|---|---|---|
| `holdToFire` | `aquaris_ring` | the weapon goes on firing while the fire control is down |
| `maxTargets` | `aquaris_triangle` (3) | one press sends this many shots, each at a target of its own |
| `mineReach` | `aquaris_drill`, `aquaris_pump` (12) | how far the tool mines or pumps, in blocks (0 = the normal 8) |

**Firing while held.** The press is the ordinary shot. After it `HoldFireLatch` (Client.Core, asked once a frame by
`PlayerController.HandleHoldFire`) says whether the hold asks for another one, and the weapon's own pause (`WeaponSwingReady`)
says when. Mouse, fire key, gamepad and the touch buttons all count. A release, another item, a menu, a seat or an empty suit
battery ends the hold, and only a new press starts it again. The server knows nothing of a hold: it gets one `AttackEntity` per
shot and its cooldown decides, so a client that asks faster gains nothing.

**Several shots.** `VolleyRules` (Shared) is the one rule for the server and for the shooter's own picture. The aimed target
comes first and is chosen as for every weapon; the others are the nearest within 30° of the aim, in range and in clear sight.
Only machines and robbers that fight (`MayBeExtra`) — never an animal, a pet, a companion, a resident or a player, and no
guardian giant. Shots left over fly to the first target for the eye only: they do no second damage. Energy and cooldown count
once per press. `GameServerVolley.cs` picks the targets before the first blow and lands the hits after it. The first shot is
relayed like every shot; the server sends the others to the players around itself (`ActionFx`, kind `Shot`, `maxTargets` − 1 of
them, in the same moment). A press that hits nothing stays one relayed shot for the others, while the shooter sees all of them.

**A longer reach.** `MiningRules.MineReach(tool)` and `PumpReach(tool)` are asked by the client's aim ray and by the server's
`WithinReach`. Only mining and pumping go farther: building, doors, crates and the interact key keep `NormalReach`.
A door farther away than that stops the drill's ray (`DoorAim.StopsFarDig`): neither the door nor the wall behind it is mined. It counts on
foot, inside ships and stations, and on a spacewalk (`SpaceView.Eva.cs`, where the arm otherwise reaches 6). Whether an item is
a pump is asked with `MiningRules.IsFluidPump`, never by comparing with `fluid_pump`.

**What a drawer may read.** `PlayerController.Hand` (`HandAction`, Client.Core) keeps the last shot (`ShotNumber`, `ShotAt`,
`ShotTargets`, `ShotHit`), how much of the weapon's pause is left (`PauseLeft(Time.time)`, 1 → 0) and whether the hand digs and
where (`IsDigging(Time.time)`, `DigPoint`). Only the own player has one; other players are drawn from their `ActionFx`.

## 11. Items that float (#4928, the `heldFloat` block)

An item with a `tool` and a `heldFloat` block is held by nobody: its stones hang in the air and both hands stay empty.
`HeldItem.For` answers `Kind.Float` from the data, before the kinds that lie in a hand. (Worn light stones have the block too, but no
`tool`; they are `LightStones`, and in the quick bar they are held as their icon.)

```json
"heldFloat": { "pattern": "ring", "place": "front", "stones": 8, "radius": 0.30, "size": 0.045 }
```

| Part | Where | What it knows |
|---|---|---|
| `FloatPattern` | Client.Core `Floating/` | how the stones stand: `ring`, `triangle`, `cone`, `eye`, `pump`, `orbit`. A figure's ring and triangle are smaller, with bigger stones |
| `FloatMotion` | Client.Core | what they do, from the frame times alone: bob, shot, glow, working. Allocates nothing |
| `FloatPlaces` | Client.Core | where they hang: in first person, on a figure, beside a robot |
| `FloatCues` | Client.Core | their sounds, by pattern |
| `FloatStones` | client | puts one renderer per stone there; the component sits on the held item's holder |
| `FloatFigure` | client | one figure's place, its wall check and its pointing arm |

**First person** (`Viewmodel.Float.cs`): a `front` item is an open frame round the crosshair, 0.80 m before the eye; at least 15° stay
free and it covers less than 2.5 % of the screen. A `side` item hangs low at the right. A shot moves the frame forward for 0.6 s.
Before a wall the picture is moved and shrunk toward the eye alike, so it looks the same and nothing sticks in the wall. There is no
swing. A switch uses the clock of §4: the stones fly together in 0.20 s and apart in 0.12 s; climbing sends them away too.

**On a figure** (`PlayerAvatar.Float.cs`): the holder is a child of the figure, not of the hand, but it is still `_held`, so hiding,
the cloak and removing work unchanged. The stones hang at the right beside the head; for the own figure in the Shoulder view at the
left, where the crosshair is not. Near a wall they move in, while the figure climbs, sits, hangs on a rope or carries a block they wait
small over the shoulder, and under a glider, in bed or knocked down they are gone. While they are used the right arm points the way
with an empty hand. Beyond 48 m they stand still.

**Shots.** Ask `TryMuzzle` first, then `FloatShot`: the muzzle is the stone that shoots *next*, and the shot spends it. A ring turns the
next stone into the same place; a press of the triangle takes one stone per shot. A spent stone is dark until the weapon's pause is
over. Other players' shots arrive as `ActionFx` and do the same in `FxRemote`; shots within 0.12 s of each other are one press and
are heard once.

**Work.** A drill turns with every swing (`FloatStones.Swing`), also on a spacewalk. A pump and a scanner say themselves when they are
used (`PlayerController.WorkStones`), so a hand that digs beside them does not set them off.

**Other places that draw a held item:** a robot companion has them beside it (`FloatStones.HangAt`), a thrown one flies as its icon, a
clip's `heldItems` go through the first-person view. A new place that draws held items must decide about `Kind.Float` too.

**Looks and cost.** The stones wear the ruins' stone with red signs (`GlyphStones`, no shader and no keyword of their own). Brightness is
one of four shared materials, never a property block. Edges are cut on a desktop from Medium up; Low, Potato and the browser draw plain
boxes. Motion is the same on every preset, because it is only transforms. With **Reduced effects** no stone ever moves; the glow alone
shows a shot and a working tool.

## Tests

- `FloatMotionTests` (§11, client suite) — for every floating tool in the data: the stones never touch or jump, one stone after the other
  shoots, each shot of a press has its own, nothing moves with Reduced effects, no allocation per frame. `FloatViewTests` — measured: the
  free crosshair, the covered screen at three shapes, the wall, and on a figure the crosshair in all three views from 40° up to 60°
  down. `FloatStonesWiringTests` — every place that draws a held item, as source text.
- `RifleDataTests` (server suite, #4920) — the word in the data, limits, worth, recipes, the robot. `RifleShotTests` — whom the aim
  help takes, the remembered press, two presses in one pause against the real server, the wiring. `RiflePoseTests` — measured on all
  six models: the crosshair free at rest, in the kick and while reloading, nothing near the camera, no open forearm in the picture,
  both hands on the gun without a stretched arm, the gun out of the (armoured) body at every look, the editor template.
- `AquarisGearClientTests` (§10, client suite) — the hold, the shots and pause of `HandAction`, whom a press may hit, and the Unity
  wiring as source text. Server suite `AquarisGearTests` — three targets for one price, who is spared, the reach across the
  world's seam, the pump, the scanner, the light stones and the armour.
- `HeldBlockLookTests` — which look a key gets (dye, glow, forms, designs, player forms, props, the cache key).
- `HeldHandsTests` — grip choice and data values, the fist on every data tool model, the palm/pinch/stem contact, the
  forearm, the swing pivot, the bare fist of #1033 unchanged; no hand face in the plane of an item face (#2798), the
  scanners held by their handle (#2799), nothing in the data swallowed by the fist and a grip-less small thing on top of it.
- `HandFormsTests` — the shaped hand stays within a finger's width of the boxes, the sleeve's folds overlap down to the
  forearm's end, the fingers close the way the handle runs, the palm stays below the item, no finger lies in the plane
  of an item face, and the climbing gear's pads sit on the bare fist.
- `WeaponTests.IsRanged_GoesByTheWeaponsRange` — gun or blade by range (#2800), and no weapon in the data sits at the
  melee reach.
- `HeldStancesTests` (#3763) — the pick recognised from the shipped data (every real drill stays a drill), drawn from its
  model without a flourish, the stance per kind, blades and the pick tipped up, the chop at rest at both ends and without
  a jump, and the Unity wiring as source text.
- `HeldSwapTests` — timing, one swap per switch, fast scrolling, turning round, draw-only, cutting it short.
- `HeldFlourishTests` (#3095) — the flourish per kind, each short with a cue and at rest at both ends, no jumps between
  frames, cutting it short, only the blade's idle repeat and its random pause, the bit of every drill in the data (none
  for the wooden pickaxe), the bit's spin-up and coast, the robots' idle fidgets, and (#3134) the gun's free hand — down
  at both ends, on the slide through the pull, racking only while it holds it, gone before the gun levels, unused by
  every other kind.
- `HeldMaterialRulesTests` (#2836) — the colour rule, a named material winning, every part of every model the game draws
  having a known material (the player palette included), the UV buckets and the outward-wound cube, the tile lift.
- `HeldGadgetModelTests` (#2837) — the list of gadgets, each drawing its own 4–32 parts with named materials, the remote
  control's model, the emitter fallback, every gadget different, no shared face planes, nothing hidden in the fist.
- `HeldLumpTests` (#2838) — the 24 lump items and their blocks, the palm grip, the lump the same per key and different per
  ore, knobs stuck to the core, no shared planes with each other or the hand.
- Server suite `HeldModelDataTests` — every gadget has a model, every `"m"` in the data is known and bound from the short
  key.
- `HeldMiniatureTests`, EditMode `HeldItemEditModeTests` and `BlockCubeFacesEditModeTests` — the older halves.
- `BeamTriggerTests` (#3898, client suite) — a tap never becomes a beam, the hold's start and first tick, ticks never
  closer than the weapon's tick at any frame rate, every stop, the intent on the wire, one beam against the real server,
  and the Unity wiring as source text. Server suite `BeamWeaponTests` — the data and its check, the unchanged tap, ticks
  that land and drain, the cadence against a spamming client, the reserve, every way the beam ends, reach, line of fire
  and aim, no beam with another weapon, companions, PvP, a plant set alight, and what the other players are told.
- `EnergyBowTests` (#4181–#4185, client suite) — the trigger (press and release, a tap, the full draw told once, a
  dropped draw, a control already down, an empty suit, a cancel), the bow's data (the stance, the model with its
  emitters and without a string), the look, the string's geometry and swing, the charge on the wire, a tap, half and
  full draw against the real server, and the Unity wiring as source text. `EnergyBowViewTests` — the first-person
  poses (above). Server suite `DrawWeaponTests` — the pinned values, the straight line from tap to full draw, the
  content check, a bio-lab change, what the server's clock grants (a claimed full draw too soon after the last arrow
  is cut down, spammed full claims gain nothing), reach by draw, cooldown and energy, a weapon without a draw ignoring
  the claim, PvP, and the robot.

The poses were checked by rendering the viewmodel and an avatar from an EditMode batch script (camera at FOV 80,
16:9, near plane 0.1 like `WorldRig`) — every kind at rest and at two swing phases, the switch frame by frame.
