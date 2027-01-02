# Game feel — the feel pass

Status: **implemented** (2026-11-17, epic #3738, parts #3739–#3748). The sounds went through listening checks; a play
session is open for everything else — every number here is a first value.

The feel pass adds no content and no mechanics. It changes how the game *answers*: how the body starts and
stops, how the ship turns, what a hit sounds like, how a window leaves, whether a figure looks alive. Every
rule that has no Unity in it lives in `src/BlocksBeyondTheStars.Client.Core/Feel/` (and `Audio/`, `Music/`)
with headless tests in `tests/BlocksBeyondTheStars.Client.Tests/Feel/`; the Unity side is thin and sits in
`*.Feel.cs` partial files next to the class it extends.

Two rules hold everywhere:

- **Comfort switches win.** Every new motion reads the existing switches — "Camera motion", "Screen shake",
  "Reduced effects" (`FxKit.CameraMotion`, `UiKit.ReducedMotion`). With them off the picture is as steady as before.
- **The browser pays nothing extra.** No new file under `Assets/Resources` that is not small, no filter
  component (Unity Web ignores them), no new shader.

## 1. Moving on foot

| Rule | Where | What it does |
|---|---|---|
| Walk curve | `Feel/WalkInertia.cs`, `PlayerController.Feel.cs` (`ReadWalkInput`) | The walk reads the RAW axes (`InputMap.MoveXRaw/MoveYRaw`) and eases them itself: 0.08 s to full input and 0.10 s to a stop on the ground, 0.16 s / 0.30 s in the air and in water. It replaces the input manager's generic smoothing (a third of a second both ways), so the body stops on the block the player meant. Speeds are unchanged. |
| Coyote time | `Feel/JumpAssist.cs`, `TryCoyoteJump` | For 0.12 s after the feet walked off an edge a press of Jump still jumps. Never after a jump. |
| Jump buffer | `Feel/JumpAssist.cs` | A TAP of Jump up to 0.12 s before the landing jumps on the landing. A held key always did. |
| Step smoothing | `Feel/StepSmoothing.cs`, `AbsorbStep` | The auto-step lifts the body within one frame; the eye stays behind by the step's height and catches up (rate 14/s). Only a real step counts (a rise of more than 0.1 m at more than 6 m/s), so a lift or a train is followed rigidly. |
| Third-person follow | `ThirdPersonLag` | The whole camera boom follows the body's HEIGHT softly (rate 12/s, at most 0.6 m off). Horizontal stays rigid — the boom's wall check starts from the body. |
| Third-person view | `Client.Core/ThirdPersonRig.cs`, `PlayerController.View.cs` (`UpdateCameraFeel`, `ResolveCameraBoom`) | #4027, a setting (`ClientSettings.ThirdPersonView`). **High** (default): the camera orbits the first-person eye (pivot 1.6 m over the feet) on an arm of (0, 1.2, −3.5) turned by the look pitch clamped to −25…+75°; the camera keeps the full pitch, so the top of the head sits about a third up the screen at FOV 80 at every pitch. **Behind**: the old fixed (0, 1.9, −3.5). **Shoulder**: (0.6, 2.2, −3.0). Every view casts the spring arm (#1460) from the pivot — in at once, out at 6 m/s, never under 0.35 m — and hides the own figure below a 0.8 m arm (`ShowOwnFigureByBoom`). The aim rays (`AimRayLength`) run the reach plus the arm and take only a cell within the reach of the body (`AimCellInReach`, the nearest point of the cell to the upright body segment), so the reach in front of the figure is the first person's; the server's reach rule is unchanged. Vehicles, the ship's chase view and the cutscene rigs keep their own cameras. |
| Flight from the water | `Client.Core/WaterTakeoff.cs`, `UpdateFlight` | #4028: the double-tap of Jump counts at the water's open surface too (never under it — the swim's Jump rises there). A flight started in the water takes off: for 0.4 s the water does not end it and the body rises at least 4 m/s (1.6 m, the feet clear the 1.3 m float depth). Flying into water afterwards still ends the flight (#836). |
| Held item | `Viewmodel.Feel.cs` | The item trails the view a little while looking around and dips on a landing. |
| Hit confirmation | `HitPause.cs`, `HudUi.ShowHitMarker` | A confirmed hit ticks (`hit_confirm`, `hit_confirm_defeat`) and holds the swing of the player's own hand for 0.05 s (0.08 s on a defeat). Deliberately NOT `Time.timeScale`: the world, the other players and the server's clock run on. |

`JumpAssist`, `WalkInertia` and `StepSmoothing` are reset by `PlayerController.SnapTo` (a teleport, a respawn).
The jump impulse now starts in one place, `BeginJump`.

### 1.1 Jump height, landings and the grav boots (#4918)

`Shared/World/GravBootRules.cs` has the heights, `Client.Core/Feel/GravBootState.cs` knows what the body is doing (fall, own jump,
bounce; where it started, how high it got), `PlayerGravBoots.cs` is the client side: the worn gear, sounds, dust, ring. The state
runs for everybody, because the first rule is everybody's. The numbers of the boots are in `data/items.json` (`gravBoots`).

- **A landing at most 1 block below the take-off of an own jump or a bounce is flat and never reported as a fall**, at any speed and
  in any gear. Spring boots landed a little too fast for an asteroid's weak pull and cost health with every jump. A fall without a
  jump, an edge, a giant's push, a jetpack or a wing count as before. In a wreck's 0.2 g (#4903) it changes nothing: even a
  12-block jump lands under the 14 blocks/s that are safe there.
- **Full jump** = the larger of 1.6 × the plain jump and the plain jump + 2 / g (at most 8 blocks). The plain jump has the bio lab's
  preparation in it. Everything together is capped at **12 blocks** (`HighestJump`), for every gear. Letting go of Jump cuts the
  rise to the plain jump's (`Cut`, after 1/8 s at the earliest).
- **Bounce**: from 4 blocks of depth, or after a bounce; 40 % of the way fallen, at most 9 / g and at most 10 blocks; below 1 block the
  boots stand. The way fallen is checked against the landing speed, so a braked fall bounces only as its speed says. Only in the
  landing frame, only where `MayBounceHere` (no water, train, giant or stand-in floor). Jump held: the larger of jump and bounce.
  Crouch/down held, or the setting off: none. An open wing, a jetpack, a flight of the rocket hang glider (#4919), the re-entry brake (`Air(carried: true, …)`) and everything
  that holds the body (`Step(held: true)`) end a chain.
- **Fall protection**: several pieces together stop at 75 % as before; one piece that alone gives more (the boots' 95 %) sets the
  limit itself (`SuitEquipment.FallProtection`).
- **Per preset**: the ring from Low up, the dust everywhere (`FxKit.Density` thins it). A soft landing shakes a quarter as much
  and does not buzz the pad.
- **Behind a menu** the way down goes on and nothing bounces. A ladder and creative flight hold the body there (`ApplyGravityOnly`).

Tests: `GravBootRulesTests`, `GravBootsServerTests`, client `GravBootStateTests` (a simulated body at 6–144 fps, and the plain way
compared bit for bit with the one before) and `GravBootWiringTests`.

## 2. The ship at the helm

`Feel/FlightFeel.cs` + `SpaceView.Feel.cs`. "Arcade", not Newton:

- **Velocity** follows the input: toward the wanted velocity at `1 / SpoolSeconds` (0.4 s to top speed), toward a
  stop at `1 / CoastSeconds` (0.8 s). The keep-out spheres, the station hulls and the rocks resolve the position
  exactly as before; `SettleFlightVelocity` then takes what they blocked out of the velocity, so the ship slides
  along a wall instead of pressing into it. A push out of a body only ever takes speed away
  (`FlightFeel.SettledSpeedScale` holds the settled speed to the speed flown, #3919 — a climb that ended inside a
  planet's shell used to turn the one-frame push into hundreds of units a second).
- **Bank**: the hull leans into a turn (up to 25°, plus up to 8° while strafing). It is shown only — the heading the
  ship flies on is the unrolled one, and `CameraHeading()` reads the heading back without the lean.
- **Camera**: the chase camera follows its rigid place softly (rate 9/s, at most 4 units off); the cockpit view
  takes 30 % of the lean (in an open cockpit the drawn hull then leans with the view, [LOOK.md](LOOK.md) §27). Both are rigid with "Camera motion" off.
- A frame without the helm (a menu, a transition) starts from rest; the autopilot parks the ship on arrival
  (`StopFlightDrift`).

## 3. Sound

| Part | Where |
|---|---|
| Takes | `Audio/ClipTakes.cs`, `ClientAudio.Takes.cs`. A rotating family plays `name`, `name_2`, `name_3` … in turn, never the same twice in a row. Opt-in (`ClipTakes.Families`), because many other clips carry a number that means something (a creature's call, a footstep take). A new take is only a file. |
| Placing by material | `Audio/BlockSoundRules.cs`. Stone, metal, crystal, earth, wood, glass — from the block key, via the footsteps' own heuristic. `place_block` stays the fallback. |
| Interface set | `UiSound.cs`. Bundled recordings (`Resources/audio/ui_*.mp3`) first, the code-made stand-ins as fallback. `UiPanel` plays open and close. |
| Musical accents | `ClientAudio.Stings.cs`. `sting_new_planet`, `sting_site_found`, `sting_blueprint`, `sting_achievement`, `sting_home`: never two at once, 8 s of rest between any two; otherwise the event's plain cue plays. `sting_new_planet` plays **once per session** — on the first landing on a second body (`Client.Core/SessionArrivals`, #3795); the sunrise track still opens the first visit of every body. |
| Ducking | `MusicDuck.cs`, `ClientMusic.Feel.cs`. The music steps back to 55 % while someone speaks (VEGA, a cutscene's speaker, an NPC conversation) and to 40 % under an accent. |
| Tension music | `Music/TensionMusic.cs`, context `MusicLibrary.Tension`. A hostile close by on foot for 2 s starts the pool; it plays at least 20 s and ends 8 s after the last hostile left. |
| Sliders | `ClientSettings.AmbienceVolume`, `UiVolume` — both sit under the effects volume. |

New clips go through `tools/audio/level_clips.py --import <dir> --only <ids>`. The class `ui` (−18 LUFS, trimmed)
holds the interface set and the hit tick; `sting_*` joined the `sting` class. The prompts of the feel pass's
clips are in `tools/audio/aaa_feel_batch.py`. No AudioMixer by design: the browser ignores audio filters, so
reverb and muffling are baked into the clips (`SampleKit`), and a mixer would be a second path that drifts.

## 4. Interface

| Part | Where |
|---|---|
| Tooltip | `UiTooltip.cs`. One shared view; `UiTooltip.Attach(go, title, body)`. Mouse rest 0.35 s, the pad's focus, a finger's long press 0.5 s. Never takes a click. |
| Drag and drop | `UiDragSlot.cs`. Mouse only; the drop calls the same move the click-to-pick sends. A finger's drag is handed on to the scroll view. |
| Button click | `UiClickFx.cs`. Every `UiKit.AddButton` button (and so every tier / fit button) gives a little while the pointer holds it (`UiPressFx`: 0.97 about its centre) and its outline lights up and fades when the click fires (`UiClickFx.Flash`, 0.22 s). The flash is drawn on a canvas of its own (`UiClickFx`, order 890) at the button's screen rect, because many clicks rebuild or close their window at once and a flash on the button would die with it. The pad's and a finger's click flash too. Off under "Reduced effects" and outside play mode. Not covered: text links, switches, the wheels' wedges and the ~20 hand-built buttons (editors, cutscenes). The main menu's golden (`MainMenuHierarchy.golden.txt`) lists `UiPressFx` on each button. |
| Closing | `UiClosing.cs`. `UiPanel.HideCanvas` / `DestroyCanvas` fade the picture out over 0.12 s; the panel itself is closed at once. Instant under "Reduced effects" and outside play mode. |
| Wheel | `UiWheel.cs`. A radial menu of any number of wedges; one sprite per count. Used by the emote wheel. The hotbar's four-wedge ring (`HotbarActionUi`) keeps its own code. |
| Gear comparison | `Feel/GearCompare.cs`, `CraftingTechShipUI.Feel.cs`. The numbers of a wearable piece next to the piece worn in its slot, with ▲ / ▼. |
| Pinned recipe | `HudPinnedRecipe.cs` (the card), `Client.Core/PinTargets.cs` (what stands on it). A context card in the right column: have / need per ingredient. The pin is `ClientSettings.PinnedRecipe`. Without a pin, a guided player sees the missing parts of the current step there ([GUIDED_PATH.md](GUIDED_PATH.md)). |
| HUD off | `InputAction.ToggleHud` (F10), `GameBootstrap.Feel.cs`. Rides on `GameBootstrap.HudHidden`; a note names the key. Displays with a canvas of their own and marks in the world ask it too; VEGA, the chat lane and the sleepers' sign ask `PlayerHudOff`, so a scene that hides only the HUD keeps them (#4719, `HudOffWiringTests` lists them). |
| Settings | `UiSettings.Feel.cs`, `ClientSettings.Feel.cs`. Resolution, monitor, pause on focus loss, 3D resolution (render scale + FSR 1), story text size and backdrop, colour vision (`UiPalette`), run / crouch as a toggle, pad glyphs by the pad's name (`PadGlyphTable.Detect`). |

## 5. Figures

`PlayerAvatar.Feel.cs`, `Feel/EmoteCurves.cs`. The blocky rig stays; it gets more to say:

- **Emotes** (`PlayerAvatar.PlayEmote`): wave, nod, cheer, point, shake the head, dance, clap, sit, bow. Timed
  emotes ride an envelope (in from rest, hold, back to rest). "Sit" lasts until the figure moves.
- **Body states**: a flinch when hurt, sinking down when defeated (until the figure is somewhere else, or 12 s), a
  swimming stroke in water, a give in the knees on landing.
- **Swimming** (#3924, `PlayerAvatar.SwimLevel.cs`, rules in `Client.Core/SwimRules.cs`): the body tilts about its chest
  with the swim — `SwimRules.BodyTilt` from the speed along the facing and the vertical speed, both measured from the
  figure's own motion (so remote players need no extra network field): ~4–10° treading water (arms sculling, slow
  pedalling kicks), a breast stroke while slow, ~62° in the plain swim's crawl, ~78° in the sprint, ~100° head first in a
  dive (from a 1.6 m/s sink on — the idle drift of 1.5 m/s stays upright), a small lean back swimming backwards. The tilt
  eases at the old level pose's 252°/s; the collision capsule stays upright. The same on every graphics tier and in the
  browser: a pose is a few joint angles, no extra draw calls. At the surface the controller floats the feet 1.3 m under
  the water (`SwimRules.FloatDepth`, #3923) — head and breath point clear, chest in.
- **Eased legs**: the leg joints follow their pose (rate 22/s) instead of snapping from walk to tuck to stand.
- **A walk with a body** (#3882–#3886, [AVATAR_RIG.md](AVATAR_RIG.md)): the knee folds in the swing, the elbow on the
  arm's forward swing, the hips dip, sway and turn with the stride and the shoulders against them, the feet stay flat
  and roll off on their ankles, a standing figure rests its weight on one leg; visible knee and elbow joints; every
  villager its own gait, machines stiffer.
- **Face** (#4778, `AvatarFace` = `PlayerAvatar.Face`): two brows, eyes with an upper and a lower lid, pupils, and a mouth that
  smiles, sinks or opens. Three Unity-free classes hold the rules and `AvatarFace` only places the cubes: `Feel/FaceShape` (one
  person's face at rest, from the look seed), `Feel/FaceExpressions` (where every cube lies in a mood), `Feel/FaceMotion` (when).
  - **Twelve moods** (`SetMood(mood, strength, brows)`): neutral, smile, joy, surprised, curious, thinking, worried, sad, annoyed,
    tired, focused, asleep. A mood comes in 0.18 s and goes in 0.45 s, and may be told every frame. `brows` takes the brows of another
    mood: a greeting is a smile with the brows of a surprise, somebody ill is tired with worried brows. The numbers are one table in
    `FaceExpressions`; the test `NoTwoMoods_LookAlike_OnAnySkin_BehindAnyBeard` keeps any two of them apart at 3 m and at 8 m.
  - **On top of the mood**: `Talk` (five mouth shapes, about eight a second), `Glance` (the pupils), the blink (3 to 6.5 s, different
    for every figure), sleep, and `Gasp` for a startle. The face does not turn the head.
  - **Lids cut**: the eye's white ends at the lid's edge and the pupil is cut with it, so nothing is squashed. Between the lids of
    close-set eyes there is always a gap, or two shut eyes read as one line. Teeth are one plain bar.
  - **Limits**: a brow never lies in a resting eye and stays below a suit's visor, the mouth opens at most 0.13 (a head is 1) and only
    downwards, and it stays between the tips of a moustache and above an android's grille.
  - **Who shows what**: a drawn pixel face, a closed helmet or a hood hides all of it, a robber's mask only the mouth. A cube that the
    mood hides stays hidden whatever is switched on around the face.
  - **At rest** a player's face is the one from before: two brow halves that read as one bar. Villagers have two separate brows, with
    glasses above the frame, with a cyborg's robot eye above its ring. The robot eye itself never blinks or shuts.
  - **Tones** (`Feel/FaceTones`): lips and brows of villagers become lighter or darker only where they would be lost on their skin
    (a contrast under 1.6), and on the darkest skin the inside of an open mouth is a warm red instead of nearly black. A player's tones are never changed. In a full beard a smile shows the teeth, because a shut one would be lost.
  - **Size on the screen decides** (`HeadPixels`, four times a second): the full face from 24 pixels of head height, only shut eyes and
    an open mouth from 16, rest below that.
  - Pictures of all of it: `preview.ps1 -What faces`.
- **The head's gestures** (#4779, `AvatarHead`, curves in `Feel/HeadGestures.cs`): nod, shake and look up lie on top of the look at
  somebody and also play on a chair; see [AVATAR_RIG.md](AVATAR_RIG.md) §7.
- **Contact shadow** (`BlobShadow.cs`): a soft quad under players, NPCs, bandits and walking animals where the sun's
  shadow map does not reach — the Potato preset, under a roof, underground, aboard, at night. It hides with the
  figure (the own body in first person, a cloaked player). **Flying animals** (#4062) get a drop
  shadow straight under them instead: it looks 18 m down, thins with height and shows by day too (fainter — a low sun
  throws the real shadow far aside), so an air fish ten blocks over a slope reads as flying, not as climbing it. A bird
  sitting on the ground by day gets none, like a walker. The numbers live in `ContactShadowFade` (Client.Core).

### The emote wheel and the wire

`EmoteWheelUi.cs`. The keyboard HOLDS the key (default P): the wheel shows, the pointer picks a wedge, letting go
plays it. A TAP of the key (let go within 0.3 s with no wedge under the pointer) leaves the wheel open for a click, with
a close button in the middle — so the key need not sit under the left hand. The pad and the tablet open it from the
action list (`ContextActionsUi`). The default is P and not Y: keys are read by POSITION (the Input Manager's "Use
Physical Keys"), and Y and Z swap places on a German keyboard — the wheel sat on the key labelled Z there.

Two messages, appended (ids 349 and 350, no protocol bump — an older peer drops the unknown tag):

- `PlayerEmoteIntent { Emote }` — client → server. The server (`GameServerEmotes.cs`) takes only a player's own
  emotes (`PlayerEmotes.IsPlayable`) and at most one per 0.8 s.
- `PlayerEmote { PlayerId, Emote }` — server → the players within 48 blocks on the same side of a ship's hull.
  The server adds the two states only it knows: `Hurt` (paced to one per 0.6 s) and `Down`, both from the one gate
  every hit passes (`DamagePlayer`).

Each emote may have a small sound (`EmoteSounds`, clips `emote_<name>`; class `foley`): the own one plays flat at the
listener, another player's where the figure stands. A missing clip is no error — the emote is then silent. Cheer and
bow have two takes each that rotate.

A villager who sees a wave waves back with a hello of its own (`WaveBack`, the passing greeting's rules: awake, not
busy, in sight, not hostile; at most every 12 s).

**Startled, never afraid (#3769).** A weapon fired or swung next to NPCs makes the nearest ones call out with both
hands up, raised brows and an open mouth (`GameServerNpcStartle.cs`, `PlayerAvatar.Startle`, the curve
`AvatarGestures.HandsUp`, the face `FaceMotion.Startled`). The lines are indignant or funny; there is no cry for help and nobody flees — the game has
no fear-driven mechanics. Speech bubbles sit on a framed plate (`NpcBubbleFrame`, `ScreenLabelLayer`), and so does the
status toast (`HudUi.ToastPlate.cs`), which used to run through the name tags under it.

## 6. Adding to it

- **An emote**: the next id in `PlayerEmotes` (and raise `LastPlayable` to it), a length in `EmoteCurves.Seconds`, a
  pose in `PlayerAvatar.Feel.cs`, a wedge in `EmoteWheelUi.Emotes`, a text `ui.emote.<name>` in all 14 languages, and —
  optional — a clip `emote_<name>.mp3`.
- **A take**: drop `name_4.mp3` next to the others and run `level_clips.py --import … --only name_4`. A new rotating
  family needs its name in `ClipTakes.Families` (the test `EveryRotatingFamily_ShipsAtLeastTwoTakes` guards it).
- **A tooltip**: `UiTooltip.Attach(element, () => title, () => body)`.

## 7. Not done

- Soft edge at the view distance, more view distance on Medium, cheaper tiers of the "Details (High)" switches:
  they need measurements on the reference machine first.
- Pad glyphs as pictures (they are still text), numbers that count up, an autosave indicator. Tooltips are on the
  inventory's slots only.
- Acting in cutscenes and TextMeshPro in the menus: each its own design.
- The enemy's own freeze on a hit: only the player's hand holds.
