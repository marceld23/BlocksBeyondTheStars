# Creature rig — how a blocky animal is built and animated

How the client turns a `NetCreature` descriptor into a moving body. The server is authoritative over
which creatures exist and where they are; everything in this document is render-only, runs on the
client, and never touches the wire, a save, or gameplay.

Related: [WORLD_GENERATION.md](WORLD_GENERATION.md) (which species a world rolls and how they move
through it), [CREATURE_TAMING.md](CREATURE_TAMING.md) (companions and their species snapshot),
[ART_BIBLE.md](ART_BIBLE.md) (the visual language the rig has to speak).

## The pieces

| File | Role |
| --- | --- |
| `CreatureBuilder.cs` | Builds the body from the descriptor — cubes in code, no art asset. The partials hold the rest: `.BodyPlans` (medusa, titan, arachnid, biped, worm, ray), `.Giants`, `.Parts` (limbs, heads, pivots), `.Primitives` (part and mesh primitives), `.Materials` (colours, textures, mood, coat kit) and one file per authored body (`.Hound`, `.Sounder`, …) |
| `CreatureRig.cs` | `LegRig` / `WingRig` / `RigDescription` / `CreatureLod` — what the builder hands the animator |
| `CreatureAnimator.cs` | Poses the rig every frame |
| `CreatureFeet.cs` | Decides when each foot steps and where it plants |
| `Shared/Definitions/CreatureGait.cs` | The pure gait mathematics (unit-tested off Unity) |
| `Shared/Definitions/CreatureIk.cs` | Two-bone leg IK (unit-tested off Unity) |
| `Client.Core/Creatures/CreatureHides.cs` | The hide name table, the pools and the per-part hide pick (unit-tested off Unity) |
| `Client.Core/Creatures/CreatureCoat.cs` | Species seed, proportions hash, coat pattern + pattern colour, per-part coverage, jitter |
| `Client.Core/Creatures/CoatMasks.cs` · `CoatBake.cs` | The pattern masks (drawn in code or read from a tile), the hide normalisation, the texel mix of hide × colours × glow |
| `Client.Core/Creatures/FaunaThemes.cs` | Planet themes, world motifs and the hide families they prefer (#2868) |
| `Client.Core/Creatures/GlowMasks.cs` · `CreatureEyes.cs` · `CreatureHorns.cs` | Glow patterns, eye looks and their textures, horn tiles and colours (#2862, #2866, #2867) |
| `Client.Core/Creatures/TiledCube.cs` | The part cube with per-metre tiled UVs |

The same descriptor must always yield the same body: every client draws a species identically, so
per-species variation is derived from the **species seed** (`CreatureCoat.SpeciesSeed`), never from
`Random` at build time. (`Random` inside the animator is fine — that is per-client cosmetic timing, not
body shape.) The seed is the species' world-unique `VoiceSeed` (#907) for a rolled species and the id
hash only for an authored one (`au_…`, whose id is unique and whose designed look must not change per
world) or a legacy server that sends no seed. It used to be `StableIdHash(SpeciesId)` for everything —
but rolled species are `sp0`..`sp8` on **every** planet, so slot 3 had the same hide and the same build
everywhere (#2829). Proportions (head size, girth, leg length) and the animator's gait phase use
`CreatureCoat.ProportionHash`, which mixes that seed; an authored species keeps the raw id hash, so its
proportions are exactly what they were. The only per-animal variation is the colour jitter below.

Eleven body plans branch in `Build`: **Standard**, **Titan** (#638), **Medusa** (#637), **Ray** (#1778),
**Colossus** (#1999), **Sandworm** (#2001), **Arachnid** (#2009), **Biped** (#2081), **Worm** (#2109),
**Leviathan** (#2111) and **SkyGiant** (#2112); the flowerling (#1760) is the standard body with a petal head. The
companions' **Robot** (#3295) and **Reindeer** (#3322), the bodies of Soaniri — **Sounder**, **Soundi**, **Soundrak**,
**Soundeling** and **Quali** (#3355, #3359, see "The bodies of Soaniri" below) — and the **Whale** of Earth (#3975, see "The
birds and the sea animals" below) branch off after them in their own partials.

**Worm (#2109, generation 18).** `BuildWorm`: a legless slitherer, knee- to hip-high (`WormRules`) — Marcel's finding
on a sand sea was that every "worm" walked, because the generator never gave a Land species 0 legs and a long body
could still roll the `Slitherer` style. The rig is the classic box head (skull, hinged jaw, eyes, antennae for the
horns) on a low pivot at the front, and behind it a chain of `BodySegments` (6–12) tapering links built with `AddTail`
and handed to the animator **as the tail**: `PoseTail` already runs its beat link by link (each lags the one before by
0.55 rad, 8–34° on the move, curled at rest), and a legless land crawler "undulates", so the whole body runs the wave
that is the slither — no new animator code. A belly stripe and, on a crested species, a dorsal ridge ride the first
links. Render-only, no colliders (small). The server side is the ordinary crawler: `MotionClass.Crawler`, no jumps.

**Leviathan (#2111, generation 18).** `BuildLeviathan`: the sandworm's body in the sea — a smooth tube of `BodySegments`
(24–36) thickest a third of the way back and tapering to a narrow tail stock, a pale belly plate, a dorsal fin over the
thickest part on a crested species, `FinPairs` (2–3) pairs of swept-back flank fins along the front two thirds, a fluke of
two horizontal blades on the last segment, dorsal spines for the horns, glow spots on a glowing species; the head is a
skull, a snout, two eyes and **two hinged jaws** (`Mandibles` = 2) with a row of teeth each — the worm's petal pivots, top
and bottom, so `PosePetals` opens them for the strike unchanged. The same `SandwormView` poses it along the shared
`SandwormPath` from the server's phase fields; its `Water` flag turns the sand fountains and the approach ripple into
pale spray (`Foam`), whatever the seabed. Colliders on the core and the skull (`MakeGiantBody`, the giant layer).

**SkyGiant (#2112, generation 18).** `BuildSkyGiant`: the gas giant's passive sailer — a tube of `BodySegments` (18–26)
thickest a quarter of the way back and tapering to a narrow tail, a pale belly plate, `WingPairs` (3–5) pairs of tall
thin **sails** standing up from the back over the front two thirds (leaning back, splayed out), a pair of broad **glide
fins** under the front third, a fluke of two blades on the last segment, a blunt head with a short snout and two eyes (the
mouth stays shut — it eats nobody), a crest on a crested species. No path is shared for it: the server moves only the
HEAD (the creature's position, interpolated like any creature's) and `SkyGiantView` lays the body out behind it along the
head's own recent **track** every frame — follow-the-leader through the curve it just flew (a jump over 40 blocks, the
longitude wrap, starts the track over); the sails sway on a slow beat. The server measures its hits along the same idea
(`GiantRuntime.Trail`). Colliders on the core and the skull (`MakeGiantBody`).

**Biped (#2081).** `BuildBiped`: an upright two-legger built from the shares in `BipedRules` (the server measures the
same body height from them) — two jointed legs under a stubby torso (the knees fold back, `KneeSign` +1, like ours), a
belly patch on the front, a hip block, and two arms from the shoulders (upper arm → `Elbow` → forearm → hand in the belly
tone), recorded as `ArmRig` (side, rest rotations) in `RigDescription.Arms`. The big head is the classic box with its
hinged jaw, built around a `HeadCentre` pivot lifted by half the head on a neck pivot at the top of the torso; the neck
is what the rig calls the head, so the shared gesture, gaze, jaw, eye and eyelid code works on it unchanged. The species'
horns are antennae with a bobble. `PoseArms`: walking, each arm swings with the OPPOSITE leg's phase (×0.8) and bends at
the elbow; standing, a small sway; begging (#2018) both arms go up and forward (−150°) and wave out of step; a hop
throws them up; lying down they hug the body. Render-only, no colliders (small and peaceful).

A giant body plan may also be **authored** (#2075): a `data/creatures.json` record with
`bodyPlan: "Sandworm"`, `"Colossus"` or `"Leviathan"` listed in a type's `authoredCreatures` becomes that world's giant
(the Ignivermis of Arena Nigra) — the rig builds it from the same numbers (`giantHeight`, `wormGirth`, `wormLength`,
`mandibles`, `horns`, `hide`, the two colours, `glows`), and the roster never spawns it as an animal.

**Arachnid (#2009).** `BuildArachnid`: a cephalothorax box and a sphere abdomen on eight jointed legs in four
rows (hips on the thorax flanks; the crawler stance splays them 22°), a head that is either the classic box
with its hinged jaw or a pyramid — the only creature part that is a mesh rather than a primitive. The pyramid
family (`CreatureHeadShape`: Pyramid, Spire, Frustum, Ziggurat) is built by `ArachnidHeadMesh` from the tiers in
`ArachnidRules.HeadTiers` (Shared, tested): one flat-shaded square frustum per tier, cached per shape, added
through `AddMeshPart` (the primitive helpers only make cubes and spheres). The eye clusters (2–8 eyes in two
rows) sit ON the front slope: `ArachnidRules.FootprintAt` says where the face is at a given height and the eye
is pushed out along the slope's normal, so nothing sinks into the mesh (the lesson of the flowerling's face,
#1997). Fangs are the species' `Horns` worn as chelicerae. The thorax, abdomen and head keep their colliders
(`MakeGiantBody`, the giants' layer) so the player bumps into the body and aims at it; the legs stay
render-only. The rig sets `LeggedCrawler`: a crawler by leg count (tripod / metachronal gait, no jumping) that
nevertheless strides at full amplitude without the beetle weave. `SetLurking` (from the wire's `Lurking`)
flattens the body, widens the splay and stops every flourish while it lies in wait.

**Begging (#2018).** `SetBegging` (from the wire's `Begging`) is the herd animal's "all eyes on the food" pose: the
head comes up and stays up (the grazing dip is scaled out), the body gets a quick little bounce on top of whatever
the gait does, and the long-idle flourishes stop. The real hops are server-side airborne arcs (`Airborne` +
`VertVel`, integrated like any jump); the bounce is the fidget between them. `CreatureView` also quarters the
species' call cadence for the three nearest begging animals, so a herd of twelve never floods the mix.

## Hides, coat patterns, glow, eyes and horns (#2829-#2831, #2860-#2868)

**Hides.** Every hide the client knows is one entry of `CreatureHides.All` (49 names; the tile is
`creature_<name>`): `EnsureTextures` loads them all once and **normalises** each (`CoatBake.Normalize`,
#2860): the tiles are authored dark but used as a multiply over the species colour, so every tile's luma is
mapped to one bright mean (0.82) and one spread (0.10 per standard deviation, gain capped at 6, clamped
0.45..1), a coloured tile keeping its colour as an offset. It used to be one fixed lift toward white
(`1 − (1 − v)·0.45`), which halved every tile's contrast — 21 of the 49 hides read as a flat colour in the
game. The normalised bytes are kept for the coat bakes, so a plain part and a baked part of the same hide
show the same texels. A tile that did not load is simply absent, and every pick skips it, so a pool never
yields a hole while any hide exists.

**Pools (#2861).** The pool follows the species, by precedence: water/amphibian → winged → lava → cave →
hunting → peaceful. Glow plays **no part**: the old glow pool (8 hides) came first and took 30 % of all
species, so those 8 were the 8 most common torsos everywhere; a glowing species now wears the hide of its
habitat and temper and shines in a glow pattern (below). "Hunting" is the species' **temperament**
(Aggressive or PackHunter, `CreatureHides.SpeciesHostile`) — not the wire's `Hostile` flag, which is also
true while a passive animal is provoked and false for a tamed hunter; the red tint still follows that flag
(it is a mood). A hide the server names (`NetCreature.Hide`) is worn exactly by an **authored** species;
for a rolled giant, arachnid, biped or worm it names a **family** (`CreatureHides.NamedFamilies`:
`plated` → plated, ridged, honeycomb, coarsescales, quilted …) the torso picks from by the species seed,
so those bodies wear the newer hides too. Measured over the rosters of every planet (40 seeds each), no
hide takes more than ~6 % of the torsos (it was 7.7 %, and four hides sat at 0.2 %).

**Planet themes and world motifs (#2868).** The server puts the species' home world on the wire
(`NetCreature.LookPlanet` + `LookSeed`, stamped into a companion's or a bio-lab clone's species so it
keeps its home look on another world). `FaunaThemes.For` turns them into a **theme** — from the planet's
`faunaTheme` override in `data/planets.json`, else derived from its flora theme, temperature and water
(cold, arid, savanna, tropical, swamp, fungal, crystal, ashen, alien, floral, ocean, temperate) — and a
**motif** rolled from the world's look seed: a favourite hide family and a favourite pattern group. A theme
weights hide families (`FaunaThemes.Families`: warmcoat, softskin, scales, armour, feathers, wet, bark,
fungal, crystal, dry, marked, reef); about half the rolled species pick from the theme's hides that are in
their pool, a fifth from the motif family, the rest from the whole pool (`CreatureHides.ThemedSource`; a
theme that shares nothing with a pool — a lava dweller on a cold world — leaves the pool as it is). A
third of the patterned species pick a pattern of the motif's group. Without the wire fields (an older
server) or for an authored species there is no theme.

**Per part.** About half the rolled species wear one hide everywhere; the rest mix: the head mostly
follows the torso (65 %), limbs and ornaments roll their own hide from the same (themed) list — a furry
torso on scaly legs. An authored species wears its designed hide everywhere. The builder asks the build's
coat (`CoatKit.Mat(CoatPart)`) for a material per **part role**:

| Role | Parts | Hide | Colour |
| --- | --- | --- | --- |
| `Torso` | body segments, disc, thorax/abdomen, hips, a giant's core, a colossus neck | torso | body |
| `Neck` | titan neck and trunk chains (long in Y) | torso | body |
| `Head` | the skull box, a giant's skull and snout | head | body |
| `Jaw` | jaw, eyelids, eye and antenna stalks, a pyramid head (a mesh without UVs) | head | body, never patterned |
| `Limb` / `LowerLimb` | thigh and arms / shin and sole | limbs | body |
| `Tail` | tail links — the worm's whole body | torso | body |
| `Belly` | belly slabs | torso | belly |
| `Wing` | wings, ears | ornament | body |
| `Ornament` | fins, crests, ridges, lobes, tentacles, hands, bobbles | ornament | belly (accent) |
| `Overlay` | the slabs of a placed back pattern | torso | pattern |

**Coat patterns.** A rolled species wears one of 33 patterns (about one in six wears none; an authored
species none), chosen by the species seed from those its body can carry (`CreatureCoat.PatternsFor`):

- *Surface, drawn in code* (tileable masks, every plan but the sandworm): cross stripes, tiger stripes,
  spots, rosettes, patches, speckles, marbling, scale bands — on torso, neck, head, limbs, tail and wings;
  the belly keeps its accent colour, jaw and accents stay plain. On parts long in Y (limbs, necks) the
  stripes are drawn transposed, so they ring the leg.
- *Surface, from tiles* (#2863): giraffe net, dalmatian, pinto, cheetah, jaguar, tabby, brindle, okapi,
  ladybird, poison frog, fire salamander, eye spots, tortoise, diamondback, chevrons, lengthwise stripes —
  16 two-tone 64² masks bundled as `creature_pattern_<name>` (luma above half = the mark), shifted and
  mirrored per species (`CoatMasks.Draw`). One is offered only while its tile loaded.
- *Placed on a part*: eye mask (a band at eye height on the skull — box heads with eyes), tail rings
  (bands round the tail links; on a worm the whole body), socks (shin and sole in the pattern colour),
  crest band (the accents — and a giant's plates, fins and sails — in the pattern colour), belly blaze
  (a light belly), **countershading** (#2863: standard and biped bodies up to size 2 — a darker back
  fading in three pixel-art steps down the flanks of torso and tail, on a pinned mesh; bigger flanks would
  stretch the hide too far, and a titan's neck is a stack of segments that would band).
- *Overlays* on a box torso (standard, titan, colossus): dorsal stripe, saddle, two-tone cape — thin
  slabs in the pattern colour laid on the collected torso boxes, each a little proud so nothing
  z-fights (`AddCoatOverlays`).

The pattern colour (`CreatureCoat.PatternRgb`) is a darker shade, a pastel lighter one or a gentle hue
shift (22–43°) of the body colour, at most 0.9 saturation, pushed until its luma differs from the body by
at least 0.14; the cape and the eye mask are darker, the blaze lighter. About one patterned species in five
wears a **bold** colour instead (#2864, `CreatureCoat.BoldRgb`): black marks on a warm vivid body (a
warning look: wasp, ladybird), white, cream, yellow or red marks on a very dark body, black or white on
everything else (zebra, panda, magpie) — never against the cape's or the blaze's direction, always the
luma step. On a world whose type has a **fauna palette** (#3448, Soaniri — the look's `FaunaThemes.Look.Palette`, the
home world's for a pet or a clone) the marks stay in its colours: no bold colour, and the shifted shade takes the hue of
a palette entry instead of a step round the wheel. A part the pattern covers fully just takes the pattern colour on its plain hide; masked parts
**bake** a coat texture (`CoatBake.Bake`: `lerp(body, pattern, mask) × normalised hide`), cached
statically per (hide, pattern, mask variant, mask seed, colours, glow) and capped at 768 textures (~17 MB
with the mip chains), past which new species simply go unpatterned and unlit. A species bakes one to a few.
A tile pattern whose tile did not load is skipped by probing onward, so only the species that picked it
change.

**One look resolver (#3972).** The builder asks one function for a creature's whole coat:
`CreatureLookResolver.Resolve(c, world look, pattern-tile availability, hide availability)` returns a `CreatureLook` —
body and belly colour, pattern, pattern colour, the hide of every part, the mask seed, the glow pattern and colour, and
which source decided it. The sources, in order:

1. **An explicit coat on the wire** — a species with coat variants (`coats` in `data/creatures.json`): the server picked
   one per animal from its `AnimalSeed` (`CoatVariants.Pick`) and sent its colours on `ColorRgb`/`BellyRgb`, its hide on
   `Hide` and its pattern on `NetCreature.CoatPattern` / `CoatPatternRgb` / `CoatMask`. The hide is worn head to tail; the
   masks are drawn from (species seed, mask variant 0..3), so a coat variant bakes at most four textures per part kind.
2. **The authored rule** — a designed species (`au_…`) without an explicit coat wears no pattern (this rule used to sit in
   the pattern pick, keyed on the id prefix).
3. **The rolled coat** — everything above: pattern, pattern colour and hides from the species seed, leaning toward the
   world's theme and motif; on a palette world (Soaniri) the marks keep the world's colours. Tile availability and the
   motifs are the client's, so this choice stays on the client.

Today no species has coat variants, so every look is exactly what it was — `CreatureLookResolverTests` pins a digest of
the looks of 6000 rolled and authored creatures over every body plan, theme, motif and palette, computed with the
decision functions before the resolver existed.

**Body-plan profiles (#3972).** What the decisions ask of a body plan — a box torso (the back overlays), a box head (the
eye mask), legs with shins (socks), which tail rings, accents, countershading, a belly slab, the sandworm's armour coat, a
hide worn head to tail, its own voice pool (and whether it is a recorded one), how its footprint and head reach are
measured, whether it is a giant, whether a spawned body keeps its colliders (`Solid`: arachnid, Soundrak, whale), keeps the
titan's despawn leash (`LongLeash`: titan, arachnid, whale) or swims with its whole body under water (`Submerged`: the whale)
— is one row per plan in `Shared/Definitions/CreatureBodyPlans.cs`
(`CreatureBodyPlans.Of(plan or wire name)`). `CreatureCoat.PatternsFor`, `CreatureHides.Pick`, `CreatureVoices.PoolFor` /
`SungPool`, `CreatureFootprint.Radius` / `HeadReach`, `CreatureSpecies.IsGiant` and the roster's giant check read the
table instead of comparing plan names; an unknown wire name (a newer server's plan) gets the `Unknown` row, which claims
nothing but a belly. A new plan is a new row. Still compared by name elsewhere (each a single-purpose rule, not a
decision table): the builder's `Build` branch per plan and its per-plan builders, the voice timbre rules in
`CreatureVoices` (medusa, arachnid, titan, biped, hound), `CreatureMotion` (glide, air fish, sky glider), the animator,
the generator's plan rolls and the server's giant, Soaniri and hound behaviour.

**Glow patterns (#2862).** A glowing species shines in one of seven patterns (`GlowMasks`): spot rows,
freckles, veins, rings, lateral lines, blotches, or glowing tips (fins, crests and tentacles fully, a few
freckles on the body — only on a body that has them). The glow colour is one of a luminous palette or a
light shade of the body hue. The glow mask is baked into the coat's **alpha** (0 = glowing texel, coloured
in the glow colour); `LitColor` has a `_Glow` material float (default 0, so every other user is
unchanged) that adds `colour × texel × _Glow × (1 − alpha)` on top of the lighting, so the pattern shines
at night and in caves. Every part a glow pattern reaches bakes. The old whole-body brightening (× 1.6 /
1.4) keeps only a soft rest (× ~1.18 / 1.12); the glow light and a giant's glow spots are unchanged.

**Eyes (#2866).** Ten looks (`CreatureEyes`): round, button, cat slit, goat bar, compound, ringed, double
pupil, star pupil, tall oval, big gleam — drawn in code as a 32² texture per (look, iris colour, glow), the
iris in the species' `EyeRgb` or a pick from a natural iris palette. The eye keeps its round shape: an own
sphere mesh (`CreatureEyes.BuildSphere`, poles on ±Z, the equator ring doubled) projects the texture onto
the front half (`CreatureEyes.SphereUv`) while every back vertex shows the sclera, so no triangle smears the
iris round the side; the separate pupil and glint spheres are gone. On a box head the eye sits just behind
the face (`AddHeadBox` records it), so its front stands out — the classic spot buried the whole eye in a
small head. Many legs and arachnids lean to compound
eyes, hunters to slits, grazers to bars and round eyes; an authored species keeps the classic round eye,
the flowerling a button eye. A glowing species' iris — and a coloured `EyeRgb` iris, the contaminated
animals' green — shines through the same alpha glow. The eye material is `LitColor` with floor 1 (lit
flat, like the self-lit eyes it replaces). Eyelids and sleep are unchanged.

**Horns and teeth (#2867).** Five horn tiles (`creature_horn_<name>`: ridged, grain, spiral, crystal,
bark; their length runs along the tile's v) normalised like the hides, one per species (crystal on about
half the species of a crystal world), in a horn colour per species (ivory, bone, black, amber, slate, the
classic dark brown; crystal horns a light tint of the body hue). Arachnid fangs and sandworm spikes take
a dark tone, tusks an ivory, teeth a white per species, on the grain tile.

**Mood, jitter and placement.** The hostile red and the companion green-cyan are lerps of the colours and
so are baked into a coat (they follow the mood; the body is rebuilt when it changes); the sleep dim, the
glow factor and the per-animal **jitter** are the material colour's multiplier. Jitter: five buckets from
the entity id (plain, ±5 % brightness, a 4 % warm or cool lean), so individuals differ a little while
materials stay shared (#1514: one material per (colour, texture, glow)). Every animal also wears one of
eight **placements** (#2865, `CreatureCoat.PlacementVariant`): its part cubes shift their UVs by a fraction
of a tile and may mirror them, so the same coat lands differently on each animal of a herd — no extra
textures, a few more cached meshes.

**Texel density.** Every cube part's mesh is swapped for `TiledCube` (same shape and bounds, so colliders
are untouched): its UVs repeat the hide once per 0.6 world units on every face — 1.2 for the coarse hides
(`CreatureHides.Coarse`: plates, bands, honeycomb, big scales …, #2860) — rounded to whole repeats clamped
1..8, one shared mesh per (repeats, pinned, placement). Hide tiles and baked coats are point-filtered
**with mip-maps** (#2860), so a fine hide calms down at a distance instead of shimmering while the pixel
look stays up close. The orientation is fixed: on the four faces round a part's Z axis u runs along Z (a
band across u rings the part), v runs up on the flanks and across on top; the end caps run u along X. The
eye-masked skull and the countershaded flanks take the **pinned** variant: v maps once over the height on
the sides (the band sits at eye height, the shade runs from the back down) and the top and bottom faces
keep to the tile's top and bottom rows; a placement never shifts a pinned mesh in v.

## Rig conventions

Parts hang off a `BodyRig` child of the entity root, so the animator can undulate the whole creature
without disturbing the root's movement-driven facing (which `CreatureView` owns, together with slope
pitch and flier banking).

**Every leg states its own identity.** The animator used to receive a flat `Transform[]` and infer
side and row from the array index — and the two body plans filled that array in opposite orders (the
standard path numbered the *rear* pair first, the titan path the *front* pair), so any gait keyed off
the row ran mirrored on titans. `LegRig` now carries `Side` (0 = left), `Row` (**0 = front-most** on
every plan), `Rows`, the segment lengths and a `KneeSign`.

**Rest poses are captured at build time** (`HipRest`, `HipRestPos`, `ShoulderRest`, …) and every
effect poses *additively* on top of them, so splay, gait, airborne tuck and idle sway compose instead
of overwriting one another.

**Hips sit at the body's real half-width.** They used to be pinned at `0.5` units while a wide body
(`bodyWide` up to 1.40) reaches `0.77`, so broad species grew their legs out of the middle of the
belly. `TaperAt` gives the half-width at a point along the spine, because the segments taper.

**Leg rows spread over the whole torso.** They used to be distributed over a single *segment's*
length regardless of body length, so a 4-segment body carried all its legs in a cluster at the
centre.

## The gait

The single most visible thing about a walking animal is whether its feet stay put while they carry
weight. The old animator advanced a sine wave at `3 + speed·2.2` — a rate unrelated to the distance
the body actually covered — so every creature in the game skated. `CreatureGait` fixes the
relationship:

```
stride length = 2 · legLength · sin(amplitude)      // the chord a planted foot sweeps
cycle rate    = speed ÷ stride length               // ⇒ the planted foot is stationary
```

Within the stance the **angle is the arcsine of a linear sweep**, not a linear sweep itself: it is
the foot's ground *position* that must move linearly (the hip travels over a still foot). A linear
angle leaves a ~15 % velocity ripple across the stance at 30°, which is exactly the residual skate.

`IdleAmpDeg`/`WalkAmpDeg` keep the amplitude in a deliberately narrow band (12°–30°): the cycle
*rate* carries the speed, the stride length only stretches ~2×, so the frequency range stays
believable. A giant's slow stride then falls out of the geometry — its stride length is metres — and
the hand-tuned `CadenceScale` from #638 is left as a small extra drag rather than doing the whole job.

### Footfall patterns

| Gait | Used by | Pattern |
| --- | --- | --- |
| `Walk` | everything at low speed | lateral sequence LH → LF → RH → RF, three feet always down |
| `Trot` | quadrupeds at mid speed, giants at speed | diagonal couplets |
| `Bound` | non-giant walkers at speed | front pair together, hind pair together |
| `Tripod` | 6+ legs at speed | the insect alternating tripod |
| `Metachronal` | 6+ legs at a crawl | a wave running from the rear legs forward |
| `Paddle` | swimmers and legless bodies | left/right half a cycle apart |

Giants (titan plan or `Size ≥ CreatureMotion.GiantSize`) and crawlers never bound. `IsAllowed` states
these rules and a test asserts `Select` never violates them for any body the generator can produce.

A gait change re-phases every leg, so the animator holds the switch until the speed is clear of the
transition band (`TransitionHysteresis`) and then cross-fades the two poses over `GaitFadeDuration` —
otherwise the legs pop.

Standing still the cycle rate is zero and the pose would freeze mid-stride, so the gait is faded out
against a barely-there idle sway.

### Body weight shift

`BodyBob` and `BodyRoll` ride on the same phase: walking and trotting bodies dip twice per stride
(once per support pair), a bounding body once, and only the gaits with a left/right support asymmetry
roll. This is what sells the body's mass; it is scaled by how much of the gait is showing, so a
standing animal does not bob on the spot.

## Joints

Every limb is jointed, mirroring the pattern `PlayerAvatar` has always used (shoulder → elbow → hand,
hip → knee → foot). A single rigid stick can only pendulum; it cannot shorten to clear the ground on
the swing or straighten to carry weight on the plant.

- **Leg**: hip → thigh → **knee** → shin → **foot** (a flat wide sole). `KneeSign` is `+1` when the
  shin folds backwards (an elbow) and `-1` forwards (a stifle): fore-limbs fold back, hind-limbs
  forward. A quadruped whose knees all bend the same way reads as a table. Bodies with six or more
  legs fold uniformly back and stand splayed instead. The foot counter-rotates the hip and knee so
  the sole stays flat on the ground rather than pointing at it.
- **Wing**: shoulder → inner panel → **wrist** → outer panel. Folding is the wrist's job — the outer
  panel swings back along the flank and the inner one tips up. The single slab this replaced could
  only be rotated bodily up over the back, which is not what a bird does when it lands. The wrist
  also trails the shoulder by about a fifth of a beat, which is what gives a wingbeat its whip.
  `Glides` (already on the wire, #1334) holds the wings spread with a little dihedral.
- **Tail / tentacles / trunk / neck**: chains of nested pivots. The beat travels outward as a wave
  instead of the whole appendage swinging as one rigid box.
- **Neck (titan)**: the head is parented to the top of the chain and a head gesture is shared out
  over the neck joints and the head, so a graze bends the whole neck. As a static stack a giraffe
  could only nod at the top of a rigid column and never reach the ground.
- **Medusa**: the rim arms are chains too, and the bell's own contraction drives their amplitude, so
  they trail the pulse instead of waving independently of it.

## Fins

`CreatureSpecies.HasFins` is a species trait (`NetCreature.HasFins` on the wire), but it is
**derived, not rolled**: `CreatureMotion.FinsFor` folds the species' own voice seed, so no generator
RNG is consumed and every world created before fins existed keeps its species bit-for-bit. Legless
water and amphibian bodies almost always carry them, a legged water body sometimes does, and a
medusa never does.

Because the derivation reads only persisted fields, a companion snapshot saved before the trait
existed can be lifted on load — that is what `CreatureMotion.HasFins(sp)` is for, and it is what the
server calls at the wire boundary rather than reading the raw flag.

A species with a horizontal fluke (`TailFluke`, #3975 — the dolphin, the whale) always carries fins, ahead of the roll.

Geometrically: pectorals on the flanks, a vertical caudal (or, fluked, two horizontal blades) on the tail's last link, and a dorsal when
the species is not already wearing a crest there. They beat on the paddle phase, and an amphibian
ashore folds them flat instead of rowing at nothing.

## Several heads, wing pairs and fin pairs (generation 6)

`Heads`, `WingPairs` and `FinPairs` (#1780–#1782) are counts on the descriptor, 1 on every body of an older
world. The rule for all three is the same: the parts are placed along the body like the leg rows, every part
states its identity (`WingRig.Row/Rows`, `FinRig.Kind/Side/Row`, `RigDescription.Heads[]/Jaws[]`), and the
animator never lets them move in lockstep — a copied part reads as one part drawn twice.

- **Heads** sit side by side at the front of a standard body, or each on its own fanned neck on a titan
  (the hydra). Each head breathes and gestures on its own phase (the later heads a beat behind), only the
  first head carries the gaze while the others follow a third of it and glance about, and a call opens one
  jaw at a time — they take turns.
- **Wing pairs** beat with a per-row lag: two pairs in opposition like a dragonfly, three as a rear-to-front
  wave, and 30 % faster per extra pair. The perch fold loops every pair.
- **Fin pairs** scull with a 0.8 rad lag per row (the metachronal wave); three pairs also get a second dorsal.

## The ray (#1778)

`BuildRay`: a flat disc, one wing per side built as a chain of three nested panels along the span, a
five-link whip tail, eyes on the top surface, the species' horns as cephalic lobes. `PoseRayWings` runs a
travelling wave outward along each side (the root panel leads and is the stiffest; each panel outboard lags
0.9 rad), slow in the water and a touch quicker in the sky, and the body's fish-weave is damped to a quarter
— a disc glides. A water ray banks into turns like a flier (the only swimmer that does); a sky ray is a
**sky glider**: a hoverer on the wire (it never lands), but `CreatureView` pitches it into its swoops and
banks it like a flier, from `CreatureMotion.IsSkyGliderBody`.

## The air fish (#1779)

A legless, wingless, finned Air body: the standard build with fins, the swimmer's body weave
(`RigDescription.Aquatic`), and `PoseFins` sculling in the air — slower and smaller than in water, and never
folded, because a hovering fish rows all the time. Also a sky glider — it holds its height over hills (ENTITY_MOTION.md,
"Sky gliders hold their height") and, like every flying animal, casts a drop shadow straight below it (`BlobShadow` flier
mode, GAME_FEEL.md), so ten blocks over a slope it reads as flying, not as a fish climbing the mountain (report
2026-11-27, #4061, #4062).

## The hound (#3327)

The Schuppenhund (Jafar's scale hound, generation 34) is a standard quadruped underneath — `Build` lets `"Hound"` fall
through to the standard body, so an older client draws it as a plain four-legger. `CreatureBuilder.Hound.cs` adds, from
traits any species may carry (all zero on every other species, so nothing is built for them):

- **Muzzle** (`SnoutLength`): the upper half on the skull, narrower than the face so the eyes at its sides stay clear,
  with a dark nose; the lower half on the jaw pivot, in front of the jaw box, so it opens with every call and every bite.
  Its depth is `CreatureFootprint.HoundMuzzleDepth` (`SnoutLength × 0.8u`) — the server's head reach uses the same number.
- **Teeth** (`HasTeeth`): two rows of three a side, the front pair longer (the fangs).
- **Ears** (`EarStyle`): two blocks with a tip on pivots at the crown — pointed, tall, or swept back — added to the rig's
  ears, so `PoseEars` sways and flicks them like the titan's.
- **Claws** (`HasClaws`): three horn-coloured cubes at the front of every sole.
- **Tail:** set higher on the rump, longer and thinner (four links).

`CreatureHides` gives a hound the one scale hide its world rolled on every part, head included. `CreatureAnimator.Hound.cs`
layers its body language on the standard poses (which set every rotation fresh each frame): the head drops while it stalks
(hostile, moving slowly), the tail is carried a little up at rest, low while it stalks and straight back while it charges,
a tamed hound wags, and the ears prick while it watches you and pin back while it charges. The gait needs nothing new:
four legs walk, trot and — at a charge — bound (`CreatureGait.Select`). `CreatureView` lunges and snaps a hound's jaw
exactly when the server's bite lands (the fresh hit report from it), never on the random attack cadence.

## The animals of Earth (#3973)

The first seven Earth animals are fixed species in `data/creatures.json` (`dog`, `cat`, `rabbit`, `cow`, `sheep`, `monkey`,
`elephant`), built from the existing body plans and traits — no new plan:

| Animal | Body | What makes it read as that animal |
| --- | --- | --- |
| Dog | `Hound`, size 0.8 | fur coat (the explicit coat's hide wins over the hound's scales), `Floppy` ears, a muzzle with teeth, the hound's long tail |
| Cat | `Hound`, size 0.45 | `Pointed` ears, a short muzzle (`snoutLength` 0.25), claws, the long tail |
| Rabbit | `Standard`, `Hopper`, size 0.35 | `Tall` ears (the ear trait works on every standard head) |
| Cow | `Standard`, `Grazer`, size 1.5 | two horns, the `Patches` coats |
| Sheep | `Standard`, `Grazer` | the `wool` hide, which `CreatureBuilder.Coat3d.cs` already draws as a shaggy fleece |
| Monkey | `Biped` with two arms | the biped's tail (`hasTail`) |
| Elephant | `Titan`, size 3.5 | `hasTrunk` (now on the record, so the titan builder draws the trunk), two horns worn as tusks, the `wrinkled` hide |

The one new builder trait is `CreatureEarStyle.Floppy` (appended; `CreatureBuilder.Hound.cs` → `AddFloppyEars`): two flat flaps
on pivots at the top edges of the skull, flipped to hang down beside the head and splayed a little outward, registered as the
rig's ears so `PoseEars` sways them from that rest. A dog and a cat wear the hound body without being the Schuppenhund: the
Schuppenhund's rules (aggro range, charge, one about at a time, VEGA's warning, the scan's bite line) follow
`HoundRules.IsScaleHound` — the hound body that hunts — while `CreatureAnimator.Hound.cs`'s body language (the tail carried
up, the wag when tamed) suits them as it is.

**Coats.** Each record lists 4–7 weighted coats in real-life colours (`CoatVariant`, see "One look resolver" above): the
dog black, brown, golden, white, black-and-tan (`Socks` in tan), dalmatian, brindle; the cat black, grey and ginger tabby,
white, black-and-white (`Pinto`), tortoiseshell (`Patches`); the rabbit agouti (`Speckles`), grey, white, black-and-white; the
cow Holstein and brown-and-white (`Patches`), brown, black; the sheep white, cream, black, brown; the monkey brown, grey,
golden, black-and-white; the elephant grey, dark grey, dusty brown-grey, red-dusted (after a dust bath in red earth). Every animal picks one by its `AnimalSeed`, a
companion keeps the seed, so a tamed dog keeps its coat.

**Voices (#3973).** A species may name its own recorded calls (`voices` on the record → `CreatureSpecies.Voices`, a
`SpeciesVoices` table by `VoiceMood`; on the wire `NetCreature.Voices` / `NetFaunaSpecies.Voices`, encoded
`calm|alarm|friendly`). Each entry is a CALL (`animal_dog_bark`); its two takes (`_a`, `_b`, `AnimalCalls.Takes`) are the
clips in `client/Assets/Resources/audio/`, so every call alternates. The mood rule (`CreatureView.Audio.cs`):

| Mood | When | Dog | Cat |
| --- | --- | --- | --- |
| `Calm` | the idle call, a herd member's answer, the distant call | bark | meow |
| `Alarm` | startled (and the herd's echo), hurt, turning on a player, a companion's warning | growl | hiss |
| `Friendly` | begging, fed, tamed, content beside its owner, asleep (quietly) | whine | purr |

An empty `alarm` or `friendly` list plays the calm calls — except asleep, where a species without a friendly call stays
quiet (a cow does not moo in its sleep). `CreatureVoices.Derive` turns the table into a voice that is never processed (no op,
no tail, no layer, one call per phrase, a flat contour) and keeps its natural pitch (`KeepsNaturalPitch(voice, plan)`, as for
the Soundi); the calling rate is the body's. A client without the takes keeps the body plan's generated voice.
`AnimalCalls.All` lists the 22 recorded calls; content load rejects any other name, and `EarthAnimalsTests` keeps the list
and the bundled files in step.

**Away from Earth (#3976, generation 49).** The dog and the cat may be a villager's pet and live wild on other habitable
worlds, the cow, the sheep and the chicken may stand in a village pen — always the record's body, coats and calls
([WORLD_GENERATION.md](WORLD_GENERATION.md) §64).

### The birds and the sea animals (#3974, #3975)

The last five Earth animals bring three body parts and one body plan, all data-driven and absent on every older species:

| Animal | Body | What makes it read as that animal |
| --- | --- | --- |
| Chicken | `Standard`, two legs, wings, size 0.45 | a ground bird (a winged land walker bounds when startled), `Cone` beak, comb and wattle, the feather coat |
| Parrot | `Standard` flier, size 0.5 | a dark `Hooked` beak, bright coats (scarlet, blue-and-yellow, yellow, green, grey with red `TailRings`) |
| Eagle | `Standard` flier, size 0.9 | a yellow `Hooked` beak and talons (`hasClaws`); the bald eagle's white head is a white `EyeMask` band |
| Dolphin | `Standard` swimmer, size 1.3 | a `Rostrum` (the beak trait in the head's colours), `tailFluke`, the dorsal fin |
| Whale | `Whale`, size 5 | its own body (below) |

**The beak (#3974).** `beakStyle` (`CreatureBeakStyle`: `None`, `Cone`, `Hooked`, `Rostrum` — appended values only),
`beakLength` (a share of the head's depth unit, 0 = the style's default, at most `CreatureBeaks.MaxLength`), `beakRgb`
(0 = the species' horn colour; a rostrum wears the head's and the jaw's coat) and `hasComb` travel record → species → wire
(`NetCreature`, `NetCompanion`). `CreatureBuilder.Beak.cs` builds it on the standard body's head like the hound's muzzle: the
upper half on the skull below the eyes, the lower half on the jaw pivot in front of the jaw box, so it opens with every call.
A cone is a base block and a narrower tip; a hooked beak a deep upper half whose front block hangs down over the short lower
half; a rostrum a long jaw pair whose lower half leads. The comb is three red lobes on the crown (`CreatureBeaks.CombRgb` —
combs are red in every breed, so it is no coat colour), the wattle hangs from the jaw. The depth in front of the face is
`CreatureBeaks.Depth` (`length × 0.8u`, the muzzle's scale) — the builder draws exactly that, and the server's head reach adds
it (`CreatureFootprint.HeadReach`; 0 without a beak, so no other head reach moves). The personal-space radius is unchanged.

**The fluke (#3975).** `tailFluke` (record → species → wire) turns the finned standard body's vertical caudal fin into two
flat blades swept back 28° from the tail stock (`CreatureBuilder.Cetacean.cs` → `AddCaudalBlade`, `AddFlukeBlades`),
registered as `FinKind.Fluke`. A fluked species always carries fins (`CreatureMotion.FinsFor`: a fluke is a fin, before the
seed's roll). `RigDescription.Fluked` changes three poses in `CreatureAnimator`: the tail links beat up and down (0.6 of the
fish's arc, no rest curl), the fluke pitches a beat behind them, and the body rocks nose to tail (a quarter of the weave as
pitch, a sixth left as yaw, a third of the roll).

**The whale (#3975, `CreatureBodyPlan.Whale`, appended after `Quali`).** A body of its own, in the whale's unit
`u = ½·clamp(size, 0.4, 5.5)` (`WhaleRules`, which the server's footprint and body height read): 8u long (a size-5 whale is
20 blocks, its individuals 14–22), 1.5u high, drawn with its belly at the position and centred on it lengthwise. Three
tapering torso boxes (the back sloping down, the belly rising a little), a belly plate, the big box head (1.4u deep) with its
hinged jaw — the song moves the mouth —, small eyes low on the sides near the mouth's corner, a blowhole on top toward the
back, five darker throat grooves under the jaw and the chest, a three-link tail stock ending in the fluke, two long flippers
(swept back and down on an inner pivot, so the animator's scull poses the outer one; the accent tone — a humpback's white
flippers) and a small dorsal fin far back. The torso boxes and the skull keep their colliders (`MakeGiantBody`), so the
player bumps into it and can hit it. Its profile row: `Solid` (the client registers it with the giants' collider lookup),
`LongLeash` (the titan's despawn range), `Submerged` (its swim band ends its body height under the surface), its own
footprint (`BodyFootprint.Whale`: half its length, at most 11, inside `CreatureFootprint.MaxRadius`), no head reach (a
swimmer), not a giant (the spawner places it like any animal, one or two). Coats: blue-grey mottled (`Speckles`), dark grey
with a white belly, humpback black and white. Its song keeps its natural pitch like every recorded voice.

## The school club animals (#4122)

Five animals drawn by the children of the school club (#4123–#4127). One new body plan (`Horse`) and four traits any species
may carry — `SnoutStyle`, `DorsalFins`, `Antennae`, `Sparkles` on `NetCreature`, all `None`/0/false on every older species,
so nothing is built for them and an older client simply draws the plain body. The Verrücktes Huhn (#4127) is the chicken's
body as it is; its zigzag running is server-side (`LocomotionStyle.Crazy`).

### The horse (#4123, #4124, `CreatureBodyPlan.Horse`)

`CreatureBuilder.Horse.cs` → `BuildHorse`, dispatched in `Build` like the whale. A horse on the standard jointed rig, in the
standard plan's unit `u = ½·clamp(size, 0.4, 3)`, so `CreatureAnimator` walks, trots, gallops, breathes, grazes and flicks its
ears like any quadruped. Unlike Rudolpho it wears the server's colours and coat exactly like the standard body (`MoodOf` →
`NewCoat` → `_coat.Mat(CoatPart…)`, the hostile red cast, the sleep dim and the companions' cast included):

- **Body:** a deep chest, a barrel and a rump — three box torso parts in `_torsoBoxes`, so the back overlays fit (the saddle
  lies on the barrel, the middle part) — and a belly slab in the belly colour.
- **Legs:** long (hip at 1.55u, the reindeer's is 1.3u): a muscled coat thigh (`Limb`), a slim cannon and a fetlock
  (`LowerLimb` — an explicit `Socks` coat gives a horse its white socks), and a hoof in the species' dark horn colour.
- **Neck and head:** a long neck on a fixed 26° forward lean (the animator owns the neck joint) with a **mane** — six hair
  blocks along its crest from the withers to the poll — and a long face pointing about 35° down: skull, muzzle, a darker
  nose pad with two nostrils, a hinged jaw (the voice moves it), two eyes on the sides of the skull, two upright ears on
  pivots in the rig's ears and a **forelock** between them.
- **Tail:** a long **hair tail**: a root pivot tilted 62° down holds a chain of five hair links that widen a little toward
  the end; the links are the rig's tail, so it swishes and curls around the body at rest.
- Mane, forelock and tail are a darker shade (0.55) of the body colour on the `shaggy` hide. `Glows` adds the standard
  body's point light (`AddBodyGlow`, shared with the standard path).

**The fifth leg (#4123, `Legs = 5`).** The standard builder places legs in pairs (`legs / 2` rows), so the horse has its own
layout, `HorseLegLayout` (Client.Core): the front pair is row 0 and the hind pair row 1 **of two rows** — exactly a
quadruped — and the fifth leg stands alone under the middle of the belly (x = 0) as **row 1 of three rows, side 0**. The
pairs keep two rows on purpose: `CreatureGait.PhaseOffset` pairs the trot and the bound by the row's parity, so a hind pair
numbered row 2 of 3 would trot with the front foot of its own side (a pace) and bound together with the front pair. The
centre leg's own phase puts it between the left hind and the left front foot in the walk, with the right-front/left-hind
diagonal in the trot and with the hind pair in the bound; five legs still select the quadruped gaits (`Select`: legs ≤ 5).
It folds and tucks like a hind leg (`KneeSign = −1`, and the rest tuck folds every leg that is not row 0 forward), and the
foot planner, which pitches the body from row 0 and row `Rows − 1`, counts it as neither front nor rear.

### Snout, back fins, antennae (#4125, #4126)

`CreatureBuilder.SchoolClub.cs`, one call each from the standard body's build path:

- **Pig snout** (`SnoutStyle = "Pig"`, `AddSchoolClubHead` → `AddPigSnout`): a flat disc on the face's front in a lighter,
  pinkish shade of the body colour, its bottom on the jaw line below the eyes, with two dark nostrils. It sits on the skull,
  so it stays put while the jaw opens.
- **Shark fins** (`DorsalFins` 1–2, `AddSharkFins`): one fin over the middle, or a tall one over the shoulders and a smaller
  one (0.62) over the rump. Each blade is four stacked slabs whose front edge steps back much further than the rear edge,
  so the leading edge slopes and the tip points back — a shark's dorsal fin. In the accent colour (`Ornament`), registered
  as `FinKind.Dorsal` (a slight sway). Independent of `HasFins` (a swimmer's whole fin set): the Hai-Schwein walks, and as an
  amphibian it swims with the body's weave, its fins cutting the surface.
- **Antennae** (`Antennae` 1–4, `AddAntennae`): thin stalks in the head's hide (`Jaw`) on top of the head, leaning a little
  back and out, each with a dark ball (the species' dark horn) at its tip. Each stands on a pivot added to the rig's ears, so
  `PoseEars` sways and flicks them. The face keeps its eyes — unlike `EyeStalks`, which moves the eyes onto stalks.

### Sparkles (#4124)

`Sparkles = true` (the Glitzerpferd; any body plan that calls `AddSparkles`, today the standard body and the horse) adds a
`CreatureSparkles` component on a child of the body rig (a rebuild takes it away with the old body). Each spark is a small
four-pointed star — two thin crossed gold bars and a near-white diamond core, plain `Unlit/Color` cubes whose materials are
set once at creation (no keyword or material switch afterwards, which WebGPU would not pick up) — that drifts slowly around
the body, bobs, faces the camera, spins and twinkles (its size follows a squared positive sine: it flashes up and is gone for
a moment). No shadows, no allocation per frame; it honours the creature's level of detail (a third of the frame rate at
`Far`, hidden at `Frozen`). The count per graphics tier (`CreatureSparkleBudget`, Client.Core):

| Tier | Sparks | Light |
| --- | --- | --- |
| Desktop **High** | 12 | the glow light every glowing creature has (`Glows`) — the sparks add none |
| Desktop Medium / Low | 9 / 6 | the same |
| Desktop **Potato** | 4 | the same (no extra light) |
| **Browser** (WebGL/WebGPU), phone, tablet | 4 on every preset | the same (no extra light) |
| Reduced effects on | 4 | the same |

### The Dignarkdinner (#4275, `CreatureBodyPlan.CrystalBiped`)

A hostile blue crystal being designed by Ben from the school club (terrain generation 53). The plan is appended after `Horse`
(persisted number 22) and travels as its name on `NetCreature.BodyPlan`; an older client that does not know the name draws
the standard body (`CreatureBodyPlans.Unknown`). Its profile row: no box torso, box head, socks, tail or belly slab (no placed
pattern fits), footprint `Crystal`, head reach none (upright), neither solid nor a long leash, the habitat voice.

`CreatureBuilder.CrystalBiped.cs` → `BuildCrystalBiped`, dispatched in `Build` after the horse. Every share is a constant of
`CrystalBipedRules` (Shared), which the server's body height and footprint read too. With the drawn size
`s = clamp(size, 0.6, 3)` the standing height — feet to the tip of the middle crown spike — is `s` blocks:
`LegShare 0.26 + BodyShare 0.52 + CrownShare 0.22`.

- **Body = head:** one faceted body (core plus two crossing slabs, which read as an octagon from above; 0.40s wide, 0.30s
  deep) with a dark blue step into the hips, a narrower brow under the crown and a dark facet down the front and on the back.
  There is no neck and no separate head: two small dark eyes (0.07s, very dark blue, never pure black) sit on its front at
  0.72 of the body height, on a `Face` pivot with blinking lids. The pivot is **not** handed to the animator as a head
  (`_headPivot = null` before `Describe`), so the eyes never turn away from the body — `PoseHead` skips a missing head.
- **Crown:** five spikes in a row across the top (0.08s, 0.14s, 0.22s, 0.14s, 0.08s — the middle one tallest), each a wide
  foot in the crystal colour under a narrow bright tip.
- **Shoulder plates:** a large hexagonal crystal plate on each shoulder (centre 0.33s out, corner radius 0.13s): three
  stacked bands — full width, two thirds, one third, each taller — with a dark facet in the middle, tilted 16° so the top
  leans out. They sit on the body, not the arm, so they stay put while the arms swing. Their outer edge is the widest part
  of the body: the ground radius is `0.46s` (`CrystalBipedRules.FootprintRadius`, `BodyFootprint.Crystal`).
- **Arms:** two hanging arms of tapering shards (0.40s long: a dark upper shard, an elbow, a light lower shard, a bright
  narrow tip) on shoulder pivots 0.27s out, hanging 5° away from the body. They are `ArmRig`s, so `PoseArms` swings them
  against the legs while it walks (`NetCreature.Arms` = 2).
- **Legs:** two jointed legs (hips ±0.11s, length 0.26s) on the biped's rig — a dark thigh, a light shin, a dark block
  foot; the knee folds the shin back (`KneeSign = 1`). The animator uses the existing two-legged gait and the foot planner.
- **Colours:** the species colour (light blue) on the crystal parts, the belly colour (dark blue) on hips, facets, thighs,
  upper arm shards and feet, a brighter shade (35 % toward white, the `crystalline` hide) on the spike and arm tips. The
  hostile red cast is only 0.12 (the usual 0.25 would turn the blue purple); the sleep dim and the companions' cast apply as
  on every body. `Glows` adds a soft blue point light in front of the body (range 2.5s, intensity 0.6, no shadows).

**On the server.** The collision body is `ceil(height − 0.05)` cells (a size of 1.7: two cells). Everything it does is an
existing rule its record switches on — `Aggressive` (the classic aggro range, bites only while planet enemies are active,
`AttackDamage` 5 a second), a `Strider` of speed 3 (its charge, 1.3 × speed, stays below a walking player's 6 blocks a
second, so walking away always escapes it), 60 health, two diamonds as a `Material` drop. Its own rule is a cap: at most
`CrystalBipedRules.MaxWildAtOnce` (2) wild ones of the species at a time (`GameServerCreatureDignarkdinner.cs`, checked
for the leader and for every group member). Its scan line `ui.scan.body.crystal` comes from `SchoolClubScanTraits`. Its
two recorded calls are `animal_crystal_call` (calm and friendly) and `animal_crystal_alarm`.

## The bodies of Soaniri (#3355, #3359, #3366)

The Sounders story pack (epic #3368) brings five body plans, appended after `Reindeer` (`Sounder` 15, `Soundi` 16, `Soundrak`
17, `Soundeling` 18, `Quali` 19 — the numbers are persisted, `SoundersCreaturesTests` pins them). `Build` hands them to
`BuildSoundersBody` (`CreatureBuilder.Sounder.cs`), each in a partial of its own; their numbers live in Shared
(`Shared/Sounders/SounderRules.cs`, `SoundersFauna.cs`, `SoundelingRules.cs`), so the server's heights, footprints and caps
measure the drawn bodies. Four are authored records in `data/creatures.json` (`soundi`, `soundrak`, `quali`, `soundeling`;
`fixedName`) that join a roster only where a planet type lists them in `authoredCreatures` — the Sounders' world
`sounder_world` (Soaniri); the Sounder itself is an NPC look.

**Colours (#3423, Justus 2026-11-08: everything on Soaniri light blue and light green).** The Soundi is light blue with mint
(`SoundiRules.Fur`/`Mint`), the Soundrak light blue with a mint belly (`SoundrakRules.Skin`/`Belly`, the records' `colorRgb` /
`bellyRgb`), the Soundelings wear one of six light-blue and light-green pastels (`SoundelingRules.Pastels`), a living Sounder a
light-blue or light-green skin with a deeper blue or green sash (`SounderRules.SkinTones`/`SashTones`, pale mint inner ears),
and a Quali's light-cyan bell glows aqua-mint. Every body is clearly lighter than the light-green moss or a different hue, so it
reads on the ground; `SoaniriPaletteTests` holds them all in the blue/green band. #3448 (Marcel 2026-11-09) adds the rest of
Soaniri's living beings: the five rolled species wear the planet's `faunaPalette` (light blues, aquas, mints; their coat marks
stay in it, see "Coat patterns") in fur and skin (`faunaTheme: "cold"`), the micro-fauna take their colours from it, and #3449
dresses Mirun's villagers and the Eldest like every Sounder NPC (`SounderRules.LookFor`, the Eldest at `MaxSize`).

| Plan | File | Body |
| --- | --- | --- |
| **Sounder** | `CreatureBuilder.Sounder.cs` | 3–4 blocks (`SounderRules.HeightFor`: 3.3 × a scale of 0.9–1.2): very long legs on toeless pads (48 % of the height, the knee folds back), a thin torso with the **disc slot** in a raised rim on the chest, **four** thin arms in two pairs (`ArmRig.Row` 0/1; the hand bent a little off the forearm — the sketches' wavy arms), a thin neck, a small **eyeless** head with a mouth that is always a little open on a hinged chin (the jaw), two long hare ears (base, inner panel, a tip bending back) on pivots `PoseEars` sways. Living: skin (`ColorRgb`) and a woven sash round the waist (`BellyRgb`). **Echo**: the same body in a translucent teal (`Ghost`: the always-included Cloud shader, alpha-blended — no new shader), glowing (a soft point light) and floating (`RigDescription.Drift`/`Hover`). |
| **Soundi** | `CreatureBuilder.Soundi.cs` | The animated series' Soundi, knee-high (`SoundiRules`, standard unit): a round fluffy body with tufts on four short chubby legs with mint paws, a mint chest, a big round head with fluffy cheeks and **no eyes**, a mint muzzle with a little nose and a **wide smile** (a flat middle, two upturned corners), a mint chin on the jaw that opens as it sings, **huge pointed ears** (three tapering tiers with mint insides, taller than the head), a bushy tail of three links growing fluffier to a mint tip. |
| **Soundrak** | `CreatureBuilder.Soundrak.cs` | About ten metres (`SoundrakRules.HeightFor`: `Size × 1.8`, the general render-height rule, so the large-body checks fit): two very short toeless legs on round pads, a stack of eight leathery light-blue segments narrow at the bottom, thin at the waist and clearly wider at the crown (`SoundrakWidths`), a lighter front panel below, the oval **bud mouth** on top (five lips round a dark throat, `RigDescription.Petals`; a part-less jaw pivot carries the voice pulse) and five **tentacles** hanging from the upper back (`PoseTentacles` sways them). The body keeps its colliders on the giants' layer (`MakeGiantBody`), and `CreatureView` registers them like the arachnid's. |
| **Soundeling** | `CreatureBuilder.Soundeling.cs` | A pastel fluff ball (one of six light-blue and light-green pastels per animal, by its id) on two tiny feet: a puff, eight tufts, a curl and a tiny cooing mouth on the ball, **no eyes** (like every creature of Soaniri) — the ball is the rig's head, so it turns to you — a soft light, and a hidden lamp it holds up while it carries a light (`RigDescription.CarriedLight`, shown by `SetCarrying` from `NetCreature.CarriesLight`). |
| **Quali** | `CreatureBuilder.Soundeling.cs` | The medusa at giant scale (`QualiRules`, size up to 12, a bell ≈ 9 blocks across): a see-through dome over a glowing veil and core, glowing beads round the rim, twelve long see-through tentacles and four frilly arms (chains the medusa poses wave with the bell's pulse), a light of its own. |

`CreatureAnimator.Sounders.cs` layers their body language on the shared poses: the Sounder's lower arm pair waves a beat behind
and every elbow sways; an Echo floats a hand above the ground with a slow bob and lets all four arms drift; the Soundi carries
its tail up; the Soundrak's lips open with every call (the jaw pulse) and close over half a second, a little open while it is
provoked; a Soundeling asleep — or hiding in the dark — squashes into a ball with its feet tucked in.

**Voices.** Each speaks with its own recordings (`CreatureVoices.SungPool`): `soundi_call_01..14`, `soundrak_scream_1..3`,
`quali_song_1..2`, `soundeling_coo_1..3` — never processed, layered or chained (one recording per call, a quali's with a long
tail), at their own pitch (`KeepsNaturalPitch`: `CreatureView` skips the size rule), and every call picks a fresh recording
of the repertoire (`CreatureVoices.Repertoire`, `CreatureView.Audio.TakeOf`) — a Soundi sings all fourteen. The scan words
them "Sings", "A short, loud scream", "A slow, glassy song", "Coos softly".

**The server's rules** (`GameServerSoundersFauna.cs`, `GameServerSoundelings.cs`): the spawner keeps one Soundrak and three
Qualis about (`SoundersFauna.MaxWildAtOnce`; a herd member too), the giants vary only a third as much in size; a Quali can
never be hit or pushed (`srv.attack.quali`). The **Soundrak is hostile from the start** (#3424, on every world, no story
progress needed): it screams (a `SoundFx` from its crown, every 9–15 s) at the nearest player in its territory (18 blocks); a
player it notices within `SoundrakRules.NoticeRange` (11 — inside the 11.6 blocks it hunts from) hears the scream as a
**warning**, and one still that close `WarningSeconds` (2.5 s) later is attacked: provoked into the classic charge, and it
**strikes in chunks** like the Schuppenhund (#3750: its record's `biteDamage` 12 every `biteInterval` 2 s, `attackDamage` 6 as
the per-second equivalent — the 3 health a second it drained before sat just above the natural healing of 2 a second and below
it behind armour, so the health bar never moved; the client lunges on every strike, `CreatureReach.LungesOnHit`; the usual
give-up after a 7 s chase means about four strikes, death sends the player to the respawn choice). Any scream from the last
`WarningMemorySeconds` (8 s) counts as the warning, otherwise it screams again first (`SoundrakRules.AlertFor`); a player who
backs out of the notice range is let go. It attacks only with planet enemies on (Peaceful and Creative: screams only), never a
player who soothes it (the items pack's `partial void SoothesSoundraks` — the calm disc), notices a wearer of the whole obsidian
set only from half the range (quiet steps, `PreyOverlooked`), and does nothing while it is calm (`CalmCreature`/
`CalmCreaturesNear`: the Resonance Blaster, a story beat — no grudge, no hunt, no bite while it lasts). Its record stays
`Territorial` (not `Hostile`): it is not drawn red until it attacks, and companions do not pick fights with it. A **Soundeling** sleeps curled up at night
and nothing wakes it; by day under a roof with no light within 6 blocks it walks to a light within 8 or curls up and hides
(drawn asleep); handed a lamp with the Feed key ([CREATURE_TAMING.md](CREATURE_TAMING.md)) it coos, thinks for 1.5 s, carries
it to the nearest dark free cell 2.5–12 blocks away (under a roof, unlit, on solid ground, never where the giver could not
build) and places it as the giver's block, cooing; at a timeout or nightfall it takes the nearest good cell, or sets the lamp
down as a drop. **Sounder NPCs** are ordinary NPCs whose `Look` (`sounder`, `sounder_echo`) rides on `NetNpc.Look`
(`SpawnSounderNpc`, `GameServerSounderNpcs.cs`); `NpcView.Sounders.cs` builds the rig under the NPC's root (the human avatar
stays, hidden), feeds its gaze, hums (`SounderVoice`: `elder_hum_1..2`, `echo_hum_1..4`) and shows the hum, never words, in
the bubble.

Tests: `SoundersCreaturesTests` (plans, records, rosters, sizes, footprints, voices, light items, locales),
`SoundersFaunaServerTests` (caps, the Quali, the Soundrak's warning and attack on a fresh world, backing away, Peaceful, its
calm, the scan, the NPC look), `SoaniriPaletteTests` (#3423: every colour in the blue/green band, readable on the moss),
`SoundelingServerTests` (by day to a dark free cell, night, no dark spot, hiding in the dark, somebody else's base),
`SounderVoiceTests` (client). The rig itself needs the Unity build.

## Foot planting

The gait alone stops the skate, but it does it in the *body's* frame: all feet sit on one flat plane
at one body-relative height. On a hillside half of them hang in the air and half sink into the hill.
`CreatureFeet` gives each foot a real world-space target on a real block, and `CreatureIk` solves the
leg backwards from it.

- A foot steps when its own gait phase says it is its turn **and** the body has actually walked past
  it. Standing still there is no slip, so a standing animal keeps its feet exactly where they are
  instead of marching on the spot.
- Ground is probed **once per new target**, never per frame — a handful of block lookups a second per
  creature. Scene coordinates index the world grid directly (they are the player's own world
  coordinates offset by whole wrap periods — the same assumption `MicroFaunaView` makes). Water is
  not ground: a walker wading a pond keeps its feet on the bed.
- Body height, pitch and roll come from the plane through the planted feet, and `CreatureView` stops
  applying its own velocity-derived slope pitch while that is active (`FootPitchActive`) so the body
  is not tilted twice.
- **Network jitter is the real hazard here.** Positions arrive as server snapshots (7.5 Hz near the player,
  2 Hz farther out) and are drawn by buffered Hermite interpolation ([ENTITY_MOTION.md](ENTITY_MOTION.md)), so a
  foot planted in world space could still drag or pop on a correction. Targets are re-planted once they slip past
  a threshold, a slip of more than three strides snaps rather than drags, and a teleport-sized root jump (spawn
  shove, eviction, a longitude wrap) resets every foot. The animator low-passes the root speed and velocity it
  reads (80 ms) before they drive the cadence, the gait choice and the foot targets (#2667).
- Near LOD only, and only for grounded walkers and crawlers that are neither airborne nor lying down.

## Lying down (#1674, #4419)

A sleeping walker or crawler lies down: the animator lowers the body by a share of the leg length (`0.6`, a giant
`0.4`), the legs tuck, the head lowers to a 34° pitch and turns aside, the tail curls. A perched bird settles a little
and a lurking ambusher (#2009) flattens itself. The root stays where the server stands the creature — the server places
a sleeper exactly on its ground, so every lowering is the rig's.

The drop is capped by the body's own clearance (`CreatureRestPose`, Client.Core): when the rig is described,
`CreatureBuilder.LowestRestingPart` measures the lowest corner of every mesh under the body rig in the root's space
(`y = 0` is where the feet stand) — with the parts on a head turned to the resting pitch, and without the limbs that fold
or curl as the body comes down (legs, arms, tail, trunk, tentacles; counting a tail that reaches the ground would leave
the body hovering over its tucked legs). `RigDescription.LieDownLimit` is that height less a margin of `4 %` of the body
unit (at least 2 cm). Before #4419 the drop was the plain leg share, and `CreatureView.UpdateSleep` lowered the whole
figure by another 12 % of its size — on long random legs the belly ended up a third of a block inside the ground. A
sleeper breathes with a slow 2 % stretch of the body; the margin covers its low point.

## Level of detail

There was none: every creature animated its full rig every frame at any distance, at up to the
world's live cap (~25–45, hard cap 64). `CreatureView` now assigns a tier per creature per frame:

| Tier | Distance | What runs |
| --- | --- | --- |
| `Near` | < 20 m | everything, including foot planting and IK |
| `Mid` | < 45 m | gait, wings, tail, body, face detail; no ground probes |
| `Far` | < 90 m | the same, every third frame with the banked time |
| `Frozen` | beyond | nothing — the body still moves, it just stops posing itself |

**Reduced effects** (the same setting that halves the micro-fauna) scales all three distances to
55 %. Each tier keeps a couple of metres of hysteresis, so an animal grazing on a boundary does not
flip between two levels of detail every frame. Coming back from a coarse tier re-syncs the speed
estimate and re-plants the feet, so a creature does not sprint or drag on its first frame back.

## Testing

`CreatureGait` and `CreatureIk` are pure and live in Shared (netstandard2.1), so they are unit-tested
by the server suite:

- `CreatureGaitTests` — the stance sweep is monotonic, its foot velocity is constant to within 5 %,
  the swept chord equals `StrideLength`, the pose is continuous across both phase boundaries,
  `Select` never returns a gait the body is not allowed.
- `CreatureIkTests` — the load-bearing test runs the solved angles back through forward kinematics
  and asserts the foot lands on the target, swept across the whole reachable volume. That checks the
  solver against the rig's actual frame convention rather than against remembered numbers.
- `CreatureNewKindsTests` — the generation-6 wave: a generation-5 roster is bit-for-bit the classic one,
  every ray / air fish / count holds its invariants and actually occurs, the motion rules for the new bodies.
- `CreatureFinsTests` — fins only on water and amphibian bodies (and, since #1779, a legless Air body), never on a medusa, deterministic per
  seed, and every generated species matches the derivation (which is what makes the snapshot lift safe).

The coat lives in Client.Core and is tested by the client suite (`CreatureHidesTests`,
`CreatureCoatTests`, `CoatMasksTests`, `CoatBakeTests`, `TiledCubeTests`, `FaunaThemesTests`,
`GlowEyesHornsTests`): the pick follows the world seed and the temperament, every pool member is
reachable, glow plays no part in the hide, no hide dominates real rosters, a missing tile is skipped, the
themes lean the right way on real rosters, every pattern shows up and fits its body, the pattern colour
(bold or derived) reads, every bundled hide normalises into the target band, the masks (code, tile, glow)
are deterministic, binary and seamless, the eyes and horns are reachable and deterministic, the
placements shift without moving a pinned v, the cube winds outward the way Unity culls.
`HorseLegLayoutTests` (client suite) checks the horse's legs: four legs are the reindeer's two pairs, the fifth leg stands
alone in the middle and is neither the front nor the rear row, the trot keeps its diagonal pairs and the bound its front
and hind pairs with five legs too, the walk gives the centre leg a beat of its own, and the sparks follow the graphics tiers.
`CreatureHideTilesTests` (server suite) checks that every hide the server can roll has a bundled tile,
`CreatureCoatTilesTests` the pattern and horn tiles' format, coverage and seams.

Assertions are on **ranges, orderings and invariants**, never trig-derived float goldens: Windows and
Linux libm disagree in the last bits.

The rig itself needs the Unity editor. `client/Assets` is **never compiled by PR CI**, so any change
here requires a local build (or at minimum a batch-mode script compile) before it is merged.
