# The humanoid figure — rig, walk and joints

Epic #3888 (issues #3882–#3887). Every humanoid figure in the game is one class, `PlayerAvatar`: the own avatar in
third person, the other players, villagers and station crew, bandits, and the big figures of the character editors. It is
built from boxes in code and animated procedurally — no animation clips, no skinned mesh, so the box look, the body paint
projection (#874) and the armour fit (#3752) stay exact. This page is the map of its rig and its walk; the emotes, body
states and the face are in [GAME_FEEL.md](GAME_FEEL.md) §5, the held item in [HELD_ITEMS.md](HELD_ITEMS.md), the animals'
rig in [CREATURE_RIG.md](CREATURE_RIG.md).

## 1. The hierarchy

```
root (feet on the ground, the caller's position, yaw and scale)
└─ Hips            origin pivot — turns about the hip joints (0, 0.92, 0), dips and sways
   ├─ Pelvis, waist battery …
   ├─ LegLeft / LegRight (hip pivots) → Upper, Knee → Lower, KneeJoint (machines), Ankle → Foot
   └─ UpperBody    origin pivot — turns about the waist (0, 1.06, 0): lean, counter-rotation, bow
      ├─ Abdomen, Chest, Neck, Head (face, hair, helmet), suit pack and panel, chest plates, ShoulderL/R (under a chest piece) …
      └─ ArmLeft / ArmRight (shoulder pivots) → Upper, ShoulderCap, Elbow → Lower, ElbowJoint, Hand
```

**Origin pivots.** `Hips`, `UpperBody` and the two `Ankle`s sit at their parent's origin and turn about a point by moving
as well as turning (`PoseAbout`: position = point − turn · point + shift). At rest they are the identity, so every part
keeps the root-frame (or knee-frame) position it was built at: the 60-odd parts and gear plates that are built "on the
root" need no new numbers, and the source-text guards (`AvatarArmourFitTests`) still read `AddCube("…", transform, …)`.

**Routing.** `AddCube` and `NewPivot` pass every parent through `RouteParent`: a part asked onto the root goes onto
`UpperBody` from the waist (`WaistY` 1.06) up and onto `Hips` below it; a part asked onto a knee whose centre is below
`FootPartBelowY` (−0.38, knee frame) goes onto that leg's ankle — a boot's sole and toe cap follow the foot, its cuff
stays on the shin. The spring boots' coil sits just above that line on the sole's top face, so `BuildSpringBoot` puts its
root onto the ankle by hand. A new part therefore lands on the right pivot by its height alone; a part that must not move with the
body (none today) would have to be parented by hand.

## 2. The walk (`Feel/HumanGait.cs`, `PlayerAvatar.Gait.cs`)

The curves are Unity-free in Client.Core (`HumanGait`, tested headless in `HumanGaitTests`); `PlayerAvatar` drives the rig
with them. The rig measures its own speed from the root's motion (players, remotes and NPCs alike) and keeps the stride
true to the ground it covers (#2667): the cycle rate follows the speed, the leg swing is the arc that reach asks for.

The gait phase `p` runs 0 → 1 per stride of one leg (`HumanGait.Phase` of the rig's walk phase): 0 its heel strike (the
leg furthest forward), 0.5 its toe-off (furthest back).

| Part | What it does | Before |
|---|---|---|
| Knee | a give of 6–14° after the heel strike, a fold of 40–58° (+32° running) in the swing, peaking at p ≈ 0.68; nothing while standing | bent hardest with the leg at its rearmost point, straight on the forward swing; a stroll peaked at ~18° |
| Elbow | 10° + the figure's rest bend, up to +26° on the arm's forward swing, +40–60° running | bent on the back swing |
| Arms | swing with the opposite leg, 3 % of a stride later, a touch further forward than back, hanging 2–6° away from the body | parallel, a pure mirror of the leg |
| Foot | held level through the stance, toes up 12° at the heel strike, the heel off up to 24° at push-off, hanging relaxed (22°) in the water, under the glider, in the air and in bed; the ankle stays within −35°…55° of the shin | fixed to the shin |
| Hips | dip at double support by what the spread legs ask (L (1 − cos swing), at most 0.07), plus a small bounce of the figure's own; sway 2–3 cm over the standing foot; roll ±3° (the swinging leg's hip drops); turn ±3–6° with the stride | rigid |
| Upper body | counters the hips' turn so the shoulders turn against them (±3–7°), counters 85 % of their roll, leans 0.5–10° into the pace; the bow emote bends here (34°). It twists and rolls about the waist's centre but leans and bows about the back of the waist (`WaistBack`, z −0.12), so a bow folds the belly into the pelvis instead of opening a notch at the back (`PoseUpper`). With a chest piece on — its waist plate spans the hips/upper-body seam — the twist is cut to 30 % and the bow to 72 % (`ArmouredWaist`), so plate and body boxes do not cut through each other | rigid; the bow was a deep nod |
| Head | keeps its gaze: takes back 60 % of the lean and 80 % of the shoulders' turn | — |
| Legs | roll against the hips' roll and sway and turn back against their yaw, so the feet stay under the body and step straight ahead | — |

**Standing** (`StandBody`): the weight rests on one leg for a while and moves over to the other (`HumanGait.IdleShift`, a
clamped slow sine): the hips over the standing foot, the free hip a little lower, the free knee eased 9° and its foot a
little forward; a breath in the upper body. Arms and head keep their old idle sway and look-around. Both knees rest a little bent
(`People/RestPose.cs`: thigh −9°, knee 18°, a machine half of it), so a leg shows its knee while it stands. The foot stays under the
hip and its sole rises one centimetre; the sole is four deep in the ground.

**Poses with their own body** — asleep, seated, climbing, crouched, gliding, swimming, airborne, the sit emote, defeated —
ease the body motion out over a fraction of a second (`_walkBody`, `_idleBody`), so they look exactly as before.

## 3. Each villager's own gait (`GaitStyle`)

`HumanGait.StyleFor(seed)` draws a cadence (× 0.9–1.1 — the stride follows), arm swing (× 0.75–1.25), a slight arm
asymmetry, a rest bend of the elbows, a bounce (× 0.7–1.35), a lean, how far the arms hang out, and the idle shift's
speed and phase. The seed is the look seed `Build(…, variantSeed)` already gets — the face seed — so a villager walks the
same way on every client and every visit. Seed 0 (players, previews, androids) walks `GaitStyle.Neutral`.

## 4. Joints (#3885, #4775)

All boxes are in `AvatarArmourFit`, in the frame of the pivot they hang on. The pivots, the hands, the feet and every height are the
old ones; only the ends at the joints grew.

- **Elbow and knee.** The two boxes of a limb run past the joint into each other: the upper arm 5 cm, the forearm 6.5 cm, the thigh
  5 cm, the shin 8 cm. Bent up to about 90° the outside of the joint stays closed and shows a corner. The thigh is wider than the shin
  (0.22 to 0.20), so its end is an edge over the shin; that edge is the knee.
- **Elbow band** (`ElbowJoint` 0.17 × 0.09 × 0.17): turns with the forearm and lies over the outer corner. On clothes it is dark grey
  (`BandTone`), on a machine servo metal (`ServoTone`). On a figure with a body painting it carries the painting, as the old block did,
  or the sleeve's colour × 0.78 (`JointTone`). Bent beyond about 85° the corner of the sleeve looks out of the band by a finger's width.
- **Knee block** (`KneeJoint` 0.23 × 0.13 × 0.21): only on a machine.
- **Shoulder.** Without a chest piece a cap (`ShoulderCap`) hangs on the arm and turns with it, up to 90°: an arm that goes on up
  leaves it level (`PlaceShoulderCaps`). Its outer side is a centimetre inside the sleeve, where the block's was, so the upper end of a
  painted arm shows beside the shoulder as it always did. With a chest piece the old block on
  the body is drawn, because every chest and shoulder plate is fitted to it. The cap shows the painting of the block
  (`AvatarPaintMap.Of`), so a painted shoulder keeps its picture.
- **Neck** (`Neck`): a box from the chest into the head, in the skin or in the suit's colour.

`ApplyJointsVisible` picks the parts. `FigureJointsTests` calculates the corner of a bent limb for every pose, the seat of a chair and
of an open cockpit (thigh −85°, knee 80°) among them. `AvatarArmourFitTests` holds the parts clear of every plate, pad and limb face
(no flicker) and inside the plates and pads that cover them.

### The head and its limits (#4776)

The head turns about the neck (`People/HeadLimits.cs`: 1.66 up, 3 cm back), not about its own middle, so it nods and tilts instead of
rolling on the collar. `AvatarHead.Pose` adds the look, the gestures and the idle sway and then clamps the **sum** once: down 40°, up
45°, tilt 10°, sideways 60° bare, 45° in a helmet, 30° in a collar, a hood or over a chest plate. Looking far down or up leaves less
room sideways, so a chin does not go through a shoulder. Swimming may look up 55°; a defeated figure hangs its head by 42°. The upper
body turns by up to 20°, in a chest piece 8°. `HeadLimitsTests` has the numbers. The control panel on a suit's chest is drawn back into
the chest between 12° and 20° down (`HeadLimits.PanelIn`): a helmet's chin bar goes over that place, and the panel would stand in the
opening before the mouth. The hand that shades the eyes (`LookUp`) is fitted to
this neck.

### Edges (#4777)

`BevelBuild` cuts a flat bevel of 45° along every edge: 6 % of a part's thinnest side (`GameLook.AvatarRound`), on a painted part at
most one dot of the painting. The strips read the painting at the sharp box, so no dot moves. Potato and the far stage draw the plain
boxes. Animals and tools keep their round edges.

### Clothes (#4777)

`People/FigureClothes.cs` decides who wears sewn clothes: every figure **without** a painting on its body that is not a machine, a
visitor from another world or a DISTRU worker (a closed suit). Such a figure gets the cloth, the grey elbow bands and boots at 78 % of the trousers' colour.
A figure with a painting keeps every colour and every dot. The cloth is two grey tiles of 64 × 64,
`Resources/textures/avatar_cloth_body.bytes` and `avatar_cloth_arm.bytes`: a few long seams and a soft hem, multiplied with the chosen
colour. `tools/ai-assets/draw_avatar_cloth.py` draws them (`--check` compares). The helmet, the collar and a suited neck are a material
of their own and keep the suit's weave (`_shell`); under the hood of a closed suit they take that suit's tone, so no strip of the own
colour shows between hood and jacket (`TintShell`). A texture pack that brings its own `avatar_suit` is shown everywhere, without the
seams. The switch between the two looks is in `AvatarColours`.

## 5. Machines (#3886)

`SetMachine(true)` — `NpcView` calls it for every `IsRobot` NPC (androids and the G.D.S. guardians) — sets the figure's
liveliness to `HumanGait.MachineLiveliness` (0.5): the hips' sway, roll, turn and dip-bounce, the counter-rotation, the
lean and the idle shift at half, the knee fold at 87.5 %, the arm swing at 85 %, the foot roll at 80 %, and servo-coloured
joints. Their look seed is 0, so they all walk the even stock gait — stiffer than a villager, no longer rigid.

## 6. The villagers' pace (#3887, server)

All settlement NPCs share one stroll (`GameServer.NpcProfile`, cruise 0.7 blocks/s, burst 0.9). `NpcPaceFactor(id, name,
child, machine)` gives each its own factor — 0.85–1.2 from the same id and name its face is drawn from, a child × 1.15,
machines the even 1.0 — and `PaceProfile` applies it before every step, **never above the shared burst of 0.9**: the
stroll (cruise) becomes 0.6–0.84 (a child up to 0.9), a route (`MoveMode.Seek`, which walks at the burst) 0.77–0.9. The
cap is deliberate: the route stepping and its world sweep are tuned to 0.9, and a guard at 1.07 blocks/s wedged itself
at the foot of a one-wide staircase until the fallback had to set it down (`BaseResidentsUpstairsTests`). The client gets
no new field: the figure's walk follows the speed it measures. See [NPC_ROUTINES.md](NPC_ROUTINES.md) §8.

## 7. Colours, paintings and the head's own classes (#4773, #4774, #4778, #4779)

- **The colours are the chosen ones** (`AvatarColours`). Skin, hair, face, clothes, boots and the suit go to the shader as they
  are; Unity converts a material's colour itself. `PlayerAvatar.BodyLit` makes such a material. Until #4773 the figures converted
  them once more, so jeans were black and brown skin was red. **A figure with a painting on its body keeps the old, darker tones**
  on its plain parts, because its skin was painted beside them.
  The first-person hand always showed the chosen colour: `HeldItem.HandMaterial` stores it in linear and `Viewmodel.ShowSuitColour`
  puts it right when the hand is shown. Correct it in one place only, or the hand turns pastel.
  `AvatarPaintMap.IsPainted` decides: one painting of torso, arms, legs or helmet is enough, a drawn face does not count.
  Gear, tools and the lamps of a uniform take `OwnLit` and look as before, and so does the DISTRU worker, who is nothing but a
  closed suit a player can wear.
- **Where a painting lies** is `Client.Core/AvatarPaintMap.cs`, a table of numbers fixed for good: the boxes the skins were painted
  on. It is not taken from the cubes. A cube that gets another size or place is registered with the place it has now
  (`RegisterPaint(go, center)`) and shows what lies there in the old box, so no dot moves. `AvatarPaintMapTests` holds a literal
  copy and compares every dot of every template and pioneer skin.
- **The head** (`AvatarHead`): the look (`SetLookYaw`, `SetLookPitch`), the tilt (`SetHeadTilt`), the upper body's turn
  (`SetUpperBodyTurn`, the look keeps its direction) and the gestures nod, shake and look up. The gestures come **on top of** the
  look (`Feel/HeadGestures.cs`), so a villager shakes its head at the one it looks at. They play standing, on a chair and in a
  train, and stop asleep, on a ladder and when defeated.
- **The face** (`AvatarFace`, `PlayerAvatar.Face`) owns the cubes of the stock face and is the only one that shows or hides them. The
  brow is two halves that read as one bar at rest on a player; villagers have two separate brows. The moods, lids and the talking
  mouth are in [GAME_FEEL.md](GAME_FEEL.md) §5.
- **Awake in bed** (`SetAwakeInBed`): somebody ill lies down with the eyes half open and turns the head a little on the pillow to a
  visitor (`HeadGestures.OnPillow`); there is no "z z z" over them.

## 8. Cost

Per figure: two joint cubes and four origin pivots more, four materials. A bald villager is 28 parts: 2688 vertices and 1232
triangles near by, 672 and 336 far away and on Potato (`AvatarJointsEditModeTests`); a bevelled box has 96 vertices and 44 triangles
(a round-edged one had 216 and 300), a plain one 24 and 12; per frame a dozen trigonometric calls and eight
transform writes. The curves are evaluated for every figure every frame as before (there is no humanoid LOD).

## Tests

- `tests/BlocksBeyondTheStars.Client.Tests/HumanGaitTests.cs` — the curves: knee timing and depth, elbow, foot roll, body
  dip, sway and turn, the phase against the rig's swing, the styles, the idle shift, machines' liveliness.
- `tests/BlocksBeyondTheStars.Client.Tests/AvatarArmourFitTests.cs` — the joint blocks against limbs, plates and pads.
- `tests/BlocksBeyondTheStars.Client.Tests/FigureJointsTests.cs`, `HeadLimitsTests.cs`, `FigureClothesTests.cs` — section 4.
- `tests/BlocksBeyondTheStars.Tests/SettlementNpcTests.cs` `EveryVillager_WalksAtItsOwnPace_MachinesAtTheSharedOne`.
- `tests/BlocksBeyondTheStars.Client.Tests/AvatarPaintMapTests.cs`, `HeadGesturesTests.cs`, `Feel/FaceExpressionsTests.cs`, `Feel/FaceMotionTests.cs` — section 7.
- Unity EditMode: `AvatarFaceEditModeTests` (section 7 on the real rig), `AvatarBodyMotionEditModeTests` (the parts on their pivots, the walking body and level stance foot, a
  still seated body, a stiffer machine), `AvatarKneeBendEditModeTests` (no knee ever folds forward) and `AvatarJointsEditModeTests` (which
  joints are drawn, the head about the neck, the knee at rest and on a seat, what a villager costs).
