# Marketing screenshots

Automatically generated in-game screenshots for the README, the store pages and other marketing
material, captured straight from the real game at **1920×1080**. Two sets:

```
docs/screenshots/
├── de/      ← "how it plays": the HUD set, German HUD (PNG)
├── en/      ← "how it plays": the HUD set, English HUD (PNG)
└── world/   ← "what the worlds look like": HUD-free stills — planet types, creatures, life (JPEG, one set)
```

The world stills carry no text, so there is one set for every language. They come from
`scripts/capture-stills.ps1` (see [World stills](#world-stills--capture-stillsps1) below); the HUD set
from `scripts/capture-screenshots.ps1`. The per-planet HUD shots `de|en/surface_<key>.png` stay in place
as reference images for other material that links them; the README does not show them.

## The HUD set

Gallery shows the English set (`en/`); a matching German set lives in `de/`.

<table>
  <tr>
    <td width="50%"><img src="en/start_screen.png" width="100%" alt="Main menu"><br><sub><b>start_screen.png</b> — Main menu with the Continue card</sub></td>
    <td width="50%"><img src="en/cockpit_hud.png" width="100%" alt="Cockpit HUD"><br><sub><b>cockpit_hud.png</b> — The ship cockpit with the in-game HUD</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="en/cockpit_menu.png" width="100%" alt="Cockpit menu"><br><sub><b>cockpit_menu.png</b> — The ship console (Tab), eight tabs since v2026.11.19</sub></td>
    <td width="50%"><img src="en/space_flight.png" width="100%" alt="Space flight"><br><sub><b>space_flight.png</b> — Space flight: ship + flight HUD, asteroids and a planet behind</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="en/planet_surface.png" width="100%" alt="Planet surface"><br><sub><b>planet_surface.png</b> — Player view on a planet surface, looking out over the terrain</sub></td>
    <td width="50%"></td>
  </tr>
</table>

`planet_surface.png` stands at the best view near the landed ship (the `vista` pose, see below) in
morning light, with the block selection frame and the first-person hand hidden (#2765).

## The current set (2026-12-27, v2026.12.28)

All 79 pictures in this folder were re-shot on v2026.12.28, at the High preset, and reviewed one by one. 22 of them were
taken again the same day, on the build with the reworked falls, water and crowns (#4715, #4718, #4724), from the same seeds:
`en|de/planet_surface.png`, `en|de/surface_fungal.png`, `en|de/surface_jungle.png`, `en|de/surface_skylands.png`,
`en/on_foot.png`, `world/creature_fungal.jpg`, `world/creature_meadow.jpg`, `world/life_reef.jpg`, `world/life_village.jpg`,
`world/life_village_night.jpg` and the `world/world_*.jpg` of the flower fields, fungal, highland, icecap, jungle, savanna,
skylands and toxica maxima worlds.

- **Builds.** The main menu, the cockpit, the console, space flight and the editors come from the installed release
  (`-captureShots`, `-captureEditors`). The world stills, the per-planet HUD shots, the on-foot, VEGA and boss pictures and
  the menus come from a local build of the same commit with the tools described below, which were merged later.
- **Seeds.** Terrain generation 63 gives other worlds than the round before, so the views were searched again on several seeds and
  chosen by eye. The two manifests `scripts/shot-manifests/marketing.json` (`world/`) and `hud.json` (`en/`, `de/`) hold what this
  round was made with: planet, place, camera, seed and the chosen view. After a change of the terrain generation the seeds
  have to be searched again.
- **Guardian giants.** Only about one in four can wake up (`GuardianGiantSites.CanWake`), so the boss picture and the
  waking giant need a seed whose giant can.

The two sections below describe earlier rounds. Their pictures have been replaced; how they were made still applies.

## The new look (2026-11-23)

Every picture in this folder was re-shot for the reworked look (#3949, always on since v2026.11.27): the HUD set,
the per-planet surface shots, the menus and editors (EN; the German set has the HUD set and the surface shots) and
all world stills. Two world stills are new: `world/creature_savanna.jpg` and `world/life_village.jpg`.

- **Builds.** Most pictures came from a v2026.11.27 build. Nine were re-taken after review on v2026.11.28 and so also
  showed its terrain drawn as micro-cube forms (#3964) and the floating-island fix in the far view (#3963):
  `en/surface_jungle.png`, `en|de/surface_lava.png`, `en/surface_skylands.png`, `en/vega_guardian_giant.png`,
  `en/vega_labyrinth.png`, `world/world_skylands.jpg`, `world/life_village.jpg`, `world/life_village_night.jpg`.
- **Seeds.** Terrain generation 48 gives every world a new colour palette, so the earlier picks no longer applied.
  Each still was shot on several seeds; a variant whose run log showed a failed pose, a `/tp` that found no site or
  no subject to frame was dropped, and the rest were ordered by the rough picture score — the final choice was
  made by eye. The places in **Things to discover** (giant wrecks, guardian giants, Soaniri, the school club's
  buildings, the Labyrinth Builders' maze) were found with a headless seed search over the server's stamp log and
  reached with the in-game `/tp` (`giantwreck1`, `giant1`, `landmark1`, `civ1`, …).
- **Local tooling.** Besides the menu walk and the VEGA line (see below), the hovering HUD views
  (`surface_desert.png`, `surface_lava.png`, `vega_*.png`) and the views turned toward a site's buildings
  (`life_village*.jpg`) used tools that were merged later (`hoverHeight`, `camera: "site"`).

## The 2026-11 additions (v2026.11.19)

The README's first gallery was refreshed on 2026-11-16 from a v2026.11.19 build (English UI): `start_screen.png`
(also `de/`), `space_flight.png` and `cockpit_menu.png` (also `de/`) were re-shot with the new HUD, and these were added:

| File | What it shows | Made with |
|------|---------------|-----------|
| `en/vega_guardian_giant.png`, `en/vega_labyrinth.png` | VEGA speaking at a fallen guardian giant / at a Labyrinth Builders' maze | a clip still with the HUD on and a scripted VEGA line |
| `en/boss_guardian_giant.png` | An awake guardian giant with the boss bar | a clip still, planet enemies on, `godmode` |
| `en/on_foot.png`, `en/my_worlds.png`, `en/multiplayer.png`, `en/settings.png`, `en/editors_menu.png` | The on-foot HUD and the redesigned menus | a menu walk over one played world |
| `en/editor_*.png` | Ship, village, station, avatar and texture editor | `-captureEditors -lang en` |
| `world/world_giantwreck_*.jpg`, `world/world_guardian_giant_awake.jpg`, `world/world_soaniri_*.jpg`, `world/world_landmark_*.jpg` | Giant wrecks, a guardian giant, Soaniri, six of the school club's giant buildings | clip stills with a `poi` jump (`/tp giantwreck`, `giant`, `landmark`) on seeds found by a seed search |

All of them can be taken again with the tools described below.

## The world set

HUD-free stills, one language-neutral set (`world/<name>.jpg`, the names are the entries of the shot manifest).

**Planet types**

<table>
  <tr>
    <td width="25%"><img src="world/world_jungle.jpg" width="100%" alt="Jungle"><br><sub>Jungle</sub></td>
    <td width="25%"><img src="world/world_lava.jpg" width="100%" alt="Lava"><br><sub>Lava</sub></td>
    <td width="25%"><img src="world/world_icecap.jpg" width="100%" alt="Ice cap"><br><sub>Ice cap</sub></td>
    <td width="25%"><img src="world/world_crystal.jpg" width="100%" alt="Crystal"><br><sub>Crystal</sub></td>
  </tr>
  <tr>
    <td width="25%"><img src="world/world_fungal.jpg" width="100%" alt="Fungal"><br><sub>Fungal</sub></td>
    <td width="25%"><img src="world/world_skylands.jpg" width="100%" alt="Skylands"><br><sub>Skylands</sub></td>
    <td width="25%"><img src="world/world_ocean.jpg" width="100%" alt="Ocean"><br><sub>Ocean</sub></td>
    <td width="25%"><img src="world/world_desert.jpg" width="100%" alt="Desert"><br><sub>Desert</sub></td>
  </tr>
  <tr>
    <td width="25%"><img src="world/world_flower_fields.jpg" width="100%" alt="Flower fields"><br><sub>Flower fields</sub></td>
    <td width="25%"><img src="world/world_rainbow_sea.jpg" width="100%" alt="Rainbow planet"><br><sub>Rainbow planet</sub></td>
    <td width="25%"><img src="world/world_savanna.jpg" width="100%" alt="Savanna"><br><sub>Savanna</sub></td>
    <td width="25%"><img src="world/world_highland.jpg" width="100%" alt="Highland"><br><sub>Highland</sub></td>
  </tr>
  <tr>
    <td width="25%"><img src="world/world_arch_lands.jpg" width="100%" alt="Arch lands"><br><sub>Arch lands</sub></td>
    <td width="25%"><img src="world/world_pillar_world.jpg" width="100%" alt="Pillar world"><br><sub>Pillar world</sub></td>
    <td width="25%"><img src="world/world_toxica_maxima.jpg" width="100%" alt="Toxica-Maxima"><br><sub>Toxica-Maxima</sub></td>
    <td width="25%"><img src="world/world_boreal.jpg" width="100%" alt="Boreal"><br><sub>Boreal</sub></td>
  </tr>
</table>

**Creatures, giants and life**

<table>
  <tr>
    <td width="25%"><img src="world/creature_boreal.jpg" width="100%" alt="Wildlife on a boreal world"><br><sub>Wildlife on a boreal world</sub></td>
    <td width="25%"><img src="world/creature_meadow.jpg" width="100%" alt="Something flying over the meadows"><br><sub>Something flying over the meadows</sub></td>
    <td width="25%"><img src="world/creature_fungal.jpg" width="100%" alt="A herd on the fungal world"><br><sub>A herd on the fungal world</sub></td>
    <td width="25%"><img src="world/giant_colossus.jpg" width="100%" alt="A colossus, 50 blocks tall"><br><sub>A colossus, 50 blocks tall</sub></td>
  </tr>
  <tr>
    <td width="25%"><img src="world/life_town.jpg" width="100%" alt="A town"><br><sub>A town</sub></td>
    <td width="25%"><img src="world/life_monument.jpg" width="100%" alt="An ancient gate"><br><sub>An ancient gate</sub></td>
    <td width="25%"><img src="world/life_astronaut.jpg" width="100%" alt="Your astronaut at a lookout"><br><sub>Your astronaut at a lookout</sub></td>
    <td width="25%"><img src="world/life_village_night.jpg" width="100%" alt="A village at night"><br><sub>A village at night</sub></td>
  </tr>
  <tr>
    <td width="25%"><img src="world/creature_jungle.jpg" width="100%" alt="Floaters over the jungle"><br><sub>Floaters over the jungle</sub></td>
    <td width="25%"><img src="world/life_reef.jpg" width="100%" alt="Under the sea"><br><sub>Under the sea</sub></td>
    <td width="25%"><img src="world/creature_savanna.jpg" width="100%" alt="Wildlife on the savanna"><br><sub>Wildlife on the savanna</sub></td>
    <td width="25%"><img src="world/life_village.jpg" width="100%" alt="A village by day"><br><sub>A village by day</sub></td>
  </tr>
</table>

## World stills — `capture-stills.ps1`

Each still is a one-frame clip for the in-game `ClipDirector` (`-captureClip`), described by an
entry of the shot manifest [`scripts/shot-manifests/marketing.json`](../../scripts/shot-manifests/marketing.json):
a planet type, a pose, a still camera, a pinned time of day and weather. A world seed decides how a
motif turns out, so every entry lists a few `seeds`; the runner shoots each of them, builds a contact
sheet per entry, and the chosen seed goes into the entry's `pick`.

```powershell
./scripts/build-client.ps1                                      # a current player build
./scripts/capture-stills.ps1                                    # every entry × every seed (~1 min each) + contact sheets
./scripts/capture-stills.ps1 -Shots world_lava,creature_savanna # only these entries
./scripts/capture-stills.ps1 -Shots world_lava -Seeds 2468      # one entry, one seed
./scripts/capture-stills.ps1 -LiveView                          # the picture a player gets (see "The game's own picture")
# look at marketing/stills/_sheets/<name>.jpg, write the chosen seed into the entry's "pick", then:
./scripts/capture-stills.ps1 -Publish                           # picks → docs/screenshots/world/<name>.jpg
```

Frames land in the git-ignored `marketing/stills/<name>/<name>__<seed>.png`, next to that run's
`Player.log` (`<name>__<seed>.log` — grep `[Capture]` and `[Clip]` when a frame looks wrong). An entry that takes
several views in one run (see below) gives `<name>__<seed>v1.png`, `v2`, …; its `pick` then names the view, e.g.
`"424242v2"`. The set of 2026-12-27 was taken with `-LiveView`. The
contact sheets order the variants by a rough score (colour, contrast, detail; a nearly black or
single-colour frame scores low) — the pick is made by eye. Do **not** capture while a Unity build or a
test run loads the machine: the client then lifts its spawn freeze before the chunks are in, and the
pose search finds nothing.

What makes a still (fields of the clip spec, `ClipManifest.cs`):

| Field | Meaning |
|-------|---------|
| `hud: false` | The HUD-free clone camera. Since #2765 it also hides the first-person hand and the block selection frame (`GameBootstrap.CaptureCleanView`) |
| `pose: "vista"` / `"here"` | `here` stays where a `poi` jump put the player (the middle of the site) and only turns to the best view. `vista`: a raised, open, dry spot near the spawn with the best view. Every streamed column gives its standable top; the highest and most prominent tops are kept, and for each sixteen view directions are scored by marching rays through the voxels — depth, relief, variety (water, lava, flora, different ground; built blocks after a `poi` jump), minus a wall or tree crown in the first metres, the landed ship in view, or looking into the sun (`PlayerCapture.PlaceForCaptureVista`) |
| `camera: "rig"` + `camHeight` / `camBack` / `camSide` / `camPitch` | The recording camera sits above, behind and beside the player's eye and looks along the player's heading, `camPitch` degrees down — an elevated view without flight or noclip (the player stays on the ground, only the recording camera moves) |
| `camera: "subject"` + `subject` (`creature` / `giant`) + `subjectFill` | Frames an awake, wild creature near the player: the camera stands where the creature fills `subjectFill` of the frame height, sees it, and has open land behind it; it faces the camera if it can, and sits on a third line looking into the frame (`ClipDirector.TryFrameSubject`) |
| `camera: "cabin"` (scene `cockpit`) + `camPitch` | Aboard the parked ship: from its rear hatch forward through the cabin, `camPitch` degrees down (0 = 20). `camHeight`, `camSide` and `camBack` move the camera from there (`ClipDirector.ComputeCabinPose`) |
| `fov` | The recording camera's vertical field of view (0 = the player's setting) |
| `astronaut: true` | Third person: the player's avatar stands in the world, for scale |
| `creatures` | The world's creature abundance at creation (0 Off … 4 Extreme) — a creature still asks for Extreme |
| `poi` | A `/tp <kind>` target (`village`, `city`, `lodge`, `monument`, `factory`, …) reached before the pose |
| `adminCommands` | Admin intents sent once the pose is reached, `"<command> [argument]"` — e.g. `summon_giant colossus` |
| `settleSeconds` | An extra wait before the frame (the spawn ring filling, a giant walking up) |
| `timeOfDay`, `weather` | Pinned on the client **and** sent to the server as `/settime` / `/setweather`, so the animals that are awake and the server's weather match the sky (which species sleep follows the server clock) |
| `seeds`, `pick` | Read by the runner only: the seeds to try, and the chosen one, with `v<n>` for a view (0 = not picked yet) |
| `giantWrecks` | How often giant ship wrecks lie on planets at creation (0 Off … 4 Frequent); -1 = the world default |
| `planetEnemies` | The planet enemies at creation (0 Off … 3 Frequent); -1 = off, as for every capture. A guardian giant only wakes where they are on: ask for 2 and send `godmode` |
| `lamp: true` | The headlamp is lit, without a lamp in the inventory |

### Several views in one run

Starting a world takes most of a run, so a clip can take several stills of it. The number of views decides the number of
frames, not `lengthSeconds`; before each one the game runs on for a few seconds until the ground, the chunks and the traced
light have settled (`ClipDirector.Views.cs`). The log names every view with its position and heading.

| Field | Meaning |
|-------|---------|
| `vistaViews` (with `pose: "vista"`) | The n best views of the vista search that differ clearly: another heading by 60° or a spot 24 blocks away |
| `camera: "site"` + `siteYaws` | One frame per heading (degrees), each with the whole site in the picture. `camPitch` looks down on it, steeper in steps while terrain or trees stand in the way |
| `siteBox` | The site as `[x, y, z, width, height, length]`: the middle of its box measured from the player, then its size. Take it from the server log line that names the stamped site |
| `siteRadius` | Without a `siteBox`: the box round the built blocks within that many blocks of the player (0 = 48) |
| `siteOf: "giant"` | The site is the awake guardian giant nearest to the player; the camera follows it |
| `siteFill` | How much of the picture the site may fill (0 = 0.72) |

### Pictures with the HUD — `hud.json`

`scripts/shot-manifests/hud.json` holds the on-foot pictures with the HUD: `planet_surface`, `on_foot`, the `surface_*` set and
the VEGA and boss pictures.

```powershell
./scripts/capture-stills.ps1 -Manifest scripts/shot-manifests/hud.json -OutRoot marketing/hud            # English HUD
./scripts/capture-stills.ps1 -Manifest scripts/shot-manifests/hud.json -OutRoot marketing/hud -Lang de   # <name>__<seed>_dev1.png
```

Copy the chosen ones to `en/` and `de/` by hand: they stay PNG, `-Publish` is for `world/`.

| Field | Meaning |
|-------|---------|
| `hud: true` | The whole screen. There is no recording camera then, so with `camera: "site"` the player hovers at the camera's place |
| `hoverHeight` | The player hovers that many blocks over the pose (lower under a ceiling) and looks `camPitch` degrees down |
| `vegaLine` + `vegaSeconds` | VEGA says this line (a locale key without a `{0}` slot) through her own panel, that many seconds before the frame |

## How to regenerate the HUD set

The shots are produced by **running the built game player** with a `-captureShots` flag. A
self-installing in-game director then drives the client through the scene sequence and writes
each PNG. One run per language (the HUD language is fixed when the world starts), handled by the
wrapper script.

```powershell
# 1) Build the Windows player (bundles the local server that singleplayer needs)
./scripts/build-client.ps1

# 2) Capture both languages → docs/screenshots/de and /en
./scripts/capture-screenshots.ps1

# Build + capture in one go:
./scripts/capture-screenshots.ps1 -Build

# Single language / custom world seed / custom output:
./scripts/capture-screenshots.ps1 -Lang de
./scripts/capture-screenshots.ps1 -Seed 424242 -OutRoot ./docs/screenshots

# The old per-planet HUD surface shots (surface_<key>.png) are still available on request:
./scripts/capture-screenshots.ps1 -SkipMain -Planets lava -Seed 2468
```

**Requirements:** the project's Unity editor (6000.7.x) for the build, and a machine with a GPU — the
capture renders real frames, so it is *not* a headless `-nographics` run.

## How it works (for maintainers)

| Piece | File | Role |
|-------|------|------|
| Director | [`client/Assets/BlocksBeyondTheStars/Scripts/ScreenshotDirector.cs`](../../client/Assets/BlocksBeyondTheStars/Scripts/ScreenshotDirector.cs) | Self-installs when `-captureShots` is on the command line; drives the sequence and writes the PNGs (`ScreenCapture.CaptureScreenshotAsTexture`, full frame incl. HUD) |
| Editor menu | [`client/Assets/BlocksBeyondTheStars/Editor/CaptureMenu.cs`](../../client/Assets/BlocksBeyondTheStars/Editor/CaptureMenu.cs) | *BlocksBeyondTheStars → Capture Screenshots → Run (German/English)* for a quick in-editor run (set the Game view to 1920×1080 for exact size) |
| Wrapper | [`scripts/capture-screenshots.ps1`](../../scripts/capture-screenshots.ps1) | Runs the player exe once per language with the right flags |

**Sequence the director runs:** main menu → cockpit HUD → open the Tab menu (cockpit menu) →
take off to space flight → land back and step out onto the planet surface.

Most of this uses ordinary gameplay intents (no cheats). Three tiny **capture hooks** were added
because some state can't be reached without input during an unattended run:

- `SpaceView.SetFlightYaw(float)` — choose the flight heading (`FlightHeading` constant in the director).
- `PlayerController.SetCapturePose(Vector3, yaw, pitch)` — step the on-foot player out of the ship onto open terrain.
- `GameMenu.SetMenuOpen(bool)` — open/close the Tab menu exactly as the Tab key does.

The stills (#2765) add a few more, all inert in normal play:

- `GameBootstrap.CaptureCleanView` — hides the first-person hand (`Viewmodel`) and the block selection frame (`MiningFx`).
- `PlayerCapture.PlaceForCapturePose("vista", …)` with `CaptureSunDirection` / `CaptureVistaFavorsBuilt`, and the
  voxel sight helpers `IsCaptureCellOpen` / `CaptureSightDistance` the subject camera uses. `PlayerCapture` (#2911) is
  the player's capture component: the controller adds it on first use of `PlayerController.Capture`, so normal play
  never creates it, and it moves the body only through the controller's hooks (`SetCapturePose`, `SetLookAngles`).
- `PlayerCapture.SetCaptureThirdPerson(bool)` and `CaptureEyePosition` — the astronaut in frame, the rig camera's origin.
- `CreatureView.TryBounds` / `TryFacing` — where a creature is drawn and which way it faces.
- `ClipFrameWriter.FieldOfView` — the still's own lens.
- `PlayerCapture.LampLit` / `Hovering` — the lit headlamp and the hovering player. They live in the capture component, so they
  cannot be on in normal play.
- `PlayerCapture.UseVistaView` / `CaptureBuiltBounds` — the further views of a vista search and the box of a site.
- `GameBootstrap.CaptureSetBlock` — a block of the water stage, in this client's own world only.
- `SpaceView.CaptureAtStar` — the ship at a distance from the star.
- `UiSettings.CaptureSelectCategory` — a category of the Settings screen, as its button would show it.

**Determinism:** a fixed world (`MarketingShots`) + a fixed seed (`-seed`, default `424242`) make
every run reproducible, so the set can be regenerated after any game change.

**Capture worlds are Sandbox/Creative worlds** (`sandbox: true` in the director): planet enemies,
bandit turrets and the temperature hazard all gate on Survival, so nothing can shoot the player or
burn "Taking damage!" into a frame — while the HUD (vitals, minimap, hotbar) looks the same as in
Survival. Direct lava CONTACT damage is unconditional even in Sandbox, which is one reason the lava
seed is hand-picked (see below).

For the optional per-planet HUD shots (`-Planets`): lava framed badly on the default seed (the
placement ring found footing amid a lava ocean → contact damage in frame), so it was shot with
**`-Seed 2468`** (visible lava river, dry basalt footing) — the world still `world_lava` lists that
seed first for the same reason.
Note that the per-planet worlds are persisted saves (`singleplayer-saves/MarketingShots_<type>`) — a
re-run reuses the existing world and ignores `-seed`; delete the save to regenerate from a new seed.
Beware when only ONE language of a per-planet shot needs a re-shoot: a reused save resumes the player
on foot where the last run left them (#401), and a wandering/sleeping creature can end up blocking the
new placement — delete the save so the world regenerates fresh (same seed ⇒ same world).
The MAIN-sequence world (`MarketingShots`) is deleted automatically by the wrapper before each run:
since #401 a quit saves the live player position, so a reused save would resume the player on foot
outside the ship, breaking the cockpit shots and the take-off. Before every shot the director
dismisses VEGA's intro lines (`VegaPanel.DismissSpeechForCapture`) and clears the single-line HUD
toast (`GameBootstrap.ShowMessage("")` + a 0.25 s settle — HudUi only copies the message to the label
on its 10 Hz refresh), so lingering notices ("DataQube recovered!", the mode line, space-return
messages) never land in a frame.

### Tuning

The wait timings and the flight heading are constants at the top of `ScreenshotDirector.cs`
(`MenuSettle`, `ChunkSettle`, `PoseSettle`, `FlightHeading`, `DefaultSeed`). Adjust them if a shot
is mis-timed or you want a different framing, then rebuild and re-run.

## Editor screenshots (`-captureEditors`)

Before/after pictures of the creative editors (#3687) — one run per language, no world, about a minute:

```powershell
BlocksBeyondTheStars.exe -captureEditors -lang de -shotOut <dir> -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
```

The director goes from the main menu straight to the editors menu, opens every editor in turn with something on its
table, writes `<dir>/editors/NN-<editor>[-<view>].png` and quits. Without `-shotOut` the folder is
`<repo>/docs/screenshots/<lang>/editors/` in an Editor run and `<AppPaths.Root>/docs/screenshots/<lang>/editors/` in a
player. `-lang` takes `de` or `en`, like the HUD set; the files are numbered in the order of the editors menu's cards.

| File | What it shows |
|------|---------------|
| `00-editors` | The editors menu |
| `01-ship`, `-load`, `-form` | Ship editor with the shipped corvette loaded; the load dialog; the form picker |
| `02-avatar`, `-appearance`, `-hudframe` | Avatar designer (the player's current look); the appearance screen over it; its HUD frame mode |
| `03-station`, `-load`, `-kits` | Station editor with a shipped station (twin-dock bazaar) loaded as a copy; the load dialog; the kit window |
| `04-village`, `-load`, `-kits` | Village editor with a shipped village (riverside longhouse) loaded as a copy; the load dialog; the kit window |
| `05-texture` | Texture editor on the first texture of the list |
| `06-shapes` | Form editor with an in-memory three-step stair |
| `07-tools` | My tools on the first tool |
| `08-content`, `09-material` | The developer editors (item & recipe, material) in their opening state |
| `10-shape-designer` | The in-game shape designer (shape tool settings) with the stair, opened over the editors menu |
| `11-paint` | The in-game block-paint editor (paint tool settings) with an in-memory planet design, over the editors menu |

How it works (`ScreenshotDirector.Editors.cs`):

- Each editor is opened through the `AppShell.Open*Editor` method its menu card calls and closed through the
  `Close*Editor` method its Back button calls; the two in-game editors have no menu entry and are built with their host's
  settings (`ShapeTool`, `PaintToolUi`) and destroyed the way their own Back destroys them.
- The samples and secondary views use tiny `Capture*` hooks, each a one-line call of the editor's own method:
  `ShipEditor.CaptureLoadBuiltIn` / `CaptureOpenLoadPicker` / `CaptureOpenFormPicker`, `StructureEditor.CaptureLoadBuiltIn` /
  `CaptureOpenLoadPicker` / `CaptureOpenKitPanel`, `AvatarEditor.CaptureOpenAppearance`, `FaceEditor.CaptureEnterHudMode`,
  `FormEditor.CaptureLoadSample`. Keep them when an editor is restyled — the compiler flags a hook whose target moved.
- **Nothing is saved.** Samples load like a row of the load dialog; no Save, Apply, Export or Submit is pressed; the
  in-game editors get no-op apply/save callbacks. `ScreenshotDirector.CapturingEditors` is true for the whole run — an
  editor that writes on its own (a draft autosave) must skip that while it is set. The capture language is set only on the
  way out of the main menu, so the menu-phase quality calibration can never save it into the player's settings.
- Not shot: the views that need a click on placed content (marker and device windows, the module function picker) and the
  submit dialog. Timings: `EditorSettle` / `ViewSettle` at the top of the file; a watchdog quits after
  `EditorCaptureTimeout`. Desktop only — the switch is inert in the browser build, which has no editors in its menu.

## Menu screenshots (`-captureMenus`)

The console, the pause menu and the menu screens around one played world, one run per language, a few minutes long (it gives
up after seven; `ScreenshotDirector.Menus.cs`):

```powershell
BlocksBeyondTheStars.exe -captureMenus -lang en -dataDir <scratch folder> -shotOut <dir> -planet flower_fields -seed 777001 -menuWorld "Blossom Valley" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
```

It writes `<dir>/menus/<name>.png` and quits. Without `-menuWorld` the world is called "Silver Valley".

| File | What it shows |
|------|---------------|
| `console_1_inventory` … `console_8_me` | The console's eight main tabs, aboard the ship |
| `ingame_hud`, `pause_menu` | The HUD at the best view near the ship; the pause menu over it |
| `my_worlds` | My worlds with the played world and its "last played" picture |
| `multiplayer_0`, `multiplayer_1`, `multiplayer_2` | The three Multiplayer tabs. The Host tab shows a sample address, never the computer's own |
| `settings_graphics`, `settings_audio`, `settings_controls`, `settings_accessibility` | Four Settings categories |
| `editors_menu` | The editors menu |

The run deletes and creates its world, so it refuses to start without a data folder of its own (`-dataDir`). That also
keeps the worlds, recent servers and portal login of a real install out of the pictures.

## Test Pilot screenshots (`-captureTestPilot`)

The screens of the Test Pilot page ([docs/developer/PLAYTEST_TASKS.md](../developer/PLAYTEST_TASKS.md)) without
playing — about two minutes, ending in a task's test world. The tasks are whatever the inbox serves the build, so the run is made with a
**development build against an inbox of your own** and with a **data folder of its own** (it refuses to start
without `-dataDir`: it ticks steps off and books a confirmed report in that install's progress file):

```powershell
$env:BBS_REPORTS_DEV_URL = 'http://127.0.0.1:5199'   # a local ReportHost with a few tasks pushed to it
$env:BBS_REPORTS_DEV_KEY = '<its write key>'
BlocksBeyondTheStars.exe -captureTestPilot -lang de -dataDir <scratch folder> -shotOut <dir> -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
```

It writes `<dir>/testpilot/NN-<screen>.png` and quits. Nothing is sent to the inbox.

| File | What it shows |
|------|---------------|
| `00-join-in` | The main menu's "Join in" dialog with the Test Pilot button (and the mark on the menu button) |
| `01-page`, `04-page-in-progress`, `09-page-confirmed` | The page: every task new; one in progress; one confirmed (gold badge, first rank) |
| `10-task-confirmed` | A confirmed task's view (read-only) |
| `02-task`, `03-task-in-progress` | A task's view (the one with a test world, if any); the same with one step done and one that did not work |
| `05-editor-tab`, `06-editor-list`, `07-editor-ready` | A ship-editor task in the Ship Editor: the chip, the open list, every step closed |
| `08-report` | The report dialog from the editor, with "send my work along" |
| `11-confirmed` | The "test report confirmed" dialog |
| `12-world-start-card`, `13-world-hud`, `14-world-pause-menu`, `15-world-task` | A task's test world, started the way its button starts it: the start card that opens after the start commands ran; the HUD with the task's card (task, step number, the step's text, the hint); the pause menu with the Test Pilot row; the task's view over the held world — what the Test Pilot key opens |

The editor screens need a task with `"area": "editor", "editor": "ship"` in the catalogue and the world screens a task
that brings a `world` (and the bundled server of a full build); without one they are skipped. The log line
`[Capture] Test world …` says whether the server reports playtest events and whether the start commands ran. How it
works: `ScreenshotDirector.TestPilot.cs` — steps are closed through the hub the way the buttons close them, the save
step through the editor's own signal.

## Video clips (`-captureClip`) — and look checks without a playtest

The moving-picture sibling is `ClipDirector` (`-captureClip`): one run records ONE clip from a JSON
manifest (`-clipManifest <path> -clipName <name>`, default manifest `marketing/clips/clips.json`) as a
PNG frame sequence plus a frame-synced WAV; `scripts/capture-clips.ps1` loops the player over every
clip and muxes MP4s with FFmpeg. Each `ClipSpec` (see `ClipManifest.cs`) picks the scene
(`space` / `surface` / `cockpit` / `land` / `intro`), HUD on/off, length, fps, a camera move
(`static` / `yaw_sweep` / `orbit` / `dolly` / `pan`) and diegetic motion (ship throttle, walking, look).

Since #2405 a clip can also pin the **environment** and the **pose**, which is how a shader or lighting
change is verified without playing — same seed before and after, Low and High:

| Field | Values | Meaning |
|-------|--------|---------|
| `timeOfDay` | `0..1` (`0` midnight, `0.27` dawn, `0.5` noon, `0.75` dusk); negative = off | Local time of day pinned for the clip (longitude-compensated, like the screenshot pin) |
| `weather` | a state (`clear`, `clouds`, `rain`, `storm`, `fog`, `ground_fog`, `blizzard`, `gale`, …) or a precipitation form (`snow`, `sleet`, `hail`, `sandstorm`, `dust`, `ash`, …); `""` = off | Weather pinned for the clip; the wire fields (state, family, precipitation, intensity, wind) are filled as the server would |
| `pose` | `spawn` (default), `cave`, `underwater`, `forest`, `shore`, `ridge`, `lava` (dry footing a few blocks from lava, facing it), `vista` (the best view around, #2765 — see [World stills](#world-stills--capture-stillsps1)) | Where the on-foot player stands (surface scenes). Found by scanning the streamed chunks near the spawn (`PlayerCapture.PlaceForCapturePose`); when no such spot is loaded the clip logs it and uses the spawn pose |

Every time-smoothed look (weather easing, eye adaptation, wet/snowy ground, …) is snapped to its target
right before the first frame (`GameBootstrap.RequestCaptureSnap`), so two captures of one seed are
identical. A short frames-only check needs no FFmpeg: run the built player directly, e.g.

```powershell
Start-Process client\Build\Windows\BlocksBeyondTheStars.exe -Wait -ArgumentList `
  -captureClip,-clipManifest,scripts\clip-manifests\atmosphere-check.json,-clipName,jungle_dawn, `
  -clipOut,$env:TEMP\clips,-lang,en,-seed,424242,-screen-width,1920,-screen-height,1080,-screen-fullscreen,0
```

`-preset Potato|Low|Medium|High` captures under that quality preset and `-atmosphere Off|Some|All|Custom`
under that *Atmosphere effects* mode (#2404) — "Off" against "All" on one build is the before/after pair
for every effect of the atmosphere package; both are restored before the player quits, so a capture run
never rewrites the saved settings. Each clip runs in a throwaway singleplayer world `ClipShots_<clip>` (the
seed, peaceful, creative, and — unless the clip plays a `cutscene` — no main story and no tutorial: since the story
packs the server starts the prologue cutscene a few seconds into a fresh world, and its camera took over every
`static` clip, #2765); the director deletes it after the run and sweeps any leftover from an earlier or
killed run at the start (#2417), so the singleplayer world list stays clean.

→ `%TEMP%\clips\jungle_dawn\frames\frame_0000N.png`. The tracked manifest
[`scripts/clip-manifests/atmosphere-check.json`](../../scripts/clip-manifests/atmosphere-check.json)
is the standing set of look-check scenes (dawn, rain, fog, cave, under water, forest, night, orbit).

When a capture looks unchanged, read the `Player.log` of that run first: the pose search logs
`[Capture] PlaceForCapturePose: '<pose>' at (x,y,z)` (or the fallback to the spawn pose), and while the
environment is pinned `Sky` prints an `[Atmosphere] fog … mist … cloud … aboard=… sky=…` line every two
seconds with the globals the shaders received. A surface clip steps the player out of the spawn hull and
waits for the server's *aboard* flag to drop — while it is set, the interior fill, the sky exposure and the
haze are off by design, and VEGA's prologue is dismissed for the run (its staged cinematic would otherwise
film the orbit around the ship instead of the pose).

**The game's own picture.** Without a switch a HUD-free clip is filmed by a second camera, a clone of the player's. It has
no traced light, no MSAA and clips bright light early, so on High it does not show what a player sees. For every judgement
of the look use the switches below (`ClipDirector.LiveView.cs`, `ClipLiveLens.cs`); the log line `live view … tracedLight=…,
msaa=…, hdr=…` proves which picture was taken.

| Switch | Effect |
|--------|--------|
| `-clipLiveView` | The player's own camera is held at the pose and the finished screen is read |
| `-clipLivePair` | The same, and the clone camera's picture of the same frame lands in `frames_clone/` beside it |
| `-lookOff a,b` | Switches parts of the look off for the run (tokens in `LookProbe.SwitchOff`, e.g. `bevel,figurelight,shallows,animals`): the same place with and without a part, from one build |

More manifest fields make sheets instead of single views (and see [Several views in one run](#several-views-in-one-run)):

| Field | Meaning |
|-------|---------|
| `heldItems` | Item keys shown in the first-person hand, one per frame |
| `eachSpecies` | With `camera: "subject"`: every frame frames another wild species of the world |
| `starDistances` (scene `space`) | One frame per entry (`lengthSeconds` × `fps` = their number): the ship that far from the star's middle and facing it, `starSide` degrees round the star from the launch point, `starLook` degrees off its middle |
| `parade` | A fixed row of animals, one per frame, alone on flat ground (`SpeciesParade`): `["all"]` or single keys; add `"twice"` to show each with the old and then the new body |

A stage for the water: `waterStage: true` builds a stream in four steps, a pool under a ceiling and a fall right before the
player (scene `surface`, only in the recording client's world). By day, and at night with `lamp: true`, it shows every open
side of water in one picture, which no natural place does.

The fields of a film, for completeness: `name` (folder and file), `scene`, `planet`, `lengthSeconds` × `fps`; `yawStart` / `yawEnd`,
`pitchStart` / `pitchEnd`, `orbitRadius`, `orbitHeight`, `dollyDistance` for the camera moves; `shipThrottle`, `shipPitch` in space;
`walkForward`, `walkStrafe`, `lookYawStart` / `lookYawEnd`, `lookPitch` on foot; `openMenu` + `menuTabs` in the cockpit; `cutscene`
plays a story scene; `fxCue` at `cueSeconds` fires an effect. `ClipManifest.cs` says what each one takes.
