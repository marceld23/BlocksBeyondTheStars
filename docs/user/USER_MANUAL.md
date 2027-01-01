# Blocks Beyond the Stars — User Manual

The central reference for **how to play**: controls, game mechanics, the in-game editors, and the
chat/admin commands. This is a living document.

> **Maintainers:** keep this file current. Whenever a control changes, a feature is added, or a command
> is introduced, update the relevant section here in the same change. This manual is the single source of
> truth for player-facing operation. (Written in English per project doc policy; in-game text itself is
> localized — English, German, French and Spanish are complete, further community translations such as
> Italian are in progress.)

Last updated: 2026-12-30.

> **Parents and teachers:** what the game contains, who your child can meet online and which switches you
> hold are summarised on the [parents page](PARENTS.md) ([Deutsch](PARENTS.de.md)).

---

## 1. Starting the game

- Launch the client. **Windows:** `BlocksBeyondTheStars.Launcher.exe` (shows a loading splash then starts the game)
  or `BlocksBeyondTheStars.exe` directly. **Linux:** `./BlocksBeyondTheStars.Launcher.Console` (shows a loading splash
  window — on a desktop without X it prints "Loading..." to the terminal — then starts the game) or `./BlocksBeyondTheStars.x86_64` directly.
  **The main menu** (#3663): your **player name** sits in the box at the top right — every way into the game uses it,
  so type it once. **Your name is your character in each world:** a world remembers your progress (gear, ship, where
  you are) under the name you played it with. Open a saved world under another name and you start over there as a new
  player, while your old character waits under the old name. So when you open a saved world (**Continue** or **Play**)
  under a name it has no player for, the game asks first (#4495): **Continue as …** plays as one of the world's players
  from this computer (your name box switches to that name), **Start over as …** really starts a new player, and
  **Back** changes nothing. Names a friend's computer claimed in a world you hosted are not offered. While the name is still empty (after a new install) a running light circles that box, like the one
  on **Join in**; it goes with your first letter. On the left, the big **Continue** button starts the world you played
  last (it names the world, its mode and when you played it, with a small picture of where you left off); under it **Singleplayer**, **Multiplayer** and **Editors**, and a small row with
  **Settings**, **Credits** and **Quit**. On the right, **What's new?** shows the newest update (*Read more* opens the
  full notes) and, when a festival is near, the festival card. Every menu screen works the same way: **Back** is at the
  top left (or press **Esc** / pad **B**), the filled button is the next step.
  **Singleplayer → My worlds:** your saves are listed on the left (newest first, with mode, when you last played and how
  long; a long list scrolls with the mouse wheel, the scrollbar or the gamepad). Click one to see it on the right — with a
  **picture of where you last were** (the game takes one after about half a minute of play, then every three minutes,
  when you open the pause menu and when you close the game window; never with the HUD, a menu or a cutscene in it; until
  a world has one, a planet stands in) — then **Play**; **Delete** (bin icon) removes it after a confirmation. Beside the
  picture stand the world's mode, when you last played, how long, and its **Seed** — the number the world was generated
  from — with a **Copy** button, so you can give it to a friend or make the same world again (a world you have not played
  since this update shows "—" until you have played it once). **New world** opens the creation form on the right:
  type a name, pick the mode — **Sandbox** (free building, nothing hurts), **Adventure** (like Explorer, but an empty
  stomach does no harm), **Explorer** (the whole game, already chosen) or **Hard Survival** (see *Death & respawn*); a few
  lines under the cards say more — optionally open
  **World options…** (under the fourth mode card), then **Create & play**. **The name is only the world's label:** every
  new world is a surprise, unless you give it a seed in the world options (see *World options* below) — two worlds with
  the same name are two different worlds. The screen opens at once even with hundreds of saves; while the list is still
  being read, the left side shows a spinner and **Loading worlds…**, and *Create & play* waits until it is there (it
  checks your name against it). While a world starts, the loading
  screen's bottom line says what is happening right now — e.g. *Searching for landing sites…*, *Building
  settlements…*, *Settlers are moving in…*, then *Connecting…* and *Building the world…*. Then the screen goes dark
  with the planet's name, and under the spinner a short story steps along, one line every one and a half seconds while
  the world loads — *The Sounders come and go…*, *Humans travel into space…*, *Settlements are built in space…*,
  *Everything begins…*, *Everything ends…* — and *You awaken!* the moment the world is ready (#3450/#3460, Justus'
  idea). A fast world shows only the first lines; nothing waits for the story. Landings and boarding a station show
  the plain *Loading world…* / *Entering station…* there instead. **Multiplayer** opens one screen with three tabs:
  **Official worlds** (online play on the official servers, see below), **Join a server** and **Host on your network**.
- **Hosting a world for friends (in-game multiplayer hosting):** in **My worlds**, switch on **Open to friends (on your
  home network)** under the world — *any* saved world can be hosted ("open to LAN" style), and a new one too. The switch
  shows **max players** (2–16), an optional **join password** and **your address** (`ip:port`) with a **Copy** button —
  read it out or paste it to your friends while the world is still loading; it is the address they type into *Join a
  server*. (Multiplayer → *Host on your network* takes you there with the switch already on.) The game starts the bundled server locally and you join immediately;
  you are the world's admin (the very first player of a fresh world is its **WorldAdmin**; the host's
  name is additionally passed as a server admin). The same address is announced again in chat and as a
  HUD toast once you are in ("Hosting — friends can join at ip:port"). The session ends (and the world
  saves) when the host quits. Friends outside your LAN need a port forward of that UDP port. The port is
  **31550** unless you set another one as a start option (see *Start options* below) — useful when 31550 is taken
  or blocked on your computer.
  **Windows Firewall:** singleplayer and joining a server need no permission. Hosting does, because your
  friends connect to your computer — if Windows would not let them in, the game says so before the world
  starts: **Allow now** asks Windows once (this takes an administrator account, so ask a grown-up) and adds
  one rule for the game's server; **Host anyway** starts the world without it (friends can then join only if
  Windows allows it some other way).
- **Browser singleplayer (play.blocksbeyondthestars.de, glitch.fun and any `/play` page):** no account, no
  download — type a player name on the portal's start page and press **Play now**. One world per browser,
  saved in the browser itself (and in Glitch Cloud Save when you are logged in on Glitch — that is what
  keeps it across game updates and devices). **The name you pick is your player in that world** — choose it
  once and keep it; a different name later is a new player starting from scratch. The game asks for a
  name once if it does not know one yet, and recognises the saved world's player when you come back on
  another device. **New world…** next to *Singleplayer* deletes that world after a confirmation and starts
  over; your name and settings stay.
- **Official Worlds (online multiplayer, beta; Multiplayer → *Official worlds*):** the in-game portal for hosted worlds on the official
  servers — the same site, [play.blocksbeyondthestars.de](https://play.blocksbeyondthestars.de), further down.
  Create a free account (no email needed), then create your own world. There are **no open public
  servers** — every world belongs to a player. To play with friends: set a **join password**, then
  **list the world publicly** (world's **Manage** dialog → *"List publicly"*; only password-protected
  worlds can be listed). Friends find it under *Multiplayer → Official worlds → Public worlds* and join with your
  password. Worlds are private by default and only visible to their owner until listed. On an official
  world **the owner is its world admin** — a friend who happens to arrive first is a normal player. The shared
  **glitch.fun arcade worlds** have no player admins at all; the game's operators look after them. A world
  marked **"needs a server update"** (amber) was saved by a newer version of the game than the official
  servers run — it opens again once they are updated.
  - **Put one of your own worlds online** (desktop version): stop the online world in its **Manage** dialog, press
    **Upload save** and pick a world from the list of *My worlds*. The game copies it; your own world stays as it is. It asks
    before the copy replaces the online world, because everything that was in the online world is gone then. While it
    uploads you see how far it is, and **Cancel** stops it; the online world then is as it was before. A world may have
    50 MB at most. If the game says that the world is still open or was not closed properly (after a crash), open it once in *My
    worlds*, leave it through the menu and try again. If it was saved by a newer version of the game than the official servers
    run, wait until they are updated.
  - **Download save** keeps a copy of the online world on your computer. *Upload save* offers it again as **Downloaded
    backup**, under the list.
  - Before a world goes on the public list, the dialog reminds you that others can see the **signs, pictures and names**
    in it.
- **Join a server** (Multiplayer → *Join a server*): enter the server address, port and (if the server has one) the
  password — your player name comes from the main menu. The servers you joined before are listed on the right under
  **Recently joined**: one click on *Connect* joins again, the bin button forgets one. **Name verification:** the first join under a name claims it for your installation — later
  joins under that name from other machines are rejected ("name belongs to another player"), and a name
  that is currently online can't join twice. So pick your name once and keep it; it also keys your
  inventory/progress on each server.
- **World options** ("Weltoptionen") at world creation: pick a preset (**Friedlich / Standard /
  Feindselig**) or tune sliders — life & threats (creatures, planet enemies, enemy ships, Guardian UFOs),
  survival (oxygen, hunger, hazards, death penalty), generated world (flora, ore, settlements,
  wrecks, vaults, stations, wormholes, exotic worlds, universe size — **Small 24 · Normal 36 · Large 48 · Huge 64**
  star systems, the whole galaxy from the start, its star map uncovered as you fly, see *The hidden star map* in
  "Travel & the star map"), plus the page **"Planet types & frequency…"**
  with a frequency slider per planet type (Off · Very rare · Rare · Normal · Frequent). Each row shows its **share of
  the planets in %**; **Only this** on a row leaves just that type (all others Off — 100 % of the planets), **All
  normal** gives an even mix, and **Reset overrides** goes back to the game's own mix plus the *Exotic worlds* slider.
  In worlds created since generation 33 *Exotic worlds* on **Very rare** keeps the once-per-galaxy landmarks (Titas,
  Toxica-Maxima, Arena Nigra) possible instead of switching them off, and **Frequent** really raises them; only **Off**
  removes them. KuBa-W is in every galaxy whatever the sliders say. Your home planet stays a varied world. The world *owns* its rules from then on; the world admin can live-edit the
  creature/enemy activity and PvP later in-game (Character tab → "World rules" / "Weltregeln").
  **Seed (optional):** on the world options' main page, in the right column under **Universe size**, is the **Seed**
  box. Leave it empty and the new world is random. Type a **number** (e.g. `4711` or `-4711`, the seed a friend copied from
  *My worlds*) or any **word** (`Lyxette`, `Mars base`) and you get exactly the world that seed makes — the same
  seed gives the same world again, as long as the world options are the same and the game version builds the same
  landforms (the page "Hand-designed structures…" shows the terrain generation). A word is case-sensitive (`Erde` and `erde` are two worlds).
  Worlds created before this update got their seed from their **name** — type an old world's name as the seed and you
  get that world again. The presets do not touch the seed box.
- **Stories** ("Geschichten") at world creation: the row **"Stories: VEGA · Tutorial Auto ›"** at the bottom of the
  world options opens its own page with three choices:
  - **Main story** — the story this world tells: **The VEGA Protocol** (default; a line under the list says what it is
    about) or **None (sandbox)** for free exploring and building. More stories appear in this list once they are installed.
  - **Story pace** — *Slow / Normal / Fast*: how quickly the story's chapters unfold as you play.
  - **Tutorial** — four rows, each with a line saying what it means: **Auto** (default: every new player starts with the
    basic training and can skip it at any time), **Short courses only** (no basic training at the start — the story
    begins right after VEGA's opening, and VEGA offers the short courses when they fit; a player can still start the
    training in the Journal), **On request** (it does not start by itself; players start it in their Journal) or **Off**
    (no basic training and no short courses in this world). A world without a story still has the tutorial when it is on.

  The summary row shows your choice (e.g. "VEGA (Fast) · Tutorial Off ›"); the presets reset it to VEGA · Normal · Auto.
  The world admin can change all three later in-game (Character tab → world rules): the **Main story** row (VEGA /
  None, above *Tutorial* and *Story pace*), the **tutorial** and the **story pace**. Switching the main story **keeps
  the progress**: switch VEGA off and the story takes a break for everyone — VEGA tells no story, the Journal has no VEGA
  part, the story's fragments and the Guardian system are hidden — and switch it on again and it carries on exactly
  where it stopped, the world's progress and every player's chapters alike. (On a world where the Guardian was beaten,
  the calmer machines of that ending come back with the story too — without a story the world's enemy rules apply as
  they are.) Switching a story off asks first; switching
  it on does not. Everyone online reads a short line about the switch. A world that never had VEGA starts it from the
  beginning. Official (hosted) worlds always start with VEGA and the tutorial on Auto.
- The **Editors** submenu (main menu) holds the creation tools — see §6.
- **Window mode** (Settings → Display & HUD — from the main menu or the pause menu): the **"Window mode" / "Fenstermodus"** option cycles **Windowed → Borderless →
  Exclusive** and applies immediately. The default is **Windowed** (a normal movable, maximizable window);
  Borderless fills whichever monitor the window currently sits on; Exclusive is classic full-screen.
- **Reset this category** (at the bottom of every settings category) asks first, then puts only that category back to
  its defaults. In the browser game the settings leave out what a browser cannot do (window mode, updates, voice chat —
  the list of muted players stays).
- **Language** (Settings → Language, the last category): switch the whole game between **14 languages** — English, German, French,
  Spanish, Italian, Portuguese, Dutch, Polish, Turkish, Russian, Ukrainian, Chinese, Japanese and Korean.
  A language appears in the picker once its translation clears **45 % coverage**; a text a language does
  not have yet is shown in English (want to help? See `docs/developer/TRANSLATION_GUIDE.md` in the
  repository). The Codex's guide articles follow the language as well; an article your language does not have
  yet reads in English.
- **What's new?** (main menu, bottom bar): the release notes of every version, newest first. The dialog
  also opens by itself once after an update; **OK** closes it. The notes are shown in your language as soon as a release
  has been translated; until then — and while you are offline — they are in English (in German when the
  game is set to German).
- **Send play time anonymously** (Settings → Game → Play time, on by default, also in the browser): when the game closes
  it reports only how long it was open — no name, no id. In the browser it also reports while you play and when you
  leave the tab (a later report replaces the earlier one), and a break of more than 30 minutes in the background ends
  the session. Switched off, nothing is kept or sent.
- On the **very first start** a short **film** (about 47 s) plays after the studio logo, then the title and the menu:
  a ship crosses space, comes down through the clouds and lands at a shore, and a small town lights its lamps. On the
  **Potato** preset, in the browser (where the title comes first) and on a computer that is not ready with the landscape in time
  it ends in orbit after about 24 s. Any key, pad button or tap skips it, and the Credits screen's **"Watch intro"**
  button replays it any time. With **Camera motion** off the camera stands still in every shot.
- On a **new world**, the ship AI **VEGA** boots up and walks you through the **basic training** (six short parts,
  see §5 → VEGA; right after the welcome card she asks whether you want it — **I know the game — skip** if you do,
  and on a world set to *Short courses only* or *Off* there is no training at the start) — her opening narration is staged like a scene (letterbox, an orbit shot of your landed ship, scaled
  to your ship's size). Veteran saves get a one-line "systems online" instead.
- **Your first credits.** Every new character starts with **100 credits** (Cr), the in-game currency for buying and
  selling at vendors; a character from before credits existed gets the same 100 Cr once. See §5 → Trade → *Vendors /
  market*.
- **Skipping a cutscene works on every device:** **Esc** on the keyboard, the pad's back button **(B)** (or
  whatever you bound to *Close / back*), or a click / tap on the **Skip** button in the corner — this goes for
  the intro, VEGA's opening narration and the story's ending. The Skip label names the control for the device
  in your hand. While a cutscene plays, your character holds still and the HUD, the on-screen touch controls,
  the chat and the name tags step aside; the subtitles follow your **UI size** setting, and its flashes follow
  **Reduce flashes**.
- **Backups and game versions.** Every singleplayer world keeps its own safety copies in
  `singleplayer-saves/<world>/backups/`: one after every 60 minutes of play (the newest five are kept) and one
  right before a game update changes the world's block set or first opens a world saved by an older version
  (`pre-upgrade_…` — after that, the older version no longer opens it). To go back, close the game and copy a
  backup over `world.db`. A self-built ship that an older update left unable to launch ("needs a helm / an engine
  / a door" although they are all there) is repaired once when the world is opened, after a copy
  (`pre-hull-repair_…`); if the game cannot tell for sure how the hull looked, it leaves the ship as it is. A world
  that was last saved by a **newer** version of the game is not opened by an
  older one — the game says so and leaves the world untouched. On the **Official Worlds** the same holds: a
  save from a newer game version than the server's is refused at upload, and a world the server cannot open
  yet says so when you join it (the worlds page on the portal and the in-game *Official Worlds* list mark it
  **"needs a server update"** in amber; **Play** still works and tells you the same) — it opens
  again once the server is updated. And a server whose game
  version has a different set of blocks refuses the join with "This server runs a different version of the
  game" — update the game (or the server). The **credits update** (network protocol 14) and the update with
  **128 self-made forms per world** (network protocol 15) changed how game and server talk to each other: a game
  from before one of them cannot join a server that has it, nor the other way round — the join is refused with
  *Protocol mismatch* until both run the same version.
- **Portable data folder** (portable zip, USB stick, several profiles): by default the game keeps its
  settings, singleplayer saves, photos and exports in your user profile (Windows:
  `%USERPROFILE%\AppData\LocalLow\JuMaVe Games\Blocks Beyond the Stars\`). To keep them next to the game
  instead, create a text file named **`portable_data_dir.txt`** in the same folder as the game executable
  (macOS: next to the `.app`). Leave it **empty** to use a `userdata` folder next to the executable, or write
  one line with the folder you want — absolute (`D:\Games\BBTS\data`) or relative to the executable
  (`..\BBTS-Data`); `%ENV%` variables are expanded, `#` lines are comments. Existing data is **not** moved
  automatically — copy the old folder over once if you want to keep it. A folder that cannot be written falls
  back to the default with a warning in `Player.log`. Not available in the browser version.
- **Start options: data folder and port for home-network games.** Two things can be set before the game starts:
  where it keeps its data, and the **port** its own server uses for singleplayer and for *Host on your network*
  (default **31550**). Friends then join at `your-ip:that-port` — the host screen shows the right address. Change
  the port when the game says *"The world server could not be started … another program is using its port"*, or
  when 31550 is blocked on your network.

  | Option | In `portable_data_dir.txt` | On the command line / shortcut |
  |---|---|---|
  | Data folder | one line with the folder (see above) | `-dataDir "<folder>"` |
  | Server port (1024–65535) | a line `port=<number>` | `-hostPort <number>` |

  - **Portable copy** — the file next to the game, for example:

    ```text
    # keep everything on the stick, host on port 31600
    ..\BBTS-Data
    port=31600
    ```

    The lines can come in any order. A file with only the `port=` line still keeps the data in `userdata` next to
    the game.
  - **Installed game** — its program folder is replaced by every update, so put the options on the shortcut:
    right-click it → *Properties* → *Target*, and add them after the program path, e.g.
    `…\BlocksBeyondTheStars.Launcher.exe -dataDir "D:\Games\BBTS-Data" -hostPort 31600` (either option alone works
    too). Use a full path for the folder; `%USERPROFILE%`-style variables are expanded. On Linux, add the same
    options to the command that starts the game (`./BlocksBeyondTheStars.AppImage -hostPort 31600`). The options
    are kept when the game restarts after an update.
  - The options are also accepted as `-hostPort=31600`, with two dashes, or as `--host-port` / `--data-dir`, in
    any upper/lower case. The command line wins over the file.
  - A wrong value (a port outside 1024–65535, a folder that cannot be created or written) is ignored with a
    warning in `Player.log`, and the game starts with the default. When an option works, `Player.log` says so:
    `[AppPaths] Data folder from -dataDir: '…'` and `[AppPaths] Port of the bundled server from -hostPort: 31600`.
  - A new port needs the Windows Firewall permission once more — the host screen asks (see *Hosting a world*
    above). Friends joining you type your new port into *Join a server*. Not available in the browser version.

### Crashes and blue screens — what to send

- **Game closes or freezes:** the log of the last run is `Player.log`, the run before it `Player-prev.log`,
  both in `%USERPROFILE%\AppData\LocalLow\JuMaVe Games\Blocks Beyond the Stars\`. Unity's crash handler
  additionally writes a folder per crash (`crash.dmp`, `error.log`) under
  `%LOCALAPPDATA%\Temp\JuMaVe Games\Blocks Beyond the Stars\Crashes\`. Attach the newest of each — the
  in-game **F1** report (§7 → Player feedback) already carries your OS, CPU, GPU and driver version and notes
  whether the previous session ended without a clean exit.
- **Windows blue screen (the whole PC restarts):** a game cannot cause that by itself — it is almost always
  the graphics driver, RAM/XMP, power or heat. What helps us: the **stop code** from *Event Viewer → Windows
  Logs → System*, source **BugCheck** (event **1001**); the newest `C:\Windows\Minidump\*.dmp`; your **GPU
  model and driver version** (updating the driver is the first thing to try); and whether it happens at a
  particular moment (loading, mining, flying). If you have turned **VSync off** in Settings → Display & HUD, set a
  **frame-rate cap** (e.g. 120) there — uncapped, the GPU runs at 100 % even in light scenes, which is exactly
  the load that exposes a flaky driver or power supply.

---

## 2. On-foot controls

| Key / input | Action |
|---|---|
| **W / A / S / D** | Move |
| **Mouse** | Look |
| **Space** | Jump — **hold in the air to fire the jetpack** (if you **wear** one — the back slot on the Inventory's **Suit** tab); with a **glider** on your back instead, **hold it while falling to glide** (needs air — not on airless worlds or in space); with the **rocket hang glider**, **hold it to fly up and let it go to glide** (see §5 → Suit gear); **in water: swim up / surface** (at the surface you simply float, head above the water; under water — in a flooded tunnel or cave under its ceiling too — you sink slowly while you hold nothing); **jump at a wall while pushing towards it and hold Space to hold on and climb** — on the wall you hold on as long as you hold Space; let go and you slide down (see §5 → Climbing walls) |
| **Left Shift** (hold) | **Run** — about half again as fast while you walk forward on foot, for roughly 8 s from a full **stamina** (the small bar under the crosshair, shown only while it is not full); you walk on when it is empty. **In water it is a sprint swim** — faster, lying nearly level in the water. Not while crouched, climbing, flying, gliding or riding — rebindable (see §5 → Running and stamina) |
| **Space ×2** | **Creative/Sandbox worlds only:** toggle free flight — then Space rises, Ctrl/C sinks, and you keep colliding with the world (so you can still land and build). Touching down turns it off. **It works from the water's surface too** (floating with your head out — not under water): you lift off out of the water; flying down into water ends the flight |
| **Ctrl / C** (hold) | Crouch/sneak — walk slower, stop at ledges instead of walking off (corners included — on a parked ship's decks and roof and in a monorail wagon too); climb **down** ladders; **drop off a wall you are climbing**; **dive down in water**; descend in zero-g. **Sneaking is quiet:** a sleeping animal does not wake when you sneak up to it (see *Creatures*), and the sandworms do not hear your steps. Other players see you **squat** (and their heads follow where they look) — your own avatar squats in the third-person view too |
| **Left-click** | Mine the targeted block (or **scan** it when a scanner is selected; **shoot** the energy rope with the rope gun selected, see §5) |
| **Right-click** | Place the selected hotbar block (or **use** the selected gadget, e.g. the terrain scanner; with the **suit teleporter** or the **Quantum Teleporter** selected it opens the destination picker — ship, allies, bases, beam blocks, beacons and map markers, and with the Quantum Teleporter typed coordinates or the map waypoint, see §5; with the **energy rope gun** selected, **hold** it to reel yourself in along the rope) |
| **Mouse wheel** | Cycle hotbar slot |
| **1 – 9** | Select hotbar slot |
| **Middle mouse** | **Hotbar slot actions** on the selected slot: swap it against any backpack item, and for a building material also colour it (dye / glow / own pattern) or re-form it — see §5 → Hotbar slot actions (rebindable) |
| **F** | Attack with the held tool/weapon — hits what's **under your crosshair** (the reticle turns red over a target; with **auto-aim** on, the nearest enemy in front of you is acquired automatically) |
| **R** | At your own **cockpit / ship console** — inside the parked ship, or at the helm after **F** stepped you into the floating ship — while the repair panel is up: repair the ship (see §5 → Repairing your own ship; pressed elsewhere while the panel is up, a hint says where to go); otherwise repair the targeted wreck breach with the selected hotbar block (see §5 → Wrecks); with a **shaped block, furniture, ladder, stairs or a block with a front** (machines, counters, devices) selected: rotate its placement orientation (**Shift+R** cycles backwards — see §5 → Craftable block shapes) |
| **L** | Toggle the suit headlamp (requires a **worn** `suit_lamp` or **Ressaw lamp** — a module slot on the Suit tab; without one a hint says so; the Ressaw lamp also gives night sight while it is on). **Light stones**, which you can learn to make late in the game, go on with the same key: they have no beam and light up everything around you. While you wear them they shine instead of your lamp's beam (the Ressaw lamp's night sight goes on); take them off and the beam is back. The suit lamp is a calm white LED on the right of your helmet: a bright spot where you look with a wide, soft halo around it — near rock is bright without glaring, the light still reaches a wall across a big cave (up to about 40 m), and wet stone, ore, ice, metal and water glint in it. The spot your beam lights also sends a little of that light back, so the rock beside the beam is dimly lit instead of black — more from a wall a few steps away than from one right in front of your visor. While it lights something near you, your eyes get used to the lit spot, so the dark around the beam looks a little darker (never black); in a big cave whose walls are far away your eyes stay used to the dark, and "Visibility in the dark" works as without the lamp, and specks of dust in front of your visor sparkle in the light. **Under water** the lamp shows as a cone in the water: on every setting the specks floating in the water light up in its beam, and on **High** the water itself glows along the beam, tinted like the water around you (blue-green in the sea, red in red fluid) and fading out after about ten metres. Other players see your beam and the glowing lamp on your helmet, and you see theirs |
| **B** | Switch the **stealth suit's** cloak on / off (requires the stealth suit **worn** in the chest slot; drains suit energy) — rebindable |
| **G** | Loot the nearest container (**E** does it too when there is nothing else to use beside you; a storage crate opens instead) — take everything out of the nearest storage crate; at an **empty** crate a short message says *The crate is empty.* |
| **Q** | **Feed** — with food in your hand and a **begging herd** nearby, throw the animals one piece (see §5 → Creatures); never wastes food. With a **block** in your hand and nothing to feed: **lift the block over your head** (and put it back) — the attack control then throws it (see *Throwing a block*) — rebindable (Settings → Controls → *Feed an animal / lift a block*) |
| **H** | Store your loose materials and blocks in the nearest storage crate / wood box (the one-key sweep leaves tools, weapons, food and equipment with you — put those in by hand on the crate screen, **E**; with nothing of that kind in your bag a message says so); **aboard your ship** with no crate in reach: **stow them all into the cargo hold** (the stack in your hand stays) |
| **E** | Use a nearby ship/station tile (cockpit, workshop, **cargo — opens the cargo hold page**, medbay, …); **at a vendor: trade or talk** (a small question — **E** again trades, *Talk* opens the conversation); **board your hover speeder**; **beam** from a teleporter pad you're standing on; **open the crate screen** of a storage crate you're aiming at — its contents above, your backpack below, click to move (see §5 → Storage crates); **open or close a wooden or hinged door** — the one you're looking at, else the nearest (sliding and energy doors open by themselves; see §5 → Crafting → Doors); **talk to the person you're looking at**; **aim at a mission board** to open its jobs (Tab → Missions). **What you aim at comes first**: a person, a board, a crate, a bed or a chair under the crosshair wins over a door, a ship station or somebody merely standing nearby — and the prompt at the bottom of the screen always names exactly what **E** will do |
| **X** | Pack up (stow) a nearby deployed hover speeder or boat back into its item; at your own landed ship's **cockpit / console**: **recall** every speeder / boat you left out on this world straight into your inventory (parked beside the ship, with a marker, only when no slot is free; see §5 → Hover speeder) |
| **T** | Send a trade request to a nearby player — also while your ships are docked (a visiting friend stands right beside you) |
| **K** | Send a dock request to a nearby player (at the helm, on a spacewalk and inside your own floating ship too — see §3). Docked, inside your own ship: **go over** to your friend's ship |
| **U** | Undock from a player / leave a boarded space station. As a **guest** in a docked friend's ship: **back to my ship** (the hint reads "Visiting Lena's ship · U: back to my ship"). As the **host** while a friend visits: **send the guest home** (it undocks; the hint reads "Tom is visiting · U: send home") |
| **O** | Aboard your own (or any player-built) station: toggle **zero-g construction mode** for yourself — the suit floats over the decks (Jump rises, Crouch sinks) so you can extend the hull without walking; press again to walk. Not saved; off whenever you board |
| **V** | Toggle first / third-person camera — where the third-person camera sits is a setting (*Third-person view*, see below) |
| **P** (hold or tap) | **Emote wheel** — hold the key, point at one of the nine gestures, let go to play it; or tap the key and click a gesture (see §5 → Emotes) — rebindable; on a gamepad and on a tablet it is in the action list |
| **F10** | **HUD off / on** — hides the whole display for a clean view or a screenshot; a short note names the key that brings it back. VEGA waits too, with her task, her lines and her voice, until the display is back; the frame around the block you aim at and the preview of a held block go as well. Menus you open and questions that need an answer stay — rebindable |
| **F4** | **Test Pilot task** — while you work on a playtest task: opens the task with all its steps, and the same key (or Esc) takes you straight back into the game; in an editor it opens and folds the task's list (see *Test Pilot*). Does nothing without a task — rebindable; on a gamepad use the **Test Pilot** row of the pause menu |
| **I** | Toggle **thermal vision** while looking through the thermal binoculars (see §5 → Binoculars) |
| **N** | Advance the current **VEGA** dialogue line (also fast-completes the typewriter; also opens the folded VEGA tab) — rebindable; gamepad **View** (Back), touch **NEXT ▶** |
| **Tab** | Open / close the on-board console (Inventory, Crafting, Blueprints, Ship, Map, Logbook, Knowledge, Me); also closes full-screen menu screens such as the Codex |
| **M** | Toggle the world map (top-down planet view: drag to move it, turn the wheel to zoom, click to set a waypoint) — rebindable; touch **MAP** |
| **Enter** | Open the chat — it opens at the bottom left, where its lines show, above VEGA (Enter sends, Esc closes; after a `/` command it stays open — see §7 → Chat) |
| **J** | Hide / show the chat scrollback for this session (rebindable; see also Settings → Display & HUD → Chat display) |
| **Caps Lock** (hold) | Push-to-talk voice (if the server enabled voice; needs a **worn** radio; key is configurable — see §7 → Voice chat) |
| **Esc** | Close the current screen; if no game screen is open, open the pause menu (Resume · Settings · **Back to my ship** while on foot · Quit) |

Interaction reach is ~6 m (extended by reach equipment). A few rare tools mine or pump from farther away; their description
says so. Building, doors and crates keep the normal reach, and such a
tool does not dig through a door that stands farther away.

**The third-person view.** *Settings → Accessibility → Third-person view* chooses where the camera sits when you see
your own figure (**V**): **High** (the default) looks down at you from above and behind and moves around you as you look
up and down, so your figure stays in the lower third of the screen and you see what lies ahead; **Behind** is the
camera close behind your head (the view before this setting); **Over the shoulder** looks past your right shoulder. In
every view you mine, build and use things as far in front of your figure as in first person. Under a low ceiling the
camera moves in close, and when it comes very close your own figure is hidden so it does not fill the screen. The
vehicles, the ship's outside view and the story scenes keep their own cameras.

**How moving feels.** Your suit answers quickly: it reaches full pace within a tenth of a second and stops just as
fast, so you stop on the block you meant. In the air and in water it turns a little more slowly. Two small helps
make jumping forgiving: for a blink after you walked off an edge, **Space still jumps**, and a press of Space just
before you land **jumps the moment you touch down**. Walking up a one-block step no longer jolts the view — your eyes
follow smoothly — and the thing in your hand trails a little when you look around and dips when you land. With
*Camera motion* switched off (Settings → Accessibility) the view stays as steady as before.

**Run and crouch as a switch.** *Settings → Accessibility → Keys* turns **Run** and **Crouch** into keys you press once
instead of holding. Running then ends when you stop walking forward; a jump stands a crouching player up again.
The crouch switch works **on the ground only**: in the air, in water and on a wall or a ladder the same key means
*down* as always, and pressing it there changes nothing about sneaking after you land.

### Gamepad / controller (experimental)

A connected controller works **alongside** keyboard + mouse — both stay live at once, so you can mix them
freely and neither locks the other out. The HUD control hint swaps to controller labels while a pad is the
device in hand. Mapping targets an **Xbox / XInput** pad on Windows (other pads may report different
buttons — retuning is tracked in issue #195):

| Control | Action |
|---|---|
| **Left stick** | Move |
| **Right stick** | Look |
| **RB** | Mine / attack (hold to keep mining); at the **Guardian core**: hold to breach it |
| **LB** | Place the selected hotbar block / use the held gadget (hold: reel in on the energy rope). With the **Resonance Blaster** in hand the melody bar is open and LB is also its "upper tones" button: a **short tap** of LB alone pushes, LB held together with the d-pad plays the tones 5–8 (the left trigger pushes too, if you switched the triggers on) |
| **D-pad ◄ ►** | Cycle hotbar slot |
| **D-pad ▲** | Open the chat (the on-screen keyboard, with the chat window above it) |
| **D-pad ▼** | Turn the building block you are holding |
| **(A)** | Jump (hold in air = jetpack, or glide while falling with a glider; with the rocket hang glider hold = up, let go = glide; in water = swim up, float at the surface; jump at a wall, push the stick towards it and hold (A) to hold on and climb — let go of (A) to slide down, **(B)** drops you off, see §5 → Climbing walls) |
| **(X)** | Use / board / interact — and **loot**: with nothing else to use in reach it empties the salvage capsule or the cache beside you (a storage crate you open by aiming at it) |
| **(Y)** | Toggle first / third-person camera (only that — it no longer jumps as well) |
| **R3** (click the right stick) | **Hotbar slot actions** on the selected slot (see §5) — stick navigates the menu, **(A)** picks, **(B)** closes |
| **L3** (click the left stick) | **While moving: run** — switches running on until you stop, the stamina runs out or you click again (see §5 → Running and stamina). **Standing still: Actions** — a list of everything you can do right now (rotate the held block, trade / dock with the player beside you, undock, back to my ship from a friend's ship, dock / undock / go over to the docked ship at the helm and on a spacewalk, loot / stash, repair, lamp and stealth (only while worn), thermal vision, feed a begging herd, deploy a station in EVA, leave / refuel the speeder, …); stick navigates, **(A)** picks, **(B)** closes |
| **View** (the two-rectangles button left of the Xbox logo; "Back" on a 360 pad, Share on PlayStation, − on Nintendo) | **VEGA: continue** — advance or dismiss the ship AI's line (the same as **N** on the keyboard); also opens the folded VEGA tab. The hints on screen show the symbol from the button: **⧉** |
| **Menu** (☰ — the three-lines button right of the Xbox logo; Unity and 360-era pads call it Start. The Xbox-logo button itself belongs to Windows' Game Bar and never reaches the game) | **Short press:** open / close the gameplay menu. **Hold it for half a second: the pause menu** (Resume / Settings / **Feedback** / Quit, the same dialog **Esc** opens on the keyboard; the gameplay menu's top strip has a button for it too); **(B)** resumes |

In menus, the left stick / d-pad navigates, **(A)** confirms and **(B)** goes back — that includes **every
tab of the gameplay menu** (Inventory, Crafting, Blueprints, Ship, Map, Missions, Character, …), the Codex, the
Arcade, the landing-pad chooser (pick a pad with the stick, **(A)** lands, **(B)** cancels), trade and
docking requests, the bandit demand, the blueprint / beacon / transporter windows, the bio lab, crystal devices,
a storage crate's filter, the train cab, an NPC interview, and both maps. **(B)**
also closes the gameplay menu itself and backs out of the main menu, Settings, the world picker, the feedback form and the
editors. The button that closes a window does nothing else: you neither jump nor duck when it was **(A)** or **(B)**. The right stick also steers the ship in flight; the d-pad cycles the **ship-systems bar**
(laser ↔ tractor beam) at the helm. At the helm **LB** is the **target lock** (tap = next target, hold =
let go) and **R3** locks the **nearest enemy** (again = the next nearest); *Target ahead* — lock the rock on
your nose — is in the **L3 Actions** list. See §3 → *Target lock*. At the helm **(A)** is the **barrel roll** and
**L3** — clicked while the left stick is pushed — the **boost** (with the stick at rest L3 opens the Actions list, the
same split as running on foot). Over a planet **(A)** and **(B)** are up and down and **LB** picks the next landing pad — see §3 →
*Flying over a planet*. Direct
hotbar number-key picks remain keyboard-only. Verbs without a
face button — everything in the **L3 Actions** list — can also be given their own button in Settings.

While a pad is in your hands every menu shows a **hint strip along its bottom edge** — "(A) choose · (B)
back", "type" when a text box is selected, and whatever else that screen offers — in the button names you
picked in *Settings → Controller*. The selected control wears a **cyan frame** and moving the cursor
clicks, long lists **scroll along with the cursor**, the **right stick** (or the d-pad) scrolls any page by hand — the credits, *What's new*, a story page — and in the gameplay menu **LB / RB** step through the
tabs (on the *Multiplayer* screen too). In the slot-action pie the stick walks the four wedges (up = Swap, left = Colour, right = Form, down =
Close). A **value with arrows** (`‹ Medium ›`) or a −/+ number changes with **left / right** while it is selected. When a
question or dialog opens, the cursor jumps into it (a "delete?" question starts on *Cancel*) and comes back to where you
were when it closes. **(B)** always closes the topmost layer first — a dialog, the world options, the New-world form, the
Codex page (back to the console) — and only then leaves the screen.

**Typing without a keyboard.** Move to a text box and press **(A)**: an on-screen keyboard opens, and you
pick letters with the stick and **(A)**. **ABC/abc** switches upper and lower case, **?123** shows the
punctuation page, **(X)** deletes the last letter, **Menu (☰)** is done and **(B)** cancels. Password fields
show bullets instead of letters, number fields accept only digits, and when you are done the focus lands
back on the box you came from. It works
everywhere text is asked for — the world name, a server address, a beacon or blueprint label, the chat —
so a whole session really can be played with nothing but a controller. (On a tablet the device's own
keyboard opens instead; nothing changes there.)

**Aiming carefully.** Holding **LB** or **RB** — the place and mine buttons — slows the right stick to half
speed, so lining a block up is easier without changing your normal look speed.

**Editors on a controller.** The Ship Editor, the Station / Village editor and the pixel (face/paint) editor have two
modes, and
**Menu (☰)** swaps between them: the side panels (stick walks them, **(A)** picks) and the work surface. In
the Ship and Station / Village editors' surface mode the left stick flies, the right stick looks, **LB/RB** drop and rise,
**L3** flies faster, the d-pad steps through the palette, **(A)** places, **(X)** removes and **(Y)** turns
the block — a crosshair in the middle of the screen shows where it will land. In the pixel editor the stick
moves a cell cursor, **(A)** paints, **(X)** erases and **(Y)** picks up a colour. **(B)** returns to the
panels and never leaves the editor (that is the header's **Back**); the right end of the status bar always says which
controls are live. The form, tool, shape, item & recipe and material editors are driven the same way; their `‹ value ›`
fields change with left / right.

**Crystal Net on a pad:** **(X)** on a crystal switch flips it, on a button presses it, on a lift stop calls the
lift (where the platform already waits, and on the platform itself, it opens the floor picker), and on a device with
settings opens its menu (a picture grid or a list — navigate with the stick / d-pad, **(A)** picks, **(B)**
closes). Step plates, sensors and the Device Eye need nothing pressed.

**Controller settings.** *Settings → Controller* has the pad's own rows: the **stick dead zone** (raise it
if a worn stick drifts on its own), separate **look speeds left/right and up/down** as a multiplier on your
normal sensitivity, **invert up/down for the pad only**, **mine and place on the triggers** (extra to
LB/RB: the **right** trigger mines, the **left** one places — switch it off again if your controller mines by itself, which
some pads do because they report their triggers differently), the **button names** shown in hints (Xbox, PlayStation or Nintendo — the
buttons themselves do not change, only what we call them), and a **vibration** switch: with it on, the controller
rumbles when you are hit, fire your own weapon or swing, something explodes nearby, your ship is hit or jumps through
hyperspace, you land hard, and a block you mine breaks — and as long as your ship dives through an atmosphere or flies through bad
weather over a planet. It only rumbles while you are playing on the controller and the
game window has the focus, never in a menu, and it stops at once when you die or leave the world. It is separate from the
camera-motion comfort switch. Vibration works on Windows (also in the Windows build on Linux via Proton) with Xbox-style
controllers; in the browser and in the native Linux build it is not available, and the row says so. The controls lines at the bottom of the HUD — on foot, in flight and
on a spacewalk — follow these settings: they use the chosen button names (a PlayStation pad reads "R1 fire ·
(Square) land/dock"), show your rebound buttons, and add the triggers to mine, place and fire once you switch
them on. A control you leave without a pad button simply drops out of the flight and spacewalk lines. Walking
with the keyboard while a pad is plugged in keeps the keyboard hints.

**If the hotbar changes by itself:** a worn d-pad that no longer springs back stops after one round through the nine slots
and works again once it is released. If it goes on, another program is probably turning the controller into a mouse — in
Steam that is the *desktop layout*; close Steam or switch that layout off. A feedback report sent at that moment tells us
which of the two it was.

**Rebinding:** every control row in **Settings** has two buttons — the keyboard key and the pad button.
Tap the pad button and press any controller button to rebind it (actions marked **—** have no pad button
by default but can be given one). *Reset controls* restores both keyboard and pad defaults. The **Menus**
group at the bottom (close/back, open the menu) shows its keyboard keys greyed out: **Esc** and **Tab**
stay fixed so nobody can bind away the key that leaves a window — the pad buttons **(B)** and **Menu**
are rebindable as usual. The hints on screen name **your** key: the controls lines at the bottom (on foot,
flying, in EVA), prompts like "G: loot" or "Launch (E)", the crate buttons and the server's messages follow
your rebinding, and on a pad they name the pad button — or **LS** (the Actions list) for a verb without a
button of its own. So do the item, block and blueprint descriptions (in the crafting, inventory and Blueprints
panes and the Codex lists): "Press E on it" names your use key, "Use RMB to magnify" reads "Use LB …" on a pad and
"Use PLACE …" on a tablet. The Codex's guide articles do the same ("press E", "hold Space", "the planet map (M)").

### Touch controls (experimental — tablet / touch browser)

On a touch device (tablet, or a touch-capable browser) on-screen controls appear automatically, and every
hint names the on-screen button from your first tap on. The buttons swap with what you're doing (during a
cutscene they step aside — tap its **Skip** button to leave it, or the **Continue** button on VEGA's line):

| On-screen control | Action |
|---|---|
| **Left stick** (bottom-left) | Move / thrust / steer |
| **Drag** anywhere on the right | Look / steer the ship — a clear swipe that starts on a button (JUMP, MINE, FIRE, …) turns the view too while the button stays pressed, so you can hold MINE and sweep along a wall. Only the buttons act: touching the stick or the free screen never mines, places or fires |
| **Tap a hotbar slot** | Select it — on foot and on a spacewalk. A swipe that starts on the bar still turns the view; while the melody bar is open, its tones take the taps |
| **◄ ►** (beside the hotbar — above or below it, depending on the screen) | Cycle hotbar slot (ship-systems bar — laser ↔ tractor beam — at the helm) |
| **…** (beside ►) | **Hotbar slot actions** on the selected slot (see §5); shown only when the menu can open |
| **ACT** (beside ◄) | **Actions** — a list of everything you can do right now: rotate the held block, trade / dock with the player beside you, undock, back to my ship from a friend's ship, dock / undock / go over to the docked ship at the helm and on a spacewalk, loot / stash, repair a wreck, lamp, thermal vision, deploy a station in EVA, leave / refuel the speeder, … Tap an entry to do it. Shown only when something applies. A hint on screen that reads "ACT: undock" or "Store all materials (ACT)" means: find it in this list |
| **NEXT ▶** (top-centre) | **VEGA: continue** — advance or dismiss the ship AI's line; also opens the folded VEGA tab; shown only while a line is up |
| **≡** (top-right) | Open / close the gameplay menu |
| *On foot:* **JUMP · MINE (hold) · PLACE · USE · DOWN · CHAT · VIEW · MAP** | Jump (at a wall, with the stick pushed towards it: hold JUMP to hold on and climb, let go of it to slide down) · mine · place · use/board · descend (on a wall: drop off) · open chat · camera · planet map |
| *On foot:* **RUN** (above the stick) | Tap it while you move to **run**; it stays on (lit) until you stop, the stamina runs out or you tap it again (see §5 → Running and stamina) |
| *On foot, when it applies:* **ROTATE · ATTACK · FEED** | Rotate the held block's placement (appears while a rotatable block is selected) · swing / fire the held weapon (hold on the Guardian core to breach it) · throw one piece of the held food to a begging herd (appears while you hold food and an animal begs nearby) |
| *Flying in space:* **FIRE (hold) · LAND · SHIP · AUTO · TARGET · MAP · VIEW · USE · BOOST · ROLL** | Fire · land back on the world you started from · walk the ship · autopilot · target lock (tap = next target, long press = let go; "nearest enemy" and "target ahead" are in **ACT**) · system chart · camera · dock / land on the planet in front of you · boost (tap = on, it glows; it ends when the charge is empty, you stop or you tap again) · barrel roll |
| *Flying over a planet:* **LAND · PADS · TARGET · UP (hold) · DOWN (hold) · BOOST · VIEW · MAP** | Land here · list of the landing pads · next landing pad · rise · sink · faster (tap = on, it glows; tap again = off) · camera · planet map |
| *EVA (spacewalk):* **FIRE (hold) · PLACE · DEPLOY · VIEW · USE · UP · DOWN** | Mine · place the selected block · deploy a station core · camera · board · float up/down |
| *Speeder:* **BOOST (hold) · JUMP · EXIT · FUEL** | Boost · hop · dismount · refuel |

**Crystal Net on touch:** **USE** while looking at a crystal switch flips it, at a button presses it, at a lift
stop calls the lift (where the platform already waits, and on the platform itself, it opens the floor picker), and at a
device with settings opens its menu (tap a picture or a list entry; **Close** or ≡ leaves it). Step plates,
sensors and the Device Eye need no button at all.

Menus are tapped directly. Text entry (your name, chat): on a native tablet the on-screen keyboard opens
by itself; in a tablet **browser** a small input prompt opens instead. On a desktop or a desktop browser
nothing changes — controls stay keyboard + mouse (or a gamepad).

---

## 3. Space-flight controls

Enter space by launching the ship; on foot you board/leave via the cockpit. On a landed ship, **E at the
cockpit asks "Where do you want to fly?"**:

- **Into orbit** (**E** or **Enter**) launches into space.
- **Fly yourself** takes off and stays over the planet: you steer (see *Flying over a planet* below).
- **Not yet — map** opens the map.

On a controller **(A)** presses the chosen button and **(B)** closes the question. Where flying over planets is not possible the
question is "Launch into space?" with **Into orbit** and **Not yet — map**. The Map tab has its own **Launch into space** button.

**How the ship flies.** The ship has a little weight: it takes a moment to reach full speed and coasts to a stop when
you let go, it leans into a turn, and the outside camera follows it softly instead of being bolted to it. It is still
an easy, arcade ship — it never drifts on forever, and it slides along a station's hull instead of sticking to it. With
*Camera motion* off the camera is rigid again.

**Two manoeuvres** (every ship has them from the start; two small bars above the speed readout show when they are
ready and name their control for the device in your hands — "BOOST  Shift", "ROLL  (A)"):

- **Barrel roll** — **Space** (pad **(A)**, touch **ROLL**). The ship spins once about its nose and slides a few
  metres sideways — to the side you are steering (A / D, the stick), otherwise to the right. While it rolls, **every
  enemy shot misses** (see §5 → *Space flight & combat*). Then it needs a few seconds before the next roll: a nimble
  ship rolls about every 2 seconds, the starter ship every 4, a heavy one every 8. The outside camera stays level, so
  the view does not spin with the ship.
- **Boost** — hold **Left Shift** while you fly (pad: click the **left stick** while it is pushed; touch: tap **BOOST**
  — both switch it on until the charge is empty, you stop, or you press again). The ship flies about 1.7 times as
  fast while the **orange bar** lasts (about 3 seconds on the starter ship), then the bar refills by itself in a few
  seconds. A boost needs at least a quarter of the bar to start, and the autopilot never boosts. While it burns, the
  engine flame turns hot orange like the bar, the view widens and the stars streak past.

**Lift-off, landing and docking play as one continuous scene** — no loading screen in between:

- **Lift-off:** the camera steps out of the cockpit and watches your ship fire its engines, kick up dust in the colour of
  the ground, rise, lift its nose and climb away with a boom into the clouds. Above them the sky fades from the
  planet's colour to black and the stars come out, then you have the controls.
- **Landing on a pad from space:** the camera flies with your ship as it turns belly-first and dives at the planet. In an
  atmosphere a glowing shock front builds in front of the hull, plasma streams off it like a comet's tail and the view shakes.
  The thicker the air, the longer the dive and the harder it shakes; a moon without air is quick and calm. Then
  the ship punches into the cloud layer (on an airless moon or asteroid: the glare of the braking engines). The clouds
  stay closed exactly as long as the new world needs to load and show its name — then they part over your ship
  sinking onto its pad on its engine fire, a thump and a cloud of dust, and the camera glides back into your eyes.
  The dive starts the moment you pick a pad (#3152) — the new world loads behind the clouds meanwhile. If the server
  turns the landing down (the pad was taken or built over in the meantime), the clouds open again and you are back at
  the helm where you picked the pad, with the reason on screen.
- **Ship between buildings** (#3258): if your pad stands in a hall, a courtyard or next to a high wall, the camera
  looks for a spot that can see your ship — beside it, over the rooftops or high up like a crane — and never ends up
  inside a wall. Whatever no spot can see plays from your **cockpit**: the camera sits behind the helm and looks out
  through the windows while the ship sinks onto its pad (or lifts off) — and switches outside or back to your eyes at
  the right moment, with a quick blink where the way would go through a wall.
- **The landing map opens at once** (#3151): until the server has sent the pads it shows a spinner and "Reading landing
  pads…". On your first approach to a world its pads are searched first, which can take a few seconds; later visits are
  quick.
- During the landing and the lift-off the flight HUD (target and scanner frames) and your suit lamp step aside (#3153,
  #3154) — the lamp is lit again once you have the camera back.
- **Stations:** the camera watches your ship glide into the hangar along its guide lights, the **hangar doors** close
  and open again inside the station. Undocking closes the doors in the station and opens them on your ship sliding out
  of the station's hangar.
- **Esc** (pad: **(B)**, touch: the *Skip* hint) skips the part on the ground. Screen shake and flashes follow the
  *Camera motion*, *Screen shake* and *Reduce flashes* settings.

While flying:

| Key / input | Action |
|---|---|
| **W / A / S / D** | Thrust forward / strafe / back |
| **Mouse** | Yaw + pitch (turn). Sensitivity scales with the ship's **handling** stat |
| **Left Shift** (hold) | **Boost** while the orange bar lasts (pad: click the **left stick** while it is pushed, touch: **BOOST**) |
| **Space** | **Barrel roll** to the side you steer, else to the right — enemy shots miss while it turns (pad **(A)**, touch **ROLL**) |
| **V** | Toggle cockpit / third-person camera (see *The view from the cockpit* below) |
| **Caps Lock** (hold) | Push-to-talk voice, as on foot (needs a **worn** radio; see §7 → Voice chat) |
| **W/A/S/D** | Fly through the **system** — every planet/moon is out there at its real position |
| **L** | Back to where you came from: opens the **landing map** of the world you launched from, wherever you are (touch **LAND**; on a pad in the **Actions** list). To land on the planet in front of you press **E** |
| **E** | **Land on the planet, moon or asteroid you have flown up to** — the line on screen reads "Press E to land on <name>" — which opens its **landing map** (see *The landing map* below). Or board a nearby space station (within range of its hull; the ship flies round to the station's hangar mouth and docks there before you board) — or, next to a **wormhole**, fly through it (see *Wormholes* below). **Docked with a friend** whose ship floats parked within 64 m (they walk inside it, or are out on a spacewalk): **go over** into their ship as a guest — "E: go over to Lena's ship" (whichever is nearest — the friend's ship, a station or a planet — takes **E**). While the friend sits at the helm the line reads "Lena is flying"; **E** then asks them to step inside, and they get a message saying so |
| **K** / **U** | **Dock** with the nearest other pilot within 64 m (never an NPC trader; they answer the usual docking request) / **undock**. Docked, the line under the crosshair reads "Docked with Lena · U: undock". Pad and touch: both are in the **Actions** list (L3 / ACT), together with *Go over to the docked ship* |
| **Last hotbar slot → hold the fire button** | The **ship scanner** (every ship has one): point the nose at a planet, moon, asteroid, station, wreck, life pod, anomaly, wormhole or machine and **hold the fire button** until the ring fills. See *Ship scanner* in §5 |
| **T** | **Target lock — next target** (pad **LB**, touch **TARGET**): attacking enemies first, then other enemies, then stations / wrecks / debris fields / life pods / anomalies / wormholes, then other pilots and traders. With a **mining laser** selected and nobody attacking, the three nearest asteroids or wreckage fragments in its reach come right after the enemies. **Hold T** (~½ s) to let the lock go. See *Target lock* below |
| **R** | **Nearest enemy** (pad **R3**, touch: in the **ACT** list) — press again for the next nearest |
| **Right mouse button** | **Target ahead** (pad: **L3 → Target ahead**, touch: **ACT → Target ahead**): lock what is under the crosshair — also asteroids, salvage and planets, which the cycle otherwise skips. Pointing at empty space lets the lock go |
| **F** | **Step inside your ship** while it floats: walk its cabin, build, sleep. The **helm** (**E** at the cockpit; the menu is on **Tab** as always) takes you back to the flight, and walking out through the **hatch** starts a spacewalk — either way the ship is exactly where you left it, pointing the same way, and a landing afterwards comes down on the world as usual. Other pilots keep seeing your ship meanwhile — engines off, its nameplate says *parked*. On the spacewalk, float up to your ship (a few metres from its hull) and press **E** to climb back in — that works next to a station too: a station only takes **E** when you look at it, or when your ship is out of reach (the prompt at the bottom always says which one **E** boards). Docked with a friend, their parked ship is the third choice: out of reach of your own hull, "E: board Lena's ship" takes you over as a guest (a station whose hull is nearer still wins). **K** and **U** dock and undock on a spacewalk as at the helm. Docking a station from a spacewalk and leaving it again puts you back beside your ship, where it floated |
| **P** | **Autopilot** (needs an `ai_core_mk2`+ module): flies to your nav waypoint if one is set, else the nearest station / landable body. It flies round the star and round asteroids on its way, but not round wreckage; any manual input takes the helm back |
| **M** | **System chart**: a top-down map of the current system — every planet shows its current weather as a small glyph (☁ ☂ ⚡ ❄ …). Click a body/station to target it or empty space for a free **nav waypoint** — it shows on the radar with a distance readout, and the autopilot flies to it. The ship holds position while the chart is open. Space distances (radar, chart) read in **km**; only on a spacewalk is the way back to your ship given in metres. The chart's **Hyperspace** tab (LB/RB on a pad) shows the whole galaxy as stars in their real colours: the ringed star is where you are, named stars are systems you have visited, a **?** is one you have never entered, lines are relay jump lanes. Click a star to read about it and — with a jump generator aboard or a lane — **hyperjump to it straight from the chart**. **Zoom:** the mouse wheel zooms in where the pointer is, dragging moves the map, and the **− / + / Centre / All** buttons in the chart's corner do the same with a pad or by touch; names that would cover each other wait until you zoom in. **Naming in flight:** the panel of a targeted planet or moon you have landed on, and of a star system you know, has **"Your own name — only you see it"** and the colour mark, just like **Tab → Map** |
| **Tab → Map** | Hyperspace **jump to another system** (needs a `jump_generator` module) — flying is within one system |

**The star.** The sun of every system is a real place: fly toward it and it grows from a bright disc into a huge glowing
ball. Come closer and you see its gas boil, bands that turn at different speeds, dark spots and big **gas storms** that
slowly spin. Every star has its own storms and its own colour. You cannot fly into it and it does not hurt you: shortly
before it your ship slows down by itself and then slides round it. A spacewalk works the same way, and the autopilot flies
round it on its own. When you take off from the planet nearest to its star, the sun fills about a third of your view from top
to bottom; from planets farther out it is smaller. Only from a rare moon right beside its star does it stay a bright disc in
the sky.

**The landing map** shows the planet's real terrain, the day/night band and — switchable with **☁ Weather: on/off**
(remembered) — its **live weather**, with drifting fronts marked "◀ front ▶". Every pad says the weather waiting there (e.g.
"⚡ Storm", "☀ Clear"), so you can pick a sunny pad. Once your story has started, it also shows the **signals of net fragments** you
have not read yet. Click a free pad (or its number key) to land; a base with **landing pads** shows one marker at its core — click it
to pick one of its pads (see *Landing pads at your base*); **Esc** cancels. Rather land somewhere else? **Fly yourself and land
anywhere** at the bottom takes you down without a pad (see *Flying over a planet*). The landing pads are very old: long ago, somebody
made the ground flat here for big ships.

### Flying over a planet

You can fly your ship right down into a planet, over its land, and set it down almost anywhere. There is no loading screen. **Your ship
cannot crash, and nothing can hurt you up there:** no enemies, no cold, no hunger, and the air does not run out. If you let go of everything,
the ship just hovers.

**Down from space**

There are two ways. The easy one: fly close to a planet, a moon or an asteroid, press **E** and choose **Fly yourself and land
anywhere** in the window with the landing pads. The other one needs no window:

1. Fly at it until a **ring** appears: *"Keep going: dive in"* — or, where there is no air, *"Keep going: fly down to the surface"*.
2. Keep **W** pushed for about three seconds. The ring fills up. (Only want to look closer? Then let go: the ring runs empty again.)

The air begins to glow, then clouds close around your ship (dust, where there is no air). When they open, the land lies below you — the
real land, with its weather, its towns and the other players.

Changed your mind? **Fly backwards** (**S**) while the glow is on and you are back in space. A world nobody has visited yet can take a
moment longer; VEGA then looks for a way through the clouds. If it does not work at all, you are simply back in orbit and
can try again.

**Flying**

| | Keyboard | Controller | Touch |
|---|---|---|---|
| Fly | **W A S D** | left stick | left stick |
| Steer | mouse | right stick | drag on the right |
| Up / down | **Space** / **C** | **(A)** / **(B)** (hold) | **UP** / **DOWN** (hold) |
| Faster | **Left Shift** (hold) | click the left stick (on / off) | **BOOST** (on / off) |
| Land | **E** | **(X)** | **LAND** |
| Next landing pad | **T** | **LB** | **TARGET** |
| List of the landing pads | **L** | Actions list | **PADS** |
| Outside view / cockpit | **V** | **(Y)** | **VIEW** |
| Planet map | **M** | Actions list | **MAP** |

The ship climbs over mountains by itself. Low above the ground it flies slowly, high up it is fast. Over small moons it always
flies slowly. In the browser and on a tablet it flies lower and slower, so that the land can keep up. At night and in fog a light shines on
the ground below you. You see the ships of the other players with their names, and they see yours.

**Landing where you like**

Fly low and slowly. An **outline** on the ground shows where your ship would stand, and a line says what happens:

| Outline | The line says | It means |
|---|---|---|
| full, green | *land here* | good ground |
| full, yellow, with four feet | *land here – the legs level it out* | a little uneven; your ship puts out **legs** of different length |
| broken, red, with a cross | a reason, such as *There is water here* | not here. Press the same key anyway: the ship flies to the next good spot by itself |
| dots | nothing yet | the ground is still being looked at |

Press **E** (controller **(X)**, touch **LAND**) and lean back: your ship lands by itself. To stop it, just steer, or press **Esc** (controller **(B)**).
While you fly too high or too fast for the outline, the same key leads to the nearest landing pad in sight. You cannot land on water, lava, trees, rocks or
buildings, on rails, in a city or in somebody else's base. **Landing pads are the exception:** fly low over a free one — also a landing field in a city — and
the outline lies on the pad. **E** then lands you there. When that pad is taken, the outline goes to a free one close by. If there is no good spot nearby, your ship flies to one of the
**old landing pads**. On a gas planet you always land on the landing decks.

Your ship stands on its **legs** and lets down a **ramp**, so you can always get out and back in — on open ground (over a deep drop with a ladder) and on
landing pads. On a pad it stands flat on the ground when there is no room for that: something built right over the hull, a wall right behind the
hatch, or when the ship has no door. Trees, water and snow leave the way out free. On open ground your ship is still there when you come back. Only when something gets in its way — say, somebody built there — does it move to a good spot nearby
or to a landing pad, and the game tells you.

**Landing on a pad:** signs in the sky show up to eight landing pads near you, and whether they are free, taken, locked or yours.
**T** picks one, **E** flies you there. Your base pads and
the spaceports you have found are in the list (**L**) too. A pad you fly to is kept free for you on the way.

**Up again**

- From the ground: **E** at the cockpit, then **Fly yourself**. Your ship lifts off by itself; after about three seconds you can steer, and
  if you do nothing it hovers above the place.
- Into space: keep climbing. High up the ring comes back — *"Keep climbing: into orbit"* — and fills while you hold **Space**, or fly at
  full speed with the nose up. You come out right above the place you left.
- **Travel** and **Hyperjump** on the star map work from the air too.

**How it feels.** Thick air glows for longer and shakes more, thin air is over quickly, and a moon without air is calm. In a storm
your ship rattles, sways a little and gets a bump now and then. That is only a feeling: it never pushes your ship off its way. If it is too
much for you, turn it down in the settings: **Camera motion** off, **Screen shake** lower, **Reduce flashes** on
(Settings → Accessibility), **Vibration** off (Settings → Controller).

**If something interrupts your flight**

- **You die** (an admin command, for example): your ship stands at its last place on this world, or on a landing pad if it has none, and you wake up
  aboard. A salvage capsule waits there too, not up in the sky.
- **You leave the game or lose the connection:** next time you wake up aboard your ship, on the ground.
- **The game is paused** (alone in your world): your ship stands still in the air and waits.
- **In the browser** the page asks before it closes while you are in a world, so a slip of the hand does not end your flight.

**Places on the map.** What you fly over appears on your planet map (**M**), and buildings appear as **question marks**. What they are you find
out on foot — see *World map* in §4.

On an older server, or on one that has switched space flight off, the ring does not appear and you land on the pads.

### The view from the cockpit

Press **V** in flight and you sit at the helm. You look out through your ship's **cockpit window**: two slanted struts at
the sides, a slim frame above and the dashboard below, in the colour you painted your hull (dark steel on an unpainted
ship). The middle of the view stays free for aiming.

- **The small displays show your ship:** how fast you fly, your **hull**, your **shield**, how much **boost** is left, and a
  small horizon that tells you whether your nose points up or down. When less than a quarter of the hull is left, its
  display turns **red**. A dash means that your ship does not have that part.
- The cockpit leans a little when you turn or speed up. With *Camera motion* off or *Reduced
  effects* on (Settings → Accessibility) it stands still.
- **F10** hides the HUD and switches the small displays dark; the cockpit itself stays, because it is part of your ship.
- **In a Guardian ship there is no pilot and no window.** You see what its AI sees: a red picture with fine lines, a
  slowly turning ring, columns of numbers, and brackets round the nearest ships, stations, wrecks and asteroids with
  their distance and how much hull they have left. Traders and your friends' ships get brackets too, with the distance
  only. Enemies are brighter. This display belongs to the HUD, so **F10**
  hides it.
- **In a jet with an open cockpit** (the Guard Fighter) you sit in the open: no window frame and no small displays, but the panel,
  the low windscreen and the nose of your own ship before you. Speed, hull and shield stand in the HUD as always. In third
  person, and for everyone else, your figure sits there in the space suit, with your colours, your face and your gear.
- On a spacewalk, while landing, taking off or docking, and in third person there is neither.
- You want nothing round your view? *Settings → Accessibility →* **Cockpit in first person** off.

### Target lock

A **lock** marks one target and keeps it marked while you fly. On screen, a frame sits on it with its name,
what it is and how far it is (in km, with ▲/▼ when it is well above or below you); for an enemy — and for a
rock while a mining laser is selected — a line says **In range** or **Too far — fly closer** for the weapon you
have selected. The frame's colour **and shape**
tell you what it is, so you never need the colour alone:

| Target | Colour | Frame | Arrow |
|---|---|---|---|
| **Enemy** (drone, saucer, cruiser, a raider that fights) | red | a diamond with **!** over it | filled, double (») |
| **Demands cargo** (a raider still talking) | orange | a hollow diamond | filled |
| **Neutral** (wreck, derelict station, giant ship wreck, asteroid, anomaly, wormhole, salvage, trader, planet) | white | square corners | hollow |
| **Friendly** (a station people live on, life pod, another pilot) | cyan | a ring | hollow |

A derelict station or a giant ship wreck reads **Wreck** under its name. The frame grows with the target but stops at a
modest size: a giant wreck or a station right in front of you keeps a frame round its middle instead of one across half
the screen.

When the target is **off screen — or behind you** — an **arrow** on a ring inside the screen points the
way, with the distance next to it; it pulses gently while that enemy is shooting at you (just bright with
*Reduce flashes*). Other enemies attacking you get a small **red tick** on the same ring (up to four), and
your **nav waypoint** from the chart (**M**) gets an **amber arrow** with its distance too.

- **What you can lock:** enemies and traders within your **radar** range (1 300 km, 3 000 km with a
  radar array) — what the radar shows, you can lock — stations, wrecks, life pods, anomalies, wormholes and
  **your friends** anywhere in the system, and everything while the Quantum scanner's system sweep lasts. A lock
  that drifts out of range shows **Target lost** and lets go after a moment.
- **Finding a friend:** another player is always lockable while you both fly in the same star system — the arrow
  points the way and shows the distance (a friend is only a navigation target; your weapons ignore the lock). A
  friend who took off from **another planet or moon** of the system appears as a **dimmer pink dot** on the radar,
  and their lock reads **Flying near …** with that body's name: land there and take off again to fly together.
- **Asteroids** are locked with *Target ahead* — and, with the asteroid breaker or the
  starter laser selected while nobody is attacking, the three nearest within that laser's reach are in the **T**
  cycle too.
- **By itself:** with nothing locked, the ship locks onto an enemy the moment it starts attacking — VEGA
  explains it the first time. It never swaps a lock you chose. After a kill the lock moves on to the next
  attacking enemy (or lets go).
- **Mining:** with nothing locked, your first shot at a rock (or the wreck) locks it — the frame shows its
  remaining hull and **In range** / **Too far — fly closer** for your mining laser. When the rock breaks, the
  lock moves on to the nearest rock your laser reaches (an attacking enemy always comes first), or lets go when
  there is none. With the tractor beam or the scanner selected, none of this happens.
- **The weapon helps:** with the **Auto-aim** world rule on, your laser prefers the locked target while it is
  in range and roughly in front of you (within about 40°). With Auto-aim off the lock only shows the way —
  you aim yourself. The aiming dot turns **red** while the locked enemy is in your sights. The tractor beam
  pulls a locked salvage drop, and the **scanner** reads a locked object in its range without careful aiming
  (a locked planet from anywhere) — as long as nothing else is right in front of your nose: what you point at
  is always scanned first.
- The lock lets go when you land, dock, step inside your ship, start a spacewalk or jump.

Ship classes differ in **speed** and **handling** (`data/ships.json`): e.g. the scout is fast, the Guard Fighter the most
agile ship you can build, the hauler slow and heavy. Hull + shield are shown on the HUD; shields recharge, hull does not.
Every flight starts with a full shield, so a ship on the ground shows it full too (a downed wreck has none).
Hosted/default servers allow free manual space flight so players can fly through a system without needing a
separate unlock; admins can still disable it through server world rules.

---

## 4. Menus & HUD

- **Where things are on screen (#3668):** your **status** (location, health, oxygen, energy, food — aboard also hull
  and shield, in flight too) is at the top left; **messages** pop up at the top centre, and while none is up a narrow
  **compass strip** there shows which way you look (*Settings → Display & HUD → Compass strip* switches it off; it does
  not show by touch); the round **compass and clock** (in
  space the **radar**) are at the top right, your **objectives** right under them and a **scan result**, the **planet
  card** or a **wreck to repair** under those. **VEGA** speaks from the bottom left, and the **chat** shows (and opens)
  right above her. The **hotbar** is at the bottom centre (in flight with the speed line above the systems bar) with the
  name of the thing in your hand above it, and a
  short line at the bottom right names **four keys** for what you are doing — when something only works right now
  (flying in a Creative world, turning a held block, the slot actions), it takes the last of the four places. The plain
  short line fades out after about a quarter of a minute and comes back when what you are doing changes.
  *Settings → Display & HUD → Controls line* switches it to the old full line of every key, or off. The centre of the
  screen stays free.
- **On-board console (Tab)** — eight tabs along the top: **Inventory**, **Crafting**, **Blueprints** (research),
  **Ship** (modules/build), **Map**, **Logbook** (*Missions · Journal · Achievements*), **Knowledge** (*Codex · Creatures ·
  DataQubes*) and **Me** (*Character · Photos · Alliances*); a tab with several pages shows them as a bar under the
  tabs. On a gamepad **LB/RB** switch tabs. **Pause** and **Close** are the two buttons at the top right; just left of
  them, on every tab, stand your **credits** (see §5 → Trade → *Vendors / market*). The console
  covers the game completely; your **current goal** has a place of its own in the top row, between the title and your credits,
  on every tab. A line VEGA says meanwhile
  shows above the console. The **Inventory** shows its pages (*Backpack · Suit · Cargo hold · Samples*) as a bar at the
  top; while no item is picked, the right column shows **your figure** — as on the *Me* tab, but **in the gear you
  wear**, and it changes the moment you put a piece on or take it off (2026-12) — and beside it a short **overview**
  (backpack and cargo fill, what you wear and what it gives you, your samples, your credits). On the **Suit** page the
  figure stays on top even while a worn piece is picked; its details follow below it. The *Me* tab keeps showing your
  figure without gear, so you see your skin. Inside the tabs: Missions,
  plus **Journal** (your **stories** — the basic training, VEGA's story and any other story of the world, see
  "The Journal" in §5 — then **VEGA's notes**, and a **Notes** category: up to 20 titled notes of your own,
  saved with your character — the buttons above the text make it **bold** (B), give it one of **eight colours** or
  make it **plain** again: select text first to style just that, or click without a selection to style what you type
  next; *Preview* shows the result. Behind the buttons are codes you may also type yourself: `§0`–`§f` colours a span,
  `§l` makes it bold, `§r` resets), **Creatures** (your tamed
  companions, see §5), **Alliances** (see §5), **Achievements** and **Photos**, with **Character** (your look, the people
  you know, and the in-world options — world rules, VEGA hints, tutorial, save; called "Settings" before) pinned far right.
  Graphics, sound, controls and language are not here but in **Settings** (main menu, or the pause menu). On a pad the menu opens with the **Menu (☰)** button — held down it opens the pause menu —, on a tablet with the **≡** button. The **Achievements** tab opens with a **Progress** block —
  research N of M blueprints, Codex discoveries (with a button straight into the Codex chapter, where every entry
  now names the planet and system it was first scanned on), story %, achievements done — and a **Journey** grid of your
  lifetime tallies (worlds visited, systems entered, blocks mined/placed, subjects scanned, missions …); the
  goals below run from the first blocks to the late game (thousands of blocks, dozens of worlds, every
  blueprint, your own station or ship, the Guardian finale). The left bar filters them: **All** (with the Progress
  block), **To do**, **Done**, and each **category** (Mining, Building, Crafting, Exploring, Survival, Research, Story,
  Festivals) with how many of it you have done ("Mining 1/8"); click an achievement to see its description, progress
  and **reward** on the right. The mining goals count **blocks**: grass, flowers, other plants and pumped liquids are not
  counted; leaves, logs, crystal groups and finger corals are. The crystal goal counts every block that gives crystals. When you reach a goal, a gold
  banner says what you did (*"Mine 10 blocks."*) and names the item reward that almost every goal pays
  (*"Reward: Pumpkin lantern ×4, Lantern ×6"*). If your pockets are full when you earn one, an orange **"Reward waiting —
  make room!"** banner names the reward and how many slots to free; as soon as there is room (drop, use or stash
  something, or board your ship when its cargo hold has space) the reward arrives by itself with the usual banner — no
  rejoining needed. The **Blueprints** tab
  header shows how much of the tree you have researched, which blueprint you could research next and your
  **knowledge points** and data fragments; its filter row has a **search box** and a **"Researchable now"** toggle (*Jetzt
  erforschbar*; it was "Enough knowledge" before) that keeps only the blueprints you can research right now —
  prerequisites done, enough knowledge **and** all research materials at hand, so every card left reads
  *Unlockable* (each card also shows *Knowledge have/need*). Within each tier the blueprints are listed A–Z. The
  **Crafting** list puts what you can craft right now on top, then the recipes that only lack materials, then the
  factory recipes with no terminal in reach, then the locked ones — each group **A–Z in your game language** (Ä next
  to A in German, not after Z); its **"Craftable now"** toggle (*Jetzt baubar*) keeps only the top group, which is
  then simply alphabetical. The **badge** on a card names the first thing in the way: *Blueprint missing*, *Only at a factory terminal*,
  materials, *Station out of reach*, *Backpack full* — or that you can make it now. The menu remembers the page, the filter and the
  folded groups of each tab while you play. In a blueprint's details the blueprints it builds on are buttons that take you there.
  Crafting/Blueprints/Ship are **location-bound**: Crafting to a station **block**
  (workbench, forge, …), Blueprints to your ship's **cockpit**, Ship to the **workshop module** aboard. The **gate row**
  above the list names the block you need (with its icon), how far away the nearest one is and in which
  direction; **Show** marks it on your compass, **Craft one →** jumps to its recipe when you don't own one yet.
  Hand recipes work anywhere.
- **Categories (Crafting, Blueprints, Ship, Inventory)** — one shared set of categories, grouped under
  **Equipment** (*Travel & Transport*, *Tools*, *Scan & Explore*, *Combat & Defense*, *Suit & Survival*),
  **Building & Base** (*Blocks & Walls*, *Lights & Decor*, *Furniture*, *Crystal Net*, *Workshop & Production*, *Base &
  Settlement*, *Garden & Animals*, *Storage & Cargo*, *Ship parts* — *Schiffsbauteile*, "Ship" before) and **Supplies**
  (*Food & Medicine*, *Parts & Raw Materials*); the Crafting tab keeps *Dye*, *Shape* and *Market* under **Extras**.
  The *Market* page lists no deals any more: buying and selling happen on the trade screen (see §5 → Trade), and where
  you can trade right now the page holds one button, **Open the trade screen** (aboard: your ship's console; beside a
  vendor: that vendor).
  *Ship parts* in the Crafting tab holds the blocks a ship is built from (core, helm, engine …); **ship modules** such
  as the jump generator are built in the **Ship** tab — the category says so at the top, with a **Go to the Ship tab**
  button. **A thing can be in several
  categories** — the jetpack is under *Travel & Transport* and *Suit & Survival*, the crystal lift under *Crystal Net*
  and *Travel & Transport* — so *Travel & Transport* lists every way to get around (boat, speeder, monorail, jetpack,
  glider, rocket hang glider, teleporters, lift, ships …) and *Crystal Net* everything its blueprints let you build. The **Blueprints** tab
  uses the same categories, the **Ship** tab lists the modules **by kind** under *Modules* (cargo, production,
  scanners, combat, travel …). Every **search box** also finds things by their category: "Crystal" lists the whole
  Crystal Net, "Transport" every vehicle. A search in the Crafting, Blueprints or Ship tab also looks in the other two:
  below the list, **Found in other tabs** names what it found there (*"In the Ship tab: Jump Generator →"*) — click
  one and that tab opens on it, with your search still typed in. A detail pane shows **Belongs to** with a button per
  category (it switches the list to that category).
- **Links between the tabs** — a blueprint's **Unlocks** lists every item, module and ship it opens as a button that
  jumps to its recipe, module or ship page (the next blueprints too); a recipe's, module's or ship's **Blueprint** line
  has a **Go to blueprint** button. An item's detail (Crafting, backpack, cargo hold) shows **Needed for**: what you can
  craft with it, the blueprints whose research costs it and the modules and ships built from it — each a button to
  that page.
- **Where do I find it?** An ingredient that comes from nature — ore, wood, water, berries, meat, honey — says so when you are short of
  it: how deep to dig where you stand (*Here: dig, from 6 blocks deep.*), or which worlds have it, and the easiest other
  ways to get it (rocks in space, traders, chests, wrecks …). An ore your first tools cannot break also names the tool
  (*You need: Titanium Drill.*), and a liquid like oil the **Fluid Pump**. **Water** and **salt** show both: what you make them from and where they are found. The
  item's own page has the same under **Where to find it**, with more worlds, every way and a button to the Codex. Very
  rare worlds are not given away: you only read that there are some. If your save is too old to have a material at all, the
  line says that too, so you do not search in vain.
- **Codex → Enemies** (#2971) — every kind of enemy, from space drones (and their **commanders**, #4449), Guardian UFOs (saucers of the old exploration
  network the Guardian core turned into hunters — not aliens, #3288), cruisers, raider ships and hunter shuttles to the scan
  drones (and the **commander scan drone**), Guardian robots (with a sword, with a laser, the **Boarding Guardian** with a
  jetpack), hunters (and the **legionary** with its spear), tank spiders and
  robbers on the ground, the **guard of the core**, the **Archive Guardian** of the old SPS places and, under a heading of their own, the **training Guardians** of the space stations: its
  **health**, **damage per second** (the tank spider's one burst instead, #3096; and the stronger kind's), from how far
  away it hits when it shoots, its **loot**, what it is and a tip how to beat it — every enemy from the start (#3031), each beside a
  **picture** of it (#3032, drawn by the game from the real model). One you have **met** — it came within a weapon's
  reach, on foot or in your ship — carries a green **✓ met**, and the head counts them. A first meeting says so
  (*First met: …*). The numbers are the game's own (`data/enemies.json`), so they are always right — in a **Hard Survival**
  world the page shows the higher damage the Guardians do there.
- **Codex and DataQubes screens** — use the top-right **Close** button, **Esc**, or **Tab** to return to play.
  **Back** (top left) returns from the full-screen screen to the console. The Codex lists its chapters on the left.

### Screen, 3D resolution and reading help (Settings)

- **Display & HUD** (desktop): **Resolution (fullscreen)** — the monitor's own or a smaller one, scaled up to the whole
  screen (a smaller one runs faster on a very sharp screen); **Monitor** — which screen the game uses; **Pause when the
  window loses focus** — opens the pause menu when you switch to another window (not while another menu, the chat,
  the death screen or a cutscene is up — the same moments in which Esc does not open it).
- **Graphics → 3D resolution** (desktop): draws the world at 50–100 % of the screen's resolution and sharpens it; the
  menus and the HUD stay crisp. Lower runs faster. On a slow graphics card the game may lower it by itself (see *Quality preset*); the
  row then shows both values, such as **100 % (automatic: 75 %)**, and as soon as you move it, it is yours.
- **Accessibility:** **Story text size** and a **dark box behind story text** for the cutscene and story lines (the
  size also applies to the speaker's box, the reading frame, banners and the credits; title cards keep theirs);
  **Colour vision** (*Standard · Red-green weakness · Blue-yellow weakness*) changes the signal colours for "good" and
  "caution" to a pair you can tell apart; **Run / Crouch: press once instead of holding** (see §2 — the crouch switch
  is for sneaking on the ground only: sinking, climbing down and getting up from a seat still follow the held key).
- **Controls → Gamepad → button names:** *Automatic* reads the connected pad's name and shows what it found (Xbox,
  PlayStation or Nintendo); the three fixed sets stay for a pad whose name says nothing.
- **Tooltips:** rest the mouse on an inventory slot and a small card names the item and says what it is for. On a
  gamepad the card follows the focus; on a tablet a long press shows it. (Inventory slots only for now.)
- **Buttons answer visibly:** a button gives a little while you hold it down, and its outline lights up for a moment
  when the click counts — with the mouse, a gamepad or a finger. With *Reduced effects* only the colour changes.
- **Windows close softly:** a window fades out instead of vanishing. With *Reduced effects* it closes at once.

### Quality preset (Settings → Graphics)

- **Potato · Low · Medium · High** — how much the graphics may cost. On the desktop client you can pick any of them at
  any time. **In the browser only Potato and Low are offered** (the row toggles between the two): a browser tab shares
  a weak graphics chip with the page, and a higher preset saved earlier is lowered to Low when the game loads. The
  browser's main menu says so in a small card under its buttons (**Even prettier on desktop**), whose link opens the
  game website with the desktop downloads.
- **Automatic on a new install:** the game picks the preset itself until you choose one by hand. The desktop client
  starts on **Medium**, the browser and tablets on **Low**. Each start it watches how smoothly the menu runs and moves
  one step at most: down when even the menu struggles, up to **Medium** when there is room (in the browser never
  above Low). **High** comes only after
  the game has measured about half a minute of real play on Medium with room to spare. It then switches at the **next start**,
  never while you play. A laptop running on battery does not step up.
- **Medium on a slow graphics card:** if that half minute of play on Medium was too slow, the game keeps Medium and draws the 3D world with
  a little fewer pixels from the **next start** on (85, 75 or 65 %); menus and texts stay sharp. When there is room again, it goes back up. It
  does so only while the game chose the preset itself and you have not touched **3D resolution**.
- **Your choice wins:** once you pick a preset yourself, the game never changes it again. A game you already had keeps
  the preset it had before this update.
- **When the world runs slowly** (well under 25 frames per second for half a minute), a short note says that a lower 3D resolution, a lower
  preset or a shorter view distance helps. It shows once per session and changes nothing by itself.

### View distance and far view (Settings → Graphics)

- **View distance (chunks, 1–16)** — how far the real, walkable world streams around you. It costs the most:
  every step up loads many more chunks. It takes effect the next time a world starts.
- **Far view (Off · 512 · 1024 blocks, and 2048 on High)** — a lightweight low-detail horizon *beyond* the streamed
  chunks: mountains, valleys, seas and lava seas out to the chosen distance (a frozen sea, pond or river as ice, and cold
  land under its snow and ice, as the chunks show it), plus cities, settlements, ruins and player builds as they
  stand. You cannot walk or mine it; as you get closer, the real chunks replace it. It applies at once, even from the
  pause menu. Defaults: **1024** on the desktop client, **512** in the browser and on tablets. The **2048** step is
  offered on the desktop client with the **High** preset; on a lower preset it shows 1024 but keeps your choice for the
  next switch to High. Smaller worlds cap it at what fits around them, and on an older server builds show only out to
  about 1 km. While you fly over a planet you always see at least **512** blocks far, whatever is set here, and the land sinks
  behind a horizon as if the world were round.
- With the far view on, the haze reaches farther: worlds with thin air show a long, clear horizon, airless moons are
  sharp almost to the edge, dense atmospheres still close in — and fog, sandstorms and ash storms still pull the view in hard.

### Effects you can read (and the comfort settings for them)

- **Every tool and weapon looks like itself.**
  - The scrap pistol fires a glowing brass slug.
  - The gauss pistol charges and leaves rings along its rail.
  - The laser draws a red beam with a glowing hot spot; the atom blaster's beam is green.
  - The Guardian laser's held beam is a thicker, pulsing blue line that stays on while you hold the fire button, with a glow and
    sparks where it lands.
  - The plasma blaster throws a wobbling violet ball that lights up a cave as it flies.
  - The energy bow has a glowing violet string of energy; while you draw it, an arrow of light forms on the string, and
    the arrow flies in a gentle arc with a trail of sparks — small after a tap, big and bright after a full draw.
  - Blades sweep a slash ribbon.
  - The shock gloves send a cyan ring of pushed air out between your palms; the energy gloves crackle with gold
    sparks at the punching fist.
  - Every rifle shoots like its pistol, with a slightly deeper sound.
  - Shots leave the barrel of the gun you hold.
- **Hits and defeats.**
  - A creature or robot you hit flashes white.
  - Little stars circle over a creature or bandit the shock gloves made dizzy; a dizzy robot fizzes with sparks.
  - When something hurts you, a red marker around the crosshair points toward the creature, robot or bandit that
    hit you, and it follows that attacker as it moves. A small red arrow beside the marker shows when the attacker
    is clearly above you (a flier overhead) or below you. The attacker itself blinks red for a moment. Damage
    with no attacker (lava, hunger, no air) points the marker at the closest threat instead, if there is one.
  - A creature that bites you lunges at you and makes its attack sound, whether it is right next to you or a few
    blocks away. Big creatures reach further.
  - Damage shows as red at the edge of the screen, as strong as the share of your health it took. Steady small
    damage (a scan drone, a bite, lava) pulses the edge about twice a second. Only a real hit — 5 % of your health
    or more — flashes the whole screen red and gives the view a light shake.
  - Beaten creatures break apart into sparkles, robots fall to parts, and bandits beam away.
- **Mining.**
  - A thin, softly shimmering blue frame marks the block you aim at — exactly the one a click would mine or fill — and
    turns orange while you mine it. *Reduce flashes* or *Reduced effects* keep it still.
  - Cracks spread over the block as it weakens.
  - Chips with a bit of the block's own texture fly off the face you work.
  - The block splits into little cubes that show its texture — small pieces for a plant, a crystal, a torch or a
    lantern, full-size ones for earth and stone; pieces of a glowing block still glow — and the resource flies to you as
    a glowing gem. Where you picked a plant that grows back, a small version of it grows in its place.
  - Each drill has its own sparks; the mining beam is a real beam that makes the block glow white-hot.
- **Scanning.**
  - The terrain scanner sends a wave rolling over the ground. Ores light up as glowing ghost cubes *through the
    rock* when the wave reaches them.
  - The hand scanner draws a holographic box around its target.
  - The binoculars show the distance to what you look at.
- **In flight.**
  - Each ship weapon has its own look.
  - Your shield appears as a hexagon bubble where it is hit, and shatters when it breaks.
  - A damaged ship smokes, and destroyed enemies and asteroids burst apart.
  - Space dust streaks past with your speed.
  - The hyperjump is a tunnel of light.
  - Landing and diving into a planet build a glow of heat around the ship; bad weather shakes a ship that flies over a planet.
- **Other players** see your shots, swings, drilling and scans, and you see theirs. Their arm really swings (a
  blade's chop, a punch, both arms for the shock gloves) and you hear the swing where they stand. Gadgets (medkit,
  stasis, blaster, terrain scanner) only show their effect once the game has accepted the use.
- **Accessibility settings:**
  - **Settings → Accessibility → Screen shake** (0–100 %) sets how hard hits, weapon kicks, explosions, a dive through an atmosphere and a storm rattle the view.
    **Settings → Accessibility → Camera motion** off still stops all of it.
  - **Settings → Accessibility → Reduce flashes** turns big full-screen flashes into a soft wash, for light-sensitive eyes; the glow
    of a dive then stays weak and even.
    That includes lightning in a storm (the screen and the landscape only brighten softly), and flickering lamps —
    the red emergency light of a badly damaged ship, engine and wormhole light — glow steadily instead. A star shows no
    eruptions.
  - **Settings → Accessibility → Reduced effects** draws fewer particles and calmer screen effects; it applies at once,
    also from the pause menu. A star's surface moves calmly then, without eruptions, arcs and wisps of gas.
  - **Mute alarm sirens** (Settings → Audio) silences the Crystal Net sirens and your ship's hull alarm.
  - **Settings → Accessibility → Story text: wait for me** (on by default): the texts of story scenes wait until you turn the
    page — **N** (pad **Back**), the **Continue** button, or a tap on the text box. Off, they turn the page by themselves
    after a reading time — and **N** (or a tap on the text) still skips ahead to the next page. Either way, once you have
    read a scene's text, the picture moves on about a second later instead of making you wait. Titles always run on
    their own.
  - Lower graphics presets use fewer particles automatically.

### Atmosphere effects (Settings → Graphics → Atmosphere effects)

The air and the weather leave their mark on the world (atmosphere package, October 2026):

- **Mist in the valleys** gathers in the low ground around dawn and dusk and in fog weather, and burns off toward
  noon; looking toward a low sun, the haze glows golden. Caves and interiors stay clear. Every world has a mist of
  its own: how much of it there is, how often fog weather comes, how torn it is and its colour — many worlds have
  white mist, others a yellow, green, blue, pink or violet one, and **fog weather** takes that colour too (a pink-mist
  world gets a pink fog). Two worlds of the same kind can differ. **Gas
  giants are never clear**: a dense amber, rose, lilac or teal haze hangs over the gas sea all day and in every weather,
  swelling and thinning slowly, and the view always stays short.
- **Fog wisps drifting in the wind**: the mist is not one even blanket — it lies in banks with clear gaps between
  them that drift and change with the wind.
- **Cloud fog on high peaks**: when the weather brings clouds, rain or fog, the clouds hang at a height of their own
  above the land. Climb a summit or a tower, or ride the lift up into them, and the view closes in to a few dozen
  metres of white (you can always see what is right around you). Above the clouds a **sea of clouds** lies below
  you (Medium and up, not in the browser). On clear days the summits stand in the sun. The low clouds overhead fade
  away as you climb into them.
- **Fog banks in the air**: at dawn, at dusk and in fog weather, soft fog banks hang over the valleys and drift with
  the wind (Low and up; not on Potato or in the browser).
- **Smoke and steam** look like smoke now: soft, billowing puffs lit by the sun, that fray at the edges as they
  fade (campfires, vents, volcanoes). **Geyser vents** steam all the time and erupt now and then at random —
  water vents throw up spray that falls back, volcanic vents dark ash and glowing embers. **Volcanoes** with a lava
  crater smoke steadily, so you can spot them from far away.
- **Cloud shadows** drift over the land with the wind.
- **Eyes adapt to the dark**: a cave starts dark and gets a little easier to see in over about five seconds (it stays
  dark — see *Caves and nights are dark* below); stepping back into daylight dazzles for a moment. Nothing flashes —
  it is a slow ramp.
- **Real flames**: fire is no longer a glowing cube. A burning bush or meadow burns over a bed of embers, a burning tree
  crown stays visible as charred leaves, a burning saguaro or giant mushroom as charcoal with glowing cracks, and the
  flames on them move — they rise, tear into tongues at the tip and sway. A spreading fire throws sparks and dark smoke
  and lights its surroundings with a flickering glow; when a block has burned down to ash the last sparks fly, and where
  water or rain puts a fire out a puff of steam rises. Torches, lanterns and campfires carry the same moving flame; a
  dyed torch or lantern burns in its colour. On every preset and in the browser — the higher presets draw more flames at
  once and add small flames that tear off and rise; Potato and the browser draw fewer and simpler ones. If you painted
  your own fire, torch, lantern or campfire texture, that block keeps exactly your picture.
- **Flickering torchlight**: the light of torches, campfires and lanterns breathes; lamps and crystals stay steady.
- **Wind in leaves and grass**: crowns, plants and grass tufts sway — gently on a calm day, hard in a storm. Plants
  out of the wind — in caves, indoors and under a roof or a thick canopy — only stir in a faint draught. Kelp,
  seagrass and other plants under water keep swaying with the current. Torches and lanterns never sway.
- **Glowing plants breathe**: glowing mushrooms and plants slowly brighten and dim, one breath every few seconds, so a
  glowing forest moves like a slow wave at night. Crystals, ores and machines stay steady; **Reduce flashes** holds
  the plants steady too.
- **Wet ground and snow caps**: rain darkens and glosses the open ground and dries again over minutes; snowfall caps
  the upward faces (roofs too) and the snow melts when it warms up. The block shows through the snow a little, so you can
  still tell planks from stone, and snow does not glare in bright light. Under a roof — in your house, under an
  overhang — the floor stays dry. The weather next to the temperature in the HUD names what actually falls: a
  rainy sky on a freezing world reads **Snow** (or Sleet, Hail; Sandstorm on a dry desert world, Ash fall on a lava
  world). Sandy island worlds — the archipelago and the coral and rainbow seas — get ordinary rain.
- **Wind-blown grit**: a **gale** (〰 in the HUD) and a sandstorm drive thin streaks of grit along the wind — the same
  way the grass sways and the clouds drift. The grit takes the colour of the world's ground (white spindrift on
  frozen worlds, reddish dust on the red deserts) and darkens at night. The clouds pick up speed and thicken or
  thin out over a few seconds when the weather changes, instead of jumping.
- **Rain splashes** where drops meet the ground near you. On Medium and High (Windows and Linux) snow falls as flakes with arms,
  hail as cut grains of ice, ash as small grey and black crumbs, rain as slim long streaks, and a splash throws droplets and a ring (faint on land); on
  the other settings and in the browser they are soft drops and flakes. Nothing falls
  through a roof or a ceiling, however thin it is — not even a meteor shower.
- **Drops on your visor**: out in the open, beads of water gather and run down your visor in **rain** and **sleet**,
  thinner in a **drizzle**, and green in **acid rain**; they dry off when it stops. Snow, hail, ash and sand leave none.
  The rain streaks and the lightning grow with your screen's resolution, so they look the same on a very sharp screen.
- **Shooting stars** cross the night sky now and then (often in a meteor shower); very rarely a distant ship blinks by.
- **Underwater haze and light patterns**: under water the view closes in to a few metres in the water's colour,
  sunlight dances on the sea floor, and bubbles rise past your visor. All of it — and the water's tint over the screen —
  follows the camera: while it is above the water (floating with your head out, or the third-person camera behind you)
  you see the world as it is; only once the camera itself is under water does the view turn blue. Look up while you dive:
  overhead you see the sky through a round window in the surface, and farther out the surface shows only the water's own
  colour (Medium and up).
- **Light shafts** reach into cave mouths, pits and canopy gaps when you stand in the shade and the sun is up.
- **Lava and crystals light caves**: lava, crystal blocks and the glowing flora cast a quiet light of their own — a
  lava lake glows at its shores, a crystal cavern in its colours. (The light index is built as chunks load, so
  switching this applies as the world streams in.)
- **Soft particles**: dust, mist and smoke no longer cut a hard line into the ground (Medium and up).
- **Soft distance** (only on worlds with air): far away, inside the haze, the block textures soften a little toward
  their colour, so the distant landscape stops flickering when you move. On **High** (not in the browser) the
  far landscape beyond the loaded blocks also gets a very slight blur — the mountains read as far away; the blocks
  around you are never blurred. Both follow the world's clear-weather view, so a storm, the night or fog still haze the
  view in but do not smear your buildings closer by. **Settings → Graphics → Soft distance** switches **both** off (your
  far view looks as it did before 2026.11.16); the blur is also off with **Reduced effects**. Both are barely noticeable
  on purpose. Shapes stay sharp, so you still spot a village or
  an animal far away, and the sky, the sun, the stars and the moons and planets above you always stay sharp.
  Airless moons, asteroids and the crystal world stay sharp to the horizon; on Medium and High their far ground
  fades into a thin glow there.

The row **Atmosphere effects** sets them all at once — **Off**, **Some** (the cheap ones, what the browser's Low
preset also gets), **All** — or **Custom**, which opens one switch per effect (**Soft distance** has its own switch
in the graphics list and keeps it whatever this row says). The expensive effects (cloud shadows,
light shafts, the emitter light, soft particles, caustics, the sea of clouds) need the **Medium** preset or better
regardless of the switch; the fog banks in the air need **Low** or better. The fog wisps and the cloud fog itself run
on every preset, the browser included. **Reduce flashes** keeps the torchlight and a fire's glow steady; **Reduced effects** makes the eye adaptation
gentler and draws flames without the small rising ones, with fewer sparks and less smoke. From
orbit, planets with air show a lit atmosphere rim with a warm terminator and a dark night side.

### Ground details (Settings → Graphics → Ground details)

On the **Medium** and **High** presets small **grass tufts** grow here and there on natural grass, dirt and mud under the
open sky. They are only decoration: they never spread, cannot be picked and are not saved in your world. They light like
the ground under them (a torch beside them lights them too) and sway in the wind.

- They grow only on **natural** ground — never on blocks you (or anyone) placed: your fields, gardens, roof gardens and
  paved floors stay tidy. Fallen snow and the blocks of villages and stations count as placed, too.
- They grow only **under the open sky** — not in tunnels, under roofs, overhangs or tree crowns.
- Don't want them at all? Switch **Ground details (grass tufts)** off in Settings → Graphics; it applies at once.

### Details (High) (Settings → Graphics → Details (High))

On the **High** preset the desktop client (Windows, Linux) adds extra detail on top — things a browser tab or a tablet
could not afford, so the browser keeps the plain High look and this group does not show there. Below High the group
only says "Only on the High graphics level". Each detail has its own switch (all on by default) and applies at once:

- **Sharper, softer shadows** (always on with High): crisp contact shadows near you, soft edges, and shadows out to
  about 150 m.
- **Surface depth (parallax)**: up close, brick mortar, ore nuggets, cracks in rock and the seams of metal plates have
  real depth that shifts as you move your head. It fades out after about 20 m.
- **Grass carpet** and **Flowers on meadows**: meadows grow a dense carpet of grass blades up to about 16 m around
  you, swaying gently in the wind, darker in the shade, glowing next to a torch at night and pressed flat by snow. Small
  flowers bloom in between, in this world's own flower colours — many in spring, few in autumn, none in winter. They
  are only decoration and cannot be picked. (The small grass tufts of the Medium and High presets are a setting of their
  own — see *Ground details* above.)
- **Reflections in rooms**: in your ship's cabin or a closed base room, polished metal floors and walls show the room —
  lamps, walls, the doorway. Step out through an open door and the reflection fades away.
- **Scorch marks and craters**: shots leave small soot marks where they hit the ground or a wall, a terrain blaster
  leaves a scorched crater ring with glowing embers, a giant's stomp cracks the ground and a wrecked speeder leaves a
  burn mark. They lie only on blocks (never on creatures or players), move with the surface when you mine or build there,
  and fade after about a minute (craters after about a minute and a half). Soot and cracks only.
- **Volumetric light**: sunbeams you can see in the air — through a forest canopy in the morning, into a cave mouth,
  through a ship's window or an open door, with a little dust floating in rooms. The sun and the suit lamps cast beams
  (torches, lanterns and lava do not): a suit lamp's beam shows in fog, rain or a sandstorm, day and night, and ends at
  the wall it hits — in clear air you hardly see it, just like a real lamp. In a cave your own beam is a faint haze that
  starts a few steps ahead of your visor, so the wall it lights stays clear; another player's beam shows in the cave's
  dust from the side. There are no sunbeams at night,
  and no beams at all in space, on airless worlds, under water or with a menu open. While it is on, it replaces the
  simpler light shafts of the atmosphere effects. It only ever adds light — the picture never gets darker.
- **Suit lamp shadows**: a pillar or a rock in your suit lamp's beam throws a shadow that shifts as you move, and another
  player's lamp no longer shines through the rock between you. Only blocks cast these shadows (not creatures or
  players).
- **Indirect light (real-time)** — *Windows client only for now; the switch does not show elsewhere*: light finds its
  way around corners. Daylight that falls through a cave mouth, a window or an open door also lights the walls behind
  it; sunlit ground throws a little of its colour onto what stands next to it; lava, crystals, lamps and glowing
  plants light the rock around them and things in the way throw soft shadows in that glow; a room is as bright as the
  light that really gets in. Shaded places — under trees, beside a wall, at the foot of a cliff — keep part of their
  former soft light, so they do not turn too dark. The light follows the time of day and whatever you build or mine,
  after a moment. It costs
  noticeably more graphics power than the other details — if the game runs slowly on High, switch this one off first.
  Switching it reloads the blocks around you once. It lights blocks only: grass, plant bodies, creatures and players
  keep their usual light and do not block it yet, and water and glass let it through.

The **Far view** row gains its **2048** step on High too (see *View distance and far view* above).

### The look of the world (what each quality preset shows)

The **quality preset** decides how much of the look you get, and the **Look** slider (Settings → Graphics) how stylised
it is: from **Realistic** (calmer colours, more detail on the surfaces, little glow) over **Standard** to **Candy** (strong
colours, round soft blocks, more shine and glow). It applies at once, works on every preset and in the browser, costs no
frame rate and never changes a world's own colours or how the game plays.

- **On every preset and in the browser:** the sun stands lower at noon, so the sides of blocks get sun all day; sunlight
  is golden and the shade cool and clearly darker, the sky is a bright gradient with a soft glow around the sun,
  evenings are golden for longer, clear nights are moonlit and blue, a glowing mist lies in the canyons of lava worlds
  (it goes with the ground mist switch), and the sun and moons in the sky are larger. One other planet or moon of the
  system stands very large and low in the sky, often with a small moon beside it: pale by day, clear at night. It rises
  and sets, so it is not always there; a system without other worlds has none. Ice and snow worlds have
  blue-white light instead of golden. Animals, players and NPCs stand in the world's real sunlight. The textures are
  calmer, and every block face has softly rounded borders with a fine joint, so a floor reads as stone slabs instead of
  a grid. Grass blocks show earth on their sides with the grass hanging over the edge. Clouds are heaps of round billows
  lit by the sun. Lava, crystals and glowing plants tint the haze near them.
  Devices have a body inside their block (§5 *Craftable block shapes*), the cockpit desk and the terminals aboard are
  bodies too and face the pilot and the side you stand on, and the ceiling lamps aboard are separate bright lamps
  instead of one white glare. Over the cockpit desk, a little above eye height, floats a small **map of the star system you are
  in**: the star in its own colour, every planet on its orbit ring with its moons beside it, travelling slowly along
  the ring; the bright, bigger dot is where you are. Butterflies, beetles, fish and the other small creatures are small bodies with beating
  wings; on Medium and High (desktop client) they have eyes, legs that walk and drawn wings, and fireflies, wisps and the
  other little lights are small things with a lamp inside.
- **On Medium and High (desktop client):** near you, grass grows as dense clumps of blades, bare sand and earth carry dry
  tufts and pebbles, and grass also grows under the plants; small plants are small bodies that sway in the wind (farther
  away they are pictures with the same outline); tree crowns are clusters of small cubes with gaps and leaves, and the
  giant flower, the caps of giant mushrooms and the blossoms of the Fifi plant are drawn the same way (you can still stand
  on them; a petal, leaf or cap block you place yourself stays a smooth block); conifers
  are cones of boughs under a spire, the giant ones too, and palms have long fronds; strands hang from the crowns; animals have rounded
  edges, wear fur and feathers and have toes; shallow water is clear, with the bed and the sun's light on it; the edges
  of devices and of your own forms are softened; lava, crystals and glowing plants light their surroundings farther.
  Natural rock, soil and grass show **terrain steps** — broken edges and set-back walls that run through several blocks,
  with the same bright, cut edges as whole blocks. Only nature's own ground gets them: a block you placed stays a plain cube, and so does the rock around a
  tunnel or a room you **dug out yourself** — walls you cut out of a mountain stay flat (in old worlds too).
  **High** reaches farther than Medium and adds ten more low clouds; and only on High the view focuses on what is in the middle of the
  picture, and the background well behind it goes soft (a look into the distance stays sharp; off with **Reduced effects**). On **Medium**, tree crowns farther away are closed blocks with small cubes on their faces, so a giant tree does not
  look like a stack of blocks.
- **Also on Medium and High:** clouds are solid heaps with bright edges toward the sun; by day the air
  around you is clear and the land behind it lies in cooler, paler layers; behind the last land stand soft mountain
  ranges in closed rows, each paler than the one before it (a picture, not a place — over open sea there are
  none); on worlds without air a thin glow lies along the horizon; water has a colour of its own that deepens
  with depth and mirrors the sky softly; far hills rise in steps like the blocks near you, with trees on them; crystals
  and glowing plants wear a soft halo at night; in space every star system has a coloured nebula, engines burn with a
  white core and ships carry navigation lights; near a star you also see eruptions, arcs of gas on its edge and wisps of
  gas that drift past your ship. **High** also draws the furniture aboard your ship sharply and lights it
  from the room around it.
- **On Low:** tree crowns, giant flowers and mushroom caps are closed blocks with a painted cube pattern, a star has a
  simpler surface with fewer storms, conifers and palms keep a simple form of their
  outline, small plants are pictures — on the desktop with the outline of their bodies — and animals keep their plain
  boxes. Players and NPCs have narrow bevelled edges, held tools rounded ones; barrels and handles are flattened, drill bits are cones.
- **On Potato:** as on Low, but conifers and palms are plain leaf blocks, plants keep their painted pictures, and
  players, NPCs and tools are plain boxes. A change to or from Potato shows on figures and tools at the next start.
  A drill shows all its parts on every preset and in the browser.
- **In the browser** (Low or Potato) you get what that preset gets; the plants keep their painted pictures there.
- **Changing the preset while you play** rebuilds the blocks around you when the change crosses Low or goes
  between Medium and High; how
  far lava and crystals shine changes at the next world you enter.
- **World colours (worlds created since generation 48):** every new world rolls a colour mood — balanced, vivid,
  pastel, earthy or gloomy, chosen to suit the kind of planet — and its plants, clouds, mist and water answer the colour
  of its sky. Plants grow in groups with clearings between them. Arena Nigra is always gloomy. Older worlds keep their
  colours and plants.
- **Textures you painted** (your own pack or a world's) are always shown exactly as painted.

### Cosiness and home (Settings → Graphics → Cosiness)

Your ship is your home, and it looks like one: when you step aboard — or under a roof inside your own base — the
picture turns warm over a second or two. The planet's own colours stay outside, shadows soften, and the cabin lights
glow warm white by day and amber in the evening (on a planet the evening follows the planet's sun, out in space your
own clock). The living rooms — quarters, medbay, workshop, cargo bay — have warm ceiling lamps; the cockpit keeps its
cool light. Torches, lanterns and campfires now light in their real amber instead of a pale yellow.

The **Cosiness** slider (0–100 %, default 50 %) sets how strong this is: warmer colours, softer shadows and contrast,
and towards 100 % a little more glow around lamps. It is strongest at home, gentle outside, and switched off wherever
danger is close. At 0 % you see the plain picture. It changes only how the game looks, never how it plays, and it
costs no frame rate.

### Caves and nights are dark (Settings → Graphics → Visibility in the dark)

Caves, tunnels you dig and moonless nights are **dark** — not pitch black (you still see the shapes around you), but
dark enough that you want light. Switch on your **suit lamp** (**L** — a new pilot already wears one) or place
**torches** and lanterns; glowing cave plants and crystals help too. VEGA reminds you when you are under three or more
blocks of rock without light.

- A tunnel is lit near its entrance and gets darker the further you dig: about **eight blocks** in it is dark. Under a
  tree, an overhang or a thin roof (one block) it stays shady but bright; under two blocks it gets dimmer, under three
  or more only the light from the nearest opening reaches you.
- The floor of a deep, narrow shaft is dim — only a slit of sky reaches it.
- Your eyes get used to the dark a little over about five seconds — in a cave a bit more than under the open night sky —
  and back in daylight they adjust quickly.
- Creatures, other players and the things you hold are lit like the world around them: dark in a cave, bright in the
  sun. Glowing patterns, your lamp and other players' lamps still make them easy to spot.
- A room of **your own base** keeps a gentle light even without lamps; your ship's cabin stays lit as always.
- Still too dark for you? Raise **Visibility in the dark** (0–100 %, default 0 %). It lifts the darkest places and
  lets your eyes adapt more in caves. The **Brightness** slider still brightens the whole picture.

### What you hear (Settings → Audio)

The sounds are balanced against each other: footsteps, mining, tools, animals and the weather now play at levels that
fit together. Mining stone and the scrap pistol used to be nearly silent, while animal calls were the loudest thing in
the game.

The **Master** slider turns everything up or down. **Effects** turns every game sound up or down, including the
ship's engine. Two sliders sit under it: **Ambience** (wind, rain, the planet's own background) and **Interface**
(clicks, windows opening and closing, the pick of an inventory slot, the craft's confirm and reject, and a small
ping when a new message line comes up — at most one every two seconds).

**Variety and accents.**
- Mining, placing, swinging, shooting, jumping and landing no longer sound the same every time: each has two or three
  recordings that take turns.
- A block you **place** sounds like what it is made of: stone, metal, crystal, earth, wood or glass.
- A **hit** ticks softly, and a little brighter when it was the last one.
- A few moments get a short **musical accent**: your first steps on another world, a place you discover, a blueprint
  you research, an achievement, and coming home to your ship after a long outing. Accents never pile up — there are at
  least eight seconds between two.
- The music **makes room** while VEGA or somebody else speaks.
- When something unfriendly **stays close** to you on foot, the music changes to a wary, ticking piece — alert, never
  scary. It plays for a little while and goes back to the planet's music when the danger has left. (With the *Tracks*
  music style; the *Synth* style plays its own tense mood.)

**Your body.**
- Your footsteps follow your pace (sneaking is slower and quieter, running quicker) and the ground under your feet:
  rock, grass, sand, snow, metal, wood, leaves, shallow water, grates and crystal.
- A hard landing thuds; a hop is just a step.
- You splash when you jump into water and climb out, and your strokes are heard while you swim.
- After a long run you take a calm breath; when oxygen runs low your breathing gets quicker, and at low health you
  hear a soft heartbeat.
- In third person you hear the world from where your character stands.
- You hear the footsteps and landings of the other players near you.

**In vacuum.** On a spacewalk, on foot in space or on an airless world you hear the world **through your suit**:
- the wind is gone and a soft suit hum surrounds you;
- what you touch (your steps, your drill) stays clear, and everything farther away is muffled and quieter;
- a lift-off from an airless body makes no sonic boom.
- on a spacewalk your suit's thrusters puff softly when you start or turn a move.

**Under a roof.** A sound outside reaches you muffled when you are under a roof or inside your ship, and the other way
round.

**Animals.**
- You hear the nearest animals walk, fly, slither, splash and graze. Only the nearest two of a herd make footsteps, so a
  herd never turns into a drum roll.
- Each species has an alarm call that its herd repeats when one of them is startled, a quiet content sound when you feed
  or tame it, and a begging call.
- Day animals sing most at dawn and dusk, night animals at night; rain hushes them and a storm silences them, and when
  the storm ends they all call for a moment.
- Now and then an animal of this planet calls from far away, even one you have not met yet.

**Your ship.**
- Your ship hums in its own voice, deeper for a big hull.
- Aboard, you hear the reactor, the life support and the cargo hold where they are.
- After a landing the hull ticks as it cools, and rain drums on the roof.
- Outside at night you can find your parked ship by its quiet hum.
- In flight the engine swells with the throttle, a quick push to full throttle adds a short afterburner surge, and
  steering gives soft thruster puffs.
- Other ships' engines rise and fall in pitch as they pass you.

### Arcade (minigames)
- The **DataQubes Arcade** holds 22 built-in minigames. Locked cabinets unlock through DataQubes you find
  in the world — except the **Start Sequence**, which no DataQube holds: it joins your collection the first time you
  restart your ship's drive after a drive failure (see *Mini events* below). Each **star** you earn on a completed run pays **knowledge once**: 5 per star on the first
  game you play, then 4, 3, 2 and finally 1 per star for every further game — a replay pays only for stars
  you didn't have yet.
- **A DataQube stays where it is** after you recover it, so other players on a server can recover it too.
  Once its game is in your collection it **goes quiet** for you: it rests on the ground, its light is off,
  it no longer hums, and its label reads **"✓ DataQube already in your collection"**. One you have never
  visited looks the same when it holds a game you already have — each holds one of 21 games, and there are many DataQubes.
- **Three things with similar names:** a **DataQube** holds a minigame, a **net fragment** tells a piece of the story and
  is read where it lies, and a **data fragment** is a material you collect for blueprints and recipes.
- **Keyboard:** arrows/WASD move, **Enter** confirms, **Space** is the primary action, **Shift** secondary,
  **P** pauses, **R** restarts, **H** opens help — and the mouse plays the pointer games directly. **Esc**
  acts as the in-game *Cancel* in games that use one; otherwise it closes the screen as usual.
- **Gamepad — every game is playable on the pad:** left stick / D-pad steer, **(A)** confirms / acts,
  **(B)** cancels, **(X)** secondary, **(Y)** help, **Menu (☰)** pauses, **View** (Back) restarts. In the pointer
  games (puzzles like Star Memory, Void Solitaire, Laser Grid …) the stick glides a **cursor reticle**
  across the board and **(A)** clicks — drags included — while the D-pad keeps serving any arrow moves.
  The start/pause/result overlays are stick-navigable like every other menu.
- **Tab availability dimming** — tabs whose context isn't met are **greyed out** (but still clickable to peek):
  **Map** needs you aboard, **Crafting** dims only when no station block is in reach (hand recipes still work),
  **Blueprints** needs the cockpit, **Ship** the workshop module aboard; a dimmed tab shows the icon of the block it is
  waiting for. While not aboard,
  the Map's travel buttons are also disabled (the world is shown but you can't quick-travel from on foot), and
  the Inventory's **Cargo Hold** transfer controls are hidden (the hold is only reachable from aboard the ship).
- **World map (M)** — the planet from above, with you, your ship and stations on it. It opens around you and
  follows you until you move it. **Drag** it or press **W A S D** or the arrow keys to move it, turn the **mouse wheel** (touch: pinch)
  to zoom, **click** to set a waypoint; on a controller the right stick moves the map, the triggers and the D-pad (up and down) zoom,
  and **(X)** sets a waypoint at the cross in the middle. The buttons **To me**, **To my ship** and **Whole planet** bring you back
  quickly; while you fly, there is no own ship on the ground to jump to.
  - **Dark** means: not seen yet. **Bright**: you have seen it from the air. **Sharp**: you were there on foot. The map remembers
    all of it, also for the next time you play.
  - A **question mark** is a building you have only seen from the air: *"Unknown place – go there on foot"*. Once you have been there it
    has its name.
  - The **mission boards** of the settlements you know are marked with a board, up to 200 m around you (#4894).
  - **Towns, factories, vaults and train stations you have not been to are not on the map**, not on the compass, not in the thermal
    view and not on the boards of a station — also those you once saw there without a visit. Go there once and they are back. Two
    exceptions: a **guide tower** whose light burns shows everybody the towns of its world, and the places of the Sounders are
    always shown.

  The info box
  names where you stand in the world's own block coordinates (**X · Y · Z**, the numbers the Quantum Teleporter takes,
  #2993); **Settings → Display & HUD → Show coordinates** (off by default) adds the same line right under your health, oxygen,
  energy and food bars (#3033), and typing
  **`/pos`** in the chat prints it too. Coordinates exist on a surface only — not aboard, in a station or in space.
- **Messages** — the game tells you what just happened in a small box at the top centre. A long message takes several
  lines and stays longer, up to 20 seconds, so you can read it to the end. Messages from the server stay in the chat
  history as well.
- **HUD** — health/oxygen/food/energy, hotbar, location, compass, scan readout (bottom-left), and the
  wreck panel (right) when near a repairable wreck. With **Settings → Display & HUD → Show coordinates** a line
  **X · Y · Z** sits right under the health/oxygen/energy/food bars and changes with every block you step (#3033).
  **Settings → Display & HUD → Show credits** (off by default) adds a small tile under those bars with your
  **credits**; the Tab menu shows them either way. Every change of your credits — a sale, a purchase, a mission
  reward — shows for a moment in the pickup row above the hotbar (*"+35 Cr"*, *"−60 Cr"*).
- **Compass** (top right, on foot) — a heading-up dial: the top is the way you look, and the **N** that
  moves around the dial marks north (the map is north-up, so the two agree). A blue **arrow on the rim** points
  the way to your ship and stays readable however far off it is; the little light blue **rocket** inside the dial is the
  ship itself and the amber pin the waypoint, and the captions under the dial ("Ship 114 m", "Waypoint 138 m") give
  each distance. The same rocket stands for your ship on the planet map, in its legend and in the middle of the radar
  while you fly, and nothing else is a rocket (#4667). When your ship stands farther off than the planet map shows, a
  smaller rocket on the map's border shows the way. On a spacewalk the middle of the radar is you, an arrowhead. Beacons and saved markers show as smaller blips, a landed trader ship as golden **scales**, and a
  goal VEGA marked for you (see *Help when stuck* under the basic training) as a **violet flag** with its own caption
  ("Goal 85 m"). In and near a settlement you know, a small **board** leads to its nearest **mission board** ("Mission Board
  33 m"; the caption gives way to a waypoint of yours) (#4894). Turn
  until the arrow points to the top of the dial and walk; VEGA reminds you of this once you are a long way from
  the hull.
- **VEGA panel** — the ship AI speaks through a typewriter speech panel. Your current goal stays on the **objective
  chip** at the top right, under the radar and the clock (live progress, e.g. "mine 1/3"). Advance lines with
  **N** or the **Continue** button in the panel (clickable whenever the mouse cursor is free, tappable on touch) — a line stays until you do (no
  auto-dismiss), and further lines wait in the queue. **N** also works while the **Tab menu** (the inventory and its
  other tabs), the **bio lab**, the **map** (on a planet or in flight), a **crate** or your **bag** is open: VEGA's line
  rises above that screen, so you can read on without closing it. Beside a **conversation** with a resident or the
  **taming** panel her line stays where it is, and **N** works there too. Any other window — the pause menu, trading,
  the Advent calendar, the bug-report form and the like — hides VEGA until you close it: her line waits, nothing is
  lost. The key does nothing while you type into a text field. Leave a line for about 45 seconds and the panel **folds into a
  small VEGA tab** beside the objective, showing how many messages are waiting; press **N** (pad **View**, touch
  **NEXT ▶**) or click/tap the tab to open it again — nothing is lost. The training's next instruction goes ahead of
  tips that are still waiting. A tip about what you are doing right now (a high wall to climb, a screen you just
  opened, something your ship's scanner could read) waits at most about 30 seconds: if it has not come up by then,
  VEGA drops it, because the moment has passed, and gives it the next time it fits. Story lines are never dropped and
  always come in their order. Some lines ask you something and show **two
  buttons** instead of *Continue* (VEGA's first-start question, a short-course offer): the right one is what **N**
  (pad **View**, touch **NEXT ▶**) picks; the left one takes a click or tap, or **holding** N (View, NEXT) for a moment —
  it fills brighter while you hold. **Esc** never picks a button. Advisor hints can be muted (Character tab → VEGA
  hints); the tutorial is switched on or off in the Character tab (**Tutorial & courses: on/off**), and its parts are
  skipped, restarted and replayed in the **Journal** (Character tab → **Open the Journal**).

---

## 5. Game mechanics

### Survival
- **Health** (max 100): regenerates aboard ship / in breathable air (2 a second) — but **after a hit this healing
  pauses for 5 seconds**, and every further hit starts the wait again. A hit is what armour works against: a bite,
  a robot's or a robber's attack, a giant, another player's blow, a fall, a crash, lava and fire. Thin air, cold,
  heat, toxic air or water, hunger and weather do not pause it; the heal tank, a bed, food, a medkit and lab
  preparations heal as always. Drained by suffocation (−5/s at 0
  oxygen), lava (−15/s, reduced by armor), fire (−10/s, reduced by armor), and starvation (−3/s at 0
  hunger; never in an **Adventure** world). At 0 → death (see below). **In Sandbox nothing hurts** (a Sandbox world, or a player an admin gave
  `/mode Player creative`): no oxygen runs out (not even on a spacewalk), and lava, fire, the gas sea, toxic water,
  falls, crashes, bad food and hostiles leave your health alone — angry animals, machines and bandits ignore you, space
  hostiles neither hunt you nor shoot your ship and raiders never hail you — and a speeder or boat you own or drive takes
  no damage either (so it is never wrecked and lost).
- **Oxygen** (max 100 + tank bonuses): refills aboard ship / on breathable worlds; drains outside on
  toxic/airless worlds. An `oxygen_extractor` cuts the drain on extractable atmospheres.
- **Food** (max 100; the bar was called *Hunger* in older versions — German *Nahrung* — and was renamed so that
  drinks fit it too): drains off-ship — at your base too: the base gives you air, not food (a **Heal Tank**
  feeds you there, and VEGA reminds you once when you get hungry at home); aboard your ship or in a station it fills
  back up. It drains at a **steady rate** set by the world's *Food use* setting: a full bar lasts about **9 minutes on
  Slow, 5½ on Normal** (the default) **and 3⅓ on Fast** (Off and Sandbox: it never drops). Nothing you do speeds it up —
  running, jumping, digging, climbing, the cold or a deep cave cost no extra food; only a bio-lab preparation changes
  the rate (*Satiety* slows it, a *Hungry* catch speeds it up). In an **Adventure** world the bar runs down just the same,
  but it does not blink, and at 0 nothing happens except one soft growl of your stomach. Elsewhere the bar blinks when it
  is almost empty (below 10) and your **stomach growls** now and then until you eat. Below ~15 the suit auto-eats stored/loose rations. Food that hurts
  (contaminated meat, spoiled food, toxic berries) never goes into the suit's ration dispenser — eat it by hand, if at all.
  Food sources: hunt creatures (meat), harvest berry flora (replantable via seeds), pick the **fruit** that hangs
  under tree crowns on newer worlds (it grows back; toxic exactly when its tree is — scan first; worlds created after the
  sapling update grow at least three kinds of fruit and every tree carries its own — or plant a fruit-tree sapling for
  the kind you like), pick the berries under
  a **Fifi plant** (Sophie's tree-sized plant from the school club: green trunk, yellow leaves, glowing pink blossoms that
  light up the night; it stands in groups on green worlds created from 2026-09-27 on — on worlds created from
  2026-10-20 on only on about every third planet — and its berries are always edible and grow back after two minutes),
  pick the glowing golden **lantern fruit** on a luminous world (always edible, grows back), raid a settlement's
  **greenhouse** (see below), craft emergency rations — or build an **algae tank** (workshop, no blueprint)
  at a base: standing next to it grows 2 algae rations from 1 water (melt 2 snow or 2 ice into water by
  hand if there is no lake). **To eat**, select the food in the hotbar and press the place button (right mouse
  button). When you get hungry while carrying something edible, VEGA names it and tells you that key.
- **When the world waits:** the pause menu (**Esc**), the feedback form (**F1**; **F2** in the browser), reading a
  reply to your report and story cutscenes **hold the world** — hunger, oxygen, the day and every creature wait, for up
  to 30 minutes. Inventory, crafting and the map do not: the world runs on behind them. On a shared server the world
  only waits while **every** player has such a screen open, and for up to 10 minutes.
- **Suit energy** (max 100, **150 with a worn suit battery**): powers the stealth-suit cloak (**B**), the
  **jetpack** (hold Space in the air to thrust up) — and the suit's **climate control** (below); consumers
  stop when it hits 0. Recharges aboard the ship and refills fully at a heal-tank. The **glider** needs none; the
  **rocket hang glider** uses it like a jetpack while it climbs and none while it glides.
  - **Energy cells recharge it on the road:** hold one and press **right-click** (gamepad: the place control), pick
    **Use** in its hotbar action ring, or press **Use** in the backpack. An **Energy Cell I** gives **50** suit energy, a
    **Power Cell** fills the suit up. The cell is used up; a full suit refuses it and you keep it. When the suit runs low
    and you carry a cell, VEGA says so. A melee weapon that needs energy (the Guardian blades, for example) tells you the
    same when the suit is too empty for a hit.
- **Temperature** (Survival only): roughly **−5…40 °C is free**. Beyond that the suit's climate control
  drains **suit energy** — the further past the band (ice-world night, lava plain at noon, vacuum on an
  EVA), the faster — and once the energy is empty you slowly take exposure damage (≤ 3/s, the HUD says
  "Freezing"/"Overheating"). The HUD temperature readout turns blue/red as a warning, and the energy bar
  glows orange while climate control is running. Defenses: **dig in** (a couple of blocks below the
  surface every world settles near a mild ground temperature — unless lava or ice is right beside you),
  **build a roof** (shelter halves the stress), wait out midday/midnight (the time of day where you stand counts), stay near the ship, and craft
  **suit liners** at the workshop (Thermo Liner 40% → Insulation Suite 65% → Climate Rig 85%; only the
  best carried liner counts — armor pieces also carry a little insulation; the liners also slow a toxic world's
  corrosive air, see below). In vacuum the readout shows
  the sun-side/shadow hull temperature (about +120 °C to −150 °C). The world option **Environmental
  hazards** (world creation, or live in the in-game Character tab as world admin) scales this from Off to
  Hard; Creative/Sandbox worlds are always exempt — and in Creative/Sandbox the **suit battery never drains** either
  (powered tools, the beam, the teleporter, jetpack and cloak are free), like oxygen and hunger.
- **Titas** (a very rare frozen planet — only one per galaxy): the suit's climate control is not enough there. An
  **exposure meter** replaces the energy drain — the HUD shows your **cold protection** (or **heat protection** in the
  volcanic hot zones). Outside it runs out in about **40 minutes** (hot zones **30**), half as fast under a roof; liners
  (×1.25 / ×1.5 / ×2) and the hazard setting (Light ×1.5, Hard ×0.75) stretch or shorten it. Your ship, a station, a base,
  a campfire or digging deep refill it. At zero the cold (or heat) hurts more and more — VEGA warns at 50, 75 and 90 %.
  The **yellow water is toxic**: a few seconds are fine, then it burns (standing on the ice is safe). The old **SPS
  research stations** hold salvage and a log terminal — but no air and −90 °C inside, and the machines guard them.
- **Valuma** (a rare planet of wide, flat grass plains): the animals there never bite — but one of them is not an
  animal. A **Sreekmakra** wears the shape of a local animal and changes it now and then when nobody is looking. Kill an
  animal of the kind it is copying, or hit it, and it comes for you (faster and harder-biting than the animal it looks
  like) until it falls or you leave the planet. Beaten down, it drops its disguise and fights on in its true form;
  defeating that unlocks its Codex entry and the achievement *Unmasked*. Your hand scanner shows an **anomaly** when
  you scan the disguised one — under its true name, *Sreekmakra*. With enemies switched off it only shows itself and
  flees. **You can also tame it** while it wears a shape: use the creature translator on it, or tame any animal of the
  kind it is copying — then it drops its disguise and comes to you as a companion in its true form (one per player;
  achievement *Shapeshifter's Friend*). In its true form it cannot be tamed. Stay long and VEGA starts to feel watched;
  later the fog closes in.
- **Toxic worlds** (rare — about one in every other galaxy, planets and moons; an exotic world type, so the world option
  *Exotic worlds* scales it): ash and sulphur, **nothing grows or lives on the surface**, and the air is never breathable
  (the oxygen extractor barely helps). Every toxic world **rolls its own dangers**: on some (4 in 10) the **air is
  corrosive** — outdoors your health slowly drops (about 8 minutes from full at Normal); your ship, a station, a base or
  a sealed room keep it out, and the **suit liners** slow it (Thermo Liner 25 %, Insulation Suite 45 %, Climate Rig
  65 % — the best one you carry counts). On most (8 in 10) the **water is toxic** and looks it (sickly green or rust
  brown): a few seconds are fine, then it burns. The reward: **rare ores lie right under the surface** — every vein
  starts within a few blocks, uranium, neodymium, platinum, tungsten, diamond, titanium and cobalt first (a tier-2 drill
  mines them) — and on some worlds clumps of them lie **on the ground**. Rarely, a little life survives in the caves (cave
  animals, cave plants). Nobody lives there: settlements are rare and always **ruined**, ruins and factories rare, no
  bandit camps. VEGA reports each toxic world's air and water when you land. Like every hazard, corrosive air and toxic
  water follow the *Environmental hazards* option and spare Creative mode. The complete **DISTRU protective suit** filters
  the air of every world with toxic air — no oxygen drain, no corrosion — but not the water (see *The suit gear at a
  glance*).
- **Toxica-Maxima** (Justus' planet — at most one per galaxy, never in the start system; an exotic type): the poisoned
  landmark. Its air is **always corrosive** and its water **always toxic** (the same rules and liners as on the toxic
  worlds), and a **green acid thunderstorm never ends** under a light-green sky: lightning, acid rain that drains the
  suit and then your health in the open, a roof stops it. The **ground itself is tainted** — soil, stone, the dead
  trees' wood and the ores: diamond, titanium, iron and copper lie right under the surface, more than anywhere else,
  but every piece is *tainted* and matches no recipe. **Decontaminate** it: the **Decontaminator** (blueprint after
  the detoxifier; a block for your base or a ship module) washes **2 tainted + 1 carbon → 2 clean** (ore, stone, soil,
  wood, and the **contaminated meat** of the planet's animals), and the planet's abandoned **factories** wash ore in
  bulk at their terminals (6 tainted → 4 clean, no carbon). Every animal there is **contaminated**: it hunts on sight,
  never sleeps and has **glowing green eyes** — the scanner says "Contaminated". Nobody settled the planet (ruins
  remain), but **6–10 factories** stand there, one near the landing pad — and **every factory hall breathes**: under its
  roof you have air, no corrosion and no rain, on this planet and on every other world (the HUD says "factory life
  support"). Carbon and silicate are clean there, so the wash loop closes on site. **The DISTRU plants** (new worlds
  since generation 56; an older world's Toxica-Maxima stays as it was): the crews of the
  **DISTRU-Corporation** work here in closed yellow suits with masks, at two giant plants that are meant to get the poison
  out of the planet. The **DISTRU Reactor Plant** has a reactor hall behind a yellow gate — the **DISTRU counter** is right
  beside the gate (carbon, polymer, lubricant, medpacks, air tanks, suit liners, now and then a decontaminator, and every
  day one of the plans for the **DISTRU Protective Suit** or the **Atom Blaster**) — stairs up to the control room, and from its back
  door a pipe bridge out to the two cooling towers (walk into them through the arches); a ladder takes you back down. The
  **DISTRU Filter Plant** has five scrubber towers with funnels, three settling basins from dark green to clear and a
  control building with a ladder to its roof. Talk to the crews: they tell you what DISTRU does there, about the storm and
  their suits. The halls have **no air of their own** — your suit works as everywhere on the planet. Both plants are
  protected: you cannot break their blocks.
- **Gas giant** (Justus' idea, new galaxies since generation 18): a world with **no ground at all**. Below is a bottomless
  sea of cold **gas** — a thick amber-and-violet haze that the storm drags slowly along; fall in and you sink and die within
  seconds, armour or not, there is nothing to breathe. A few blocks down the gas turns into **dense gas** — dark, heavy and
  churning: it pulls you down (holding Jump only slows you a little) and burns even faster. Above it float **islands of bare rock** (there is no water on this
  world), up to three tiers of them; on the lowest ones stand the **sky cities**, and every inhabited
  city holds a **pocket of breathable air** over its lanes (the HUD says so; an abandoned one has lost it). Everything else
  is **−120 °C and toxic**, and the storm never stops — the suit will not last long out there. Ships land on **metal decks**
  hanging over the gas (a rail and lights around the rim); nothing can be pumped out of the gas. Every animal here **flies**,
  and so does the **sky giant** (see *Giants*). The tiny ambient critters are the world's own too: drifting **gas-bags**
  (always there), **wisps** and, after dark, **spore-drifters** over the gas, and the cold **frostmite** crawling only on
  the decks and islands. The lone giant of a star system is one of these; in galaxies created
  since generation 23 **almost every system has one** on its outermost orbit (a big system often a second one on the orbit
  inside), only the start system and one-planet systems go without — older galaxies keep their rarer roll. Most wear
  rings. From space it shows its banded cloud tops, and on the **system chart** it is the big amber dot, visited or not.
- **Arena Nigra** (Theo's planet — at most one per galaxy, never in the start system; an exotic type): the black
  landmark. The air is **breathable** but it is **hot** (58 °C — the suit's climate drains, then your health; rock islands,
  the ship and a roof shelter you). Two thirds of the world is a **sea of black sand** over basalt, with sharp needles,
  rare deep gorges filled with **lava** (there is no water — the lowest ground is lava), a **red sky** under **black
  clouds** and storms that fall as **ash**. **Nothing grows** there and only a few animals live there, because the
  **Ignivermis** hunts them: Theo's red-and-black sandworm — **three** of them — with the sharpest hearing of any worm.
  Everything a sandworm does (see *Giants*) it does here on black sand, and it **eats the animals**: a herd walking the
  dunes shakes the sand like you do, the worm comes, and whatever stands where it strikes is swallowed — a piece or two of
  **meat** stays on the sand (pets and companions are never eaten). Ores are rare: obsidian veins, iron, copper, sulfur,
  carbon under the rock. VEGA warns you on landing; a few ruins stand on the rock, no settlements.
- **KuBa-W** (Jafar's world from our school club — **exactly one in every galaxy** created since generation 33, never in
  the first star system): a small **asteroid** in a system's belt that has no business holding air — and does. You can
  **breathe** there under a **pale-green sky**; the ground is gentle **hills and flat meadows** with flowers and **many
  animals**, but no trees, and the gravity is an asteroid's (big jumps). It has exactly **two landing pads**, and **huge
  stone tablets** tower over them — 80 to 110 blocks tall, every letter 15 blocks wide, close enough that you see the
  whole text when you step off the pad (look up!). At the first pad stand **"KuBa West Trier"** (the school the club meets
  at) and, on the opposite side, **"Ju Ma Ve Games"** (JuMaVe Games, the family studio behind the game); at the second pad
  stands **one letter for everyone in the club** — the children in alphabetical order, then the **M and V** of the two
  club leads in **gold**. The tablets are **indestructible**: nobody can mine, burn, blast or build on them. **Scan** a
  tablet to read what it is (it goes into the Codex like every find). VEGA greets you on landing; nothing else is built
  on KuBa-W. Find it on the star map by its name.
- **Field medkit** (workshop, blueprint-gated; the doctor sells it, derelict crates sometimes hold one): a reusable
  first-aid pulse. Select it and press **right-click** (pad: **LB**) — you don't aim it at anyone: it heals **you and
  every player on foot within 6 blocks** by 45 health, costs 18 suit energy and is ready again after 4 seconds. When
  everyone in reach is already healthy it is not used and tells you so ("Everyone near you is already healthy") — no
  energy spent. It can't help a player who is down, and it gives you no air.
- **Heal tank** (workshop, blueprint-gated): the life-support unit for your own base or station. Everyone
  within a few blocks of a placed tank is slowly healed and fed and the suit recharges — the only off-ship
  suit recharge. Press **E** on the tank to make it your **home spawn**: on death you then choose between
  waking at your ship's medbay or at that home (ship is always the fallback if the home is gone, and after 30 seconds
  without a pick the ship is chosen for you). While that choice is on screen your body lies still: the mouse only moves
  the pointer, and clicks reach the two buttons, never the world behind them.
- **Bed** (hand-crafted from logs + plant fibre, no research needed): the low-tech forerunner of the heal
  tank. Press **E** on a placed bed to make it your **home spawn** (same death choice as the tank), and
  resting near it slowly mends your health — but a bed never feeds you and never recharges the suit;
  those stay the heal tank's job. A bed is **two cells long**: the foot half lands on the cell you are facing.
- **Your own bed at home.** Press **E** on a bed in your own base (or in an ally's) and it is **your bed** from then on,
  with a line that says so: no settler takes it, and it does not count for how many people live there. Whoever slept in it
  gets another bed or waits for one; when there are fewer beds than people, somebody moves out as always. Every
  player in a base can have a bed of their own. It stays yours until the bed is taken away or you set your home spawn
  somewhere else. In a world you already play it starts the next time you use your bed. Crew bunks are never taken by
  settlers anyway.
- **Abandoned beds.** In a world created with this version or later, the beds in ruins and wrecks — a fallen
  village, the buried G.D.S. ruins, a giant ship wreck on a planet or in space — are **abandoned beds**: they look
  like any bed, but nobody lives there any more. You cannot lie down in one or make it your home spawn, it does not
  mend your health, and it never brings a settler to a base built around it. Mine one and you get a normal bed to
  put up at home. (Older worlds keep the beds their ruins and wrecks already have.)
- **Crew bunk** (crafted at the workshop from metal panels + plant fibre): a **one-cell** wall bunk for places
  where a bed does not fit — a narrow cabin, a corridor niche. It counts as a bed: **E** makes it your home
  spawn and resting nearby mends your health. Your **starter ship's cabin** has one; roomier ships (hammerhead,
  corvette, courier, hauler, thunderbolt, deathblock) carry a real two-cell bed instead.
- **Resting in a bed.** Press **E** on a bed or a crew bunk, or at your ship's quarters, to lie down — it still
  becomes your home spawn, as before. Your view settles onto the pillow and looks up and out over the foot of the bed,
  the screen dims to a warm glow, the music turns quiet and VEGA wishes you a good rest. The game asks first: *Just rest*
  (**E** again) is for the cosy moment, *Sleep until morning* skips the night (see the next point). Neither gives a
  bonus (a bed still heals you slowly while you are near it).
  To get up, move, jump or press **E** again (on a gamepad: the left stick, Jump or Use; crouch works too). Dying, a
  teleport, travelling, or the bed being removed gets you up automatically. With *Camera motion* off or *Reduced
  effects* on, the view cuts to the pillow instead of gliding there. A bed someone is already sleeping in stays
  theirs: you get *"Someone is already sleeping here."* and stay on your feet — a tavern's **guest bed** is always free
  for travellers. Other players **see you lying** in the bed, and so do you in the third-person view (**V** switches the
  view while you lie); a figure in bed is drawn a little smaller, so its head rests on the pillow and not in the wall.
  A settler whose bed you borrowed waits beside it until you get up.
- **Sleep until morning.** Choose it when you press **E** on a bed. If it is dark at your bed and enough players chose it,
  it is morning a few seconds later. Get up before that and nothing happens. By day you can lie down too and stay in bed:
  it works as soon as it is dark. When you play alone, you are enough. With others, everybody **on foot on this world** has
  to join in; players who are flying, in space, on a station, in a train or speeder or on another world do not count. The game tells everybody on
  the world who wants to sleep and how many are still missing. It is morning **at your bed**: far away on the same world it
  may be noon. Whoever chose it over there helps you, but sleeps on until morning comes to their own bed. Only the clock of this world moves on. Machines, crops, base yield, missions and the calendar do not jump.
  A station and a ship in space have no night, so you can only rest there. **World rule** (when you create a world, or in
  the Character tab → world rules: *Skip the night by sleeping*, world admin; or launch with
  `--night-skip off|1|2|3|all`): Off, 1, 2 or 3 players, or everyone (**the default**, in older worlds too). If fewer
  players are there than the rule asks for, all of them are enough.
- **Warning tones at home.** Aboard your ship or under the roof of your own base, a vital that runs low beeps
  once instead of every few seconds; its bar keeps blinking. Low food never beeps: your stomach growls, at home only once.
- **Campfire** (hand-crafted from logs + stone): a contained flame that never spreads. It lights the camp
  (like the lantern, it throws real light onto the ground and walls around it — a forge's hearth glows dimly too),
  counters the cold while you stand near it, and is a **cooking station** — with creature meat in your
  pockets, craft **cooked meat** at the fire (far more filling than raw, and it heals). The flame also does
  the slow jobs better than your hands: char logs to carbon, melt ice to water one-for-one, boil water down
  to salt, split one log into six torches. Research the **Field Kitchen** blueprint (cheap, no prerequisite)
  and the fire cooks real **meals** — **hearty stew** (cooked meat + grain + berries + water; one of the most
  filling foods in the game), **algae soup** (rations + water + salt) and **mushroom skewers** (giant-mushroom caps on
  a stem). Meals heal too.
- **Bread and nutrient paste** — food you make yourself. Bake **bread** at the **campfire** (no blueprint): 3 grain +
  1 water → 2 loaves; a loaf fills 40 of your food bar and heals a little (the three grains eaten raw fill only 30).
  The grocer at a market sells bread too. Press **nutrient paste** at the **workbench** — aboard your ship at the
  workshop module, so you can make travel food before a trip: 2 berries + 1 water → 2 tubes, each filling 30. Both go
  into your suit's **ration dispenser**, which feeds you automatically when your food bar is almost empty.
- **Steak, roasts and plates** — a proper dinner from the campfire, no blueprint needed. Stir or simmer a sauce, roast the
  meat, and put meat, sauce and bread together on a **plate**: the two plates are the most filling meals in the game.

  | Food | How you get it | Fills | Heals |
  |---|---|---|---|
  | **Steak** | campfire: 2 creature meat + 1 salt | 75 | 30 |
  | **Ham** | campfire: 2 creature meat + 2 salt → 2 | 50 | 15 |
  | **Roast beef** | campfire: 3 creature meat + 1 salt → 2 | 70 | 25 |
  | **Roast chicken** | campfire: 2 creature meat + 1 fire sauce | 72 | 28 |
  | **Berry sauce** | by hand: 3 berries + 1 water → 2 | 12 | 2 |
  | **Mushroom sauce** | campfire: 1 giant-mushroom cap + 1 milk → 2 | 12 | 2 |
  | **Fire sauce** | by hand: 1 pumpkin + 1 salt → 2 | 10 | 1 |
  | **Steak plate** | campfire: 1 steak + 1 mushroom sauce + 1 bread | 100 | 40 |
  | **Roast plate** | campfire: 1 roast beef + 1 berry sauce + 1 bread | 95 | 40 |

- **Dishes without meat** (#4680, an idea of Justus) — also from the campfire, no blueprint needed:

  | Food | How you get it | Fills | Heals |
  |---|---|---|---|
  | **Veggie burger** | campfire: 1 bread + 2 giant-mushroom caps + 1 fire sauce → 2 | 70 | 20 |
  | **Vegetable plate** | campfire: 1 pumpkin + 1 giant-mushroom cap + 2 berries + 1 salt | 72 | 30 |
  | **Noodles with tomato sauce** | campfire: 3 grain + 3 berries + 1 water + 1 salt → 2 | 65 | 18 |

  All these dishes go into the ration dispenser. If you would rather be served: the waiter of a city **restaurant** sells
  the dishes and the plates, with meat and without, and the innkeeper of a tavern has steak and ham.
- **Drinks** fill the food bar like any food, and you drink the one in your hand the way you eat (right-click) —
  with a drinking sound of its own. None needs a blueprint, and every drink goes into the ration dispenser:

  | Drink | How you get it | Fills | Extra |
  |---|---|---|---|
  | **Berry juice** | by hand: 2 berries + 1 water → 2 — or buy it at the Blocks King or the Blocks Restaurant | 22 | heals a little |
  | **Fruit juice** | by hand: 1 fruit of any kind + 1 water → 2 (never a toxic fruit) — or buy it at the Blocks Restaurant | 26 | heals a little |
  | **Milkshake** | workbench: 1 milk + 2 berries → 2 — or buy one at the Blocks King | 35 | heals a little |
  | **Leaf tea** | campfire: 2 leaves of any kind + 1 water → 2 | 10 | **keeps you warm**: *Cold Ward* for 2 minutes |
  | **Hot cocoa** | bought from the shopkeeper at a market, for credits | 30 | **keeps you warm**: a slightly stronger *Cold Ward* for 3 minutes |
  | **Iced tea** | by hand: 1 leaf tea + 1 ice — or buy it at the Blocks King | 10 | **cools you**: *Heat Ward* for 2 minutes |
  | **Honey milk** | campfire: 1 milk + 1 honey — or buy it from a village beekeeper | 25 | heals; **keeps you warm**: *Cold Ward* for 2½ minutes |
  | **Children's punch** | campfire: 1 fruit of any kind + 2 berries + 1 water → 2 — or buy it in a tavern or a restaurant | 28 | heals; **keeps you warm**: *Cold Ward* for 2½ minutes |
  | **Star lemonade** | by hand: 1 fruit of any kind + 1 ice + 1 water → 2 — or buy it in a restaurant | 24 | heals a little; **cools you**: *Heat Ward* for 2 minutes |
  | **Comet cola** | workbench: 2 berries + 1 leaf of any kind + 1 water → 2 — or buy it in a restaurant | 26 | heals a little |
  | **Nebula smoothie** | workbench: 1 fruit of any kind + 2 berries + 1 milk → 2 — or buy it in a restaurant | 42 | heals; the most filling drink |

  Milk counts as a drink too. The ward of a drink is a weak one — about 15–19 % less strain on the suit, where a
  bio-lab preparation reaches 40 % — and it follows the rules of every status effect: it is listed under your vitals,
  takes one of your three effect slots, a second cup starts the time again instead of stacking, and it does not
  start while a stronger ward of the same kind is running or three effects are already active (the drink still
  fills you). Handed out by the ration dispenser, a warm or iced drink works the same.
- **Algae tank & detoxifier packs** (the **Bio-Refining** blueprint, after *Detoxifier*): the tank grows
  **biofuel**, **plant fibre** and **polymer** from water and rations; the detoxifier **washes toxic berries and toxic fruit**
  back into safe ones (with carbon) — **toxic honey** too (2 toxic honey + 1 carbon → 2 honey) —, filters **mud to water** and turns giant-mushroom parts into **forage
  bait**. **Archaeology** (after *Terrain Scanner*) reworks **ancient bricks** into concrete and **obsidian**
  into glass; researchers at any market buy **rune stones** (and sell data fragments).
- **Wood box** (hand-crafted from logs): early-game storage sharing the crate's keys and screen, but it
  only holds a few kinds of item (8 stacks) — the workshop's iron crate stores everything.
- **Storage crates — the crate screen:** aim at a placed crate or wood box and press **E** (the stash line at the
  bottom of the screen adds *E open crate* only while a crate is under the crosshair; **G** and **H** work on the
  nearest crate without aiming). The screen shows
  **what is in the crate at the top and your backpack (quick-bar included) at the bottom** — click a stack to
  move exactly that stack across, hold **Shift** while clicking to move every stack of that kind. **Anything** goes in by hand:
  blocks, ores, food, medpacks, tools and weapons alike. The buttons on the screen do the bulk moves — *Store all
  materials* (the same sweep as **H**: loose materials, components and blocks, never your tools or food) and *Take
  everything out* (**G**) — and *What belongs in here?* opens the filter picker.
- **Storage crates — choose what goes in:** that filter picker (an ore crate, a food crate, a tool crate, …) makes
  **H** store only the chosen items there — walk your loot past a row of dedicated crates and it sorts itself — and
  the crate screen refuses anything else. The HUD prompt shows **Filter on** at such a crate; select nothing in the
  dialog (or hit *Allow everything*) to go back to accepting it all. Dyed or re-formed variants of a chosen material
  count as that material.
- **Transport crate — a crate you can carry** (workshop: 4 iron plates, 2 logs, 4 plant fibre): place it and it is a
  storage crate like the iron one — same screen, same keys, it stores everything. The difference is when you **mine
  it**: whatever is inside **stays packed** — the crate drops as *Transport Crate · filled*, nothing spills into your
  backpack. Carry it anywhere (another planet, a station, your ship's hold) and place it again: the crate stands there
  with everything back inside. An empty one drops as a plain transport crate and stacks with the others. A packed crate
  is unpacked on the ground, in a base or aboard a station — not built into a ship's hull out in space. You can't throw a
  packed crate away (empty it first), and the creative catalog only hands out empty ones.
- **Storage bag — opens in your inventory** (workshop: 8 plant fibre, 1 iron plate): a bag for your backpack that
  holds **up to 1000 items** of any kinds. Open it with *Open the bag* in the inventory (the bag's detail panel), or hold it
  in your hand and use **right-click** (the place key). The bag screen looks like the crate screen — the bag at the top
  with *n/1000 items*, your backpack below; click a stack to move it, **Shift**-click to move every stack of that kind;
  *Store all materials* puts your loose materials, components and blocks in (the stack in your hand stays), *Take
  everything out* empties it as far as your backpack has room. A bag doesn't fit into a bag, and neither does a packed
  transport crate. A filled bag shows as *Storage Bag · filled*, never stacks, and can't be thrown away until it is
  empty; the **H** sweep and the hold's *stow all* leave bags with you. On a world where a death drops your things, the
  bag lies in your salvage capsule with everything still inside; a trade or a crate takes it along with its contents.
- **Armor**: each worn piece (chest/legs/helmet/boots) adds resistance, summed and capped (~75%); worn boots also
  soften a hard landing by about a third.
- **Water meets lava**: lava hardens wherever water touches it — a lava **pool** (a source) turns to
  **obsidian**, a flowing lava **tongue** cools to **basalt**. Place water onto a lava pool and the pool is
  quenched to obsidian in place; place it beside lava and the neighbouring lava crusts over while the water
  stays. Water flowing into lava still chills to obsidian at the contact face.
- **Lava is slow, water is quick**: placed water runs about seven blocks in a second, while lava creeps one
  block every half second — a quarter of the water's pace — so a breached crater gives you time to step back.
- **Where water comes from**: the **sea** (and everything at or below the sea level), **rivers**, natural
  **waterfalls** and the **waterfall block** never run dry, and neither does a water block you place yourself.
  **Ponds and lakes above the sea level hold only what they hold**: open one and it drains slowly through the
  gap — down to the gap's height, with a little stream running out — and the water seeps away; put a block
  into the gap and the draining stops. Dig a hole under a pond and the pond fills it from its top. Wall in a
  pond and fill it with sand, and the water is gone for good.
  In worlds created from 2026-12-26 on, a **crater lake** is as full as the lowest point of its rim lets it be; in older
  worlds some of these lakes stand like a wall over the land beside them.
- **Flowing water stays near its source**: a stream runs at most about **seven blocks** from where it starts,
  however many steps, shafts or cave floors lie below — it no longer floods valleys and cave systems. For a
  tall cascade that keeps pouring, use the **waterfall block**.
- **Doors keep water out**: water and lava never run, seep or settle through a doorway — shut **or open**, any
  kind of door. A door at the bottom of your base holds back the sea, a river or a bog, and opening it lets
  nothing in. A stream an older version let run through a door dries up by itself; water that already stands
  still in a room stays until you clear it (next point).
- **Drying a flooded room**: first close every hole the water came in through (a gap in a wall, a broken
  window). Then put a block into **every** water cell — sand or dirt is cheap — before you mine any of them
  out again: a placed block takes the water's place, and once no water is left the room stays dry. The
  **fluid pump** (see *Scanning & knowledge*) does the same job one cell at a time.
- **Lava and fire burn everybody**: animals, robbers and Guardian machines take contact damage exactly as
  you do (lava −15/s, fire −10/s), so a flooded fire trench really defends a base. Land animals are kept out
  of a lava column anyway and mostly never reach it; what burns is what flies in, what was inside when you
  flooded it, and what gets driven in. Tame companions never burn, creatures that live in lava are at home
  in it, and with **environmental hazards off** (or on a Creative world) nothing burns at all.
- **Tank spiders** (#3096, Justus' idea): a mechanical Guardian spider on eight legs that carries a round brass
  **pressure tank** where a spider has its body. It never bites. It scurries toward you — a bit faster than a Guardian
  robot, still slower than you running — and when it gets within about **3 blocks** it stops, and its tank **swells up,
  hisses and glows**, blinking faster and faster: that is your warning — **run**. After **1.5 seconds** it bursts: a flash,
  a puff of smoke and a pop that throws you back and hurts (up to **45** right beside it, less further out) everyone
  within about **3½ blocks** — but **not** someone behind a wall, which takes the blast. The burst **never breaks a
  block**. Shoot it from far away (it has only 20 health) and it just pops harmlessly and drops its loot; one that bursts
  drops nothing. Tank spiders only come where Guardian machines may roam (never on peaceful worlds), never as the first
  machines you meet on a visit, and only one at a time.
- **Hunter shuttles** (#3097, Justus' idea): now and then during a flight a small Guardian **hunter shuttle** warps in
  (pale steel with a red stripe and a red eye under its cockpit; VEGA tells you). It is a poor fighter — a weak gun,
  and it keeps its distance, circling you. Once it is hurt, or after half a minute or so, it **runs away**: VEGA calls
  it out, and you have about **8 seconds** to shoot it down. Shot down, it leaves wreckage and a little loot — and that
  is the end of it. If it **gets away**, it lands on a planet of the system (the one you were flying at, if it can) a
  few hundred blocks from your base or the landing pads, and VEGA marks its **camp** on the planet map (a red
  robot head with its name, *"Robot camp"* in the legend, also on the compass). There stands the landed shuttle, a **hunter** on guard behind its open hatch, and two
  or three glowing **Guardian bays** — one in the shuttle's hold, one or two beside it — that send out a Guardian
  robot (sometimes a scan-drone) every 45 seconds or so while you are near, one at a time per bay (two on the
  Frequent/Extreme machine settings). **Mine every Guardian bay** (the starter drill does it; each drops circuit
  boards, copper wire and a power cell) and the camp is finished for good — a loot crate appears in the shuttle's
  hold. A defeated hunter never comes back. Hunter shuttles never appear on peaceful worlds, in Creative, with
  space hostiles off or where your ship cannot fight back; at most three camps are open in a galaxy at once.
- **Guardian robots hit hard** (#4674): without armour a sword robot brings you down from full health in about 17 seconds, a
  laser robot in about 33, a hunter in about 11. In **Hard Survival** every Guardian on the ground does **half as much
  damage again** — the Guardian giant and the Guardian train's roof cannons too. The small **scan-drones** stay weak in
  every mode, and Guardian ships in space shoot as in every other mode.
- **Guardian robots carry a sword or a laser** (every world, old or new) — never both, and you see from afar which
  one it is. The robot with the **Guardian sword** has to come close. About every third one carries the **Guardian
  laser**: it stops a few blocks away, shoots from up to **10 blocks** (3 damage per second, half of what the sword
  does) and steps back when you walk up to it. It needs a clear line — **stand behind a wall, a rock or a tree** and it
  cannot hit you. It has the health and the loot of the other one.
- **The Boarding Guardian, the one with the jetpack, is rare** (every world, old or new): light turquoise with red stripes,
  red eyes, an antenna, a rifle and a jetpack on its back. You only meet one at the **giant ship wrecks**, on a planet or
  aboard one in space, and never two at once. It walks until it sees you; then it takes off, circles above you and shoots
  from up to 12 blocks. More health (45) and more Guardian plates than a plain robot. A wall of **four** blocks holds it,
  like a scan-drone.
- **An Archive Guardian guards the old places of the Scout and Pioneer Service** (#4448, every world, old or new): one at
  each **SPS lab**, at each **ruin of a guide tower** and in the **server halls** of the SPS headquarters on Earth. It looks
  like the guard of the core, only without the three golden points on its crown. It steps onto its post when you come
  within about 48 blocks, shoots from up to 10 blocks (80 health, 4.5 damage per second; 100 and 6 on the Frequent and
  Extreme machine settings) and fights only within **14 blocks of its post** — step further back and it walks back to it.
  **Once beaten it never comes back** in that world. It locks nothing: at a guide tower it stands at least 20 blocks from
  the relay console and the capsule tank, so you can always reach them. Like every planet machine it never appears on
  peaceful worlds or in Creative/Sandbox.
- **The Guardian's commanders and the legionary** (#4449, Justus' ideas, every world, old or new — never on peaceful worlds or
  in Creative/Sandbox):
  - In space, about one **drone flight** in five is led by a **commander space drone**: a bigger drone of dark grey blocks
    with a big **red eye** and two long wings with red tips. It brings more drones than an ordinary flight (two more than
    the space-enemy setting's own, four on Normal), has three times a drone's hull, hits harder and flies a little slower.
    It drops more loot. When you shoot it down, the other drones fight on. Your first flight from a place, the quieter
    flights and a sector where you have shot drones down never have one, and a Guardian ship's truce holds for them like
    for every patrol. You can never own or find its ship.
  - On a planet a **scan drone** sometimes comes as a **commander scan drone** — dark grey, a little bigger, with a big red
    eye and long wings — with **three scan drones** around it. Only one such group is near you at a time. While it is
    there, no other machine arrives.
  - Where the planet machines come as **hunters** (the Frequent and Extreme machine settings, the frontier's danger), about
    every fourth hunter is a **legionary**: golden horns on its helmet and the **Guardian spear** in its hand instead of the
    blades on its arms. It has a quarter more health and hits about a quarter harder, and its spear reaches a little further —
    but it still has to come close. It sometimes drops its **Guardian spear**.
- **A Guardian robot left alone fidgets**: standing about, it now and then looks at its hands, rolls its shoulders or
  scans far around — never while it walks or hunts you.
- **Walking Guardian robots stay out of deep water**: like land animals they wade through water **one block**
  deep, but water **two or more blocks deep** is a wall to them (kelp, seagrass and coral under a lake count as
  the lake) — a robot chasing you stops at the shore, and a moat two blocks deep keeps them out (hovering
  scan-drones fly over it). A robot that ends up in deep water anyway — you dug or flooded a pond around it, or
  pushed it in — walks out to the nearest dry ground; one stuck in a flooded pit with no way out shuts down and
  is gone. Robots never appear standing in water.
- **Scan-drones stay over the real ground** (#2950): a drone appears over the **top** of the ground as it is now —
  over a base you raised, never in a tunnel under it — and it needs room for its whole body: a **roof** or a **low
  tunnel** is a wall to it (it still weaves through tree crowns and crosses water). A drone that ends up inside a block
  (you built a roof over it) is lifted back over the ground.
- **Aim at water and lava**: holding a block, the crosshair stops at a fluid's surface and the block goes
  *into* that cell (the fluid makes way) — so you can bridge a lake or a lava field from its edge. Holding
  a tier-3 drill (mining beam, diamond drill) the surface is mineable too. While you are swimming the aim
  still passes through the water to the bed.
- **Sand, ash and snow fall.** Mine the block under a sand column and it settles onto the next floor;
  place sand over a pit and it lands at the bottom. Dropped onto lava it sinks one cell at a time and
  replaces the lava — a slow, safe way to fill a lava lake. Loose ground you never touched stays where the
  world made it, and a carved sand form stays a built thing.

### Fire
- **What burns:** plants, bushes and leaves. Grass and the ground itself never catch, so a fire stays in
  the vegetation it started in — and aquatic plants (kelp, seagrass, coral, water lilies) don't burn at
  all. **Tree trunks don't burn either** — not the ordinary ones, not a giant tree's: a brush or crown
  fire burns the leaves and plants around them and leaves the trees standing (and a log house stays up).
  Only the dead, tainted wood of a poisoned world still burns. Furniture with a job — the wood crate, the
  bed, the stretcher — never catches; a rug does. A burnt block leaves **ash** (collect 64 of it to compact
  into matter dust).
- **Clearing ground for a garden:** a plant you cut grows back on its cell after about 30 seconds — unless
  something stands on that cell at that moment or the ground under it is gone. Cut it and put any block on
  the spot for half a minute, and it stays away. (Burning it off works too: the ash blocks the cell.)
- **Starting one:** hit something flammable with a lit **torch**, shoot it with a **laser pistol** or
  **plasma blaster** or an **atom blaster** (kinetic guns like the scrap or gauss pistol won't ignite anything), or let flowing
  **lava** touch it. Standing in fire hurts (−10/s), so light it and step back.
- **Putting it out:** **hit the flame** to stamp it out, or place **water** next to it. **Rain and
  storms** put out fires under open sky by themselves — but not one burning under a roof or in a cave,
  and the ash-rain of a hot lava world does nothing. While rain is falling on it, wet vegetation won't
  catch at all.
- **It won't burn down the world:** fire creeps rather than sweeping, and stops spreading a limited
  distance from where it was lit. Nothing built is at risk — ships, settlements, stations, factories and
  claimed bases never catch fire, including a village's wooden greenhouse.
- **Warmth:** an open fire is a heat source on a cold world (see the temperature rules above) — a
  deliberate campfire is a real survival tool, not just a hazard.

### Swimming & diving
- Water is not solid: under the surface you sink slowly with gentle buoyancy; hold **Space** (pad A, touch JUMP) to
  swim up and surface, and hold **Crouch** (Ctrl / C, pad B, touch DOWN) to **dive** down. While you swim, the controls
  line at the bottom right names both keys ("Space up · Ctrl/C dive"), and VEGA explains them the first time you swim.
  At the surface you **float** with your head above the water — with or without Space, no bobbing — so floating does
  not use up your suit's air. In a **Creative/Sandbox** world a **double-tap of Space** at the surface lifts you out of
  the water into free flight (the controls line shows "Space×2 fly" there); under water it does nothing.
- Your body **lies in the water the way you swim**: treading water you stay upright, arms sculling and legs kicking
  slowly; swimming slowly is a breast stroke; swimming forward you lie forward in a crawl just under the surface; diving
  you go down head first; swimming backwards you lean back a little. Hold **Run** (Left Shift, or the pad/touch run
  switch) to **sprint swim**: faster, lying nearly level (it uses stamina like running). Other players see you swim the
  same way. Only your figure tilts — you still fit through the same gaps as standing.
- Open a menu (the inventory, the map, the chat …) while you swim and you **stay at your depth** until you close it.
- Swimming against a low bank lifts you out onto the land; at a higher bank, press **Space** while you swim towards it.
  Water **breaks falls**. Deep, swimmable water (lakes, ponds, seas) is common on wet worlds.
  With your head under water your suit runs on its tank — on **every** world, even one with breathable air. On a world
  with breathable air the tank fills up again as soon as your head is back in the air: at the surface, or in a trapped
  **air pocket** (a sunken ruin may have one, see *Lost civilizations*).
- Plants, ladders and shaped blocks standing in water are **under water too**: you swim through a kelp forest
  and your suit air drains inside it — a kelp stalk or a ladder is no hidden air pocket, not even deep inside a
  dense kelp patch (the water runs down every stalk). A **stair, a fence or a lamp** in a pond stands in the water: the
  surface closes around it.
- **Water plants** (kelp, water lilies, coral, seagrass and finger coral) pass the water on to each other, so a dense bed in
  water only one block deep is full of water as well: no dry boxes between the corals, and your air drains in the middle
  of a lily mat like beside it. A water plant with two open sides on the bank stays dry unless the water stands on two
  sides of it. Pick a water plant inside a bed or in open water and its water stays: the hole closes at once. In water one
  block deep the plant grows back there, if its root still has ground (a lily floats on water, so it needs water at least two
  blocks deep); under deeper water only the finger coral does. On dry land a picked plant leaves air like any other.
- Some late suits help you dive: you swim faster, use less air and see farther. They only do so in water and with **all four
  pieces** on; the **Suit** tab tells you when the set is complete.
- **You can fight in the water.** Water dims the view rather than ending it: a few blocks of it are
  see-through, so you can hit something swimming beside you or just under the surface, while a whole lake
  still hides what is on the far side of it — nothing notices you across open water, and you cannot snipe
  through it either.

### Above the atmosphere on foot
- Every planet's air ends at an **atmosphere line** — a fixed height that depends on the planet type (thin air ends
  low, thick air high). Build a tower up past it — or climb one of the rare giant mountains whose summit reaches
  into space — and you are **in space on foot**: a toast says so and names the controls, VEGA explains it the first
  time, and the HUD's location line shows **ZERO-G**. The sky turns black and starry.
- **There is no gravity up there — you float.** Hold **Jump** to rise, hold **Crouch** (Ctrl/C, pad B, touch
  DOWN) to sink faster; let go of both and the suit **sinks slowly back down** on its own — up there the controls line
  at the bottom right names both keys ("Space up · Ctrl down"). Walking off a summit
  edge therefore no longer leaves you hovering in the air. Climbing walls does not work in zero-g.
- **Air:** above the line there is nothing to breathe, even over a breathable world — the suit's oxygen tank
  drains until you are back below it, and your health does not regenerate up there.
- **The safe way back:** a few blocks below the line gravity returns ("Re-entering the atmosphere"). From then
  until you land, the suit's **brake thrusters** keep your fall slow, and that first landing never hurts — however
  high the summit or tower was. The next fall counts normally again.
- On a player-built station, floating out of its gravity box works like zero-g too, but there the suit simply
  hovers (see *Stations*).

### Climbing walls
On planets, moons and asteroids you can **climb any solid wall** — a cliff, a canyon wall, a tree trunk, the side
of a house. Ladders work as before (walk into one and you go straight up); climbing a wall is slower and takes
effort.

- **Grab:** jump at the wall, keep pushing towards it (**W**, the left stick, or the touch stick) and **hold Jump**
  (**Space**, pad **(A)**, touch **JUMP**). You hold on — at the top of your jump, so the jump still carries you up
  first. Walking along a wall never sticks you to it — you have to be in the air — and a one-block step is still
  simply jumped onto. Holding Jump at a wall also catches a fall: no fall damage. **With a jetpack**, holding Space
  keeps you flying; if its suit energy runs out at a cliff, the held Space grabs the wall instead of letting you fall.
- **On the wall you hold on as long as you hold Jump.** Push towards the wall to climb up, pull away from it to climb
  down, move along it sideways — or hold only Jump to hang still. **Let go of Jump and you slide down** the wall
  (4 m/s, never fast enough to hurt; you can still steer sideways); press it again and you stop. **Crouch drops you
  off** the wall (Ctrl/C, pad **(B)**, touch **DOWN**) — from high up, that fall hurts. Reaching the ground puts you
  back on your feet. You stop at the side edge of a wall and under an overhang — there is no climbing along a
  ceiling. Mining, building and tools keep working while you hang there, so a vein of ore in a cliff is in reach.
- **At the top** you pull yourself over the edge by yourself. If there is no room up there (something above the edge
  or above your head) or the edge gives no hold (glass, ice without claws), a message says so — let go of Jump to
  slide back down.
- **A two-block wall needs no climbing:** run at it, jump and keep pushing, and you pull yourself over it on the way
  up. A one-block step you just jump onto, as always.
- **Climbing uses your stamina** — the same stamina running does (see *Running and stamina* below), shown as the
  small bar under the crosshair while it is not full. As it runs low you climb slower, then your view trembles and
  you breathe hard, and when it is gone you **slide down slowly** (never fast enough to hurt). It comes back only
  while you rest — on the ground or on a ladder rung, not running — after a short pause and slowly, so a long run up
  to a cliff leaves less for the climb. How far a full stamina gets you depends on the world's gravity: about 20
  blocks up on a normal planet, roughly twice that on an asteroid, less on a heavy world.
- **Surfaces:** rock, earth, wood and building blocks hold you. **Glass** is too smooth. **Ice** holds only with
  climbing claws. **Sand, snow and ash** crumble under your hands — your grip tires twice as fast.
- **Rain** (an idea of Justus): while it rains — rain, drizzle or acid rain, not snow — **rock, ore, metal and other
  hard blocks** turn slick where the rain reaches them. Your grip then gives out after about **three blocks** on a
  normal planet (fewer on a heavy world) and you slide back down; a slide never hurts. **Earth, grass and wood stay
  rough**, a wall **under a roof** stays dry, and the **climbing claws** hold on a wet wall as on any other. The first
  time you slip, a message says why.
- **Gear:** the **climbing gloves** (Suit research, crafted at the workshop) make your hands tire much more
  slowly; the **climbing claws** (made from the gloves) last longer still and let you climb ice, sand and snow
  like rock. Wear them in a **module** slot; other players see them on your hands.
- There is no climbing in space, in zero-g, in water, in your ship or on a station.
- **In first person you see both hands climb:** whatever you held goes down, your hands reach up hand over hand
  in the rhythm of your climb, reach shorter and shake when you get tired, drag down the wall when your grip is gone
  and press on the edge as you pull yourself up — with the orange pads when you wear climbing gloves. Back on your
  feet, your tool comes back up.
- Other players see you climb — on walls and on ladders — facing the wall. The first time you stand in front of
  a tall wall, VEGA tells you how it works.

### Running and stamina
On foot you can **run**: hold **Left Shift** (rebindable in Settings → Controls) while you walk forward, and you move
about **half again as fast** as walking. On a gamepad, **click the left stick while you move**; on a tablet, tap
**RUN** (above the stick) while you move. Both switch running on until you stop, your stamina runs out or you press
again — standing still, the left-stick click still opens the Actions list. A jump out of a run keeps the speed. You
run only on your feet on the ground — or swim faster in water (the sprint swim, see *Swimming & diving*): not crouched,
on a ladder or a wall, on the rope, flying, gliding, in zero-g, seated or riding.

- **Stamina** is the small bar **under the crosshair**. It appears only while it is not full and fades away again
  a moment after it has filled up. Running and wall climbing use the same stamina.
- A full bar lasts about **8 seconds** of running. When it is empty you simply **walk on** — nothing hurts — and you
  can run again once a **quarter** is back; until then the bar is **orange**.
- It comes back only while you **rest**: walking normally or standing still, on the ground or on a ladder rung. After
  a short pause (about a second) it fills up **slowly** — about **6 seconds** from empty to full. Never in the air.
- Running sounds and feels faster: quicker footsteps, a slightly wider view (the **Camera motion** comfort option
  turns that off), a hard breath when the stamina gets low and an exhale after a long run.
- The first time your stamina runs low, VEGA explains the bar once.
- **Faster than the world loads?** On a slow computer or a slow connection you can reach land that has not arrived yet.
  You do not fall through: you **walk on** (or drive on, in a speeder) at the height of the natural land, a little slower
  the longer it takes, and the prompt says "Stabilising position…". When the land is there you stand on it, or on what
  was built at that spot. Below the ground you keep your height meanwhile. None of this costs health.

### Energy rope gun
A pistol that shoots a glowing **energy rope** which sticks to any solid block up to **24 blocks** away — and then
reels you in. Research it in the **Suit** branch after the climbing gloves (knowledge 45) and craft it at the
**workshop** (iron plates, cable, polymer, an energy cell). It does **no damage** and never sticks to creatures or
players.

| | Mouse / keyboard | Gamepad | Touch |
|---|---|---|---|
| **Shoot** | left-click | RT | MINE |
| **Reel in** | **hold** right-click | hold LB | hold PLACE |
| **Hang** (the winch holds you) | let go of the button | let go | let go |
| **Drop the rope** | crouch (Ctrl / C) | B | DOWN |
| **Hop and let go** | Space | A | JUMP |

- **Where you end up:** aim at the **top of a block** and you land on it. Aim at a **cliff face whose top is free** and
  the rope winds you up to the edge, and you pull yourself over — no climbing gloves needed. Aim **mid-wall** or at a
  **ceiling** and you hang there until you drop or hop.
- **Across a gap:** shoot the far side and hold the button; while reeling you can lean a little left and right.
- **A slack rope** (shot, not reeled) lets you walk and jump as usual — but if you fall more than a block and a half,
  it catches you.
- The rope **lets go by itself** when you walk out of its reach, when terrain blocks the line, when you switch the
  hotbar, enter water, a vehicle, a train, a seat or your ship. It never causes fall damage by itself; dropping it
  high up is an ordinary fall, as with dropping off a wall (crouch).
- Costs **3 suit energy** per shot; hanging is free. Works on planets, moons and asteroids with gravity — not in zero-g
  or in space. A bio-lab **range** modification makes the rope longer. Other players see your rope.
- The crosshair turns **mint green** while a block the rope can hold on to is in reach. The first time a rope holds,
  VEGA explains the buttons once.

### Mining & tools
- Tools have a **kind** (drill/scanner/…) and **tier** (1–5). A block has a **hardness** and may require a
  minimum tool tier; mining accumulates the tool's power until it exceeds the hardness, then the block
  breaks and yields its **drops**. Powerful drills can clear a small radius — the sweep only takes blocks
  the drill could mine directly (same tier rules) and leaves every protected block standing, just as a single
  swing would (towns and the rail line, stations, factories, other players' bases).
- **The game tells you which tool a block wants.** Scanning a block lists a `Needs:` line naming the cheapest
  tool that opens it, and a swing the held tool cannot land is refused by name rather than a bare "wrong tool".
  A drill that is too weak gets "not strong enough … Needs: Titanium Drill". With the wrong thing in hand — a
  block, a weapon, nothing at all — the message says "You need this tool in your hand for that: Basic Drill",
  and if you carry a fitting tool it adds where it is (select it in the quick-bar, or move it there from the
  backpack first). Only a real tier gate (the right kind of tool, too weak) makes VEGA explain it, once.
  The slot you select is the hand you mine with: the game tells the server your selected quick-bar slot every
  time you join a world, so after a restart the tool shown in hand is the tool that swings.
  Tier-2 blocks (machine housings, factory terminals, titanium/platinum/tungsten and the rare ores) will not
  budge for the starter drill — and since titanium ore is itself tier 2, you cannot dig your first titanium on a world.
  It comes from **trade**, from **metallic asteroids** (the ship's scanner shows what an asteroid holds: find
  one with titanium ore and break it with the ship's laser), from **jobs** or from the
  crates of a **giant wreck**. The reliable road is open from the start: the **trade
  console** aboard your ship sells **titanium ore** for credits (short of credits? sell it some iron ore first; a
  general trader and a mining station's ore exchange sell titanium ore too), and a **forge** — a
  workbench craft that needs no blueprint — smelts **2 titanium ore into a titanium plate** on a world (aboard, the
  ship's **refinery module** does it; a forge built into the ship is only decoration). Four plates (plus
  cable, energy cells and four iron plates) and the cheap **Titanium Drill** blueprint, researched at the cockpit, get you
  the drill that opens tier 2. VEGA's tip at the first tier gate names these ways. Steel is not needed for it any more:
  steel takes nickel, which not every star system has.
- **Your first better weapon:** the **gauss pistol** (25 damage, one shot a second) or, up close, the **vibro-knife**.
  Research the blueprint at the cockpit, then build the weapon at the workshop; the vibro-knife needs the **machete**
  blueprint first. After your first few wins VEGA names both once, as long as you own nothing better than the starting
  weapons. If you already know the blueprint of a better weapon, she reminds you to build it instead.
- Some powered drills (titanium drill, mining beam, guardian laser drill) **draw suit energy with every swing**; with
  an empty suit the swing is refused. The basic and diamond drills need no energy, so you can always keep mining.
- **Guardian laser drill** (tier 3; blueprint after the mining beam, built from guardian plates): instead of drilling
  it shoots a thin **blue laser** that takes blocks apart — one block at a time, very precisely, a little faster than
  the diamond drill. (The mining beam clears a 3×3×3 cube; the laser never takes more than the block you aim at.)
- **Guardian sword** (tier 3 weapon; blueprint after the plasma sword, made from the vibro knife and guardian plates):
  a sword with a **blue hologram blade** that hits as hard as the plasma sword.
- **Guardian spear** (#4449, tier 3 weapon; its blueprint is researched after the Guardian sword, the workshop builds it
  from titanium plates, guardian plates, energy cells and a diamond): a long spear with a steel collar and a **blue hologram
  blade** — it hits as hard as the Guardian sword and reaches a little further. A **legionary** drops one now and then.
- **Guardian laser** (tier 3 weapon; no blueprint — the workshop rebuilds it from a **Rusted Guardian plasma**, four
  guardian plates and two energy cells): a weapon with two ways to fire.
  - **Tap** the fire control (**F**, the left click, the pad's fire button or the touch attack button) for a single blue
    laser shot — the strongest pistol shot there is, and it costs a little suit energy like every laser shot.
  - **Hold** it, and after a moment the laser fires a continuous **beam** that follows where you look and burns
    whatever it stays on: machines, robbers, animals. Sweep it from one target to the next. The beam reaches less far
    than the shot (22 blocks instead of 34) and, like the shot, it sets plants alight.
  - The beam **drains suit energy fast** — a full suit feeds it for about nine seconds, a suit battery for about
    fourteen — and energy only comes back aboard your ship or at a heal tank. So the beam is the easy way to fight, the
    single shots are the thrifty one.
  - It **stops by itself at a reserve** of 15 % of your suit's energy and tells you so: you are never left without
    energy for the jetpack. Single shots still work below the reserve. Let go and press again to start a new beam.
  - Other players see and hear your beam. It never hurts a pet, a Quali or a friend the world's rules protect.
- **Atom blaster** (tier 3 weapon; the *Atom Blaster* blueprint after the laser pistol, 100 knowledge; the **workshop**
  rebuilds your laser pistol with 3 titanium plates, 2 energy cells and 2 uranium): the DISTRU-Corporation's yellow
  blaster. It shoots a **green laser** — 48 damage over 32 blocks, harder than the laser pistol (35) and less than the
  Guardian laser's shot (60) — costs 1 suit energy a shot like the laser pistol and sets plants alight like every laser.
- **Rifles** (an idea of Justus): every fighting pistol has a big sister. A rifle **hits harder and farther**, but it needs a
  **pause after every shot**. Over time it does about as much damage as its pistol. So take the rifle for far targets and a pistol
  or a blade for close ones.

  | Rifle | Damage | Range (blocks) | Pause | Suit energy per shot | Blueprint |
  |---|---|---|---|---|---|
  | Scrap Rifle | 16 | 24 | 1.3 s | none | none needed |
  | Gauss Rifle | 33 | 34 | 1.3 s | none | *Rifle Frame* (30 knowledge, after the gauss pistol) |
  | Laser Rifle | 50 | 40 | 1.2 s | 1 | *Laser Pistol* |
  | Atom Rifle | 66 | 40 | 1.2 s | 1 | *Atom Blaster* |
  | Plasma Rifle | 70 | 38 | 1.2 s | 2 | *Plasma Blaster* |
  | Guardian Rifle | 72 | 42 | 1.2 s | 2 | *Guardian Rifle* (120 knowledge, after the Guardian sword and the rifle frame) |

  - **Building one:** all rifles are made at the **workshop**. The scrap rifle needs 6 scrap metal, 2 logs and 2 copper wires.
    Every other rifle needs a **Rifle Frame**, which you build first (1 light alloy, 1 titanium plate, 2 polymers). You keep
    your pistol: no rifle uses one up.
  - **You can press a little early.** Press fire in the last moment of the pause and the rifle shoots by itself when it is ready.
    All weapons share the same pause: switching to another weapon does not make it shorter.
  - **Auto-aim** with a rifle takes the target closest to your crosshair, and only if it stands near your aim line. You see the
    **health bar** of the target you shoot at, even far away.
  - **The Guardian rifle has a beam too:** hold the fire control and it burns whatever you look at, up to 32 blocks away. It is
    weaker than the Guardian laser's beam but reaches farther and needs less energy. It stops at the same reserve.
  - **You hold a rifle with both hands.** When you climb, swim or sit, one hand lets go. Other players see you lift the rifle to
    your shoulder when you shoot.
  - A rifle sets plants alight when its pistol does. Your robot can carry one too; it is then about as strong as with the pistol.
- **Things that float** (late in the game you can learn to make them): weapons and tools made of stones with red signs. You do not
  hold them, they **float around you** and your hands stay empty.
  - **A weapon** floats as an open ring or triangle round your crosshair. One stone after the other shoots. A stone that has just
    shot is **dark**; when it glows again, it is ready.
  - **A tool** floats low on your right. The drill's stones spin while you mine, the scanner's eye opens when it looks at something,
    and the pump's stones run while it pumps.
  - When you switch, the stones fly together and click. When you climb, they fly away, because you need both hands.
  - Other players see the stones beside your head. With **Reduced effects** the stones hang still and only glow.
- **Energy bow** (tier 3 weapon; blueprint after the laser pistol, 110 knowledge; made at the **workshop** from 4 carbon
  composite, 3 cables, 2 energy cells and 2 crystals): a bow with a **string of pure energy** that shoots **arrows of
  light**. It is the one weapon you **draw**:
  - **Hold** the fire control (**F**, the left click, the pad's fire button or trigger, or the touch attack button) to
    draw the bow — it comes up to your eye and your other hand pulls the string back. **Let go** to shoot. Nothing
    happens on the press itself.
  - **The longer you draw, the harder and farther the arrow flies.** A full draw takes just under a second (you hear a
    soft tone and the arrow trembles): **60 damage over 36 blocks** — as hard as the Guardian laser's shot and farther
    than any pistol. A quick tap is a weak arrow: 18 damage over about 11 blocks. In between it rises evenly
    (half a draw: 39 damage, 23 blocks). While you draw, the crosshair marks a target only once your draw reaches it.
  - You can **hold a full draw** as long as you like and wait for the right moment. Switching to another item, opening
    a menu or sitting down lets the string go slack without a shot.
  - **Every arrow costs 1 suit energy**, whatever its draw — a full draw is the thriftiest shot in the game, a hail of
    taps the most wasteful. With an empty suit the bow does not draw and tells you why.
  - Arrows cannot be shot faster than about every 0.4 seconds, and the server never counts a draw as longer than the
    time since your last arrow — fast arrows are always weak arrows.
  - The arrows are pure light: they **set nothing alight** (unlike the lasers and the plasma blaster).
  - Other players see your figure shoot the bow and see and hear your arrow (the slow draw itself only you see). It
    never hurts a pet, a Quali or a friend the world's rules protect. Your **Bodyguard Guardian** can carry the bow too (see
    "Gear for your robot").
- **A full backpack does not stop you.** When neither your inventory nor (while aboard) the cargo hold has
  room, the block still breaks and the drop lands at your feet as a small **block packet**. Packets stack —
  everything you dig nearby joins the same bundle — and once you have space again, walking near one pours it
  back into your inventory automatically. Packets stay where they are until collected, saving and reloading
  included. Out in space (EVA, ship hulls) there is no ground to drop onto, so a full pack still refuses the
  break there and the block stays where it is.
- Ship hull, station, settlement and other players' protected landing zones cannot be mined — **except
  plants**: you may always pick flora, wherever it grows (that is what makes a settlement greenhouse worth
  visiting), you just cannot take the building apart. The same goes for **snow a snowfall left** and a festival's
  gifts: they come and go by themselves, so you may shovel a drift off a village path. In a **grown village** only its houses, roads, yards and farms
  are protected — the open corners between them are ordinary ground you may dig and build on. **What you build in a village stays yours:** a floor you lay
  in a lane or a wall you put up in front of a hut can be mined again like any block of yours. The village's own
  houses, fences and the ground it stands on stay protected — you may paint them, but painting never makes them yours
  to mine.
- **Your own landing pads:** next to your base you can build up to four pads of your own and decide who may land there —
  see *Landing pads at your base*.
- **Landing pads stay clear.** Nobody builds in a landing pad's square (17 × 17, 16 blocks up) — except admins, and in
  singleplayer you are the admin. Build there anyway and the game says once per pad that the pad is now **built over**
  (#3146): no ship lands on it any more — no travelling trader, no other pilot, no landing that picks a pad for you — and
  picking it by hand is refused; the landing map and the planet map show it as *built over*. Your own parked ship keeps
  its pad. Clear the blocks and the pad is open again. Paving the pad's ground itself and open props such as torches or
  flowers do not count — nor does weather snow drifting onto the pad, or water or lava running onto it (#3176).
- **Landing pads are on dry land whenever the world offers any** — the pad search looks in every direction,
  and on ocean worlds further. A pad that still sits in open sea rises on a small island (beach, grass, a few
  plants); only in shallow water does the ship park in a dry shaft on the seabed. The approach map draws such
  pads **blue** and says how deep the water is ("underwater · seabed · 6 m"); your first landing and any
  landing you do not pick by hand prefer dry ground.
- **Never in the lava.** On worlds with lava seas, rivers or lakes a pad over lava stands on a **basalt island**. Worlds
  created before that change keep their pads: a pad there that lies in lava is drawn **orange-red** ("lava!"), you can
  only land on it when every other pad is taken, and a ship that was parked on one is moved to a free pad the next time
  the world loads — you wake up aboard.
- **Your ship is a real parked object** on its landing pad (pads are naturally flat) — or, if you landed it yourself from the
  air, on open ground (see §3 → *Flying over a planet*). It stands on its legs, with a ramp down from the hatch. You can
  **furnish the interior**: place blocks in free cabin space (and mine those again) — they stay with
  the ship across launches, landings and the walk-in interior. The hull is dented only out in space (combat,
  asteroid rams — see *Repairing your own ship* below) and ship modules (medbay, cockpit, …) cannot be removed.
  Walk up the ramp and through the hatch to enter.
- **The jets scare the wildlife** (#3149). When a ship touches down or lifts off — yours, another pilot's or a travelling
  trader's — every wild animal within about 24 blocks of the pad, fliers too, is startled awake and runs away from the
  pad for a while. Pets, hostile animals and the giants don't care. Nobody gets hurt.
- **Grow your ship**: on a spacewalk you can build onto its hull (and cut hull cells out of it); from inside you
  can keep building outward — up to **15 × 15 × 15 blocks** in all. A **door** you build into the ship is a real
  door (you see its frame and door while aiming — in the cabin and on a spacewalk alike —, it opens and closes, it
  shows on the ship in flight, and mining it gives it back; on a spacewalk aim at the door itself). Out in space a
  closed **energy door** shows its **blue field** (on the ground the field shows only while it is open); sliding,
  hinge and wooden doors show their closed panels. Your ship's **rear hatch** is a **closed door** in the flight view
  and in the lift-off and landing scenes (#3159) — shut, as on the ground, exactly on the hatch whatever leaves or
  blocks you build around the stern (in the lift-off and landing scenes your ship flies with all its own doors); on a
  spacewalk it stands open and a cyan light marks it. A ship with an open cockpit has no hatch: there the light floats over
  the empty seat.
- **Sloped edges** (#4762): the ready-made ships have sloped roof and belly edges, thin wings, a coloured stripe and a few
  small parts such as vents and an antenna. Ships you already own get them too; everything you built, painted or hung up stays
  as it is. Build a block against a sloped edge and that edge becomes a full block, so nothing stands over a gap; a small
  part beside your block, or inside a room you build onto the hull, disappears. You can also take a small part out by hand or
  build in its place. Take your block away again and the slope is back after the next landing or start. The air in
  your cabin does not change. New **wrecks** look like that too, wrecks that already stand in your world stay as they are.
- **The ship's own door follows your hull** (#4669). Cut the blocks beside the hatch out and it grows with the opening
  (up to three blocks to each side); wall a part of the opening up and it gets narrower or moves into the part that is
  still open. Close the opening completely, or take the whole wall around it away, and the hatch is gone — a message says
  so — until there is a doorway again. If you take the ship's **whole old rear wall out** and build further out, the hatch moves
  by itself into the **outermost opening straight behind it** that closes your ship: up to 7 blocks wide, with a floor, a
  wall at each side and a block above, at most 3 high. An open deck or porch outside does not count. Only walls and other airtight full blocks close the doorway; a lamp, a plant or a
  slab gets "A door is standing there". A hull block you cut out always goes back in.
- **Take the ship's own door out**: aim at it from the cabin or beside your landed ship and mine it. You get an **energy
  door**, and the hatch stays out — also after a restart, a flight or a change of ships. Hang an energy door into the same
  opening and the whole hatch is back. Or hang **one energy door** in any other opening of the hull that is 2 to 7 blocks
  wide: the hatch hangs there from then on and fills it whole — close that opening, and the hatch is gone until you open
  it again. An opening one block wide gets an ordinary door. The cabin your ship
  came with keeps its air without a door, rooms you build on only when everything is closed. On a spacewalk the hatch
  cannot be taken out, and nobody else can take yours. In flight your ship then shows the open doorway.
- On a ship you built yourself the wall beside a door takes a block again as well; only the door's own column stays free.
- An extension counts as ship and has **air only when it is sealed** — airtight walls (glass counts) and a door in
  every opening; step into an open one and your helmet goes on. Walking through your hatch into a sealed extension
  keeps you inside the ship; a spacewalk starts only when you leave the ship's blocks.

- **Quartz and lapis lazuli** (worlds created since generation 53; an older world keeps exactly the ores it had):
  **quartz ore** — white crystals in grey stone — lies from about **6 blocks** under the surface on rocky, desert, icy
  and highland worlds, on crystal worlds, on Earth, Mars and the Moon; **lapis lazuli ore** — deep blue with golden
  specks — is much rarer and lies from about **22 blocks** down, mostly on rocky, highland and ocean worlds. Both open
  to any drill (tier 1) and drop the gem itself — **quartz** or **lapis lazuli** — with nothing to smelt. The ore
  scanner shows quartz in white and lapis lazuli in deep blue. Build with them (see *Craftable block shapes*) or
  sell them: vendors who deal in ores take both, and lapis lazuli is worth about three times as much as quartz.

### Blast Cube (Sprengwürfel)

A cheap blast block for clearing ground fast (#4096–#4100). One cube, one blast — it is used up when it goes off.

- **Crafting:** by hand, no station and no blueprint — **1 sulfur ore + 1 carbon + 2 plant fibre → 2 Blast Cubes**.
  All three come with the starter drill.
- **Arming:** place it like a block, look at it and press **E** (the HUD shows "E: Arm"). Its detonator lamp blinks red
  and beeps for **three seconds**, faster towards the end — then it goes off. **Fire, torches and lava never set it
  off**, and a thrown cube lands as an item like every thrown block.
- **Defusing:** mine it while it beeps — the countdown stops and you get the cube back. An unarmed cube mines like any
  block.
- **The crater:** a sphere of **radius 4** (9 blocks across) around the cube, with a fireball, a shock ring, flying rubble
  in the colours of the blasted ground, smoke and a scorched crater mark. **Hard blocks stay standing** — anything that
  needs a tool of tier 2 or more (titanium and diamond ore, obsidian …) is uncovered, not removed; water and lava stay
  too. **About every third removed block** drops its normal yield, all in **one pile** in the crater; plants are blown
  away and a crate in the crater spills what it held.
- **Chain reaction:** another Blast Cube inside the crater is not destroyed — it goes off on its own **half a second
  later**. At most **eight cubes go off per second** in one world, the rest wait their turn (a long row rumbles off one
  after another). The terrain blaster sets a Blast Cube off the same way.
- **It never hurts anyone.** Players are never damaged or pushed. **Hostile** animals, planet machines and bandits within
  6 blocks of the cube (two blocks beyond the crater) are **shoved away and dazed for about two seconds** —
  never hurt; companions, pets, peaceful animals and residents are left alone.
- **Where it works:** like the terrain blaster — ships, settlements, stations, protected structures, someone else's
  base, a busy landing pad and an owner-locked crate are never touched (a cube that stands on such ground cannot be
  armed: "A Blast Cube can't be armed here."). Not in space, in a station, in a ship's interior or as a guest aboard a
  friend's ship. A cube counting down when the server stops is simply unarmed after the restart.

### Signal Pistol (Signalpistole)

A firework you can shoot into the sky — to celebrate, or to show your friends where you are (#4104–#4108).

- **Crafting:** at the workshop, no blueprint — **2 iron plates + 1 cable + 2 sulfur ore → 1 Signal Pistol**.
- **Firing:** select it and **right-click**. A signal rocket whistles up and bursts **36–46 blocks** above you in a big
  firework. It needs **no ammunition**: each shot costs **5 suit energy**, then the pistol **reloads for 10 seconds**
  (pressing it earlier shows "The Signal Pistol is still reloading (N s)").
- **Always up:** the rocket leaves where you look, but never flatter than **60° above the horizon** — aim at the ground
  and it still rises steeply.
- **The firework:** every burst rolls its own pattern — a sphere, a chrysanthemum with light trails, a tilted ring, a
  golden willow that drifts down, a crackling glitter burst or a two-colour shell — in **1–3 random bright colours**. The
  land below lights up in the burst's colour; by day coloured smoke clouds stay behind. **Everybody within about 320
  blocks sees the same firework.** The bang arrives a moment later the farther away you stand.
- **A signal for friends:** your **allies and crew** on the same planet get a blinking **ping on their compass and map**
  at your spot for 30 seconds, and VEGA tells them: "Marcel fired a signal rocket. I've marked the spot on your compass."
  They get it however far away they are. Other players nearby only see the firework.
- **Villagers look up:** residents within 64 blocks of a burst stop for a few seconds and look up at it, a hand shading
  their eyes.
- **Under a roof** or in a cave the rocket pops harmlessly under the ceiling. **Not** aboard a ship, on a station, in
  space or with your head under water ("The Signal Pistol only fires outdoors on a planet or moon …").
- **It never hurts anyone** and changes no block — it is a toy and a signal, not a weapon.
- **New Year:** while the New Year festival is on, the **villages launch their own fireworks at night** — a volley every
  8–20 seconds from the village square, wherever a player is near.
- **Graphics settings:** the firework scales with the quality preset (High about 170 stars with light trails; Potato
  about 60 and no glitter stage; the browser version never draws the trails). *Reduce flashes* dims the flash and the
  light; *Reduced effects* halves the stars.

### Inventory & cargo hold
- Your **inventory** is your personal backpack — **36 slots** since 2026-09 (a nine-wide grid: the
  **quick-bar** row of nine, the on-screen hotbar, under a line, and 27 backpack slots above it). It travels
  with you everywhere. Older saves are simply widened. On the **Backpack** tab, click a slot to pick its item
  up and a second slot to put it down or swap — the same by touch and with a gamepad (A picks and places).
  With the **mouse** you can also **drag** an item from one slot and drop it on another. Resting the mouse on a slot
  shows a small card with the item's name and what it is for; for a piece of gear you can wear, the item's page also
  shows **how it compares with the piece you wear in that slot** (▲ better, ▼ worse, number by number).
  **How much one slot holds:** building blocks, ores and materials **1024**; **food, baits and data fragments 99**
  (20 before 2026-10 — an old stack of 20 fills up as you pick more up); medpacks 20; VEGA's memory fragments and
  SPS access codes 10 (they are meant to be rare); tools, weapons and suit gear one each. Machines, energy cells and a
  few other parts have smaller stacks of their own.
- **Where a find goes:** whatever you mine or pick up first tops up a stack of the same thing you already carry, and
  only then fills the first free slot. So if a stack of it is already in the backpack, the find goes there and the
  hotbar does not change, even with a free quick-bar slot. The pickup row above the hotbar then reads
  **"+1 Pale wood log · in your backpack"**, and the first time it happens VEGA tells you once where your find went
  (2026-10). Put a backpack item on the quick-bar by clicking it and then a quick-bar slot.
- **Your credits are not in the backpack.** Credits (the in-game currency, short **Cr**) are a number that belongs to
  you, not an item: they take no slot, cannot be dropped and are never lost. The Inventory's overview (beside your
  figure) shows them.
  How you earn and spend them: §5 → Trade → *Vendors / market*.
- **More room in one slot — the storage bag** (2026-11): a bag in your backpack holds up to **1000 items** of any kinds
  and takes one slot. Pick it on the **Backpack** tab and press *Open the bag*, or hold it and right-click. See §5 →
  Survival → *Storage bag* for the details (and the **transport crate**, the crate you can carry with its contents).
- **Suit gear works only while you WEAR it** (2026-09; before, a piece worked anywhere in the pack). The
  Inventory's **Suit** tab shows the worn slots around an outline figure (2026-10), and your **real figure** in what
  you wear stands in the right column (2026-12): **head** (helmet or titanium helmet),
  **chest** (chest armour, titanium chest plate *or* the stealth suit), **legs**, **feet** (boots, **spring
  boots** or a set's own boots), **back** (the jetpack, the **glider** *or* the **rocket hang glider**), **tank** (one oxygen tank), **liner** (one suit liner)
  and **four modules** (lamp, extractor, a radio, the radar scanner, the climbing gloves or claws, the suit
  battery). **Click a slot** — empty or not — and a list shows every piece that fits it, with what it does and
  where it lies: in your **backpack** or, while you are aboard, in the ship's **cargo hold** (you can wear
  straight from the hold). Pick one to put it on (whatever was worn there goes to your backpack), or **Take off**.
  Nothing fitting yet? The list says so and its button jumps to the recipe. Worn gear **stays with you** when
  you stow, stash or die. The status line above the figure shows what the worn gear gives you: **armour**
  (pieces add up, capped at 75 % — the full titanium set reaches the cap), **maximum oxygen** and **insulation**;
  the HUD oxygen bar's full mark is your real maximum. Below the figure, *Can be used actively* lists the worn
  gear you switch or fly yourself, with its key. The first time you open an old save, your best helmet, tank,
  liner, jetpack, armour and modules are put on for you; a new pilot starts with the suit lamp already worn.
- **Active gear in the HUD:** right of the quick-bar a small **gear strip** shows each worn piece you use
  yourself — the **lamp** (on/off, **L**), the **jetpack** (lights up while thrusting, shows the suit energy;
  hold Jump in the air), the **stealth suit** (on/off, **B**), the **glider** (lights up while gliding; hold
  Jump while falling), the **rocket hang glider** (lights up while it climbs and while it glides, shows the suit
  energy) and the **grav boots** (they show how strong the pull is here, for example *0.4 g*). On touch, tap the
  lamp or the stealth icon to switch it; a tap on the grav boots tells you how high you jump here. The strip takes none of the nine
  quick-bar slots — the tool in your hand stays where it is — and it is hidden while you wear none of them.
- **The suit gear at a glance:**
  - **Titanium helmet / chest plate / leg plates / boots** (tier 2, workshop; blueprints after the helmet, the chest
    armour, the leg armour and the boots): more armour and warmth than the iron set; the titanium boots also land a
    little softer than the plain boots.
  - **Guardian helmet / chest plate / leg plates / boots** (workshop; the *Guardian armour* blueprint after the
    titanium chest plate): built from **guardian plates** — robot metal that scan drones, guardian robots, hunters and tank
    spiders drop when you defeat them (traders also sell a few now and then). As strong as titanium, a little less
    warm, and the chest plate keeps out a little poisonous air. Dark plates with small blue lights — the old light of the
    escort wing (#4502). Every Guardian item you own glows blue, its beam too; the Guardian's own robots still carry
    their swords, spears and lasers in red.
  - **DISTRU protective suit** — **hood and mask** (head), **suit** (chest), **trousers** (legs) and **boots** (feet)
    (workshop; the *DISTRU Protective Suit* blueprint after the Thermo Liner, 60 knowledge; made from polymer, carbon,
    sulfur, glass for the eye strip and a little cable). The yellow work suit of the DISTRU-Corporation: about as strong
    as the iron set, and each piece keeps out a little corrosive air. Wear **all four** on a world with **toxic air** and
    the suit **filters the air**: your oxygen does not run down (the tank even fills up, the oxygen bar says *DISTRU suit
    filter*) and the corrosive air cannot hurt you. Toxic water still burns, and under water, on a spacewalk, above the
    atmosphere and on worlds without air the tank counts down as usual. Three pieces do nothing special. The backpack
    and the hose belong to the suit, so the back and tank slots stay free for a jetpack and a tank.
  - **What armour looks like on you:** a chest piece plates your **upper arms, forearms and waist** too, a leg piece
    your **shins** — so a full set covers most of your figure (your joints and hands stay free). Every set has its own outline:
    the iron set is plain, the titanium set has a crest, a visor brim and two-tier shoulder pads, the guardian set
    a helmet closed at the front with a narrow blue slit before the eyes (#4679), cheek guards, short fins on the crown
    and stepped shoulders, the Sounders' obsidian set its tall ear fins and
    domed shoulders, the DISTRU suit a closed yellow hood with a black breathing mask, two tubes at the cheeks and a
    glass eye strip, a black backpack with a hose and black boots. Two suits are **closed**: under the chest piece of the
    DISTRU suit and of the Ressaw diving suit your arms and hands are the suit's own (yellow with black gloves, milky
    white with purple gloves), under the leg piece your legs and knees — in first person too, whatever colour or painting
    you wear. Take the piece off and your own look is back. The **obsidian boots** come with the obsidian armour's blueprint; the quiet steps of the
    obsidian set still need only helmet, chest and legs.
  - **Robber disguise** — the **robber mask** (head, with two breathing filters) and the black **robber jacket**
    (chest), sewn by hand from **robber cloth** that robbers drop. They protect you not at all, but wearing **both**,
    a robber who walks up takes you for one of his own and walks on (see §5 → Bandits).
  - **Flower wreath** (head) and **flower bracelets** (chest, instead of a chest plate), woven by hand from **blue
    blossoms** — every bellflower you pick gives one. Vendors take **10 %** off what you buy for the wreath, **15 %**
    for the bracelets, **25 %** for both — and your allies near you get it too (see §5 → Vendors / market). What a
    vendor pays you for your goods stays the same.
  - **Spring boots** (feet; blueprint after the boots): jump about 60 % higher and land 50 % softer — the coils
    under the boots stretch when you jump and squash when you land.
  - **Grav boots** (feet; workshop; blueprint after the spring boots, 80 knowledge; made from your spring boots, four magnets,
    three titanium plates and an energy cell): they push you off the ground.
    - **Hold Jump** for the full jump, tap it for a small one. They always push equally hard, so you fly highest where the pull is
      weak: 2 to 3 blocks on a heavy world, 3 on one like Earth, 6 at half the pull, 8 and more on an asteroid.
    - **After a deep fall** (four blocks or more) **you bounce**, again and again and lower each time, until you stand. Hold Jump
      for a higher bounce. Hold **Ctrl / C** (pad **(B)**, touch **DOWN**) as you land and you stay on the ground.
    - A fall costs you almost nothing: 95 % of the damage is gone.
    - They do not bounce in water, on ladders, walls and ropes, on a train, on a giant's back or while a menu is open. With the jetpack,
      the jump comes first and the thrust starts when it runs out. In the glider the wing wins.
    - Your **robot with a jetpack** waits while you hop, and flies up once you stand up there or stay up for a second.
    - No bouncing for you? *Settings → Accessibility →* **Grav boots: bounce** off. The high jump and the soft landing stay.
  - **Jumping on flat ground never hurts**, in any boots and on any world. Jumping down over an edge is a fall like any other.
  - **Glider** (back, instead of the jetpack; blueprint after the jetpack): while falling, hold Jump — the
    wings unfold (once you drop more than about a block and a half below where you left the ground, or at once
    if you press Jump again in the air, so an ordinary hop with Jump held stays a hop) and you glide forward slowly, steering where you look (forward goes a little faster, back
    brakes, left/right drift sideways; strong wind carries you along), using **no** suit energy. Let go of Jump
    and the wings fold. It needs air: on airless worlds, above the atmosphere, in space and under water it stays
    folded. Landing from a glide does no fall damage, and opening a menu mid-glide keeps you gliding.
  - **Rocket hang glider** (an idea of Felix; back, instead of the jetpack or the glider; blueprint after the glider, built
    from a **jetpack** and a **glider**): fly up by rocket, then glide far under a wide wing.
    - **Up:** hold **Jump** (Space, pad **(A)**, touch **JUMP**) in the air. It climbs like the jetpack and uses the same
      suit energy.
    - **Gliding:** let go of Jump high up and the wing opens by itself. Do nothing more and you hang upright and sink gently
      straight down — so you land where you let go. **Forward** lies you down and glides, faster than a walk;
      left and right drift, back brakes; strong wind carries you along.
    - **Down fast:** hold **Crouch** (Ctrl, in the browser **C**; pad and touch: the crouch button). The wing folds and you
      drop, never so fast that the landing hurts. Let go and it opens again, if there is still room below.
    - **Energy empty?** The wing opens by itself, even while you still hold Jump. Let go of Jump once before the rocket can
      start again.
    - An ordinary hop or a small step down keeps the wing folded: it opens only with more than five blocks of free air below
      you. In the air of a planet no fall with it hurts you.
    - **With grav boots** on your feet: the boots jump first, then the rocket takes over while you hold Jump. After a flight you
      land standing. A short fall, too low for the wing, still bounces.
    - **With a rifle:** while the wing is open your left hand holds the bar, and the right one the rifle. You can shoot.
    - The wing needs **air**. On airless worlds, above the atmosphere and in space it is only a jetpack, and a fall hurts as
      always. A menu opened in flight lets you sink gently under the wing.
    - With a full suit at normal gravity it goes about 70 blocks up and about 350 blocks far; with the suit battery
      about 110 up and about 540 far.
  - **Suit battery** (module; blueprint after the jetpack): suit energy 150 instead of 100.
  - **Radar scanner** (module): while worn, the round compass also shows **creatures** within ~64 m (hostile
    red, the others green) and **other players** (cyan), with a soft blip when a hostile comes into range. The
    first time something hits you while you wear none, VEGA tells you that it exists — once you know the titanium
    drill's blueprint or own a drill that good, because its parts need one.
  - **Stealth suit** (chest): **B** switches the cloak on and off — hostile creatures stop noticing you while it
    drains suit energy; it ends by itself when the energy runs out. Other players cannot see you while it is
    on; in the third-person view you see yourself as a faint shimmer.
- Your ship's **cargo hold** is bulk storage that belongs to the ship (48 slots, growing with cargo-hold
  modules) and is shared by everyone aboard that ship.
- **What goes where:** mined and crafted items fill your inventory first and only spill into the cargo hold
  once it's full (and only while you're aboard). Salvage you scoop up while flying in space goes straight
  into the cargo hold. While you're aboard the ship, crafting draws from **both** at once. Asteroid ore that
  finds no room **floats at the rock** instead of vanishing; a tractor beam pulls it in from 16 m, without one
  you fly through it. Floating salvage survives a landing and a server restart — it is still there when you
  launch again.
- **Stow everything in one go:** aboard, press **H** (anywhere in the ship with no storage crate in reach) — or
  **E** at the cargo station, which opens the **Cargo Hold** page. "Stow all" moves your loose **materials,
  components and blocks** into the hold; your tools, weapons and suit gear stay with you (a spare helmet too), and
  so does **the stack in your hand** (the selected quick-bar slot) — the rest of the quick-bar is stowed, because
  what you pick up lands there first. A line says what happened: how many stacks went in, "the hold is full"
  (the rest stays in your backpack) or "nothing to stow".
- **Moving things by hand:** open the **Tab menu → Inventory**. It opens on your **backpack** grid, which has a
  **"Stow all materials in cargo"** button. The **Cargo Hold** page shows the hold's **used/total** capacity,
  **"Stow all materials in cargo"** and **"Take all out"** side by side, and lists the hold stack by stack — each
  with a **"Take"** button that moves **exactly that stack** into your backpack (hold **Shift** while clicking it
  to take every stack of that kind). Select an item — a backpack slot, or a stack's card in the hold — and the
  detail pane offers the finer moves, in the direction of the page you're on (backpack → hold, hold → backpack):
  **"This stack"**, **"All of this kind"** (when there is more than one stack) and **"How many?"** with **1**,
  **5** and **half** — so with 20 portions of food in the hold you can take 5 along and leave the rest. All of it
  works with mouse, gamepad and touch alike. Only what fits moves; a full hold or backpack says so. These only
  work while you're aboard (in flight or standing in the landed cabin); on foot the cargo page says so.
- **Finding things in the hold and the backpack:** the **Cargo Hold** page has a **search box** (name or category), a
  **◀ category ▶** filter that steps through *All categories* and the categories in your hold, and an **order** button
  (as stored → category → A–Z → amount). The **backpack** has the same search and filter: the slots stay where they are,
  the ones that don't match are dimmed.
- **Auto-stow (optional):** turn on *Settings → Game → "Auto-stow into cargo on boarding"* to have loose
  materials moved into the hold automatically each time you board (it says what it stowed, and nothing when
  there was nothing to stow). Off by default.
- **Sandbox: All items.** In a Sandbox world (or while an admin gave you the Creative mode) the Inventory has an
  **All items** page: every item of the game, searchable and with the same **◀ category ▶** filter, ordered by
  category and A–Z in your game language — pick one and **Take 1** or take a full stack. Nothing has
  to be crafted.
- **Sandbox: crafting is free.** In the same mode every recipe can simply be crafted — no materials, no blueprint,
  no workbench in reach, a full stack per order — and the craft panel says so instead of "Materials missing". The
  only refusal left is a full inventory.
- **Every tool looks like itself in your hand:** the titanium and diamond drills, the mining beam, each pistol, rifle and
  blaster, the machete, vibro knife and plasma sword, the wooden pickaxe, club and spear and the advanced scanner all
  have their own model. The shock and energy gloves sit on both hands. Every blade — the plasma sword too — is swung;
  only the guns kick back when they fire.
- **Every gadget looks like itself, too:** the binoculars (the thermal ones with glowing orange lenses), the camera,
  the field medkit with its glowing cross, the stasis projector with its ring, the terrain blaster, the fluid pump,
  the terrain and weather scanners, the creature translator, the paint brush, the shaping tool, the form stencil, the
  blueprint tablet, the rail linker, the sampler, the remote control and a little toy cab or wagon for the monorail
  items — no more one emitter for all of them.
- **Tools are made of something:** the handle of a wooden tool shows its grain, metal its brushed surface, rubber
  grips, glass lenses and glowing energy parts each have their own look. In the texture editor the group *Tools in
  your hand — materials* holds these twelve surfaces; a texture pack can repaint them.
- **Everything else is a little model in your hand, too:** the speeder and the boat show a miniature of the vehicle,
  seeds, saplings, leaves, torches and lanterns show the plant or lamp as it stands in the world, ores (and silicate
  and carbon) are a small lump of their rock — each ore always the same lump, resting on your open hand — and every
  other item — materials, components, food, bait — is held as its inventory picture made solid, pixel by pixel. Other
  players see the same in your hand. Only an item without any picture leaves you with the bare hand.
- **A block looks in your hand the way it will look once placed:** a dyed block shows its colour, a glowing block its
  light colour, a block with a form (slab, stairs, sphere, your own forms …) shows that form from the side, and a
  painted block wears its picture. Beds, campfires, rugs, flower pots, ladders, staircases, stretchers and trapdoors are
  held in their placed form too. Turning with **R** still shows only in the placement preview, not in your hand.
- **Your suit hand holds everything:** in first person the hand and forearm of your suit (with your own arm painting)
  hold every item — a tool, gadget or weapon in the fist round its handle (both scanners have one), a block, vehicle or ore on the open hand, a material or
  some food at its lower edge, a plant by its stem. In third person your figure carries what it holds in front of it
  instead of letting it dangle; other players see that too.
- **Switching takes a moment to look at, never to use:** when you pick another quick-bar slot, the old item goes down
  and the new one comes up into your hand (a quiet sound plays). Scrolling quickly through the slots only takes out the
  last one. Using the item while it is coming up skips the rest of the animation — nothing ever waits for it. With
  *Reduced effects* (Settings → Accessibility) the item changes at once.
- **A little show once it is in your hand:** a **drill** you take out does a short test spin (its bit whirrs up and
  winds down), a **gun** is tipped and your free hand comes up and racks it once (just for the look — there is no ammunition), and a **blade** is
  twirled — now and then also while you simply stand holding it. The drill's bit also **spins while you mine**. It is
  all for fun: using the item stops it at once, and other players (and robbers with their blades) do it too. With
  *Reduced effects* there is no show.
- **Throwing things away:** select an item in the **Inventory** or **Cargo Hold** tab and press **"Throw
  away"** — it asks once ("Really throw away?"), and the second click destroys *every* stack of that item.
  This cannot be undone and gives nothing back. Your starting equipment (drill, scanner, suit lamp, machete,
  sidearm) has no such button, so you can never leave yourself without a way to dig or a way to see. (To put
  **one piece of food on the ground** for a begging herd, use **Feed** — **Q** — instead; see §5 → Creatures.)
- **When everything is full:** if your backpack *and* your hold are full, whatever you mine or craft next is
  simply gone — the game warns you when that happens, so throw something away or empty the hold first.

### Hotbar slot actions (swap · colour · form)
- Press **middle mouse** (rebindable: Settings → Controls → *Hotbar slot actions*; gamepad: **R3**; touch:
  the **…** button beside the hotbar arrows) while playing on foot (or
  during an EVA) to act directly on the **selected hotbar slot** — no trip through the Tab menu. A **radial
  menu** opens around the screen centre: **Swap** on top, **Colour** on the left, **Form** on the right and
  **Close** at the bottom; quarters that don't apply to the held item stay visible but dimmed:
  - **Swap** — a grid of all 36 backpack slots; pick one and it exchanges with the hotbar slot (an empty slot
    simply receives the item). *Remove from quick-bar* stows the slot into the first free backpack slot.
  - **Colour** — only for a dyeable building material: the familiar swatch palette (20 colours, among them a warm
    white and an amber for cosy room lights) recolours the **whole stack** in place. **Dye** is free; **Glow** turns the stack into coloured light sources and costs **one
    crystal per block** (the button shows the cost, and the panel refuses if you're short). A glowing block
    **shines in its light colour itself** — it blooms like a lamp and stays visible at night and from afar — and
    lights everything around it in that colour (glowing glass takes the colour but stays a frosted pane). **Glass and the
    light fixtures dye too**: dyed glass stays frosted, just coloured (the blueprint-gated **Clear Glass** — two glass + one polymer at the workshop — is the see-through exception for canopies and domes, and dyes too); a **dyed lamp casts light in its dye
    colour** (no crystal needed — it already is a lamp); a dyed torch burns with a coloured flame. Doors
    can't be dyed (they're moving fittings, not blocks). Under **My
    patterns** your saved paint designs (see §5 → Paint tool) apply to the stack as an **own texture** —
    the item then shows the pattern in the hotbar, places with it, and *Remove pattern* strips it again.
  - **Form** — only for a shapeable material: the 19 built-in forms as silhouettes of the actual material,
    plus **My forms** once you carry the shaping tool. Re-forms the whole stack; *Cube* reverts it.
- Everything lands **back in the same slot** (colour/form/pattern are free 1:1 exchanges — the same actions
  the crafting menu offers, so nothing is lost if the panel is closed mid-way).
- Painted items round-trip like dyed ones now: **placing** a patterned block shows the pattern to everyone,
  **mining** it gives the patterned item back.
- **You can see that it's there**: while the selected slot holds an item, a small **key badge** (e.g. *MMB*)
  floats over that hotbar cell — bright when Colour/Form apply to the held material, dimmed when only Swap
  does — and the controls hint line at the bottom appends *MMB slot actions*. Both follow your rebinding.

### Crafting, blueprints, tech
- Recipes are made at **stations**: hand (free, anywhere), workshop, refinery, detoxifier, transmuter. Inputs are
  consumed, outputs produced (free in Creative). Each station is a **block** you stand
  next to — **workbench** (workshop), **forge** (refinery), **detoxifier**, **matter forge** (transmuter),
  **algae tank**, **campfire** (or a **stove**: it cooks the campfire recipes too) — or the matching **ship module**
  while you're aboard. The menu names the block
  a recipe needs and where the nearest one is; aiming at a placed station block shows on the HUD which
  menu tab it powers. The Codex guide *Stations & menu tabs* has the full table.
- **Pin a recipe:** *Pin to the HUD* on a recipe's page keeps it on screen while you play — a small card at the right
  lists each ingredient with how many you have and how many you need, and says so when everything is there. One recipe
  at a time; *Unpin* (same button) removes it. The pin is remembered on this computer.
- **Aboard a ship, stations are ship modules** (#2585). In the ship only the module counts: a station block built
  into a ship — say a forge right beside the cabin's workbench — is only decoration, and VEGA tells you once per
  block kind which module does its job. Modules are built in the **Ship** tab (research the blueprint first if it
  is still locked). Aboard, the crafting menu therefore names the module (*Refinery module*) and adds that you can also place
  the block on a world and stand next to it; the algae tank,
  which no module provides, works on a world only. **Cooking aboard:** a campfire does not burn in a ship, but a
  **stove** built anywhere into the ship you are standing in cooks every campfire recipe — in your own ship, parked on
  a world, while you walk around inside it out in space, or from the pilot's seat in flight (a stove anywhere in the
  ship you fly counts), and in a friend's ship you are visiting; take the stove out and the cooking stops. Aboard without one,
  the menu says so and offers to craft a stove. A refused craft says what is missing — the module,
  the station, or the materials with what you have and what you need (*Missing: Titanium Ore (0/2)*).
- **Crafting by hand — no station needed.** The simple things are made anywhere, straight from the crafting menu,
  without a workbench or your ship: **torches**, the **bed**, the **campfire**, the **wood crate**, the **lantern**
  (it needs a piece of glass), the **cushion** (2 wool or 6 plant fibre make two — a soft, dyeable building block;
  shape it into a bench or a chair and settlers sit on it), the **wooden door**, **ladders** (from wood or carbon), the **wooden boat** (10 logs
  + 6 plant fibre — the crafting list shows it as **Wooden boat** next to the workshop's **Boat**; both make the
  same boat), the **wooden tools** and all three **baits** (forage bait, meat bait, nectar lure). The wooden
  tools (#2536) are the **wooden pickaxe** (3 logs + 2 plant fibre + 1 stone — mines what the basic drill mines,
  only slower, and needs no energy; you hold it head up and **swing it over your head**, and nothing in it whirrs), the **wooden club** (2 logs + 1 plant fibre — close combat, a little weaker than
  the machete) and the **wooden spear** (2 logs + 2 plant fibre + 1 stone — close combat with a longer reach, swings
  a little slower).
- The **workshop** is your everyday bench: it smelts the common ores (iron, copper, gold, silver, …) into
  ingots and fabricates parts, tools, weapons and building blocks.
- The **refinery** (the *forge* block — a workbench craft from stone and iron plates that needs **no blueprint** —
  or the refinery ship module, which is a blueprint) is the high-heat metallurgy station. It alone smelts the **rare Tier-2 metals** (titanium, cobalt, tungsten,
  platinum, uranium, neodymium) and refines diamond, carbide and reactor fuel. It also offers **higher-yield
  smelts** of the common ores (e.g. iron and copper) than the workshop — handy for bulk metalwork. You can
  never need it before you can build it: its metals are also the ones that need a titanium-tier drill to mine.
- **Every metal has a job:** each ore family (aluminium, tin, nickel, cobalt, platinum, lead, zinc, tungsten,
  lithium, neodymium, plus light alloy, biofuel and magnets) feeds at least three recipes across two stations —
  refinery variants of bronze, brass, steel, carbide, power cells and magnets out-yield the workshop ones, lithium
  triples a cell batch, and biofuel makes torches and lanterns where no tree grows.
- **Oil products (2026-09):** the refinery turns **crude oil** (pumped from the pockets under living worlds, see
  the fluid pump in §5) into **polymer** (3 per cell — cheaper than the carbon-and-sulfur road) and, with a piece of
  carbon, into **lubricant** (2 per cell). Oil is **never fuel**. Lubricant is the gate of the drill and vehicle
  tier: the diamond drill, the mining beam, the auto-drills Mk2/Mk3, the drill laser, the speeder, the clone tank,
  the fabricator, and the jump generator and asteroid breaker modules need it. Polymer now also seals the beam
  block, the sentry post and the matter sender/receiver. The starter tier (basic and titanium drill, the base core,
  the first machines) stays oil-free, so you can always reach a living world first.
- **Polymer from alien slime:** the **alien slime** you scrape off the floors of old giant wrecks makes polymer too — at
  the **workshop**, **3 alien slime → 2 polymer**, no blueprint needed.
- **Bio-lubricant (2026-10):** no oil in sight — or a world from before oil existed? The refinery also makes
  lubricant from **3 biofuel + 1 carbon → 1 lubricant**. Biofuel comes from berries and plant fibre (by hand) or
  from water and plant fibre in the algae tank, so this works on every world. Crude oil stays the cheaper road
  (1 oil + 1 carbon → 2).
- **The bio lab is a station without recipes:** it analyses samples, mixes them into preparations and changes
  tools and gear — what comes out is computed from what goes in. Four blueprints open it up: **Bio Lab** (a starting
  blueprint — no other one needed, 40 knowledge), then **Synthesis** and **Lab Tuning** side by side right after it,
  and **Crossing** (needs the clone tank). See § The bio lab.
- **Interior decor is craftable:** the lights, light strips, force field, medbay/lab/cargo/engine panels, engine
  nozzle, factory terminal, pipe and machine housing that ship interiors, stations and factories are built from all
  have workshop recipes (lights: crystal in a glass housing — no power needed; the force field needs the energy-door
  blueprint). Only the data cache stays loot-only.
- **Doors:** the **wooden door** (four logs, by hand) and the **hinged door** (workshop) swing by hand — stand at
  the door and press **E** (it works the door you're looking at, else the nearest; the label over the door names the
  key). The **sliding** and **energy doors** open by themselves when you walk up to them. A right-click at a closed
  door places nothing — it only reminds you how that door opens — and nothing can be built into a doorway (no block,
  no second door: *"A door is standing there."*). A door hangs along the wall beside it; flowers or grass in front
  of the doorway don't count as wall. **Every door holds air** at a base and on a station (see *Bases (Grundstein)*): a closed
  room behind any door breathes, and a door is a bulkhead — a hole in one room never empties the rooms behind it.
  A door is as protected as the walls around it: in someone else's base, only they and their allies can take it down.
- **Keys and locks:** a **Blank Key** (one iron ingot, by hand) locks **every door you hung yourself**.
  Hold the blank key, stand at your door and press **E**: give the door a **name** (up to 24 letters, checked like a
  sign's text) and the blank becomes its key — *"Workshop key"*. The name floats over the door. With the key in your hand
  **E** locks the door, and **E** again unlocks and opens it; the line over the door always says what E does. An
  unlocked door opens and closes as always, whatever you hold. A **locked** door stays shut for everybody without the
  key, you included, and says which key it needs and whose door it is.
  - **Sliding** and **energy doors** you hung yourself take a key too: look at the doorway with the blank or the key in your
    hand and press **E**. Unlocked they open by themselves as before, locked they stay shut.
  - With the key in your hand **E** is for the door you look at, also when a crate or a bed stands behind it. The same goes
    for any hand door that is shut. To use the crate, step through the doorway or take something else in your hand.
  - **Whoever holds the key gets in.** Give it away, trade it, put it into a crate. For a **spare key** hold another
    blank at your own door and press **E** — also when you lost the first one.
  - A **double door** has one lock and one name; so does a wider gate of doors side by side. For settlers and crew a
    **locked door is a wall**: they look for another way. Lock the only door between them and their beds or their work and
    they cannot get there.
  - **Taking it down:** a locked door comes off only for its owner (or an admin), wherever it hangs. You get the plain
    door back; the name and the lock are gone, and the old key fits no other door.
  - The doors of ships, villages and stations take no key. A **crystal conduit** beside the door decides instead of the
    key.
- The **transmuter** (the *matter forge* block or ship module, both unlocked as a blueprint) compacts spare terrain
  (sand, dirt, stone, …) into *matter dust* and synthesises it back into ore — a sink for surplus digging.
  With the **matter resynth** blueprint it also rebuilds titanium, silver and cobalt ore and lithium from dust
  plus a power cell. The endgame ores (tungsten, platinum, neodymium, uranium, diamond) stay **mining-only**.
- **Blueprints** form **chains**: most advanced nodes build on a cheaper one (the stasis projector on the field
  medkit, the beam pad on the energy door, the suit teleporter on the jump generator, …), so the Blueprints tab
  reads as a tree rather than a flat list — a node lights up once its prerequisite is researched, and it is
  never cheaper than what it builds on. Anything you had already unlocked stays unlocked. A blueprint's detail pane
  shows both directions: its **prerequisites**, and under **Unlocks** what researching it opens — the items you can
  then build, the ship modules, the ship (for a ship blueprint), the blueprints it leads to, and functions such as the
  bio lab's Change tab; each entry is a button to its page.
- **Blueprints** gate advanced recipes — research them at your ship's **cockpit** (Blueprints tab; the helm counts
  while flying) with **knowledge points** (earned by scanning) plus
  research materials; some require prerequisite blueprints. Now and then a vendor has **one blueprint for sale**
  (the sage every third day, a visiting trader ship on some visits): buying it with credits takes the place of the
  research materials only — you still need the knowledge and the blueprints before it. Knowledge itself can never be
  bought (see §5 → Trade → *Vendors / market*).
- **Tiered upgrades consume their predecessor:** where an item is a straight upgrade of another —
  oxygen tanks II/III, the advanced scanner (it takes your hand scanner), weapon upgrade chains, the AI cores — the recipe **requires
  and consumes the previous tier**, so you never end up carrying a redundant Mk1 after building the Mk2.
  The piece you are **wearing** counts too (tank II can take the worn tank I), and so does one the bio lab changed —
  the recipe card reads craftable then.
  Fitting the `ai_core_mk3` module **replaces** the fitted Mk2 and returns half its materials as salvage.
  (Your starter gear — basic drill, scrap pistol — is deliberately chain-free.)
- **Disassemble** (at a workshop): break a crafted item back into ~50 % of its recipe inputs. In the
  Inventory detail pane, select the item and press **Disassemble** (shows what it recovers). Raw resources,
  refinery/transmuter-synthesised ore and campfire produce (charcoal, salt, meals) can't be disassembled, and
  an item that would recover nothing (berries, seeds, a skewer) is simply kept — nothing ever vanishes.

### Ship, modules, building
- Every ship's **cockpit front screen is clear glass** — you look out forward through it; the side and rear
  windows keep the frosted look. Self-built ships choose per pane (`glass` vs. `glass_clear`).
- A ship is a set of fitted **modules** (cockpit, reactor, life support, workshop, medbay, cargo holds,
  refinery, detoxifier, transmuter, …). Modules enable on-board stations and cargo capacity. Build/expand from the
  Ship tab — aboard, at the workshop module.
  Each cargo-hold module adds slots to the shared **cargo hold** (see *Inventory & cargo hold* above); the
  Cargo tab shows the current used/total capacity.
- **What's fitted, and taking it out again:** the Modules tab lists your active ship's fit at the top and
  marks fitted modules **Fitted** (one of each per ship — there is no slot budget); the Fleet tab shows each
  hangar ship's modules. Any module except the hull essentials (cockpit, reactor, life support), the stations
  (workshop, medbay, quarters), the basic hold and what is built into a Guardian ship can be **removed** from its detail pane — aboard, at the
  workshop — and gives back **50 %** of its parts (per part, rounded down). A cargo expansion only comes out
  while the remaining hold still fits everything stored in it. Moving a module to another ship means removing
  it here and building it there.
- **More ships** are crafted from their **ship blueprint** (hauler, scout, Guard Fighter, corvette, courier, thunderbolt,
  deathblock, hammerhead). The **starter ship** has no blueprint: it is the ship everyone starts with and can never be crafted again
  (the build menu never offered it, and the game refuses it). The **giant ships** you find as wrecks can never be built
  at all (see *Giant ship wrecks*).
- **The Guard Fighter, a jet with an open cockpit** (called Star Dart up to v2026.12.30). Long ago the SPS stood watch in ships
  like this: they flew beside the big ships and guarded them. VEGA tells you so the first time you sit in yours. It has no
  cabin: its pilot sits outside in the space suit, behind a low windscreen. It is the cheapest ship to build (34 parts) and
  can be your first ship of your own: its blueprint follows the **Docking Module** and costs 35 knowledge points.
  - **Good at:** turning (handling 1.9, the best of all ships you can build), speed 1.4, a boost of 1.8 × for 3.5 s.
  - **Weak at:** hull 50 and shield 20, a hold of 12 slots, one laser cannon. There is **no bed, no workshop and no
    medbay**, so your first ship stays your home. Ship modules are built at a workshop aboard, and the jet has none: they
    go in at a **tuning garage** only.
  - **Getting in:** walk up the steps on either side and over the low rim. No jump is needed. The panel in front of the
    seat is the cockpit: press **E** on it to fly.
  - **In space:** the jet gives your suit air, just like a cabin. **F** makes you stand up in the cockpit, and a step off the
    hull starts a spacewalk. On the wings you breathe the air in your suit. After a landing or a respawn you stand between
    the seat and the panel. On a spacewalk a cyan light over the empty seat shows the way back in.
  - **No roof:** in the parked jet you sit under the open sky. You see and hear the weather like next to the ship, and on a world
    without air it is quiet.
  - **Only one seat:** a docked friend cannot come over into the jet (you can go over into a friend's ship with a cabin).
  - **Colour:** the front hull and the two fins wear your ship colour. The white nose, the wings with their yellow stripe
    and the dark middle stay as they are.
  - The ship pane says it before you pay: *Open cockpit: one seat, no cabin, no bed, no workshop.*
- **Guardian ships** (an idea of Justus) are never built either: you find a **Guardian drone** or a **Guardian UFO**
  as a wreck, repair it and claim it (see *Wrecks: repair & claim*). A **Sandbox** world hands you both, whole and ready
  to fly, whatever its enemy and UFO settings; the **Creative** head start does not — there you find them like everyone.

  | | Guardian drone | Guardian UFO |
  |---|---|---|
  | Inside | tiny: two cells to stand in, the medbay, the cockpit and the cargo box **stacked up the front wall** | roomy: cockpit, medbay, workshop, bunk and cargo around one round cabin under a glass dome |
  | Hull / shield | 60 / 40 | 230 / 80 |
  | Flying | very fast and agile, boost **2 ×** for 5 s | slow and heavy, **no boost at all** |
  | Weapons | laser cannon and ion pulse, **+30 %** damage | laser cannon, scatter cannon and point-defence turret, **+20 %** damage |
  | Cargo | 12 slots | 72 slots |
  | Scanner | **Guardian scanner** | **Guardian scanner** |

  - **Stacked stations:** in the drone, aim at the block you mean — the medbay at the bottom, the cockpit in the
    middle, the cargo box on top — and press **E**.
  - **More cargo, more modules:** a Guardian ship takes every module an ordinary ship takes, a bigger hold too. Only
    the **Afterburner** is refused in the UFO: it has no boost to improve.
  - **Built in:** the Guardian scanner and the drone's small cargo bay come with the ship. They cannot be built at a
    workshop, fitted at a tuning garage or taken out — the Modules tab shows them only for a ship that has them.
  - **The Guardians take you for one of their own.** The drones and UFOs that patrol space **do not attack a
    Guardian ship** and show as neutral — until **you shoot one**. Then they hunt you for the rest of that flight;
    after landing, docking or a jump they hold their fire again. Your point-defence turret leaves them alone while
    they do. They also keep their distance: about three ship lengths, so nobody flies into anybody. VEGA tells you why
    they are so calm the first time one comes near. **Story fights are different:** the finale's swarm, the escort cruiser with its drones and the hunter
    shuttle attack a Guardian ship like any other. Bandits do too.
- **A mission board in your own ship works** (#3087). Build one into the cabin and aim at it: **E** opens its jobs —
  **cargo orders** traders radio in (gather the goods, hand them in at the board), plus the board jobs every board
  offers (the *Cable Supply Run*). Take and hand them in standing at the board, landed or out in space with you inside;
  the jobs stay yours when you fly to another world or switch ships. A **trading post** or a profession's post built
  into a ship is only decoration — those are staffed in a base — and the game says so when you build one.
- **Ship scanner** (every ship, 2026-10): the **last slot of the flight hotbar** is the scanner — select it like the
  laser or the tractor beam, point the nose at something and **hold the fire button until the ring is full**. Four corner
  brackets lock on, an empty ring appears and the line under the target says what to hold (*Hold LMB: scan*, RB on a
  pad, FIRE on touch). Holding fills the ring, and the scan lands with a wave over the target. **Let go early and
  nothing is scanned** — the line then says *Keep holding until the ring is full* (and VEGA explains it once). While
  the ring fills, the target stays locked even if something else drifts through the reticle. Every result opens as a
  **card on the right** (about 18 s):
  - **planets and moons** — the **overview card**: gravity, weather, lava, plants, animals, machines, the terrain
    and an overall **danger** level, so you know what waits down there before you land. The same report opens from
    **Map tab → pick a body → Planet scan** and from the Ship tab, for every ship; VEGA explains the colours once.
    Under it the **settlers** (#2998): every player who built there, with their bases (⌂) and stations (◆), **most bases
    first** (*"Nobody has built here yet."* otherwise) — a count, not a location. A **Quantum scanner** scan also marks
    every base of that world on your planet map;
  - **asteroids, stations, wrecks, life pods, bandits and machines** — a short readout of what it is (a wreck reads
    "Wreck · its name", says that you break it down with the mining laser to salvage it, and lists its contents; a
    machine says how dangerous it is), its threat and the knowledge it paid;
  - **anomalies** (only the scanner reads them — knowledge and a field record) and **wormholes** (where they lead).
  Every first scan pays a little **knowledge**. Out of range or while the scanner recharges, the card says so briefly.
  The hand scanner's panel at the bottom left belongs to walking around: it is hidden in flight and never shows an
  old surface scan there.
- **Scanner upgrades** — three tiers you build, each one replaces the one before, and a fourth that only comes with a
  Guardian ship:

  | Tier | How you get it | Reach / speed | Adds |
  |---|---|---|---|
  | 1 — Ship scanner | built into every cockpit | short, 1.2 s hold | overviews, objects, anomalies, wormholes |
  | 2 — **Deep scanner** (`planet_scanner`) | blueprint *Deep Scanner* + a **sensor lens** (workshop) | twice the reach, 0.8 s | the **ores** of every world in the system |
  | 3 — **Quantum scanner** (`quantum_scanner`) | blueprint after the Deep scanner and the radar array + a **quantum sensor** (workshop) | longest reach, 0.5 s | **rare ores** and **data caches** — and holding the fire button at **empty space** sweeps the whole system: for a minute the radar pins everything scannable in it |
  | 4 — **Guardian scanner** (`guardian_scanner`) | built into a **Guardian drone** or **Guardian UFO** — it cannot be built | the longest reach of all, 0.4 s | everything of tier 3, plus the **structures** of a world and its **settlements on the landing map** |

  The ore report (tier 2+) lists the world's **ore richness** (lean / average / rich), every **ore vein** — how
  **common** it is here, from **which depth**, and whether it needs a tier-2 drill — and the extras: **oil pockets**,
  **data caches**, **rare ore lying on the surface**, **metals in deep craters**, and for a gas giant that its ore sits
  only in the floating islands. The numbers come from the very rolls the terrain is generated with, so what it
  promises is really down there. That includes the oil: on worlds from before 2026-12-26 a small moon may have none, and then
  the scan does not promise any. Without the Deep scanner the overview says what it would take to see the ores.
  The **Guardian scanner** adds a block **Structures** to the overview of a planet: how many **cities, settlements,
  ruins, wilderness huts, pioneer outposts, factories, bandit camps, SPS labs, guide towers, monuments, giant
  buildings, sites of lost civilizations, train stations, wrecks and fallen Guardian giants** stand on it — a count per kind, not where they
  are. The hiding places stay hidden: vaults, chests, DataQubes, the Guardian core, hunter camps and the places of the
  story are never listed. A world only has structures once somebody has **been there**, so for a planet nobody has
  visited the block says *Nobody has been here yet — there is nothing to count.* With the Guardian scanner aboard, the
  **landing map** of a visited planet in your own star system also shows the **settlements and cities** you have been to, with their
  names (gold for a city) — markers to steer by, not landing pads.
- **Reactor fuel** (uranium + lead at the refinery) is a **one-time build cost** of the big things: the three
  capital ships (Thunderbolt 2, Hammerhead 3, Deathblock 4), the heavy laser cannon, the missile launcher, the
  afterburner and the jump generator ignite
  their reactors with it once. Nothing burns fuel while running — every device carries its own energy cell.
  **Lead** grows on rocky, swamp, fungal and badlands worlds (and, in newly created worlds, in metallic asteroids);
  miners and your ship's trade console also sell it, for credits. A new world's home system always holds lead and
  uranium on one of its bodies.

### Building your own ship (keel → commissioning)
- Unlock the **Shipwright** blueprint (Blueprints tab), craft a **Ship Keel** at a workshop and place it on open,
  solid ground **anywhere on a planet** — no landing pad needed. That founds a construction site (one at a
  time per player).
- Build the hull straight onto the keel, block by block, up to **15×15 blocks and 15 high**. Blocks must
  attach to the build; the hull sits on the keel's ground level. Mining a construction block gives it back;
  taking the last block out cancels the build. A **door** comes out the same way: aim at the door and mine, and the
  door block is back in your pockets (with a full backpack it stays in the hull) — so a door in the wrong spot is
  moved in two clicks, and the gap it leaves takes a wall block. The hull can't grow into another player's base zone
  (your own and your allies' zones are fine), onto a landing pad, a station, a factory or a parked ship, or through solid ground —
  clear the yard first. The same holds later for a **parked** ship you keep building on (a self-built one growing
  over its roof, or a ship extended on foot): furnishing inside the ship's own box is always free, but a block that
  makes it bigger can't reach into another player's base zone, a station, a factory, another ship or solid ground,
  and only its own pad.
- A flyable ship needs: at least **20 blocks**, exactly **one Ship Helm**, at least **one Ship Engine**, a
  **door**, and an **airtight hull** — glass and doors seal fine, any open gap does not, and neither does a wall
  block cut into a form (a chair, a slab, a window frame).
- Stand at the helm and press **E** ("Commission ship"). If something is missing the message tells you what;
  once it passes, the build becomes your **active ship**, parked right where you built it. Launch as usual
  via menu (Tab) → Map → *Launch into space*.
- **It flies the way you built it:** hull strength grows with the hull size, speed and handling come from
  engines versus weight — more engines fly faster, a heavy brick turns slowly. You can keep editing your
  ship on foot afterwards — its doors too, they come out and go back in like on the construction site; the launch
  check re-runs every start (no engine or no door → grounded until you add one).
- **Changed it while floating in space?** If you step inside your ship in flight and take out the engine, the
  helm or the door, or open a gap in the hull, it can no longer fly: the helm and the hatch then keep you
  **aboard** and say what is missing — put it back (or seal the gap) and the helm takes you out into space again.
  Out on a **spacewalk** a door you built in at the yard or from inside stays in: take it out from inside, or after
  landing (the message says so). A door you hung out there on the spacewalk comes off out there too.

### Repairing your own ship
- Combat dents your ship's **hull** (it never regenerates on its own), and hull cells lost in a wreck stay missing
  until you refill them. Cells **you** cut out on a spacewalk (to build onward) and doorways you hung a door in are
  your ship's new shape, not damage — the repair leaves them alone (put the block back yourself to close one again;
  that always works, see *Grow your ship*). Whenever your ship needs work, a **"Repair ship" / "Schiff reparieren"** panel sits on
  the right of the HUD (a hull bar plus the materials still needed and the bench that makes them, e.g.
  *Iron plate ×10 · Workbench*; it greys out and says so while you are short). To repair, stand **inside the
  ship** at the **cockpit** (the terminal at the front) or the **ship console** and press **R** — one action fixes
  hull and cells together. The panel's first line always says how from where you are: on foot ("inside the ship,
  at the cockpit or the console: press R"), at the helm of the floating ship, or in the pilot seat (**F** steps
  you inside first — R in flight is the target lock). The station prompt at the terminal names the key too, and
  pressing R anywhere else while the panel is up answers with where to go. On a **gamepad** the Actions list
  (L3) offers *Repair* at the terminal; on **touch** tap the panel's button — that button is touch-only, on the
  desktop the cursor stays locked in play. The panel refreshes on every landing and login, when you step inside
  the floating ship and when your ship is rescued after being shot down, so it is never stale.
- Hull is bought with **`iron_plate`** (10 hull per plate — pressed from 2 iron ingots at any **workbench**, which
  your ship's workshop module is; no factory needed); each missing cell costs the item that originally
  placed it (or `iron_plate` for structural blocks like lights/engine, so they never block a repair). The
  repair is **greedy/partial** — it fixes the hull first, then as many cells as your materials stretch to, and
  never hard-blocks when you're short. Only the **ship's owner** can repair it. There is no passive hull regen.
  In a **Sandbox** world and with instant build a repair costs nothing, and the panel lists no materials.
- **Shot down (with "Keep ship on death" on — the default):** your ship is rescued to its planet. Nothing is lost
  and you can launch again at once, but it comes home with only **half its hull** (the shield is back) — being
  shot down is no free repair. The panel shows what the rest costs; repair it at the cockpit before the next fight.
- **Lost ships (if "Keep ship on death" is off):** a destroyed ship becomes a **downed wreck where it last stood on the
  ground**. Repair it through this same flow — restore the hull and refill every missing cell and it can fly again.

### VEGA — the ship AI
- **Basic training (new players):** VEGA walks you through six short parts — every lesson is *explain → try it →
  the game checks it*, one at a time, with the current task on the objective line — **on the right, below the compass**:
  1. **First steps** — walking and looking around, jumping and crouching, VEGA and where your task is shown, the
     quick bar (slot 1 drill, slot 2 scanner), the menu and the Codex.
  2. **Staying alive** — health, oxygen, energy and food, berries from plants, eating, the suit's ration dispenser, the blue
     rocket on the compass (top right), your ship, and the way back: walk **40 m** away — the compass's "Ship … m" counts
     along, and VEGA says when you are far enough — then find your way back to the ship (lost? pause menu → *Back to my
     ship*), the lamp, cold and heat, and that fainting only wakes you up again.
  3. **Mining and carrying** — mining, the starter job *First Iron* (Tab menu → Logbook → Missions), iron ore a few blocks down, rock that is too hard for your drill, the
     backpack, gear that only works while worn (take the lamp off and put it back on), the cargo hold.
  4. **Crafting and building** — iron ingots and a plate at the ship's workshop, placing blocks, turning shaped
     blocks, a campfire.
  5. **Scanning and research** — scanning, knowledge from new things, your first blueprint at **your** cockpit, data
     fragments for the bigger ones.
  6. **Lift-off** — launching from the cockpit, flying and the chart, the ship scanner, docking at a station, buying or
     selling one thing at a vendor (vendors trade for credits), a first job from a mission board, landing on a new
     world, and travelling home via the map.
  At the end VEGA congratulates you and you earn the achievement **Graduate**. There are no items or knowledge for the
  lessons — they teach, they don't pay. Three **short courses** (below) then wait in your Journal.
  - **"Want me to show you the basics?"** Right after the welcome card on your very first start, VEGA asks whether you
    want the training, with two buttons in her panel: **Let's go** (press your continue key **N** — or the pad's VEGA
    button, NEXT on a tablet, or click the button) and **I know the game — skip** (click or tap that button, or **hold**
    the continue key for a moment; **Esc** never skips). Doing nothing is fine: the training simply runs. If you skip,
    VEGA tells you the training waits in your **Journal** — start it there any time (**Start basic training**). She asks
    only once, and only a brand-new player on a world whose tutorial rule is *Auto*.
  - **Cards:** each part opens with a short title card ("Basic training · Part 2 of 6 — Staying alive"; the first one
    welcomes you right after the prologue) and ends with a small "Part complete!" banner. Your first launch gets a
    "Lift-off!" title over the climb, your first landing on a new world a short look around your ship with the world's
    name, and finishing the training a card with your **Graduate** achievement. Cards never stop you — you can keep moving
    while they show; only the look around after the landing rests the controls for a few seconds — and each one plays only
    once (skip it with **Esc** or its **Skip** button; the Journal's **Watch again** has the bigger moments).
  - **No dead ends:** a lesson your world cannot offer is skipped or swapped — with **no station in your system**
    you trade with a settlement vendor instead of docking, and where there is no inhabited settlement to reach either,
    the trading lesson is skipped; with **space flight switched off** the flight lessons are skipped; in a **Sandbox**
    world (or for a player whose mode an admin set to creative) there are no lessons about food, air, cold and heat —
    one that is already open closes when you join or when the mode changes — and crafting is free; in an **Adventure**
    world VEGA says that an empty stomach does no harm; where all blueprints are given (**Creative**, **Sandbox**) the
    research lesson is skipped; a lesson like the berries or the campfire is skipped where no bush or tree grows nearby.
  - **Help when stuck:** after about three minutes on one task VEGA gives a more concrete hint, and some lessons (eating or
    putting on gear, for example) then step aside: the training goes on, and they still count when you do them later. For "where?" tasks
    (iron ore, for example) she marks the nearest spot, for the iron and the berries already after two minutes — only for you — with a **violet goal flag** on your planet map
    (**M**), labelled with the task, and on your **compass** ("Goal 85 m"). The flag stays until you have done or
    skipped the task (on another world it waits for your return); during the basic training she marks only the task
    shown on the objective bar. For docking she sets the nearest
    **station as your flight target**, so the radar and the arrow at the screen edge lead you there (in flight, or
    already before you launch; a target you set yourself is kept); after ten minutes she offers to skip the step, with two
    buttons: **Keep trying** (your continue key) and **Skip step** (click or tap it, or **hold** the continue key). The Journal has
    the same button. Nothing is ever timed and you can never fail a lesson.
  - **Skipping and replaying** — all in the **Journal** (Tab menu → Logbook → Journal → the training): **Skip step** ("I know
    this"), **Skip part**, **Start part over**, **Replay** for a part you finished, **Skip all — I know the game**,
    **Restart from the beginning** (runs it again from part 1 — for anyone, experienced players included, and without
    the opening narration) and **Switch off**. Some lessons you already did early simply tick off by themselves. **Skip
    all** puts the two flight courses (*Pilot* and *Stations, trade and jobs*) on offer in your Journal straight away,
    quietly — the other courses come when they fit. If you skipped the whole training without doing any of it, the
    restart button reads **Start basic training**; play it through and its parts count as done (with the ★).
  - **Tutorial & courses: on/off** in the Character tab switches the training and the short courses off for you (VEGA
    stops the lessons and the course offers) and back on — on an *On request* world "on" starts it. Next to it, **Open
    the Journal**.
  - **Tutorial on/off for a world:** the world rule *Tutorial* is **Auto** (every new player starts it), **Short courses
    only** (new players skip the basic training without a word — no welcome card, no lesson, no achievement — VEGA's
    opening leads straight into chapter 1, the two flight courses wait in the Journal and the other courses are offered
    when they fit; someone already in the training when the rule is switched keeps it), **On request** (only on request)
    or **Off** — chosen on the world-creation **Stories** page (§1), and changed later by the world admin under Tab →
    Character → world rules (*Tutorial*, with a line saying what the choice means) or with
    `/tutorial policy auto|courses|optin|off`.
  - VEGA's lessons — and the prompts at the ship's cockpit, workshop, cargo hold and console, the crafting
    stations, the bed, the heal tank, the transporter pad and a factory terminal — name the control of the device
    you are using: the key you bound, the pad button, or on a tablet the on-screen button (USE, MAP, JUMP, MINE,
    ◄ ►, ≡ …).
  - A **new player on someone else's world** gets the full introduction even when that world is already deep
    into the story. **Players from before** keep what they learnt: lessons from the old nine-step tutorial count
    as done, a finished old tutorial counts as a finished basic training, and a save that played before VEGA's
    lessons existed gets a one-line "systems online" instead.
  - While the basic training runs, VEGA's matching tips wait for their lesson, so you never hear the same thing
    twice (the flight chart and ship-scanner explanations, for example, come with part 6). A few one-time hints about
    things that come later wait until the training gets there, so the simple things come first: what crystal is good
    for and that ruins or wrecks are nearby wait until part 5 is done, rock too hard for your drill until part 3 — and
    then come the next time it happens (the next crystal, the next ruin, the next hard rock). Without the training
    (switched off, skipped or finished) VEGA tells them right away as before.
  - **VEGA's tips about making things** ("You can make this now", "this ore is what you are short of") name something you have a use
    for: first what a running task or an accepted mission needs, then a better drill, weapon or protection, then a short list
    of useful things. When there is nothing worth a word, she says nothing. On the guided path all of these tips stay with your
    current task and the gear for this part of the story.
  - A game version from before the new tutorial still follows the nine old lessons on a new server.
- **Short courses (after the basic training — or after skipping it, and on a *Short courses only* world):** deeper
  lessons you choose yourself — VEGA offers one when it fits what you are doing (at most one offer every minute and a half, never during the basic training), and the Journal lists them
  all with **Start** or **Later** (a course you put off stays there; VEGA does not offer it again). VEGA's offer has the
  same two buttons right in her panel: **Later** (your continue key **N** — so reading on never starts a course by
  accident) and **Start now** (click or tap it, or **hold** the continue key for a moment). Each opens with a short
  "Short course" card and ends with the "Part complete!" banner; your docking in the stations course ("Docked — …") and your
  first hyperjump in the navigator course ("New system — …") get a short card of their own, your first base and your first
  own ship a short look from outside ("Your home", "Your own ship"), your first working circuit and your first tamed
  animal a banner. After ten minutes on one step VEGA offers to skip it, as in the training; you can also skip a step or the whole course in
    the Journal. Like the training they pay nothing. When a
  course fits the moment, VEGA's offer *is* her tip — she does not explain the data cache, the hard rock or the new Crystal
  Net first and then offer the course too; and while you take a course, the quick explanations it gives itself (the planet
  card, climbing, wormholes, the bio lab's tabs, the flight chart …) do not pop up a second time.
  - **Workshop and titanium** (suggested when you finish the training, and offered when your drill bounces off rock that is
    too hard): why titanium ore is out of reach at first, buying two titanium ore at your ship's trade console (short of
    credits? sell it some iron ore first — the console buys ore), a forge (6 stone, 4 iron plates — no blueprint
    needed) and your first titanium plate smelted at it.
  - **Knowledge and research** (offered when a data cache is close by, or when you dig a lot without a terrain scanner):
    scanning three new things, mining a data cache (two data fragments), what a blueprint costs, a DataQube game, reading
    a rune stone, the terrain scanner (or, before you have its blueprint, what it needs) and the Achievements tab.
  - **Pilot** (suggested when you finish or skip the training; needs space flight): setting a waypoint on the chart, scanning a
    planet before you land, breaking an asteroid with the ship's laser, walking around inside your flying ship and a
    spacewalk through the hatch — plus target lock where enemies fly, and what to do when you float above a world's air.
  - **Stations, trade and jobs** (suggested when you finish or skip the training): docking at a station, the vendors and their
    trades — buying or selling something for credits (each vendor pays best for the goods of its own trade; researchers
    even sell data fragments), taking a job from the mission board, undocking, and handing the job in
    where you took it. Without a reachable station the course runs at a settlement.
  - **Navigator** (offered once the pilot course is done): markers and pings on the planet map, map travel between worlds,
    a forge (no blueprint needed) and lubricant, researching the Radar Array and the Jump Generator, fitting the jump
    generator, your first hyperjump — and wormholes and wrecks where your world has them.
  - **Ship builder** (offered when you could build a ship module or your hull is damaged): building a module, repairing
    the hull at the console, building onto your parked ship — and then a ship of your own: the Shipwright blueprint (it
    needs titanium plates — without the workshop course the course tells you so and waits for it), a keel, the hull with
    a helm, an engine and a door, commissioning it at the helm, and switching between your ships.
  - **Homestead** (offered when you craft or carry a base core, or out on foot at night with no base on that world): a
    base core, building in its zone, two lights, a wooden door, a sealed room that holds air (on airless worlds; elsewhere
    only explained), a closed wall ring that keeps animals out (stand inside it under the open sky — a roofed room or a
    cave does not count), and a bed to wake up in. A friend's base on the same world counts as yours when you are allies
    or in one crew.
  - **Station builder** (offered when you have a station core or its materials, or after the ship builder course; needs
    the pilot course and space flight): deploying a station core on a spacewalk, building its hull with a door as the
    airlock until it is commissioned, and floating while you build aboard (zero-g building).
  - **Crystal workshop** (offered once you have researched the comm radio): the Crystal Net blueprint, then VEGA's six
    workshop jobs from your Missions tab — a switch lights a lamp, a step plate rings a chime, a night light, an airlock
    door, a machine started by a signal, a secret wall of phase blocks. You take and hand in the jobs in the Missions tab
    as always, and they pay their usual reward; the course just walks you through them and tells you which blueprint the
    next one needs. Jobs you handed in before count at once, and VEGA does not offer the course if you did them all.
    Handing in the first one shows a short "First circuit — It works!" banner.
  - **Factory and automation** (offered near a factory, or once you have researched the fabricator): crafting in bulk at a
    factory's terminal (or, where your world has none, what one is good for), what an SPS code does (claiming a factory
    makes it your base — the course never asks you to spend a code), and a fabricator that crafts by itself on a switch —
    once you know machine circuits (the workshop's fifth job) and have a forge; until then the course waits and says so.
    Last, what machines do while you are away.
  - **Animal friends** (offered when a begging herd comes to you, or a tameable animal is near while you carry the
    creature translator): scanning an animal (its readout says how it behaves and what it loves), feeding a begging herd
    with **Feed**, taming one — its favourite food a few times, or the translator — and naming or feeding your companion
    in the Creatures tab. Your first tamed companion gets a short "Tamed — A new friend!" banner; a companion you already
    have counts at once. Not listed on a world without animals.
  - **Gardener and lab** (offered when you carry a seed or a sapling, or once the bio lab is researched): planting a seed
    or sapling, crafting at a campfire (a hot meal — or torches and water where hunger is off), a sample in your sample
    case from something you harvest, researching the bio lab and analysing a sample in it.
  - **Neighbours** (offered when a settlement is close by): talking to a settler (walk up and press **E**), answering in a
    conversation (kind answers make friends), the "People you know" list in the Character tab, and who helps with what.
    Not listed on a world without settlements.
  - **Defence** (only on a world whose rules have machines, robbers or hostile ships — a peaceful or family world never
    lists it, and it is never suggested; offered when a robber stops you or something hostile comes close): it is always
    your choice to walk away or to fend off what attacks you, what robbers want (pay, or chase them away), and — where
    hostile ships fly — chasing one away in space.
  - **On the move** (offered the first time you climb after the training, or once climbing gloves or the glider are
    researched): climbing a wall 3 m, the rope gun (or what it will do), the jetpack or a glider if you have one, a boat
    (no blueprint) or a speeder, a train where one runs (or how you build one), beam blocks and lifts.
  - **Together** (only on a world for more than one player; offered when another player is close by — an invisible
    admin never counts): chatting (with a worn radio — bigger radios reach the system or the galaxy), trading face to
    face, becoming allies or joining a crew, pinging a spot for your allies, and muting or `/report`ing someone unkind.
  - **Creative tools** (offered once the paint tool or the shaping tool is researched): painting a picture on a block,
    giving a stack a new form and a colour from the quick bar's slot actions, pasting a build copied with the blueprint
    tool, and where you change your look and find your photos.
  - **Explorer** (offered near a ruin, a revealed chest or a wreck's signal): emptying a chest or a cache, walking up to
    a buried ruin or a crashed wreck (or, where your world has none, where else chests hide), settlers' tips and
    DataQubes, and a wreck in space.
  - What you have already done counts: a forge you crafted before, blueprints you own, a jump generator already fitted, a
    base on the world, a ship or station you built, a companion at your side tick their step off by themselves; lessons
    your world cannot offer (no wormholes, no wrecks, no space combat, an undamaged hull, breathable air, no hunger …)
    are skipped or only explained, and a course your world cannot offer at all is not listed.
- **Advisor:** one-time contextual hints (full inventory, first nightfall, "ruins detected", world-type
  flavour) plus **context tips** that notice your situation and may come back — rarely: gear you carry
  but aren't using (a suit lamp switched off in the dark, torches underground, food when hungry, a medkit
  when hurt, a drill in the pack while digging by hand, an idle terrain scanner), rare ore or a missing
  ingredient right in front of you, a recipe or blueprint you can afford now, a settlement / ruin /
  factory / trader / other player close by, and in space minable asteroids, a station, a low hull or a
  ready jump generator. Low oxygen/energy/hunger and temperature warnings repeat with a long cooldown.
  Every tip waits a few seconds, VEGA says at most one every couple of minutes, each repeats at most two
  or three times per save (and stops for good once you react to it). Mute via Character tab → **VEGA hints**.
  A hint VEGA keeps back while the hints are off is **not used up**: switch them on again and it still comes the
  next time the situation arises (before, a muted hint counted as told and never came back).
- **VEGA notices you** (after the basic training; the **VEGA hints** switch mutes it): she says *"Welcome back
  aboard"* when you board the ship after at least **ten minutes outside** (at most every half hour, never after
  waking up in the ship after a fall), welcomes you back when you log in after **18 hours or more** away, and
  **praises** an achievement you just earned — *"Your builds keep getting better!"*; several at once become one line
  (*"3 achievements at once!"*), at most one praise every minute and a half. Achievements handed out when you log in
  and the story's achievements stay quiet. She also passes on **news from your base** when your radio doesn't reach
  (see *People you know & NPC radio calls*).
- **AI-core modules:** `ai_core_mk2` adds +6 terrain-scanner radius, hostile-contact callouts in space and
  the **autopilot** (press **P** in flight); `ai_core_mk3` adds a 12 % evasive-manoeuvre damage negation.
- **Memory fragments:** data terminals in wrecks and vaults drop `ai_memory_fragment`s — VEGA redeems them
  aboard (+3 knowledge each) and tells her backstory over 10 beats; the final beat hands over the **research
  materials** for the AI Core Mk3 (stowed in your pack/hold — VEGA waits until there is room), which you then
  research at the cockpit like any other blueprint once you have the knowledge for it.

### Dynamic AI text (optional LLM backend)
- A server can enable an optional AI text service that makes some flavour text dynamic: **NPC greeting
  speech bubbles** (vendors and mission-board givers greet you personally, in your language, aware of
  your past visits), **mission-board flavour text** (title/description written around the fixed job),
  occasional extra **VEGA banter**, and admin-generated missions (`/ai <prompt>`, see §7).
- It is **off by default**, and the game is fully playable without it — every AI line has a localized
  scripted fallback in every supported language, so you simply see the standard text instead. AI text is flavour only;
  it never decides gameplay (the server validates everything).
- Enabling it is a server-side setup: run the `ai-backend/` service and set `aiLevel` in the server
  config — see [SELF_HOSTING.md](../developer/SELF_HOSTING.md) §8.

### Space flight & combat
- Fly within local space instances; asteroids + NPC drones can damage hull/shield. Whether you can lose your
  ship is set by the world's **"Keep ship on death"** rule (see *Repairing your own ship* above): with the rule on,
  a ship that is shot down is rescued with half its hull.
- **Drones and UFOs are built from blocks.** A hostile Guardian drone or UFO in space is the same hull you can find
  as a wreck and fly yourself — the same size and the same shape, down to the engine pods.
- **Every ship has sloped edges** (#4766): Guardian drones and their commander, UFOs (their rim is rounder now), traders, raiders,
  the hunters' shuttle and the big cruiser look like your own ships, with vents, pipes, plates and engine nozzles. They fly,
  fight and take hits exactly as before. The **giant ship wrecks** and hunter camps you find from now on look like that too, and so do
  the small ships parked in the hangars of the big carrier. Crashed and parked ships have round engine nozzles as well, only dark: they have
  no power. Wrecks that already stand in your world stay as they are.
- **Rocks are solid.** You cannot fly into or through an asteroid, a piece of wreckage or the wreck: the ship stops
  softly at the rock and slides along it, like at a station hull. A gentle touch, resting against a rock or sliding
  along it does no harm — only **flying into an asteroid fast** dents the shield (then the hull), more the faster
  you hit it, and never more than a small part per hit. On a spacewalk your suit bumps into rocks as before and
  never hurts the ship.
- **Aiming**: the ship laser acquires the best target roughly **ahead of the nose** (the centre dot lights up
  cyan on lock). Weapon **range and fire rate come from the fitted module** — bigger cannons genuinely reach
  further.
- **Who shoots first:** hostiles open fire from about **70** units away; the starter laser reaches **60**. So when the
  lock frame says *Too far — fly closer*, a short dash towards the enemy — a **boost** — is all it takes to shoot
  back. Only the **missile launcher** (90) out-ranges them.
- **Enemies fly.** A hostile that has closed in no longer stands still: it **circles** you at its own distance, so a
  fight means turning with it.
- **Evading:** while your ship does a **barrel roll** (**Space**, pad **(A)**, touch **ROLL**) every enemy shot
  misses — the bolts fly past the hull. That is three quarters of a second of safety, not a shield: time it.
- **The heavy shot:** the **cruiser** and the **raider ship** charge a heavy shot every few seconds. You see and hear
  it coming — the ship glows, a red ring closes in on it, and *Heavy shot incoming — barrel roll!* appears on your
  screen. It fires after about a second and a half and hits hard (never hard enough to destroy a fresh starter ship
  in one go). **Roll just before it fires**, or fly out of its range, and it misses. Their steady fire is a little
  weaker in return.
- **Enemy shields:** the cruiser, the raider ship and elite UFOs carry a **shield**. The bubble flashes where your
  shot lands; the hull only takes damage once it is gone (it does not come back). An **ion pulse** drops it at once.
- **Space stations are shielded.** A shot at an intact station ends on its shield bubble and does nothing — mining
  tools refuse to fire on a station at all. A **derelict station** or a **giant wreck** has no shield left: a combat
  weapon's shot tears **blocks out of its hull** where it lands (two for a laser pulse, up to six for a missile).
  The blocks are gone, not collected — mine a wreck by hand or with the mining laser if you want its materials.
- **Wrecks and wreckage take hits from every weapon:** the system's derelict ship and the fragments a destroyed ship
  leaves lose plating to cannons, missiles and the scatter cannon too, not only to the mining laser (asteroids stay
  the mining tools' business unless the world allows weapons on rocks).

  **Ship weapons** — research each in the Blueprints tab, build it at the workshop, pick it with the number keys:

  | Weapon | What it does | Reach | Blueprint needs |
  |---|---|---|---|
  | **Ship laser** (starter) | mines and fights — 14 damage, fast | 60 | — |
  | **Ship Cannon I** | 28 damage a second; fights only | 65 | Hull Plating |
  | **Laser Cannon II** | 45 damage per shot; fights only | 70 | Ship Cannon I |
  | **Scatter Cannon** | one shot hits **up to three** enemies in a cone in front of you (16 each) | 38 | Ship Cannon I |
  | **Ion Pulse** | barely hurts, but the enemy **loses its shield and neither flies nor fires for 3.5 s** | 55 | Ship Cannon I + Crystal Conduit |
  | **Missile Launcher** | a **homing** missile at your **locked** target (**T**), wherever the nose points — 70 damage, 3 s reload, it needs a moment to arrive | 90 | Laser Cannon II + Radar Array |
  | **Point-Defence Turret** | fires **by itself** at the nearest enemy; it takes no slot in the systems bar | 40 | Shield Generator + Ship Cannon I |
  | **Asteroid Breaker** | mining only — 90 damage per shot on a rock, one shot every 1.5 s | 40 | — |

  **Ship classes** — the ship pane shows each hull's boost, roll and weapon bonus:

  | Class | Ships | In a fight |
  |---|---|---|
  | Light | Guard Fighter, Scout, Courier | roll about every 2 s, boost for 4.5–5 s (Guard Fighter 3.5 s); little hull, the Guard Fighter the least. The Scout starts with an **ion pulse** |
  | Balanced | Starter, Corvette | roll every ~4 s, boost 3 s. The Corvette deals **+15 %** weapon damage and starts with a cannon |
  | Strike | Thunderbolt | **+25 %** weapon damage, a short hard boost, starts with a cannon and a **missile launcher** |
  | Heavy | Hauler, Hammerhead, Deathblock | the most hull, a roll only every 5–8 s, a weak boost. Hammerhead and Deathblock start with a **scatter cannon**, Hauler and Deathblock with a **point-defence turret** |
  | Guardian | Guardian drone, Guardian UFO | found as wrecks only. The drone is the fastest ship there is, with the hardest boost and little hull; the UFO has no boost, rolls rarely and carries three weapons |

  The **Afterburner** (boost lasts 1.5 s longer and refills faster) and the **Manoeuvring Thrusters** (the roll is
  ready 40 % sooner) are modules for any ship; both blueprints follow the Docking Module. A self-built ship boosts
  and rolls by its engines and its mass, like it flies.
- **Target lock** (**T** / **R** / right mouse button, pad **LB** / **R3**, touch **TARGET**): mark an enemy or
  any other target — a frame shows it, an arrow at the edge points to it when it is off screen, small red
  ticks point at further attackers. With Auto-aim on the laser prefers the locked target, and the centre dot
  turns **red** while the locked enemy is in your sights. Details in §3 → *Target lock*.
- **Flying together:** every hostile hunts **one** pilot — the nearest — and sticks with them for a while; it only
  switches to another pilot who comes clearly closer. VEGA warns the pilot it has spotted.
- **Finding each other:** the space radar shows every other pilot in your orbit as a **pink** blip with their name —
  flying, on a spacewalk or walking inside their parked ship. A friend beyond radar range stays on the radar's rim in
  their direction, like a station, so you can always fly over (NPC traders are not on it). You can **lock** a friend
  from anywhere in the star system (**T**) — the arrow shows the way and the distance. A friend who took off from
  another planet or moon of the system is a **dimmer pink** dot, and the lock says **Flying near …** that body: land
  there and take off again to fly in the same orbit.
- **A friend on a spacewalk** floats in their own spacesuit, with their name above them, and their ship stays where
  they left it — engines off — until they climb back in. So you can build a station side by side.

### Aiming & enemy health bars
- Damaged enemies (and the one under your crosshair) show a small **health bar** that ramps
  green → amber → red; tamed companions show a friendly cyan bar. Turn bars off under
  **Settings → Display & HUD → "Enemy health bars"**.
- Health bars, nameplates, the sleepers' *z z z* and the little "press to use" hints only show where you could
  actually **see** the thing: a hill, a cave wall or a house wall hides them (glass, water and leaves don't).
  Things that are *meant* to show through walls — beacons, thermal-vision contacts, ore-scan markers and other
  players' names — still do.
- When one of **your** shots lands, the crosshair flashes a **hit marker**.
- **Auto-aim** is a **world rule** (default **on**): weapons pick a target in a forward cone by
  themselves — kid- and gamepad-friendly. The world admin can turn it **off** in the in-game
  **world rules** panel (or create the world with `--auto-aim false`): then only what is actually
  **under the crosshair** (on foot) or **on the ship's boresight** (in space) can be hit — misses
  really miss. Shots are server-validated either way, including line-of-sight (no shooting through
  walls).
- **Fists are the weakest option.** With an empty hand (or a block, food or material in it) **F** throws a punch:
  **5 damage, at most one every 1.2 s** — even the starter machete does better, and every crafted weapon more so.
- **Tools dig, weapons fight.** A drill, a scanner or a gadget in your hand hits exactly like the bare hand (the same
  5 damage, the same one punch every 1.2 s, no suit energy) — only a crafted **weapon** brings its own damage, cooldown
  and reach. Want to win a fight? Switch to the machete, not the drill. No machete at hand? A **wooden club** or
  **wooden spear** is made by hand anywhere (see § Crafting) — a little weaker than the machete, but better than fists;
  the spear reaches further.
- **Companions and pets can't be attacked** — not your own, not a friend's, not a tamer's. The crosshair and
  auto-aim pass them by (they never turn the reticle red), and a swing at one is refused with a friendly note.

### Throwing a block (an idea of Justus)

- **Lift:** select a block in the hotbar and press **Feed** (**Q**) — you lift **one** block of the stack over your
  head with both hands. It is still part of the stack: nothing is taken yet. **Q** again puts it back; so does
  selecting another hotbar slot. Only on foot on a world — not seated, climbing, driving, on a train or in a ship.
- **Throw:** the attack control (**F**; on a pad or a tablet *Attack* in the actions list, a tablet also shows **ATTACK** while the block is up) throws it where you look. While the block is up your hands do nothing
  else — no mining, no placing, no swing.
- **What it does:** the first robot, robber or wild animal on its way is hurt by the block's **material** — a soft
  block (earth, sand, leaves) **4**, wood, stone and ordinary ore **7**, metal, obsidian and the hardest rock **10**
  (a wooden club does 6, the machete 7). A heavy block does not fly as far. At most one throw every 0.6 s.
- **What it never does:** it never hits a tame animal, a Quali, an NPC or another player, and it is **never placed**
  — it lies where it came down as an item, and you (or anyone) can pick it up again. Nothing is lost: a block thrown
  off the edge of the world (a sky island, a gas sea) drops at your own feet instead. Under a low ceiling it leaves
  your hands lower and lands sooner.
- Other players see you hold the block up and see it fly.
- **In first person** the block is up at the top of your view, held by both of your arms; the middle of the view
  between them stays free, so you see what you aim at.

### Glove weapons (shock gloves and energy gloves)
Two weapons you wear on **both hands** — hold them in the hotbar like any weapon; in first person you see both
gloves. Research both in the **Weapon** category and craft them at the workshop; the energy gloves need the shock
gloves' blueprint first, but crafting them does **not** use up your shock gloves — keep both.

| | Shock gloves | Energy gloves |
|---|---|---|
| What they do | **push** creatures, robots and bandits about **5 blocks** away and leave them **dizzy for a second** | **fast punches**, left and right in turn |
| Damage · cooldown | 3 (barely hurts) · 1.2 s | 22 · 0.5 s |
| Suit energy per hit | 0.5 | 0.25 |

- **A dizzy target** (little stars over its head; a robot fizzes with sparks) neither moves nor bites, and a robot's
  or bandit's attack pauses. Right after that it can't be made dizzy again for a moment — you can still push it.
- **Who flies how far:** small animals the full distance, big ones less, a titan about a block. **Giants** (the
  colossus, sandworms, the leviathan, the sky giant) are far too big to push. **Players and companions/pets are never
  pushed.** An animal frozen by a **stasis** field stays where it is (it still gets dizzy).
- **No cheap tricks:** a push stops at walls, ship hulls, energy fences and shut doors, and never throws anything over
  a cliff, into lava or (a land animal) into water. A pushed robot stops before it would bump into another player.
- A timid animal you push runs off; an angry one comes back for you; pushing a bandit counts as saying "no" to its
  hold-up.
- With no suit energy left the gloves do nothing (recharge aboard your ship or at a heal tank). The bio lab can change
  them like any weapon — more power also pushes farther.
- Wearing **climbing gloves** too? Their pads hide under the fight gloves while you hold them.

### Shock cuffs (arresting robbers)
The **shock cuffs** are sold at a city's **police station** — the officers there are settlers in armour who still
believe in the SPS. Hold them in the hotbar like a weapon (suit energy 0.5 per use, range 3 blocks):
- **First hit:** a robber (a lone robber or a gunner) is **knocked down** for **2 seconds** — he lies on the ground,
  little stars over his head, and can do nothing. Then he gets up again.
- **Hit him while he is lying:** he is **arrested** — a blue flash and sparks, and he is gone. An arrested robber
  drops nothing (not even goods he took from you before), a hold-up he was making is over, and he counts as beaten
  for camp and homestead bounties. A message says *"Robber arrested!"*.
- The cuffs do no damage. Animals and robots only get **dizzy for a moment**; they are never knocked down or arrested.

### Asteroid belts
- In worlds created with belts (the default for new worlds), a system's landable asteroids orbit
  together in **1–2 shared belts** — the flight chart (M) draws them as one translucent band with an
  "Asteroid belt" label instead of separate orbit rings.
- Every asteroid body has a few small rocks floating around it. Launch from an asteroid you landed on, and nine of
  them are close by (near a planet it is three).

### Asteroid fields and mining in space
- **Every star system you can discover has one asteroid field** (the home system of the Sun and the systems of the
  story have none): about 90 rocks from small to house-sized, in a flat cloud around one of its asteroids — or beside
  a planet, where a system has no asteroid. On the star map and the flight chart (**M**) only that asteroid is called
  *Asteroid field*; every other one is just an *Asteroid*.
- **Point the nose at the spot you want.** The laser bites a crater right where it hits. It reaches to the *surface*
  of a rock, so you can keep your distance from a big one.
- **Big rocks are worth it.** A rock takes longer the bigger its surface is: with the starter laser about 13 seconds
  for a middle-sized one (11 blocks across) and about 25 seconds for the biggest in the field (15 blocks across). It
  pays its ore in up to four parts while you shoot. The **Asteroid Breaker** needs less than half the time.
- **What is inside?** Mostly plain stone. The ore runs through it in veins and sits in the core. Most rocks hold iron,
  the metallic ones also **titanium** (in the core), a few hold carbon, crystal or ice. A whole field holds
  60 titanium ore.
- **On a spacewalk** you can mine the same rocks block by block. Laser and drill share one rock: what one has taken,
  the other no longer finds.
- **Ore from space counts** for missions and achievements like ore from the ground.
- **A rock you mined stays mined** — for everyone in the system, and after a restart too. Two hours later it is whole
  again, but never right in front of a ship.
- Traders and patrols fly above the field. The **autopilot** (**P**) flies through it and goes round the rocks.
- Around a space station of yours that stands in the field no rocks float.
- The world option **Asteroid fields** says how many rocks a field has (off · very rare 30 · rare 60 · normal 90 ·
  frequent 120): *Hand-designed structures…* when you create a world, the Character tab → world rules for the world
  admin (it counts from the next flight on), or `--asteroid-fields` for a server.

### Peaceful NPC trader ships
- Space and busy systems feel alive with **civilian trader traffic**: merchant ships **warp in** at the system
  edge, **cruise** to a station to **dock**, or head into the inner system and **land on a planet/moon** if a
  pad is free, then later depart. They are **peaceful scenery** — a trader can't be locked, shot or damaged.
- **You can see where a trader lands** (an idea of Justus): a trader that is going to land flies to its planet or
  moon — as close as you have to get to land there yourself — and then dives into it: glowing as it meets the air
  (on an airless body with its engines firing), getting smaller until the clouds take it. A line names the ship and
  the world: *"Trader … is landing on … — watch the ship fly down!"* A trader that finds no free pad flies on and
  warps out with the usual flash.
- A trader that **docks at a station** becomes a **visiting merchant** for **7–12 minutes**: board that station
  and you'll find its pilot as an extra **vendor** beside the trade post — buy and sell with them for credits like
  with any other vendor (press **E**).
- A trader that **lands on a world** parks its ship on a pad with the **pilot standing in front** as a merchant
  you can trade with — every visit it brings the goods of one trade (ore, data, food, weapons, medicine or building
  blocks — or it comes as a general trader who buys almost anything) and buys what fits that trade, with its own purse
  of credits for the visit and now and then a blueprint for sale (see *Vendors / market* below). It stays
  **10–15 minutes**, and it **never lifts off while a player is near it**
  (within about 32 blocks of the pilot or ship) or trading: it leaves only after nobody has been close for
  about half a minute. One landed trader per body at a time; they re-appear when you return to that world.
  While it waits the pilot does not just stand there: beside a settlement it walks to the market and back once; out
  in the wild it steps a few blocks off to **look its ship over** and then **sits down on a crate** in front of it. It
  gets up as soon as you come close — you can trade with it all the while.
- **Traders also come to you on the ground.** You don't have to fly to meet one: while you are on a planet or moon,
  a trader ship now and then comes in to land by itself — roughly every **15–25 minutes** in a busy system and
  **30–45 minutes** in a quiet one (a bit sooner while you are home at a **Market** base, #3036), and even in a system
  without any traffic about every **45–60 minutes** if you have a Market base there and are home. *"A trader ship is coming in to
  land — look up!"* — about 20 seconds later it sets down on a free landing pad **of your Market base** (one set to
  **Me + allies** or **Everyone** — never *Only me*, #3175), else on the free public pad **nearest your Market base** —
  but only one within about **250 blocks** of it: farther away no trader comes that time. Without a Market base it takes the
  free public pad nearest you, however far. Never on a pad somebody
  built over (#3146). *"Trader … has landed nearby — come and trade!"*, and the base owner gets the trader's radio hail (or
  VEGA passes it on if you wear no radio). When the pad is not right next to you (or your base), the messages say **how far
  and which way** instead — *"… about 240 m to the west — look that way!"*.
- **When your Market base gets no trader, VEGA says why** — once per base and reason: your own ship stands on its only
  landing pad (build a second one), something is built on the pad, the pad is set to *Only me*, another ship holds it, or the
  base has no pad at all and no public pad is close enough (build one next to the base).
- **Trader ships land and lift off like your own ship** (#3177): after *"look up!"* a bright glint glides in high in the sky,
  drawing a white contrail towards the pad; then the hull sinks out of the sky on its engine fire, slowing
  as the dust swirls up, settles with a thump and vents steam; leaving, it lifts heavily, hovers, raises its nose and climbs
  away with a boom. Other pilots' ships land and launch the same way. (A trader still only leaves once nobody has been near
  it for half a minute.)
- While a trader is landed, the **planet map (M)** shows **golden scales** with its name at the pilot (and
  lists it with its distance), your **compass** shows the same golden scales, and its pad shows as taken — so a
  trader that set down far from your pad is easy to find. The marker disappears when it lifts off.

### Stations: boarding & docking
- **Space stations**: approach in space and press **E** to board. A station is its **own place in orbit** —
  you arrive inside it, floating in space (black sky, no planet/weather, life support), and can walk the
  interior (vendors, mission board, heal tank, quarters) and talk to its crew NPCs. The name tag tells you who trades:
  a **Vendor** (or a shopkeeper, an arms dealer …) opens a shop, the **Crew** only talks. Press **U** to leave and
  travel back down to your ship on the planet. **Quit the game aboard a station and you come back aboard** — at
  the spot where you stood; your ship waits at the planet the station orbits.
- **What you see from the cockpit is the station you walk.** Every station floats in space as its real hull, block
  for block and at full size — the module halls, the windows, the glowing **force-field mouth of its hangar**, solar
  wings, antenna masts and domes. Big stations are big: a colossal one is over a hundred blocks across. The hull is
  solid (you slide along it and can fly between its modules), the dock prompt appears near any side of it, and on
  **E** the ship flies round to the hangar and noses in. The autopilot and a chart target fly you to the space in front
  of the hangar. A station's layout is fixed the first time you see it.
- **Your start system always has a station** (new and existing worlds): if the system rolled none, one hangs
  over your start planet. Other systems may have none — if the basic training's docking lesson finds no station in
  your system, VEGA has you trade with a settlement vendor instead of sending you to a star you cannot reach yet.
  A **derelict station** (see *Mysteries* below) never counts as that station: nobody lives or trades there.
- **Every world has its own station people** (worlds created since generation 27): a station's quartermaster and
  what its extra traders sell are rolled per world, so your start station in a new world greets you with a new face.
  The first trader always sells the station's usual goods. Older worlds keep the crews you know.
- **A station has a purpose and a colour** (stations first seen in worlds created since generation 46): it is a
  **trade station**, a **mining station** or a **research station** — the banner says so when you come aboard, and so
  do the dock prompt and the star map once the station has been seen. The
  station of your start system always trades; where a system has asteroid fields, mining stations are common. The first
  trader sells the purpose's goods (a mining station's sells ore, a research station's data), the crew wears the
  purpose's colours, and on a trade station the traders cover all four kinds of goods between them. Each purpose has
  **rooms of its own**: a trade station a bazaar hall with three stalls and a customs office, a mining station an ore
  bay, a smelter and an assay office, a research station a laboratory, an observatory with a telescope under a glass
  roof and an archive (the bigger the station, the more of them). The **smelter's furnaces work**: stand beside one
  and you can smelt there as at a forge of your own. The first trader of a mining or a research station
  runs the **station's own exchange** — a counter with a **large stock** of its goods, so its prices hold steady even
  when you buy or sell a lot: the **ore exchange** of a mining station sells iron, copper, lead and titanium ore and
  crystal and buys ores and metals; the **data exchange** of a research station sells data fragments and circuit
  boards and buys data and rare finds (rune stones, Ressaw crystals …). The travelling merchant never carries these
  goods. A research
  station also keeps an **archive of samples**: aboard one, open a sample's card (Tab → Inventory → Samples) and choose
  **Give one to the station archive** — it collects every species once and pays 1 to 5 data fragments, more for rarer
  ones (a species it already has is politely declined). You can tell the stations apart from outside too: a trade
  station carries racks of freight crates on its walls, a mining station ore hoppers on its roofs, a research station
  radio dishes — and inside, a trade station is built round a concourse, a mining station along a long spine, a research
  station on more than one deck. The **mission
  board** follows the purpose too: a mining station offers five delivery jobs at a time instead of three, a research
  station three survey jobs instead of one. A **band in the
  station's own colour** runs along its walls and floors, inside and on the hull. Stations you already know stay as they
  are.
- **Aboard you hear the station** (every world): the deck hums, the hangar, the canteen and the rooms with equipment
  have their own sounds, and a **gong with a short announcement** tells everybody aboard when a trader has docked or
  casts off, when the night rest begins and when the day shift starts. In the hangar a dock hand is at work, and one of
  the crew — a service android where there is one — **makes the rounds** from post to post through the day.
- **A station shows that somebody lives there** (every world): position lights blink on its hull — red on one side,
  green on the other — and a small dish turns on top. A **trader that docks stays**: its ship lies moored beside the
  hangar (its nameplate says *parked*) for as long as its pilot trades aboard — at the station's trade post, also when
  you were aboard already — and then you can watch it cast off and fly out.
- **Build your own**: deploy a **Station Core** on a spacewalk (press **B**), build a hull + an airlock door
  around it, and it commissions into a boardable station on the star map. An ally may help and even set the last
  block — the station, its default name, the "commissioned" message and the achievement stay the owner's (an owner who
  was offline hears it, and gets the achievement, the next time they join). **Docking puts you beside the station
  core** — in a sealed room with air when the station has one (the core's own room first), however far its wings
  reach.
- **Your station gathers too** (#2999): a commissioned station collects ice, ore, scrap metal, silicate, carbon and
  now and then a data fragment from its orbit — 6 per hour, plus 2 per hour for each crew member aboard (up to 8),
  64 at most, even while you are away. Aboard, aim at the **station core** and press **E**: the strip above the
  rename card shows what is ready, **Collect** puts it into your backpack. The world rule *Base yield* scales it.
- **Doors on your station are real doors** (2026-10): a door you build onto your station on a spacewalk hangs in
  its doorway like on the ground — you see its frame and door while aiming, it is drawn as a door from outside (an
  energy door with its blue field), it opens and closes aboard, and mining it on a spacewalk gives it back. It is the
  airlock that commissions the station. Doors that were built as blocks before stay blocks (and still count). A door
  you build **aboard** shows on the hull from outside too.
- **The inside follows the outside**: every time you board, your station's inside is brought up to date with what
  you built or took away on a spacewalk — a wall you closed from outside is there, and the room holds air, the next
  time you dock (while a friend is aboard, they see your changes at once).
- **In through the door**: on a spacewalk, float up to one of your station's doors, look at it and press **E** — you come in
  right behind that door when a sealed room lies behind it (else beside the core). Docking with the ship still
  puts you beside the core.
- **Air fills every closed room** in a station you built, however big and however many: walls, glass and doors
  are airtight. A hole in the hull means **helmet on** in that room (the suit tank takes over, and you get a
  warning) until you patch it — the rooms behind its doors keep their air. A **force-field block** seals an
  opening you want to keep. **Crew** (two civilians) moves in once you build a **trading post** or a **mission
  board** aboard — in a closed room; a post open to space stays unstaffed until you seal it (a hole elsewhere
  only takes the keeper of that room). Visiting traders still dock regardless. Windows show the planet you orbit —
  the real one, with its lands, seas, clouds and rings, as from your cockpit — the sun and a moon. The same goes for every
  station and every wreck you board; the wreck of an escort cruiser hangs over the planet where the cruiser fell.
  Leave a wreck you boarded from the map and you come out at the planet it drifts beside. The crew keeps the **station clock**: at station night the deck lights dim and the crew
  sleeps in a bed on the station — one in the room of its post if there is one, else the nearest free bed
  anywhere aboard; a bed you build later is taken within seconds (see *Daily routines & jobs*).
- **Stations are built from modules.** A new station is assembled from docking segments — an arrival hall,
  corridors, a market hall, a mission office, a canteen or a bar, a medbay, hydroponics, a store room, the hangar,
  and **crew quarters with one cabin per crew member** (bed, locker, lamp, a chair). Big stations have two decks
  joined by a ladder shaft. The crew works its post by day, sits in the canteen in the evening and sleeps in its own
  cabin at night; you may walk into the cabins. A station you have boarded before keeps its layout for good.
- **Villages, towns and cities are built from modules too.** A new settlement is put together from buildings made to
  fit the planet — the walls are sand on a desert, ice on a frozen world, iron in a town — and half of all settlements
  are alien, with crystal trim and other roofs. Every settlement has a market and a notice house, villages and larger
  places a **tavern** where the people meet in the evening, towns and cities a **workshop**, and houses of two or three
  kinds. Town houses have two storeys (city flats three) joined by stairs. **Everyone who lives there has a bed**: the
  shopkeeper, the quartermaster, the innkeeper and the gardener sleep in a back room of their building. A settlement
  houses as many people as it has beds — at most 6 in a hamlet, 10 in a village, 20 in a town, 32 in a city and 80 in
  the G.D.S. city. Settlements that already stand in your world keep their buildings exactly as they are; their people
  now follow the beds that are there. Every **tavern** also keeps a **guest bed** for travellers where its room has
  space: no villager ever sleeps in it, so you can rest there and make it your home spawn.
- **Grown villages (worlds created since generation 41).** Half of the new settlements look as if they grew over the
  years: a road comes in with gentle bends and the houses stand along it, their doors turned to the road and a small
  path leading up to each. They come in several forms — a **street village** along one road, a **green village** whose
  houses face a long meadow in the middle, a **round village** ringed around its square, a **cluster** of crooked
  lanes, a **crossroads village** and, beside a river, a **riverside village** with its houses on the land side. A
  quarter are **ordered villages** with straight lanes but houses set back unevenly, and a quarter keep the old plot
  grid. The market, the notice house and the tavern stand at the square; **fields, gardens, pens and greenhouses** lie
  at the edge, and the place thins out toward the open land. On sloping ground the village **follows the hill**: each
  house stands on its own terrace and the roads climb in small steps (never more than one block at a time). The
  corners between the houses are left as they were — trees, grass and all.
- **Lively places (worlds created since generation 46).** New villages and towns are no longer alike: there are two or
  three kinds of every building, about half of them mirrored, and each place has **its own colour** — on the roofs, the
  awnings over the doors and the market stalls. On the plaza stand **stalls, benches and lanterns**, a hamlet gathers
  round a **fire** (a real campfire — you may cook at it), a village has its **well** — a green village a real **pond**
  with a little **jetty** and a lantern at its end; crates, barrels and flower pots stand beside the doors, and many places
  have one **landmark** — a mill, a bell, a water tower, a clock. A building that offers something hangs a **sign beside
  its door** (a mug for the tavern, a hammer for the workshop, a basket for the market), so you can read a street
  without opening every door. A family house has a third, small bed: **children** live there. Places have names of their
  own, often after their landmark or their shape. About **one settlement in twenty** is still built from the houses
  older worlds know — the same lanterns and benches on its plaza where it is a planned village, but no children's beds.
- **Cosy rooms (worlds created since generation 54).** The rooms of new villages, towns, cities and space stations look
  lived in: a house has a **carpet** in the middle, an **armchair** and a **table lamp** on its table instead of the
  torch on the floor; a tavern or canteen has a **sofa** along the wall, **stools** at the counter and a **floor lamp**;
  a hall, market or notice house has a **bookcase**, a **planter box** and a floor lamp; a store room gets **shelves** on
  its walls (its crates stay as they are). Carpets and cushions come in the place's colour. The people sit on armchairs, sofas and stools
  like on chairs. Rooms in worlds created before, and ruins, keep the furniture they had.
- **Training rooms aboard space stations (worlds created since generation 55).** Some inhabited space stations, medium
  size and up, have a **training room**: two or three white Guardians with red stripes, an antenna and a **target on their
  back**. They belong to the station, not to the Guardian core, and are there to practise on: they leave you alone until
  you hit one, then all the robots in the room side-step and shoot back for a while — their shots **do no damage**.
  Beaten, a robot hangs its head, starts up again after a few seconds, as good as new, and goes on training. Practising drops nothing and counts for no mission and no
  story, and it works in every game mode, also on peaceful worlds.
- **What the people do (every world, old or new).** By day the people without a post go on **errands**: to the stall, the
  notice board, the well, a bench, the edge of a field — the small line under a name says what somebody is doing. They
  nod to each other, some **sweep** in front of their house in the morning, the gardener carries the harvest to the
  market, the craftsman's hammer throws sparks (what people carry at work, from the gardener's hoe to the night watch's
  lantern, looks like a real tool; on the Potato preset it stays a simple shape), and where a place has a pen the **animal keeper** walks over to the
  fence now and then to watch the animals (it stays at its stall while you stand there). In rain or a storm everybody
  goes home. The **evening is longer**: people
  sit together from late afternoon and go to bed one by one — in a new village, when the tavern is full, some spend a
  dry evening on the **benches of the plaza**. A town has a **night watch** who walks the streets with a
  lantern; a city has two, each at the other end of the round, and where there is a police station the officer often walks
  along. Every third day is **market day**: travelling merchants set up at the plaza until the afternoon — you
  miss nothing for good, the next one is three days away. When a calendar festival is on, the village meets on the plaza in the early
  evening and dances. **Children** play tag on the plaza, wave when you walk by and answer when you talk to them; they
  have no wishes and nothing to trade. Where there is a **school**, they sit in class in the morning. Now and then somebody
  without a post, or a child, **is ill**: just a cold. They stay at home that day, on a chair or in bed, and are well again the
  next morning. Somebody ill in bed is awake: the eyes are half open and the head turns to you. You need not do anything, but they are happy about a visit. One or two households keep a **small tame animal** that walks along with its
  person.
- **Entering a place.** When you walk into a village, a town or aboard a station, a small banner names it: what kind of
  place it is, its name and what it offers. You hear the place too — a quiet murmur on the plaza by day, the tavern in
  the evening, hammering at the workshop, water at the well — and from far away you can make out its roofs. Indoors
  fine dust drifts in the lamplight, and the small creatures of the world keep to the place's gardens by day and to its
  lanterns at night. Aboard a **station** the deck hums — louder and deeper the bigger the station, deepest on a mining
  station, a little brighter on a research station — and the **console screens** of its rooms glow and flicker (not
  with *Reduced effects*).
- **Fields, gardens and pens.** You may harvest a village's **fields** and **gardens** like a greenhouse — a field is
  bigger, so its crops take about four minutes to grow back. A **pen** keeps two or three tame animals of the planet; its
  **crate in the fence** fills slowly (about one product every three minutes, up to twelve) with what they give: an
  **egg** from winged or two-legged animals, **milk** from large ones, **wool** from the rest. Fry an egg at a campfire
  (**fried egg**), bake **pancakes** there from an egg, milk and two grain, drink the milk, and make a **rug** (3 wool)
  or a **bed** (6 logs + 4 wool) by hand. The grocer sells eggs and milk too.
- **The G.D.S. city that grew (worlds created since generation 41).** A new desert city no longer fills a perfect
  square: some edge districts are left to the desert, every other row of districts is shifted by half a block of houses
  (so the streets meet in T junctions), the wall follows the outline with a tower on every outer corner, and outside each
  gate a small suburb of houses and workshops grew along the road — still inside the city's cool air when you are under
  a roof.
- **Gravity ends at the hull**: inside your station's box (plus a few blocks around it) you walk; step or fall
  past that and the suit **floats** — jump rises, crouch sinks, so you drift back to the deck or build the
  outer hull from outside. Drift very far away and you are set back beside the station core. **U** always returns you to
  your ship.
- **Name it**: rename a station you built from **Tab → Map** (select it → **Rename**), or by pressing **E**
  on the **station core** while standing inside your own station. Only the owner can rename it.
- **SPS relay** (late game): any commissioned player station can be converted into a relay of the old
  Scout and Pioneer Service — select it on **Tab → Map** and **deliver** the bill of materials in person
  (bulk metal plates, circuit boards, reactor fuel from the refinery). The meter is shared: friends can chip
  in. Two finished relays in **neighbouring systems** form a **jump lane** — hyperjumps between those two
  systems need **no jump generator**; lane routes carry a **⇄** mark on the Map. The network changes the
  world: relay systems **draw traders**, and on a *Growing* world a lane into one of the outermost systems
  **grows the galaxy** beyond it. VEGA comments each first — relay, lane, growth — in the Story Log. The
  Codex article *SPS Relays* has the full picture.
- **SPS Survey Orders** (after the ending): once the Guardian is defeated, **station** mission boards start
  posting a four-step survey chain — scan two anomalies, look in on a system the relay network has not
  reached yet, bring circuit boards to a station that is being converted into a relay, and drive off three
  remnant machines. Each step is handed out at a station board, one after the other, and pays materials plus
  knowledge. **The chain starts over** once you finish it, so there is always something on the board out
  there. Steps the world cannot offer are simply skipped — no unlinked systems left, no relay left to build,
  or machines switched off in the world rules.
- **Player docking**: press **K** near another player to request docking; **U** to undock. Docking is
  modal and gated by server rules + a `docking_module`. **K** and **U** work at the helm and on a spacewalk
  too: **K** asks the nearest other pilot within 64 m (never an NPC trader), and while docked the flight view
  reads "Docked with Lena · U: undock". Also while you walk about **inside your own floating ship** (#4897): the line at the
  bottom names the pilot beside you. A short message tells you that your request went out; then your friend has to accept it. **Trading (T)** works while docked as well.
- **Visiting a friend's ship**: docked in space, you can **go over** into your friend's ship while it floats
  parked — your friend walks inside it or is out on a spacewalk — within 64 m: **E** at the helm ("E: go over
  to Lena's ship"), **E** on a spacewalk ("E: board Lena's ship"), or **K** inside your own ship (#4897). While your friend sits at the helm the
  line reads "Lena is flying", and the same key asks them to step inside (they get a message). Aboard you are a
  **guest**: the hint reads "Visiting Lena's ship · U: back to my ship"; the host's cockpit, console, cargo
  hold and medbay are just furniture for you (no prompts — they belong to your friend's ship), your own repair
  panel waits until you are back, and the Map tab's top button reads **Back to my ship** instead of taking the
  helm. **U** (or that button) takes you back into your own ship. The host sees "Tom is visiting · U: send
  home" — **U** undocks, which sends the guest home. Pad and touch players find all of it in the **Actions**
  list. The server checks everything again (docking, range, that the host left the helm) and says why when
  it refuses.
  - **A guest looks around, but does not build**: walking, doors, sitting, chat and trading with the host
    work; building, mining, painting and crates in the friend's ship — and in the space around it — do not
    ("You are a guest here"), nor the ship's stations or a bio lab. To travel or teleport, go back to your
    own ship first. The friend's cabin gives you air like your own; an open, unsealed room they built onto
    the hull does not.
  - **Back home on your own**: walking out of the friend's hatch also brings you back into your own ship,
    and your own helm (or a launch) takes you straight to your own flight — your ship floated where you left
    it the whole time (other pilots see it *parked*). You are sent home, with a message, **before the
    friend's ship moves**: when they take the helm, switch ships, leave, die or quit, or when either of you
    undocks. If your friend only steps out through the hatch for a spacewalk, you stay aboard and wait for them.
    Docking also works with a friend who is already walking inside their parked ship ("step inside, I'm coming
    over").

### Cities: the spaceport and the supermarket (worlds created since generation 51)
- **Bigger places.** In a new world the settlements are bigger and mostly made of homes: a hamlet has about 5
  buildings, a village about 10, a town about 18 and a **city about 36** — whole streets of houses instead of one of
  every workshop. The number of people stays as it was (see the bed rule above). Worlds that already exist keep their
  settlements exactly as they are, and about one new settlement in twenty is still an old-style one.
- **The spaceport.** Every new city has a **spaceport** in one corner: a paved apron with **six landing fields**
  (17 × 17 each, like every pad), lanterns round the rim and green lights at the gate, joined to the streets by a
  lane.
  - **Walk into the city once.** A message tells you that you found the spaceport; from then on the land chooser
    shows it as **"Spaceport of <city>"** with its fields *Landing field 1 … 6*, and you can land on any free one, from
    space or from the air. Before that the fields are not on your list — each player finds a spaceport for themselves.
    You can also find it from the air: fly low over a free field and land on it.
  - A field is **open to everyone** who knows the port. Your landed ship holds its field like any pad; a taken field
    shows who stands there.
  - **Nobody builds on a field** (17 × 17, 16 blocks up) and nobody digs its floor away — so a field can never be
    built shut. The lanes between the fields belong to the city.
  - The planet's **trader ship** likes a spaceport: when you are near one, it lands on a free field there rather
    than on a far public pad.
- **The supermarket.** Every new city has one: a hall with a glass front, a **shopping-cart sign** beside the door,
  shelves, a **grocer** at the till — and three, four or five **machines** along the back wall. Aim at a machine
  and press **E**:
  - **Vending machine** — sells what a grocer sells (snacks and fresh food) for credits, **also at night** when the
    grocer sleeps. You must stand close (within three blocks).
  - **Return machine** — takes junk back and **pays credits** for it: scrap piles, scrap metal, rusted panels, broken
    machines and bones. Its purse is small (100 Cr) and fills up again over the next in-game days.
  - **Poster machine** — sells blank **posters** for credits.
  - **Arcade machine** — holds **one** minigame and lets you play it **without owning its DataQube**; the prompt
    names the game. Stars count as always. Different machines hold different games (which one depends on where the
    machine stands).
  - **Parcel station** — opens **your own locker** with **12 slots**. Put something in at one parcel station and
    take it out at **any other** — in another city, or at home: the grocer and the vending machine sell a parcel
    station for credits, and you can place it wherever you like. Nobody else sees your
    locker, two players at one station each open their own, and mining a station loses nothing. It is not part of
    the Crystal Net, and it does not open aboard a ship.
- The machines of a city's supermarket belong to the city — use them there. The vending, return and poster machines
  open the same **trade screen** as a vendor and work with **credits** (see §5 → Trade → *Vendors / market*); the
  arcade machine and the parcel station cost nothing.

### Cities: town hall, clock tower, pharmacy and tuning garage (worlds created since generation 52)
Four more buildings a new city **may** have — each one is a matter of luck, so one city has all four and the next has
only a pharmacy (each stands in roughly six cities out of ten). Towns, villages and hamlets do not get them, and
cities in worlds that already exist stay exactly as they are. **Earth's big cities** (London, Paris, Tokyo …) can have
them too in a new world: the town hall and the clock tower stand together on a square with benches and trees, the
pharmacy between town houses, the garage with a parts yard — park at the city's landing field for the garage.
- **The town hall** — a two-storey house on the square with two crossed flags on the roof and a **house sign**
  beside the door. Inside, behind the desk, stands the **mayor**. Aim at the mayor and press **E**: the **feedback
  form** opens (the same one as **F1**, see §7 → Player feedback). Tell the mayor what you like, what bothers you or
  what is missing — the note goes to the people who make the game. The mayor does nothing else.
- **The clock tower** — a tower with a **clock on all four sides, and the clock runs**: the hands show the time of
  day where you stand, the same time your HUD shows. The short hand goes round twice a day (it points up at midnight
  and at noon), the long hand once an hour. The **ring round the dial** has the colour of the season (green spring,
  yellow summer, orange autumn, pale blue winter), and on a world whose year turns a small mark on the ring shows
  how far the season has come. The dials glow a little, so you can read them at night. The clock does not strike.
- **The pharmacy** — a shop with a **green cross** over the door. The **pharmacist** behind the counter sells what
  a doctor sells — medpacks, field medkits, detoxifiers, beds and stretchers — for credits, and buys medical goods.
- **The tuning garage** — a workshop hall with a wide gate and a row of **coloured lights on the roof**. It stands
  only in a city that has a **spaceport**. Inside are the **mechanic** and the **tuning console**:
  - **Park your ship in the city first** — on one of the spaceport's landing fields, or anywhere near (within 256
    blocks of the console).
  - Aim at the console and press **E**. The window lists **four ship modules** this garage fits. Press **Fit**, and
    the mechanic builds the module into your ship right away — **you need no blueprint and no workshop** for it.
  - The mechanic is paid in **credits**: one and a half times what the materials of building the module yourself are
    worth. The window shows the price beside each module; when your credits do not cover it, the row says so. Your
    backpack and your ship's hold are not touched. In **Creative** the mechanic works for free (every price reads
    **0 Cr**).
  - **Each garage offers its own four** out of nine modules (afterburner, manoeuvring thrusters, hull plating,
    shield generator, radar array, point defence, scatter cannon, ion pulse, tractor beam) — if yours is not on the
    list, try the garage of another city. A module your ship already has is marked **Fitted**.

### Cities: the police station (worlds created since generation 57)
About **every second city** of a new world has a **police station** — never a village, town or hamlet, and cities in
worlds that already exist stay as they are. **Earth's big cities** can have one too: the station at the street with
two town houses behind it.
- **What it looks like** — a flat-roofed station with **two blue lights over the door**, a blue-and-white light bar
  on its raised front and a **police sign** beside the door. Inside are a counter, gear shelves, a **holding cell
  behind iron bars** (with a plank bench, no bed) and the officer's back room.
- **The officer** — a settler who still **believes in the SPS** and wants to found it again one day. The officers
  wear the old **SPS Guardian armour with blue lights** and carry one Guardian weapon (sword, spear or laser) — they
  are not real SPS members. Talk to the officer (**E**) and you hear a line about the SPS, a new one each time —
  or, while a robber is up to mischief nearby, a hint about the wanted poster.
- **Asking for a job** — the officer's talk has the replies **"Do you have a job for me?"** (takes the station's
  *Wanted: …* job right there — the same one the mission board offers — names the robber and marks his hideout on
  your map; with a caught robber, it hands him over and pays the reward), **"Where is the robber hiding?"** (marks the
  hideout again) and **"Bye!"**. Without bandits (the option off, or Creative) it is quiet: no robbers, no job — and
  none either while there is no spot around the city where a robber could hide. A **caught robber** can be reported at
  **any police station**, not only where you got the job.
- **Swapping a job** — are you still after a robber from **another city or another world**, or can nobody find his hideout?
  Ask for a job: the officer offers to **swap**. You give the old job back and get the one from here. It costs nothing;
  each station swaps **once a day**. If you say no, you keep your job, and "Where is the robber hiding?" tells you where
  it was from.
- **At night** — on most nights (about five of seven) the officer walks the **night round** through the city with a lantern.
  You can talk to the officer on the way, too. Come to the station with a caught robber in the evening or at night, and the officer comes back to
  the counter. After a night on the round the officer is up a little later. (Not in Earth's big cities.)
- **The repaired Guardian** — in about **one of three** stations of a city stands an old machine that the officers repaired: a
  **white** body with a chequered police band, a badge, a light bar on its head and **blue lights**. It is not an enemy and never fights.
  By day it stands beside the counter, every night it walks the round (in Earth's big cities it stays at the counter). Talk to it (**E**). Worlds that already exist have
  it, too.
- **The counter** — the officer sells **police gear** for credits: binoculars, now and then thermal binoculars, shock
  gloves, **shock cuffs** (only here) and light weapons (a gauss pistol, now and then a laser pistol). The officer
  buys weapons and armour.

### Cities: the restaurant (worlds created since generation 60)
About **every second city** of a new world has a **restaurant** — never a village, town or hamlet, and cities in worlds that
already exist stay as they are. **Earth's big cities** can have one too.
- **What it looks like** — a house with a **striped awning** over a small terrace, big windows, and a lit **white plate
  between a fork and a knife** above the door. Inside are tables with chairs, a long counter and an open kitchen. You can
  **sit down** on every chair, inside and on the terrace. The kitchen belongs to the house — you cannot cook there.
- **The waiter** — wears a white shirt, a dark waistcoat and a bow tie, lives in the back room and stands behind the counter
  by day. Talk to the waiter (**E**) and you hear what is good today.
- **The menu** — steak plate, roast plate, steak, roast beef, roast poultry and ham; **without meat** (since #4680, in every
  restaurant, old worlds too) vegetable plate, veggie burger, noodles with tomato sauce, mushroom skewers, algae soup and
  pancakes; and children's punch, star lemonade, comet cola and nebula smoothie, for credits. The waiter buys nothing.
- No restaurant nearby? The **innkeeper** of every tavern has a smaller menu.

### Cities: the implant shop (worlds created since generation 61)
About **every second city** of a new world has a small **implant shop** — never a village, town or hamlet, and cities in
worlds that already exist stay as they are. **Earth's big cities** can have one too.
- **What it looks like** — a small house with a big, glowing **robot eye** above the door. Inside are a counter, glass cases
  and an armchair you can sit in.
- **The cyborg trader** — has cyborg parts: shiny technical elbows or knees, sometimes a robot eye, sometimes an antenna, a
  metal plate or a little lamp on the head. Hardly two of them look alike. The trader lives in the back room and stands behind
  the counter by day.
- **The counter** — cyber parts for your body: Night Eyes, Eagle Eyes, Reflex Booster, Synthetic Muscles and Cyber Legs, all
  tier I. There are one or two of them a day, and one of each. They are expensive (about 15,000 to 21,000 credits, depending on
  the day), but you **do not need to research anything** to buy and use one. The trader buys nothing.
- **Put it in right there** — in the shop you can change body parts, just like at a heal tank: open the inventory, tab
  **Body** (see *Bionics and cyberware*).

### Towns and cities: school, scrapyard and fire station (worlds created since generation 63)
Settlements in worlds that already exist stay as they are. **Earth's big cities** can have all three.
- **Families** — every new hamlet, village, town and city that is built from houses has at least one house with **children's beds**, so
  children live there.
- **The school** — a cheerful yellow house with a bell beside the door, in more than half of the cities and in some of the
  towns. Inside is a classroom with a board and eight desks. Outside is a fenced yard with a sandpit, a climbing tower and a slide.
  The **teacher** has a book, glasses and a scarf, stands at the board and tells you about the class (**E**). Up to **six children**
  live in a place with a school. **From about eight to noon they sit in class** — in the rain too — and at noon they run out into
  the yard. Talk to them: now and then they tell you about their school day.
- **The scrapyard** — in about half of the cities: the wreck of a small ship, heaps of scrap, old wheels and a crane behind a
  fence. Most scrapyards have a house with a counter beside them; some are only a yard. The **scrap dealer** wears overalls and a cap
  with goggles and sells **parts of all kinds** for credits: plates, wire, cable, gears, engine panels, plain tools, and on some days an
  engine nozzle or a circuit board. The dealer also **buys scrap and broken things** from you, for about the same price as a return machine.
- **The fire station** — in about half of the cities: a red and white hall with a red **fire engine** hovering inside, a hose tower and a bell.
  The **firefighter** wears a red helmet and a jacket with bright stripes and sells **water** and cold drinks, medpacks (on some days a
  field medkit), a helmet, a suit liner and food for the crew. The firefighter buys nothing.

### Bases (Grundstein): your own home on a world
- Craft a **Base Core** at a workshop (`stone` ×6 + `iron_plate` ×2 — available from the start) and **place**
  it on a planet, moon or asteroid to **found a base**. It's the surface counterpart to a space station: the
  stone is the base's **position marker on the planet map** (key **M**), shown as a teal **⌂** with its name.
- **Several bases per world** (#2996): up to **5 base cores** per player on one planet, moon or asteroid field — the
  world admin picks 1, 2, 3, 5, 8 or 12 (*Bases per world*, Character tab → world rules; `--bases-per-world`). Bases may stand right
  next to each other. A bed, crate, post or machine inside two of your (or your allies') bases counts for the one
  whose core is **nearest**, so nothing is counted twice. All your bases on one world hold up to **32 residents
  together**; every base keeps at least its founding settler. **Mining** a base core removes that base. Walk up and
  press **E** on a stone to **name or rename** that base and see who lives there (only the owner can). A base nobody named
  yet is called after its owner, and every player reads that name in their own language (*"Alex's Base"*, *"Basis von Alex"*).
- **Who sees your base** (#2997): you, your allies and your crew mates always see it on the planet map. Anyone else
  sees it only once they have **found** it — by coming within about **64 blocks** of its core, or with a **Quantum
  scanner** planet scan of the world (*"You found a base: …"*). Found bases stay on the map. Colours: your own **teal**,
  an ally's **green**, a found stranger's **amber** with the owner's name. Anyone may still walk in and breathe there.
- **The base gathers** (#2999): every base core collects resources of **its own world** over time — the common ores
  the planet scanner lists (never the rare ones) — **even while you are away or the game is closed**: **6 per hour**,
  plus **2 per hour for each resident** (up to 8). Press **E** at the core: a strip above the rename card shows what
  is ready (*"Ready to collect: 14 of 64 · 10 per hour"*) and **Collect** puts it into your backpack — what does not
  fit stays. The store holds **64**; a full store simply waits for you, nothing is lost. Aiming at your core shows
  *"Ready to collect: n"*. Mining a core hands you what lay ready. The world admin can set the yield to *Off / Half /
  Normal / Double* (*Base yield*, Character tab → world rules; `--base-yield 0|50|100|200`).
- **The base's focus** (#3036, an idea of Justus): every base can have **one** focus — pick it at the core (**E**) in the
  row of five buttons above the yield strip. Switching is **free** and works any time; aiming at the core names it.
  - **None** — the core gathers the common ores. **No travelling merchants come** to a base without the Market focus.
  - **Market** (#3039) — travelling merchants come by, twice as often, and sometimes **two at once**: a second merchant
    brings one trade's goods, and once both stand at your base they **trade with each other** (*"Market day! …"*) and stay
    a little longer. Trader ships also like to land near a Market base.
  - **Miner** (#3037) — dig a **shaft below the core** (anywhere in the core's zone, straight down): the deeper it goes, the
    faster the core gathers (**+1× per 32 blocks**, at most **3×**), and once the shaft reaches a vein's depth, that ore
    joins — **rare ores too**. The core screen shows *"Shaft: 34 m deep · next: Gold from 40 m"*.
  - **Lumberjack** (#3038) — a **free resident** (one without a job) becomes the **woodcutter**: it fells trees up to 32
    blocks around the base — never inside a base and never a tree a player planted or built — and plants a sapling for each.
    The logs go into a crate in the base, else into the core. The core gathers **wood** instead of ore (on a world without
    trees it keeps gathering ore and says so).
  - **Radio centre** (#3040) — while you are in the base's star system you hear **every trader call and NPC call of that
    system**, even without a radio, and every trader landing in it calls you. About every 20 minutes on the base's world
    VEGA passes on an **old distress call**: it names a **space wreck** of the system you have not found yet and marks it
    for your ship (radar and edge arrow).
- **A base always has air**: the base core projects a **life-support field** over its whole zone (the same
  cube where the base protects your blocks — about 8 blocks in every direction from the stone). Inside it your
  **oxygen refills** even on toxic or airless worlds — the HUD marks the O2 bar with *(base life support)* and
  greets you with *"Life support: <base name>"* when you step in. **Anyone** may breathe at a base (guests
  still can't build or mine there), and the field disappears with the base if the core is mined. It even works
  under water — sink the zone and you've built a diving dome. On worlds without breathable air the zone shows
  as a soft **blue shield dome** — the **start zone** where you breathe before you have built a room. As soon as
  one closed room of your base has air, the dome fades away (every closed room breathes, see below); it comes back
  when your base has no room with air left.
- **Every closed room breathes** (#2649): rooms built at the base out of **airtight materials** — stone, metals,
  concrete, bricks, glass (natural rock counts too: dig a cave!) — get life support **as long as they are closed**,
  **no matter how many rooms and how big they are** and however far you build. **Every door holds the air** —
  wooden, hinged, sliding or energy door, open or closed — so a room behind any door breathes, and so does an upper
  floor up the stairs. Loose stuff (dirt, sand, snow, plants), geyser vents and shaped blocks (ramps, spheres,
  stairs, slabs) leak — ice seals. A cave ceiling of **sand** with the open sky above it lets the air out: build a
  layer of stone, metal, ice or glass **under** the sand (don't mine the sand — it slides down and opens a hole).
  The **base core is the air machine**: a room belongs to your base when you reach it from the core or through one
  of the doors you built at the base — even a long chain of rooms far out. A closed hut far away from every base
  core has no air. Holding any door shows a **hologram of it in the target cell**, turned by the wall beside it, so
  you see which way it will face before you place it.
- **Doors are bulkheads**: if a wall is mined or burns away, **only the room with the hole** loses its air — the
  rooms behind its doors and the core zone keep theirs. Everyone in or at that room gets a **"no longer airtight"**
  warning, and the room falls back to suit oxygen until the hole is closed (nobody who lives there moves out because
  of it). The **Energy Door** (workshop, blueprint-gated) is the bulkhead you walk straight through: its blue field
  is an **air curtain**. **Check it:** aim at your own core — the prompt shows how many cells and closed rooms
  currently have air and whether the spot you stand on does (*here: air*; when other rooms breathe but your spot
  does not, it adds *· /basewalls tells you why*), and how many residents live at the base (*Residents: 2/32*; press
  **E** there to see who they are and where). VEGA explains the rules once when you found a core on a world
  without breathable air.
- **Why no air?** Walking from air into a room that **leaks** names **where the air gets out**: the block or the
  opening, its coordinates and its height (e.g. *"the air escapes through Sand at 30/130/0, 10 blocks above you"*,
  or the hole in a wall at your height). Each reason is told at most once every five minutes. Type **`/basewalls`**
  in the chat (owners may) for the air at your spot and the reason, plus the air rules. **Allies share their air:**
  the bases of you and your allies on the same body count as one.
- **Sentry post** (workshop, blueprint-gated after the Heal Tank): a small automatic turret you place inside
  your own base zone. It fires at hostile machines, at **hostile animals**, and at robbers who have
  **already started a fight** — never at players, never at tame animals, and never at somebody walking up to
  talk (you always get to answer a hold-up yourself). It needs no ammunition, and you can build as many as
  you like. Three things worth knowing: it runs on your base's power, so it has to stand **within 8 blocks of
  your base core or within 8 blocks of a power relay chained back to it** — 8 blocks in every direction, up and
  down included (each relay feeds posts and further relays the same 8 blocks around it; a base can run a chain
  of up to **64 relays** — enough for a spoke out to the rim of a 95 × 95 spaceport and a ring all round it;
  place a post beyond all of that and the game tells you on the spot that it will not fire), it reaches
  **14 blocks**, and it only works **while you are home** on that world. Machines appear 35–50 blocks away
  from you — so a sentry is the thing that covers your back while you build, not a fence that clears the
  neighbourhood. It aims from its muzzle, so a roof or block placed **right on top of the post** does not blind
  it — only something between the muzzle and the target does. Scan a post to read its range and how close a base core
  or power relay has to stand. On **Creative** or **Peaceful**
  worlds it stays quiet, like everything else.
  **Crystal conduits carry no power** — only the base core and power relays do. A conduit can only **switch** a post:
  on a wire with a **switch, a sensor or a logic block** on it, OFF makes the post hold its fire and ON lets it shoot;
  a conduit on its own (nothing on the wire that sends a signal) leaves the post alone, and so does mining that wire's
  last switch. While a wire holds a post's fire, looking at it says **"Switched off by the Crystal Net"** (and so does
  its scan readout).
  A sentry's kill **counts for you**: bandit and machine bounty steps progress, a scout it finishes still
  counts towards *Guard the homestead* and the base-defended tally, and the drops land on the ground where
  the target fell. Only the plain "defeat" achievement stays yours to earn by hand.
- **Visitors at the base** (Character tab → world rules, world admin, **off by default** — on in the `dangerous`
  preset): with it on, and only while **you are home**, two bandit **scouts** occasionally walk up to the
  **edge of your zone**, stand there for about a minute, and wander off again. They **never step inside, never
  demand anything, never damage a block and never take a thing** — they look, and that is all; your sentry
  leaves them alone too, exactly as it leaves a robber who is still talking. Hit one and it fights like any
  robber. Driving two of them off at your own base is the **"Guard the homestead"** bounty (on any board,
  only offered while the option is on) and the *Not On My Doorstep* achievement. Needs **both** the
  **Bandits** slider and **Planet enemies** on, plus Survival — with hostiles off the sentry post is silent,
  so no scouts come either, and the switch is not even offered. An update never turns it on for you: on
  worlds from before the option existed it stays off until you flip it yourself.
- **Friendly visitors** (Character tab → world rules: *Friendly visitors*, world admin, **on by default** in every
  preset; or launch with `--friendly-visitors false`): about once every one and a half in-game days, while you are
  **home at your base by day** (on foot, near the core, nothing hostile around), a guest walks up to you —
  *"… is coming to visit you!"*:
  - a **neighbour** from the nearest village — the very villager you know, with the same name, face and
    friendship (while they visit you, they are not in the village). They bring a small **present** (berries; a
    lantern for a friend) — or, ask them *"Can I help you with anything?"*, one of their **wishes**. Their **"!"**
    and **"?"** come along: if you already carry what they wished for, press **E** at them and they take it right
    there — no need to walk to the village;
  - a **travelling merchant** who opens a little market at your base for a few minutes (press **E** → *Trade*) —
    only at a base with the **Market** focus (#3036, see above);
  - a **lost traveller** who asks the way to the village and thanks you with a few torches.

  **Guests by train.** If your base has a **rail stop** nearby — within about **96 blocks** of the core, or within
  **24 blocks** of a **power relay** of your base's relay chain (the same chain that powers your outer sentries, so a big
  spaceport reaches its station) — on a monorail line that also stops at a town **far away** (150 blocks or more) — and
  a train runs on it that takes villagers (see *Monorail* below; the train needs a **seat, sleeper or bar wagon** —
  nobody rides in the cab) — your neighbour comes from that town **by train** instead: *"… from Fernstadt is coming to
  visit you by train!"*. A station right beside a village counts for both: the village's people keep riding from it, and
  it is your base's stop too. You count as home when you are near your base, near one of its relays, or **waiting on
  its platform**. Watch the train come in: they step off at your stop, walk over to you, and when it is time to go they
  walk back to the platform and take the next train home (*"… is taking the train home to Fernstadt."*). If no train
  comes in time, the neighbour from the nearest village walks over as before; a town right next to your base always sends
  its guests on foot. Your base's own residents sometimes take the train to that town too — and come back.

  They wave hello, wait a couple of minutes (longer while you stand with them), and then walk off and are gone. Each
  guest gives its present once per player. A neighbour tells you where they are going — after their present or a wish
  they brought along: *"I'm heading home to Testville soon — come and see me there!"*, and when they leave: *"Tomas is
  walking home to Testville."* That is where you find them again (and hand over their wish). If they cannot reach
  you — you are walled in or in a sealed room — they wait at the edge of your base: *"… is waiting outside your
  door!"*. Going aboard or leaving the world sends a guest home too: they walk off (you can watch them go from the
  ship) and disappear only once nobody is near. Guests never fight, are never a target and never touch a block.
- **Incidents** (Character tab → world rules: *Incidents*, world admin, **Normal by default**): the random mini
  events — Off, Rare or Normal. See *Mini events (incidents)* below.
- **Residents, posts and jobs**: beds bring people, and a trading post or mission board at home is staffed by
  one of them — see *People you know* and *Daily routines & jobs* below.
- On **Tab → Map**, a world where you have a base (or a station orbiting it) is **marked** and its details note
  *"You have a base/station here"* (*"You have 3 bases here"* for several); every base there gets its own rename row.

### Landing pads at your base (#3069)
- Craft a **Landing Pad** at a workshop (`stone` ×6 + `iron_plate` ×3 + `cable` ×1 — available from the start) and place
  it **close to one of your base cores**: 64 blocks away or less in each direction, and no more than **32 blocks higher
  or lower** than the core. Farther out the pad is refused — go closer to your base core. The pad block marks the middle of a **17 × 17 landing square** — the
  size of a public pad, so every ship fits. Up to **4 pads per base**.
- The square must be **clear 16 blocks up** (blocks or water in it are refused; grass and flowers are fine), and it may
  not touch a public pad, another landing pad or someone else's base. While you hold the pad, a **preview** on the
  ground shows the square — **green** when it is clear, the blocked spots **red**.
- Once built, **nobody builds in that square** — you neither — so it can never be built shut (an admin can, and then the
  pad is *built over* until it is cleared — see *Landing pads stay clear*). The pad and its square
  are **protected like your base**: you and your allies may work there (only you may take the pad block itself),
  strangers cannot.
- Press **E** on the pad to **name** it and choose **who may land**: **Only me**, **Me + allies** (the default; crew
  mates count as allies) or **Everyone**. Anyone else pressing E reads the name, the owner and whether they may land.
  Changing the setting never sends a parked ship away — it counts from the next landing.
- **From space** (press **E** at the planet: the landing map opens) every base with pads shows **one marker at its core** (your own teal, an
  ally's green, a found stranger's amber) with the pads you may land on now. Click it for the list of its pads and
  **Land here**. A pad you may not use shows **locked** — and a stranger's pad only once you have found their base. When you
  **fly over the planet** yourself, the same pads are signs in the sky and in the pad list (**L**).
- **Coming home:** a landing you do not pick by hand — **Travel** on the star map, or a landing back on the body you
  launched from without choosing a pad — sets you down on **your own free landing pad** of that world, if you have one.
  With several, the most private comes first: a pad set to **Only me**, then **Me + allies**, then **Everyone** (#3554) —
  so you land on the pad you reserved and leave the public ones free for merchants and guests.
- A ship on a pad **holds it**, also while its pilot is up in space; the pad block cannot be mined then. **Mining the
  base core** puts its pads to sleep (nobody can land there) until a core stands near them again.
- **Market bases:** a travelling merchant visiting a base with the **Market** focus lands on one of its free pads set to
  **Me + allies** or **Everyone** (not *Only me*, #3175), right at your base. Your own parked ship holds its pad — with a
  second pad there is room for a trader while you are home.

### Alliances (shared access + no friendly fire)
- Two players can form an **alliance** from the **Alliances** menu tab. It has three views: **Allies**
  (accept/decline incoming requests, end an alliance), **Find players** (propose an alliance to any online
  player), and **Radio / Funk** (a live chat scrollback with a transmit box, the radio you wear and its reach, the
  push-to-talk key — see §7).
- Allies gain **access to each other's built space stations and planet bases** (boarding and building inside the
  base's protection zone), and **cannot hurt one another** in PvP unless the world turns **friendly fire** on (see
  *PvP and duels* below). Player-built **stations are private** — only the owner and their allies can board them.
- The **base core / station core** itself stays **owner-only** (an ally can't dissolve your base or rename your
  station).
- **Crews (named groups):** the **Crew** view in the Alliances tab holds a named group of up to **8 players**.
  Everyone in the crew counts as **allied with everyone else** — one invite instead of a web of handshakes, ideal
  for a family or a class. The **owner** founds the crew (the name is screened like any player name), invites
  **online** players (no join codes), can rename, remove members or disband; anyone may leave at any time, and if
  the owner leaves, the longest-serving member takes over. Crew and manual alliances are **independent**: leaving
  the crew keeps an alliance you formed yourself, and ending a manual alliance never cuts crew access. Crew mates
  appear in your Allies list with a "Crew" tag (no End button — leave the crew instead).
- **Allies share their star map** (worlds with the hidden star map): while you are allied — alliance or crew — you
  see the star systems your ally has charted or flown to, with their names and worlds, and they see yours. Landing
  rights for quick travel, achievements and story progress stay your own. When the alliance ends, each of you keeps
  only what you charted yourself.
- Allies can **beam to each other**: a held **suit teleporter** (right-click) lists every ally standing on the
  same planet — see *Suit teleporter* below. Ships stay private: the jump is refused while your ally is
  aboard theirs.
- **Family-friendly play:** this is a game for all ages, so keep radio chat and the names you give players,
  bases, stations, beacons and creatures friendly. You can **mute** any player — type `/mute <name>` in the
  chat box (`/unmute <name>` undoes it), and you will neither see their chat lines nor hear their voice.
  Muting is yours alone: it is stored on your own device, the other player is never told, and the list is
  under **Settings → Muted players**, where one click unmutes again. You can also mute or unmute a player
  straight from their row on the **Alliances tab** (Find players, Allies and Crew lists) — same list, same
  rule. The host can turn **voice chat** off entirely. See the in-game Codex chapter **House Rules** for the full list.

### Beam blocks (teleporter pads)
- Craft a **beam block** (`beam_block`, blueprint-gated workshop recipe: titanium + cable + energy cell + crystal),
  **place** it, and **name** it. Step onto one of your pads and press **E** to open a **transporter panel** listing
  every beam block you can reach — your own and any **allied** player's — **on the same world**, with each pad's
  name, coordinates and distance; pick one to **beam** there.
- Beaming costs **6 suit energy** with a **6 s cooldown**. Each pad shows its name on the planet map (key **M**)
  and as a floating label in the world. Only the owner can rename a pad; mining it removes it. A pad glows teal
  and softly lights the room around it.
- The **suit teleporter** reaches your and your allies' pads too, from anywhere on the world — without standing on a
  pad, at the teleporter's price (see below). Pad to pad stays the cheap way.

### Suit teleporter (back to ship · to an ally)
- Craft the **suit teleporter** (`suit_teleporter`; blueprint *Suit Teleporter* in the Suit category, then a
  workshop recipe: titanium plates + cable + energy cells + data fragments). Put it in the hotbar, select it and
  **right-click** (touch/pad: the *place* action) — a small **destination picker** opens:
  - **Back to ship** — recalls you to your ship's heal tank (the respawn point). This is what the device has
    always done.
  - **Allies on this planet** — one row per **allied** player who is currently on the same world (name + distance
    when they're in view; *out of sight* otherwise). **Beam** puts you down **beside** them, facing them.
    Non-allied players are never listed, and the server checks the alliance again on every jump.
  - **The places of this world** (#2994) — your own and your allies' **bases** (you land beside the core), **beam
    blocks** (on top of the pad), **radio beacons** (beside them) and **map markers** (yours and the ones allies
    share; you land on the surface there — the suit teleporter reaches markers on ground **you have explored**, the
    Quantum Teleporter every marker), nearest first, up to eight per kind. A stranger's base or pad, a ping, a
    VEGA goal flag and a wish mark are never destinations.
- Every jump costs **10 suit energy** and they share a **30 s cooldown**; none works while flying in space, and the
  ally jump is refused while that ally is **aboard their ship** (ships stay private) or on **another body**.
- **Quantum Teleporter** (#2995): the upgrade of the suit teleporter — blueprint *Quantum Teleporter* (Suit
  category, after the suit teleporter and the Quantum scanner), then a workshop recipe that **turns your suit
  teleporter into it** (+ 2 quantum sensors, 4 energy cells, 4 crystals). It does everything the suit teleporter does,
  at the same price, and adds **free jumps** on the world you stand on: type **X** and **Z** (Y is found for you — the
  ground there, climbing out of buildings) or pick the **map waypoint** you clicked on the planet map. A free jump
  costs **20 suit energy** and a **60 s cooldown** (shared), and is refused over lava — so does a jump to a marker on
  ground you have never explored. Read your coordinates on the
  planet map, with *Show coordinates* or with `/pos`.
- **Multiplayer hosts:** the world rule **Starter teleporter for everyone** (Tab → Character → world rules,
  world admin; or launch with `--starter-teleporter true`) hands every player who joins without one a suit
  teleporter — switching it on also gives one to everybody online. It stays an ordinary item (unlike the
  protected starter kit) and is off by default, so singleplayer progression is unchanged.

### PvP and duels (players against players)
- **Off by default.** Players only hurt each other when the world admin switches **PvP** on (Tab → Character → world
  rules): **Off** · **Duels only** · **Crew vs crew** · **On**. The **Friendly fire** switch next to it decides
  whether allies and crew mates can hurt each other too (default **off**).
  - **Duels only** — the only fight between players is a duel both agreed to.
  - **Crew vs crew** — players of **different crews** fight; a player without a crew takes no part.
  - **On** — everybody, except allies and crew mates while friendly fire is off.
- **How:** look at another player with a weapon (or your fists) and attack as you would a machine. Your crosshair turns
  red only on a player you may hit right now; the server checks every hit again.
- **Never hit:** a player **aboard a ship**, in a **space station**, in **space** or on a **spacewalk**, in a **speeder**
  or a **train**, in **god mode** or playing **Sandbox/Creative**, and anyone in their first **10 seconds** after joining
  or after being defeated by a player.
- **Kid-friendly:** a player defeated by another player **keeps every item**, whatever the death penalty says, and
  respawns at the heal tank as usual; everybody in the world reads *"X defeated Y"*.
- **Duels:** in the **Alliances** tab, the **Duels** section lists the online players with a **Challenge** button (only
  while the world's PvP is not Off). The other player gets *"X challenges you to a duel"* and **Accept** / **Decline**
  there (a challenge waits 30 seconds). A duel is fought in every PvP mode, allies too. **Nobody dies in a duel:** the
  first one down loses, gets straight back up and both read who won. **Give up** ends it, and so does leaving or
  5 minutes.

### Back to my ship (stuck on foot)
- Lost, trapped in a cave you can't dig out of, stranded on a summit above the air? Open the pause menu (**Esc**; pad
  **Menu** → *Pause menu*) and press **Back to my ship**: you are put back aboard your ship at its heal tank — no
  device, no suit energy needed.
- It only works **on foot** (not aboard, not in space or EVA, not in a speeder or a train) and only when your **own
  ship is landed on the world you are standing on**. It refuses while you are **in a fight** (you hit something or
  something hurt you in the last 10 seconds, or a robber is still waiting for your answer) and while you are
  **falling** — land first. Hunger, cold, gas or a hard landing hurt, but they are no fight. The 10 seconds also run
  while the pause menu is open: open it, wait, and the button lights up — the paused world stops every attacker
  anyway. During a fight the button is greyed out and counts the seconds down (*fight, 7 s left*); while a robber waits
  for your answer it says so instead, without a countdown — answer the robber first. One use every
  **3 minutes**; the button shows that time too and is greyed out meanwhile (this wait pauses with the world). The
  menu stays open until you are aboard: if the trip is refused, the reason appears right under the buttons. The
  suit teleporter stays the quicker way once you have crafted it (30 s cooldown, 10 energy).
- **No waiting for builders** (#2969): in a **Sandbox** or **Creative** world — or when the world admin set you to
  Creative — the 3 minutes don't apply; use the button as often as you like.
- World rule **"Back to my ship" in the pause menu** (Tab → Character → world rules, world admin; or launch with
  `--return-to-ship false`): **on by default**, **off on the `dangerous` preset** — a hard world keeps the walk back.
- **Sealed in rock:** if your feet and your head ever end up inside full blocks (sand slid over you, a landing in a
  cliff), the game lifts you straight up to the first free spot with something under it — *"You were stuck in the rock —
  dug out."* Only blocks that fill their cell count: leaning against a **fence**, a plate stood on its edge, a post or
  another thin form never moves you, and a fence or a slab under that free spot is fine to stand on.

### Crystal Net (signals, sensors, automation)
- **What it is.** **Crystal conduits** carry a simple signal — **ON or OFF**, nothing else. Lay a line of
  conduits from a switch to a lamp and you have a circuit: everything the line touches is one **network**. While
  the signal is ON, **a glow runs along the wire, away from the switch** (or the sensor or logic block that sends
  it), so you can see where the signal comes from and where it goes; when it is OFF the line is dark. A network is
  ON as soon as any one of its **sources** says ON. Think of it as a little bit of redstone, made for kids: no
  strengths, no colours, nothing hidden — you can see the whole state by looking at the wire.
- **Getting started.** Research **Crystal Net** in the Blueprints tab (Crystal Net category, after the comm radio) and
  craft at a workshop — every part needs a **crystal**. The first blueprint gives you the conduit, the
  **switch**, the **button** and the **step plate**; the sensors (together with the **Device Eye**), the logic
  blocks, the sound devices and each machine have blueprints of their own in the same tab. VEGA's six **Crystal
  workshop** jobs (Missions tab) — or the short course of the same name in your Journal — teach the net step by step.
- **Using things.** Everything is the normal **Interact** action — press **Interact (E / X / USE)** while
  looking at the block. A **switch** flips ON/OFF and stays where you left it, even after a reload. A
  **button** gives one half-second pulse. A device with settings opens a small **menu** (pictures to pick a
  mode, or a list to pick a partner, a recipe or an animal); close it with Esc / pad (B) / its Close button.
  **Names:** many devices (a bridge motor, a piston, a lift motor, a signal sender or receiver, a sensor …) have a
  **Name** field in their menu. The name is kept as soon as you press Enter, click elsewhere or close the menu —
  emptying the field removes it. A named device is called by its name: looking at it says *"E: North drawbridge"*,
  and its menu carries the name as its title (the block's own name stands beside it). Lift stops are named from the
  lift's floor picker (see *Lift* below).
  Only the owner and the owner's **alliance** may use a device or change its settings — anyone else sees "only the
  owner's alliance" instead of the key. **Pre-built circuits** (the light switch in a station's arrival hall, the
  lamp in a settlement flat, the puzzle in a crystal vault) belong to the world: everyone may use them, only an admin
  re-wires them. Step plates, sensors and the Device Eye need no pressing at all.
- **Who talks, who listens.** Only **sources** switch a network ON: the **switch**, the **button**, the **step
  plate**, the **sensors** and the **watcher** — and the **logic block**, the **timer block** and the **Device
  Eye**, which send their answer into the wire their arrow points to (the eye into the wire behind it).
  Everything else — lamps, doors, sirens, chimes, the machines, beam blocks, beacons — only **listens**: it does
  what its network says and never switches its own network ON, not even when it has news. Its news shows as a
  small **amber light** on top of the block, and a **Device Eye** puts that news on a wire.
- **Reading a circuit.** The glow runs away from whatever sends the signal. A small **arrow** on a logic block,
  timer block, dice block, watcher, Device Eye, piston or bridge motor shows which way it sends, looks or moves,
  and it lights up **cyan** while the block's own answer is ON.
- **Pointing up, down and around.** A block with an arrow points the way you look while placing it — look
  **steeply up or down** and it points up or down. Placed it wrong? Open its menu and press **Turn**: it steps
  through the four sides, up and down. An **amber light** on top of any other device means it reports ON right now — a
  flipped switch, a sensor that sees something, a blocked sender, a full drill, a growing clone tank. A door on a
  wire has a small lamp above the doorway: **red** = locked, **green** = held open.
- **Sources (things that say ON):**
  - **Step plate** — ON while someone stands on it. Its menu picks who counts: anyone, players, you and your
    alliance, or animals.
  - **Proximity sensor** — ON while something is near: anyone, players, you and your alliance, wild animals, tame
    animals, hostiles or settlers, at near / mid / far range (4 / 6 / 8 blocks).
  - **Environment sensor** — watches where it stands: ON when there is **no air**, it is **too hot** or **too
    cold**, a **storm** blows, the air is **toxic** — or, inside your base, when an **enemy is in the base** or
    your **alliance is at home**.
  - **Signal receiver** — repeats the signal of the **signal sender** you pick in its menu, anywhere on the same
    world, no wire in between. Give it a name: the **remote control** shows it. Use the remote while looking at a
    receiver to pair it, then anywhere on that world to switch the receiver ON and OFF.
  - **Ship sensor** (only in your own ship) — ON when the hull is damaged, the hull is low, the shield is empty,
    the ship has landed or is docked.
  - **Daylight sensor** — ON by day, or by night if you flip it in the menu. The night light for the whole
    square.
  - **Storage sensor** — reads the crate beside it: ON when it is full, when it is empty, or when it holds
    enough of its filter item.
  - **Watcher** — one pulse whenever something changes in front of it: a block mined or placed, a crop that
    ripened, a **door** opening or closing, a **device** switching (a switch flipped, a button pressed, a lamp going
    on or off, a sensor or logic block switching, a machine reporting "stuck"), the **wire** in front of it going ON
    or OFF, a **sentry post** starting or stopping to shoot. It looks the way **you** were looking when you placed
    it, so place it against the thing it should watch while you look at that thing; the arrow shows where it looks.
    The side with the arrow only **looks** — it is not a wire, so the watcher never switches or locks what it
    watches; lay its conduit on any of its other sides. It sends, it never listens: a signal on its wire does
    nothing to it (its menu says so too).
  - **Device Eye** — tells the wire what a machine is doing. Place it against a device while you look at that
    device (it looks the same way you do; the arrow shows it) and lay a conduit **behind** the eye, on your
    side: that network is ON while the device reports ON. What the devices report: a **matter sender** that
    cannot send, a **matter receiver** where something just arrived (a short pulse), an **auto-drill** whose
    crate is full or whose pit is done, a **fabricator** that is stuck, a **clone tank** that is growing (and a
    short pulse when the clone is ready), a **hydro tray** with something ripe, a **sentry post** with a
    target, a **radio beacon** whose owner is within 12 blocks, and a **beam block** someone just arrived at (a
    short pulse). It reads a switch, a sensor or a logic block in front of it too — and placed beside a doorway,
    looking into it, it is **ON while that door is open** (a lamp or a chime that tells you someone opened the
    door). It comes with the sensors' blueprint (*Crystal Senses*): 1 crystal, 1 glass and 1 circuit board at a
    workshop.
- **Logic (thinking blocks).** A **logic block** combines signals — AND (all inputs ON), OR (any), NOT (none —
  an unconnected NOT is ON, handy for an airlock) or XOR (exactly one). A **timer block** shapes a signal —
  **delay** (whatever goes in comes out exactly that many seconds later; even a short button pulse comes out as
  the same short pulse), **clock** (a tick every few seconds), **counter** (fires every Nth pulse) or **toggle**
  (each pulse flips it); its menu sets the seconds (0.5 to 10) and the count. Both **send their answer the way
  you were looking when you placed them** — out of the side facing away from you, where the arrow is — so lay
  the output wire on that side; the other sides are inputs. They never pass a signal straight through, and each
  one adds a tiny delay. A **dice block** passes a pulse only now and then — one in 2, 3, 4 or 6 (its menu) — and
  sparkles when it does: a button, a dice block and a lamp make a little lucky game.
- **Sound & words.** An **alarm siren** wails while its network is ON (three sirens to choose from; a radio
  beacon on the same network turns its map marker red) — give it an OFF switch, everyone hears it. A
  **chime** rings once per pulse (a step plate outside + a chime inside = a doorbell; on a half-second clock it
  rings every half second), a **horn** blasts once and carries farther, a **melody block** plays one note per
  pulse (eight notes, four instruments), and an **announcer** shows a short line to you and your allies: one
  of six preset lines or one you type yourself. A **display** shows its answer above itself: one **symbol** while
  ON and another while OFF (pick them in its menu), its own short **text** while ON, or a **counter** of how often
  its wire switched on (reset in its menu).
- **Playing a tune.** Several melody blocks on **one** network play together, as a chord. For a tune, give every
  note its own wire and its own moment: a **clock** into melody block A, the same clock through a timer block
  set to a **0.5-second delay** into melody block B, through a **1-second delay** into C, and so on — each
  melody block on a network of its own.
- **Things that already react** the moment a conduit lies beside them (no new blocks needed) — they only
  listen: every **lamp** (OFF = dark; mine the conduit and it lights up again — the furniture
  lamps and the modern lamps included), every **door** (ON = held open,
  OFF = locked — it will not open by hand; no conduit = a normal door), a **beam block** (a pulse beams whoever
  stands on it to the partner pad chosen in its menu, free of suit energy; whoever just arrived stays put for a
  few seconds, so two wired pads never throw you back and forth), a **radio beacon** (ON turns its map marker
  red), a **sentry post** (OFF = holds its fire), the **thumper** (a pulse starts its run), a **water spout**
  (OFF stops the water), an **energy fence gate** (ON lets animals through) and a **hydro tray** (a pulse harvests the
  crop into the crate beside it). Also a **force field** (ON = open; a whole field wall switches together), an
  **energy fence** (ON lets animals through), a **campfire** and a **forge** (they burn only while ON), a **heal
  tank** (OFF = it does not heal), a **flower pot** (a pulse harvests into the crate beside it), a **bed** and a
  **seat**. They all keep doing their normal job — a wired forge is still a forge. What they have to say — the
  beacon's "my owner is near", the sentry's "I have a target", the tray's "ripe", the beam block's "someone
  arrived", "someone heals / lies / sits here" — shows on their amber light; a Device Eye puts it on a wire.
  The **sentry post**, the **water spout** and the **heal tank** do their job on their own and you could not see them
  stop, so a wire only switches them OFF when something on it sends a signal — a switch, a button, a sensor, a watcher
  or a logic block. A bare conduit beside them leaves them alone. While a wire holds one of them OFF, looking at it says
  **"Switched off by the Crystal Net"**. (The net carries no power: a sentry post is powered by your base core and
  power relays.)
- **Moving blocks** (they never hurt anyone and never close onto anyone — they wait):
  - **Phase block** — a wall block that turns into shimmering air while its network is ON: a secret door. Phase
    blocks side by side open together; dye them to match your wall.
  - **Trapdoor** — a hatch in the floor. ON folds it open and you drop through (the fall never hurts), OFF closes it.
  - **Bridge motor** — while ON it lays a bridge the way its arrow points, one plank at a time, 2 to 12 long (its
    menu); OFF takes it back in. The planks come and go with the motor's hum and sparks — they only crumble like
    mined rock when you break one yourself.
  - **Piston** — on ON it pushes up to four blocks in front of it one step; set it to **sticky** and on OFF it
    pulls the first one back. It never moves crates, devices, doors or someone else's base.
  - **Lift** — a **lift motor** at the bottom of a 3×3 shaft, a **lift stop** beside the shaft on each floor —
    the bottom floor too: put each stop right next to the shaft, two blocks from the middle of the motor, at most
    **256 blocks** above it (and at least two blocks above it — see *Building it* below). Press a stop (or send it a
    signal) and the platform comes to that floor; a signal on the
    motor sends it to the next stop. A lift needs **no crystal conduits** — pressing is enough, and its stops and
    motor never use up your Crystal Net networks, however many floors it has. Stand on the platform and it carries
    you; it waits while anything stands under it. Short rides go at an easy walking pace; **long rides speed up**
    (smoothly, up to 12 blocks a second, and slow down again before the floor), so even the full 256 blocks take
    less than half a minute. Keep the shaft free: a block in it stops the lift (the motor's amber light), and
    pressing tells you where it stands. A block further up the shaft, or one put in while the platform rides, stops
    it early enough that you keep your head clear of the block. The shaft also needs room for you at each floor:
    two free blocks above the platform, where you stand — a floor without them can't be ridden to. A stop that belongs to no lift, or a motor without stops, says so when pressed. Snow never settles in
    a lift shaft.
    - **Building it.** The 3×3 platform rests **right on top of the motor**, and it always stops level with the
      block a lift stop stands on. So **sink the motor**: dig a **3×3 pit one block deep** and set the motor into the
      middle of the pit's floor — the resting platform then fills the pit, level with the ground, and you just walk
      on. Put the bottom stop on the ground at the edge of the pit, and on every floor above a landing right beside the
      shaft with a stop on it. Every stop stands on the floor where you step onto the platform — **at least two blocks
      higher than the motor**. A motor set *on* the ground leaves the platform two blocks up, too high to climb on, and
      a stop on the ground beside it belongs to no lift; a motor set *into* the ground leaves a one-block step. The game
      tells you right away when you place a motor like that or a stop too low beside the shaft, and a press on the
      motor of a lift that has only its bottom floor asks for a stop higher up. The Codex (*Crystal Net: circuits to
      build*) shows the build as a picture.
    - **Space elevator.** A tall lift can reach above the planet's air (the atmosphere line, where you start to float).
      Stops up there work like any other floor. When a ride carries you out of the air, the game tells you once that
      your **suit now supplies the oxygen** — keep an eye on it. Step off the platform up there and you float as on any
      tower above the line; ride back down to breathe again. (On an airless moon or asteroid there is no air to leave,
      so it says nothing.)
    - **Choosing the floor.** Press **Interact** while you **stand on the platform**, or at a stop where the platform
      **waits** (its amber light is on; the prompt says *"E: Choose a floor"*), and the **floor picker** opens: every
      floor of the lift, the top one at the top, the floor the platform is at marked. Click **Go** and the platform
      rides there — up or down, from any floor. **Name** gives a floor a name (it is stored on that floor's lift stop,
      e.g. *Cellar*, *Workshop*, *Roof garden*); an empty name makes it "Floor 2" again. The motor's own name (its
      menu) is the picker's title. If the platform already waits where you pressed, the game says so.
    - **Lift gate.** A hip-high amber energy grid, one block tall (*Travel & Transport*, workshop, with the lift's
      blueprint: 1 crystal, 2 iron plates and 1 cable make two). Place gates on a floor's landing at the **edge of the
      shaft** — the ring a lift stop stands in, on the floor you walk on. The lift opens every gate of the floor where the
      platform **waits** — an open gate is just its hazard-striped rail on the floor, which you walk over — and closes
      them when it leaves, so nobody steps into the empty shaft; the stop beside them
      stays easy to reach. A gate never closes on anyone standing in it — it waits until you step out. Gates stacked
      on each other switch together; a gate at a height without a floor stays closed. Mined, an open gate gives you
      the gate back.
- **Matter link (beaming crates).** A **matter receiver** gets a name when you place it. A **matter sender**
  picks one of your (or an ally's) receivers in its menu, and every pulse takes one stack (up to 16 items)
  from the crate beside the sender and beams it into the crate beside the receiver — anywhere on the same
  world, no conduit in between, and it respects the far crate's filter. Held ON it sends a stack every two
  seconds. The sender's **amber light** turns on while it cannot send (nothing fits, no crate, no partner); the
  receiver's light flashes when something lands — a Device Eye puts either on a wire.
- **Auto-drill (a quarry in a box).** Three tiers: Mk1 digs the 5×5 square below itself 8 layers deep, one
  block every two seconds, with a tier-1 drill; Mk2 7×7, 16 layers, one block a second, tier-2 ores; Mk3 9×9,
  32 layers, two blocks a second, everything a mining beam could take. It stays where you put it, works while
  its network is ON, and drops everything into the crate beside it. Its menu chooses **only ore** (the ground
  stays standing — the default) or **everything** (a real pit). It stops in front of water and lava, never
  touches anything a player built, and pauses with its **amber light** on when the crate is full or the pit is
  done (a Device Eye on the drill and a siren behind the eye = "come and empty me").
- **Drill laser (a shaft, not a pit).** Place it on the ground with a crate beside it and switch its network
  ON: it lasers a **one-block shaft straight down** from where it stands, a block every half second, **up to 128
  deep**, and puts the **ore and the oil** it hits into the crate — the way to reach a deep oil pocket the scanner
  showed you without digging. **Only ore** (the default) vaporises the plain rock, **everything** keeps it. It stops
  for good at water or lava (in the shaft or right beside it), at bedrock, at anything a player built, when the
  crate is full or at its full depth — the **amber light** comes on (a Device Eye reads it); empty the crate and
  start it again and it continues from where it stopped, even after a reload. Two per player. Needs lubricant.
- **Fabricator (an automatic workbench).** Pick one recipe in its menu; every pulse crafts it once, taking the
  parts from the crates beside it and putting the result back into one. Put a **station block right beside it**
  and it can make that station's recipes too: next to a forge it smelts, next to a campfire it cooks. It needs the
  recipe's blueprint, like a hand craft. Every machine takes from and fills **any crate on any side** of it. Its amber light shows when it is stuck
  (parts missing, no room, you are away).
- **Caller and clone tank (planets, moons and asteroids only).** A pulse on the **caller** brings the peaceful
  animals within 24 blocks and your own companions to the block for about 20 seconds — a dinner bell for the
  herd. The **clone tank** grows a **wild** animal (never a hostile one): its menu lists exactly the species
  you may clone here — the ones you have **scanned on this world** or tamed here (a scan on another planet does
  not count). Pick one, pay **one bait** the species likes and **two matter dust** (from the crate beside the
  tank or your own pocket), wait a minute, and the animal walks out beside the tank — at once, or when its
  network is ON if you set it to release on a signal. Its amber light is on while the clone grows and flashes
  once when it is ready. Clones stay with their tank across reloads; mine the tank and they are simply free.
  Two tanks and six living clones per player, sixteen clones per world. With a **bio lab** the tank also grows
  animals from the **samples** in your sample case — from any world — and **crosses** two species into a new one:
  see § The bio lab.
- **Where it works.** On planets, moons, asteroids, **your own space stations** and **your own ship** — and only
  **while someone is on that world**: your base wakes up with you. While you are on the world, your networks and bases
  keep working even when you are far away from them (the server keeps the chunks they stand in loaded — a few hundred
  per world, fewer in the browser game). **Machines that were running when you left
  catch up** for a while when you come back (one hour by default — a world rule, Tab → Character → world rules,
  *Machines catch up*), and VEGA tells you what they did; timers, sounds and moving blocks just start again.
- **In your ship.** Conduits, switches, buttons, step plates, proximity sensors, logic, timer and dice blocks,
  Device Eyes, the sound blocks, lamps, phase blocks, trapdoors, displays, signal senders and receivers and the
  **ship sensor** work in your own ship — and the ship's own doors follow its wires. The ship's circuits run while
  the ship is parked (landed, or with you inside out in space) and rest in flight. Everything else — drills,
  machines, bridges, pistons, lifts, the radio beacon, beam pad, sentry post, thumper, water spout, energy fence gate,
  hydro tray and the bio lab block — is **decoration only** in a ship: you can build it in, it just does nothing
  there, and VEGA tells you so the first time. (Aboard, the bio lab is the **Bio Lab ship module** instead — see
  § The bio lab.) On a station, build devices **aboard on the deck**, where they work; from a spacewalk the station
  takes ordinary blocks, lamps, the sentry post, the energy fence gate, the hydro tray and the bio lab only.
- **Limits, in plain words.** A network can hold 256 blocks, a world 64 networks and 32 sensors — and one player
  may use half of each, so nobody gets locked out — 8 sound devices can play at once, and each player gets 4
  auto-drills, 4 matter senders, 4 fabricators, 2 clone tanks, 6 living clones, 8 bridge motors, 8 pistons, 4
  lifts (with as many floors each as you like — a lift's stops count as no network) and 8 signal senders. In a ship: 16 networks of up to 128 blocks and 8 sensors. Place something beyond a limit and it simply does nothing — VEGA tells you, and
  mining something back frees the slot.

### Wrecks: repair & claim
- A crashed wreck shows a **wreck panel** (right HUD) with a hull-repair progress bar. Aim at a breach
  (missing hull cell) and press **R** while holding the **matching block** — the panel lists which blocks
  are still needed. When fully repaired, **Claim ship** adds it to your fleet.
- In worlds created with this version, a wreck is the **real ship** that crashed — the same hull, cockpit, cargo bay
  and engines as the flying ship, its doors open, burnt and broken open in places. Loot lies beside the cargo bays, a
  ship module beside the reactor or workshop, a data terminal beside each cockpit. Older worlds keep their box-shaped
  wrecks. A wreck whose ship type was removed from the game can no longer be repaired (its blocks stay).
- **Guardian wrecks** (an idea of Justus). Where your world has **space enemies** switched on, the wreck on a planet
  can be a crashed **Guardian drone**; where it has **UFOs** switched on, a **Guardian UFO**. A planet still has one
  wreck at most — a Guardian wreck takes that place instead of an ordinary ship. Its name starts with *Guardian*, its
  hull is dark with red stripes, and it is full of **cable trays**.
  - **Repair** it like every wreck: the matching block into each breach. The card lists what is missing. Cable trays
    are built at the **workshop** (2 cables + 1 iron plate give 2).
  - **Claiming costs a price** on top: **12 titanium ore and 6 Guardian plates** for the drone, **20 titanium ore and
    10 Guardian plates** for the UFO. The card shows it (*Price:*), and it is taken from your backpack and your ship's
    hold when you press **Claim ship**. If something is missing, the game tells you what. In a Sandbox world, and with
    instant build, the claim is free and the card shows no price.
  - The ship you get is the real thing: see *Guardian ships* under *Ship, modules, building*.
- **Guardian wrecks in space.** The same two hulls also drift among the wrecks of a star system. An ordinary wreck in
  space is salvage and takes no block — a Guardian wreck is **repaired on a spacewalk**: fly close (the wreck card
  opens), leave the ship in your suit, **drill out the burnt blocks** and **place the missing block into each gap**,
  the way you build on your own ship out there. Only the block that belongs there goes in, and the card counts what
  is still missing per kind. When the hull is whole, press **R** at the wreck (or the card's button on touch) to claim it for the same
  price. Two players can repair one wreck together. You may also break a Guardian wreck down for salvage instead —
  then it is gone for good, like a claimed one.

### Factories
- **Factories** are rare industrial halls found on some breathable worlds — metal walls and windows with
  one or more **machine bays** whose presses, rotors and conveyors run continuously, plus a **factory
  terminal** by the door. No two are alike (size, machine count and layout are world-specific).
- Stand near the **factory terminal** to craft from it (Tab → Crafting → **Factory** category). Factory
  recipes turn **cheaper, less-rare raw materials into the same output as the workshop, but in bulk** —
  more input per step, fewer refining stages. The catch: each factory only makes the **1–4 items on its
  own roster**, so a recipe the menu lists may say *"Use a factory terminal that makes this"* — you'll need
  a different factory. In the list a factory recipe is labelled **· Factory terminal**; while no terminal is in
  reach it sorts into its own group further down the list, and in the same group it comes right after its
  same-named workbench twin, so two cards like *Iron plate* read apart. Factory
  crafts **cannot be disassembled** back into their inputs.
- Besides the basic parts (plates, panels, cable, glass, steel, energy cells, circuit boards, polymer) factories
  run a **raw-ore tier**: light alloy, bronze, brass, power cells, carbide, magnets, diamonds and even reactor
  fuel straight from ore — every ore has a second buyer that way. A factory's roster is **pinned the first
  time its hall is stamped** and stored with the world, so recipes added in a later update turn up only in
  factories stamped after that update — a hall you have already found (or claimed) keeps making exactly what
  it made before.
- **Operating a terminal is public** — you don't need to own a factory to craft there. But a spawned
  factory is **read-only** (you can't mine or rebuild it) until you **claim** it: stand at the terminal
  with an **SPS access code** (see below) and press **E**. Claiming spends one code, makes the factory
  **your base** (you and your **allies** can rebuild it freely), and persists across reloads. One code
  claims one factory.

### Greenhouses
- Every village and city keeps a **greenhouse** — a glass house full of crops you can walk into and
  harvest. A **village** grows them in soil beds under a timber-and-glass gable behind a hinged door; a
  **city** runs a two-tier **hydroponics bay** with grow lights and a sliding door, which is easy to spot at
  night. Space stations of any size above the smallest carry the same bay aboard.
- There are three **crops**: the **crop berry** bush (berries), **crop grain** (tall golden ears → grain, edible
  raw but meant for cooking) and the **crop mushroom** bed (mushroom caps) — and since the festivals the **pumpkin**, a wild
  plant of the green worlds you can also sow from its seeds (see "Festivals"). Each greenhouse grows one of them —
  which one depends on the settlement, so a city with several houses serves a mixed harvest, and two stations
  need not grow the same thing.
- Crops are farmed, not wild flora: they are safe to eat on every world, the scanner reads them as **Edible** under
  their own name, and each picked plant **grows back on its bed** after a short while — so a greenhouse is a food
  source you can come back to.
- Want your own? Craft **seeds** by hand — 3 berries → 2 berry seeds, 3 grain → 2 grain seeds, 2 mushroom caps →
  2 mushroom spawn — and plant them on soil (mushrooms also take mud and mycelium) — or on a crafted
  **hydroponic tray** (workshop), which lets any crop root with no soil at all.
- **Trees grow from saplings.** Craft a **sapling** by hand (1 log + 2 plant fibre → 2 saplings) or pick one up
  now and then when you clear leaves. Plant it on soil, grass or mud with **four free blocks above it**; after a
  couple of minutes it becomes a tree with a log trunk and a leafy crown. Under a low ceiling it simply waits.
  Leaves, needles and fronds drop as blocks now — every leaf kind as its own block (#2958) — so you can build and
  shape a canopy by hand — and a sapling
  planted on the dirt floor of a sealed station hall grows just like one on a planet, so an arboretum in orbit
  is a matter of dirt, saplings and headroom. A sapling you pick up stays a sapling.
- **More kinds of sapling.** Every sapling grows its own tree, and you pick it up as itself:
  - **Fir sapling** — pine needles drop it now and then, or craft it by hand (1 log + 1 pine needles + 2 plant fibre →
    2). It grows into a small fir with rings of needles (five free blocks above).
  - **Fruit-tree saplings** — one for each fruit: round fruit, long fruit, grape cluster and banana. Craft one by hand
    from **that fruit** (a clean one, not a toxic one) + 1 log + 2 plant fibre. The tree **always** bears 3–5 of its
    fruit, on any world, even where no tree grows that fruit wild; the banana sapling grows a small palm. The fruit
    takes the colour that fruit has on the world you plant it on, and grows back after you pick it, like wild fruit.
  - **Fifi plant sapling** — only the leaves of a Fifi plant drop it, so you find it only where the Fifi plant grows
    (there is no recipe). You can take it with you and plant it on another world. It grows into a Fifi plant with
    glowing pink blossoms and berries you can always eat (five free blocks above).
  - **Giant mahogany sapling** — giant tree leaves drop one now and then. It needs a free **2×2 patch of soil**
    around it (it grows its trunk into whichever corner has room) and about eleven free blocks above, and it takes
    longer. It grows into a young giant tree of **mahogany trunks**, the same wood as the old giants, so you can grow
    matching wood for repairs.
  - **Bush sapling** — buy it at the **gatherers' market**, for credits. Plant it on soil, grass or mud and after
    a couple of minutes it becomes a small **leafy bush without a trunk**: the sapling's own cell turns into leaves with
    a ring of leaves around it, one or two blocks high and three wide. Plant a row of them for a hedge along a path.
- **Garden flowers and bushes (for beds and paths).** The **gatherers' market** also sells:
  - **Flower seeds**. Every seed you plant on grass grows into one of the meadow flowers — flower,
    daisy, tulip, bellflower, sunblossom, orchid or lupine — each in its own form and in this world's colours, so a bed
    sown from one bag comes out **mixed and colourful**. Which flower comes up belongs to the spot: pick it and sow
    again, and the same flower returns. On soil only the flowers that root on soil come up; on stone nothing grows.
  - **Flower pictures (dyed flower seeds).** Open the hotbar wheel on a stack of flower seeds and choose **Colour**
    (or the **Dye** action in the crafting menu): the whole stack takes one of the 20 colours, free of charge — the
    colour only, seeds do not glow. Every **dyed** seed grows into a **sunblossom** whose blossom wears your colour; its
    stem and leaves stay green, and neither the planet's colours nor the seasons change it. Dye several stacks and plant
    whole **pictures out of flowers**. Picking a dyed flower gives you its dyed seed back and nothing grows in its place,
    so you can rearrange a picture freely.
  - **Bush cuttings**. A cutting plants this world's **wild bush** on grass at once.
- **Big plants for your garden.** Craft these **by hand** and plant them; they stand at once, also in worlds that have none of their
  own:

  | You craft | from | it grows |
  |---|---|---|
  | **Crystal seed** | 1 crystal | a **crystal cluster** on soil, rock or sand (the small crystal plants of an older farm stay as they are) |
  | **Orb plant seed** | 1 berry + 1 plant fibre | an **orb plant** on soil |
  | **Thick grass seed** | 3 plant fibre | a **thick grass tuft** on soil or sand |
  | **Coral fragment** | 2 salt | a **finger coral** on sand or rock, under water too |
  | **Ledge vine cutting** (4) | 4 plant fibre | one piece of **ledge vine** beside any solid block |
  | **Blossom vine cutting** | 1 berry + 1 plant fibre | a **blossom vine** under the leaves of a tree |

  All of them but the ledge vine — it only needs a wall — also grow in a **flower pot** and on a **hydroponic tray** (the blossom
  vine hangs below it). As **decoration** you may put them on any other solid block, steel too: they stay there for good, but
  once picked they do not grow back in that place. VEGA says so the first time.
- **Plants and lamps need something to stand on.** Dig away the block under a plant, a sapling, a torch or a
  lantern — or the block a hanging plant or a fruit hangs from, or the wall beside a ledge vine — and it falls: a wild plant is
  simply gone, while a
  fruit, a sapling, a bred plant (as its seedling), a torch or a lantern lies on the ground for you to pick up. A torch or
  lantern falls with the block it is fixed to: a torch on a wall when you dig away **that wall**, a standing one when
  you dig away its floor, a lantern hanging from the ceiling when you dig away the ceiling. (Torches and lanterns placed
  before they could hang on walls stay where they are as long as a wall beside them or a block above them could hold
  them.) A picked plant whose ground you dig away does not grow back.
- **Furniture lamps.** At the **workshop** you make four lamps from glass, a crystal and brass: the **table lamp**
  and the **floor lamp** stand on the floor, the **ceiling lamp** hangs from the ceiling, and the **wall lamp** hangs
  on the wall you place it against (place it on a floor or a ceiling and it turns to face you instead). Dye one and
  its shade glows in that colour — the brass stays brass. You walk and shoot through them like through a lantern,
  and unlike torches and lanterns they never fall: dig away the wall or the ceiling and the lamp stays where it is.
  A **conduit** beside a lamp lets the **Crystal Net** switch it off and on (see § Crystal Net); mining a switched-off
  lamp gives you the lamp back, dye and all.
- **Modern lamps.** From glass, a crystal and aluminium or steel the **workshop** also makes a **neon tube** for the wall, a
  flat **light panel** for the ceiling and a **ring lamp** that hangs from the ceiling. They work just like the other
  furniture lamps: the dye colours the light, you walk through them, and the Crystal Net or a light switch turns them
  off and on.
- **Light switch.** Made at the **workshop** (no blueprint) and placed on a wall. It needs no conduit: you pick its lamps
  from a list. The first **E** opens that list; later **X** ("Connect lamps") opens it again — with a gamepad or on a
  tablet you find "Connect lamps" in the **Actions** list. **Point at lamps** in that list lets you choose in the world:
  walk around, look at a lamp and press **E** to connect or disconnect it, also in the next room. Connected lamps have a
  frame. **Esc** ends it (**B** on a gamepad, the **Done** button on a tablet), and so does opening a menu or walking away.
  The lamp of the row you point to in the list has a frame too. The list shows every lamp within 16 blocks with its distance and
  direction, and you connect up to **16** of them: furniture lamps, modern lamps, light blocks, strip lights, lanterns and
  torches. From then on **E** turns them all off, or all on when none is lit. One lamp may hang on several switches. A
  lamp with a crystal conduit beside it keeps following the Crystal Net. Anybody may press your switch, but only
  somebody who may build there can connect lamps — in your ship that is only you.
- **Holo computer.** A computer with a glowing hologram screen, made at the **workshop** (no blueprint). It turns its screen
  to you when you place it. Press **E** and it shows the next of four displays: **Blocks Beyond the Stars**, **The Floor Is
  Lava**, a **painting app** and **Space GPT**. They are pictures for decoration, not games you can play. Everybody sees
  the display you chose. Computer, switch and lamps work in a base, a house and built into your ship alike.
- **Kitchen, bath and wardrobe.** At the **workshop** (no blueprint) you make a **stove**, a **fridge**, a
  **wardrobe**, a **toilet**, a **sink** and a **bathtub**. Each stands on the floor and turns its front to you when
  you place it, and mining one by hand gives it back. The **stove** is a cooking place: it cooks every campfire recipe,
  without a flame — it gives no light and sets nothing on fire — and it is the way to cook **aboard your ship** (see
  § Crafting). Press **E** at a **wardrobe** to change your outfit (the same editor as in the Character tab), and at a
  **toilet** to flush it. The fridge, the sink and the bathtub are furniture. All six work in a base, a house and built
  into your ship alike. You can't sit on the toilet or in the tub.
- **Furniture in your ship.** A block you shaped into a **chair**, a **bench**, a **stool**, a **sofa** end or an
  **armchair** keeps its shape when you build it into your ship — the ship you started with and a ship you built
  yourself block by block alike, already on the building site and after you commission it — and you can sit on it
  there like on the ground; taking it out gives you the shaped block back. A **stove**, a **wall lamp** or anything else
  with a front keeps the direction you turned it, and a **dyed** block (a dyed cushion, a coloured or glowing lamp)
  keeps its colour in every ship: everybody sees it, it is still there after a restart, and mining it gives you the
  dyed block back. (In a ship you built yourself a **bed** is a one-cell bed, and a form that spans several blocks
  becomes a plain block.) If you take such a piece out of a ship you built yourself **on a spacewalk** and then ask
  the repair for that cell back, the repair takes **that same shaped or dyed piece** again, not a plain block. A wall
  block cut into a form is **no airtight wall** — like in a base room, only full blocks hold the air. A **lamp** in the ship joins the ship's own
  **Crystal Net** (see § Crystal Net): a **switch** built into the ship beside it turns it off and on — the cabin's
  warm lamps keep their warm light.
- **Where furniture turns up.** The crafting list and the inventory have a **Furniture** category (under **Building &
  Base**) with everything to furnish a home: the bed, rugs, flower pots, cushions, the seven lamps, the light
  switch, the holo computer, the two screens, the item frame, the photo frame, the pinboard, the kitchen, the bath and
  the wardrobe — each stays in its other categories too. None of them needs
  a blueprint. Villagers sometimes **wish** for furniture (cushions for a soft armchair, a table lamp to read by, new
  rugs — see **Wishes** in § People you know & NPC radio calls), the **settlers' shop** sells cushions, rugs and now
  and then a table lamp, the decoration chests of a **liner wreck** may hold cushions and lamps, and two achievements
  wait: **Cosy** (make cushions, from wool or from plant fibre) and **Lights On** (make table lamps at the workshop).
  The idea of more furniture for bases, houses and ships comes from the school club (Ben).
- **Bred plants and seedlings.** A **bio lab** raises a **seedling** from any plant sample — also from a plant you
  crossed yourself. It grows on natural plant ground, on a hydroponic tray or in a flower pot, on any world whose
  air is not corrosive: see § The bio lab.
- **You walk through tree crowns** — leaves, needles and fronds — just like through grass and ferns; only the
  trunk stops you. So you can't stand on top of a tree: you drop through the crown to the ground (or onto the
  trunk). A hedge you build from leaves is decoration, not a wall. Crowns still hide you from view.
- **What you walk through, you shoot and hit through** — leaves, grass and other small plants, torches, lanterns and
  ladders don't stop your weapons, laser or melee, even while you stand inside a tree. Walls and **glass** still do.
  It only works one way: drones, robots, animals, bandits and sentries **can't** see you through foliage, so a bush
  or a crown is still cover against them. Your drill still hits the leaves you aim at.

### Beehives, honey and honey insects
- **The beehive** is a hollow log with two bands of plaited fibre and a flight hole. Build one **by hand** from
  **3 logs + 2 plant fibre + 1 nectar lure** (no blueprint) and put it down wherever you like.
- **It fills by itself — if flowers are near.** A hive needs **flowers within 6 blocks** (and at most 3 blocks above or
  below it): wild flowers, flowers you planted (marigolds and blossom vines count), flowers in a flower pot or on a hydroponic tray.
  Out in the open it gathers **by day**, as long as it does **not rain or snow** and does **not freeze**. In a **sealed
  room of your base** — a greenhouse — it gathers at any hour and in any weather, even on a moon without air: there only
  the flowers count. About **5 minutes** of gathering fill a hive. The time runs on while you are somewhere else on
  the same world; it stands still while nobody is on that world.
- **VEGA tells you** when you put a hive down where no flowers are in reach. The hive is never refused: plant flowers
  next to it and it starts.
- **Harvest:** a full hive shows **comb in the flight hole and honey running over the board**. **Break it** (by hand
  is enough) and you get **2 honey** — the hive **stays**, empty, and fills again. Holding the button does nothing
  more; **let go and hit the empty hive again** to pick the hive itself up and carry it away.
- **Honey** is food (fills 22 and heals a little) and an ingredient: **honey bread** (campfire: 1 bread + 1 honey; fills
  55, the best bread there is), **honey milk** (campfire: 1 milk + 1 honey; a warm drink, see the drinks table) and
  **nectar lures** (by hand: 1 honey + 1 salt → 2 lures — so one hive pays for the next ones).
- **Every world has its own honey insect.** On Earth it is the bee. Everywhere else the world decides: a **bee**, a
  wingless, softly glowing **honey orb** or a **giant bee** — in yellow, green, blue, violet, orange or white. You see
  them over the meadows by day, and a few of them circle every hive near you (a hive also buzzes softly). At night, in
  the rain and in frost they stay home. They never sting; the scanner reads the two new ones as *Honey Orb* and
  *Giant Bee*.
- **Poisonous honey.** On about three worlds in ten the honey insects make **toxic honey** (a green jar): eating it
  **hurts** (18 health). You cannot tell from the hive — look at the jar you got. The **detoxifier** washes it (2 toxic
  honey + 1 carbon → 2 honey, *Bio-Refining* blueprint). Earth's honey is always good.
- **Wild hives** (worlds created since generation 53): on worlds with plant life, a full hive sometimes stands near
  trees or flowers. Harvest it where it stands — it fills again — or take the empty hive home.
- **Your base gardener** harvests the full hives **you** placed around your base on the usual garden round and puts the
  honey into a base crate (or the core's store), like crops and pumpkins. A stranger's hive is left alone.
- **Village beekeepers** (worlds created since generation 53) keep a few hives beside the fields and sell honey — see
  *NPC professions*.

### Ruins & treasure chests
- **Finer buildings** (new worlds): houses, ruins and giant buildings have slopes, finer edges and small roof parts, and ruins
  have lost whole pieces of wall and roof. Worlds that already exist keep their buildings.
- **Ruins** are the collapsed remains of fallen settlements — mostly surviving ground walls, one
  half-standing tower, and rubble overgrown by flora. Unlike bases and stations they are **not protected**:
  every block is **freely mineable**, and what you clear stays cleared. VEGA may hint at *"structural
  echoes nearby — ruins or wreckage"*; bring a scanner, there's often something worth digging out.
  Only ruins hide **scavenge caches** — a village where people live has none. On an older world you may still find
  such a cache inside a lived-in village: it belongs to the villagers, so the screen says *"That belongs to the
  people of …"* instead of offering **G**, and nothing can be taken out of it.
- **Abandoned stations.** On some newer worlds you may come across the ruin of an old **monorail station** out in
  the open: the roof has partly caved in, the lamps are dark, plants push through the cracked platforms, and on the
  track bed sits an **old wagon** that sank down when the power died — broken windows, a bush growing on its roof, its
  benches still inside (you can sit on them). Beyond the hall the dead line runs on with two broken pylon stumps. Look
  for the **salvage** in the wagon and on a platform: old line parts, and sometimes salvaged **rail pylons** or a
  **stop block** — enough to start a line of your own. VEGA mentions an abandoned station when you are near one.
  Like every ruin it is not protected — mine whatever you like.
- **Field records:** ruins, wrecks, buried vaults and data terminals carry **readable texts** — logs,
  notes and plaques that surface while you scavenge them. Each opens in a reader panel, is kept in the
  Journal (*Field records*) and the Codex **Lore** chapter, and some only appear once the story has
  come far enough. Data terminals and monument relic caches may also hold a **net fragment** of the
  story itself. Once your story has started, VEGA picks up the **fragment signals** of the world you are on and marks them
  on your map and your compass.
- **Treasure chests** are standalone lootable caches scattered away from settlements. Each is looted
  **once** and holds richer salvage than ordinary drops — and they are the main world source of a rare
  **SPS access code**.
- **Nothing hides under a frozen sea** (worlds created since generation 27): villages, camps, ruins, chests and the
  other buildings stand on dry land — and where one has to go onto a frozen sea, it stands on stilts **above** the ice,
  never on the seabed under it. A **crashed wreck** near your landing spot lies on dry land too, or on top of the ice
  (or floating at the water line) when there is no dry ground close by. Its name (*"Wreck of the …"*) is in your language. Your ship may still land on thick sea ice.
- **SPS access codes** (`access_code`) are the rare item used to claim a factory as your base. You get them
  two ways, both uncommon: as loot from a **treasure chest**, or by **buying** one from a general trader (it costs a
  lot of credits and is in stock only every third day). Keep one if you find it — it's your key to turning a factory
  into a home.

### Buried G.D.S. ruins & Ressaw (worlds created since generation 35)
*Justus' idea (player report, 2026-11-01).* The guardians of the G.D.S. desert city say *"Go. Don't dig."* — and now
you know why: deep under the sand lies the **old G.D.S. city**, built of purple and red metal and **flooded with
Ressaw**. Every G.D.S. desert world has one under its city; on other worlds such a ruin is **rare**. Only worlds created
with a game version that has generation 35 get them — an older world never changes.
- **Finding one:** on a G.D.S. desert world, look for a **glass hatch ringed in red** in a street next to the landing
  plaza — dig through the glass and climb down the ladder. On other worlds look for a purple-and-red **G.D.S. vent
  tower** with a red light on top and a ladder inside, a few hundred blocks from your landing spot. VEGA tells you when
  you are near an entrance. Down below lies a buried city of about 88 × 88 blocks, lit by glowing Ressaw.
- If your world's **Vaults** option is **Off** (or a server switches ruins off), worlds other than the G.D.S. desert
  have none.
- **Ressaw** (yes — "Wasser" backwards) is a milky, glowing, see-through liquid. You can swim in it, but it **stings**:
  as soon as you touch it — wading or diving — it slowly hurts you (3 health per second on normal hazards, less on
  Light, more on Hard; off in Creative), your health does not regrow meanwhile, and with your head under it you use up
  air like under water and the view turns milky. Get out and you are fine. Armour does not help against it — **suit
  liners** and other corrosion protection soften it. With a **fluid pump** you can pump it into your backpack.
- **Ressaw blocks** glow in the ruin walls. Don't stand next to one for too long — it **cracks**, and if you keep
  standing there it **breaks and the Ressaw flows out**: across the floor, over edges and down through holes, until a
  small amount has run out. It never flows onto you — a drop above your head waits until you step away. Walking past is
  fine.
- **G.D.S. crates** hold **pieces of the Ressaw diving suit** (every ruin has the whole set spread over its crates),
  **Ressaw crystals**, and **G.D.S. logs** — old notes telling how the G.D.S. pumped too much Ressaw, how their city
  flooded, and how everyone got out and sealed it. Select a log in your inventory and press **Read** to open it; the
  Codex keeps a copy under **Discoveries → G.D.S. logs**, readable even after the log is gone. Crates 1–4 of a ruin
  hold the helmet, the suit, the leggings and the boots.
- **Ressaw diving suit** (helmet, suit, leggings, boots): wear **all four** pieces and Ressaw no longer hurts you, and
  your tank holds with your head in it — you can **breathe** down there. Three pieces only soften the sting. Water still
  uses up your air as before. Other players see the milky white suit with its round helmet window.
- **Ressaw crystal ore** sits at the bottom of the Ressaw pools — put on the diving suit to reach it. It is harder than
  titanium: you need a **tier-3 drill** (the diamond drill, the guardian drill or the mining beam). The crates hold a few
  crystals too, enough for the research.
- **Crafting with Ressaw:** research the **Ressaw tech** blueprint (Suit; needs the titanium drill, 170 knowledge plus
  data fragments, titanium plates and two Ressaw crystals). Then the **workbench** makes the four diving suit pieces
  (Ressaw crystal, titanium plate, cable, polymer — the helmet also glass), the **Ressaw drill** (tier 3, faster than the
  diamond drill), the **Ressaw lamp** (two pumped Ressaw, a crystal, glass, cable) and **Ressaw conduits** (four at a
  time). Researchers buy spare Ressaw crystals for credits. Ressaw blocks cannot be crafted — they would
  crack in your base.
- **Ressaw lamp:** wear it in a suit module slot and switch your lamp on (**L**) — it shines like the suit lamp, and
  the world around you looks like day (night sight; it uses one of your three effect places while it is on): the
  ground, the creatures, the sky, the haze and the clouds take a daylight look, and caves get a soft light. It is
  still night, though — the moon and the stars stay in the sky (the stars even shine a little brighter). Only you
  see it this way; other players just see your lamp's beam. It needs pumped Ressaw to build, but never any refills.
- **Ressaw conduit:** works exactly like a crystal conduit, but a crystal net with at least one Ressaw conduit in it
  may grow to **512** blocks instead of 256 (see *Crystal Net*).
- What you find down there: old crates, an empty diving helmet here and there, the head of a broken guardian — and,
  very rarely, the skull of some creature that lived down there long ago. Like every ruin, everything is freely
  mineable.

### Landmarks — giant buildings (worlds created since generation 37)
- On about **every third planet with air** stands one **landmark**: a single giant building — a tower, a gate, a
  mine — far bigger than anything a settlement builds. Never on an asteroid, and at most one per planet.
- Most landmarks stand only as **ruins**, and no two ruins are alike: the same tower loses a different flank on every
  planet. A ruin is **yours to mine** like every ruin, and what you take away stays gone.
- Look for **chests** in the rubble. Some are hidden under a stone; what is in them was decided by whoever built the
  landmark, and a chest you emptied never refills.
- A landmark goes on your **planet map** (♜, pale gold) once you have come within sight of it on foot, VEGA points
  out the first one, and **scanning any of its blocks** reads the landmark itself: knowledge, once per planet and
  landmark, and an entry under **Discoveries → Landmarks**.
- Some have an **underground part** — a mine's shaft, tunnels and caverns. The way in is on the surface; deeper down
  a tunnel may have **caved in**, and you dig through.
- **Animals** may have moved in: they live there, stay there and come back after a while when you chased them off.
  Some landmarks have a **sound** of their own that gets louder as you walk up.
- A few landmarks are **inhabited** — somebody keeps the house. Those are protected like a village, and the keeper
  trades: at a burger restaurant you buy **burgers** (a filling meal) for credits — the keeper also buys meat — and
  only while you stand inside.
- From far away a landmark shows as a **silhouette** on the horizon, well beyond the blocks around you.
- **The giant buildings (worlds created since generation 39).** Worlds made with an older version keep what they
  have; only new worlds roll these.

  | Landmark | Where | State |
  |---|---|---|
  | **Leaning Tower** — a round bell tower with galleries, a spiral stair inside, bells at the top | any planet with air | ruin |
  | **Porta Nigra** — a black sandstone city gate with two towers, halls and galleries | any planet with air | ruin |
  | **Portasseum** — an amphitheatre with black-framed arches, seats, an arena and tunnels under the sand | any planet with air | ruin |
  | **Old Mine** — a headframe over a shaft, three levels of tunnels with rails and carts, caverns with dripstone | any planet with air | ruin |
  | **Golden Bird Gate** — twelve columns and a golden bird on the roof | any planet with air | ruin |
  | **Eifelnyde** — an iron lattice tower on a stepped pyramid with a treasure chamber inside | any planet with air | ruin |
  | **Suspension Bridge** — two towers and cables over water or a valley; walk from bank to bank | any planet with air, only where there is a gap to span | ruin |
  | **Soundi Statue** — a Soundi as tall as a tower on a crystal-cornered pedestal | any planet with air | **intact** |
  | **Castle of Soaniri** — eight towers, a curtain wall and a huge keep; **Soundis live in it** | **always on Soaniri** | ruin |
  | **Singer Statue** — a light-blue Sounder in a robe on a light-blue pedestal: four arms, one raising a golden microphone, one a tablet with a music note, the lower two spread in welcome; the Sounders' choir grows louder as you come closer (a Soaniri you visited before this statue changed keeps the old green copper figure) | **always on Soaniri** | **intact** |
  | **Blocks King** — a restaurant shaped like a giant burger, with a burger seller inside and a lettuce terrace | planets with at least one inhabited settlement | **intact** |
  | **Blocks Restaurant** — a restaurant shaped like a giant bag of fries in teal and white stripes, with golden fries taller than a house sticking out of the top (worlds created since generation 52) | planets with at least one inhabited settlement | **intact** |

- **The two restaurants.** At **Blocks King** you buy burgers, a milkshake and — new, in every world — **iced tea**
  and **berry juice**, all for credits. The **Blocks Restaurant** sells **fries** (one portion, or a bag of 4 that is
  cheaper per portion — a portion fills 45 of your food bar, a burger 70), a burger and two juices. You order from the
  keeper at the counter or at one of the three **order kiosks** in the same room — aim at a kiosk and press **E**; it
  opens the trade screen and you pay in credits.
  And the two do not like each other's food: **go to a keeper** (trade or talk) and you hear what they think of the
  other restaurant — five different lines each, all in good fun.

- **Intact landmarks are protected:** you cannot mine or build on them (admins can). A ruin is open to everyone. A
  template from the editor says which it is (see the editor's *Protection* setting).
- **Building materials:** the stones and layers of the landmarks are made at the **workbench**: *Travertine* (3 stone +
  1 sand → 4), *Blackened Sandstone* (2 sandstone + 1 carbon → 2), *Green Copper* (1 copper block + 1 water), *Mine
  Track* (1 iron ingot + 1 log → 4), *Mine Cart* (2 iron plates + 1 iron ingot → 2), *Burger Bun* (2 grain + 1 water →
  4), *Sesame Bun Top* (4 buns + 1 seed → 4), *Burger Patty* (1 cooked meat → 2), *Burger Cheese* (2 algae rations + 1
  salt → 4), *Burger Lettuce* (3 plant fibre → 4) and *Burger Tomato* (3 berries → 4). *Dripstone* is only mined in the
  caverns.
- An admin can stand any of them in front of them with `/landmark <key>` (see the admin commands); the three small
  samples (`sample_tower`, `sample_mine`, `sample_store`) still exist for that.
- The **torches and lanterns** of the giant buildings hang on their walls, stand on a floor or hang from a ceiling, like
  the ones you place yourself — and when the wall that held one fell, the torch is gone with it.

### Giant ship wrecks (planets: worlds created since generation 42; space: every world)
- Somewhere out there lie the **wrecks of giant spaceships** — far bigger than any ship you can fly: a long **carrier**
  with a flight deck and hangars, a **cruise liner** with pools under glass domes, a **battleship** whose huge cannon you
  can walk through like a tunnel, a **terraforming ark** full of greenhouses, and — rarely — a strange **crystal squid**
  that nobody knows the builders of. **Nobody can build one**: there is no blueprint and no way to craft it. They were
  abandoned a very long time ago, and **everyone aboard got away safely**. The wrecks drifting in one world's space are
  **different ships** — you only meet the same kind twice once all five are out there.
- **On planets** (worlds created since generation 42): about **every 20th planet** has one, lying crashed on the ground,
  its keel sunk into the rock — broken open, scorched in places, sometimes in two or three pieces, and no two wrecks are
  alike. Also on moons and asteroids without air when they are big enough; never on a gas giant. Walk in through its
  hull doors or hangars, or climb in through a hole. On a world with air plants grow through it; on one without air its
  water is **ice** (the liner's pools become skating rinks). A wreck is **yours to mine** — what you take stays gone.
  With hostile machines on, the machines near a wreck are now and then joined by the rare **Guardian with the jetpack**.
- **Chests** stand inside, some hidden under a stone; each fills only once, for whoever opens it first. Some halls have
  a **sound** of their own — soft creaks of the old hull, water trickling in a greenhouse, or a crystal hum.
- A wreck goes on your **planet map** (✖, steel blue, legend *Giant wreck*) once you come within about 100 blocks of it on
  foot, VEGA points out the first one, and **scanning any of its blocks** reads the wreck: knowledge once per planet and
  ship, and its story in the Codex under **Discoveries → Giant ship wrecks**. From far away it shows as a **silhouette** on
  the horizon.
- **In space** (every world, also older ones): every world has **one giant wreck in its start system**; elsewhere a system
  only rarely holds one. It floats above the flight plane behind the launch point, past the derelict stations, shows on
  the radar and on the system chart as *name · Giant wreck* (**M**, click to set a waypoint), and VEGA speaks up the
  first time you come close. Autopilot and waypoints stop in front of the hull, not inside it.
  **Dock** like at a station (fly up and press **E**, or from a spacewalk) — you arrive at its way in. Like a derelict
  station: **there is no air aboard** and only a **faint pull of gravity (0.2 g)** — your **suit tank is your air**, and your ship fills it up again; nobody lives
  there, there is no trading, and it can never be your home spawn. Many halls are **open to space**: fall out through a
  hole and you are on a **spacewalk** right outside it — float back in through a hole or a door and press **E**, or fly
  back to your ship. The crew's old **chests** fill once, the first time anyone comes aboard. An old **Guardian Bay**
  stands in one of the closed halls; on **survival** worlds with hostile machines on it wakes up and sends out guardian
  machines, like a derelict station's (see *Derelict stations* below — mine the bay to stop it). You may **mine** the
  wreck inside and from outside on a spacewalk; what you mine stays mined, and the hull seen from space shows every hole.
  The **ship scanner** names the ship and how big it is.
- **Signs of a long time** (worlds created with this version or later; an older world's wrecks stay as they are):
  - **Failing lamps.** In the giant wrecks and the small ship wrecks about every sixth dead lamp still **flickers**: it
    gives a dim, steady light, and now and then its face blinks bright for a moment. It cannot be switched; mine it and
    you get the normal lamp back. With **Reduce flashes** (or the flicker setting off) it only glows, without blinking.
  - **Alien slime.** About every second human giant wreck and **every crystal squid** has patches of faintly glowing
    green **alien slime** on its floors along the walls — on the squid much more. You walk over it, take it off by hand
    and get one **Alien Slime** per patch cell. At the **workshop** three alien slime make **two polymer**; in the bio
    lab it is a **gel** carrier.
- How often they turn up is a world option: **Giant ship wrecks** (off · very rare · rare · normal (default) · frequent,
  right below *Derelict stations*). It counts for space and for the planets; **off** removes them all, the start system's
  one included.
- An admin can lay one down with `/giantwreck <key>` and travel to one with `/tp giantwreck` — also to the ones in space
  of the system, straight aboard (see the admin commands).

### Lost civilizations (worlds created since generation 43)
Long before you, other peoples lived in this galaxy. They are gone — nobody is home any more — but their buildings are
still there, and somewhere down there somebody is only asleep. Each people left its ruins **only on the worlds where it lived**, so you have to go looking for them. Only
worlds created with a game version that has generation 43 have them; an older world never changes.

- **The Vanished People and the Grand Technicians.** A people that vanished long ago built with **dark, sand-coloured
  stone** and covered it with little pictures like an old script — hardly anyone can read it today. Scientists call their
  machines the **Grand Technicians**: bodies of floating stone pieces around one big eye. All of it lies **deep under
  water on one ocean world** of your galaxy (a new galaxy always has one, unless you set ocean worlds to *Off* in the
  world options). Down there you find the
  **dwelling of a giant Grand Technician** with its huge white eye, **sunken cities** and smaller ruins, and the remains of
  Grand Technicians on the sea floor — a white eye and a few stones, nothing scary. Somewhere there is a big **wall
  picture** of them flying about, happy.
  - **Diving:** your suit tank is your air down there, so keep an eye on it and swim up in time. Inside the giant's
    dwelling there is an **air pocket**: swim into the tunnels under the great eye and up the red glass tube, and you come
    up in a bubble of air above the red fluid — catch your breath there before you dive on.
  - **The red fluid** glows softly in tanks and basins. VEGA thinks it once gave the machines their energy. It is
    **completely harmless** — you can swim through it and it never hurts you. A **fluid pump** takes it: one cell gives
    one **Red Fluid**, and you can put it down again. It **never refills**, no trader buys it and no machine runs on it —
    but somebody down there needs it.
  - **Waking a small Grand Technician.** The small white eyes on the sea floor look as if they were asleep. Pump up
    **6 Red Fluid**, swim to a **small** white eye and press the **Use** key (the prompt appears once you carry red fluid).
    The eye opens, its stones float up — and somebody is awake. It works once in every game you start, for everybody who plays there. The
    giant eye goes on sleeping, and it does not work on other worlds or inside a base.
  - **The one who wakes** hovers in its place, hums and is always friendly. Talk to it with the Use key. **For 8 blocks around it
    you can breathe**, even under water (the O2 bar says *bubble of air*), and hostile creatures leave you alone there. Nobody can
    hurt it. Once you have met it, it is on your **planet map**. You cannot set a base core within 16 blocks of it, and if it gets walled in, it
    moves to a free spot nearby.
  - **Giving it words.** At first it only hums. Answer it, and VEGA notes a free plan for you: the **Language Memory**. Build it
    at a workshop from 1 hacking chip, 2 circuit boards, 4 crystals, 6 data fragments, 4 glyph bands and 4 red fluid, then talk to it
    again and choose *Give the Language Memory*. One is enough for everybody in the world. Did you build a second one? Once it can
    talk, it gives you all the parts back.
  - **Its name.** Every player hears its name in a talk of their own, also when somebody else gave it the memory. There is a present
    with it — a plan and 3 red fluid — and a new page in your Codex. Afterwards you can ask it things as often as you like.
  - **Its plans.** Say *Show me your plans*: the normal trade window opens, with all its plans on every day. They cost credits
    (1,000 to 2,050) and a little knowledge. It sells nothing else and buys nothing.
- **The Labyrinth Builders.** On up to **three poisonous or airless worlds** of your galaxy (planets or moons, each in
  another system) stands a **labyrinth**: walls of near-black stone about **twenty blocks high**, narrow alleys and wide
  avenues, halls, dead ends and several ways in. In the middle is a square with a **great statue** and a chest; smaller
  statues stand in the halls and some dead ends — figures with **big square heads**, two arms and two legs. Nobody knows
  who the builders were or why they built labyrinths.
  - **Keep an eye on your oxygen:** there is no air to breathe on those worlds, and a labyrinth takes a while. You are
    never trapped — you can **mine** through a wall, **climb** it or fly over it with a **jetpack**, and parts of the walls
    have already fallen.
- **Treasure:** look for **chests** in the ruins — some are hidden. Each fills only once.
- **Discovery:** the first time you come near one of their ruins (about 80 blocks — swimming counts), it goes on your
  **planet map** (the ruin icon in sea green, legend *Ancient ruin*) and its builders are added to your **Codex** under
  **Discoveries → Lost civilizations**, with what is known about them; you get knowledge for it once. **Scanning** any
  block of a ruin names the people and the place (e.g. *The Vanished People · Sunken City*), and a loose block of theirs
  says who built it (*Built by: …*) — scanning one also counts as finding them. Blocks of peoples you may know already,
  the G.D.S. and the Sounders, say who built them too.
- **VEGA** speaks up when you find a ruin and at a few special spots inside — each only once.
- **Rumours:** settlers on other worlds sometimes tell you about these places — a sea world with a red light in the
  deep, walls so high you get lost between them. Each rumour you hear only once, and never on the world itself.
  As soon as you can get there with **one jump**, somebody tells you the **name** of the sea world and of its star system. That system
  is then on your star map, and the giant's dwelling is on your planet map when you arrive (on the landing map too, once
  somebody has been on that world). When somebody down there can talk, settlers tell of plans for sale.
- **Admins** standing on such a world get there with `/tp civ` (`/tp` on its own lists them with their names) — for a
  sunken ruin that is its floor inside the ruin (beside the big eye at the giant ruin), so mind your air.
- **Seeing under water:** on the sea worlds the water is clear — you see about 30 m. Where the sea was too shallow, the
  sunken ruins lie in a wide crater whose sides slope down to them, and the small remains of the Grand Technicians also lie
  in the hollow right around the giant eye.
- **Building with their blocks:** the ruins are not protected — mine what you like, and what you take stays gone. Their
  blocks are **found only** (you need a drill): **Glyph Stone**, **Glyph Band** (set several side by side and the band
  runs on), **Technician Eye**, the eight **Mural Tiles** (put them together: tiles 1–4 in the top row from left to right,
  5–8 below them), **Maze Stone** and **Carved Maze Stone**. **Dark Sandstone** you can also make at the **workbench**:
  4 sandstone + 1 carbon → 4.
- On those worlds there is no other giant building and no giant ship wreck; villages, camps and everything else can still
  be there.

### Guardian giants (the boss)
- Out in the wild lie **fallen giant machines**, fourteen blocks tall when they stood: plated legs, broad shoulders and
  three glowing eyes. Long ago giants like these built and shaped whole worlds. Most of them are **dead for good** — but about **one in
  four** still holds a little power.
- **Finding one:** come within about 48 blocks and it goes on your **planet map** (*Guardian giant*: lying, awake or
  defeated); VEGA tells you about the first one you find. Its blocks are ordinary blocks — you may mine a dead giant.
- **Waking one** — only on **survival** worlds with hostile machines on (never in Peaceful or Creative; even after the end of
  the story they still wake): walk within about **40 blocks** on foot and, if it can wake, **one of its eyes flickers** and
  VEGA warns you. Come within about **20 blocks** — or start digging at its body — and **all its lights switch on**; a
  moment later it **stands up**. A boss bar shows its armour.
- **Fighting it:** it **always warns you before a blow**:
  - **It lifts a foot** → a **stomp**: a shock wave around its feet — step back.
  - **It crouches and a red shadow lies on the ground** → it **leaps** and lands there with a shock wave — run out of the
    shadow.
  - **Its eyes glow** → a **laser** along its gaze — get behind a wall or a block; cover stops it.
  - **It tears a rock out of the ground** → it **throws** it at where you stood — keep moving.
  - At **half its armour** it gets angry at once: it is faster, attacks more often and calls **two Guardian robots** (twice at
    most).
  - **While it stands up and while it flies into its rage nothing can hurt it**: your hits bounce off with a flash and a
    clang and cost no suit energy (nor the Guardian speeder's). Wait a moment, then strike again.
  - Its armour also slows down **fast guns** (laser pistol, blasters, the Guardian laser's single shots): one shot about
    every 0.8 seconds counts, the ones between bounce off and are free. Swords, bows, slower guns and the Guardian laser's
    held beam work as always. Friends each count for themselves.
  - If you hide, it stands still and **searches** with its eye. It never breaks a block, and it never walks into deep
    water, into lava or down a cliff — and never far from where it lay. Hit it between its attacks: melee, guns, your
    base's sentry posts and your Bodyguard Guardian all hurt it.
- **If everyone runs away** (or is knocked out), after a few seconds it walks back to its place, **lies down again** with its
  lights still on and **repairs itself** — next time you come close it stands up at once.
- **Defeating it** (only once — it never wakes again): it sinks to its knees and falls; its body stays where it fell, lights
  out. **Everyone who fought it** — who hit it or was hit by it — finds their **own locked crate** beside it: plenty of
  **guardian plates**, carbon, and the giant's memory teaches you **one guardian blueprint you do not know yet** (guardian
  gear, sword or drill). If you know all three already, a **finished guardian piece** waits in your crate instead. Your
  first defeated giant earns the achievement **Giant Slayer**.
- **In VEGA's story:** point your **scanner** at any block of a giant to read it (a discovery for your Codex, once per
  giant) — VEGA then remembers who built them. A defeated giant moves the story on like several machines at once and
  always brings back one of **your personal memories**. Your crate also holds the giant's **memory core**: carry it, and
  VEGA reads its **last order** into your Journal (*Story* page, field records). What VEGA says about the giants changes
  with how far your story has come. In chapter 4 she even sends you to find one (*The Fallen Giant*).
- **Admins** can lay a giant that can wake in front of them with `/giant guardian` and travel to the giants of a world with
  `/tp giant` (see the admin commands).

### Guide towers, the hacking chip and the sleeper (worlds created since generation 47)
- On worlds where people live you may find the ruin of a **guide tower** — a tall mast of blue-grey metal, broken,
  leaning or fallen, with small red lamps still burning. The settlers call these towers **the sky-lights**: long ago
  their light led the ships in. They are rare, but the first inhabited world of a new save always has one. The whole
  ruin is protected (nothing can be mined), its chests can be looted, and a ladder or stairs lead to the highest platform
  that is left. The map marks a tower once you come near on foot, and while its light burns
  the map shows everybody the towns of that world; a world option (*Guide towers*) sets how often they stand.
- **The relay console** stands in the room at the tower's foot. Press *Interact* on it: each time it shows another of
  its old records.
- **The hacking chip** talks to the old machines. Hunters carry one now and then, researchers sell one every third day, and the
  workshop builds one from 10 titanium plates and 20 Guardian plates. Keep a chip in your backpack and press *Interact* on the console: it takes
  one chip, the tower's lamps turn **blue** from the bottom to the top, the console plays its last message, and the
  tower marks the places it still knows on your map (landmarks, wrecks, old sites, other towers). A tower stays blue for
  everybody.
- Beside some towers stands a small wooden **guard post** with a sealed **capsule tank**, three blocks tall. A chip opens it — and
  somebody steps out. Talk to him; he has a gift for every player, once. Afterwards he lives in the nearest settlement.
- VEGA's story sends you to these places: *The Sky-Light* (chapter 2), *The Sleeper* (chapter 5) and *ECHO's Call*
  (chapter 6). These three missions stay open when the story moves on — you can finish them whenever you like.
- **Admins**: `/spstower list` and `/spstower <key> [post|nopost]` lay a tower in front of you, `/tp tower [n]` travels
  to the towers of a world.

### Sol — our own solar system
- In a world with the **hidden star map** (every new world), our own solar system appears once you have flown to
  **eight star systems**: faint signals come in from far out, and **Sol** is on your star map — and on your allies' —
  out past the rim, in your language. Other players get it when they have been that far too. In an older world whose
  galaxy **grows** (world option *Growing galaxy*), Sol appears after the galaxy has grown six times. It has its real
  21 bodies — Mercury,
  Venus, Earth with its Moon, Mars with Phobos and Deimos, Vesta and Ceres in the asteroid belt, Jupiter with Io,
  Europa, Ganymede and Callisto, Saturn with its ring and Titan, Uranus, Neptune with Triton, Pluto and Charon. On
  the travel screen's chart, the system chart and in the cockpit hologram they have their real colours — a blue Earth, a red
  Mars. The travel screen and the hologram draw the inner planets a little farther apart than they are, so that you can tell
  them from the sun and from each other; the order is the real one. The gas
  giants look much bigger than the Earth in the flight view, and you can land on their sky islands like on any gas
  giant.
- **Earth, the Moon, Mars, Venus and Mercury are made from real maps**: the continents, mountains, seas and climate
  zones are where they are on the real planets (the Sahara is desert, the Amazon rain forest, Siberia boreal forest,
  Greenland ice). The scale is small — one block is about 2.5 km — so a city covers a whole region and the mountains
  are much steeper than in reality. The other bodies are generated like every other world.
- **Mars** is the red planet. Its ground is **Red Sand** — the rusty regolith that covers Mars; you clear it by hand
  and it trickles down like sand — over **Red Rock**, which you drill like stone. Both drop themselves, so you can build
  with them. Only the poles carry ice, and the high Tharsis volcanoes are dark basalt. Nobody ever lived on Mars: you
  will find no ruins, monuments, rune stones, wrecks or other buildings there, only the scattered net fragments. If you
  visited Mars before this update, anything already standing there stays, but no new ruins appear, and the ground
  everywhere you have not dug looks red now.
- **The Earth** has nine big, inhabited cities of the space age, each with its landing pad in the middle, its own
  colours and its landmarks: **London** (covers the whole island), **Paris** (the Tech Eiffel Tower), **Berlin** (the
  Brandenburg Gate and the TV tower), **Cairo** (the pyramids of Giza stand in the desert south-west of it), **Tokyo**
  (the Sky Signal Tower), **Sydney** (the Harbour Shell Hall), **Toronto** (the Sky Needle), **New York** (the Statue
  of the Stars and the red-and-purple **G.D.S. Tower**, guarded by the G.D.S. machines, with traders inside) and **Rio
  de Janeiro** (the Statue on the Mountain). The city landmarks are protected; the pyramids are ancient ruins you can
  walk into. You land at London first.
- **Hover trains** connect the cities: the *Atlantic Line* (Berlin – Paris – London – New York – Toronto), the
  *Orient Line* (Paris – Cairo – Tokyo – Sydney) and the *Americas Line* (New York – Rio de Janeiro), on pylons across
  land and sea. Each has a public train that stops at every city for 30 seconds; anyone may ride it. The station halls
  stand beside the cities' streets; the lines run along the streets and around the cities, never through a building.
  Paris and New York have one hall for each of their lines — change on foot. The boards show the line and the next
  stops. On the long lines the train runs faster than a player's own train; it slows down in the bends. On a world that
  reached Earth before this update, the lines are laid anew: the old pylons and halls disappear, and the new ones are
  built as you come near. What you built in a line's way stays — the train may run through it.
- **The Earth's animals** live there in their climate zones: dogs, cats, rabbits, cows, sheep and chickens on the
  temperate meadows (dogs, cats and cows also in the savanna, sheep also high in the mountains, rabbits also in the
  tundra), monkeys and parrots in the rain forests, elephants in the savanna, eagles in the high mountains, and dolphins
  and whales out at sea — never in a lake or a river. Every animal looks a little different (a cat may be black, tabby,
  ginger or tortoiseshell). Dogs and cats are tamed by feeding them (meat or milk), monkeys beg for bananas. People keep
  dogs and cats as pets — in the villages and in the big cities, where you meet them walking beside their owners — and
  the pens keep cows (milk), sheep (wool) and chickens (eggs).
- **Dogs and cats on other worlds** (worlds created since generation 49): on some worlds with breathable air they live
  wild, and villagers keep them as pets.
- Somewhere deep in the **Amazon rain forest** lie the ruins of the **SPS headquarters**: the main building, a hangar
  with old ships, three levels of huge broken servers underground with the chamber where the first CORE lived, and the
  great hall: its gate is broken and the gate wings lie on the floor, a fallen three-eyed guardian giant lies in the
  middle, a broken glass sphere rests on a big round pedestal at the far end, and a stair behind it leads down to four
  wrecked server rooms (worlds that visit Earth for the first time since this version; an Earth already visited keeps its
  old hall). The nearest landing pad is a long walk away; the map shows the place once you have found it.
- **Admins**: `/sol` makes Sol appear at once (for testing); `/system <key>` does the same for any hand-made star
  system.

### The escort cruiser (the space boss)
- Sometimes VEGA warns of **a jump signature** — and about twelve seconds later a big Guardian cruiser with a long
  barrel comes out of hyperspace, far away from you. It is many times as long as your own ship — and it is the very ship
  whose wreck you can board later. You can hit it anywhere from the bow to the stern. A boss bar at the top shows its hull and shield, and the boss music
  plays. It never comes in the start system or in a peaceful world, and only when your ship carries weapons.
- Its **mega laser** warns you first: the barrel glows, a thin aiming line points at your ship and the HUD says so. Do a
  **barrel roll** just before it fires, fly out of its reach or get behind an asteroid. A hit never destroys a healthy
  ship at once. At half hull the cruiser gets angry, fires more often and calls two drones.
- An **ion pulse** drops its shield at once.
- **Flying away is fine**: if nobody is near for a while, it jumps away again. If you lose your ship to it, VEGA gives you
  a short tip for the next try: repair your hull first; **Hull Plating** (it needs steel), a second weapon or an **Ion Pulse**
  make the fight easier.
- **Its shield does not recharge, but yours does** (VEGA says so when it comes). Fly away for a moment, let your shield fill up and attack again: with some
  patience the starter ship can win, too.
- A beaten cruiser stays as a **wreck you can board** — dock, or go in through a hole on a spacewalk. Only robots are
  aboard. Every pilot who fought finds a crate of their own near the way in, and on the bridge stands a console with a
  red light: a hacking chip turns it blue. Nobody was at the controls – a machine flew the ship; VEGA tells you when you
  first come aboard, and the console, once a chip opened it, shows a log about it (on the cruiser from VEGA's story it
  holds something else). The fight left its marks inside: charred plating round the holes, dark
  screens and a few loose hull plates on the decks. Aboard, the line with your place says *Wreck of an escort cruiser*; it
  is not called a station.
- **Scan the wreck** from your ship: it reads as an *Escort cruiser wreck*, and the first scan of each wreck is worth
  knowledge.
- With several ships in a fight, a ship that is shot down sends only its own crew home; the others fly on.
- **Admins**: `/cruiser` calls the boss into your flight (`/cruiser echo` the one from VEGA's story).

### Monuments & runes
- Somebody was here long before you. **Monuments** are the relics they left: a half-collapsed
  **arcade** of arches, a free-standing **gate** that leads nowhere, a ring of standing stones
  (**stone circle**), a weathered **obelisk**, or a **rune altar**. Each world carries up to three,
  and never two of the same kind.
- They are the only structure that also stands on **airless moons and dead worlds** — nobody needed
  air to raise them, and nothing has weathered them since.
- Every monument is carved with **glowing runes**. **Scan one where it stands** and you read the
  inscriptions themselves: that is worth far more **knowledge** than identifying the stone, and it
  goes into your Codex under **Discoveries → Monuments**. Each kind of monument pays once **per
  planet**, so the stone circle on the next world is worth walking to as well.
- Scanning a rune block you mined and carried home only identifies the material — the writing needs
  its monument.
- Monuments are **freely mineable** like ruins (the masonry, `Ancient Brick` and `Rune Stone`, is
  yours to build with), and what you clear stays cleared. Roughly one in three hides a small
  **relic cache** nearby.
- **Runes wear the colours of their land** (Screelit's idea): a `Rune Stone` shows its music notes —
  and an `Ancient Brick` its stone and moss — in the colours of the biome it stands in: green on a
  meadow, gold in the desert, icy blue in the frost, red-hot on volcanic ground, teal in a marsh,
  silver on bare rock, violet among crystals and acid-green on poisoned ground. A monument's runes
  glow in the same colour. Carry one somewhere else and it takes that place's colours; in your ship,
  on a station, in your hand and in the inventory it shows its own blue-green notes. A **dye** still
  recolours it, and the **Glow** action makes it shine without painting over the notes.
- **Fossils** (worlds created from terrain generation 21 on): some relics are not built but *died* —
  a **sauropod skeleton** lying on its side, a **giant skull** you can walk into, a **serpent's spine**
  winding over the ground. They are made of **bone** and carry no runes: **scan the bones where they
  lie** and the find pays like reading a monument's runes (Codex → Discoveries → Monuments); a bone
  pile elsewhere is only a material.
- **Rune shrines** (worlds created from terrain generation 36 on): rune stones no longer stand alone
  on the hills; they stand in small **shrine ruins** — a round, worn floor of ancient brick, broken pillars (sometimes an
  arch over the way in) and the rune stones in a **ring around an altar stone** in the middle. About half of them still
  have **all eight stones**: such a shrine is a **singing shrine** — it answers the Sounders' shrine steps exactly like a
  ring of eight you build yourself. The others have lost some stones (three to six are left, a stump where one fell):
  their stones still sing, and you can put the missing ones back. On most worlds you find a shrine every hundred and
  fifty blocks or so, and a complete one is usually only a short walk from your landing pad. Like every ruin they are
  free to mine. Older worlds keep their lone rune stones, and so do the few special worlds that never hold ruins of
  their own (Titas and Valuma).

### Mysteries: one-of-a-kind places & space surprises
- Three places exist **exactly once per galaxy**: the **Singing Shrine** (a ring of rune pillars with
  quiet keepers living around it), the **Sealed Observatory** (a glass dome of the old Service), and
  **The Long Quiet** — a named derelict drifting in one system's space, boardable like any station and
  full of salvage and its ship's manifest. Where they stand, only a **Friend**-tier NPC will tell you
  (and mark your map); the derelict shows on the star map of its system. Step off its torn corner and your suit
  floats; drift too far and you are brought back aboard.
- Space holds two friendly surprises: a **life pod** sometimes drifts through a system — a small orange capsule
  with a blinking beacon and someone waving behind the porthole (orange on the radar). **Fly close** — within
  about 14 flight units; no tractor beam is needed — and the survivor comes aboard: you rescue them (a small
  thank-you, a new person in *People you know*, and a radio call later). And an **anomaly** no catalogue
  explains — a shimmering bubble with glitching blocks around it (a teal blip that shifts colour on the radar):
  only the **ship scanner** reads it, for knowledge and a field record. It is **not a wormhole** — you cannot fly
  through it. It is labelled **Anomaly** on the radar, the chart and the target lock, and when you fly close to it
  (or press **E** next to it) a short line says so and how to scan it — once you have scanned it, that you have
  read it already. Both sit still where they were found, show on the system chart, and stay pinned at the radar's
  rim.
- **Wormholes** are rare rifts in space-time — a glowing tear with a bent, shimmering edge (violet zigzag on
  the radar). Each one is one end of a pair linking **two star systems**, and it works **both ways**: fly up to
  it and press **E** — no jump generator needed. You come out next to the other end, which takes you straight back.
  Where one leads reads **???** until you have flown through it or scanned it with the ship scanner; known pairs
  show as violet zigzags on the galaxy chart. Wormholes never lead into the story's special places. How many a
  galaxy has is a world option (**Wormholes**: off · very rare · rare (default, about one pair in a standard
  galaxy) · normal · frequent).
- Many systems also hold a **space wreck**: the travel screen lists it with its ship's name and "Wreck",
  it shows amber on the radar and on the system chart (**M**, click it to set a waypoint), and it is a
  **fly-to**, never a quick-travel destination. Coming close reads its manifest (a field record, and the
  wreck counts as visited); the **mining laser** carves it up like an asteroid for plating, cabling, a metal
  and now and then a data fragment — an EVA pick works too. Salvage pays **once**: what you carve off stays
  carved when you come back (even after a restart), and a wreck stripped to its last plate is gone for good —
  the travel screen then says *salvaged*.
- Many systems hold a **debris field** too: a cloud of wreckage — torn plating, scorched panels, now and then
  crystal — around a still-ticking **flight recorder**, listed on the travel screen with a coined name and
  "Debris field", copper on the radar and the system chart (**M**, click it to set a waypoint). It is a
  **fly-to** as well. Coming close reads the recorder (a field record and a short story of what broke here —
  a freighter's spilled cargo, a shipyard's scrap, a broken satellite, alien wreckage, an old battle); the
  **mining laser** or an EVA pick breaks the fragments for scrap metal, plating, cabling and the like (they
  drift back in on your next visit, like belt rocks), and the **tractor beam** pulls in the one or two sealed
  **salvage capsules** — energy cells, circuit boards, data fragments — which pay **once per galaxy**, like the
  wreck. Inside the field, drifting rubble **taps your shield** every few seconds while you move (never the
  hull — a ship without shields just hears the clank), so take it slow. The scorched box with the beacon in the
  middle is the recorder itself — the target lock calls it **Flight recorder** — and it cannot be salvaged; once a
  field is carved out, VEGA says so. Loot floating free after a break shows as **Loot** on the lock. How many
  systems hold a field is a world option (**Debris fields**, advanced page: off · very rare · rare · normal
  (default) · frequent).
- **Derelict stations** are wrecks of the old stations from the early days of the game — the boxy kind: a cube hub
  with a dark collar and a band of windows, four arms with a pod at each end, two big blue solar wings and a mast on
  top. Every one of them is broken: one solar wing is half torn off, the mast is snapped (its dead beacon floats
  beside it), the hull is scorched and rusty, with torn panels, holes and loose bits drifting around it — sparks fly
  now and then, and the old beacon still flickers. They are real stations, not pictures: you can walk through the hub,
  the tube arms and the pods (the hangar, an old trading corner, a medbay and quarters). Every new world has **one in
  its start system**; elsewhere a system only rarely holds one to three. They float above the flight plane behind the
  launch point, show amber on the radar and on the system chart as *name · Derelict station* (**M**, click to set a
  waypoint), and VEGA mentions one the first time you come close. (A derelict you already boarded or mined before this
  update keeps the shape it had.)
  **Dock** like at any station (fly up and press **E**, or from a spacewalk) — you arrive on the command deck in the
  hub. Aboard there is **no crew, no trading and no mission board** — nobody lives there, the old trading posts are
  broken. The **life support is dead: there is no air anywhere aboard**, not even in a room whose hull is still closed
  or one you close yourself. Your **suit tank is your air** in there — it drains the whole time, and your health drops
  once it is empty — so keep an eye on the oxygen bar and fly back to your ship in time: aboard the ship it fills up
  again. The first time you board a derelict VEGA reminds you, and a warning line says so each time you come aboard.
  The **gravity is nearly gone** as well: with its systems dead, only a **faint pull (0.2 g)** is left aboard every
  derelict station and every wreck. You still walk the decks, but a jump carries you several blocks up, and the time
  display shows the 0.2 g. Jumping and gliding down a few decks does not hurt there: you can drop about 24 blocks unharmed,
  a fall down a whole giant ship still hurts. (The Long Quiet, whose life support still runs, keeps its normal gravity.)
  If you **fall out through a hole**, you are on
  a real **spacewalk** right outside that hole (VEGA tells you): your ship waits beside the derelict (or where you left
  it floating, if you came over on a spacewalk), and your suit
  tank is your air. Float back in through a hole or a door, look at it and press **E** — you come aboard right there (by a door:
  on its inside) — or fly back to your ship. A derelict is **nobody's**: you may mine it — inside, and from outside on a spacewalk (like salvage: with a
  drill, block by block) — and patch it. What you mine stays mined (also after a restart), and the hull seen from space
  shows every hole you made. Mining a broken trading post gives you a working **Trade Post** block. Old **supply
  crates** stand against the walls: walk up and press **G** to take what the crew left behind — medpacks, rations, a
  little scrap, sometimes a field medkit and sometimes **spoiled food** (you can eat it, but it gives you a small tummy
  ache and hardly fills you up; the suit's ration dispenser won't take it). Every crate also holds one or two **old log
  entries**: notes from the people who lived there — who they were, what happened to the station and how everyone got
  out. Select one in your inventory to read it (**Read** opens it in the reader); the Codex keeps a copy under
  **Discoveries → Station logs**, so you can read it again even after you dropped the note. Each crate fills only once,
  for whoever opens it first. In one of the bigger rooms stands an old **Guardian Bay** — a broken maintenance dock
  that still glows red. About a minute after you come aboard it wakes up and sends out a **Guardian robot** or a
  **scan-drone** (aboard a giant ship wreck now and then the rare Guardian with the jetpack), then another one about
  **every 5 minutes** while you are aboard — never more than **three** of its machines at a time (VEGA warns you when the
  first one shows up). They fight like the machines on planets: shoot or
  hit them with any weapon, and each drops a little carbon. **Mine the bay** (any drill) and no more machines come —
  for good, also after a restart — and you get circuit boards, copper wire and a power cell out of it. The guardians
  never leave the station, and on **Peaceful** or **Creative** worlds (or with hostile machines switched off) the bay
  stays quiet. You cannot make a
  derelict your home spawn. How often systems hold one is a world option (**Derelict stations**, advanced page:
  off · very rare · rare · normal (default) · frequent; off also removes the start system's one).
- **Giant ship wrecks** drift in space too — one in every start system, the wreck of a huge old ship you can board and
  explore like a derelict station (see *Giant ship wrecks* above).
- Every **asteroid** listed for a system stays a visible dot from anywhere in that system, and the green
  bearing blips on the radar's rim carry the body's name — the chart's waypoint is still the quickest way there.
- Everything in this section appears under every preset and is peaceful — nothing here fights back, except a
  derelict's (or a giant wreck's) guardian machines (above), which follow the hostile-machines setting like the machines on planets; the
  debris field's rubble only taps the shield.

### Bandits (robbers, camps, pirate space)
- Bandits are **people**, not machines: they look like the villagers — the same faces and hair (some are bald) — but
  you can tell one by the cloth mask over the nose and mouth and the scruffy jacket — not by glowing eyes, which belong
  to the Guardian robots. A robber who fights raises its weapon: the gunner aims, the one with the blade holds it up.
- **Lone robbers** roam some survival worlds. One may walk straight up to you and demand roughly a
  third of your two biggest stacks (**never your tools**). You have ~25 seconds and a real choice:
  **[1] Hand it over** — the robber keeps its word, leaves, and won't bother you again for a long
  while — or **[2] Refuse** (attacking or just ignoring it counts as refusing) and it fights.
  Players with empty pockets are simply left alone. Kill a bandit and its loot is yours — including
  anything you paid it earlier. Robbers also drop **robber cloth**. Bandits (robbers and raiders alike) only ever
  ask for goods — **never for your credits**.
- **The robber disguise:** wear the **robber mask AND the robber jacket** (sewn from robber cloth, see §5 → Inventory)
  and a lone robber who walks up looks you over, takes you for one of his own ("Oh — you're one of us!") and walks
  on without asking for anything; after that you are left in peace for as long as if you had paid. The mask alone or
  the jacket alone fools nobody. Camp guards still attack (they guard their camp, they don't rob), raider ships in
  space are not fooled, and a robber you attack fights back as always.
- **Bandit camps** are small raider outposts (huts, palisade, campfire) whose guards attack on
  sight but never chase far from home. Their **stash** holds better loot than ruins. The camp is
  **freely mineable**; a razed camp stays razed, and once all guards are down the camp is cleared
  **forever** — no respawns.
- **Pirate space:** about a quarter of star systems have a bandit reputation — VEGA warns you on
  entry, *before* anything happens. There, a raider ship may warp in and hail you with a cargo
  demand (drawn from inventory **and** hold) while you keep flying: pay and it warps away for good,
  refuse or open fire and it fights. Raiders fly **real ships** — one of the known ship classes in
  near-black plating with a rust-red band, mostly the small ones, now and then a big hauler — and
  turn toward where they are going; the bigger the hull, the more hits it takes. Shoot one down and its
  ship **breaks apart**, leaving wreckage you can carve for scrap like any debris. Raiders only appear
  where the rules let you shoot back.
- The **"Bandits"** world option (world options / at creation) scales all three — Off disables them
  entirely (peaceful/family presets default to Off).

### Missions & bounties
- **Mission boards** stand in settlements and aboard space stations — and wherever you build one: **in your base**
  (a resident runs it as your quartermaster) and **in your own ship** (it works by itself; see §5 → Ship, modules,
  building). The compass and the planet map show the boards around you (#4894). **Aim at a board and press E** to open its jobs (Tab → Missions); vendors and board givers hand out
  gather/delivery jobs. Accepted missions are tracked in the **Tab → Missions** tab; report back to the
  giver for the reward. A short message names the mission and says what happened — **accepted**, **complete**
  (only when you really hand it in) or **posted** (your own mission) — in your language. Crystal Net jobs name
  what the circuit must do ("Circuit · a switch turns on a lamp 0/1").
- **Every delivery job tells a little story:** the job says **who** needs the goods (the board's quartermaster, by
  name) and **why** — the village smith has worn out every hoe, a station's radio mast lost its cables, the beekeeper
  down the road has run out of honey jars, a travelling band radios your ship for new guitar strings. A station tells
  station stories; your base's quartermaster passes on what **neighbours and visitors** need (never "your own base
  needs…", #3227); your ship's board takes radio orders. When you hand the job in, the
  "complete" message says **what came of it** ("Thanks to your copper the station's radio works again — two freighters
  have already docked!"). A job keeps its story, even after a restart. On worlds with the optional AI backend the
  quartermaster tells the same story in their own words.
- **Board jobs and bounties pay credits.** The jobs a mission board hands out (deliveries, build and survey jobs, big
  orders) and the camp and raider bounties pay some **credits** on top of their item reward — the job's card and its
  page show how much (*"0/3 · 35 Cr"*), and the "complete" message names it. Story jobs, the courses' jobs and
  villagers' wishes pay no credits.
- **Post a mission yourself:** the Missions tab's **Post a mission** form sets a job for other players — a title, a
  description, what has to be done, and a **reward** you stake from your own pockets. Beside the items you can add
  **credits** (*Credits as a reward*; leave it at 0 if you like): at most **200 Cr** per mission and 200 Cr in total
  per in-game day. The credits leave your wallet when you post. Whoever completes the mission gets your items and
  your credits; once **somebody else** has completed it, you get **one and a half times** your stake back — the items
  as before, the credits too. If you are offline then, both wait for your next login. Items that find no room in your
  backpack (or the hold, when you are aboard) are not lost: they wait too, and come the next time you join with room for
  them. Completing your own mission brings you nothing extra.
- **Starter jobs:** *First Iron* waits in your Missions tab from the start. The repeatable **Cable Supply Run** is a board
  job: it is offered at any mission board — a settlement's, a space station's, your base's or your ship's (stand at the
  board to take it) — and taking it counts as your first job from a board. Being repeatable, it does not move the story.
  *Guard the homestead* is offered at any board as well while scouts visit bases.
- **Camp bounty:** a settlement mission board on a planet with an uncleared **bandit camp** offers a
  bounty to drive the bandits out. Accepting it marks the camp on your planet map (key **M**); clear the
  camp — everyone holding the bounty gets credit, so it's co-op friendly — and report back for a reward
  that beats the usual gather jobs.
- **Raider bounty:** station mission boards in **pirate systems** put a price on the raider ship prowling
  the sector. While you hold the bounty, the raider *will* show up on your next flight — destroy it and
  report back. Bounties follow the world's **Bandits** option: no bandits, no bounty missions.
- **Police jobs ("Wanted: …"):** a settlement with a **police station** puts one wanted robber on its mission
  board — *Sneaky Sid*, *Sock Snatcher Sam* and their friends. Take the job and the robber shows up in a hideout
  **near the settlement**, marked on your planet map (key **M**). Only an **arrest with the shock cuffs** counts:
  knock him down, then cuff him while he lies there. Beat him in a normal fight and he just runs off — about a minute
  later he is back in his hideout. Report back at a board — or to the **police officer** of any station — for
  **credits** and a small reward. The officer also hands the job out in conversation (*"Do you have a job for me?"*).
  You can hold **one police job at a time**; the robber belongs to you (another player may arrest him for you — you
  still get the reward). The job survives a restart; police jobs follow the **Bandits** option like all bounties.
- **Build jobs:** settlement boards also offer one **building assignment** — raise a shelter, light the
  camp, raise a beacon, or extend your own base. Progress counts as you **place** blocks (mining them back
  out never loses credit) and the job turns in at the board like any other.
- **Survey jobs:** every board also offers one **scan assignment** for explorers — settlements ask you to
  *survey the wildlife* (scan three creatures — the same herd counts), keep a *hostile watch* (scan one
  hostile creature, from a safe distance), *read the stones* (scan a monument's runes) or run a *botany
  survey* (discover two plant species you have never scanned); space-station boards ask for an *asteroid
  survey* with the ship scanner. Surveys pay a few **knowledge points** on top of the item reward. The
  mission detail now names every objective ("Scan · any creature 2/3", "Deliver · Cable 0/5").
- **Mission chains:** some jobs come in **parts** — the card and the detail say *Part 2 of 4*. Every
  settlement board offers the four-part **"Settlement needs"** chain (iron → lights → a wildlife survey →
  clear a bandit camp, or scout a neighbouring body on peaceful worlds); the next part appears on the
  **same board** once you turn the previous one in, and the quartermaster gives you a **radio nudge** a
  little later if you wandered off. Finish all four parts and the village throws a **festival** for you (see
  *A festival for you* under *People you know*). After **three turn-ins at one board** a quartermaster who knows you
  posts a two-part **big order** — a doubled delivery with the pay to match, then a large build or survey.
  Later parts can't be taken early (the server checks), and they stay where you started them.
- **VEGA's Crystal workshop:** six circuit jobs VEGA hands out herself (offered anywhere once you have researched the
  Crystal Net; each waits for the blueprint its circuit needs). When you hand one in, **VEGA** tells you right away in her
  panel which job comes next — or which blueprint it still needs — no radio needed. The short course **Crystal workshop**
  in your Journal walks you through the same six jobs (see *Short courses*).

### NPC professions: doctor, shopkeeper, arms dealer, sage, tamer, blockfarmer, streamer, reporter
- **Where you meet them.** Newly generated villages and towns may have a **clinic, shop, armory, library, stable, quarry,
  studio or newsroom** — each with its keeper. Newly generated **space stations** may have a clinic, shop, armory, archive,
  studio or newsroom (no tamer, no blockfarmer in space), and the city of **Ember Reach** has a services quarter with the
  same six. You can also get them at home: research **Profession posts** (Station tree)
  and build a **clinic post, shop counter, arms rack, sage's terminal, tamer's post, quarry post, streamer set or press desk**
  inside your base or on your own station — a resident takes the job (like the trading post).
- **What they trade:** each one sells its goods for credits and buys the goods of its own trade (see §5 → Trade →
  *Vendors / market*).
- **Doctor:** medpacks, field medkits and — expensive — a detoxifier; a bed and a stretcher only **every other day**.
  Buys medical goods.
  Hurt? **Talk** to the doctor and ask *"Can you treat me?"* — they heal you to full health, **free, once per in-game
  day** (ask again the same day and they tell you to come back tomorrow; if you are already healthy, the visit is not
  used up).
- **Shopkeeper:** food — but only while you stand **inside the shop** with them. Buys farm goods (meat, eggs, milk,
  grain, fruit, wool …).
- **Arms dealer:** cables, plates, energy cells, and finished laser pistols or plasma blasters — those cost a lot of
  credits. Buys weapons, armour and parts.
- **Sage:** data fragments and AI memory fragments at a very high price — and **every third day one blueprint** (see
  *Blueprints for sale* under §5 → Trade). Buys data and rare finds.
- **Animal tamer:** baits and the creature translator; a tame animal of the planet walks at their side. Buys baits
  and wool.
- **Blockfarmer:** quarries outside the settlement by day and sells stone, sand, dirt and basalt. Nobody buys those
  back.
- **Streamer:** a huge fan — walks by once a day asking for a **photo together**; say yes and a photo is taken, say
  "never" and they stop asking.
- **Reporter:** gives you an **interview** — write what you have been up to (at most 300 characters; in Safe chat mode
  you pick a ready answer). Everyone can read the place's latest stories by asking the reporter "What's in the news?".
  The news also tells **what players did** around here: *"Justus chased the bandits out of their camp near
  Riverford!"* — a bandit camp cleared, a giant or the Sreekmakra defeated, someone landing on the world for the first
  time, a village helped with everything and the festival it threw. The newest four stories come first.
- **Innkeeper:** every tavern's innkeeper knows the same news — ask *"What's the news?"*, even in a village without a
  newsroom. The innkeeper also **sells food and drinks**, in every world: pick *"What is there to eat and drink?"* and the
  trade screen opens (hearty stew, bread, ham, steak, children's punch, berry juice, leaf tea). The counter is open by day and
  in the evening while the innkeeper stands behind it; the innkeeper buys nothing.
- **Beekeeper** (worlds created since generation 53): about every second village, town or city on a world with air to
  breathe, plant life and good honey keeps bees — **two or three beehives in a row beside a field**, and a beekeeper who
  works there by day. The beekeeper has no building and no post: you cannot hire one at your base (your own hives are
  your gardener's job). Sells **honey, honey bread, honey milk** and a few **beehives**; buys honey, blossoms and flower
  seeds. The village's hives belong to the village — in a guarded village you cannot take their honey; put your own
  hive near flowers instead. A world whose honey is poisonous has no village hives.

### People out in the wild: huts and wanderers
*(new worlds only — created with version 2026.10.17 or later)*
- **Huts.** Out in the open land, away from the villages, you may find a small **hut** with one or two people living there.
  By day they work around it, in the evening they sit by their campfire, at night they sleep in their bed (visit at night
  and you find them asleep). A hut shows up on your map (a brown log-cabin marker, *"Hut"* in the legend) once you come
  within about 40 m — or when a villager tells you about it (*"Tilda the hunter lives in a hut out in the wild …"*).
- **What they do:**
  - **Gatherer** — picks wild berries, fruit and herbs and tends a little garden. The plants grow back.
  - **Miner** — chips ore and stone from a rock face beside the hut. The rock fills up again after about 10 minutes of play
    while nobody is close by.
  - **Woodcutter** — fells a tree with an axe (you hear it come down) and always plants a sapling, which grows back into a
    tree in about 2½ minutes.
  - **Hunter** — carries a bow and hunts common, calm wild animals: a small arrow flies, the animal breaks apart into
    sparkles like when you hunt, and its herd runs away from the hunter. Hunters **never** shoot pets, companions, the
    animal you are taming, giants, animals in a base, a village, a pen or next to you.
- **Their crate.** What they gather lands in the crate in their hut. You may **look** inside, but not take, put in or sort
  anything — *"That's Tilda's — ask them!"*.
- **Talk and trade.** Press **E**: they sell their own goods for credits and buy what fits their work (gatherer:
  berries, fruit, grain, fibre, seeds; miner: ore, like the miners of a village; woodcutter: logs and saplings; hunter:
  cooked meat and baits — and they buy meat, bones and wool), tell you what they do, and share a tip —
  a wreck or a bandit camp not on your map yet, the way to the next village, and, once they know you, a hidden cache. The
  gatherer warns you about this world's poisonous plants. Once you are **friends**, they give you a small present from their
  crate — once per in-game day, never anything poisonous.
- **Protected.** You cannot dig up a hut, its yard or the miner's rock face. The trees around it and the hunting grounds are
  free; you may still pick the plants in a garden.
- **Wanderers.** Now and then by day, out in the open land — away from villages, bases and huts — you meet a **wanderer**: a gatherer, prospector, hunter or
  woodcutter on the road. They work for a while near you, stop to talk and trade when you walk up, and then move on. Every
  world has its own few wanderers, so you meet the same people again — and they remember you.

### Pioneer outposts
*(worlds created with version 2026.10.17 or later, on a planet nobody has built on yet — and only where you can breathe)*
- **What they are.** Some worlds have one or two **pioneer outposts**: a small closed base someone built all by themselves —
  walls of stone, earth, iron or steel, a door, a bed, a table, a few crates and a glowing **base core** (only decoration: it
  founds no base). When the outpost stands by the water, a little rowboat lies beside it. An outpost shows up on your map
  (*"Mira's outpost"*, *"Outpost"* in the legend) once you come within about 40 m — or when a villager or a wanderer tells
  you about it.
- **The pioneer.** One **pioneer** lives there. They look like a player with a self-painted pixel skin, but their nameplate
  says *"Pioneer"* — and they are always friendly. By day they hunt, mine or gather near the outpost, in the evening they sit
  at their table and at night they sleep. On about one day in three they are **off exploring**: then the outpost stands empty
  until the evening. If you watch, you see them walk off — and come back.
- **Talk.** Press **E**: they tell you who they are and about their outpost, and share a tip like the hut people do. Once you
  are **friends**, they give you a small present from their crates (once per in-game day) — and may let a secret slip.
- **Look, don't take.** You may open their crates to look, but not take anything — *"That's Mira's — ask them!"*. You cannot
  dig up an outpost, its cellar or its boat.
- **The cellar.** Every outpost has a cellar with a small box, down a ladder. Sometimes the ladder is behind a little door in
  a corner of the room; sometimes it is **hidden** — pick the plant in the corner planter and dig away the soil under it (that
  soil is the one block of an outpost you may dig).

### Mini events (incidents)
Now and then something small happens: a short task that comes at random. **You may follow it or leave it** — nothing
bad happens either way, nothing can be lost, and there is never a time limit.

- **When they come.** About one every 30–45 minutes of play, never in the first minutes after you join, and never in
  Creative mode. And never while you are busy: not in a fight or with something hostile nearby, not with low health
  or oxygen, not during a cutscene, a launch, a landing or a jump, not during the basic training, not for a few
  minutes after you made progress in a story, and not inside a wreck or a derelict.
- **How you notice.** VEGA tells you — sometimes with two buttons to answer. On a planet or a station a **star marker**
  shows the place on the map and the compass, and *Show all objectives* lists the event at the bottom. It is **not** in
  the Missions tab.
- **Shared.** Everybody on the planet (in the flight, aboard the station) sees the same event and may help. Each
  player is rewarded once.
- **Not saved.** An event ends when everybody has left the place, when its time is up — or when you close the game.
  Whatever you hand over, you hand over in one go, so nothing you gave is ever lost.
- **Small rewards:** a few knowledge points, sometimes a few materials.
- **World rule** (Character tab → world rules: *Incidents*, world admin; or launch with `--incidents off|rare|normal`):
  **Normal** (the default, also for older worlds), **Rare** (about one every 60–90 minutes) or **Off**. Switching it
  off stops new events; one that is already running ends by itself.

| Where | Event | What happens |
|---|---|---|
| In flight | **Drive failure** | VEGA reports that the main drive has stopped. The ship drifts (you can still turn), and the **Start Sequence** opens: six switches light up in an order, press them in the same order — three rounds. A wrong press only shows the order again. After two failed tries VEGA offers the emergency start. While the drive is down nothing hostile arrives, and a hyperjump or a wormhole has to wait. Closing the window keeps the drive down; VEGA offers the sequence again with a button |
| In flight | **Lost cargo** | A trader ship waits and calls: three pieces of cargo drift nearby. Collect them (tractor beam, or fly through them), fly back to the trader with all three aboard and get a finder's reward worth more than the cargo. You may keep the cargo instead — then there is no reward |
| In flight | **Trader with a breakdown** | A trader ship needs **one energy cell**. Fly close with a cell aboard; it is handed over, and the trader thanks you and jumps away |
| In flight | **Stowaway** | Shortly after a launch VEGA finds a young animal of that world in your cargo hold. It hops out at your next landing — back on its home world that earns knowledge points; anywhere else it simply runs off |
| On a planet | **The Tumblis' crash landing** | VEGA marks a weak signal. There stands a small patchwork pod with two or three **Tumblis**. Talk to one (**E**): they need two or three materials this world offers. With all of it in your bag, hand it over — they give a present, and their pod lifts off |
| On a planet | **Survey probe** | VEGA marks a very old automatic signal. Walk up to the probe; VEGA offers **Repair** (2 cables, 1 energy cell). Its lamp turns blue and it reads out one of its old records |
| On a planet | **Message in a bottle** | Something glints at the water's edge. Walk up to the bottle: inside is a hand-drawn map, and a **treasure chest** appears on your planet map. Loot it as usual |
| On a planet | **Unknown signal** | VEGA asks whether to tune in. *Tune in* opens the **Signal Tuner** minigame; decoded, the signal is the beacon of a forgotten **cache**, which is marked nearby. After two failed tries VEGA decodes it herself |
| On a planet | **Lost young animal** | A young animal stands alone and calls. Walk right up to it and it follows you; from then on its herd is marked — out on the surface, up to about 300 blocks away, never in a cave or in a building. Lead it on foot: it does not climb down cliffs or pass closed doors, and it waits if you walk off. Back with the herd it stays there. It cannot be hurt. The event ends after 20 minutes |
| On a planet | **A hungry visitor** (rare) | VEGA marks a small life sign that seems to wave. There stands **ML11**, a small green visitor in a spacesuit, from Banana Planet. Talk to it (**E**): it is hungry after its long trip and asks for fruit or berries this world grows — bananas where they grow. With all of it in your bag, answer *Here you are!* — it thanks you, gives you banana saplings and a small present, says goodbye and is gone in a sparkle. It does not come to a world whose plants give nothing to eat |
| On a planet | **Hide-and-seek with Zorby** (rare) | VEGA marks a small life sign that keeps slipping out of her sensors: **Zorby** from Zorbon, tiny and bright green. Talk to it (**E**) and answer *Let's play!* — it hides three times and shows what it can do. First it **dashes** away, then it **flies** off: both times the marker shows where it stopped, and walking up to it finds it. The third time it turns **invisible** near the marker: watch for green sparkles, listen for a giggle and walk right up to them. After the third find it gives a present and flies off into the sky |
| Near a village | **Kite in a tree** | A child's kite is stuck in a tree top. Get close to the kite (climb, build up or fly) to take it down, then bring it to the child — it cheers and shares its berries, and the village remembers |
| Near a village | **Night of shooting stars** | At night the villagers gather on the plaza and many more shooting stars cross the sky. Stay with them for half a minute and they give you a little present. There is nothing to do but watch |
| Anywhere | **VEGA has the hiccups** | VEGA hiccups in the middle of a sentence. Pick one of the two cures — both work |
| At your base | **Glitch in the base core** | VEGA reports a small glitch in the core's control circuit. *Fix it* opens the **Circuit Weaver** minigame. Nothing in your base goes off; after two failed tries VEGA fixes it herself |
| Aboard a station | **Lost luggage** | A traveller by the trade post has lost a suitcase somewhere on the station. Walk up to it to pick it up, then talk to the traveller (**E**) to give it back |

- **The Tumblis** are a friendly travelling people: small, with a big head, big eyes, mint-green skin and patchwork
  clothes. They fly from world to world, collect oddments and stories and mend their ship with whatever a world offers.
  They cannot land — they tumble — and they are cheerful about it. VEGA has no record of them.
- **ML11 and Zorby** are two visitors a school English class designed for the game. They come **rarely** — on a
  planet, about one mini event in fifteen is one of them. **Both speak English only, in every language of the game**:
  what they say stays English, and VEGA adds a note in your language saying what they mean. Your answers, the marker
  and the objective are in your language as always.
- **Admins** can try an event on purpose: `/incident` lists the open ones and every key, `/incident start <key>`
  starts one where you stand (the place must fit — a flight, a planet, a village, your base, a station), and
  `/incident stop` ends the one at your place.

### People you know & NPC radio calls
- **NPCs remember you.** Trading at a stall or taking a board job raises your standing with that vendor or
  quartermaster: **Stranger → Acquaintance → Friend**. The stage shows on their **nameplate** when you walk
  up, and everyone you know is listed under **Tab → Character → People you know** (name, role, stage, where
  they live).
- **Talk to people.** **Look at** someone within about five metres and press **E** — that works even right beside a
  door, a crate or a ship station. Without looking at anyone, **E** talks to the nearest person when nothing else is
  close by (a door, a beam pad or a station keeps its own E then, and the prompt says *Look at … to talk*). Someone just
  out of reach gets you a short *Too far away to talk* instead of silence. At a
  **vendor**, the prompt reads *Trade or talk?* and E asks just that — **E** once more opens the **trade screen**, **Talk** the conversation.
  A **quartermaster** answers *Show me the jobs!* by opening the **Missions** tab on their board's jobs.
  The trade screen belongs to **the vendor you picked**: it shows their name, what they deal in (*Medicine and first
  aid*, *Monorail parts*, …), what they sell and what they buy from you — for credits (see *Vendors / market* under
  §5 → Trade). While a
  customer stands near, a trader stays at the counter; if they still walk too far away the screen says *Step closer
  to … to trade* until you do. Traders who **visit** bring goods of their own: a trader ship docked at a station or
  landed on a pad sells something different each visit, and the **travelling merchant** at your base has a bit of
  everything — a few offers from different trades, new every day.
  Settlers chat with anyone. Vendors and quartermasters talk to newcomers too — *What do you sell?*, *Any news?* —
  and open up with favours and smalltalk once they know you. **Talk always gets an answer**: someone with nothing to
  discuss at least says hello, even right after you traded with them. Some conversations offer **choices**
  ([1]/[2]/[3] or click) — your pick is remembered and can deepen a friendship, hand you something, reveal a
  piece of the story, or make someone **call you on the radio later**. Talking itself counts toward your
  standing. A few **recurring faces** exist out there — the same person at more than one place, and they
  remember you everywhere. While you talk, the person **stands still and looks at you** (for up to a minute — then
  their day may call them away). **Esc** or *Leave* ends the conversation, and so does walking a few steps away:
  the panel closes by itself and they go back to what they were doing.
- **Friends with names.** Every villager is their own person: talking to someone counts for **them** (every
  ten minutes), the first meeting already helps a little, and a friendly hello in passing too (up to
  *Acquaintance*). Become a **Friend** of a villager and now and then — at most every half hour of play — they
  hand you a **small present** (berries, a fruit, a lantern …); with a full bag they keep it for next time. The
  stall and the board keep one standing for the place. From older saves, the person "People you know" named
  keeps the friendship, everyone else in that village starts as an *Acquaintance*, and the village itself is
  listed as "*Place* · Villagers".
- **People greet you.** Walk past someone who is standing or sitting nearby (within a few steps, in sight) and they
  **wave** and say hello — "Hello!" while you are strangers, **your name** once they know you, a big "great to see you"
  from a friend. Everyone greets you at most **once per in-game day**, and only one person every few seconds (in a busy
  tavern or on a station deck even fewer), so it never turns into a chorus. Sleepers, people walking somewhere, the
  guard on patrol and the G.D.S. guardians don't greet. A friendly vendor or quartermaster also greets you by name
  when you open their stall or board.
- **Welcome back.** Someone who knows you — or one of your own residents — and hasn't seen you for **18 hours or
  more** says so: *"You're back! It's been a while."*
- **At home.** Your own residents greet you with *"Welcome home!"* and talk about home and their job (the gardener's
  plants, the craftsman's workbench, the guard's watch) instead of treating you like a visitor; a gardener who is your
  friend may even save you the first berries.
- **Villagers talk to each other.** Stand near two people who are standing or sitting together (by day or in the
  evening — never at night) and now and then they have a little chat, turned towards each other: the rain on the
  gardens, the stars, a trader ship that just landed, bandits in the hills — and **what you did**: *"Did you hear?
  Justus chased off the bandits!"* (you hear it most often when it is about you). Everyone reads it in their own
  language. Only one conversation at a time per village or station, with quiet breaks in between — longer where many
  people stand together. Talk to one of them and they turn to you instead. Clearing a bandit camp near a village also
  makes the villagers there who already know you a little friendlier.
- **A festival for you.** Finish a village's four-part **"Settlement needs"** chain and the quartermaster (and VEGA)
  tell you: *"When evening comes, we'll throw a party for you!"* There is **no hurry** — the festival waits for you, as
  long as it takes. It starts when you are **in the village in the late afternoon or evening**: up to two dozen
  villagers gather in a **ring around the village square**, cheer for you one after another (arms up!), a little
  **bell tune** plays, and the quartermaster hands you a **present** — 6 lanterns, 2 flower pots and a gold ingot
  (with a full bag: talk to the quartermaster again once you have room). Everyone at the party likes you a bit more,
  and the village talks about it for a while. The party lasts about three minutes; then everyone goes back to what
  they were doing. Each village celebrates **once** — whoever finishes its chain later still gets the thanks and the
  present.
- **Wishes.** Villagers have **personal wishes** — for you alone (your brother or sister gets their own). A villager
  with a wish shows a gold **"!"** over their head (readable from about 30 m). Press **E** and they tell you: *bring
  me* something (5 berries, wood, stones, torches, glass, cushions for a soft armchair, a table lamp to read by, new
  rugs …), *show me* something (a crystal, iron ore — **you keep
  it**), or *check on the animals* (scan one with your scanner). Under their words it always says exactly what you
  need: *"You need: 5× Berries"*. **"Sure, I'll help!"** puts the wish into **Tab → Missions** ("A wish from Tomas");
  **"Maybe later."** is fine too — they just chat normally until your next visit. There is **no time limit**. The
  mission says where the villager lives (*"Tomas lives in Testville"*, with **Village: Testville · 120 m** and a
  **Navigate** button while you are on that planet), and their village is marked on the **planet map (M)** with a gold
  heart (*"Wish · Testville"*, also in the marker list) and on the **compass** — until you hand the wish over. Once
  you have everything, the "!" turns into a gold **"?"** and you hear *"You have everything Tomas wished for — bring it
  to Testville!"* — walk up and press **E**: they take it (or just look at it), say thank you and give you a little
  **present**, and they like you a lot more. If you already carry everything when you say yes, they tell you right
  away (*"Oh, you already have everything with you! Just talk to me again."*) and the "?" shows at once — press **E**
  once more to hand it over. With only part of it they tell you how far you are (*"You have 3 of 5
  Berries so far — no hurry!"*). With a full bag, make some room first. A small hamlet has **one** wish at a time,
  bigger villages **two**; after you fulfil one, the next wish comes from someone else. Wishes are asked **in
  person** — the Missions tab never offers one, and its hand-in button only works next to the villager. When that
  villager **visits your base**, their "!" or "?" floats over them there, and you can hand the wish over at home.
  Nobody asks for a new wish while celebrating at a festival. A wish is a kindness, not story progress.
- **Favours for friends.** A vendor who **knows** you will, in conversation, ask for a favour — the
  three-part *"A favour for a regular"* chain (crystals → a plant survey → titanium for a trusted friend).
  Saying yes puts the job straight into **Tab → Missions**; hand it in to the **same vendor, in person**.
  "Not today" is fine — they ask again on your next visit, and the ordinary smalltalk stays available.
- **The world calls you.** People you know reach out over the radio — "☎ Name (Place)" in chat: a
  quartermaster with bandits dug in **near their settlement** points you at the bounty (clearing a camp you
  were called about earns extra gratitude), a refilled mission board gets a mention, a trader landing near
  your base hails you, raider ships sighted in your star system draw a warning, a settlement running short
  on food asks for a delivery, and a friend may pass along a **story rumour**. The most recent calls are
  also listed at the top of **Tab → Missions**, so nothing drowns in chat. Calls need a **radio you wear** in a
  module slot of your suit (comm = same world, system = same system, galaxy = anywhere), come at most every few minutes, and never
  repeat themselves. The **Settings → Game → NPC radio calls** option switches them to *missions only*
  or *off*.
- **News from home without a radio.** News from **your own base** never gets lost: when your radio doesn't reach (or
  you wear none), **VEGA** passes it on — a new resident moved in (only the first time), a trader ship landed near your
  base (while you are in the same star system), or your guard spotted bandit scouts. The *NPC radio calls* setting
  applies here too (*off* silences it; *missions only* still lets the guard's warning through).
- **Your base attracts life.** Trader ships prefer worlds with a founded base. Once your base holds **a bed or
  three machines** (workbench, forge, …) **anywhere inside it**, a **settler moves in** — they know you from day one
  and count toward your people, and they stay for good (unless you switch your residents off, see below). **Without beds only that one settler lives there** — **every
  bed** you place inside your base brings **one more resident**, up to **32** people — as many as a city (the first
  settler's news says so too). "Inside" is the same for beds and machines, on every floor: the core zone, a
  sealed room, inside your walls, or any **closed room** (walls, a roof and a door) at the base — a bed out in the
  open field brings nobody. That holds as far out as your walls reach (up to 192 blocks from the core in a big
  fortress), and your residents walk that far too. On a huge base a bed out in the open yard may take a few seconds
  before it counts — the base checks a big wall ring bit by bit. A **village's own** beds, shops and machines never count for your base, even when your
  walls take the village in — the villagers keep their homes; what you build there yourself counts as usual.
  A bed that is a player's own (see *Your own bed at home*) brings nobody.
  **Placing a bed tells you what it did**: *"This bed counts — residents 2/32"*, that it is
  outside your base, or that your base is full; aiming at your own core shows *Residents: 2/32* too. Residents
  **take stairs, not ladders** — build a staircase to the upper floors (one-block steps; the hole in the ceiling only
  has to be open above the upper steps). **Everyone keeps their own bed and job**: a new
  bed never makes the others swap, and the newest resident waits for a free bed until the next one stands (whoever
  has waited longest gets it). Take a bed away and **exactly the one who slept in it** moves on — you get a message
  (*"Mila moved out — there was no bed left for them"*); build a bed again and the same person comes back; moving a
  bed keeps its sleeper. A hole in a bedroom wall takes the air, not the sleeper. Who sleeps where survives a reload,
  and your residents stay the same people (name, face, what they remember about you) even when you take away the core
  of another base. Mine your core and put it back on the same spot, and the same people come back. No visitor ever
  damages a block.
- **Who lives here?** Press **E** at your own base core: under the rename field a list shows **everyone who lives at
  the base** — name and job, what they are doing right now (working, resting, asleep …), **where they are** from the
  core (*"12 m to the northeast"*, or *"not here right now"*) and whether they **have a bed**. While there is room it
  also reminds you that every bed brings one more resident, except a player's own bed. A long list scrolls (mouse wheel or the scrollbar).
- **No residents, please.** The button **Switch residents off** under that list sends everybody who lives at the base away at
  once, and nobody moves in any more, whatever beds you place. **Switch residents on** brings the same people back to their
  beds and jobs, and they remember you. The switch is free, each of your bases has its own, and only you can press it.
  While it is off nobody helps to fill the base's store, and no resident staffs your trading post, your workshops or your
  mission board. Visitors are something else: the world rules *Visitors at the base* and *Friendly visitors* decide about them.
- **E to talk.** Look at someone (or stand next to them with nothing else around) and the prompt shows
  *"Talk to … (E)"*. **Everyone talks about their job** — the trader, the quartermaster, the guard, the gardener, the
  craftsman, the woodcutter of a *Lumberjack* base and every profession; a resident without a post talks about the
  base's **focus** (the *Miner* shaft, the *Market* merchants, the *Radio centre*'s calls).

### Daily routines & jobs
- **People keep the hours of the sun above them.** By day they are at work, in the evening they sit down on a
  **chair, bench, armchair, sofa end or stool** near home (every chair belongs to one person — when the tavern runs out of chairs, the others
  use a chair at home or spend the evening standing), and at night they walk to **their bed** and sleep in it (*"asleep"* on the
  nameplate, a soft *z z z* above them — only up close, and never through a wall). Everyone keeps their bed while it
  stands; someone without one takes the next free bed within seconds of it being built — preferably in the room
  where they work, else the nearest. Without a bed they rest where they live. Talk to a sleeper and you get
  a mumbled *"come back in the morning"*. This goes for your residents, for **villagers** (every house has a
  bed) and for **station crew** — a station keeps its own clock, and its deck lights **dim at station night**
  (the HUD clock shows it). On a modular station every crew member has a **cabin of its own** and the evening is
  spent in the **canteen or bar**.
- **They find their way.** People walk around walls, up single steps and stairs (your residents up to about
  sixteen blocks above or below where they are — two or three storeys — but never up a ladder) and **through doors**:
  sliding doors open for them like for you, and they swing a wooden or hinged door open and it **closes behind them**
  (a door you opened yourself is left as you left it). Only when there truly is no way — you walled someone in — and
  **nobody can see it** do they turn up at the other side: someone close by who could see them or the spot they are
  going to makes them wait (glass hides nothing); a floor, a ceiling or a wall between you does not.
- **Jobs come from what your base holds** — one job per resident, in this order:
  - **Trading post** (the *Trade Post* block): a resident becomes your **trader** — buy and sell for credits right at
    home (its purse holds 200 Cr).
  - **Mission board**: a resident becomes your **quartermaster** — board jobs at home (aim at the board and press
    **E**, or ask the quartermaster *Show me the jobs!*; take them and hand them in at the board). The board also
    offers the jobs every board has (the *Cable Supply Run*, *Guard the homestead*).
  - **Walls around the base** (or a sentry post): the **guard** walks the inside of the wall on the **night
    shift** and sleeps by day. Bandit scouts watching your base or a robber closing in get a warning to you
    over the radio (through VEGA if you wear no radio that reaches) and are **sent on their way** — the guard never fights; a robber who already attacks is the
    sentry's business.
  - **Crops, hydroponic trays or saplings**: the **gardener** (with a hoe) walks from bed to bed, **harvests**
    ripe crops into a **crate** at the base (they regrow as if you had picked them) and helps saplings grow
    faster. The gardener also farms **your own garden around the base**: crops and **pumpkins** you planted and
    the **fruit of trees you grew** from a sapling (the fruit grows back on its leaf), up to **32 blocks** from the
    base core — inside or outside the walls. Only what *you* planted counts: wild plants, wild trees and other
    players' fields are left alone, and so is anything in a village or in someone else's base. One harvest about
    every one and a half minutes per base, by day, while you are nearby.
  - **Where the gardener's harvest goes**: into a crate at the base that takes it; with no crate (or none that takes
    it) it goes into the **base core's store** — collect it at the core like the core's own yield (the message about
    the harvest only counts what went into a crate). When the core is full too, the plants stay standing for you.
  - **Workbench or forge**: the **craftsman** (with a hammer) puts two **plant fibres** into a base crate every
    five minutes — or, with a forge and **iron ore** in the crate, smelts **three ore into two ingots** (the same
    as the workbench would).
  - A crate that only takes certain items (a filter) or a full wooden box is respected: what does not fit
    stays in the field (the gardener's harvest goes to the core instead, see above).
- A post, a crop or a workbench only counts **inside the base** (the same rule as for beds) — except your own garden
  around the base, which the gardener works anyway (see above). A trading post
  or a mission board placed where nobody can staff it tells you why — and so does an idle board when you open the
  Missions tab at it.

### Trade
- **Player ↔ player:** press **T** near a player (pad/touch: **Actions → trade**) to send a request; the
  other player accepts or declines. The trade window lists **your inventory** on the left — `−` / `+` on an
  item stages it — and shows **You give / You get from {partner}** on the right, each with a `READY` /
  `waiting…` badge. Both **Confirm**; the swap executes atomically once both sides are ready (changing an
  offer resets both confirmations, and your Confirm button turns green while you wait). **Esc** / pad **B**
  or **Cancel** aborts. If you know more than your partner you can also *teach knowledge* here (`−` / `+` /
  Max in the "You give" box). **Credits** can go into a trade too: the credits row under it sets how many you give
  (`−10` / `−1` / `+1` / `+10` / **All** — never more than you have), and what your partner offers stands in bold
  green above their items (*"Ana gives you 120 Cr"*), so you see it before you confirm. The credits change hands
  together with the items — or nothing moves at all. If one of you has no room for what they would receive, the
  swap is refused with *not enough room* — nothing moves, the window stays open and you both confirm again after
  making space. Only what
  is in your backpack (and, aboard, your cargo hold) can be traded — the gear you wear never is. You can have one
  trade and one open trade request at a time; a second request to someone who already has one is refused as busy.
  **Samples** can be traded too: under your inventory the window lists **Your samples** — every kind in your sample
  case with its `−` / `+` — and they go straight from your **sample case** into your partner's (a kind stacks to
  20, a case holds 24 kinds). If a case has no room for them, nothing is traded at all and you are both told whose
  case is full. What you found out about a species in the bio lab is not traded — your partner analyses the sample
  for themselves. A deposit whose mineral sample you traded away stays known to you: its next block is not a
  "first block" with a guaranteed sample again.
- **Vendors / market — trading for credits.** The game has one currency: **credits** (short **Cr**). Every vendor, the
  trade machines and your ship's trade console **sell** goods for credits and **buy** goods from you for credits.
  Credits are only ever earned and spent inside the game — there is nothing to buy with real money. (Until
  v2026.12.3 vendors swapped goods for goods; every one of those swaps is gone.)
  - **Your wallet.** Your credits are a number that belongs to you, not an item: they take no slot, cannot be dropped,
    are **never lost when you die**, and bandits never ask for them. A **new character starts with 100 Cr**; a
    character from before credits existed got 100 Cr once. You see your credits at the top of the Tab menu (and in the
    Inventory's overview), on the HUD if you switch on *Settings → Display & HUD → Show credits*, and every change
    shows for a moment above the hotbar (*"+35 Cr"*).
  - **Opening the trade screen.** Press **E** next to a **vendor** — in a settlement, aboard a station, in a hut or a
    wanderer out in the wild, a visiting trader, the travelling merchant at your base, the trader of your base's
    trading post — and pick **Trade** (or press **E** again). A **trade machine** (vending machine, order kiosk,
    poster machine, return machine) opens it with **E** too, and **aboard your ship** so does the **trade console**:
    stand at the console and press **E**. A vendor's goods only trade while that vendor stands right beside you (the
    grocer only inside his shop). The top of the screen shows **your credits** and the **vendor's purse**.
  - **Buying** (the *Buy* side). Every row is a **pack** of one good (*"6 per pack · 18 left"*) with its price. A mark
    says when a good is **cheap today** or **dear today**. Choose how many packs with **−** / **+** or **Max** — the
    sum shows before you buy, in red when your credits do not cover it. Some goods are in stock only on some days, and
    a good can be **sold out**.
  - **Selling** (the *Sell* side). Its first line says **what this vendor buys** (*"Buys: ores, metals"*), so you know
    what to bring even while you carry none of it. Below, it lists the goods you carry that this vendor buys, how many
    you have and the price for the **next piece**. Pick **1**, **10** or **All** — the sum shows before you sell. A mark says when the vendor
    **pays well today**, **pays little today** or when the good is **sought** (below). When the vendor's purse covers
    only part of your goods, the row says how many it can take.
  - **Who buys what.** Every vendor has a **trade** and pays best for the goods of that trade — **70 %** of what they
    are worth: **miners** buy ores and metals; **researchers** and the **sage** data and rare finds; **settlers** and
    the **grocer** farm goods; the **arms dealer** weapons, armour and parts; the **doctor** and the **pharmacist**
    medical goods; the **tamer** baits and wool; the **rail dealer** rail parts and plates; the **beekeeper** honey,
    blossoms and flower seeds; **hunters**,
    **gatherers** and **woodcutters** their own goods. The **general trader** and the **travelling merchant** buy
    almost everything, but only at **50 %**. **Nobody buys** stone, sand, dirt or basalt, and water and ice are worth
    nothing — digging alone does not make you rich.
  - **What things are worth.** Everything you find has a set value — **iron ore is worth 10 Cr**, and that is the
    yardstick for the rest. Something you **craft** is worth more than what went into it, and the deeper its blueprint
    sits in the tech tree, the bigger the step. So building things to sell pays off — the higher the tech, the more.
  - **Prices move.**
    - Every place has its own price for each good, and it **drifts slowly** over the in-game days (up to 15 % up or
      down) — what is cheap at one stall may be dear at the next.
    - Sell a lot of the same good and the vendor pays a little **less for every further piece**; buy a lot and it gets
      **dearer** as the vendor's stock runs low. Over the following in-game days stock and prices drift **back to
      normal** (each day a quarter of the way).
    - Every place **seeks two goods a day** and pays their **full value**: one from everything it buys, and one
      **everyday good** from the cheaper half of its list — at a miner often salt, sulfur or silicate, at the general
      trader berries or wood. Vendors never seek what they sell themselves, so a miner never seeks iron ore. The screen
      marks both (*Sought today — pays full price*), and shows them even when you carry none (*Looking for: …*). Carrying goods from where they are
      cheap to where they are sought is a small trade route — and that is fine.
  - **The purse.** A vendor's credits are limited. Its **purse** is the most it can pay you: a hut or a wanderer out in
    the wild **150 Cr**, a hamlet **250**, a village **400**, a town **600**, a city **1000**, a station **1200**, a
    trade station **2500**, a visiting trader ship **500**, the travelling merchant at your base **150**, your base's
    trading post **200**, the return machine **100** and your ship's console **150**. An empty purse buys nothing
    (*Purse empty*) — the vendor still sells. It **fills up again** over the next in-game days, and half of what
    players spend there goes into it.
  - **One market for everyone.** A place's stock and purse are **shared by all players** of the world: if a friend
    just sold the miner a big pile of iron ore, you get less for yours there today. Only your ship's console is yours
    alone.
  - **Blueprints for sale.** Now and then a vendor has **one blueprint** for credits — the **sage** every third day, a
    **visiting trader ship** on some visits. Buying it takes the place of the research **materials** only: you still
    need enough **knowledge** and the **blueprints before it** (until then the row says *Not yet*), but not your
    cockpit — the blueprint is yours right there. Knowledge itself can never be bought.
  - **Your ship's trade console** sells a little iron, titanium, lead, nickel and neodymium ore — a bit dearer than a
    vendor — and buys ores for half their value, so you can always turn ore into credits and get your first titanium. The **ore
    exchange** of a mining station and the **data exchange** of a research station keep a large stock of their goods,
    so their prices hardly move.
  - In **Creative** buying costs nothing, and selling is switched off: every price reads **0 Cr**, you can buy with
    an empty wallet (as many packs as are in stock), the screen shows no purse, and the *Sell* side says that there
    is nothing to sell in Creative.
- **Flower discount:** wearing the **flower wreath** (10 %) and/or the **flower bracelets** (15 %; both together 25 %)
  lowers what you **pay** at every vendor, trade machine and the ship's console. What a vendor pays you for your goods
  stays the same. **Your allies** (alliance or crew) get the discount too while they stand within **32 m**
  of you on the same world; only the best discount counts, they never add up. The trade screen shows it: a green
  badge (*Flower discount: 25 % off*, or *… from* and the ally's name when their flowers give it) and the old price
  struck out beside the new one.

### The Journal: your stories and the objective display
The Tab menu's **Journal** (it grew out of the old Story tab) keeps every story you follow — in the game they are
called **stories**:
- **On the left:** one entry per story — the **basic training** (*Training*), **VEGA's story** and any other story of
  the world — then **VEGA's notes** and your own **Notes**. A **★** marks a story you finished by playing it (a skipped
  training gets no badge), a **•** that something waits there (a short course on offer, a story you can start).
- **The training's page** shows its status, **What to do now** — the task of the running part ("Step 4 of 8: Dock at
  a station", with its counter), below it the full instruction and VEGA's hint, **Skip step**, **Show hint again** (VEGA says
  the hint once more) and **More in the Codex** where there is more to read, and for the part
  **Skip part** and **Start part over** — then every part with its state (*done*, *skipped*, *now*, *coming up*; short
  courses *offered* with **Start** / **Later**, *available*, or *locked* with what they still need) and **Replay** for a
  part you finished. A course with nothing left to practise reads **✔ done — nothing left to practise** and has no
  button — for example the *Crystal workshop* once every workshop job is handed in, also when you did them on the radio
  before the course came. (Pressing **Start** or **Replay** there in an older version of the game makes VEGA say "You've
  already done everything in …" instead of nothing.) At the top: **Track**, **Skip all — I know the game**, **Restart
  from the beginning** (**Start basic training** when you skipped all of it) and **Switch off** (**Switch on** brings it
  back). Below: the training's scenes to watch again.
- **A story your game does not know yet:** when a world plays a story that only a newer version of the game has, VEGA
  says so once ("This world plays a story your game doesn't know yet — update the game to follow it"), and that story's
  lines, goals and tasks read *(This entry needs a newer version of the game.)* until you update.
- **VEGA's page** shows the star-network meter (also as a bar), **Track**, **Missions in this chapter** — VEGA's story
  mission with its steps (**✔** done, **●** now, **○** next) and **Skip mission** — then **Leads in this chapter** — the
  chapter's tasks: **✔** done, **●** the one on your chip now, **○** still open (see "Story: finding the thread") — the chapter
  list with the story moments you heard, fragments, memories and field records, **Start the story now** before your story
  has started, **The story so far**, the crew's chapter on hosted worlds, and the story's scenes to watch again
  (*Prologue — Awakening* among them).
- **VEGA's notes** keep everything VEGA told you that is not a story moment: her lessons and tips, the reveal of the
  Guardian's system, her insights, the relay notes — also after rejoining.
- **Coming back after a while:** if the world's story moved on by several moments while you were away, VEGA says it once
  ("I have news for you: 3 new entries in your Journal") instead of reading every one out — they are waiting in the
  Journal, and its tab shows the badge.
- **The objective display** (the chip at the top right, under the radar) names the story in front of the goal: "Training: Dock at a
  station", "VEGA: A signal on Kepler-3 b". It shows one goal — the order is: the finale while you are in the Guardian's
  system, then the story you **track** (pin one in the Journal), the basic training, VEGA's story, a short course or a
  mission, other stories.
- **You always have a goal.** When no story has a task for you, the display shows what you can do next: hand in a finished
  mission, go on with a mission you took, take a new one, research a useful blueprint, make better gear you have everything
  for, visit a village's mission board (marked on the map and the compass), or fly to a world where you never landed. It only
  shows what you can really do in this world. When the things for a mission lie in your ship's hold, it tells you to take them
  along: a mission board takes only what you carry. In a Sandbox, and after the end of the story, nothing is a duty: build a home,
  visit new worlds, or do what you like. If you have fallen in Hard Survival, it says how you get back.
- **It names what comes first (#4895, #4908).** When a task asks you to make or build something you cannot make yet, the line tells you the
  next step and what it is for: "Research the blueprint: Titanium Drill", then "For “Titanium Plate”: get Stone 0/6", then make the
  forge, place it on a world and stand next to it, and make the plate there. A step you do not need is left out: with a refinery module
  in your ship you need no forge, and when you buy or find the plate, the task is done. It does this for VEGA's story, the side
  stories and VEGA's projects, with and without the guided path.
- **A short course that waits** for another one says so: the display names the course (or the blueprint) that comes first, and
  the Journal writes it behind the course (*now — needs: Workshop and titanium*).
- **Hiding it:** VEGA's story goal and these goals hide when you switch the **VEGA hints** off; the training, the finale, a
  story mission and the way back after you have fallen always show. The goal still stands at the top of the menu, also with the
  hints off.
- **Stuck?** VEGA says the hint for a task again when you make no progress for about ten minutes.
- **Show all objectives** (Character tab, also in the pause menu's Settings under Display & HUD): up to three goals — one per story —
  instead of one; the extra lines hide while you type in the chat.

### The guided path: one thing after the other

Blocks Beyond the Stars has about 150 blueprints and more than 500 things to make. If that is a lot at once, let VEGA lead you.
**The guided path** shows you one task at a time and exactly the parts you need for it. **Nothing is locked:** everything else
stays one page away, and you may research, build and visit whatever you like at any time.

- **Switching it on or off:** at the very first start, right after the question about the training, VEGA asks "Shall I always show you
  the next thing to build?". Without an answer it is on in an **Adventure** world and off in the other modes; "I know the game"
  leaves it off. You can change it at any time: **menu → Logbook → Journal → The VEGA Protocol**, the button **My path: guided / My path: free** (also on the
  page of the basic training). Each player decides for themselves, also in multiplayer, and nobody loses anything. In a world you
  played before, VEGA mentions the button once.
- **My path** is the first page of *Crafting*, *Blueprints* and *Ship*:
  - **Now** — your task, the thing it asks for, and below it every part that is still missing, in the order in which you make
    them, with *have / need*. The raw materials stand in one line under it.
  - **Helpful** — good gear for this part of the story. A suggestion, not a duty.
  - **Build** — everything you can make with what you already know: walls, lamps, doors, furniture. Sorted by category. In *Blueprints*
    this page is called **Researched** and holds what you know already.
  - **Later** — everything else. Each card says when it comes to you by itself ("Comes in chapter 5"), and how you can have it
    sooner ("Or research it: from 45 knowledge").
  - **All** — the whole menu, as without the path.
- **VEGA gives you blueprints.** What the story needs next she hands over herself: the **titanium drill**, the **radar array** and the
  **jump generator**. You need no knowledge points for them. Your knowledge is there for everything you *want* to have.
- **Story tasks wait for you.** The mission around such a blueprint does not end when the chapter moves on. When you have done it, you get
  a **reward** that helps with the next one.
- **VEGA's projects** come one after the other between the story's tasks, each with its blueprints as a gift: a **bio lab**, a **ship of your
  own**, the **crystal workshop**, a **station**, the **matter forge** and **bionics**. No time for one? VEGA offers to leave it for
  now. In the Journal under **VEGA's projects** you can start it again — there everybody finds them, also without the guided path. The
  crystal workshop stands in the Journal with VEGA's short courses.
- **On the screen** a small card **"You need this for"** lists what is still missing for your current task: the parts in the order in
  which you make them, and one line with what is left to collect. A station you have not made yet, such as the forge, stands in that list
  too. When everything is there, it says what to do. A recipe you pin yourself
  takes its place. The Journal button **Parts on the screen: on / off** switches the card, and it goes away with VEGA's hints.

### Story: how VEGA's story starts
- **The prologue** is the first thing you see in a new world with VEGA's story: you wake in the pilot's seat of a small
  ship, the camera moves around it on its own, the console blinks awake — and VEGA speaks her first words in a box on the
  screen. Her last page is the call to adventure: her memory lies scattered out there, and you can help her find it.
  Turn the pages with **N**, pad **Back**, the **Continue** button or a tap; skip it with **Esc**, pad **(B)** or the
  **Skip** button. It plays once — restarting the tutorial never brings it back — and the Journal can show it again
  any time (**Watch again → Prologue — Awakening**).
- **Then the basic training**, undisturbed. VEGA's story waits for you meanwhile: whatever the world's story reveals
  while you train (also when others in a multiplayer world move it on) is kept for you.
- **The story starts** when you finish or skip the basic training — at once if the tutorial is switched off for the world
  or for you, if you have played this world's story before, or if you fly to the Guardian's system. Don't want to wait?
  Open the Journal and press **Start the story now**. If you leave the training alone for a while, VEGA mentions this button
  once.
- **Until somebody on the world has started the story**, destroyed machines, finished jobs and newly mapped systems do not move
  it on. Net fragments and things that can only happen once always count.
- **When it starts** you hear what was kept for you in one go: the knowledge of every story moment you missed, a short
  card **"The story so far"** with the chapters behind you (titles only — the full texts are in the Journal), then the
  chapter you are in. If the Guardian's system is already on the map, VEGA tells you where it is and that you need a
  **jump generator**; if the world's story is already finished, the ending plays for you then.
- **Chapters.** VEGA's story has nine chapters: *Awakening* (the prologue), *A Familiar Signature*, *The Service*,
  *The Guardian*, *The Verdict*, *What You Are*, *It Still Sleeps*, *The Guardian Core* and *Resolution*. The chapter
  follows the world's story — everyone on a world is in the same chapter. The Journal lists them: the chapters you have
  reached with the story moments you heard in each, the ones still ahead as **???**. From chapter 2 on, **The story so
  far** shows the recap card again.
- **Chapter scenes.** Every chapter opens on screen: **"Chapter n"** over the chapter's name with a short sound, then
  VEGA's words in her box. Several chapters are bigger scenes where the camera moves for a few seconds — *The Guardian*
  shows the sleeping Guardian core (a column of red light in an iron shell), *The Verdict* a calm view of a living world
  from space, *What You Are* is told at **your own heal tank** in your ship (away from your ship it plays as a card),
  *It Still Sleeps* drifts across VEGA's memory of the star chart to its edge, and *The Guardian Core* shows the new star
  on the star map and the way to it. Chapter 2 shows VEGA's memory of the star chart. On the **Low** and **Potato**
  quality presets the core, the view from space and the memory chart are left out — those chapters then play as cards.
  Every other story moment is a **card** — "VEGA remembers" with the moment's title, then her words — and you can keep
  moving while it shows. In multiplayer, *Many minds* shows the star map with the **other players' names** on the stars
  they are at (alone it is a card like the others). Skip any of them with **Esc**, pad **(B)** or the **Skip** button; the
  Journal keeps every text, and if you skip *The Guardian Core* before VEGA mentions the **jump generator**, she says it
  in her panel afterwards. Back after a while away? VEGA says how many moments the Journal now holds, and if the story
  has moved on a chapter, **The story so far** and the new chapter's scene play.
- **Hosted and arcade worlds:** on a world many players have passed through, a newcomer starts with their own
  chapter 1; the Journal says which chapter **the crew of this world** has reached, and **The story so far** fills you
  in whenever you like.
- On a world **without a story**, VEGA still teaches and helps — her old memory fragments (data cards you redeem aboard)
  then read as plain archive entries, with the same knowledge and the same Mk3 parts at the end.

### Story: finding the thread
- **Leads.** Once your story has started, the **objective chip** shows the current chapter's **lead** — what VEGA
  thinks is worth doing next (it has no number beside it: how far the story has come is what the Journal's **story
  meter** shows): "VEGA: Find the net fragment on Kepler-3 b",
  "VEGA: Visit the Sealed Observatory on …", "VEGA: Find this world's monument and scan its runes", "VEGA: Help a
  settlement: do a job from its board", "VEGA: Go to the heal tank aboard your ship", "VEGA: Research the blueprint:
  Radar Array", … Each chapter has one or two; the chip shows the first one you can follow from where you are, and
  when it has a place, a marker only you see points at it (a **violet goal flag** on this world's map and your compass,
  labelled with the lead and there until you follow it, or your flight target for a body in this star system; a fragment
  keeps its signal on the map). The compass shows only the target of the goal you read; the flags of missions that run beside it
  are on the planet map. Follow it and the chip moves on to the next — the Journal
  lists the chapter's leads with **✔** for done. When nothing here fits, the chip suggests a net fragment or a
  job from a settlement with a mission board — also when you have already done one in this chapter ("Another job in Testville? Every
  one moves the story on") — else **"Explore …"**. If you have already taken a job, the chip and its flag show that one first. Once the 40 machines that count are stopped, it no longer asks you to fight machines. A place in another star system also counts as
  within reach when a jump lane leads there. Leads never hold the story back: the story moments still come with the world's
  progress, whatever you do. Destroying Guardian machines moves the story on a little as well, on planets and in space, but
  only the first 40 of a save count (all players together), and they never drop net fragments: those lie where VEGA's signal
  points. In **Hard Survival** machines come back faster, so there two destroyed machines count as one for the story (in
  worlds created with this version or later).
- **The settlement keeps its name.** When the story asks you to help a settlement, the chip names it, and it stays the same one until you
  have handed in a job there or walk into another settlement with a mission board. Flying away, scanning or a friend's find does not
  change it. A finished job that counts says so: *"This counts for VEGA's story."*
- **No net fragment on this world?** Then the chip names a place that has one. If there is a settlement with a mission board, its people
  know more: the first job you finish there, of any kind, gives you the fragment. Otherwise the chip names the nearest planet or moon
  with a fragment ("Find the net fragment on Kepler-3 c"), makes it your flight target, and VEGA tells you once.
- **Playing together:** when a friend moves the story on to the next chapter, a short message tells you who it was, because your
  goal changes with it.
- **Better tools before "The Guardian".** In a world created with this version or later the story waits once: before the
  chapter *The Guardian*, until any player of the world has owned a **titanium drill** (or a better one; built, found, bought
  or as a gift). The chip then says "Build a titanium drill, or help settlements" (in a world without settlements "… or explore
  new systems"), and the Journal says why. You do not have to
  build one: with a few more jobs, fragments, machines or newly mapped star systems the story goes on as well. In Sandbox and Creative worlds, in worlds with
  all blueprints unlocked and with the fast story pace it never waits.
- **Fragment signals.** Once your story has started, VEGA marks every net fragment you have not read yet on the world you
  are on, on the map and on your compass — also while the chip shows something else, while the basic training is still
  running or with VEGA's hints switched off. Close to one, the line under the compass also tells you the height: **"Signal
  3 m ▼ 16"** means 16 blocks below you, **▲** means above you. The line shows whichever is nearer, your goal or the
  fragment, but beside a fragment that lies above or below you it always shows the fragment; both stay visible as dots on the
  compass. When you collect the fragment, or a job or a settler gives you its text, its signal disappears. The **landing
  map** shows the signals too (dots under the pads, named above the map), so you can choose a pad near one; signals inside
  buried vaults and wrecks appear once you are on the world. When only a few fragments are left to find (fewer than four),
  the landing map shows no signals for a world nobody is on: they appear once you have landed.
- **When the story stands still, VEGA helps.** Played for about ten minutes without the story moving on, she names one thing
  you can do next: the nearest net fragment, a settlement's job, a job from your own ship's board or a monument whose runes
  still move the story — and if there is nothing of that here, or you are flying, the lead the chapter is on (for example a
  blueprint to research). She does this at most once per session, never in a fight, while you land or in the pause menu, and
  not with her hints switched off. And when a lead lies in another star system and your ship has no **jump generator**, she
  says so once; the Journal notes it beside the lead.
- **Story missions.** In each chapter VEGA also gives you a short **story mission** — right after the chapter's scene
  (during the basic training only if you **track** the story in the Journal: its **Track** button), with a few words from
  her: *Follow the Signal* (find a net fragment), *The Sealed Observatory* (fly there and read the survey post's last log), *Better Tools* (get a titanium plate, then build a titanium drill — found, bought or given ones count too; it runs beside the chapter's other mission, and you do not get it if you have or had such a drill), *What the Stones Remember* (read a monument's runes, then
  help a settlement), *The Long Quiet* (board the old derelict and find her cargo manifest) and after it *The Fallen
  Giant* (find one of the huge fallen machines and scan it — then VEGA remembers who built them; on a world without them she
  asks you to scan an old wreck or stop a Guardian machine instead), *Eyes on Far Stars* and *The
  Jump Generator* (research them, then build them into your ship) and, after the finale, *Survey Orders* from a station
  board. While a mission runs, the chip shows its current step instead of the lead ("VEGA: Read the observatory's last
  log"), and the Journal lists it under **Missions in this chapter** with **Skip mission** if you would rather not (for *Better
  Tools* it first tells you what skipping costs: the story may wait for a titanium drill later). If a
  world cannot offer what a mission needs (no observatory in reach, every fragment already found …), VEGA picks another
  one. A mission never holds the story back: when the world reaches the next chapter, an unfinished mission is simply let
  go and the next chapter brings its own. The finale's chapter has none — the Guardian core is that chapter's mission.
- **The chapter bonus.** The first time anyone on the world follows one of a chapter's leads — or finishes its story
  mission — the story moves on a little (once per chapter and world, before the Guardian's system appears). In
  multiplayer everyone has their own leads and missions.
- The chip respects the **VEGA hints** setting — turn hints off and the story's chip (and the markers of its leads) clear
  once the tutorial is done; the signals of net fragments stay on the map and the compass. On a world without machines (planet enemies *Off*, no hostile space) it never asks you to drive
  machines back.
- **Peaceful worlds.** On a world without machines (the peaceful and family settings) the story needs the same effort as
  on one with combat — the missing machine share is made up — and there following a lead or reading a monument's runes
  brings VEGA's personal memories that machines would drop elsewhere. A peaceful world saved with an older version may
  move on one or two story moments when it is first loaded; you hear them as news in the Journal.
- **The Crystal workshop** (VEGA's circuit course) is learning, not story: its steps no longer move VEGA's story on.
- Once the Guardian's system is on the map, the chip says **"Fit a jump generator, then fly to the Core"** while your ship
  has none, then **"Confront the Guardian core"** — this one is never hidden by the hints setting. A player still in the
  tutorial keeps their current lesson on the chip and only sees the finale there while actually in the Guardian's system.
  After the win the chip suggests linking the stars with relays, then clears.
- The Journal's **Chapters** list shows the story beats you have heard under their chapter — also after rejoining a
  server. VEGA's other story lines (insights, the reveal of the Guardian's system, relay notes, her old memories) are
  re-readable under **VEGA's notes**. An entry your game version has no text for reads "needs a newer version".
- **Joining doesn't move the story.** The star system you start in is not a discovery, so a new player's
  arrival adds nothing to the world's shared story progress — only mapping systems beyond it does.
- **Joining late.** A player whose story starts after the Guardian's system has appeared on the star map hears VEGA's
  reveal (the only line that tells you a **jump generator** gets you there) once, when their story starts.
- Net fragments, personal memories and field records open in a **reader panel** and stay re-readable in
  the Journal (Read buttons) — and they survive rejoining a server.
- Scanning **runes** at a monument now also reveals their inscription. Settlement folk who know you
  (trade with them!) may share what they know — one of them keeps a page of the settler legend.
- **The finale on screen.** Warping into the Guardian's system shows **"Arrival — The Guardian Core"** as the jump
  clears. Landing on the Guardian Core, the camera flies over the **iron-ringed shaft** while VEGA tells you to walk
  there instead of digging (the same words stay in her panel if you skip early), then shows what sleeps below. When your
  hack breaks the core open, the camera moves close to the red column — **"The core wakes"** — and the **argument duel**
  begins.
- **The guard of the core.** With hostile machines on, four golden elite Guardians with a crown and a golden rifle
  protect the core: two beside the mouth of the shaft, two in the chamber. Each stays at its post and fights whoever comes
  within about 14 blocks (4.5 damage per second, 6.75 in Hard Survival; 100 health). As long as one of the **two in the chamber** stands, the core
  cannot be hacked — the game tells you so, and tells you when the way is free. You have to beat those two; the two outside
  you may also run past. A beaten guard **stays beaten**, also after you died or the game was restarted. On peaceful worlds,
  in Creative or with hostile machines switched off there is no guard and the core is open as before.
- **The duel.** The core speaks in its own red box at the top ("Argument 2 of 4"); your answers are **big buttons** below
  it — click them, tap them, or pick one with the pad's stick and **(A)**. The number keys no longer answer (they are
  your hotbar). A wrong answer is never lost: the core replies (in italics) and asks again. In singleplayer the world
  waits while the core does. **Esc**, pad **(B)** or **Step back** leaves the duel waiting; walk back to the core and press
  the **use** key (**E**, the **USE** button) to face it again. Only players **on the Guardian Core** can answer — the
  others see a short banner that the duel has begun. In multiplayer the duel steps aside if you take damage and comes
  back once it is safe.
- **Finishing the story is a moment now**: winning the duel shows the machines **standing down** — VEGA's words over the
  sleeping core — and then the **ending**: the resolution, the credits roll, and an epilogue that opens the door to what
  comes after. It's skippable (**Esc**, pad **(B)** or the **Skip** button), it plays its own music every time you watch
  it, and the Journal keeps a **"Watch the ending again"** button once you've earned it — it plays the stand-down and the
  ending again (so they are not listed a second time under **Watch again**). A player who had heard
  the story to its last chapter but was offline for the win gets the stand-down and the ending — and the finale
  achievement — once on their next join; someone who first arrives on an already finished world is not played the ending
  at the door: it plays when their own story starts after the basic training (on hosted and arcade worlds it stays in
  the Journal).
- **When the Guardian falls, every world goes quiet** — the machines on all worlds players are on stand down at once.
- The hint at the Guardian core ("walk to the marked shaft, don't dig here") shows even with **VEGA hints** off.
- **Story scenes.** Big story moments can play as short scenes: a **banner** at the top (it never stops you), a
  **card** with a title or VEGA speaking in a box (you can keep moving — only the world behind it darkens a little; your
  HUD, crosshair and VEGA's objective stay bright), or a **staged scene** where the camera shows your
  ship, the sky, a view from space or a small memory scene, and the controls rest for a moment (in singleplayer the world
  waits meanwhile). A scene never starts in
  a fight, while you fall, swim, drive, fly or have a menu open — it waits for a calm moment. Taking damage ends it, and
  its text goes back to VEGA's panel ("Story moment saved"). In multiplayer the camera comes back after 30 seconds.
  A few moments only make sense right then ("Lift-off!", arriving at the Guardian system): if danger is near, they show
  just their title as a short banner at the top. During "Lift-off!" the flight HUD steps aside for a few seconds — you
  keep the controls.
  - **Sound:** while VEGA's box types she "speaks" with the same robot babble as in her side panel (no words — it follows
    the **Master volume** and **Effects volume** sliders). The narration at the very start stays silent. While a scene plays, rain,
    wind and other background sounds get quieter (a little under a card, more under a staged scene) and come back after it.
  - **Skip** a scene with **Esc**, the pad's **(B)** or the **Skip** button (on a card, where you can move, Esc or the
    button). Turn the text pages with **N**, pad **Back**, the **Continue** button or a tap on the text — once the last
    page is read, the scene moves on about a second later.
  - **Watch again:** the Journal lists every scene you have seen under **Watch again** — press **Watch**, close the
    menu, and it plays again (nothing in the game changes). A scene with its own camera waits until you have landed if you
    press **Watch** while flying; a short banner says **"Plays when you land."**
- **After the ending the galaxy is calmer, not empty.** The Guardian's machines don't vanish for good: the
  hunter robots are gone and only a thinned-out remnant of scan-drones keeps roaming (half as many, spawning
  half as often), space stays hostile only where it is dangerous by nature — **pirate havens** and the
  opt-in *Frontier danger* tier — and raiders keep their havens, so the station **raider bounty** can still
  be earned. Drones that are flying around you at the moment of the win disappear at once. Your **home system** (the
  one your world started in) never counts as a pirate haven: no extra drones and no raider ships at home, and after the
  ending it is calm. Worlds with planet enemies *Off* (the family presets) stay peaceful as before.
- **A reward for the end** (#3294, an idea of Justus): when the Guardian core is shut down, **every player of the
  world** — also those who were offline — gets **one crate with a robot core** in it. It appears on the ground two or
  three blocks in front of you as soon as you stand **on foot on a planet** (aboard your ship it waits until you step
  out; offline players get it on their next join, where they stand). It never lands inside a ship, a settlement, a
  station, somebody else's base, a landing pad or the core's shaft — if there is no free spot, VEGA says so once; step
  onto open ground, or after a minute the core simply goes into your backpack (once there is room — it is never lost).
  Players who first join after the win get no crate. The crate is **locked to you**: only you can take from it, nobody
  can put anything in or break it (an admin can, and it is logged) and the terrain blaster leaves it standing. Once you
  have emptied it, it is a normal storage crate that stays where it is. Build the core into a **Bodyguard Guardian** — see
  *The Bodyguard Guardian* under **Taming creatures**.

### The Sounders' Song (the second story)
A second story runs **next to VEGA's**, for every player on their own: **The Sounders' Song**. It starts quietly — the
first time you play a **rune stone** (the stones with painted notes in monuments, ruins and the Singing Shrine). With the
tutorial on, it waits until you have finished part 1 of the basic training. You can
also start it early in the **Journal**, switch it off there, and a world can leave it out at creation (**Stories** page →
**Side stories**).
One voice at a time: while your basic training is still open, or a tutorial course is on your objective line, this story
gives you no hints, no markers and no offers to skip a step. Press **Track** on it in the
Journal and it is the other way round — then the training and its courses wait quietly.
VEGA tells it; the Echoes, the Eldest and Roll speak in the scenes. It has eleven chapters — the first eight lead to the
Bridge Song, the last three to **the other side** (see below):

1. **The stones sing.** Aim at a rune stone and press **[Use]** — it sings one word. Rune stones always sing, story or
   not; with the story running every new word goes into the **Song Archive** (your Journal's page of this story). The
   story asks for three stones, and the same stone counts again.
2. **The shrine of eight voices.** The **Singing Shrine** has eight pillars — eight tones. Strike one: the shrine sings a
   short tune, you play it back on the pillars (or on the **melody bar**, see below). Three rounds, each a little longer.
   Wrong notes never hurt — a wrong note simply doesn't count, just try that note again. As a reward the shrine gives you a **Song Spindle** and the first
   **Song Disc**. Any complete **rune shrine** works — when one stands near you on your world, VEGA marks its altar. The
   Singing Shrine — the Shrine of the Eight Voices, the oldest and biggest singing shrine — stands on just **one world of
   the galaxy**: without a rune shrine near you, VEGA names that world and its star system (open the star map), sets it as
   your flight target once you are in its system, and marks the shrine when you land there. Can't get there yet (another
   system and no jump generator)? Then any ring does it: **eight rune stones around an ancient brick**, one in every compass
   direction and one between each, all equally far away (two to five blocks), works the same way.
   When a place the story needs lies on your world, it is marked a few seconds after VEGA mentions it (or later, once the
   training no longer holds her back): always the nearest
   one that still counts for you. After every step forward and on every new world she looks again.
3. **Song Discs.** Place the spindle, hold a disc and **[Use]** the spindle: it plays the disc (**[Use]** with an empty
   hand plays it again, crouch + **[Use]** takes it back). The first time, you decode it in a short game — every letter
   is **two notes** (the **note alphabet**: the first note picks the row, the second the column; a letter shows itself
   after three wrong picks, and after two failed tries VEGA offers to skip; the table fills in as you learn and stays in
   the Song Archive). Then you need more discs: **every singing shrine gives each player one** for answering it (once per
   shrine), and others hide in **relic caches** at monuments and in the humming recorder of the alien debris
   field; a disc you lose before decoding it turns up again at the next shrine or cache. A disc that is not part of the story (the
   light or calm disc, a little song disc) only sings a tune — while the story waits for a disc, VEGA tells you which one.
4. **Alien blueprints.** Two discs carry building plans that appear in your **Blueprints** list (in tier 1, sorted from A to Z)
   only after you decoded them. Researching both takes 70 knowledge, 4 data fragments, obsidian, crystal and rune stones;
   obsidian comes from hot volcano worlds and needs a **titanium drill**. The two are the **Resonance Blaster** (right mouse button — gamepad: a short tap of **LB** alone, or the left trigger if
   you switched the triggers on; it pushes and stuns hostile creatures and machines for a moment
   without hurting them, calms Soundraks, and — used on a monument's rune stone — opens a hidden **sound chamber** once;
   on Soaniri it also opens two sealed chambers of the ruin city Ornasa) and the **obsidian
   armour** (quiet steps; its chest piece has a **disc slot**: the *hearing disc* lets you hear the Echoes, the *calm
   disc* keeps Soundraks calm, the *light disc* glows softly). **Opening a sound chamber:** VEGA marks the nearest
   monument. Hold the Resonance Blaster, walk right up to one of the monument's rune stones, aim at it and press the
   right mouse button — the ground opens and stairs lead down into a chamber under the monument (a monument opens only
   once; if one won't open, try another; when your world has none left, VEGA says so: fly to a moon or another world). The chamber's relic cache holds the next disc. Take it to your Song Spindle —
   the spindle only works when it stands as a **placed block** — hold the disc and **[Use]** the spindle. While you
   hold the Resonance Blaster, the melody bar shows your current task of this story.
5. **The Echoes.** Wearing the hearing disc, you meet the **Echoes** at rune stones — the Sounders who sang the Great
   Song long ago. They are not ghosts; they live "on the other side". You ask them with **melodies** (a question is a short
   tune you choose). Elora, Kamo, Feya and Tini each give you letters of the way home. Any group of three or more rune
   stones can call an Echo — even stones you placed yourself — but every Echo wants a place of its own, at least 120 blocks
   from the others, and Tini sings on a world where you have heard no Echo yet. If you wait where none can come, VEGA tells
   you why.
6. **The Song of Return.** Play the letters **ORNEMIS** in the note alphabet at a singing shrine (or a ring). The letters
   are not note names: **every letter is two notes**, so the name is 14 notes. The melody bar spells it for you —
   `O = F E · R = G D · N = F D · …` — and lights up the letter you are at. The shrine answers with a second, higher voice, and the
   **Ornemis** system appears on **your** star chart (only for players who learned the song; others can fly along aboard
   your ship).
7. **Homecoming.** Jump to Ornemis (you need a **jump generator**) and land on **Soaniri**, a world in light blue and light green
   (its plants keep their colours all year, and every animal, bug and Sounder there wears light blue and light green too):
   singing plants, **Soundis**, **Soundelings**, a **Soundrak** or two, and at night **Qualis** drifting in the sky. Visit
   **the Eldest** — the tallest Sounder — in the village **Mirun**.
   **Watch out for the Soundraks** — the ten-metre giants are dangerous from the very start. When one notices you (about
   11 blocks away) it **screams: that is the warning**. Back away and it lets you go; stay close and a few seconds later it
   charges and strikes — every strike takes a clear step off your health. It is slow, so you can always walk away, and it gives up after a short chase. The *calm disc* in the
   obsidian chest or a pulse of the Resonance Blaster calms it. In **Peaceful** it only screams.
8. **The Bridge Song.** At the **Choir Tower** the Young Voices want to sing the Final Song again. Talk to **Roll** — the
   things the Echoes told you are your best answers — then climb the tower and strike one of its eight pipes: the choir
   sings the song **one letter at a time**, and you answer each letter with the **second voice** — the key to press next
   **glows** on the melody bar, two keys per letter. A wrong note doesn't count; just press the glowing key. Afterwards a little **Soundi** that followed you through Mirun asks for a **sing duel**: it sings, you
   answer. Win, give it a name (it suggests "Muffin") — and it travels with you to every world.
9. **The Threshold.** Since the Bridge Song the rune stones are thin. **The Eldest** in Mirun tells you so — and if you
   are not in the Ornemis system, play any rune stone and VEGA translates the same thing. Now the **Crossing disc**
   appears in your research list. Research it, build it at a workshop, wear the obsidian chest piece and put the disc
   into its **disc slot** (only one disc fits, so the hearing disc comes out). Then go to a **rune gate** and step
   through — on the other side **Elora** is waiting at the gate.
10. **Singing Softly.** **Kamo**, the builder, waits at a rune gate on the other side and shows you how to shape **sound
    blocks**. Shape twelve — a first bridge — and then **mend the crack** at three different rune gates.
11. **The Song from Over There.** The biggest crack runs through the **Choir Tower** on Soaniri. Rune stones stand at its
    foot now: cross there. A whole choir of the Sounders who crossed over gathers around the tower. Play any tone on the
    melody bar and sing **SOANIRI** ("song home") with them — one letter at a time, with the keys that glow. The great
    crack closes and the **Lights** gather. Can't reach Soaniri? Then any rune gate works, and the choir comes to you.

If you finished the Bridge Song before these chapters existed, chapter 9 simply starts for you; in the Journal the story
then reads as running again until chapter 11 is through.

**The other side.** Three or more **rune stones** standing close together are a **rune gate** — monuments and rune shrines
have one, and three rune stones you place yourself make one too.

- **Crossing.** Wear the obsidian chest piece with the **Crossing disc** in its disc slot and press **[Use]** on one of
  the gate's rune stones. You must be on foot, on a planet or in a station. A single rune stone only sings.
- **What it is like.** The other side is the same world — the same hills, the same blocks — in **white, grey and black**.
  Nothing can hurt you there: no hunger, no thin air, no cold or heat, and nothing attacks you. Players on our side
  cannot see you; you still see them, and friends who crossed too see each other. The animals and people of our side
  do not notice you either — nobody turns to look at you and no beast snaps at you; only those who live over there do. The **Lights** drift by (you know them
  as Qualis; they never speak), and Sounders stand at the gates — talk to them with **[Use]**.
- **What you can do there.** Walk and fly, chat, play rune stones and the melody bar, talk to those who live there, and
  use the **Resonance Blaster**. Everything else — mining, building, crafting, trading — waits until you are back; the
  game tells you so once.
- **Coming back.** Press **[Use]** on a rune stone of **any** rune gate. You do not need the disc for that. Tall pillars
  of light mark the gates from far away. If you leave the game over there, you stand at your gate on our side next time.
- **Sound blocks.** Over there the Resonance Blaster does not push — it **shapes sound**. Hold it, aim and press the
  right mouse button: a softly glowing **sound block** appears on the face you aim at, or in the open air up to eight
  blocks in front of you. Walk on them, build stairs and bridges. The **last tone you played on the melody bar** (keys
  1–8) decides how brightly the next block glows. To **dissolve** a sound block, aim at it and press the left mouse
  button with the Resonance Blaster in your hand — only you and your allies can dissolve your blocks (a sound block
  that touches your own body you can always dissolve, so nobody can wall you in). **Without the Resonance Blaster** your
  bare hands still work on a sound block right next to you: aim at it and **hold** the left mouse button (gamepad: RB)
  for about two seconds — it cracks and gives way, whoever shaped it. Sound blocks cannot be shaped right
  next to another player who is not your ally, or against a rune stone. **Gamepad:** the left bumper alone shapes, the
  right bumper alone dissolves (tap for one, hold for more); a bumper together with the d-pad still plays the bar's
  upper tones. Sound blocks exist
  only on the other side (nobody on our side sees them or bumps into them), shaping costs no energy, and you can keep
  up to 2000 of them on one world. A real block built into the same spot dissolves the sound block.
- **Mending cracks.** Over there every rune gate carries a **crack** — left by the old songs. Stand among the gate's
  stones, hold the Resonance Blaster and play **any tone** on the melody bar: the gate sings three tones, and you answer with the keys that glow —
  twice. A wrong tone does not count. Friends at the same gate play together. A mended crack stays mended for everybody
  in the world. At the world's own gates (monuments, shrines, ruins) the real side answers: a few **singing plants**
  bloom around the gate, an emptied relic cache of the monument fills once more, and the Lights leave you a small gift
  (two crystals and an obsidian — if your backpack is full, VEGA keeps it until you make room). Three rune stones you
  placed yourself can be mended as well, but nothing blooms there.

**Skipping a part.** You can skip a step or a whole chapter in the **Journal** — you never get stuck for it. VEGA hands
over what the skipped part would have given you (the Song Spindle and the first disc, the later discs, the two blueprints,
the Resonance Blaster and the obsidian chest piece) and says so; skipped discs count as decoded, so their letters are in
your note table, and a skipped Song of Return still puts Ornemis on your star chart. Nothing comes twice if you played the
part yourself, and the Soundi only joins you if you win the sing duel. If your backpack is full, VEGA keeps the things for
you and asks you to make room — they always go into your backpack, never onto the ground. And if the next step needs
something you no longer have — the Song Spindle, the first disc, the **Hearing** disc (for the chest piece's socket and
the Echoes) or, from chapter 9 on, the **Crossing disc** — VEGA packs you a new one. A skipped chapter 9 unlocks the
Crossing disc's blueprint and hands you one disc.

**The melody bar.** Whenever you play a tune (a shrine, a spindle, an Echo, the tower, a Soundi) the melody bar opens at
the bottom of the screen: eight tones, each with its own colour and sign. Play them with the number keys **1–8** (the
quick bar does not switch while it is open), the gamepad's d-pad and shoulder buttons, or by touch. A wrong note never
sends you back: it simply doesn't count ("Nearly!"), and you try that note again. Holding the Resonance Blaster opens
the bar too, so you can play freely — then it also shows your current task in the Sounders' story. When the tune spells
a word (the Song of Return, the Bridge Song), the bar shows each letter with its two notes and lights up the letter you
are at; in the Bridge Song the key to press next glows as well. While the bar is open, VEGA's
objective strip and her message tab step aside so nothing covers it — they come back the moment the bar closes — and the
controls line at the bottom leaves out the quick-bar keys.

### Festivals (the real-world calendar)
- **What happens:** at certain times of the year the game plays with a slightly different mood — a cosy-spooky
  **Halloween** week, lantern-lit **December** nights (St. Martin, Advent, Hanukkah, Christmas, Kwanzaa …), petals at
  **Hanami**, shooting stars at **Tanabata** and during the **Perseids**, fireworks over the villages on **New Year's**
  nights, colours at **Holi** and **Carnival**, lanterns at
  **Diwali**, the **Mid-Autumn Festival** and **Loy Krathong**. Fifty-three festivals from many cultures (Orthodox
  Christmas on 7 January among them); each comes with a short explanation of what people celebrate and where.
- **My festivals:** you choose which festivals you celebrate. By default these are the **big world festivals** (New Year,
  Lunar New Year, Carnival, Holi, Eid al-Fitr, Easter, Hanami, Midsummer, the Mid-Autumn Festival, Halloween, Día de los
  Muertos, Diwali, Hanukkah, Christmas) **plus the festivals of your language**. You can pick **All**, **Only my language**,
  **None**, or tick festivals one by one: **More festivals** on the menu card (or **Settings → Game → Choose festivals…**)
  lists every festival with its explanation and a **Celebrate** switch. The choice holds for every world you play, takes
  effect at once, and decides the card, the chip, the mood, VEGA's greeting, the challenges and the pumpkins around you.
- **Where you see it:** the **main menu card** ("Today: ✦ Halloween" or "In 3 days: ✧ Diwali", with the explanation), a
  **chip** under the weather in the HUD while a festival you celebrate is on, **VEGA's greeting** once per festival each
  year, and a **banner** with a short festive jingle when a festival begins while you play. The mood — petals, lamplight, a
  warm or dusky tint, a soft fog, snow caps on the roofs where it is freezing, a festive tune — shows on a festival's first
  days (the whole Halloween week, Advent's Sundays); it is cosmetic and never changes the game's rules. When two festivals meet, Halloween
  and Christmas lead.
- **Nothing to miss:** the calendar only sets the default. The **world admin** (in singleplayer: you) can switch any festival on
  at any time with `/festival <key>` (for example `/festival hanami`), hand back to the calendar with `/festival calendar`,
  or switch festivals off for the world with `/festival off`; `/festival` alone reports what is on. The keys are the ones in
  `data/festivals.json` (`halloween`, `diwali`, `lunar_new_year`, `hanami`, …). A festival switched on this way is for
  **everybody** on the world, whatever they chose under My festivals, and shows its mood every day. The Character tab's world
  rules have the same **Festivals** switch.
- **Settings → Game:** **My festivals** cycles the four choices (big festivals + my language, all, only my language, none),
  **Choose festivals…** opens the list; **Festival mood** switches off the cosmetic side on this client only. A world's
  own rule (the admin's switch) stands above your choice.
- **Dedicated servers:** `--festivals off` or a festival key as the operator's override, see
  [SELF_HOSTING.md](../developer/SELF_HOSTING.md). The hosted fleet can be set with `BBS_WH_FESTIVALS`.
- **Pumpkins:** during the harvest festivals you celebrate (Halloween week, Erntedank, the Thanksgivings, Sukkot, the autumn
  equinox) **pumpkins** grow around you on the open, untouched ground of the green worlds — never on your own lawn or path,
  and never right beside anybody — orange, yellow, green, white, every plant its own colour, and vanish again after the
  festival unless you harvest them. They are **rare and must be found**: one appears somewhere within about thirty blocks of
  you every half minute while you are out on foot, and each festival brings you only so many a year (Halloween 80, the
  other harvest festivals 40) — a picked pumpkin does not grow back, so walk around and look. Next year's festival brings
  new ones. A festival pumpkin is always a **plain, edible pumpkin**, even on a world whose wild pumpkins are toxic. A
  pumpkin is a filling fruit; cut it into **seeds** by hand and plant them on grass, soil or a hydroponic tray, or carve it with
  a torch into a **pumpkin lantern**, a warm dyeable light for your doorstep. On the green worlds pumpkins also grow wild all
  year (new worlds only; a toxic world's wild pumpkins need the detoxifier).
- **Festival challenges:** while a festival you celebrate is on, VEGA offers a small task in the Journal. **Halloween:**
  harvest sixty pumpkins (and put up three pumpkin lanterns). **Christmas:** find and scan twenty-five **different fir trees**
  on the cold worlds — every tree counts once, however many needles you scan (and put up ten lights). The other festivals
  share a task per kind: bring in sixty plants (every harvest counts), place thirty lights, plant twenty-five plants, dye ten
  things, scan five worlds, build three campfires, eat ten treats, craft twenty-five things. Each task runs once. Finishing it
  pays a **decoration present** — never a power-up, and never something you can miss: switch the festival on any day and the
  task is there. The pumpkin harvest has three lifetime achievements, the fir trees two (25 and 100).
- **Festival decorations:** the **gift box** (white paper and a red ribbon — dye the paper any colour), the **paper lantern**
  and the little **diya lamp** (warm lights you can dye), and **marigolds**, orange flowers you plant from **marigold seeds**
  on grass, soil, a hydroponic tray or in a flower pot. Craft them by hand (gift box: plant fibre + wood; paper lantern:
  plant fibre + torch; diya: dirt + torch); marigold seeds come from the gatherers' market and from every marigold you
  harvest — and they are the challenges' presents.
- **Advent calendar** (an idea of the school club): if you celebrate **Christmas** (My festivals), the **Character** tab
  has an **Advent calendar** row right under the Appearance card from **1 December**, and a line under the clock says
  "2 doors waiting". A new door opens every day at **your own midnight** — door 1 on 1 December, door 24 on Christmas
  Eve. **Missed doors simply wait for you until 6 January** — no streak, nothing gets lost when you skip days. Click a
  glowing door: it pops open with a little sound and shows what it held; open doors keep showing their contents, later
  doors tell you their date. Most doors hold a few **materials** — different ones for every player, so you can swap with
  friends if you like (you never have to) — and three hold something special: **door 6** the **Christmas outfit** for your
  character, **door 12** the **Christmas lights** for your HUD frame (see *Appearance*), **door 24** the **star bell**,
  which calls **Rudolpho** (see *Taming creatures*). If your backpack is too full, the door just stays shut until you
  have made room. The calendar belongs to the world you play: every world has its own doors and unlocks. **Esc** /
  **B** / **Close** closes it; in singleplayer the world waits while it is open. A world admin who switches Christmas on by
  hand (`/festival christmas`) opens every door at once.

### Scanning & knowledge
- **Which scanner does what:** the **hand scanner** (starter kit, quick-bar **2**) identifies the one thing you aim
  at — what a block yields and which tool it needs, a plant's species, a creature's traits; it finds no ore. The
  **terrain scanner** (below) makes ore near you glow through the rock; the **ship scanner** (§ Ship, modules) gives
  you an overview of a whole world from orbit — and, upgraded to the Deep scanner, which ores it holds.
- With a scanner selected, **left-click** a creature or block to scan it. Scans award **knowledge points**
  used to unlock blueprints; the readout shows subject/info/threat/knowledge (first-time scans highlight
  the "new discovery" bonus).
- **Plants and trees scan as named species.** A scanned plant (flora) or tree reads as this world's coined
  species name with an **edible/toxic** classification, not just a block. A tree's trunk and its leaves are
  the same species, so scanning either one counts as a single discovery. On worlds created from 2026-10-20 on, the
  leaves of a wood's other tree kinds (and the birch's and bottle tree's pale trunks) carry names of their own, while
  the common brown trunk keeps the common tree's name; edible or toxic is the same for every tree of a world, and so is
  their fruit.
- **What it carries.** A scanned plant, tree or creature also gets a line about its **substance**: unknown until
  you have analysed a sample of that species in a **bio lab** (§ The bio lab) — afterwards the scan says so.
- **Micro-fauna scans too.** Stand near a butterfly, firefly, wisp or any other ambient critter with the
  scanner selected and left-click (when no larger creature is in reach): the kind enters the Codex's
  **Micro-fauna** discoveries chapter and awards a little knowledge. Thermal vision (see §5 → Binoculars)
  also picks critters up as small named contacts.
- **Small life differs from world to world.** There are 55 kinds, and each world hosts its own mix. A meadow world has
  butterflies, ladybugs and grasshoppers, a desert scarabs, geckos and — at night — scorpions, a cold world snow fleas
  and frostwings, a fungal world walking mushrooms, an ember world glowing snails and cinder flies; a world without
  plants and animals (Mars, Venus) has none. Rain brings out worms, snails and frogs, frost sends the butterflies away.
  Dragonflies, gnats and frogs keep to the water's edge.
- **The water has its own.** Dive and look: pond striders run on the surface, schools swim in the open water and part
  when you swim into them, crabs, shrimps and starfish walk the bed. A sea holds more than a pond (jellyfish, rays,
  seahorses in warm seas, krill in cold ones), and in the dark — deep down, under the ice, in a cave lake — glowing
  jellies drift and the lantern fish hunts, at any hour. Only water is alive; lava, oil and gas are not.
- **Terrain scanner** (`terrain_scanner`, workshop recipe + blueprint): a **right-click** gadget that
  pulses once (10 suit energy, 10 s cooldown) and reveals ores, crystal, data caches — and **oil** — within
  20 blocks as through-wall glow markers for 8 s, tinted by ore type. The **terrain scan card** on the right (under
  the objectives) lists the finds, one row per kind, most common first ("12 deposits in range", "● Iron ore ×8",
  "● Copper ore ×3" …, up to six rows) — each dot has the colour of that kind's glow. The card stays while the
  scanner is in your hand and for 20 s after you put it away. An `ai_core_mk2` extends the radius. Digging a lot
  without one, VEGA points you to its blueprint once. **Oil echo (2026-10):** on a living world every pulse also
  listens for oil — the nearest oil pocket within **800 m** gets a **ping** on your compass and map, a violet marker,
  and a line on the card tells you how far away and how many blocks down it lies ("Oil echo: a pocket about 420 m
  away, about 70 blocks down"); the distance follows you while the card is up. A pocket pumped dry at its heart no
  longer answers; without a pocket in range the card says so.
- **Fluid pump** (`fluid_pump`, workshop recipe + the `fluid_pump` blueprint after the titanium drill): a
  **right-click** gadget that pulls **one cell of liquid** into your pack (2 suit energy, 0.4 s): **oil**,
  **water**, **lava** or the **red fluid** of the sunken ruins. Under water it looks **through** the water for you: aim at another liquid in reach with nothing solid in
  between, and the pump takes that one; with none there it takes the water around you. **Oil** (new worlds since 2026-09) lies in **sealed, tar-rimmed pockets 40–120 blocks
  under living worlds** — worlds with plants *and* animals; the terrain scanner's **oil echo** points you to the
  nearest one. On worlds created from 2026-10 on, about **one pocket in three seeps**: a black **tar patch** on the
  ground with a small **oil puddle** in the middle, and under it a column of soft tar straight down to the pocket —
  dig along the black trail. From then on the pockets are also taller (up to ten cells of oil). In worlds created from 2026-12-26 on,
  **every** living world has at least one pocket, even the smallest moon. It is a **deposit**:
  what you pump is gone, the pocket never refills and never floods a cave; a drill cannot mine it. Water and
  lava flow back as they do for a tier-3 drill — but still water in a pond or a flooded room above the sea level
  only fills the hole from its top, so every cell you pump out is gone for good: the pump empties a flooded
  room cell by cell. Oil **burns** (a torch or lava sets a pocket alight), and the
  **refinery** turns it into polymer (3 per cell) — see §crafting. You can place oil again; you sink into it
  and cannot breathe in it, like water.

### Binoculars & thermal vision
- Craft **Binoculars** (`binoculars`, workshop recipe + a cheap blueprint). Select them and **right-click**
  to raise the optic; each further right-click steps the magnification (**2× · 3.3× · 6×**) and one more
  lowers them again. **Left-click** also lowers them. They cost no suit energy. With **Eagle Eyes** installed (§ *Bionics
  and cyberware*) the same three steps reach further: **2× · 4× · 8×** with tier I, **2× · 5× · 10×** with tier II.
- While raised, the mouse gets proportionally finer and the head-bob is damped, so a 6× view stays steady.
  The scope draws its own reticle and a magnification readout; the optic drops automatically when you open
  a menu, mount a speeder, switch hotbar slot or go third-person.
- **They do not extend the render distance** — the walkable world only exists as far as your view-distance setting
  streams it (beyond it the low-detail far view, §4), so magnification enlarges what is already there. Seeing *past*
  the haze is what thermal mode is for.
- **Thermal Binoculars** (`thermal_binoculars`) are the upgrade: research the blueprint (needs the
  `binoculars` blueprint first) and craft them at the workshop — the recipe **consumes a plain pair**.
  Press **I** while looking through them to switch infrared on and off.
- In thermal mode the world reads cold and every energy signature glows **through terrain and haze**:
  hostiles hot red-orange, wild animals amber (dimmer when asleep, icy while held in stasis), tamed
  companions green, villagers and traders cyan-white, other players white, lava deep orange, and
  settlements, factories, ruins, your bases and your ship as tall magenta columns. Each contact is
  labelled with its name and distance. Contacts further than 220 m are shown at that distance along their
  true bearing — the label still gives you the real range.

### Camera & photos
- Craft a **Camera** (`camera`, workshop recipe + the cheap `camera` blueprint). Select it and **right-click**
  to take a photo of exactly what you see — the **HUD, your hand and the block frame are left out**
  of the shot. It costs no energy (just a short cooldown), plays a shutter sound and a quick flash.
- Photos are saved to disk as JPGs, in a **per-world** folder under your local app data
  (`…/LocalLow/<company>/Blocks Beyond The Stars/Photos/world_<seed>/`).
- Browse them in **Tab → Photos**: pick a photo to see it full-size, **add or edit a note** (saved with the
  photo) and **delete** ones you don't want. The list shows the newest first with the capture time and your note.

### Posters
- Your camera photos can hang on a wall as **posters** — flat pictures on the face of the blocks, not blocks of their
  own. The idea comes from the school club (Ben).
- Craft a **Poster** (`poster`, **by hand**, no blueprint: 3 plant fibre + 1 berries make **two**). It is a blank
  poster and stacks to 16.
- **Hang:** hold the poster, aim at a **wall** and press **Place** (right-click). A picker opens with the newest
  photos of this world (see *Camera & photos* above), six **sizes** in block faces — 1 × 1, 2 × 1, 1 × 2, 2 × 2,
  3 × 2 and 2 × 3 — and a **preview**. *Hang up* puts it on the wall around the spot you aimed at; if the size does
  not fit there, the picker says so and stays open for a smaller one.
- The picture is turned into the game's **pixel look**: 64 pixels per block face and 32 colours of its own.
- A poster needs a **flat, solid wall** of whole blocks behind it and **free space in front**. It goes on walls only,
  not on floors or ceilings.
- **Take down:** aim at the poster and press **Interact** (E) — the blank poster comes back. You can take down your
  own posters; in the open, anyone who may build there can; in someone else's base only they and admins can.
- If the **wall behind it is removed**, or a player **builds in front** of it, the poster comes off and drops as an
  item. Snow that settles in front only covers it.
- Posters work on planets, in bases, aboard stations you walk in and **inside your own ship** (they travel with it).
  Up to 64 hang in one world and 16 in one ship. In creative mode hanging costs nothing and taking down gives
  nothing back.
- **Who may hang posters** is a world rule (*Tab → Character → world rules → Posters*): **Auto**, **Off**,
  **Admins** or **Everyone**. Auto means everyone — except on official hosted worlds, where it means off. With Off,
  posters that already hang stay and can still be taken down.
- `/reportposter` flags the poster next to you for the admins of the world; admins remove posters with
  `/posterwipe` (see §Commands).

- **Photo frame** (`photo_frame`, **workshop**, no blueprint: 2 wooden planks + 1 glass + 1 poster): your photo in a
  real frame. It works like a poster — the same picker, the same six sizes, the same rules and limits — and you also
  choose one of **four frames**: wood, brass, dark metal or white. Taken down or knocked off, it comes back as a photo
  frame.

### Signs
- A **sign** is a small wooden board with **your own text**: "Shop", "Welcome to my base!", "Danger — lava!".
- Craft a **Sign** (`sign`, **by hand**, no blueprint: 1 wooden planks make **two**). It stacks to 16.
- **Put up:** hold the sign and press **Place** (right-click) while aiming at a **wall** (it hangs there) or at the
  **top of a block** (it stands there on a post, its text turned toward you). The sign screen opens: type the text
  and press *Put up* (or Enter). Signs never go on a ceiling.
- **The text:** up to **60 characters** in one line. The board breaks it into up to four lines by itself, and the
  preview shows exactly what the board will show. The text goes through the same filter as the chat: some words are
  replaced with `***`, and some texts are refused.
- **Read, change, take down:** aim at a sign and press **Interact** (E). The sign screen shows its text big — handy
  on a small screen. Whoever put it up (and the world's admins) can also change the text there, or press *Take down*
  to get the sign back.
- **Controller and tablet:** Place and Interact are the same buttons as always. On a controller, choose the text
  field to get the on-screen keyboard; in the browser on a tablet, tapping it opens the tablet's keyboard.
- A sign takes **one cell**: if a player builds into that cell, or the block that carries it is removed, the sign
  comes off and drops as an item.
- Signs work on planets, in bases and **inside your own ship**. Up to 200 signs fit in one world and 32 in one ship
  (pictures are counted on their own). In creative mode putting one up costs nothing.
- **Who may put up signs** is a world rule (*Tab → Character → world rules → Signs*): **Auto**, **Off**, **Admins**
  or **Everyone**. Auto means everyone, on official hosted worlds too. With Off, signs that stand stay and can still
  be taken down, but nobody can write new ones.
- `/reportsign` flags the sign or pinboard next to you (with its text) for the admins of the world; admins remove signs with
  `/signwipe` (see §Commands).
- **Holo sign** (#4258): the same sign made of light — a dark plate with a glowing frame and glowing text; standing,
  it floats over a small projector instead of a post. Craft a **Holo Sign** (`holo_sign`, **workshop**, no blueprint:
  1 glass + 1 crystal + 1 circuit board make **two**). It is put up, read, changed and taken down exactly like the
  wooden sign and counts toward the same limits. On the sign screen you also pick one of **five glow colours** (cyan,
  green, amber, magenta, white) — when you put it up and any time later. Taken down or knocked off, it comes back as a
  holo sign. It glows by itself, so you can read it at night, but it is **not a lamp**: it does not light its
  surroundings.

### Screens
- A **screen** shows a **channel** that moves, or one of **your camera photos**. Two looks:
  - **Flat screen** (`flat_screen`, **workshop**, no blueprint: 2 glass + 1 circuit board + 1 aluminium ingot). A dark
    frame on a wall.
  - **Holo screen** (`holo_screen`, **workshop**, no blueprint: 1 glass + 1 crystal + 1 circuit board + 1 magnet). A
    glowing picture in a light frame. It hangs on a wall, or stands 1 × 1 on top of a block over a small projector.
- **Put up:** hold the screen and press **Place** (right-click) while aiming at a **wall** (a holo screen also on the
  **top of a block**). The screen dialog opens. On a wall, pick one of the six poster sizes. Then choose a tab:
  - **Channel**, with five built in: **System map** (the system you are in, the planets on their orbits), **Weather**
    (the weather here: rain, snow, wind, season, temperature), **Clock** (the time of day on this world), **Fireplace**
    and **Aquarium**. A channel whose data the game does not have right now shows **"no signal"**.
  - **Photo**, which works like a poster.

  Press *Put up*.
- **Change the channel, take it down:** aim at a screen and press **Interact** (E). Whoever put it up (and the
  world's admins) can switch the channel or the photo there. *Take down* gives the screen back. Like a poster, anyone
  who may build there can take it down. Everyone else sees what it shows.
- **The rules:** a screen on a **channel** goes up everywhere, even where posters are off. A screen with a **photo**
  follows the poster rule, counts as a poster (64 per world, 16 per ship), and is what `/reportposter` and
  `/posterwipe` mean.
- Channel screens and item frames share their own limit: **64 per world, 16 per ship**. Like a poster, a screen needs a
  solid wall and free space in front. If the wall is removed, it drops as an item.
- **How smooth it moves:** only screens within **24 blocks** of you move. On **High** and **Medium** graphics they
  show 4 pictures a second, on **Low** 2, on **Potato** and in the browser 1. With **Fewer effects** on, every
  screen shows a still picture. The screen glows by itself but is **not a lamp**.

### Item frames
- An **item frame** shows one **real item** from your inventory: your best ore, a rare find, your first sword.
- Craft an **Item Frame** (`item_frame`, **workshop**, no blueprint: 2 wooden planks + 1 glass). It stacks to 16.
- **Put up:** hold the frame and press **Place** (right-click):
  - aiming at a **wall**, it hangs there as a small frame;
  - aiming at the **top of a block**, it stands there as a **pedestal**.

  A dialog shows your inventory. Pick the item to show (or none) and press *Put up*.
- **The item is really in the frame:** putting it in takes **exactly one** piece from your inventory. Putting in
  another item swaps them, and the old one comes back. *Take out* gives it back and leaves the frame empty. *Take down*
  gives back the frame and the item. If your inventory is full, they drop at your feet, so nothing is ever lost.
- A filled storage bag or a packed transport crate cannot go into a frame (their contents live elsewhere).
- **Only whoever put the frame up** (and the world's admins) can change it or take it down: it holds their item.
  Other players just look at it. When an **admin** takes somebody's frame down or takes its item out, the frame and
  the item go **back to whoever put it up** — the admin gets neither.
- A frame takes **one cell**, like a sign. If the block that carries it is removed (by anybody, or by fire or a blast),
  the frame and its item go **back to whoever put it up**: into their inventory, or at their next login if they are
  away. The same happens if the frame's wall inside a ship is gone some other way. It works on planets, in bases and
  inside your own ship, and it goes up even where posters are off.

### Pinboards
- A **pinboard** is a cork board for **notes you write yourself**: plans, a shopping list, messages for your friends. It
  is three blocks wide and two high.
- Craft a **Pinboard** (`pinboard`, **workshop**, no blueprint: 4 wooden planks + 2 plant fibre + 1 iron plate). It
  stacks to 16.
- **Hang:** hold it, aim at a **wall** and press **Place** (right-click). It needs a flat, solid wall of whole blocks and
  free space in front.
- **Open:** aim at it and press **Interact** (E). On the left you see the board, on the right the selected note.
  - **New note:** pick an empty spot, write up to **60 characters**, pick one of **five colours** and press *Pin it on*.
  - **Change a note:** pick it, change the words or the colour and press *Save*. *Take note off* removes it.
  - **Move:** pick a note, press *Move*, then pick the new spot. If a note hangs there, the two swap places.
  - **Connect:** pick a note, press *Connect*, then pick another note: a red **string** joins them. Do the same again to
    take the string off.
- There is room for **12 notes** and **16 strings**. Texts go through the same filter as signs.
- **Write together:** everybody who may put up a sign at that spot may write on the board, not only whoever hung it. Each
  note shows who wrote it. Everybody else can read it. Inside a ship only its owner writes. Between two changes there are
  two seconds; a click that comes sooner goes out by itself a moment later.
- **Mouse, controller and tablet** work the same: nothing has to be dragged. Esc or B leaves *Move* or *Connect* first
  and then closes the board. The world keeps running while the board is open.
- *Take down the board* gives the pinboard back, but **the notes are lost** — so the button asks once more. The same
  happens when a block of the wall behind it is removed: the pinboard drops as an item, without its notes.
- Pinboards follow the **sign rule** of the world. Up to 24 hang in one world and 6 in one ship. `/reportsign` flags the
  pinboard next to you too, and `/signwipe` removes pinboards as well as signs.

### Paint tool & block designs
- Craft a **Paint Tool** (`paint_tool`, workshop recipe + the cheap `paint_tool` blueprint). Select it and
  **right-click a placed solid block** — a **64×64 pixel editor** opens, as fine as the game's own block
  textures (same palette and tools as the
  appearance screen: left-click paints, right-click erases, **E** is the eraser swatch, **Fill area** floods,
  **Fill everything** paints the whole canvas at once, **Alt+click** picks up a colour and **Undo** / **Redo**
  walk 32 steps back and forth (`Ctrl+Z` / `Ctrl+Y`); unpainted pixels show the design's paper-white
  canvas, which is what the block will look like). **Apply** paints the
  design onto the block for everyone; **Clear + Apply** removes it. Works on every block form — panels/plates
  on a wall are the natural canvas, but slabs, ramps and plain cubes take a design too (all faces show it).
- **Save & reuse**: the *My designs* column in the editor stores designs **locally** ("Save design") and loads
  them back with one click — across blocks, worlds and servers. Applying a saved design in a new world just
  works; the server keeps one shared copy per world (up to 256 distinct designs).
- **Older designs** were painted at 32×32. They stay exactly as they are — on blocks, in *My designs* and in
  share codes. Opened in the editor they show at 64×64 (each old pixel as a 2×2 square), so you can add finer
  detail; applying one again without changes does not use up another of the 256 slots.
- **Mining a painted block keeps the paint**: the drop carries shape, colour *and* the design, so the item
  re-places with its artwork (it stacks separately from unpainted material). Designs can also be applied to
  the **held stack** directly — see §5 → Hotbar slot actions.
- **Multiplayer**: designs are visible to everyone. If you see something inappropriate, stand next to it and
  type **`/reportpaint`** in chat — the world operator gets the details (`/report Player` stays the separate
  player report). Operators can remove a player's designs everywhere at once with `/paintwipe` (see §Commands).

### Blueprint tool — share whole builds
- Craft a **Blueprint Tool** (`blueprint_tool`, cheap workshop recipe). It shares **whole builds** the way
  forms and paint designs already share: as a **`BBTS1-B-…` code** you can paste into chat, a forum post or
  a message.
- **Copy:** use the tool on a block to mark **corner A**, then on a second block for **corner B** (up to
  **16×16×16**). Name the build in the dialog — the code lands in your **clipboard** and credits you as the
  author.
- **Paste:** with a build code in the clipboard, use the tool on the ground where the build should stand
  and confirm. Blocks are **paid from your inventory** (free in Creative); cells that are occupied,
  protected (someone else's base) or unaffordable are skipped and tallied honestly — nothing is ever forced
  into another player's build. Doors, chests, beacons and other "living" blocks don't travel in a blueprint;
  shapes and dye do (custom forms fall back to plain cubes in a world that doesn't know them).

### Map markers & ping (planet map)
- On the **planet map** (key **M**, see §4 → *World map* for moving and zooming it), click to set a waypoint, then **"Save marker at waypoint"** turns it into a
  **named marker**: label (up to 24 characters, screened), one of **8 icons** (flag, home, ore, danger, water,
  star, heart, question) and one of **6 colours**. **8 markers per world**; each row in the map's marker list
  offers **Navigate** (sets the compass waypoint) and **Delete**.
- Saved markers — yours and the ones allies share — are **teleporter destinations** (#2994; for the suit teleporter
  only on ground you have explored), and markers are kept in the world's own coordinates.
- A marker saved as **"Visible to allies & crew"** appears on the map and compass of every ally / crew mate on
  the **same world** — **also while you are offline**, so the family meeting point does not vanish when you
  log off. The list refreshes on its own the moment an alliance forms or ends or a crew changes. Private
  markers stay yours alone.
- **Ping ("look here!"):** press the **period key (.)** (rebindable — the settings list it as *Period*; pad/touch:
  the Actions list) to drop a **pulsing pin** at your crosshair for ~30 seconds, visible to your allies + crew on
  the world — perfect for "the entrance is HERE". Rate-limited to one every few seconds; pings are never saved.
  (Until v2026.11.23 the ping sat on **C**, which is also a crouch key — every sneak on C pinged. A ping key you
  chose yourself is kept.)
- **VEGA's goal flag:** when VEGA marks the goal of a story task you are stuck on, it shows as a **violet flag**
  labelled with the task (also listed with its distance under *Points of interest*) and on your compass. Only you
  see it, and it goes away by itself once the task is done or skipped.

### Travel & the star map
- Open **Tab → Map**. The system list is grouped: **Current system** at the top (its reachable worlds, plus
  the **Launch into space / Leave space** button), then **Hyperspace** for the other systems. Selecting a
  system you've visited shows its worlds and a small chart of the system on the right — the real layout, like the
  flight chart (**M** in space): the star in the middle, every planet and asteroid on its orbit ring where it really
  is, moons and stations right beside their planet, a belt as one faint band. The world you are on is the bright,
  larger dot; the one you picked has a white ring.
- **System | Hyperspace** above that chart switches to the **whole galaxy** — the same star chart as the flight chart's
  Hyperspace tab, with the same zoom (mouse wheel, drag, **− / + / Centre / All**). Click a star and its system is
  picked, just as in the list: its worlds, their details, your own names and the hyperjump all work from there. The
  view stays as you left it while the menu is open.
- **Landscape** (worlds created since version 2026.12.24): under a planet's type the map says how its land is laid out, so
  you can choose before you fly there. The **landing map** and the scanner's **overview card** name it too.
  - *Calm worlds* (about 3 of 10): **Wide plain** — almost everything flat, one kind of ground, some hills on the horizon.
    **Lone mountains** — a great plain with a single mountain range. **Gentle hills** — long, low hills and few, large regions.
  - *Average worlds* (about half): **Colourful mix** — many regions side by side. **Broad regions** — the same, but every region
    is several times larger. **Scattered patches** — one kind of ground with small patches of others in it.
  - *Exciting worlds* (about 2 of 10): **Two halves** — one half flat, the other wild. **Great mountains** — about half of the
    planet is high mountains. **Torn country** — plains and deep gorges in quick change, with many cliffs and rock arches.
  - Your **start planet** is always an average one. A kind of planet keeps its nature: a highland never becomes a plain, a
    salt flat never a mountain world. Planets of older worlds stay exactly as they are and show no landscape.
- **Set as destination** (a world, station or wreck of the system you are in, but not the one you stand on): plan the
  flight while still in your landed ship. After the launch the radar already shows the way there, and the autopilot
  (**P**, needs an `ai_core_mk2`+) flies you over. Press it again (**✓ Destination — clear**) to drop it.
- **Quick-travel** ("Travel" / "Hyperjump" on a world) is gated by the **Instant Travel** world option
  (Character tab, world admin):
  - **Off (default):** you can only quick-travel to worlds you've already **landed on manually**. To reach a
    new world, **launch into space and fly there**, then land (pick a pad, or fly down yourself). A never-visited star system shows
    only as a single **"Hyperjump to this system"** entry — jumping there drops you into its flight space, and
    you fly to its worlds and land. Once you've been somewhere, quick-travel to it works from then on. Every
    other system keeps its **"Hyperjump to this system"** entry above its worlds, so a system you have jumped
    into but never landed in stays reachable — a locked world in another system offers the same jump in its
    detail pane (#1638).
  - **On:** quick-travel works for any world immediately, except for unvisited planets in another system (which always require landing there first).
- **Travelling from a parked ship plays the whole trip** (#1614): the ship **takes off**, then — for a world in
  another system — the **hyperspace warp** carries you there, and the ship **lands** on the world you picked.
  You don't steer; the controls come back once you stand on the new world. **"Hyperjump to this system"** from a
  parked ship takes off first too, then warps and drops you into the new system **in flight**. A jump you start
  while already flying (system chart, Hyperspace tab) still warps straight away.
- **Every star has its own colour** — blue, white, yellow, orange or red — and so does its light: in flight, through
  the windows of your ship's cabin, and on its worlds, where it tints the sky, the clouds and the whole landscape. The
  star's colour is also the dot on the Hyperspace chart. In a galaxy created since generation 48 most suns are white,
  yellow or orange, and **one red sun and one blue sun** are hidden among the systems the galaxy starts with — never in
  your start system — and now and then a system has another red or blue one. In older galaxies one of every four systems
  shines blue, one orange or red, and two white or yellow. Under a **red** sun a world is a little dimmer and glows red.
- **Close to its sun a world has brighter days, far out darker ones.** The first planet of a system is a little brighter than
  usual, the outer ones are up to a fifth darker, and a moon is as bright as its planet. It never gets darker than on a stormy day, and the
  planet you start on is never darker than usual. Plants, animals and temperature do not care.
- Jumping to **another star system** requires a fitted **`jump_generator`** module — or a **wormhole**, if the
  system has one (§ Mysteries).
- A star system you have **never entered** shows as **"Unknown system"** — its name is part of what you
  discover. A fitted **`radar_array`** module decodes the beacon signals and reveals all system names. When a settler's
  rumour names a system to you, your star map shows that name too; its worlds stay hidden until you go there.
- **The hidden star map** (every new world): the whole galaxy is there from the start, but your star map shows only
  what you have **charted**. At first that is your home system and at least two stars near it. Systems that are not on
  your map cannot be jumped to yet. Your map grows by itself:
  - The **first time you enter a system**, your sensors chart **1 to 4** of the nearest stars you do not have yet
    ("Your sensors charted new star systems").
  - With a **radar array** fitted, **every hyperjump** charts **two more** — also into a system you know.
  - **Scanning a wormhole** charts the system at its other end; flying through takes you there.
  - When **VEGA, a story step, a villager or a mission names a place** in another system, that system goes on your map.
  - A system with a finished **SPS relay** is on everyone's map.
  - **Allies share their map** (see *Alliances*).
  - You never run out: if every star on your map has been visited and some are still hidden, the two nearest appear.
- Older worlds keep the open star map they were created with (every system visible from the start).
- **Your own names** (#2952): you are the explorer, so a **planet or moon you have landed on** and a **star system
  you have been to** can get a name of your own. On **Tab → Map** — or in flight on the chart (**M**) — select it and
  type into **"Your own name — only you see it"**, then **Name it**; an empty field gives it its real name back. Only **you** see the name — on the map, the
  flight chart, the radar, the scanner, the HUD's location line and the loading screen — and the **real name** stays
  in small type beside or under it, so you can still tell a friend where to meet. Your friends keep the real name and
  can give the place a name of their own. Stations keep the name their owner gives them for everyone.
- Your **first landing on a world** records it in the Codex under **Discoveries → Places** and pays
  **+5 knowledge** — exploring the galaxy is itself a way to learn. (Your starting world gets its Places
  entry too, but pays nothing — home isn't a discovery.)
- **Space stations** appear in the world list too (yours show their owner; others show *"Station of …"*).
  Selecting one offers **Board** — but only if you've **docked there at least once** before (just like landing
  gates worlds); a never-visited station shows *"visit it once to unlock"*. Boarding takes you straight inside.

### The frontier — why flying far pays
- Systems far from your home system carry a **"Frontier"** tag on the star map (shown even before you know
  their name — it's the reason to go). Out there worlds generate **richer rare-ore veins** (titanium, cobalt,
  uranium, platinum, tungsten, neodymium, diamond — everything the late blueprints want), roll an **extra
  buried vault and monument**, and structure caches carry a bonus late-game find. Your starter ores (iron,
  copper, …) are the same everywhere — the frontier is the better place to *return to*, never the better
  place to begin.
- **Frontier danger** (Character tab → world rules, world admin, off by default): when switched on, the machines
  out in the frontier hit like the toughest world settings — richness and risk scale together. On
  peaceful/family worlds there are no machines at all, so those stay "richer, never more dangerous". The
  `dangerous` preset ships with it on.
- **Visitors at the base** (Character tab → world rules, world admin, off by default): bandit scouts look at a
  founded base from its edge while the owner is home — never inside, never destructive; see § Bases. Gated
  on the **Bandits** slider (no robbers, no scouts); the `dangerous` preset ships with it on.
- **Friendly visitors** (Character tab → world rules, world admin, **on** by default in every preset): neighbours,
  travelling merchants and lost travellers now and then visit your base while you are home (a neighbour from a far town on your
  monorail line comes by train); see § Bases.
- **Growing galaxy** (older worlds only — new worlds have the hidden star map instead, see "Travel & the star map"):
  a world created with the former Universe size **"Growing"** started at 12 systems, and every time someone
  hyperjumps into one of the current **outermost** systems, deep-space telescopes report a **brand-new system beyond
  it**, up to a generous cap ("the frontier is quiet"). Such worlds keep growing; worlds created with a fixed size
  never change.

### Day/night & weather
- **The world wraps east–west** — the X axis is a longitude, so walking continuously east (or west) brings
  you back to where you started, as if the planet were round. The seam is invisible (terrain, biomes, caves
  and structures line up exactly). North/south wraps too: keep walking north and you come back from the south.
- **Planets from space show polar caps** in their own ground colour — that is where the map of a world that wraps
  both ways meets itself, so nothing streaks into the poles (#3128).
- **Every body has its own size** — asteroids are a quick stroll around, moons small, planets large. In worlds created
  since generation 26 the planets of one system really differ in size (and two worlds differ too), and neighbouring
  planets wear more different sky, plant and water colours; older worlds keep the sizes and colours they always had.
- **Day/night is by location** — because X is a longitude, a planet has a real day/night terminator: one
  player can be in daylight while another, far away, is in night, and one lap around the world is one day.
  The clock still advances. Animals and people keep the hours of the sun above **them**: on the far side of the
  planet the day-active animals are asleep while yours are grazing.
- **Weather comes in episodes** — it swells, holds and fades rather than switching on and off, and every
  world has its own temper: some flip between squalls, others brood under one sky for minutes. Storms
  build through the afternoon, mist gathers around dawn, and a slow wet/dry season rides on top.
- **Four seasons** (#3041/#3042, an idea of Justus): every world with air has **spring, summer, autumn and winter**, each
  lasting **5 days of that planet** (about 40–75 minutes). Each planet is at its own point of the year, so the next world
  may be in a different season. The clock panel names the season beside the day bar (and the weather scanner's reading);
  the weather and a running festival get a row of their own under the bar, and the optional playtime shows the session
  and the world's total on two lines below the panel. Both follow the world's own count: time with the world paused does
  not add to them, and after a restart the total goes on where it stood.
  - **Warmth:** summer is up to **8 °C warmer**, winter up to **8 °C colder** (it changes slowly; spring and autumn lie in
    between) — on a cold world a winter can bring snow and frost on the tops.
  - **Plants:** in **spring** picked plants grow back faster and the **blossoms open** (flowers glow brighter); in
    **autumn** the **leaves turn amber, orange and red** and the grass goes straw-coloured; in **winter** plants grow back
    slowest and look pale.
  - The year keeps running between sessions (the clock is saved), and it pauses with the world.
  - **Every planet has its own kind of year** (#3993–#3996): **four seasons**, only **summer and winter**, a **wet and a
    dry season** (jungles, swamps and savannas often have those), **one season all year** (an ice world in endless winter,
    a lava world in endless summer — plants grow at their normal speed there) or **no seasons**. Your **start planet always
    has all four**. The ship scanner's planet card shows the kind in its **Seasons** row.
  - **North and south:** on some planets — **Earth** among them — the north and the south have **opposite seasons**: when
    it is winter in London it is summer in the far south. Around the **equator** lie the **tropics**: no summer or winter
    there, only the wet and the dry season. The clock panel then shows the half of the planet too ("Winter · S" in the
    south, "Dry season" in the tropics), and the weather scanner says it in full ("Winter (southern hemisphere)"). The
    seasons change gently as you travel north or south — no sudden jump at the equator.
  - The **wet/dry season** is part of the same year now, so the forecast's "wet season" / "dry season" comes back at the
    same point of every year.
- **Weather is per position** — a stormy biome can rain while a neighbouring clear one stays sunny,
  mountain tops sit in cloud and snow while the valley below is clear, and **fronts drift across the
  world**, so you can watch a storm arrive and move on. Weather is hidden in caves/underground — but not silent:
  under any roof (aboard your ship, in a house, in a cave) you still hear the rain, the wind and the thunder,
  muffled and quieter. Admins can override time/weather (see §7).
- **Nights have their own sound** — after dusk a quiet layer that fits the world: crickets where it is green and
  mild, frogs by the water on warm humid nights, a soft wind on cold or barren worlds, a low hum among fungus, soft
  chimes among crystal; lava, ash, poisoned and airless worlds stay silent, and rain or storms take over. A lit
  campfire crackles, and your ship's hatch closes behind you with a soft pressure hiss.
- **Beyond rain and snow** — drizzle, sleet, hail, ground fog and whiteout fog, gales, blizzards,
  heatwaves, and the genuinely alien: **acid rain** on toxic worlds, **ember fall** on volcanic ones,
  **spore blooms** in jungles and swamps (the spores rise from the ground), and **ion storms** and **meteor showers** that even airless
  moons and asteroids get — those used to have no weather at all.
- **Weather has consequences** — corrosive and falling weather drains your suit out in the open, so a
  roof is a real answer; rain waters planted flora so it regrows faster; scanners lose range in blown
  grit and charged air; animals hunker down in violent weather; snow settles on the ground as snow blocks and melts
  again when it warms up (in a place nobody is near, as soon as somebody comes back). No snow block settles **on
  anything a player built**, inside your parked ship or within two blocks of a player, and a parked ship never
  rests on one. Snow does settle in villages, and you may shovel it away there. **A sandstorm leaves small drifts of sand**
  on desert worlds (red ones on Mars): little tongues along the wind, mostly behind rises, rocks, walls and plants. After the
  storm the wind carries them away again within a few minutes; one that holds a block, a torch or a poster stays until it is
  free. You may dig a drift and keep the sand — once, no new one comes
  to a spot you dug. Drifts lie on open natural ground only: never on or right beside what a player built, in a base or a village, on a
  landing pad, or next to you. Rain also wets the open ground (darker, glossy, drying over minutes) and snowfall caps the
  upward faces — see *Atmosphere effects* under §4.
- **…and opportunities** — an **ion storm charges an exposed suit**, a **spore bloom** fattens what you
  harvest. Sometimes the right move is to walk into the bad weather. Craft the **weather scanner** to
  read what is coming before you set out: **right-click** it and the **weather card** on the right (under the
  objectives) shows the weather now, the next three changes with a countdown ("in 4 min: Rain"), the nearest front
  and the season. It stays while the scanner is in your hand and for 20 s after; when the last announced change has
  come, scan again for a fresh reading.
- **Weather from space** — the planets of the flight view are the worlds you land on: their real ground
  (each region's own soil, snow and ice on cold peaks and seas, the world's own water and plant colours) and
  their **live weather**. A storm reads as a dark cloud mass over the region where it rages (lightning flickers in
  it on the planet you are close to), a front as a band of cloud, a blizzard white, acid rain sickly green, ash
  dark; an ion storm makes the atmosphere's rim shimmer. The lit side of a planet is its real day side. And it is
  the **same weather you land in**: every planet keeps its weather running while you fly, it does not start fresh
  when you arrive.
- **Weather on the maps** — the **landing map** shows it per pad (see §3 → *The landing map*), the
  **system chart** (M in flight) and the travel screen's system view show a glyph per planet, and the **planet map**
  (M on foot) has a **weather layer** (☁ button, remembered) with the fronts crossing your area, plus the weather
  where you stand.
- **Multiplayer:** players can be on **different planets / star systems at once**, each with their own ship
  and start point. The star map (Tab → Map) shows where everyone is ("◈ Alice, Bob").

### Plant life
- **Caves grow plants** (worlds created from 2026-09 on, terrain generation 11): the dark **cave cap**, carpets
  of **glow moss** and **glow threads** hanging from the ceiling, and the mushrooms of the surface. Glow moss, glow
  threads and the prism bloom **light up the rock around them** in their own colour — a planted cave is never
  pitch black. Even a barren world or an asteroid may hide them: about every second one does.
- **The prism bloom** glows in every colour — each plant its own. It grows in caves and, rarely, in small
  clusters on the surface: a find worth marking on the map.
- **Cold worlds have plants too:** frost flowers, snow bushes, ice reeds and lichen grow on snow and ice (on a
  tundra, an ice world, a snow-capped mountain) where every other plant gives up — and, on newer worlds, frostberries.
- **Mixed meadows** (worlds created from 2026-10-19 on, terrain generation 28): twelve more wild plants — the
  **redberry bush**, **blossom bush**, **feather bush**, **weeping shrub**, **needle bush**, **frostberry**, **clover**,
  **daisy**, **thistle**, **wild herb**, **foxtail grass** and **lupine** — and a meadow is no longer one kind of plant:
  several species grow side by side, while a glade still has a plant that dominates it. The two berry plants give
  berries (toxic on a world whose species is toxic — scan before you eat), the others plant fiber. Older worlds keep
  the plants they always had.
- **Big plants in the foreground** (worlds created from generation 62 on): many plant groups now have a heart of one to a few
  **big bundles**, up to one and a half blocks tall. You walk through them, and one hit with the bare hand takes a whole bundle:
  - the **crystal cluster** — cut stones at the foot of rocks, on bare rock and on volcanic worlds, a few on the savanna and in
    the deserts. It gives one crystal and takes **ten minutes** to grow back. Dig its ground away and the crystal drops.
  - the **orb plant** — round heads of many little balls, on savannas, swamps, mushroom and alien worlds. It gives a berry
    (toxic where the species is — scan it) and plant fibre, and is back after half a minute.
  - the **thick grass tuft** — on all soft ground. It gives two plant fibre and is back after half a minute.
  - the **ledge vine** — a curtain of thin leafy strands before a rock wall of three blocks and more, on jungle, swamp, sea and
    other wet worlds and now and then on the savanna. Every piece holds on to the block **beside** it: cut one and the others
    stay, dig the wall away and the pieces on it fall. A piece gives one plant fibre and is back after half a minute.
  - the **finger coral** — thick round fingers with pale tips at warm shores, on the sea floor and beside lava. It gives two
    **salt**, is never toxic and takes **ten minutes** to grow back, under water too.
  - the **blossom vine** — a strand of small blossoms under the crown of about every fourth blossom, willow, jungle or umbrella
    tree, more often in the jungle. It gives a berry and plant fibre, is back after two minutes, and counts as a flower for the bees.

  On worlds with glowing plants the crystals, the coral's tips and the blossoms of the vine shine softly at night; they do not light
  the ground around them. Aim at any part of a big plant, its tip too, and you take that plant and not what stands behind it.

  Fewer small plants stand around them, so a meadow gives about as much as before. You can grow all six yourself: see
  "Big plants for your garden" above. In a world made without plants only the
  crystal groups stand. Older worlds stay as they are.
- **Open ground and thickets** (worlds created from generation 62 on): plants, boulders, crystals and dead trees no longer lie evenly
  over the land. They stand together in groups, with open ground between them where you see far. Look for them where they fit:
  **rocks** at the foot of a wall, **crystals** at rock edges and on bare rock, **dense green** along the water. All in all there is as
  much to gather as before; you only walk from one group to the next instead of picking everywhere.
- **Something to walk to** (the same worlds): every few hundred steps one thing stands out — a **lone great tree** on open land, a **tall
  rock** on a hill, or a **crystal group** taller than you, whose crystals you can mine. Open plains have the most of them, high
  mountains the fewest. They make good landmarks for finding your way back.
- The glowing plants' colour (and every other wild plant's) is this world's own; harvested cave plants regrow on
  their rock like any other flora.
- **Every planet's plants have their own shape, too:** the leaves of the trees, the conifers' needles, the palm
  fronds, bushes, plants, tall grass, ferns and flowers each come in several looks (broad or feathery leaves, round or
  spiky bushes, daisies, tulips or poppies …), and each planet grows one of them. On every world, old saves included.
- **Blossoms and berries are colourful:** flowers, berry bushes, orchids, lilies, mushrooms and the other flowering
  plants show their blossoms, berries and caps in a colour of their own, apart from the leaves — and plants of the same
  kind mix two or three colours across a meadow. The grass tufts on the ground take the planet's grass colour.
- **Many more trees** (worlds created from 2026-10-20 on, terrain generation 29): ten new tree shapes — the **birch**
  with its pale bark, the wide **oak**, the slim **column tree**, the flat **umbrella tree** of the savanna, the
  **blossom tree** in pink, white, magenta or violet, the **tree fern**, the fat **bottle tree**, the alien **spiral
  tree**, the round **ball tree** — and the **lantern tree** (see below). A wood is no longer one kind of tree: one kind
  leads, others grow in between, and even trees of one kind differ (crooked trunks, lumpy crowns, twin tops). On one
  planet the kinds wear **different leaves in different colours** (up to three leaf kinds plus the blossoms), and the
  scanner names each leaf kind on its own (edible or toxic is the same for all trees of a world). The
  jungle planet finally has its tall jungle trees, deserts grow palms, saguaros (now a real cactus) and bottle trees
  instead of mostly dead snags, fungal worlds grow mushroom trees and crystal worlds the odd crystal tree. Older worlds
  keep the trees they always had.
- **Trees in groups** (worlds created from generation 62 on): between the great woods the trees stand together in small
  groups with open land in between, so you see much farther; big woods have clearings, long stretches of many lake shores
  are free of trees, and most oases in the desert have a ring of palms round the water. There are as many trees as before,
  and a jungle stays a jungle.
- **Bark and leaves vary on every world** (old saves included): trunks come in several barks (rough, smooth, striped,
  shaggy, plated), the leaves of a planet's trees are picked from a bigger set of shapes, and neighbouring groves differ
  gently in colour instead of every tree being the same copy.
- **Every tree gives you its own wood and leaves** (#2958): the pale trunk of a birch or bottle tree drops a **pale wood
  log**, the second and third leaf kind of a planet drop **leaves (kind 2)** and **leaves (kind 3)**, a blossom tree
  **blossom leaves** — placed again, they look like the tree you cut (a leaf kind takes the look of that kind on the
  planet you place it on). Every recipe that asks for wood takes **any log**: the crafting card lists it as **Logs (any
  kind)** and counts all of them, and your common logs are used up first, so the pale ones you cut to build with stay.
  The same goes for a blueprint's research cost and for a villager who wants firewood.
- **The giant tree is mahogany** (#2968): its trunk has the same **dark red-brown** bark on every planet, and mining it
  gives **two giant mahogany logs** (it used to give two common logs). Place one to **patch a giant trunk seamlessly** —
  same colour, same grain — or build with it: it is a log like any other, so every recipe that asks for wood takes it.
  The common trunk keeps its planet's own bark colour, and the pale birch trunk stays light.
- **Not every planet glows** (terrain generation 29): on about four in ten planets no glowing plant grows on the surface,
  on three in ten you find one glowing kind, on two in ten a few — and one in ten is a **luminous world** full of glowing
  plants, where **lantern trees** hang their glowing golden fruit (always edible, it grows back after two minutes).
  Caves keep their glowing moss and threads on every world. The prism bloom still grows in every cave, but its clusters on
  the surface only on planets that glow.
- **Glowing plants glow at night** (every world): by day their glow is faint, at dusk it rises, at night and in caves it
  is full. Frost flowers no longer glow, and the light a glowing plant throws has the plant's own colour on that planet.

### Creatures
- **Every planet's animals look like their own species:** their hide, their build, a coat pattern in a second colour
  (stripes, spots, rosettes, a giraffe's net, a dalmatian's dots, ladybird dots, a saddle, an eye mask, tail rings,
  socks, a dark back fading toward the belly …), sometimes a different hide on the head or the legs, and every animal of
  a herd a touch lighter or darker than the next, with its spots in other places. Some wear bold marks: black and white
  like a zebra, or warning colours like a wasp. On every world, old saves included.
- **Every planet has its own kind of animals:** on cold worlds most animals wear fur, wool or down, in deserts scales
  and leather, in swamps slimy and scaly skins, on crystal worlds crystal and armour — and every world also has a
  favourite of its own, so two desert worlds still look different. A pet or an animal from the bio lab keeps the look of
  the world it comes from.
- **Glowing animals shine in a pattern:** rows of light spots, freckles, veins, rings, a line along the flanks, patches,
  or glowing fins and crests — best seen at night and in caves.
- **Eyes and horns differ, too:** round eyes, cat slits, goat bars, insect eyes, big cute button eyes and more; horns
  in ivory, bone, black, amber or slate, ridged, grained, twisted or crystal.
- Fauna spawn near players (habitat-gated), with temperaments; hostile creatures show visible attacks.
  Flora regrows when its host block survives. Nothing spawns inside a **sealed room** of a founded base
  (the same airtight rooms the base core supplies with air), no single species fills the whole area, and
  an animal you wall or floor in while it sleeps wakes up and steps clear.
- **Sleeping animals and sneaking** (an idea of Justus). An animal asleep in the off-hours of its day (the *z z z*
  above it) wakes when you walk up to it — within about 4 blocks. **Sneak (crouch) and it sleeps on**, however close you
  come; stand up next to it and it wakes. A friend walking beside you wakes it too. A hit, a shot next to it, a ship's
  jets, a train's horn or fire wake it as before, and the jetpack and a speeder are never quiet. The giants do not care
  about any of this: they follow their own rules, and a guardian giant wakes when you mine its body.
- **Animals and your base.** No ground or cave animal spawns within 24 blocks of a base core. Farther out, wild
  animals stay out of a base's sealed rooms and of a **closed ring of walls** (at least 2 blocks high, closed all
  round at feet level) as far out as you have built around the core — at least 48 blocks, at most 192. **No ground
  animal ever spawns on a floor you built** (any solid block you placed, base or no base — water you poured and plants
  that grew back don't count). That includes the first animals that appear when you load a world or land: the game
  waits a moment until the ground around you has loaded, then places them. A wild animal that gets in
  anyway — through an open gate or a gap, or before a far wall had loaded — **leaves again while nobody is looking
  at it**: one standing on your floor or inside your walled yard or sealed rooms simply isn't there any more when
  you turn back. That includes wild animals in a pen on your base floor: they wander off when nobody looks — tame
  them to keep them. Your pets, bio-lab clones and an animal you are busy with (fighting, feeding, calling with the
  caller, taming it) always stay. Fliers and cave dwellers are not stopped by walls or floors, and fish and other
  water or lava animals are never sent away.
- **Animals and towns.** Villages, towns and the huts out in the wild are the villagers' home, not a pasture: no wild
  ground animal appears on their roofs, in their lanes or within a few blocks of them, and a wild animal walking — or
  hunting you — toward a town turns away at its edge, so a town is safe ground. Birds and other fliers may still cross
  the sky over a town, ruins stay wild, and a cave far under a town keeps its cave life. A wild animal that ends up in a
  town anyway (you lured it in with food, or it was there in an older world) can always walk out again, and after a
  while it quietly leaves when nobody is looking. Your pets follow you into town as everywhere.
- **Every animal moves the way its body says.** Walkers jump one-block ledges (like you) and are stopped by
  two; crawlers (legless, serpentine or many-legged things) haul over one block and never jump; giants
  step but never jump; fliers land to rest and to sleep and take off again when disturbed — a skittish bird
  flushes when you get close; gas sacs and medusae just hover. Everything on the ground falls if you dig
  its floor away. The scan readout names the type ("Walks and jumps", "Crawls", "Flies, perches to rest"…).
  Big animals keep their **whole body** out of walls: a big walker stops with its head in front of a wall (hills and
  stairs are fine), and a sky ray glides up over a roof next to it — or turns away from a high wall — instead of
  pushing its wings in. **Only animals that fly sit on tree crowns**; a land animal never climbs into one, and one
  that got up there drops back to the ground.
  **Air fish and sky rays fly over a hill**, not along its slope: they climb before they reach it and glide down slowly
  behind it. Every flying animal casts a soft **shadow straight below it**, so you can see how high it flies — on some
  worlds the "fish" you see in the air really live there.
- **Animals and water.** Land animals wade through water **one block** deep; deeper water is a wall to them —
  and the kelp, seagrass and coral on a pond's floor count as the pond, so a land animal never walks along a lake
  bed between the plants, and none ever appears on one. Flying animals keep their height above a pond's
  **surface**: they never sink into the water or its floor, and they appear at their flying height over it. Fish
  swim in among the water plants; amphibians go in and out as before.
- **Individuals of a kind vary in size.** Within any one species/type, each plant, tree or animal gets its
  own size (most near the normal size, the occasional runt or giant) — a wood is a mix of saplings and tall
  trees with varying crown widths, a herd has small and large animals. The variation is cosmetic (a creature's
  size doesn't change its health, damage or loot).
- **Big herds and begging animals** (worlds created from terrain generation 12 on): some peaceful land grazers
  live in **herds of six to twelve**, and about a third of the passive herd species have a **nose for food**. Hold
  anything edible in your hand — berries, grain, a ration, cooked meat; nothing poisonous, and the taming baits
  don't count — and a herd within about ten blocks comes **hopping over**, circles you at arm's length and calls
  excitedly; put the food away (or walk off) and they trot away, and after half a minute of getting nothing they
  lose interest for a while. Press **Feed** (**Q**; gamepad: the L3 actions list; touch: the **FEED** button) to
  throw them **one piece**: it lands a few blocks ahead, the herd rushes it, squabbles over it for a few seconds,
  eats it and leaves. You cannot pick a thrown piece up again for ten seconds (after that it is an ordinary drop
  packet). The scan readout marks such a species with **"Comes running for food"**; VEGA explains the trick the
  first time a herd begs from you. A sleeping herd ignores food, a startled one runs like any other, and skittish
  species never beg. Big herds are cheap for the world's animal budget (three herd animals count as one), so a herd
  never crowds out the other species.
- **Favourite food + taming by feeding** (worlds created from terrain generation 16 on): every begging species **loves
  one food** — usually a fruit that grows on that world's trees, otherwise berries. The scan shows it ("Loves:
  Banana") and a herd smells it from a little further away. Throw a herd **its favourite food** with **Feed** (**Q**)
  **twice** and the animal that eats the second piece **stays with you as a companion** — no translator needed (VEGA
  explains it after the first piece). After a favourite snack the herd comes right back for more instead of losing
  interest. The pieces count for the whole herd, whichever animal wins the squabble; other food doesn't count, and
  poisonous food never does (wash a toxic fruit at the **detoxifier** first).
- **Bipeds** (worlds created from terrain generation 16 on): small **upright two-leggers with two arms and a big
  head**, from knee-high to child-high. They are **always peaceful** (some are shy), never alone, and many of them beg:
  they come running with **both arms up** and chatter something that sounds like **"meins, meins!"** If you hurt one,
  **the whole herd runs away** and wants no food for a while. The scan says "Walks upright on two legs".
- **Worms** (worlds created from terrain generation 18 on): knee- to hip-high **legless slitherers** — a head and a
  long chain of links that runs a wave along the body. On these worlds nothing "slithers" on legs any more; a worm is
  slow, lives in a small group, and can be as peaceful or as bitey as any other rolled animal.
- **Spectacle terrain** (worlds created from terrain generation 21 on): the dry rock worlds grow **fields of crossing
  arches** (some fallen, their rubble between the pillars), **table mountains joined by rock bridges** and tables with
  **roofs that reach past their walls**, a second table on top, a tilt or several gates, and **wave rocks** that curl
  over the ground; karst and butte worlds grow **pillar islands** — thin stone towers, alone or in pairs, with
  **balconies** on the way up and a **meadow with a pond and an endless waterfall** on top (climb them with the gloves
  and the rope gun — the data caches lie on the balconies and crowns); karst mountains open in **portals** you can fly
  into and hide **daylight halls** — forests and lakes under a hole in the ground; dry worlds show **bone layers** in
  their cliffs and **skeletons** surfacing from the sand, now and then one with ribs forty blocks tall. Four new
  planet types carry one of these as their whole landscape — **Arch Lands**, **Pillar World**, **Hollow World** and the
  **Ossuary World** — and every galaxy created from now on has each of them at least once, outside the start system.
- **Mini-Michi-Paul** — invented by **Paul and Ben** of the school club: a **knee-high, yellow biped** with a big head
  and two big eyes that lives in herds of ten on the **tropical worlds** (jungle, karst, archipelago, coral sea,
  rainbow sea — worlds created from terrain generation 16 on). It begs for food and **loves bananas**: **two bananas
  tame one**. On those worlds the palms and jungle trees always carry bananas (pick them by hand; if the world's trees
  are poisonous, so are the bananas — Mini-Michi-Paul won't touch them until the detoxifier has washed them).
- **Arachnids** are eight-legged animals as big as a speeder that some worlds roll into their fauna (about every
  third or fourth world has one species). Their heads are boxes or pyramids of several kinds, their eyes come in
  clusters of 2, 4, 6 or 8, and their temper is rolled like any other animal's: many graze or run away, but a
  hunting or territorial arachnid **lies in wait** — it sits perfectly still like a rock until you come within
  about six blocks, then rushes. The **scanner** tells you which kind you are looking at ("Eight-legged", "Lies
  in wait"), and VEGA points out the first one you get near. You bump into its body, your shots land where you
  aim on it, and it can be tamed like any other animal.
- **The Schuppenhund** — invented by **Jafar** of the school club: a **scaly four-legged dog** with upright ears, a
  muzzle full of teeth and three claws on every foot. It lives **alone** and only on the **dry worlds** (desert, savanna,
  salt flats, tablelands, badlands, red desert, dust bowl, sand sea, Arch Lands, Ossuary World — worlds created from
  terrain generation 34 on, and not every one of them). Every world has its own: its colours, its kind of scales and its
  ears differ. It is **very dangerous**: it notices you from about twelve blocks, stalks with its head low and **charges**
  the last few metres, and **every bite takes 10 health** — one bite, one snap of the jaws, then a pause before the next.
  It **barks**. You can still get away: even charging it is a little slower than you walk, and if you **break its line
  of sight** (behind a wall, into a cave or a house) it soon gives up. The **scanner** warns you ("Very dangerous —
  every bite takes 10 health"), and VEGA warns you the first time one comes near. It drops **meat**. Like any animal
  it can be tamed — a tamed Schuppenhund never bites and wags its tail. With **planet enemies off** (the family
  settings) it does not bite at all.
- **The Soundrak** — Justus' ten-metre, light-blue giant of **Soaniri** (*The Sounders' Song*), and **dangerous from the
  start**: when it notices you (about 11 blocks) it **screams — the warning**. Back away and it lets you go; stay close and
  a few seconds later it charges and **strikes: about 12 health every two seconds**, a clear step on your health bar
  (armour softens every strike — the whole obsidian set leaves about 4). It is slow, so you can always walk away, and it
  gives up after a short chase — about four strikes if you just stand there. The scanner says "Dangerous — it screams, then attacks". The *calm disc* and the Resonance
  Blaster calm it; with **planet enemies off** it only screams.
- **The school club animals** — invented by **Jafar** (the Fünfbeinpferd) and **Ben** (the other four) of the school
  club. They live on worlds created from terrain generation 50 on, each on roughly every second world of the kind it
  likes (the Glitzerpferd on far fewer), never on Earth; every world dresses them in its own colours, and their names are
  the same in every language.
  - **Fünfbeinpferd** — a peaceful horse with a mane, a long tail and **five legs** (the fifth in the middle under its
    belly). It grazes in herds on the green, Earth-like worlds. It neighs and snorts.
  - **Glitzerpferd** — a rare horse that **glows and glitters**: golden sparks twinkle around it. It lives alone or in
    pairs on green and flower worlds. Come close **calmly** (don't mine for a while) and it leaves you a **crystal** —
    each Glitzerpferd at most once every five minutes.
  - **Hai-Schwein** — a pig with a pig's snout and **two shark fins** on its back. It lives at the shore and swims in the
    shallows, its fins cutting the water. It **guards its spot**: come closer than about four blocks and it **bites**
    (6 health a bite); walk away and it soon lets you go. With **planet enemies off** it never bites.
  - **Kuh-Alien** — a spotted cow with horns and **antennae with a little ball on each tip**. It grazes in herds; a
    village **pen** of them gives **milk**.
  - **Verrücktes Huhn** — a colourful chicken that is **completely crazy**: it runs zigzags and little circles, sprints
    off for no reason, hops with flapping wings and crows at odd moments. Harmless; a village **pen** of them gives
    **eggs**.
  The **scanner** names what is special ("Walks on five legs", "Glitters …", "Guards its spot …", "Antennae …",
  "Completely crazy …").
- **The Dignarkdinner** — invented by **Ben** of the school club: an upright **blue crystal creature**. Its faceted body
  is also its head, with two small dark eyes, a crown of crystal spikes on top, a crystal plate on each shoulder and arms
  of hanging shards; it glows faintly and its voice rings like glass. It lives alone or in pairs on worlds created from
  terrain generation 53 on — on about three in ten of the cold, mountain, savanna and desert worlds it likes, never on
  Earth and never on a peaceful world (Valuma, Soaniri) — and there are never more than two about at a time. **It is
  hostile:** come close and it attacks (5 health a hit). But it is **slower than you walk**, so walking away is enough.
  With **planet enemies off** it never attacks. Defeat it and it leaves **2 diamonds**. Its name is the same in every
  language, and the **scanner** says what it is ("Made of crystal — it attacks, but it is slow …").

### Giants (the colossus, the sandworm, the leviathan and the sky giant)
- **A colossus** is a 40–60 block tall four-legged giant. It only lives on **very flat, very light worlds** (the lighter
  moons of plains, downs and dune types) and even there only on one world in three. Every colossus is different:
  peaceful ones migrate and graze on treetops, shy ones walk away, territorial ones fight back when hit, aggressive
  ones stalk you. Before it stomps, a **dark ring** marks the spot — get out of it, or get under a roof or into a
  cave: a stomp never reaches inside. You bump into its legs; you can fight it (it takes a long time — bring friends).
- **A sandworm** lives only on **sand-sea worlds** — a planet class (new worlds) where half the surface is a sea of deep
  sand between rock islands, mountains, canyons, lava and water. It hears you through the sand: walking, mining,
  drilling, blasting, a hard landing, a speeder. **Sneaking** (crouching) barely makes a sound, and **rock, a landing pad
  or a floor you built are silent** — only the sand of the sand sea carries a step (VEGA tells you so the first time you
  land on a sand-sea world; the worm is out there from the start, hidden under the dunes until it hears you). When it
  comes, the sand ripples and rumbles and VEGA warns you: get onto rock. It breaches in an arc, or rears up as a tower and strikes the spot it heard.
  You can only hit it while it is above the sand.
- **Thumper** (workshop recipe): place it on sand-sea ground and it pounds the ground every two seconds for a minute
  and a half — the worm comes for it and swallows it. Use it to lure the worm away from you or to watch it. On rock
  nothing hears it; mine it back to switch it off.
- **Worms hunt animals** (new worlds since generation 17, and every Ignivermis of Arena Nigra): the animals walking the sea
  sand shake it like you do, so a herd on the dunes brings the worm — and whatever stands where it breaches or strikes is
  **swallowed**; a piece or two of **meat** is left on the sand. Companions and pets are never eaten. On an older sand-sea
  world the worm keeps its old manners.
- **Sound devices as lures:** a Crystal-Net **chime** or **horn** standing on sea sand shakes it once each time it sounds,
  and an **alarm siren** keeps shaking it every two seconds while it wails — wire one to a switch, a sensor or a clock and
  the worm comes to it (or stays away from you). On rock they are as silent to the worm as everything else.
- **A leviathan** (new worlds since generation 18, Justus' idea) is the sea's giant — the largest form of water life, a
  60–120 block body with fins, a fluke and two jaws — and lives under the **deep sea of a warm, living water world** (oceans,
  coral seas, archipelagos, river lowlands: plenty of water, not frozen over, at least a few percent of the world at least
  twelve blocks deep). It does everything the sandworm does, in water: it hears **swimmers, boats and the fish** through the
  water (a step on a pier, a raft or the shore is silent, and so is mining), a **wake** rolls toward you and VEGA warns you,
  then it **breaches** in an arc or rears up and **strikes** the spot — a boat under its head takes heavy **hull damage** (a
  parked one too; a hover speeder out on the water counts as a boat), whoever is on it is hurt, and every fish in reach is **swallowed**, leaving a little meat. You can only
  hit it while it is above the water. Get to the shore, or hold still.
- **A sky giant** (new galaxies since generation 18, Justus' idea) drifts over every **gas giant**: a sailer 40–80 blocks
  long — a row of tall sails along its back, glide fins, a fluke — that circles slowly between the islands 40–70 blocks
  over the gas, wandering to a new spot every couple of minutes, and calls now and then. It is **passive**: it never lands,
  never strikes and eats nobody — a spectacle. You can still fight it (it is always in the open; hit it anywhere along the
  body); a hit only makes it climb out of reach for a while.
- **Riding a giant.** Land on a giant's back — from a jetpack, a glider or a cliff — and it **carries you along**: you
  move and turn with it and can walk around on it. The **sky giant**, the **leviathan** and the **sandworm** let you
  stay as long as you like (when a sandworm or a leviathan dives, you drop off — a leviathan into the sea, a sandworm
  onto the sand). The **colossus**, the **arachnids** and the **Soundrak** do not put up with you: after a few
  seconds they shake you off with a jolt. Jumping or walking off a moving giant keeps most of its speed for a moment;
  a fall from high up hurts as anywhere. (Other players may see you slide a little on the giant — that is only how
  they see it.) All giants move smoothly now, however far away they are.
- A defeated giant is gone for a few in-game days, then another one comes. None of them ever changes a block.

### Taming creatures (companions)
- Craft a **Creature Translator** (`creature_translator`, workshop recipe + blueprint) and some **bait** — all three
  are **crafted by hand** in the Tab menu: **Meat Bait** from creature meat, **Forage Bait** from plant fibre and
  berries, **Nectar Lure** from berries and salt. Select the translator and **right-click** a wild creature to start
  a **taming ritual**.
- A HUD panel shows the creature's **mood** and what it **wants now** — offer the bait it craves, **calm** it,
  **approach** slowly, or **give it space**. When it is hungry, the panel names the exact bait and how to make it.
  Each correct response builds **trust**; reach the threshold and it becomes your **companion** and is named. A first
  tame of a species also grants **research knowledge**.
- **Answering:** while the ritual runs the mouse cursor is free and you stand still. Click a button, or press
  **1** (offer bait), **2** (calm), **3** (approach), **4** (give space) — the keys are printed on the buttons — and
  **Esc** stops the ritual. With a **gamepad**, the stick moves between the buttons, **A** answers, **B** stops; on a
  **touch screen**, tap the buttons. **Tab** still opens the menu (for example to craft the bait the creature wants);
  the panel steps aside and comes back when the menu closes.
- **Raw food works a little:** without the crafted bait, a meat-eater also takes **raw creature meat**, and a forager
  or nectar-lover takes **berries or raw fruit** (never the toxic kind). Raw food only counts half — the first bite
  takes the edge off, it stays hungry, and a **second bite** completes the step that one crafted bait completes on its
  own. Crafted bait is always used first when you carry it.
- **Harder creatures are harder to tame:** skittish animals **bolt** at the first wrong move, territorial and
  aggressive ones turn on you; placid grazers forgive mistakes. Exotic (cave/lava/flying), glowing and oversized
  creatures need more steps — and two animals of the same kind can behave differently.
- A companion **lives on the world you tamed it on**: it follows you there (friendly green-cyan tint + a floating
  name), re-appears whenever you return, and is hidden elsewhere. Manage them in the **Creatures** menu tab
  (rename, **feed**, release — each with a **bond bar**). Companions are peaceful and can't be hurt — nobody can
  attack one, yours or anyone else's (a tamer's pet included).
- **Naming** (#3034): right after a tame a small window asks for the new companion's name (Enter keeps what you typed,
  Esc the name it already has). Names are checked like every name other players can see.
- **Name tag** (#3035, an idea of Justus; hand recipe: 1 polymer + 1 crystal): hold it and use it with the **right mouse
  button** on one of **your** companions, type a name, and the tag is used up — from then on the name floats above the
  animal as a **hologram** (cyan, softly flickering, over a small projector ring), for good. A wild animal cannot wear
  one — tame it first. A companion that already wears a tag is simply renamed; the floating names hide while a scene
  hides the HUD.
- **Feed & bond:** every companion has a **bond** (0–100; a fresh tame starts around 40–60). **Feed** it from the
  Creatures tab — any bait (forage, meat or nectar) will do, one meal a minute, **+5 bond** each. Feeding
  happens **in person**: the animal has to be on your world within about six blocks of you, otherwise the
  Feed button is greyed out — and the
  number buys three things: at **50** it **fetches from a wider circle** (half again as far), at **70**
  **robbers keep away** from you while it is at your side, and at **90** it has **a nose for the place** and
  will occasionally point out a landmark (it knows the big things — the crashed wreck — not the secrets the
  villagers keep for friends). A pet you do not feed loses **one point a day**, but **never below 40**: a
  holiday costs the perks, never the friendship.
- **What a companion does for you:** it **fetches** — any dropped packet it can reach (about three times your own
  pickup reach) pours straight into *your* inventory while you are nearby; it **growls** when a hostile machine,
  bandit or aggressive animal has line of sight to it (a toast plus an amber **"!"** nameplate for a few seconds,
  at most once every 30 s) and a robber walking up to you **stops at the animal** for a few seconds; once its
  **bond is high** (≥ 70) a companion at your side keeps robbers from picking you at all — wander off from it and
  hold-ups are possible again; and every **ten minutes** a present companion **drops a little of what its kind
  gives** (the species' drop item) at its feet — auto-picked, and a **penned** pet stockpiles it for your next visit.
- **Energy fence pens**: craft **energy fence** elements (`energy_fence`, workshop, no blueprint — 2 metal
  panels + 2 cable → 4) and ring in a pen: no creature — wild, tamed or hostile machine — can cross the
  humming fence, so animals stay home and fiends stay out. The fence works **block by block** — there is no field
  between two elements — so the ring must be **gapless, edge to edge**: any gap lets animals out, and so can a corner
  where two elements only touch diagonally (a 10 × 10 pen takes 36 elements). **One block high is enough** (it guards
  the air above too, see below), and the fence **needs no power**. Placed side by side, the blocks join into one fence —
  metal rails along the top and bottom and glowing energy beams running from block to block, with gaps you can
  see through (but nothing can pass). Add an **energy fence gate** (`energy_gate`,
  workshop — 2 metal panels + 1 energy cell + 1 circuit board; it was called *energy gate* before) as the entrance: you and
  settlement folk walk straight through its membrane while fauna bounce off; there is nothing to open or close. It belongs
  into a fence: for a **house** take the **sliding door** or the **energy door**.
  **Your own penned pet stays in its pen** when you walk away: a companion more than 24 blocks behind is normally
  brought back to your side, but not while an energy fence (or a closed gate) stands between it and you.
  **The fence guards the air above it too** (#3148): a flying creature cannot cross a fence line either, up to the
  highest a flier hovers (about 12 blocks over the ground; a roof between the fence and the flier ends the guard). Over a
  closed yard of a base that uses energy fences no wild fliers spawn, and a wild flier found inside one — penned in when
  you closed the ring — flies off while nobody is looking. A closed gate counts as part of the ring; one a conduit holds
  open is a gap. A base without any energy fence keeps its yards free for fliers, as before.
- **The Bodyguard Guardian, your friendly robot** (#3295, an idea of Justus): the **robot core** from the finale's reward crate plus
  **8 titanium ore** make a **Bodyguard Guardian** at the **workshop**. Hold it and use it with the **right mouse button** on
  open ground and it switches on beside you — the Guardian's hunter, but good: where the enemy's lights are red, yours
  are **light blue**, and it has round tool hands instead of blades. You can have **one** robot; it cannot be switched on
  in space, on a station or inside a ship (the item stays in your backpack). It is a companion like a tamed animal
  (nameplate, rename and name tag, fetching, keeping robbers away), with a few differences:
  - It **follows you to every world**, not only the one it was built on (never onto a space station).
  - Its **bond is always full** — it never needs feeding (the Feed button stays grey) — and it cannot be scanned or
    bio-sampled: it is a machine, not an animal.
  - It **helps you fight**, gently: it shoots at hostile machines and wild beasts, and at robbers once they fight — never
    at players, villagers, traders or other companions, and it waits while a robber is still talking. On a Creative or
    Peaceful world it never shoots.
  - In a fight it started it can be **knocked out**: the enemy it is shooting at hurts it while close. After ten seconds
    without a fight it is whole again. At zero it breaks apart in sparks — but nothing is lost: a crate that only you can
    open appears where it fell (or in front of you, like the reward crate) with the **robot core and the titanium ore**;
    one craft at the workshop builds it again.
  - **Switch off** in the Creatures tab (where animals have *Release*) folds it back into the item — make sure there is a
    free slot in your backpack.
  - **Talk with it** (#3405–#3408, an idea of Justus): look at your robot and press **E** ("Talk to Robo"). A small
    conversation opens, like with the people in villages — the robot's **name** (the one you gave it) in its light blue,
    a greeting and four answers to pick (click, or the keys **1**–**4**):
    - **How are you?** — it tells you how it feels right now: after a fight, when you are hurt, with the weapon or jetpack
      you gave it, at night, in a storm, on a cold, hot, poisonous or windy world, out on an airless asteroid, or when your
      animals are around.
    - **Tell me something!** — it tells you about itself: it is sorry for what the old machine network did to the SPS,
      misses its brothers (the scan drones, guardian robots, tank spiders and hunters), and much more. What it was long ago
      comes first. You hear every story once before any comes again.
    - **Ask me something!** — the robot asks **you** a question ("What is a song?", "May I stay with you?" …) and you pick
      one of three answers. It reacts to your answer and **remembers it**: later it talks about what you told it. After all
      six questions it tells you which answer it keeps thinking about.
    - **Wait here!** / **Follow me!** — it stays on its spot (until you say "Follow me!", or you travel to another world)
      or follows you again.

    Each answer ends the conversation; press **E** again for the next one. While you talk it stands still; walk away and
    the conversation closes. Now and then it also says something **by itself** in VEGA's panel — while it follows you on
    foot nearby and nobody is fighting, at most every 10–20 minutes, sometimes VEGA asks it a question and it answers. Those
    lines are muted together with VEGA's hints (Settings). Another player's robot only talks to its owner. When your robot
    does not answer, a short message says why: it is knocked out, you are too far away, or it is not listening right now.
  - **Gear for your robot** (#3398/#3399, an idea of Justus): hold a **weapon** (a pistol, blaster, rifle, sword, knife, club,
    spear, fight gloves or the energy bow) or a **jetpack** in your hand, look at your robot and press **E** ("Give Laser pistol to Robo").
    It carries **one weapon and one jetpack**; giving a second weapon swaps it, and the old one comes back into your
    backpack. **No armour** — the robot doesn't wear any.
    - With a **weapon** it fights with it: each shot does 60 % of the weapon's damage (never less than before; a weapon with a long pause, like a
      rifle, counts for one second of it), it reaches
      as far as the weapon (4 to 20 blocks — with a sword, a knife or gloves it only hits what stands close) and its shots
      glow in the weapon's colour. You see the weapon in its hand. (The robot does not draw the **energy bow**: every shot
      of its counts as a full draw.)
    - With a **jetpack** it follows you **up**: when you stand on a cliff, a roof or a tower, or fly with your own jetpack,
      it flies up beside you (with a flame under the pack) and lands when you stand again. It never flies through walls or
      into a parked ship. No fuel needed.
    - **Take it back** in the Creatures tab: under the robot you see its gear with a **Take back** button (keep a backpack
      slot free). Switching the robot off returns its gear together with the robot, and the crate of a knocked-out robot
      holds it too — nothing you give it is ever lost.
- **Rudolpho, the alien reindeer** (#3322, an idea of the school club): door 24 of the **Advent calendar** holds the
  **star bell**. Use it with the **right mouse button** on open ground and Rudolpho trots up with a soft jingle — a reindeer
  from far away, with **two pairs of eyes**, branching antlers with softly glowing tips and a **red lantern nose** that
  lights the way around him in **dark caves and at night**. Like the robot he **follows you to every world** (never into
  space, a station or a ship's inside), his **bond is always full** (he lives on starlight and never needs feeding) and he
  cannot be bio-sampled; unlike the robot he **never fights**. You can have one Rudolpho; he does not count towards your
  six pets. **Send home** in the Creatures tab turns him back into the star bell (keep a backpack slot free).
- **Who follows you** (#3344): in the Creatures tab every companion has a switch — **Follows me**, **Stays home** or
  **On board** — and **Take all** / **Leave all** change everyone at once. A pet that stays home lives at its **home
  spot** (where you tamed it, or wherever you press **Set home here** while it is with you on its own world, on foot) and
  potters about within a few blocks; you still find it there whenever you are on its world. Companions that travel from
  world to world — the robot, Rudolpho, the Soundi — wait **on board** instead and come back with one click. Only
  companions that **follow** fetch things, growl at danger, keep robbers and the machines off you and scout; a pet at home
  still drops its little gifts. Nothing changes for your old pets until you switch them: they all keep following.
- **The Soundi** (#3361, from *The Sounders' Song*): the little singer you win in the story's sing duel travels with you
  to every world, outside your six pets, with a full bond. You give it its name (the game suggests **Muffin**). It sings
  now and then. *Release* sends it on board — you never lose it.
- **Duel taming** (#3365): a few proud creatures — the **wild Soundis** of Soaniri — cannot be talked round. Use the
  **creature translator** on one and it challenges you to a **duel**: only that one fights you, and it **gives up** long
  before it is hurt — it never dies — and becomes your pet. Walking away (about 24 blocks), leaving
  the world or fainting ends the duel; try again any time. Hit such a creature **inside its pack** outside a duel and the
  whole pack defends it for about 20 seconds, then calms down.
- **A Soundi you won travels with you** (#4025): a wild Soundi won in a duel comes along to **every world** while it
  follows you — after a landing it steps out beside you (never in space, on a station or inside your ship). The Creatures
  tab says **travels with you** next to its home world. Switch it to **Stays home** and it goes back to its home world
  (where you won it) and waits for you there. Unlike the story Soundi it is a real pet: feed it, and it **counts towards
  your six pets — on every world**, because it can be on every world. If one of your worlds already has six pets, a new
  Soundi stays on the world where you won it for now (the game tells you); release a pet and it comes along. Soundis you
  won before this update come along too, the next time you join.
- **Soundelings and light** (#3366): the small fluff balls of Soaniri love light and fear the dark. By day, hold a torch,
  lantern or other light block and press **Feed** (Q) next to one — it coos, carries the light off and places it in a dark
  spot nearby (never inside someone else's base). At night they curl up into a ball; by day in the dark they hide until a
  light is near.

### The bio lab (samples, preparations, changed gear, breeding)
Every plant, every animal and every ore vein carries something of its own — and it depends on **where and how it
lives**. What survives beside a lava lake tends to protect from heat, what climbs tends to help you climb, what
lives in water tends to help you breathe. The bio lab lets you find out, and use it. There are **no recipes** to
look up: what a mix does follows from what goes in, and the same things always give the same result.

- **Samples.** Whenever you harvest a plant, fell a tree, mine ore, crystal, salt or sulfur, or defeat an animal,
  you get what you always got — **plus one sample** of that species (for ore: of that world's deposit; always from
  the first block, afterwards from about one block in eight). Samples go into your **sample case**, a separate
  compartment of the inventory (24 kinds, 20 of each), so they never clutter your backpack. A block you placed
  yourself gives no sample. If the case is full the harvest still works — you just get no sample. To make room,
  **throw a kind away**: *Inventory → Samples*, pick the sample, **Throw away** (click twice — the second click
  confirms), or the same button on the bio lab's *Analyse* page. Every sample of that kind goes; what you learned
  about it stays in the Codex.
- **Keeping the overview.** The sample case lists **plants, animals and deposits** under their own headings — the
  ones you have not analysed yet first, then by effect. Every row shows what an analysed sample holds (an effect
  like *Speed II* behind its icon, a deposit its traits as small chips with their levels) or *Not analysed*. Above the list sit the
  **filters**: one chip per kind (*All · Plants · Animals · Deposits*, with how many each holds) and the **Effect**
  button, which steps through the five **effect families** — *Movement* (speed, jump, feather fall, grip),
  *Protection & healing* (shield, regeneration, heat, cold and toxin ward), *Strength & work* (strength, mining,
  reflex, gathering), *Survival* (breath, satiety, energy), *Senses* (night sight, perception, stealth) — and
  *Not analysed*. The filter is the same in the bio lab and on *Inventory → Samples* and lasts until you quit the
  game. On the lab's *Change* page the case shows only deposits (nothing else changes a tool) and marks the ones
  that would change the chosen piece with **✓ works**.
- **Reading the symbols.** Everything the lab knows has a symbol beside its words, and the symbols follow three
  rules. **The icon is the thing**: a shoe is speed, a flame is heat, a feather is light or soft landing — the same
  icon returns wherever the same idea returns. **The colour is the family**: an effect is drawn in the colour of its
  family — *Movement* blue, *Protection & healing* red, *Strength & work* yellow, *Survival* green, *Senses*
  violet — so a preparation in the hotbar takes its family's colour and carries its effect's icon as a small
  **badge** in the corner. **Amber is a catch**: a side effect wears the icon of the effect it undoes, in amber
  with down marks (*Hungry* is the bowl of *Satiety*, *Sluggish* the shoe of *Speed*). A material trait sits on a
  **hexagon** with one dot per level; a strength shows as a **bar** of five segments — one per tier I to V, each
  filling in three steps and coloured like its rarity — so two samples of the same tier can still be told apart.
- **The sampler** (`bio_sampler`, workshop, comes with the bio lab blueprint): a **right-click** gadget that takes
  a sample from a **living** animal without hurting it — 6 blocks reach, 64 for a giant. A hostile animal
  must be held in stasis first — except a giant, which cannot be frozen: there the long reach is the hurdle.
  The same animal gives a sample only every five minutes. A **companion** also
  brings a sample of its species along with its regular gift.
- **The bio lab block** (`bio_lab`, workshop; blueprint **Bio Lab** — a starting blueprint, no other one needed).
  Place it on the ground, in your base or on your own station. **One lab is enough**: stand within 3 blocks of it
  and use **Interact** on it.
- **The bio lab aboard** (`bio_lab` ship module, built in the **Ship tab** with the same Bio Lab blueprint): with the
  module fitted, **Interact at your ship's workshop station** asks *Workshop or Bio lab?* (E keeps crafting one key
  press away) — in the parked ship and in its interior while it floats in space. It never works from the pilot seat,
  on a spacewalk or in somebody else's ship, and heat- or cold-sensitive effects feel the cabin air there. A lab
  **block** built into a ship stays decoration; VEGA says so once and names the module. The lab has four pages:
  - **Analyse.** Uses up one sample (in Sandbox nothing is used up, but a sample of the species must still be in
    your case) and shows what the species carries: its **substance** with one **effect**, a
    **strength** in five tiers from I to V (the bar beside it shows the three steps inside a tier), a **rarity**
    (common → legendary), how long it lasts, whether it has a **catch**
    (a side effect), whether it is **toxic** and whether it is **heat- or cold-sensitive**. The card also says what
    the lab works with later: **why** the species carries this effect (*Fits how it lives: lives by lava · hot
    place*), which **substance group** it belongs to (its mark), what it is **made of** and the form a mix of it is
    steadiest in (*Made of: Juice — steadiest as: Injector*), and under a catch or a weather weakness the
    **stabiliser that takes it away** (*Stabiliser against it: Heat-proof*). The first analysis of a
    species pays **knowledge**. Until then the scanner only says "substance: unknown". For a mineral sample you see
    the material's **fixed traits** (copper conducts on every world) and the **origin values** of this world's
    deposit: its purity and what is a little stronger, weaker or extra here.
  - **Mix.** Put in a sample and get a **preparation**. A plain extract needs nothing else. With the
    **Synthesis** blueprint you add up to three more things:
    - a **carrier**, which decides the form: water → **injector** (full strength, short), plant fibre, polymer or alien slime →
      **gel** (weak, lasts very long), berries, grain or fruit → **bar** (half strength, long, and it feeds you),
      salt → **capsule** (in between), oil or lubricant → **coating** (not for you — for your tools, see below);
    - a **stabiliser** — a mineral sample or any ingot: it steadies the mix, and the *right* material takes the
      catch away for a bit of strength (the lab shows which trait it wants);
    - a **second sample** that reacts with the first: it can **amplify** it, **weaken** it, **add its own effect**
      as a second one, or **turn** the effect into a related one. Which groups do what to each other is the same in
      every world — once you know that group A amplifies group B, that holds forever. With two analysed samples
      in the slots the page shows their two **group marks** and, if you have ever mixed those two groups, what they
      do to each other — also for two species you never mixed with each other. The exact result stays an experiment.

    The lab shows the **stability** of a mix. A shaky mix can **fail**: everything you put in is gone and you get
    nothing — but your handbook remembers it, and a mix you have tried once is shown with its result *before* you
    mix it again. Toxic samples make a mix shaky. With a **detoxifier** within 3 blocks of you and one carbon the
    lab **washes** them as part of the mix, and it says beforehand which it will do. A washed and an unwashed
    mix of the same things are two different experiments with two handbook entries.
  - **Change** — this is where you **improve** tools and gear (the Codex article *Improving Items* explains it step
    by step). With the **Lab Tuning** blueprint (right after Bio Lab; VEGA announces the tab once it is researched):
    put in a **drill, a weapon or a piece of suit gear**, a **material** (needed: a mineral sample, an ore, an ingot,
    steel, a crystal …) and optionally a **coating** (the slot reads *None — optional*). Once a piece is chosen, the
    lab lists the materials you carry that **work on it**; a material that changes nothing says so, and VEGA explains
    once what kind of material works. If your backpack holds nothing changeable but you **wear** a changeable piece,
    the tab says to take it off first. The material's traits decide *what* changes — hard
    makes a drill hit harder or armour tougher, conductive saves energy, light speeds a tool up, magnetic adds
    reach or grip (reach only on guns: a blade's swing reach is fixed, so the lab offers it no Range) — and the
    purity of the deposit and the coating decide *how much*. A big change always has a
    **price**: the tool gets a bit slower or hungrier, gear gets a bit heavier (unless the material is light). The
    lab never changes a tool's **tier** or its mining radius. Nothing wears off; you can change the item again or
    **wash it off** for free. A changed item carries "changed" in its name and shows its new values in the tooltip.
    The item must lie as a single item in your **backpack**: take a suit piece off first and put it back on
    afterwards.
  - **Reactions.** The chart of the eight substance groups against each other. A cell shows what two groups do to
    each other — amplify, weaken, add a second effect, turn into another effect, or nothing — once you have mixed
    two analysed samples of those groups; before that it shows a question mark. The count above it says how many
    of the 36 pairs you have found. The same chart stands in the Codex, above your tried mixes.
- **Taking a preparation.** Like food: hold it and **right-click**, pick **Take** in the hotbar slot actions, or
  press **Take** on its card in the inventory. Every running effect is listed in the vitals panel under your bars
  with its icon, its strength, the time it has left and its catch; a shield shows as "+n Shield" behind your health. You can
  run **three effects at once**; taking the same effect again refreshes it, and a weaker one is refused (and not
  used up). A refresh never shortens what is running: an equally strong one keeps the longer of the two remaining
  times; a stronger one starts its own. A preparation with a **second effect** starts it only when there is room
  for it — if not, a message says so and the main effect still starts. A Mining preparation also counts
  on asteroids and derelicts. In a list a preparation reads like "Injector · Speed III". The effects:

  | Effect | What it does (at most) |
  |---|---|
  | Speed · Jump | walk up to 25 % faster · jump up to 40 % higher |
  | Feather Fall · Grip | fall protection · tire more slowly when climbing — both join your boots and gloves |
  | Shield | up to 30 extra points that take a hit before your health does |
  | Regeneration · Energy | heals up to 1.5 health per second · recharges the suit |
  | Strength · Mining · Reflex | up to 30 % more melee damage · up to 30 % faster digging (less time between two hits) · up to 25 % shorter cooldowns |
  | Breath · Satiety | up to 40 % less oxygen · food use |
  | Heat Ward · Cold Ward · Toxin Ward | protection that joins your suit's insulation and corrosion resistance |
  | Night Sight · Perception | the world around you looks like day (the sky too; the moon and the stars stay, and only you see it) · living things are marked through walls |
  | Stealth | hostile creatures ignore you — a minute at most |
  | Gathering | plants you harvest give one or two extra |

  Effects never go past what the suit formulas allow — a preparation helps a lot early on and a little on top of
  the best gear. A **catch** is always mild: more hunger or oxygen use, a little slower, a lower jump, slower
  healing or cooldowns — never damage. A heat-sensitive effect runs out twice as fast above 40 °C, a
  cold-sensitive one below −5 °C — judged by the air you are really in: aboard your ship or a station that is a
  comfortable 22 °C, outdoors the real temperature, in every game mode.
- **Your handbook** is in the Codex: the chapters **Substances** (every species you analysed, grouped by effect
  family, each behind its effect's icon), **Compounds** (the reaction chart and every
  mix you tried, also the failed ones) and **Materials** (every deposit you analysed and every item you changed).
  In the lab, the sample case is on the left; a click on a sample puts it into the fitting slot of the open page.
- **In Sandbox** nothing is used up and no blueprint is needed — but samples still have to be collected: the
  *All items* page offers no samples, seedlings or preparations, because those only exist with a species or a
  substance in them.
- **Rarity is found, not rolled.** Common worlds and easy animals give common substances (strength I–III). The
  strong ones live where it is hard to get: rare planet types, caves, lava, dangerous animals, giants (always
  legendary). So travel pays — the best heat ward is not in your back garden.
- **Cloning from samples** (clone tank, see § Crystal Net). The tank's list also offers every **animal sample**
  in your sample case, marked "(sample)" — so you can grow an animal **on another world** than the one it comes
  from, also on an airless moon or an asteroid. The list follows your sample case by itself. It costs one
  sample and two matter dust instead of bait (nothing in Sandbox). A water animal needs a block of water within
  8 blocks of the tank, a lava animal lava. Hostile animals and giants are never grown. A world holds at most 16
  clones (six per player, as before). When you come back to a world, every clone stands beside its tank as the
  species it was grown as; a clone that was defeated or tamed does not come back. A tank that was still growing
  when you left starts its minute over.
- **Crossing** (blueprint **Crossing**, needs the clone tank). Pick a **partner** in the tank's menu: two
  animal species become a **new species** — the body of one parent, the colours and ornaments of the other, size
  and speed in between, and now and then a trait neither parent had. The same two parents always give the same
  child. A cross is never hostile. It costs one sample of each parent and four matter dust; you get the animal
  **and a sample of the new species**, so you can clone it, analyse it and cross it again (up to three generations).
  The child's substance comes from one parent and is usually about as strong as the stronger one — a little
  stronger when the parents come from **different worlds**. The animals from the school club cross like any other.
  If your sample case has no room for the new species when the tank is done, the tank **waits** with its light
  on and tells you once — make room and the result comes out.
- **Breeding plants.** Two **plant samples** in the tank give a new plant species with a **new form** — the stem of
  one parent, the crown of the other, its own colour, sometimes glowing. You get two samples of it. At the bio lab
  the **Analyse** page turns any plant sample into a **seedling**. Plant it on any natural plant ground, on a
  **hydro tray** or in a **flower pot** — on any world whose air is neither toxic nor corrosive, in your base or on
  a station;
  tainted ground does not work. A harvested bred plant grows back after a minute and a half and gives its sample
  again. A world holds up to 256 bred plants.

### Bionics and cyberware (body parts)

Late in the game you can improve **your own body**. A body part makes something you can already do a little better — it
adds no new ability and no new key. **Bionic** parts are grown from cells, **cyberware** is built from chips.

- **Where:** Inventory → **Body**. The tab appears once you have researched the **clone tank** or own a body part. It shows your figure
  and six places: **eyes, breathing, nerves, skin, muscles, legs**. Each place takes **one** part.
- **Changing parts** works next to a **heal tank**, in a city's **implant shop**, or aboard your own ship when it has a **medbay**. The line at the top
  of the page says whether you can change parts right now; anywhere else you can look. In Sandbox and Creative it works
  everywhere. Click a place, pick a part and press the one button: *Install*, *Swap*, *Remove*, *To the recipe* or
  *To the blueprint*. Before you press it you see every value **now → after**.
- **Nothing is lost.** Swapping and removing are free, and the old part goes back to your backpack. Installed parts stay
  with you when you die.

| Place | Part | Tier I | Tier II |
|---|---|---|---|
| Eyes | **Night Eyes** | the dark looks like dusk (35 %) | 60 % |
| Eyes | **Eagle Eyes** | you find places from 40 % further away; binoculars up to 8×; a worn radar scanner reaches 80 m | 75 % further; 10×; 96 m |
| Breathing | **Hyper Lung** | 25 % less oxygen used | 40 % less |
| Breathing | **Toxin Filter** | 30 % less damage from corrosive air, toxic water and poisonous food | 50 % less |
| Nerves | **Reflex Booster** | fists and every weapon with a pause between two hits or shots are ready 10 % sooner | 15 % sooner |
| Skin | **Heat Skin** or **Cold Skin** | 30 % less of the heat *or* the cold your suit lets through | **Climate Skin**: 45 % less of both |
| Muscles | **Synthetic Muscles** | 15 % stronger hits, 10 % faster digging (less time between two hits on a block) | 25 %, 20 % |
| Legs | **Cyber Legs** | sprinting and climbing tire you later: your stamina lasts 40 % longer (you do not run faster) | 80 % longer |

- **Body parts always work.** There is nothing to switch on. Eagle Eyes, for example, simply let you **find places
  earlier**: landmarks and the ruins of lost civilizations go on your map from 112 or 140 blocks away instead of 80,
  giant wrecks and SPS towers from 140 or 175 instead of 100, huts in the wild from 56 or 70 instead of 40. A short
  message tells you when only your new eyes made the find. How often you find something depends on the world.
- **Two bonuses need a device.** Eagle Eyes also improve **binoculars** and a **worn radar scanner**, but they replace
  neither. If you have no such device, the page says so.
- **The Reflex Booster** helps with fists, blades, bows and other weapons that need a moment between two hits or shots.
  A laser weapon without such a pause cannot get faster.
- **Your suit still matters.** The skins work on what your suit lets through, so the suit and the body help each other.
  A preparation from the bio lab works on top, up to a limit. Of two night sights the stronger one counts.
- **Fair between players.** Muscles and reflexes bring no advantage against other players.
- **How you get there:** the blueprint **Bionics** (after the **Clone Tank** and **Synthesis**) opens the two components:
  the **cell culture**, made at the **algae tank**, and the **neurochip**, made at the **workbench**. Six more
  blueprints open the tier I parts. **Symbiosis** opens tier II. Every tier II part needs a **symbiosis core**: the
  memory core of a defeated **Guardian giant** can be split into three, and there is a recipe without a giant. You do
  not need the tier I part to build the tier II one.
- **Or buy one:** the **cyborg trader** in a city's **implant shop** sells the tier I cyber parts (eyes, nerves, muscles and
  legs) for credits, without any research. Bionic parts and tier II you always make yourself.
- Three achievements: *A New Me*, *Head to Toe* and *Symbiosis*.

### Hover speeder (surface vehicle)
- Craft a **hover speeder** (`speeder`, blueprint-gated workshop recipe: titanium_plate ×8, cable ×10,
  energy_cell_1 ×4, circuit_board ×2, crystal ×2, light_alloy ×2, lubricant ×2). It's a single-seat hover vehicle for
  crossing a planet fast — over land **and water**.
- **Deploy** it from its hotbar slot (**right-click**), then **board** with **E**. While driving: **W/A/S/D** to
  steer (arcade hover handling), the camera follows in a chase view, **R** refuels it from an `energy_cell_1`,
  and **F** dismounts. Press **X** near a parked speeder you own to **pack it back up** into the item.
- It is a **low open sled** built from blocks: a wedge for a nose, a lamp on each front corner, a low windscreen, a steering bar, a
  seat, and an engine on each rear corner. Its body wears your ship's hull colour, with an orange stripe.
- The speeder has its **own energy tank** (driving drains it) and a **hull** that takes collision damage —
  hard impacts dent it and enough damage destroys it (not in Sandbox: there a speeder or boat takes no damage). It
  persists with you across reloads (like a companion).
- It **hovers over water** too: drive off the shore and it keeps its hover height above the surface, across lakes and
  seas (out on a deep sea it is as loud as a boat to a **leviathan** — see Giants). It still **unfolds only on dry
  ground** (deploying towards water is refused). **Lava, oil and a gas giant's gas sea** are a stop: any of them ahead
  caps the throttle, and
  if it does get pushed over them it floats and can only back out; keep driving anyway and after a few seconds it is
  set back onto the last safe spot.
  A speeder wedged against a lip hops over it by itself after a moment; a hull that ends up inside a block lifts out.
- **Dismounting** puts you on the ground **beside** the hull — out on the water, into the water beside it, like
  getting off a boat (swim back and press **E** to board again). A parked speeder or boat is **solid** — you can
  stand on it, not walk through it.
- **Boarding:** walk up to your parked speeder or boat — the centre prompt reads **Board (E) · Pack up (X)** (pad and
  touch: the USE button boards, the ACT list carries the pack-up).
- **Lost it?** Walk within 5 m to pack it up (the HUD names the vehicle and its distance while it is within 30 m).
  If it is somewhere you cannot get to — the far shore, a ravine — go to your landed ship's **cockpit or console**
  and press **X**: the ship **recalls** every speeder and boat you left out on this world **straight into your
  inventory**. Only when no slot is free is it parked beside the ship instead — on the cell nearest you, with a
  "look here" marker on the spot and its distance in the message. Only from the landed ship, never while someone
  drives it, never from another world. Dying while driving releases the seat, so you can board or pack it up again
  afterwards.

#### Guardian speeder (black, blue lights, blue laser)
- **Find the plan first.** On planets with air you may come across an **old SPS garage** (a landmark of newer worlds:
  a concrete lot with two burnt-out black speeders and a dark hall with "SPS" over the gate). In its **back room** stands
  a chest with the **Guardian speeder plan** (`guardian_speeder_plan`). **Taking the plan out of the chest teaches you
  the Guardian speeder blueprint** — and you keep the plan.
- **Share it.** Give the plan to a friend: they **use** it (right-click with it in hand) to learn the blueprint, and the
  plan is used up. If you already know the blueprint, using the plan does nothing and you keep it. The blueprint cannot
  be researched or bought — the plan is the only way.
- **Build it** at the **workshop** from your hover speeder ×1, guardian_plate ×8, circuit_board ×2, energy_cell_1 ×2 and
  light_blue ×2.
- It drives like the hover speeder (deploy, **E** board, **F** dismount, **R** refuel, **X** pack up, hovers over water),
  but it is **faster** (15 m/s, **Shift** 23) and **tougher** (hull 180 instead of 120). It is **black**, with **blue
  headlights and a blue tail light**, blue engines and the laser on its bow. The vehicle workshop's designs do not change it — it keeps its look.
- **The laser.** While you drive, hold the **left mouse button** (pad: the mine button, touch: **FIRE**) to shoot a
  **blue laser** straight ahead: up to **28 blocks**, two shots a second, **30 damage** each. It only aims at what is
  right in front of the nose — hostile machines, robbers who are fighting, and animals that attack you. It never hits
  players, companions, pets or peaceful animals. Every shot that hits costs **1.5** of the speeder's energy (free in
  Creative and with instant build); when the tank is too low the game tells you to refuel and the laser stays dark.
  **With nothing to aim at the beam still fires straight ahead** — as far as the laser reaches, or to the first wall in
  its way. That beam harms nothing (no block, no animal, no plant) and costs nothing; everybody nearby sees it.

#### Boat (water vehicle)
- The **boat** (`boat`) is the water kind of the same system — an early-game craft with **no
  blueprint**: **by hand, anywhere**, from logs ×10 (any kind) + plant_fiber ×6 (#2536 — listed as **Wooden boat**,
  #2544), or at the workshop from logs ×8, iron_plate ×2, cable ×1 (listed as **Boat**). Both make the same
  boat. On an **ocean** world you start with one.
- It is an open **wooden boat** built from blocks: slanted sides, a closed foredeck, a bench, a steering bar, an outboard motor and a
  small lantern on each stern corner. The motor's hood wears your ship's hull colour.
- Stand at the shore (or swim) and **use** it from the hotbar: it needs **open water in front of you** (2–5
  blocks ahead, a little to either side) and is set onto the **waterline**; on dry land you get "you need open
  water" and keep the item. **E** boards it from the bank or while swimming, **F** gets off, **X** packs it up.
- While driving: **W/A/S/D** as in the speeder but slower (9 m/s, **Shift** 13), lazier steering and the hull
  **drifts** through turns; there is **no hop** and **no energy** — the boat never runs dry and the HUD shows no
  gauge. It keeps your **head above water**. (The later hover speeder crosses water too, faster — but it needs a
  blueprint and runs on energy cells.)
- Leave the water and the boat **runs aground**: it settles onto the sand, forward speed bleeds off, you can
  reverse off or step out — no damage. Keep driving over land anyway and after a few seconds the server sets you
  back onto the last spot that floated. Shallow water lets you nose onto a beach to get out.
- Hull damage, destruction and persistence match the speeder; the boat cannot be refuelled (nothing to fill).

#### Vehicle workshop (your own speeder or boat from blocks)
- Craft a **Vehicle Workshop** (`vehicle_workshop`, **workshop**, no blueprint: iron_plate ×4, cable ×2, glass ×1) and
  place it. Its front looks at you when you place it; **behind** it lies the **build box**: 3 blocks wide, 3 high and
  5 long, level with the block. Aim at the workshop block once and the box is outlined in light: the **yellow end is
  the front** of the vehicle, the small **red frame** in the middle is the **driver's seat**.
- **Build** in the box with ordinary blocks. The rules: at least **6 blocks**; the two seat cells stay **empty**; the
  cell **under the seat** is filled; only **whole building and terrain blocks that a player placed** count. Dyed blocks
  are fine (the dye is kept). Cut shapes, painted blocks, machines, lamps, crates, doors and other special blocks,
  natural ground and blocks in an area protected from you are not — the game names the block that is in the way.
- Press **Interact** (E) at the workshop block and choose **Build from the box** for the **speeder** or the **boat**.
  The blocks in the box are **used up**: they become your vehicle. From then on your speeder (or boat) looks like
  your design — the one that is out right now and every one you deploy later. Each kind has its own design.
- **Change or undo:** build something new in the box and press *Build from the box* again — the blocks of the
  previous design come back to you. **Reset** gives the vehicle its standard look and returns the blocks. What does
  not fit in your inventory lands on the ground at the workshop.
- It is **looks only**: speed, energy, hull and handling stay the same, and you sit in the same spot. The design
  belongs to **you** (not to the workshop block or the item), is saved with your character, and other players see it.
  The small model in your hand keeps the standard look.
- Not aboard a ship, in space or on the Other Side.

### Monorail hover train (Justus' idea)
- **The line.** Craft **rail pylons** (blueprint *Monorail*, or buy them from a **rail dealer** — place a *Rail Dealer's
  Post* at your base). Place a row of pylons: each one **links itself** to the last one you placed within **32 blocks**, as
  long as the line does not bend more than about **30°** — and a glowing blue **energy band** appears between them, with
  pulses of light travelling along it. If the last one you placed does not take it (it is out of range, gone, or the
  bend is too sharp), the new pylon links to the **nearest free line end** instead — a lone pylon or the end of a line,
  within 32 blocks and 30° of that line — preferring the end whose line runs on the straightest. So you can fill a gap,
  extend the other end of a line or put back a pylon you mined, and it joins up by itself. A new pylon takes **one** link
  this way; when nothing is in range, the game tells you to use the rail linker. Lines run across the world's edges just
  like anywhere else. **Stack**
  pylons to lift the line over things. A line that would run **through solid blocks is refused** ("Obstacle") — give it
  room. A pylon carries **at most two links** (no forks). The **rail linker** couples any two pylons up to **64 blocks** apart by hand (use
  it on the first, then the second): close a **loop**, join two lines, link a pylon to both neighbours, or — on two
  linked pylons — uncouple them. Everything the automatic link does not do, the linker does.
- **Stops.** A **rail stop** placed beside the line (within four blocks) halts a train on autopilot for a few seconds. It
  is a Crystal-Net device: a signal on its port (a switch, a button, a sensor) sends the halted train off at once. The
  band glows amber where a stop catches it.
- **The train.** Use the **monorail cab** on a line and it appears there, hovering. Use a **seat wagon**, **sleeper
  wagon** or **bar wagon** just behind the last wagon to couple it on (six wagons at most). **E** near a wagon boards it
  — and so does simply **stepping in**: walk through a door or jump into a wagon, even a moving one, and you ride along;
  inside, **you walk around while it moves** — the wagon is your ground, wagon to wagon through the open ends — or sit
  down on a seat (E beside it; jump or move to stand up). **E in the cab** opens the panel: the **top speed** —
  **8, 16 or 24 blocks per second** (a new cab starts at 16) —, **halt / go**,
  **autopilot** (the train runs by itself, halts at every stop, and turns round at the ends of an open line — on a
  loop it just keeps going). When it turns round, the wagons stay exactly where they are and simply run the other way,
  so nobody aboard is thrown about — on the way back the cab pushes the train from behind. At a stop the train **halts
  centred on the stop post**, whichever way it runs: put the post in the middle of your platform and the whole train
  stands beside it (near the end of a line it stops just short of the end, so no wagon hangs past it). Each wagon looks
  its part (all of them with thin glass windows, so there is head room over every bench): the seat wagon has wooden
  benches along its walls (**8 seats**), the sleeper **4 berths** — a real bed
  with a glowing bunk above it, two on each side — and the bar wagon a wooden floor, its counter and a bench opposite
  (**4 seats**). On a bench you sit across the aisle; in a berth you **lie down** and look up along the bed, like in
  any bed. Getting up — **E**, jump, crouch or any movement key — puts you back on your feet in the aisle beside your
  seat. **Getting off:** walk out through the door, or press **F** (that press never swings or fires what you hold,
  even though **F** is also the fire key) — you are put down on the
  nearest spot outside the door where you can stand: the ground, or a **platform** up to about a block higher than the
  wagon floor (the floor hovers a little above the pylon's top, so a platform one block higher is a step too tall to
  walk up — **F** or simply **walking into the door** of a halted train gets you onto it). The best height for a
  platform is the top of the block right above the pylon's top. You land at once — no "Stabilisiere Position" wait.
  **Jumping off a moving train** works too, like in the Wild West: walk out of the door (or press **F**) while it runs
  and you leap off with part of its speed, sliding a few blocks before you stop. The jump itself never hurts — only a
  drop does, as anywhere (careful on a high viaduct); a wall simply stops you.
- **How fast it goes.** The panel shows the speed right now. The train starts gently, and how fast it gets depends on
  how far it is to the **next stop**: a short hop in town stays slow (about 7 blocks per second for 40 blocks), a long
  line to a far city reaches the top speed — 16 from about 96 blocks on, 24 from about 150 blocks on. Before every
  stop — and before the end of an open line — it brakes smoothly and rolls in slowly. It slows down for **sharp bends**
  and for **steep hilltops and dips**; gentle curves and gently rolling hills keep it at full speed. If you switch the
  autopilot on while racing towards a stop that is too close to brake for, the train rolls on past it and stops at the
  next one instead. Driving by hand (autopilot off, you in the cab) it speeds up to the top speed and never stops at a
  stop, but it still brakes before the end of the line. **Halt** stops it on the spot. A train longer than its line
  cannot move at all — the panel says **Halted**; build the line longer, or pack the train up and couple fewer wagons.
  **Changing the line** never costs you the train: put pylons on either end, take some away, cut the line in two or close it to
  a loop, and the train stays where it stands, with everybody aboard. If the piece it stands on goes, it moves up to the
  nearest end that is left. Only when nothing is left of its line, or only pieces shorter than a wagon, does the train come
  back into your pack, and the game tells you which it was. If that happens while you are away (a friend took the line down),
  the game keeps the train and hands you the cab and every wagon as soon as you are on that world again.
  Allies may ride your train. The owner **packs it up** from the cab panel or with the stow key beside it: the cab
  and every wagon come back as items. A fall taken aboard is never a fall.
- **Animals on the track.** A train never runs through an animal. When one stands on the track ahead, the train brakes
  (on autopilot and when you drive it yourself), stops about **three blocks short** of it and **honks** — a friendly
  two-tone horn, at most every few seconds while it waits; the panel says **Halted**. The horn asks the animal to
  **step aside**: it wakes up and hurries off the track, and the train sets off again as soon as the track is clear.
  An animal that still won't move after about ten seconds (frozen by a stasis field, say) is gently set down beside the
  track — no animal is ever hurt. Wild animals can't walk into a wagon (one that somehow got inside is put down
  outside it), big animals that would bump into the wagons don't wander onto a line a train runs on, and **riders are
  safe**: no animal hunts or bites a player who is in a train, seated or standing.
- Other riders on the same train are placed inside the wagons exactly as your game draws them, so nobody slides
  through a wall on a curve or across the world seam.
- **Intercity trains.** On many newer worlds, two towns or cities are joined by a monorail line — on the newest worlds
  even towns up to about 2000 blocks apart, and nearly every galaxy has at least one. You'll find a
  **station** at the edge of each town — look for the amber station marker on the world map ("… Station"). A
  **public train** runs back and forth between the two stations on its own (up to 16 blocks per second, 24 on a long
  line) and waits about **30 seconds** at each one. A **departure board** hangs over the track in each station hall:
  where the train goes and when the next one comes ("Next train in 1:20", "Train is here · departs in 12 s",
  "Train arriving").
  Walk up to a wagon and press **E** to board (E beside a seat sits down — unless you are looking at a passenger: then
  **E** talks to them, as the prompt says; **F** leaves), then enjoy the ride. The train
  belongs to everyone: nobody needs a ticket, and nobody can drive, stop, pack up or add wagons to it. The stations and
  the line's pylons can't be mined. A station is **safe ground** like the town beside it: no wild animal appears there
  or walks in while you wait for the train (out on the open line between the towns the land stays wild).
- **Villagers ride the train.** When a line has stops in (or right beside) two towns — the intercity line, or a line
  you built with a **rail stop** in each town — the villagers now and then **take the train**. By day one of them walks
  to the stop, waits on the platform, gets on when a train halts there (on a seat of a seat, sleeper or bar wagon —
  never in the cab), rides to the other town, walks to its square, looks around for a few minutes and comes back the
  same way. Their nameplate says *on a train trip* or *visiting*; walk past and they tell you where they are going or
  where they are from (*"I'm visiting from Testville — I came by train!"*). At most three villagers travel on a world at
  once, one from each town; villagers with a job (traders, quartermasters, guards …) and villagers whose wish you are
  carrying stay at home. Your own train takes villagers only on **autopilot** and while the cab panel's **"Villagers
  ride along"** switch is **on** (the default; switched off, nobody new gets on and anyone aboard rides on to their
  stop). Players always come first: sit down where a villager sits and they move to another seat — or stand in the
  aisle. If anything goes wrong (you pack the train up, a pylon of the line breaks, no train comes), they simply walk
  home — nobody ever gets lost. No tickets, no fares.
- **Abandoned stations.** Some newer worlds have the ruin of an old station instead — no working line, but an old
  wagon and salvage to scavenge (see *Ruins & treasure chests*).
- **The Guardian train (Justus' idea).** On about every second newer planet with air, the Guardians run a line of their
  own: two **Guardian stations** (dark halls with a red ◆ on the map) far apart, joined by a **red** energy line. Each
  station is watched by four Guardian robots and an Archive Guardian, who come back two minutes after you beat them. A long, dark **Guardian train** — a head and ten wagons, wide enough to walk three abreast — stands at one of the
  stations. **Inside the train:** step in and its guards wake up, one in every wagon and two Archive Guardians among
  them. Leave and come back later and they are all back at their posts. Beat the last one and the train **departs**.
  **The chase:** you can only catch the running train with a **jetpack** or the **rocket hang glider** (without one, VEGA tells you so). Walk up to
  it and press **E** (or fly into it) and you fly along beside its head — your jetpack is topped up the whole time, and
  you cannot fall behind. Four **laser cannons** on the roof shoot at you; the head is shielded until every cannon is
  down (the boss bar shows the shield). Then hit the head! At the end of the line the screen goes black for a moment
  and the train turns round, head first again, taking you with it. When the head breaks, the train stops, a **crate
  with your loot** (Guardian plates, data fragments, crystals and carbon) appears beside it, and you get the
  achievement *Train Stopper*. A new Guardian train comes down the line about twenty minutes later. Press **F** to let
  go of the train at any time. **Admins** get to the two stations with `/tp guardianstation` and `/tp guardianstation 2`.

### Craftable block shapes
- Any held **building material** can be re-formed into a non-cube **shape** — **slab, pyramid, dome (half-sphere),
  sphere, ramp, stairs, cone, cylinder, panel** (thin plate), the two **ramp corners** (outer and inner: they close the
  corners when you run ramps around a roof, a hill or a ship, the right way up or upside down), **post** (slim pillar), **beam** (horizontal bar),
  **low ramp** (gentle half-height wedge), **quarter cube** (small corner block), plus the **furniture forms**:
  **table, chair, bench, fence** (posts + rails that connect across cells; benches join up too), **sheet** (an
  ultra-thin 1/16 plate for veneers) and **pot** (a small planter) — so a *wooden* table and an *iron* table are the same form on
  different materials. For furnishing rooms there are also an **armchair**, a **sofa end (left)** and a **sofa end
  (right)**, a **stool**, a **wall shelf** (two boards on the back wall), a **bookcase**, a **counter**, a **planter
  box** and a **window frame**. Their legs, plinths and the soil in the planter box are drawn a shade darker. A **sofa**
  is a left end, as many benches as you like and a right end in a row — the seats and backrests join up; shelves,
  counters and planter boxes in a row join up the same way. Made from **cushion**, an armchair or a sofa is soft and can
  be dyed like any cushion. These forms always stand upright: put against the side of a block, they turn their back to
  it — the wall shelf hangs on the wall you aimed at, a bookcase or a sofa stands with its back to it; put on a floor,
  they face the way you look, like a chair. **R** still turns and tips them any way you like. For ships and machines there
  are six small **parts**: a **hull vent**, a **cannon barrel** and a **cannon muzzle**, an **antenna**, a **pipe** and a
  **light strip**. Vent, antenna, pipe and light strip sit on the side you aimed at; a barrel points away from the wall you
  put it on, and a muzzle in front of it carries the barrel on. They are shapes only: a cannon barrel does not shoot, and a
  light strip glows a little but lights up nothing around it. Every shape still places, mines and
  stacks like a block (form and dye colour combine freely). **Shaped blocks the world put there** — a slope on a
  roof, a pillar in a ruin — give the **normal block** when you mine them, so they count as material and lie in one
  stack with the rest. A block **you** shaped keeps its form.
- **Every cube material takes a form** (#3287): stone and soil, every log, the **wooden planks** (a plank staircase
  looks like sawn boards — a log staircase keeps its bark), the **metal blocks** (iron, copper, gold, lead,
  aluminium, …), concrete and hull walls, scrap, ice, obsidian — and **glass**, which stays see-through as a stair or a
  sphere. Only blocks with a form or job of their own keep it: fluids, lamps, crystals, machines, doors, crates and
  other props, leaves.
- **Bricks** (a school club wish, #4031): a red brick wall with light mortar joints, made at the **workbench** from
  **4 stone + 1 dirt → 4 Bricks**. The bricks sit on the same small grid the shapes are cut on, so a slab, a stair or a
  quarter cube always shows whole bricks; you can dye them like any other building material.
- **Cut Stone** and **Stone Bricks** (#4259): grey masonry for walls, towers and castles. At the **workshop**,
  **4 stone → 4 Cut Stone** (big, even blocks) and **4 Cut Stone → 4 Stone Bricks** (small bricks in the bond of the
  red Bricks). No blueprint. Their joints sit on the grid the shapes are cut on, and both can be dyed.
- **Quartz Block** and **Lapis Lazuli Block** (#4274): polished gem blocks for fine buildings — white with faint grey
  veins, and deep blue with golden specks. At the **workshop**, **4 quartz → 4 Quartz Blocks** and **4 lapis lazuli →
  4 Lapis Lazuli Blocks**. No blueprint; both can be cut into shapes and dyed. Quartz also melts into glass at the
  workshop (**2 quartz → 1 glass**).
- **Fan** (#4269): a decoration block for walls, workshops and ship corridors. One side shows a **fan that turns**
  behind a guard — the side that faces you when you put it down; the other sides are plain metal. It hums softly when
  you stand near it and does nothing else (no air, no power). **Workshop: 2 iron plates + 1 cable → 1 Fan**, no blueprint.
- **Sitting:** press **E** on any **chair**-, **bench**-, **armchair**-, **sofa-end**- or **stool**-shaped cell to sit
  down (settlers use all of these as their evening seats too) — you turn to face away from the
  backrest, the camera settles to seat height and other players see you sitting (in your own third-person view, too,
  you sit on the seat). **One seat, one sitter:** a seat somebody already sits on — another player or a
  villager/crew member — can't be taken (*"Someone is already sitting there."*), and people won't sit down on your
  chair either: they wait beside it and sit down once you get up. Stand up with **E**, jump, crouch or any movement key.
- **Faces:** everyone has a face of their own — some are clean-shaven, others wear a moustache, a goatee, a beard or a
  full beard in their hair colour; androids have a small speaker grille instead. Robbers have the same hair as the
  villagers (some are bald) but never a beard — their cloth mask covers the lower face.
- **Beds are two cells long:** placing a bed writes the head end where you aim and the foot end in the cell you are
  facing (the preview shows both); the foot cell must be free. Mining either half takes the whole bed back, and **E**
  on either half sets your home spawn. Beds placed before this change stay one cell.
- Do it in the **Crafting** menu under the **"Formen" / "Shape"** category: pick a building block, choose a form
  button (it's a free 1:1 reshape that keeps the block's colour), and **cube** reverts to a plain block.
- **Orientation:** by default a shape **auto-orients** — it follows the way you're facing, and building against a
  wall or ceiling tilts it onto that surface. Press **R** while the shaped block is selected to override this:
  it cycles **Auto → each of the six up-faces → Auto** (a HUD message shows the current pick — "Upright",
  "Upside down", "On its side" plus the quarter-turn), giving the full set of 24 placements; **Shift+R**
  cycles backwards. **R** is also the repair key: at your ship's cockpit or console, or at a wreck, it repairs and
  the held block keeps its orientation; everywhere else it turns the block. The controls line at the bottom of the
  screen follows: it names "R rotate" only where R turns the block. While a rotatable block is held, a **translucent preview** of the form hovers in the
  target cell showing exactly how it will land — this works for the built-in shapes, **your own designed
  forms**, and furniture alike. **Furniture** (bed, campfire, rug, flower pot) rotates too, but only around
  the vertical axis — it always stays upright so beds and campfires keep working. Symmetric forms (sphere,
  dome, cylinder, …) ignore orientation. Mining a block you shaped returns the shaped item; orientation is
  re-derived each time you place it again.
- **Blocks that face you:** machines, counters, screens and Crystal Net devices have a **front, sides and a top of
  their own** (a forge shows its fire on the front and bricks on the sides, a crate its lid on top, a workbench its
  tools on top and drawers on the sides). When you place one, its **front turns toward you** — a watcher and a Device
  Eye are the exception: their eye looks the way you are looking. While you hold such a block, the preview shows an
  **arrow** on the side that will be the front; press **R** (**Shift+R** backwards) to turn it before you place it.
  Mining the block gives back the normal item.
- **Devices have a body inside their block.** The workbench is a worktop on legs, the forge a brick body with a fire
  niche and a chimney, the tanks a base, a glowing column and a lid, desks and terminals a body with a key deck and a
  screen, machines a housing on feet, crates stand on skids — 25 devices and 3 crates in all. The block still takes the
  **whole cell**: you bump into, mine, aim at and build against the full cube, exactly as before, and the server sees no
  difference. A device with a front **keeps the direction you placed it in** — now also the workbench, the crates and
  the thumper, whose top picture turns with it — so building next to it later never turns it; devices that look the
  same from every side need no front. Devices placed before this update, and those in ships, villages and stations,
  keep choosing their side from their open neighbours. Devices you reshaped or painted keep your form. On **Medium** and
  **High** (desktop) every body has slightly softened edges. Crystal Net
  parts, stalls, drills and the station and ship cores stay cubes.
- **Auto follows your crosshair:** when a cell has no floor under it, the shape leans on **the wall face you
  actually clicked** instead of whichever neighbouring wall the game finds first. Building on a floor still
  keeps the shape upright, so extending a floor sideways lays the next block flat as before.
- **Ladders** are rotatable too, with their own short cycle: **Auto → each of the four walls → free-standing
  → Auto**. A placed ladder now *keeps* the side you gave it — mining the wall next to it no longer flips the
  whole column around or turns it into poles. Ladders placed before this update, and those in settlements,
  keep choosing their wall automatically.
- **Stairs** you craft are a real staircase now instead of a full cube: they get step geometry you can walk
  up, and **R** turns them to face any direction (or tips them upside down for an inverted step). Stairs
  placed before this update stay cubes until you mine and place them again.
- **Torches and lanterns hang where you put them.** Click the **side** of a block and a torch hangs on that wall —
  leaning out from it on a little holder, flame in front — and a lantern hangs on a small iron bracket. Click the
  **top** of a block and it stands, as always. Click the **underside** of a block and a lantern hangs from the
  ceiling on a short chain; a torch can't hang there (the game tells you to try a lantern). There is nothing to
  rotate — the face you click decides, and the see-through preview shows how it will hang before you click.
  Torches and lanterns placed before this update, and those in villages and lodges, keep standing upright.

### Designing your own forms
- Craft the **Shaping Tool** (`shape_tool`, workshop recipe + the cheap `shape_tool` blueprint) and
  **right-click** with it to open the **form editor**: a grid you fill in **one layer at a time**, from the
  block's floor up to its ceiling, with the layer below showing through dimly so a stacked shape stays
  readable. A small **3-D preview** turns beside the canvas, and helpers cover the fiddly parts — copy the
  layer below, mirror, clear, and a **4 / 8 grid toggle** (the finer grid is 8×8×8 micro cubes per block).
- Give the form a **name** and save it. Saved forms live under **"Eigene Formen" / "My forms"** in the
  Crafting menu's Forms tab, where they craft out of **any material** — the same arch in wood, stone or
  metal — free 1:1 like every built-in form. Carrying the tool is what unlocks that section.
- **Detail budget:** the editor shows how many boxes your form needs (e.g. "12 / 48"). Beyond the limit the
  form is refused — it keeps a wall of self-made forms affordable to draw and to walk into. With colour slots (below)
  the line counts the larger of the two numbers the form needs.
- **Colour slots:** the **Colour slot** palette beside the canvas paints cells in one of five slots; the canvas shows
  them in colour. The slots are only paint: the form walks and collides as one shape, and a player with an older
  version of the game sees it in one colour. The colours always come from the block the form is made of and its dye:
  - **Main** — the block as it is.
  - **Second** — a lighter step of the block's colour.
  - **Accent** — on a dyed block the opposite colour of the dye; on an undyed block a shiny metal inlay.
  - **Dark** — a darker step of the block's colour.
  - **Glow** — these cells glow in the block's colour.
- **Soft edges:** on the **Medium** and **High** graphics presets (desktop) the outer edges of a form are slightly
  chamfered, like the edges of ordinary blocks; where the form touches the edge of its block the edge stays sharp, so
  forms side by side join up. Painted and see-through forms keep sharp edges. On Low, Potato and in the browser all edges
  are sharp. The 3-D preview shows the form with its block's texture and the world's light (**As in the world**) or
  plainly (**Pixels only**).
- **Sharing:** aim the shaping tool at a block **somebody else shaped** and their form opens in your editor,
  ready to save with their name on it. You can also stamp a form onto a **Form Stencil** (`shape_stencil`)
  and hand that over — right-clicking a stamped stencil adds the form to the receiver's library — or copy a
  form as a **code** (the Copy/Paste code buttons) to send outside the game.
- **Limits worth knowing:** self-made forms are decoration, so behaviour tied to specific built-in forms
  (sitting on a chair, sleeping in a bed) does not apply to them; like every shaped block, a self-made form
  lets the air out of a room (only full blocks seal, #2649); and a world holds up to **128** self-made forms (42 before #4334 —
  a world that already has forms keeps them all). Painting works on
  them normally. If a form is ever wiped by an operator, blocks still holding it fall back to plain cubes.
- **Reporting:** `/reportshape` flags the nearest self-made form for the server operator, the same way
  `/reportpaint` flags a painted block.
- **Forms over several blocks** — a wardrobe two blocks high, a table two blocks long — are designed in the
  **Form Editor of the main menu** (§6), not with the small editor here (it tells you so when you open one). In
  the world they behave like this: the form is **one item**, made from **one block of material per block it
  spans** and giving them back when you turn it into cubes again; the placement ghost shows **every block** it
  will take and the game refuses the place when one of them is not free; it can be **turned but not tipped
  over**; and it comes down **in one piece**, whichever of its blocks is removed and whatever removes it. Not
  aboard ships and stations, where a self-made form becomes a plain cube as before.

### Appearance: colours, your pixel face and body paint
- **Tab → Character → Appearance** opens one screen for how your figure looks, laid out like every editor (§6): a
  header bar with **Back** (top left), **Undo / Redo**, **Submit** and **Save** ("on your character"), and below it
  one row of tabs — **Face · Torso · Arms · Legs · Helmet · Figure · HUD frame**. On the left you paint, in the middle a
  slowly turning figure shows what you are doing (including the back you just painted), on the right are your outfits.
  In a world every change shows on your figure at once and **Save** keeps it; **Back** leaves — anything not saved yet
  is kept as a **draft**, and the screen offers it again next time ("Continue your draft?"). The main-menu **Avatar
  Designer** is the same screen; there your changes stay on the designer's figure until **Save** makes them yours.
  The **Figure** tab holds the body colours (← and → step through them), the gear preview and, in the menu, your
  figure's name and the export.
- **The figure as the world shows it** — the turning figure stands in the same light as in a world and has the same
  edges, so a colour looks the same in the main menu and on a planet. The colours show as you picked them, on the
  figure and on your own hands. Once anything is painted on the body, the parts you left plain turn darker: that is the tone
  every painted skin was made beside, so no skin changes its look. A painted face alone changes nothing.
  Clothes without a painting show a few seams in their own colour, a grey band at the elbows and boots darker than the trousers;
  on a painted body none of that is drawn. **As in the world / Pixels only** switches
  to the flat studio view (the same switch as in the texture and form editors; it holds until you close the game).
- **Voice** (an idea of Justus) — on the **Figure** tab, beside the colours: how your figure sounds when it breathes
  out after a run, strains on a wall, puffs on a jump, grunts at a hit or falls. Two sliders in steps of ten:
  **Pitch** from low to high and **Age** from young to old. **Low · Middle · High** set the pitch with one click, and
  every position in between works — the middle of both is the voice the game always had. Above them **Voice 1 ·
  Voice 2** choose between two recorded voices: voice 1 is the one the game always had, voice 2 was recorded in a
  woman's voice. A slider only plays a recording higher or lower — it cannot turn it into another person's voice —
  so the two sliders work on either voice. You hear each change at
  once (and with **Listen**), and it applies at once, without Save. Other players near you hear your grunt at a hit
  and your fall in **your** voice. The voice is yours, not a part of an outfit: changing outfits keeps it.
- **Base colour** — every tab has the part's colour right beside the canvas: 30 swatches, or the **colour
  wheel** for any colour at all (skin and suit colours are not limited to the list). Unpainted pixels are drawn
  in that colour on the canvas, because that is what will show through. The helmet takes the torso colour.
- **Painting** — one tool bar: **Pen · Fill · Pick colour · Eraser**. Left-click paints, right-click erases, **E** is
  the eraser swatch. **Fill area** floods the
  area you click with the current colour (right-click fills it back to empty, **Shift** replaces that colour
  everywhere on the face you are on); an armed tool colours its own button and label, and the line under the
  buttons says what your next click will do. **Fill everything** needs no click on the canvas at all: it
  paints the whole face you are on in the current colour, whatever was there. **Pick colour** takes the colour
  under the cursor for one click — **Alt+click** or the **middle mouse button** do the same at any time. A brush
  stroke leaves **no gaps**, however fast you draw (the eraser too), every pixel — the outermost row included — is
  as easy to hit as the next, and a stroke that runs past the edge of the canvas keeps painting the edge row.
- **Undo / Redo** — **32 steps**, forwards and backwards, with the header's arrows, `Ctrl+Z` / `Ctrl+Shift+Z` /
  `Ctrl+Y` and **RB** on the pad. The history covers the whole screen: it survives switching tabs, brings the tab back with the
  step, and it takes back a **base colour** you changed by accident as readily as a brush stroke (one sweep of
  the colour wheel is one step). Both buttons grey out when there is nothing left to take back or put back.
- **Colours** — 32 paint colours plus the eraser, arranged so each hue has a lighter and a darker partner for
  shading. The colour wheel picks by hue (outward = more saturated) with a **brightness column** beside it, and
  snaps to the closest palette entry. Faces drawn at the old 16×16 size still work — they are scaled up
  automatically the first time you open them.
- **The body parts** are painted **one face at a time at full size**. The part's faces are stacked as small
  labelled **live tiles** beside the canvas (Front / Left / Back / Right — your figure's own left and right, in the
  order you walk round it; arms and legs get one tile column per limb, headed Left/Right) — click a tile to paint
  that face, and the tiles update while you draw so you always see the whole part. **Clear** wipes only the face
  you are on, and a fill never runs over onto another face. Every face shows on your figure exactly as you paint
  it — the left of the canvas on the left as you look at that face, so writing reads the right way round. The
  helmet's front stays open, so your face always shows. The **tops and bottoms** of the torso, arms and legs (the
  shoulder tops, the strip under the chest, the ring at the wrist, the gap at a bent elbow, the soles) have no
  canvas of their own: they carry on the colours of the faces next to them, so a fully painted part shows no
  base-colour gaps; the cuff of your first-person hand takes a darker shade of the arm painting's main colour.
- **Outfits** — the column on the right keeps up to **eight named looks** (the four body colours, your pixel
  face and all four paintings). Type a name and press **Save outfit** to store what you are wearing (a new
  outfit, or an update of the one that already has that name); **Wear** puts that outfit on — every part and every
  colour at once (over changes you have not saved yet it asks first); **Rename selected** renames the highlighted
  one, ✕ deletes it after asking. Deleting the
  outfit you are wearing does not undress you: what you wear is a copy. The same shelf is in the main-menu
  **Avatar Designer**, over the same eight saved looks — there, loading one only puts it on the figure in the
  designer and its **Save** is still what makes it yours.
- Everything here appears on **your figure** and **on your avatar for every other player** — it is
  server-persistent, so your look follows you to any world. When you put a whole outfit on in the game your own
  figure changes at once; the other players' screens catch up over the next few seconds, one part at a time.
  When you join a world, the others see your whole look straight away — colours, face and every painted part.
- **Skin templates** — ready-made looks under the outfits (**SKIN TEMPLATES**), for everybody who would rather start
  from something finished (scroll the list to see them all): **Layex** (a green suit with a dark visor face, painted by the player Layex and sent
  in with *Submit*; it used to be called "Green spacesuit"), **Screelit** (a near-black suit with neon-blue
  light stripes, a tall helmet with a blue visor and a black face with one green dot — also by Layex, #4282; it used
  to be called "SPS Astronaut"), **Drayeck** ("the team mate of Screelit": the same suit with a new chest plate with
  three light tubes and shoulder pads, by the same painter, #4483), **Maguett** (the team mate of Drayeck and Screelit:
  the same suit with turquoise lights at the belt and the knees, blue cuffs and a turquoise line round the visor, by the
  same painter, #4616; the painter's third version since #4851, with a turquoise collar, lamps at the shoulders and on the
  back, a band round the hips and a turquoise belt buckle — whoever wears an earlier one unchanged gets the new one by itself) and the
  **Blue spacesuit** (a blue suit with grey trousers, a painted blue face with big dark eyes and
  a wide smile, and a drawing on the helmet — painted by a school club member, #4032) are always there, in the main
  menu's designer too; the **Christmas outfit** (green, white and gold
  with red buttons) appears once door 6 of the **Advent calendar** is open in this world. A click puts a template on —
  the colours and all four paintings. A template **with a face** brings it along (the status line says so); with one
  that has none your **face stays your own**. You can paint on from there like on any outfit. A template cannot be
  deleted; save your changes as your own outfit.
- **Submit** — the header button sends your skin (from the figure tabs) or your HUD frame (from the **HUD frame** tab)
  to the developers, in the menu and inside a world alike — the same dialog as the other editors (nickname, an
  optional note, three confirmations; no e-mail, no real name, no location). A good skin may become a **template for
  everybody** or the look of pioneers in other worlds; a good frame a template.

### HUD frame (a decorated edge around your view)
- An idea of the school club: you can put a **frame around the edge of your screen** — the inside of your helmet's
  visor, decorated as you like. It shows in **every view** (first person, third person, flying in space), sits
  **behind** the hotbar, the vitals, the chat and the messages so it never hides them, and is left out of photos; it
  disappears in menus, cutscenes and while you look through the binoculars. It works on every graphics setting and in
  the browser.
- **Designing it:** in **Appearance** (in a world) or the main menu's **Avatar Designer**, open the **HUD frame**
  tab. A frame is painted as **four 32×32 tiles**: the **corner** (mirrored into all four corners), the
  **top edge**, the **side edge** (mirrored to the right) and the **bottom edge** — the edges repeat along the screen,
  so the frame fits any screen shape. Same tools as for the figure (fill, undo/redo, colours); keep the bottom light,
  your hotbar lives there. A small screen beside the canvas shows the frame live.
- **Settings** (in the HUD frame tab): **Frame: on/off**, **Size** (small, medium, large) and **Opacity** (60 / 80 /
  100 %). They apply at once and hold for every world.
- **My frames:** the column on the right keeps up to **eight** of your own frames, separate from your outfits (save,
  rename, delete after asking, wear). **Templates**: **Visor rim** and **Starlight** for everybody, and the **Christmas
  lights** — a fir garland with a twinkling string of lights — once door 12 of the **Advent calendar** is open in this
  world. A template is loaded as a copy you can paint on. When you unlock the Christmas lights and wear no frame yet, you
  get them straight away (a message says where to change or switch them off). The lights twinkle; with **Reduced
  effects** they stay still.

### Emotes and body language
- **Hold P** (rebindable) and a wheel of nine gestures opens: **Wave, Nod, Cheer, Point, Shake head, Dance, Clap, Sit
  down, Bow**. Point at one and let go — or just tap P, then click a gesture (the middle closes the wheel). On a gamepad and on a tablet the wheel is in the action list. You see your own
  gesture in the third-person view (**V**).
- Players near you see it (within about 48 blocks, and on the same side of a ship's hull). You can play one gesture
  about every second. **Sit down** lasts until you move — or pick it again to get up. Each gesture makes a small
  sound that the players near you hear from where you stand (not while you are cloaked: a hidden figure tells nothing).
- **Wave at a villager** and they wave back and say hello — if they are awake, not busy, can see you and are not
  angry with you.
- **Fire or swing a weapon next to people** and they jump (an idea of Justus): the nearest ones throw both hands up,
  open their mouth wide and call out — "Watch out!", "Not here, please!", or they ask whether you are related to a
  certain bounty hunter. They are startled, not afraid: nobody runs away, nobody can be hurt, and a few seconds later
  everybody carries on — for those few seconds they stand still and look at you, even one who was walking somewhere.
  A burst of fire is one fright: the people of one place rest for about twelve seconds, whoever shoots, and the same
  person does not call out again for a while. The fist and tools startle nobody — a drill or a mining beam neither.
- **Speech bubbles have a frame**: what a villager says floats above them on a dark, rounded plate with a light edge,
  so it reads over any wall or floor. The message line at the top of the screen sits on a plate too.
- Figures show more of what happens to them: a player who is hurt **flinches**, one who is defeated **sinks down**,
  one in water **swims**, and everybody gives a little in the knees on landing. Faces **blink**, and a mouth moves
  while its owner speaks. **Villagers show how they feel**: two brows, eyelids and a mouth that smiles, laughs or sinks.
  They look at you for a moment when you come near and then go on with their day; two who chat look at each other, and in
  a conversation the head goes with the words: a nod, a tilt for a question, a slow shake for a no.
  (A pixel face you drew yourself stays exactly as you drew it.)
- Where the sun's shadows do not reach — under a roof, underground, aboard, at night, and on the *Potato* preset —
  figures and walking animals stand on a small **soft shadow**, so they no longer seem to float.

### Death & respawn
- At 0 health you respawn at the ship's **Medbay heal-tank** (vitals restored); a salvage capsule may drop
  at the death site to recover cargo, per the active rules. Your **credits** are never lost on death: they are not
  an item, so they stay with you (in Hard Survival too).
- Did it happen while you flew over a planet? Then your ship stands at its last place on that world, or on a landing pad, and the capsule
  waits there.
- Alive but stuck? You never have to wait to suffocate — see *Back to my ship (stuck on foot)* above.

#### Hard Survival: falling and being brought back (an idea of Justus)

**Hard Survival** is the fourth mode of the new-world screen, for players who want it hard: extremely many machines
and robbers, many enemies in space and hard environmental hazards. Oxygen and hunger run down as fast as in Explorer. In
worlds created from 2026-12-30 on, new machines also come sooner: 10 to 20 seconds after one is gone (elsewhere 20 to 45),
plus a pause of 5 seconds after a kill (elsewhere 10) — never more of them at once. A Hard Survival world you already had
keeps its own rules and its pace. And a death is different:

- If you die on foot on a world, you do **not** wake up at your ship. You have **fallen**: your things stay where it
  happened (the salvage capsule), and you **watch** — you fly freely over the world (as in the observer view: WASD,
  Space/Ctrl, Shift fast), nothing hurts you, no enemy and no other player sees you, and you cannot touch anything.
  You can still chat.
- **Another player brings you back**: with a **field medkit** used within a few blocks of the place where you fell.
  You stand up right there, with part of your health (45) and with the cold or heat meter empty. A light pulses at
  the place, and everybody is told in the message line that you have fallen. While you watch, your jetpack and your
  cloak are off, you pick nothing up, no door opens for you and no sleeper wakes; the game can still be paused.
- **Nobody left who could help?** Playing alone (or when the others have left), a banner counts **60 seconds**
  down; then **Interact** (**E**) starts you again at your ship. If **every** player has fallen, all of them can
  start again at their ships at once — and so can everybody who is watching when an admin switches the world to
  another mode (a medkit no longer brings anybody back then).
- A death in space flight, on a spacewalk, inside a ship or on a station, and a defeat by another player, work as
  in every other world. Leaving the game while fallen puts you back at your ship.
- **No tool left? Use your fist** (also an idea of Justus). Only in Hard Survival, hard material such as wood or stone
  gives way to the **bare hand** too: hold the mining button with nothing (or a block or food) in your hand. It takes long —
  a stone about **nine seconds**, three times as long as with the wooden pickaxe, however fast you click — and
  every hit **hurts a little — more, the more cracks the block has**: a log costs about 6 health, a stone about 21.
  With hardly any health left (10) your hand refuses, so the fist never kills you. Everything a wooden pickaxe breaks
  works; harder material, such as titanium ore, still needs its drill. A wooden pickaxe is made by hand and spares yours.
- The world options you set for the world still apply; the mode sets *Alien enemies* and *Bandits* to Extreme,
  *Environmental hazards* to Hard, *Oxygen use* and *Food use* to Slow and the death rule on top.
- **The Guardians hit harder**: on the ground they do **1½ times** the damage of every other mode — the robots, the
  Guardian giant and the Guardian train's cannons. The small scan-drones and the ships in space do not.

---

## 6. Editors (main menu → Editors)

**One frame for every editor.** Every editor — ship, station, village, texture, appearance / avatar, forms, my
tools, the shape designer, block paint, item & recipe, material — looks and works the same way:

- **The header bar** at the top: **Back** top left (the only way out of an editor), the editor's name with the work
  you have open, then **Undo / Redo**, **Load** and **New** where the editor has them, **Submit** where it can send to
  the developers, and the one filled button **Save** with a small line under it that says what saving does here
  ("for your new worlds", "on your character", "for this block in your worlds" …).
- **Nothing gets lost.** What you have not saved yet is kept as a **draft** all the time; the next time you open the
  editor it asks "Continue your draft?" (**Continue your draft** / **Start fresh**). The title line says "Not saved
  yet" while there is unsaved work. Loading or starting something new over unsaved work asks first, and every
  permanent action (deleting a kit, a form, an outfit, "back to the original") asks first too.
- **Undo / Redo** in every editor (now also in the ship and the station / village editor): the header's arrows,
  `Ctrl+Z` / `Ctrl+Y` (`Ctrl+S` saves).
- **Esc / pad (B)** closes only what is open inside the editor — a picker, a dialog, a panel, the pad's build view —
  never the editor itself.
- **Removing without a middle click:** the tool switch **Place | Remove** at the top of the left card, or **Delete** /
  **X** (the middle click still works; the form, tool and shape editors also toggle with **E**).
- **The status bar** at the bottom colours its messages — blue for information, green when something worked, amber
  for a warning, red for an error — and shows no file paths; on the right it names the keys for what you are doing.
- **Cards:** tools and palettes on the left, the work area in the middle (nothing lies on it), the settings of what
  you are making on the right.

The ship, station / village, item & recipe and material editors **export a JSON bundle**; a developer folds it into the
game data with the matching Python merge tool (review the diff, translate locale placeholders, commit) — the status
bar names the tool after an export. Shared build-room controls (Ship/Station/Village 3D editors): **hold Right-mouse**
to look, **WASD** to fly, **Q/E** (or Space/Ctrl) up/down, **Mouse wheel** zoom (dolly along your view), **Shift**
faster, **F** frame the build (or the floor centre when nothing is placed yet), **Left-click** place (or remove, with
the Remove tool), **Middle-click**, **Delete** or **X** remove, **R** turn. A translucent ghost shows where a click lands **and what it leaves there**: the block in the
form it will take (a bed as head + foot), the **door** the game will hang (turned by the wall beside the cell,
as wide as the gap), or a marker's silhouette (a figure on an NPC post, a board, a chest, a terminal, a plate on
the floor for an area marker, the ship hatch's frame, a ship station's decor). Green = fine; red = occupied,
out of bounds, or a door with no wall beside it / no two free cells above it — the status line says why.
Placed doors, silhouettes and decor are drawn in the build and re-fit when a neighbouring cell changes. The
floor grid marks every cell with a brighter line every 8 cells. The palette on the left has a search box
(typing there never moves the camera) and a scrollbar.

**Form brush.** The block brush's *Form* row opens the same form grid as the in-game Shape action. *Automatic*
(the default) gives a block its own form, exactly as the game stamps it when you place it in a world: a bed is
placed as head **and** foot (removing one half removes both; refused where the foot would not fit), a campfire
as a slab, a rug as a sheet, a flower pot as a pot, a ladder as a plate against the wall you clicked (a pole
with no wall), stairs and the stretcher in their forms. *Cube* is an explicit choice. **Doors** are placed as
door **markers** (Station / Village editor) or door **elements** (Ship editor): click the doorway's floor cell —
the game finds the wall and the width. Door *blocks* are no longer in the block palette (they stamped as a
solid wall); only the Station editor keeps them as **hull airlock** blocks, the airtight block in a station's
outer hull.

**The three editors that need no developer** — what you make in them is yours at once, on any install:

- **Texture Editor.** Every texture of the game on a 64×64 pixel canvas: block tiles, the picture tiles of
  furniture (bed, campfire — with the areas each face uses drawn in), plants, torches, creature hides, avatar
  fabrics, the leaves and frames of **doors**, the parts of **factory machines**, the **Guardian's machines** on the ground
  and, in **icon mode**, the item icons. A block texture with several frames **plays in the world** — a campfire can really flicker.
  - **The tool bar** (the middle card, under the canvas): **Brush (B)**, **Fill (G)**, **Pick (I)**, **Eraser (E)**,
    **Line (L)** and **Box (R)**; below them one row with the **brush size**, **Symmetry ↔ / ↕** (paint mirrored as you
    draw) and **Flip ↔ / ↕** (mirror the whole picture), and one row to **shift** the picture in four directions and
    adjust its **Light**, **Contrast** and **Colour**. The frame column holds **+ Frame**, **− Frame**, the frame steps,
    **Speed**, **Play**, **Parts** (the areas each face of a furniture picture uses) and **Fill everything**. Up to eight
    **animation frames**. Keys: **X** swaps the two colours, **[** and **]** change the brush size, **Alt+click** picks a
    colour, the **right mouse button** erases; undo and redo are in the header bar (see the frame of every editor above).
  - **Soft tools** (the box at the bottom of the left card): a **Soft brush (S)** that paints with a soft edge blending
    into what is there (right button: erase softly), a **Smoothing (M)** brush, **Smooth all**, **Calm all** (every colour
    a quarter of the way toward the picture's average — press again for more), **Make seamless** (bends the brightness
    near the edges so the tile repeats without a visible line; the status line says how strong the seam was before and
    is now) and **Brightness only** — for the textures the world colours itself (plants, leaves, bark): the canvas shows
    grey and you paint only light and dark. Every action is one undo step.
  - **Calm when saving** (0–100 % in steps of ten, in the same box): at 0 % your texture goes into the game exactly as
    painted. Above 0 % the saved texture is made that much calmer; your painting itself stays as it is on your computer,
    and the editor brings it back when you open that texture again (as long as the game still shows the version you
    saved). In the world, a texture you painted is shown as painted: the game never calms or mirrors it on its own —
    the three variants of a ground block only differ a little in brightness.
  - **The preview shows what the world shows.** A block tile stands as a **wall of 3 × 3 blocks** built and lit like the
    world — the ground blocks in the variants and turns the world uses, with relief and soft edges — and follows your
    brush as you paint. A plant shows as three crossed pictures; for a texture the world colours, **World colour n of
    3** steps through three example colours. **As in the world / Pixels only** switches between that view and the bare
    pixels; the choice holds for every editor until you close the game. The **Tiled 3×3** view still shows how a tile
    repeats, and the 3-D preview the real shape of furniture.
  - **The Guardian's machines** stand in a group of their own, *Enemies – the Guardian's machines*: the robot, the jetpack
    robot, the hunter, the guard of the core, the training robot, both scan drones and the tank spider, each with its
    **plates**, **joints**, **edges and claws**, some with **stripes**, the spider with its **tank**. You start from the look
    the machine has now, and the preview shows your picture on the machine itself. Machines that wear the same plates change
    together: the laser robot with the robot, the legionary with the hunter, the Archive Guardian with the guard of the core.
    *All machines – base pattern* is the pattern under the plates of all of them. The red eyes stay red, so you always
    recognise a Guardian machine. The giant Guardian is built of blocks and takes the textures of those blocks.
  - **Save** ("for this block in your worlds") puts the texture into *your*
    texture pack (a folder next to your settings; PNG files you can also edit in any paint program — *Open
    folder* / *Reload folder*); **Remove mine** brings the shipped one back (after asking); **hold "Before"** to compare;
    **Copy / Paste code** shares a texture as text. A block tile can never get a hole — the editor fills it, so
    nobody can paint themselves an X-ray view. The editor also opens **inside a world** (Character tab →
    *Textures*), where a **world admin** additionally gets **Publish for everyone** / **Take back**.
  - **World textures:** what an admin publishes is shown to everyone in that world and **wins over your own
    pack** there. Two switches in the Character tab are yours alone: *Use my textures* and *Show this world's
    textures* — the second one is the way out if you do not like what a world shows. The world option *World
    textures: Admins / Off* decides whether admins may publish at all. `/reporttexture <key>` flags a world
    texture for the operator; admins remove them with `/texturewipe <key | player | all>`.
  - **Submit to the developers:** offers your texture for the game itself. You give it a name and a
    **nickname** (please not your real name — or choose *No name*), may add a note, and tick three boxes: you
    painted it yourself, the developers may use, change and distribute it with the game, and you are at least 16
    or your parents agreed. Click a sentence to tick its box. If you press *Submit* while a box is still empty,
    nothing is sent: the dialog tells you to tick all three and marks the empty boxes in amber. Sent are the
    texture, those texts, the game version and an anonymous id for the
    answer — **no e-mail, no location**. The developers look at every submission by hand and answer you **in the
    game**; a submission that is not adopted is deleted after twelve months at the latest.
- **Form Editor.** Design the forms your shaping tool places — with a large layer canvas, undo, mirror, shift,
  a turntable preview in **any material and dye**, and a library that lists every form (duplicate — saving under a new
  name keeps the old one —, rename by
  saving under a new name, delete). The left column holds *My forms* above and the **material list** below —
  every material with its picture, with a **search field** on top; the material only dresses the preview (in
  the world a form takes the material you make it from), and the editor remembers it. The *Size in blocks* steppers make a form span **several blocks** (up to
  3 × 3 × 3, at most eight); the canvas then shows the whole form from above with neighbouring blocks shaded
  differently, and the budget line counts the most detailed block. It writes the same *My forms* library the
  shaping tool reads, so everything appears in the world as before. The **Colour slot** palette (Main · Second ·
  Accent · Dark · Glow) paints parts of a form in other shades of its block — see *Designing your own forms* (§5) for
  what each slot does. The turntable shows the form with its material's real texture, lit like the world, and with the
  soft edges the world gives it; **As in the world / Pixels only** switches to the plain view.
- **My Tools.** Give your drill, pistol, blade, scanner or gadget (binoculars, camera, medkit …) **a look of your own**: a small coloured voxel model
  from fifteen colours, each of which can glow. Click a colour and paint. **Start from the standard tool** puts the tool you
  know onto the canvas, so you can simply recolour it; a tool bigger than the canvas (a sword, a spear, a rifle) is a bit shorter
  there. One undo takes it back. The look belongs to **you**, not to the tool — everyone sees
  it in your hand from the next time you enter a world, it changes nothing about what the tool does, and a
  tool you hand over shows the new owner's look. Up to sixteen tools; *Back to the standard look* undoes it (after asking) —
  for the other players too, from the next time you enter a world. A look can have up to 256 parts; the line under the
  colours counts them. With more than that **Save** keeps nothing and says so: use larger areas of one colour. You hold the
  tool at its grip whatever you paint, a drill you recoloured still turns its tip, and on a spacewalk you see your look too.

All three work with a **gamepad**: the stick moves a cell cursor, **(A)** paints or adds, **(X)** erases,
**(Y)** picks a colour, the **d-pad up / down** walks layers or frames, **RB** undoes, **Start** switches
between the canvas and the buttons, **(B)** steps back.

**Load — start from an existing design.** The **Load** button in the Ship, Station and Village editors opens a
sectioned list: **Built-in ships** (every shipped ship type that has a layout — scout, Guard Fighter, corvette, courier,
hauler, thunderbolt, deathblock, hammerhead and the two Guardian hulls; the starter is a code-built box and is not listed) or
**Built-in templates** (the shipped stations / settlements), **Your templates** (what you already saved to the
user-content folder) and **Your designs** (your export bundles). Loading fills the build room *and* the side
panel (name, stats, craft cost, tier, pack …) and frames the camera on it; if something is already placed the
editor asks before replacing it. A built-in template is loaded as a **copy** (key `<name>_2`) — the original
stays in the game, your copy is added next to it. Cells the palette does not know are counted and named in the
status line instead of vanishing.

**Ship editor — turning a form.** Pick a form for your block, then **R** turns it and **T** tips it over onto any of its six
sides (or use *Turn* and *Tip over* in the side panel). The see-through preview shows how it will stand.

**Ship editor — engines and hull plates.** Engine blocks that touch each other become **one** big nozzle, and the flame comes out
of its middle. Leave the blocks right behind them empty: only an engine that is open towards the stern gets a nozzle. An engine
block in the shape of a cannon barrel or a cannon muzzle is a gun and has no flame. The game also lays raised **plates** with
grooves and vents over plain metal on the outside of your ship. They are only drawn, you cannot bump into them, and they leave
room for windows, doors, posters and everything you build there. Metal hull you dye looks like painted hull with the same plates.
The editor shows both while you build. On the Potato preset the hull stays flat and the nozzle is a simple ring.

**Ship editor — interior frame.** A translucent cyan box marks the **cabin**: the volume the game walks,
floors and roofs. Set its width / length / height with the *Interior* steppers; wings, engines, nav lights
and antennae may sit anywhere outside the box (that is how the shipped ships are built).

**Station / Village editor — the Advanced switch.** The right card starts in the plain building view: name, size, where
the village stands (surface / underground), *Show as a ruin*, *As in a new world*, and the block you hold. The developer parts — generator
entry, ports, sources & previews, landmark, giant ship, civilization, stamping and brush colours — sit under **Advanced**
(the switch at the top of the right card; the editor remembers it), and the palette hides the developer tools while it is
off. A developer design (a module, a landmark, a giant ship, an entry, a civilization) always shows its sections. The
editor's checks ("the entrance leads into a wall", port problems …) now speak your language, in the status bar. The
**Kits…** window opens in the middle of the screen, and *Delete kit* asks first.

**Station / Village editor — procedural starting point.** Pick a size tier (stations up to *Colossal*; the line
under the stepper tells you how big the game's own generator builds that tier), set a **Seed** (or **Reroll**)
and press **Generate**: the same generator the world uses builds a station / settlement of that tier into the
room, markers included, ready to edit and save as a template. Villages use the **Surface block** field as their
material (e.g. `grass`, `sand`, `stone`). The **…** button next to *Generator* lets you pick **any** of the game's
structure generators instead — a bandit camp, a lodge, a monument, a wreck, a vault, a ruin, a derelict station and
many more (the Village editor offers what stands on or under a planet, the Station editor what floats in space). Each one
shows its own settings (a size, a style, a switch …); where a generator can build its structure both whole and worn,
**☑ As in the world** shows it decayed the way the world builds it, unticked it comes out intact. Everything it builds
can be edited and saved like your own design.

**Station / Village editor — generator entries.** *Use as → Generator entry* saves no blocks at all: it saves a generator
with its settings, weight, pack and planet types. In every new world it builds a fresh structure with that world's own
seed, so no two look the same. Pick the **Pool** it joins (the Village editor: *Settlements*, *Underground* or
*Landmarks*; the Station editor: *Stations*); the room shows what the generator builds with the seed of the form
(**Update the preview**, or **Reroll**). Changing a setting does not rebuild the preview — press **Update the preview**
when you want to see it; the camera stays where you put it. A *Landmarks* entry also has the landmark switches (*needs
air*, *inhabited worlds only*). **Load** lists the game's own entries and yours, marked ⚙. A generator entry and a design
can't share a name: if one of the other kind already uses the key, *Save* says so and saves nothing — pick another key.
An entry whose generator this version doesn't know (or that doesn't fit its pool) says so when you load it; pick a
generator with **…** before you save it.

**Station / Village editor — preview and stamping.** **Quarter turn ↻** shows your design turned the way the game may turn
it in a world (four turns bring it back), **Show materials** shows the planet materials (*Wall*, *Roof* …) as the blocks
they become with your surface block, and **Show as a ruin** — for a whole settlement and a landmark — shows how the
game would let it fall. The switch **As in a new world** shows your design (or its ruin, or a generator entry) with the finer look
newly created worlds give their buildings: cut edges, slopes, window sills and small parts. Your design itself stays plain, and
that is what is saved and sent: the game adds the look by itself wherever it builds. A single module can look a little different
between its neighbours, and log walls stay as they are. Nothing can be changed while a preview shows; *Back to the design*
(or the switch) brings it back.
**▸ Stamping: what the world does with it** opens a list of everything the game does when it places your design: where
and how it sits, what the planet materials turn into, the furniture, turning, the ruin, every chest (where, how likely,
what is in it), sounds and animal dens, who lives there and how much room other buildings keep. The palette only offers
what your kind of design uses (the **Keep** brush only where a building can fall into ruin, **Cavity** only for a
landmark, ports only for a station kit module …). If the design still holds something the game will not use, *Save*
says so in the status line and saves anyway; planet materials in a station kit module are refused, because they would
turn into air there.
**Protection** (every *Use as* form of a whole structure — a settlement, an underground structure, a station, a landmark,
a generator entry; not a kit module, which follows its kit): *Auto* keeps the game's rule for that kind (the line under
it says which — an inhabited settlement and a station are protected, a ruin and an underground structure are open, a
landmark is protected while it stands intact), *Protected* means nobody but an admin can mine or build there, *Open*
means everyone can. It applies in worlds created since generation 39; the stamping list shows it.

**Village editor — whole settlement or building module (Use as).** Every settlement template is either a **whole
structure** (the default: world-gen may drop the complete settlement onto a planet exactly as you built it) or a
**building module**: set **Use as** to *House*, *Market*, *Mission board* or *Greenhouse* and the procedural
settlement builder uses your building for one plot of that kind — in hamlets and villages when the tier is
*Hamlet* / *Village*, in towns and cities when it is *Town* / *City*. The size line under the tier then shows the
plot envelope it must fit (6 × 6 blocks, up to the tier's storey height). The *City …* roles are 32 × 32
districts of the G.D.S. city (tier *Metropolis*). Place the markers the role needs (an inhabitant, a vendor, a
mission board, a door); a missing vendor / board / inhabitant is added automatically over the module's centre.
Put a **Room** marker on the floor of any room you want furnished: the game floods that floor and places a bed,
a table and chair, crates, a plant and a light in the settlement's style (in worlds created since generation 54 also
the carpet, armchair, sofa, stools, bookcase, planter box, shelves and lamps of the cosy rooms), keeping the door lane
and the residents' spots clear — procedural buildings are furnished the same way. How often modules appear follows the
world option *Settlement templates* (*Off* disables whole templates and modules alike); a world keeps the
layout it was created with. The option is the **share of hand-built settlements** in a new world: *Very rare* 5 %,
*Rare* 15 %, *Normal* 40 %, *Frequent* 75 % — every other settlement is put together from a kit (*Station templates*
works the same way for stations).

**Village editor — Underground.** A whole settlement has the toggle **☐ Underground (never on the surface)** under the
planet types, and the **Kits…** panel has **☐ Underground** for settlement and city kits. An underground structure is
never placed on the surface: on worlds created since generation 35 it may turn up **buried** instead — rarely, on the
planet types you chose (the world option *Vaults* scales how often; *Off* = never). The game carves a sealed cave around
it, with a walkway on every side, and builds a stone shaft with a ladder and a small iron vent tower on the surface, so a
player can find the way down. It is built exactly as you made it — doors, crates and loot, Crystal Net devices — but
nobody lives there: an underground structure is a find, like a ruin, and every block is free to mine. The buried G.D.S.
ruins (see *Buried G.D.S. ruins & Ressaw*) are the game's own underground kit. Stations cannot be underground.

**Village editor — Landmark (Use as).** The third value of **Use as** is *Landmark*: one giant building that stands on a
planet on its own. The room is **256 blocks** a side. The form sets whether it **stands as a ruin** (and how: walls and
towers, lattice work, or a mine with cave-ins; how strongly), where it may stand (*only on planets with air*, *only on
inhabited planets*), the **ground row** (the row that lies on the ground — everything below it is dug into the rock)
and **where it stands**: *On the ground*, or *A span over water or a valley* — a bridge: the game only puts it where its
middle third crosses water or a valley at least 12 deep and both ends rest on dry land at the ground row (no such place
→ it does not stand on that planet). An intact landmark keeps its keepers (vendor and resident markers are staffed); a
ruin has nobody. **Ruin zones** (while it stands as a ruin) let parts of one building fall in their own way — a lattice
tower on a stone pyramid: *Add* a zone, set its two corners with the palette tool **Ruin zone (two corners)** (two clicks
in the room) or as numbers, and step its style (*As the landmark*, walls and towers, lattice work, a mine) and strength
(*Auto* = the style's own); where zones overlap the first one wins, at most a few per landmark; the zones show as coloured
wire boxes, the selected one thicker, and **Show as a ruin** honours them. **Show as a ruin** shows what the game
will make of your building — the same way the game does it; *Reroll* shows another one, *Back to the design* brings
your building back (the preview is never saved, and nothing can be changed while it shows). New in the palette: the
**Keep** brush (click a block: it stays standing in every ruin, shown green), the **Cavity** brush (the tunnels and
caverns under the ground row, shown pale blue), the markers **Sound** and **Animal den**, and **Marker settings** —
click a chest, a vendor, a sound or a den with it to set what is in the chest (fixed items like `iron_plate:2-4`, or a
random pick from a loot list, the chance that the chest is there, hidden under a stone), what the vendor sells, how far
the sound carries, and which animals live there. *Save* writes one file; it can appear in your next new world.

**Station / Village editor — kit modules, ports and the seal.** Set **Use as** to *Kit module* to build a piece of a
modular structure. Type the **Kit** it belongs to (or pick one with **Kits…**) and pick the **Function** (**…**): a
station module is a *Hub*, *Corridor*, *Crew cabins*, *Canteen*, *Bar*, *Market hall*, *Mission office*,
*Medbay*, *Hydroponics*, *Storage*, *Hangar* or plain *Room*; a town module takes the plot / district roles
above. Mark where another module may dock with the **port brushes** at the top of the palette — *Port: door*,
*Port: wide* and *Port: ladder* (floor / ceiling, the composer drops a ladder into the shaft). Left-click paints
the port onto an existing wall block, middle-click with a port brush clears it again (the block stays); the
**Port door** stepper chooses what fills the opened joint (*Slide*, *Energy*, *Hinge* or *Open*). A port is a
rectangle of wall blocks on one outer face with air behind it; two ports dock when their tag and rectangle match
on opposite faces. Put a **Cabin** marker where each resident sleeps (one cabin per crew member) and **Lounge**
markers on canteen / bar seats. **Check seal** flood-fills from outside: every cell where open space would reach
the inside turns red — a station module with a leak or a broken port is never saved. **Assemble** runs the real
composer with the kit named in the field and the current **Seed** and loads the result as a whole structure to
walk through (your own templates are included), so you can see how the pieces fit before you start a new world.

**Village editor — planet materials, style, taverns and workshops.** The *Planet materials* section of the palette holds
*Wall*, *Accent*, *Roof*, *Floor* and *Path*: build with them and the game puts the planet's own material there when the
module is stamped — a village wall becomes sand, ice or grass, a town wall iron; the accent is crystal for aliens. With
*Use as* on *Kit module*, the **Built for** stepper marks a module for *Humans* or *Aliens*; a kit only puts the
settlement's own kind into its plots. *Tavern* and *Workshop* are functions of their own (they take a house plot): put
the **Innkeeper** or **Craftsman** marker into the room and it is furnished as a tavern (counter, tables and chairs — the
residents' evening seats) or a workshop (workbench, forge, crates). Every building people live in needs a room with a
**Room** marker and space for a bed. Kit modules of the shipped kits are 8 × 8 blocks; the size line shows the storey
height they may use.

**Kits…** (right under the *Use as* row — on the *Kit* row of a module — in both modes) opens the kit panel: every shipped kit of the editor's kind plus your own.
The **…** button beside a module row opens the module picker — every module of the kit's kind with its function, tier,
size and style, filterable. A kit has a key, name, kind
(*station*, *settlement* or *city*), size tier, weight and planet types, how many modules it uses (min / max)
and one row per module: minimum and maximum copies, *Required*, draw weight and whether the composer may rotate
it. Station kits also name a start module and a maximum extent, and how many **Solar wings**, **Antennas** and
**Domes** the station gets on the outside (0 = none; **Assemble** shows them, blue solar cells included). Settlement kits
pick their **Layout**: *Plot grid* sets the classic grid (columns, rows, plot stride, building size, storeys, *Modules
only*); *Grown grid* and *Grown* set the **Main street** width, the largest **Setback** of a house from its road, the
**Extent** (box size, 0 = by size tier) and **Flat** (stay on one level instead of following the ground); *Grown* also
switches the village **Forms** the kit may take (street, green, round, cluster, crossroads, riverside). The rows below
the layout change with it. City kits set the district grid, district size, street width and height; the **district map**
is a grid of letters — click a district to step it through *P* plaza, *R* housing, *M* market, *H* hall, *G* garden,
*T* tower, *O* open ground and *.* no district. **Grown city** shifts every other row of districts by half a district,
runs the wall along the outline and grows a suburb from the **Suburb kit** outside every gate.

The **Function** of a kit module is a pick list (**…**), and the farm functions *Field*, *Garden* and *Pen* join it
(they take a house plot in a plot grid and go to the edge of a grown village). A module without a door marks the side
that should face the road with the **Entrance** marker. In the village editor's *Generate*, the settlement source previews
a grown kit on **Ground** *Flat*, *Slope* or *Hills* and in a **Village form** of your choice. **Save kit** writes it to the user-content folder (live in the next
new world, drawn from the same weighted table as the complete templates) and an export bundle for
`tools/merge_structure.py`. Saved worlds keep the exact composition they were created with — reloading never
rebuilds a station, village or city differently.

**Textures.** Placed blocks show their real block textures (dye and glow tint them like in-game); station tiles,
ship elements and interaction markers are drawn as plain colour swatches so they stand out.

**Submit — your ship, station, town or skin for the game.** Next to *Save* in the Ship, Station and Village editors
(and next to *Export skin* in the Avatar Designer) sits **Submit**. It sends what you built to the developers together
with a picture the editor takes of it, in the same dialog as the texture editor's *Submit to the developers*: a name, a
**nickname** (please not your real name — or *No name*), an optional note and three boxes to tick (you made it yourself,
the developers may use, change and distribute it with the game, you are at least 16 or your parents agreed). Sent are
the design (a ship's `ship.json` + `layout.json`; a station or town module's `structure.json` + `layout.json` and, for a
kit module, its kit; a skin's colours, face and paintings), the picture, its name and **every text in it** (ship name
and description, signs and device labels), your nickname, your note, the game version and an anonymous id for the
answer — **no e-mail, no location**. A person looks at every submission by hand before anything goes into the game; the
answer reaches you **in the game**, and a submission that is not adopted is deleted after twelve months at the latest.
The Station / Village editor first runs the same checks as *Save* (ports, seal, door lanes) and does not send a module of
more than 60 000 cells; a design that is still too big after packing is refused with a message too. A ship that is
still one of the game's own ships **block for block** (you only changed its values, name or cabin size) is not sent: the
status line says which ship it still is. The same goes for a station or town building that is still one of the game's
own, block for block — with every sign text and device setting (only its name or tier changed). Build, remove or paint
at least one block (or write your own sign), then *Submit* works. Without a connection the submission waits and goes out
the next time you start the game.

| Editor | Designs | Export → merge tool |
|---|---|---|
| **Ship Editor** | Custom ship types (hull, viewports, lights, engine, hatch, station tiles) | `ship.json` + `layout.json` → `tools/merge_ship.py`; Save also writes `usercontent/ship_types/<key>.json`, so your ship can fly past as a trader or a pirate in your own worlds (see below) |
| **Station Editor** | Space stations or station kit modules (hull/glass/light + hangar/vendor/mission/heal/quarters/console/cabin/lounge/training markers, docking ports) and station kits | `structure.json` + `layout.json` (+ `kit.json`) → `tools/merge_structure.py` |
| **Village Editor** | Settlements/villages or their modules (walls, windows, ladders/stairs, lamps + vendor/mission/NPC markers) and settlement / city kits | `structure.json` + `layout.json` (+ `kit.json`) → `tools/merge_structure.py` |
| **Avatar Editor** | Player skin (per-part colours, pixel face, body paintings + gear preview) and up to eight saved **outfits** | `skin.json` (the whole look) → `tools/gen_pioneer_skins.py --from-skin` — an adopted skin becomes a pioneer's look (Apply also saves locally) |
| **Item & Recipe Editor** | Items (stats, tool/weapon properties, worn + eaten effects) + recipes (station, inputs) + optional blueprint gating | `content.json` → `tools/merge_recipe.py` |
| **Material Editor** | Block materials: paint a 64×64 tile, set mining (hardness/tool/drops), palette section, dyeable/shapeable, look (gloss/metal/glow/colour), world spawn (frequency/depth/world-type) | `material.json` + `texture.bytes` → `tools/merge_material.py` |

**Your ships in your worlds:** every ship you save in the Ship Editor also goes to your user-content folder. The next
time you start a game, it can come by as a trader's ship or a pirate's ship. A ship wider than a landing pad (17 × 17)
only flies past and never lands. **Load → Your ships** opens it again. A few names belong to the game (`custom`,
`starter` and the game's own ships such as `scout`): a ship saved under one of them goes to your worlds as `<name>_2`, and
the status line tells you. Your ships don't appear in the build menu at a ship station in this version.

**Avatar Editor outfits:** the **Outfits** panel beside the controls keeps up to eight named looks
(colours + pixel face + body paint). Type a name in **Skin name** and press **Save outfit** to store the
look shown on the figure (a new outfit, or an update of the one that already has that name); click an
outfit to load it back onto the figure, **Rename selected** renames the highlighted one to the name field,
✕ deletes it. Only **Apply** changes the avatar you wear in the game — loading or deleting an outfit never
does — so the same look stays on your avatar until you apply another one. The same eight outfits are also
reachable **in the game**, in the Appearance screen's outfit column, where clicking one puts it on straight
away (see §Appearance).

**Material Editor painting:** Left-click paints with the selected swatch, Right-click erases to the base
colour; Fill/Flat/Clear and an RGB base-colour picker are in the side panel. "World type" targets which
planets get the ore: any / airless / with-atmosphere / single-biome / multi-biome. Under the frequency
stepper the editor shows what the generator will actually do with that number — it scales and caps the
raw value, and a vein that starts within 8 blocks of the surface is deliberately twice as dense.

**Item & Recipe Editor keys:** recipe inputs, unlock costs and "places block" are checked against the
loaded game content when you save — an unknown key is reported instead of being written into a bundle
that would later stop the game from starting. A new item that does not place a block also needs an icon
(`client/Assets/Resources/icons/item_<key>.png`, see `tools/ai-assets/gen_icons.py`); the merge tool
reminds you.

---

## 7. Chat & admin / cheat commands

### Chat
- Press **Enter**, type, **Enter** to send. Normal chat requires a **radio
  worn** in a module slot of your suit (**Inventory → Suit**) — in your hand, on the quick-bar or in the backpack it
  does nothing, and the server says so ("Your radio must be worn …"). Messages are rate-limited and length-capped.
- **`/pos`** (#2993) prints where you are: the world's name and your block coordinates (**X · Y · Z**). It needs no
  radio and works offline; aboard, in a station or in space it says there are no coordinates there.
- **Tab → Alliances → Radio** sends a line too and shows your radio: the one you wear and how far it reaches, or a
  warning when none is worn — with a radio in your backpack (or, aboard, in the hold) a **Wear …** button puts it
  into a free module slot right there.
- **The chat window.** Enter opens a **big window in the middle of the screen** (half see-through, so you still
  see the world around it) with everything said this session — the last 500 lines — a title row with **×**, a
  hint row and the box you type into. **Enter** sends a line and closes the window; after a **command** (a line
  starting with `/`, such as `/help` or `/tp`) the window **stays open** so you can read the answer — **Esc** (or
  **×**) closes it. The mouse is free while it is open: the **mouse wheel**, **PageUp/PageDown** or the
  **scrollbar** page back through the history, and when new lines arrive while you are reading further up, a
  **"New messages ↓"** button takes you back down. While the window is open the crosshair and the "Use" prompt step
  aside (you are not moving anyway), and if something hurts you, what it was is written into the chat as a red line.
  The window makes room for **VEGA**: while she is talking it moves to the right of her speech panel. A menu, a
  cutscene, a landing or launch, the death screen or a question (launch? trade?) closes it.
- **Incoming lines** show in a small column at the left edge while the window is closed, and **fade out on their
  own** a few seconds after the last line (lines you already read in the window do not come back there). When a
  long answer does not fit, a dim ▲ row says so — press Enter to read it all in the window. Prefer the column always
  visible — or never? **Settings → Display & HUD → Chat display** offers *Fade out / Always on / Off*, and **J**
  hides/shows it on the spot for the session.
- **With a gamepad** (d-pad ▲) the on-screen keyboard opens and the chat window sits above it, showing the latest
  lines; after a command the keyboard comes back for the next one, **(B)** closes both. **On a touch screen** the
  window stays in the upper half, above the device's keyboard (in a tablet browser: tap **CHAT** again for the next
  line after a command, **×** closes the window).
- **Kept friendly by default.** The server screens every line before it is relayed: swear words are
  replaced by `***` (you are told once per session), slurs and hate terms are not sent at all (you are
  told), and phone numbers, e-mail addresses and links are masked — on *Safe* worlds (the family
  presets) a line carrying them is not sent. The filter understands l33t, s-p-a-c-e-d letters, repeated
  letters and look-alike foreign characters, but matches whole words, so everyday German words like
  "Assistent" or "Klasse" are never touched. It never acts silently. The world admin picks *Open /
  Filtered / Safe* per world (`--chat-mode`); the server operator can switch screening off for a private
  family LAN or force Safe everywhere (`BBS_CHAT_FILTER`, see SELF_HOSTING.md §12). Slash commands are
  never filtered.
- **A pause if the chat gets out of hand.** Sending **more than 6 lines within 10 seconds**, or tripping
  the filter **more than 3 times within 5 minutes**, pauses the chat for you for **10 minutes**. You are
  told right away and how long it lasts — nothing else changes, you can keep playing normally, and it
  ends by itself. Nothing is written down: reconnecting or a server restart clears it. The world's
  operator gets a note so a grown-up can have a look.

### Radio reach (tiered) — text **and** voice
Your radio determines **how far** your comms carry — text chat and voice both follow the same reach:
- **Comm Radio** — players on the **same planet/world**.
- **System Radio** (upgrade) — everyone in the **same star system**.
- **Galaxy Radio** (upgrade) — **everyone**, anywhere in the galaxy.

Craft the upgrades at the workshop (each tier builds on the previous one; research it under **Blueprints**).
A radio works only while it is **worn** in a module slot of your suit; the **widest** radio you wear sets your
reach. Without a worn radio you can't transmit: with one in your backpack, hand or hold you are told to put it on,
with none at all that you need one.

### Voice chat (push-to-talk)
- Hold the **push-to-talk key** (default **Caps Lock**, configurable in Settings → Voice chat) to talk to your
  radio audience; a "● Talking…" indicator shows while you transmit. Release to stop. (Caps Lock also switches
  the keyboard's caps-lock light each time you press it — that changes nothing in the game, but text you type
  next may come out in CAPITALS; press it once more, or pick another key.)
- Voice is **on by default**. When you **host a world for friends** it works out of the box; it needs the
  same **worn radio** as text chat and carries to the same tiered reach (planet / system / galaxy). Holding
  the key **without a worn radio** sends nothing and shows "No radio worn — nobody can hear you" instead.
- Where to find it: **Tab → Alliances → Radio** shows "Hold Caps Lock: talk" (with your key) while voice works
  and a radio is worn — or "Voice chat is disabled on this server" — and the **actions list** (pad **LS**,
  touch **⋯**) shows the same hint on foot.
- Settings → Voice chat: a master **on/off** switch, **Voice volume**, **Transmit mic** (turn your own mic
  off while still hearing others), and the **push-to-talk key**. The key picker offers only keys **no other
  control uses** (Caps Lock, Z, Y, Left Alt, the two mouse side buttons — and V, B, T, G or H once you have
  rebound their action elsewhere). Players who still had the old default **V** (the camera view's key) are
  moved to Caps Lock once.
- Audio is relayed **live through the server and never recorded**. Use a **headset** to avoid echo.
- *On a standalone **dedicated** server, the admin must enable voice (`voiceChatEnabled` / `--voice true` /
  `BBS_VOICE=true`); local hosting enables it automatically.*

### Player feedback (**F1**; **F2** in the browser) — and the developers' answers
- Press **F1** (F2 in browser builds) during play to send a bug report or a wish: a title, a description
  and an optional e-mail. A screenshot of the moment you pressed the key — HUD, crosshair and on-screen
  hints included, without the form — and a small technical snapshot (player name,
  version, the world's name and seed, position, stats) travel with it to the developers' inbox. No connection? The report
  is queued and sent on a later start. An automatic crash report from inside a world names the world and its seed too.
- **F1 works in the main menu too** — and on the world list, Settings, Credits and the Editors overview —
  so a problem you hit before a world is even loaded (say, while creating one) can be reported right
  there. The menu form asks for the same title, description and optional e-mail; it attaches a
  screenshot of the menu and basic technical data (player name, version, your device), but no world
  data, because there is no world yet. It does not open while you are typing in a text field or while
  Settings waits for you to press a key. A report queued offline from the menu goes out with your next
  world. (Not in the editors themselves — their keys are busy.)
- **Without a keyboard:** the **pause menu** has a **Feedback** row — on a controller hold **Menu (☰)**, on a tablet use the
  *Pause menu* button in the gameplay menu. The picture shows the game, not the menu.
- **The main menu also has a Feedback button** — the first one in the **Community** row at the bottom left,
  next to **Join in** and **Website**. It opens the same menu form as the key, so nobody has to know the
  key to report something. Under its title, the menu form reminds you that you can also send feedback
  while playing with **F1** (F2 in the browser) — then the picture shows what you are looking at in the
  game. That reminder appears only in the menu's form, not in the one you open during play.
- **A city's mayor takes feedback too.** In a new world (generation 52 on) a city may have a town hall; press **E**
  at its **mayor** and the same form opens, with a line from the mayor in it. It is sent exactly like an **F1**
  report (see *Cities: town hall, clock tower, pharmacy and tuning garage*).
- **The developers can answer you in the game.** When they reply to one of your reports, a line shows
  on the HUD and a window opens with the conversation — what you reported, their answer, and
  "Fixed in version …" when the fix has shipped. **OK** (or Esc) closes it; you see each answer once.
  The window also opens in the main menu (there without the HUD line), or else in your next world.
- When the developers **ask you a question**, the same window has an answer box: type your answer and
  press **Send answer** — it is stored with your report (up to three answers per report). Never put
  personal data in there. Not now? **Answer later** (or Esc) closes the window, and the question waits for
  you under **My reports** until you answer it.
- **My reports — your postbox.** The feedback form has two tabs at the top: **New report** (the form) and
  **My reports**. My reports lists what you sent — F1 reports and the mayor's form, but also the ships, stations,
  skins, textures and HUD frames you submitted and your Test Pilot reports — newest first, each with its kind, how
  long ago, and a status: **Waiting to send** (no connection yet; it goes out by itself), **Sent**, **Read** (the
  developers have seen it), **Question for you**, **Answered** (your answer arrived), **Done**. Pick one to see the
  conversation; a question can be answered right there. For a fixed report it says "Fixed in version …", for an
  adopted submission "In the game from version …". It shows only the title, the status and the conversation —
  never your description, e-mail or screenshot, so it is fine on a shared computer. A dot marks reports with
  something new; opening one counts as read. Without a connection you see the reports this device remembers.
- **The main menu's Feedback button shows a number** when reports wait for you — a question you left for later,
  or a new answer you have not read yet. Clicking it then opens the form straight on **My reports**.
- Answers are only fetched while the game remembers a report you sent in the last 90 days; a game that
  never sent feedback contacts nothing. In the browser (play.bbts.de or the glitch.fun arcade) this
  works the same way; the arcade ties answers to your Glitch install, so they follow you across releases.

### Test Pilot — try out what is new and earn badges (desktop versions)
- **Where:** main menu → **Join in** → **Test Pilot**, or the **Test Pilot** row in the pause menu while you play.
  (Not in the browser version.)
- **The Join in button tells you when something waits:** while a task is **new** (or asks for a re-test), the button
  has an **amber frame with a light running around it**, an amber label and the **number of new tasks** on its top
  right corner. While tasks are only **under way** — started, or ready for their report — the frame stays amber and
  still, without a number. With no task waiting the button looks like its neighbours. With **Reduced effects** (see
  *Settings*) the light stands still.
- **Until you have opened the Test Pilot page once,** the button shows the running light **without a number**: it is
  an invitation. The game asks the internet for tasks at start-up only after that first visit, so before it the game
  cannot know whether a task waits — it does not ask, it just points at the page. After your first visit the rule
  above decides.
- The page lists **tasks** the developers would like tested — something new in the game, or one of the editors.
  Each task says where it takes place, about how long it takes and how far you are. New tasks arrive over the
  internet without a game update; the page fetches them when you open it.
- **Open a task** to work on it — that task is then the one you are working on. It shows what the task is about
  and its **steps**:
  - Some steps the game notices by itself ("Launch into space") — they tick themselves and say **Recognised by
    the game**; a step that counts ("Break three asteroids") shows how far you are. If you cannot get such a step
    to happen, press **Did not work** and say in a sentence why — the task goes on.
  - Other steps only you can judge ("Does the shot feel heavy?"): press **Done** — or **Did not work** and say in
    a sentence what happened. A step that did not work counts just as much; those reports help the most.
  - A step your game version — or the server you play on — cannot notice yet shows the two buttons, so a task
    never gets stuck on it.
  - **Put aside** takes the task off your screen (your ticks stay); **Take up** brings it back.
- **How a task begins** is written under "What it is about":
  - Some tasks bring a **test world**: **Create test world** makes a world of its own for the task and starts it.
    Your own worlds stay untouched. When the test world is up, a **start card** tells you once more what the task
    is about; **Let's go** starts it.
  - A task in an **editor** has the button **Open: …** — it takes you straight into that editor.
  - Any other task runs in **any of your own worlds**: start one, and a line names the task that is running.
- **While you play**, a **Test Pilot card** at the right of the screen says what you are testing right now: the
  task, "step 2 of 5", the whole text of the step and what to do about it — either "The game notices this by
  itself." or "Done? Press **F4** and tick it off."
  - **F4** (rebindable; on a gamepad the **Test Pilot** row of the pause menu) opens the task with all its steps.
    There you tick off what the game cannot notice. The same key or Esc takes you straight back into the game.
  - When every step is closed, a banner says **All steps done** and the card keeps saying so until you have
    written the report.
- **In an editor** the task's list is open at the top right when you enter; **Fold away** makes room, and a
  **Test Pilot** chip stays in the corner with how far you are ("2/4"). It says "Recognised by the game" for a
  moment when the editor ticked a step for you, and becomes **Write report** when every step is closed. A click
  on the chip or **F4** opens the list again.
- When every step is closed, **Write report**: a few questions (stars, or picking an answer — all of them are
  needed), a line in your own words if you like, and a nickname if you like. No e-mail is asked for. From an
  editor you can tick **Send my work along** — only so the developers can find a fault, it is never put into the
  game. A report sent from inside a world also says how the game was drawn (graphics preset, render scale, screen
  size) — the same technical data a bug report (**F1**) carries; "too shaky" means something else at the lowest
  preset.
- Every sent report earns a **badge** (blue). When the developers confirm it, a message tells you and the badge
  turns **gold**. Badges add up to a **rank**: Test Pilot Cadet (1), Test Pilot (3), First Test Pilot (10), Chief
  Test Pilot (25). Badges are a thank-you — they give nothing in the game world.
- If a task you finished says **Test again**, something was fixed and the developers would like another look.

### `/bump` — debug snapshot + screenshot (any player, no radio needed)
- **Syntax:** `/bump Description of the problem`
- Writes a detailed JSON snapshot of your current situation (player state **and inventory**, environment,
  nearby blocks/creatures/players + a wider block/flora census, the Guardian robots, scan-drones and bandits
  around you with what they are doing and whether they stand in water, your training progress (the active
  steps plus the tutorial and VEGA tip milestones), ship status, and a 30-second history)
  **plus a screenshot** of the moment (the chat box is hidden for the shot; the HUD stays). It adapts to
  your context: on a surface it captures the terrain around you; **while flying in space** it instead
  records your ship's position in the system and the nearby asteroids/hostiles. The server thanks you and
  names the number of your report. Use it to capture a bug in the moment.
- **Where it's saved:** when the game runs from inside the project source tree (a developer build under
  `client/Build/Windows/…` or the Unity Editor), reports go to the repository's `bugreports/server/`
  folder so they sit next to the code. In a normal installed build they go to the world's `bumps/` folder
  (under your save data) as before. Each report is a `bump_<world>_<timestamp>_<n>.json` with a matching
  `.jpg` screenshot beside it.

### `/report` — report a player (everywhere, no account needed)
- **Syntax:** `/report Player [what happened]`
- Files a player report, exactly like the report button in the ship UI's Alliance tab — one command, no
  menu digging. Either way the report automatically attaches the reported player's **last 10 chat lines**
  as evidence and the **world** it happened on, so the people who read it know what was said and where.
- **With an account** (an official hosted world joined via the Official Worlds menu) it goes to the worlds
  portal. **Without one** — an arcade guest on glitch.fun, a LAN game, someone else's server — the
  **server** files it instead and answers in chat. Nothing is needed for either: no radio, no equipment,
  no account. Reporting is exactly the moment when "first go and craft something" would be the wrong
  answer.
- The reported player is **never told** who reported them, and nobody else sees it either.
- Reports are **reviewed by humans** — nobody is punished automatically. A few in a row is plenty; after
  that the command asks you to give the team a moment.
- `/report` is not the same as `/mute Player`: mute hides someone **for you alone** and tells nobody,
  while a report asks a human to look.
- Every report also reaches the **admins of this world** — they see it in their admin view (below). The same is true
  for `/reportpaint`, `/reportshape`, `/reporttexture`, `/reportposter` and `/reportsign`.
- You can report anybody who has played on this world, **online or not**; the answer is the same either way. A name
  nobody ever played under is answered with "Nobody of that name has played on this world."

### `/admin` — call an admin
- **Syntax:** `/admin what you need`, or **Call an admin** in the pause menu (Esc).
- For help without naming anybody: you are stuck, lost, or have a question. The call is saved for the admins of this
  world — whether one of them is online right now or not, the answer is the same — and they can answer you directly. On
  an official hosted world the team gets it too. A few in a row is plenty, like `/report`.
- A bare `/admin` (or one without words) only shows how to use it; for an admin it lists the admin commands. In
  singleplayer and on a server too old to take calls, the pause menu has no **Call an admin** and `/admin` lists the
  admin commands.

### `/r` — answer an admin
- When an admin writes to you, the line shows highlighted in the chat (**Admin Name → you**) and a short notice pops
  up. Answer with **`/r your answer`** — the chat box is already filled with `/r ` the first time you open it.
- You can only answer an admin who wrote to you (for half an hour after their last line); there are no private
  messages between players.

### Admin view (F8) — for world admins
Admins of a world (the world's creator, a name in the server's admin list, an operator) open their **admin view** with
**F8** or **Admin** in the pause menu. While it is on, your character is **invisible** and takes **no damage**, and you
fly freely through walls; leaving puts you back exactly where you started. No cheats are needed.

**Not in singleplayer:** there you are alone in your world, with nobody to watch, write to or call — so there is no
admin view (F8 does nothing, the pause menu has no **Admin** button) and no **Call an admin** either. The admin commands
in the chat (`/tp`, `/landmark` …) are not affected. A world you host for friends has the admin view.

| Tab | What you see | What you can do |
|---|---|---|
| **Players** | everyone online, grouped by planet: role, position, health, what they are doing (on foot, aboard, flying over the planet, in space, dead …) | **Jump** to them, **Follow** them, **Chat**, **Silence**, **Kick** (click twice) |
| **Log** | the newest events: who defeated whom in PvP, deaths and their cause, joins and leaves, reports, moderation, admin actions | filter by category, **Jump** to where it happened |
| **Chat** | your direct conversations, one per player | write to a player |
| **Reports** | every report of this world — players, paint, forms, textures, F1 feedback (its title only) and "Call an admin" | **Done**, **Jump** to the player or the place, **Chat** with the reporter |

F8 or Esc closes the panel but keeps you invisible, so you can look around; F8 opens it again, **Leave admin mode** ends
it. Mining still works while invisible (to remove an offensive build), but it gives you nothing. With the panel closed,
a new report shows a short notice.

**You can always tell that you are invisible:** an **amber frame** runs round the whole screen and a pill with a
crossed-out eye — **ADMIN — INVISIBLE** — sits at the top centre, with the open reports, unread chats and the player
you follow underneath. The frame stays (thinner) when you switch the HUD off with **F10** or open a menu; only a
cutscene hides it. On entering, the frame comes in wide and settles (with **Reduced effects** it is simply there). The
chat box says it too: while you are invisible, other players only read lines that start with `/say`. The visible
admin view of an official hosted world shows a calmer **cyan** frame with **ADMIN VIEW**, and the operator's
`/spectate` the amber frame with **OBSERVER — INVISIBLE**.

- Admin mode starts on foot, and it waits while something else holds you: a duel, an open trade, a seat, a moving
  lift, a visit to a friend's ship or a guest aboard your own.
- Leaving takes you back where you started (to the first free spot above it, should someone have built there since).
  If the way back is blocked right now, you stay in admin mode and can try again.
- Watching is not playing: a planet you only visited invisibly does not become a quick-travel target, completes no
  travel mission, and your ship stays where it was — also when the game saves or you quit while invisible.
- Animals do not notice you while you are invisible — they do not wake, flee or announce themselves because of you.
- You write to players from the admin view only; outside it you can answer an admin like any player, but not start a
  conversation. You never see a report about yourself, nor a conversation of a player who reported you.

On an **official hosted world** the world's owner gets the panel without the invisibility: players, log, chat and
reports — but no jumping, following or invisible watching, and no positions: the owner sees on which planet a player
is, never where on it. That is a child-safety rule. A "Call an admin" on such a world also reaches the team.

### Admin cheats (world admin / admin only)
Type these **in the chat box** (Enter to open). They are **server-authoritative** and gated twice: the
player must be an **admin** (`IsAdmin` — the world creator, or a name in the server's admin list) **and**
the server's `CheatsAllowed` rule must be on; otherwise the command is rejected with a message. Every use
is logged (`[CHEAT] …`). Type **`/help admin`** in chat to see the list in-game — plain `/help` is the
short player help (`/pos`, `/report`, `/bump`, `/mute`, `/unmute`, `/reportpaint`, `/reportshape`, `/reporttexture`,
`/reportposter`, `/reportsign`) so a
normal player is not buried under commands they cannot run. Since #3391 a test keeps the two in step: every admin command
the server knows can be typed in chat and appears in `/help admin`.

**Singleplayer & hosting from the game:** cheats are enabled out of the box (`--admin-cheats true` is
passed by the bundled host) — as the world creator you can use all of these immediately. Friends who
join your hosted world still cannot: they are not admins. On a **dedicated** server the rule stays off
unless the operator starts it with `--admin-cheats true`. Command replies that carry information (target lists,
what `/give` handed out, refusals such as an unknown time or weather) appear in the **chat scrollback**; a plain
confirmation is the brief HUD toast.

| Command | Effect |
|---|---|
| `/give Item [Count] [Player]` | Give an item to yourself or a target player; the answer says what was given and what did not fit. A sample, seedling or preparation needs its content in the key (a plain one is refused) |
| `/credits Player Amount` · `/credits Player =Amount` | Give a player **credits** — a negative amount takes them away (never below 0) · `=` sets the wallet to that amount. The amount comes last, so names with spaces work; the answer names the change and the new balance |
| `/tp X Y Z` | Teleport to coordinates on the body you stand on (not while flying in space; `NaN`/`Infinity` are refused) |
| `/tp Target` | Teleport to a landmark **on the body you are standing on** — see *Named teleport targets* below |
| `/tp` | List every named target of the planet you are on, with the exact word to type and its distance |
| `/tpp Player` | Teleport to a player on the body you are on — you land **beside** them, never inside them (#1055) |
| `/ressaw` | Straight **into** the nearest buried G.D.S. ruin, on any planet: on dry floor beside the crate with the diving suit. If the body you stand on has none, the game works out from the world seed which planets have one, flies you to the nearest (no jump generator needed) and drops you inside — see *Testing an ancient ruin* below |
| `/ressaw 2` · `/ressaw list` | The second-nearest ruin (`3`, `4` … the next ones) · list them all: number, planet, star system, under a city or under a vent tower |
| `/landmark list` · `/landmark key` | List the landmarks of the game · stand one a few steps in front of you, whatever the planet's own roll said — a ruin comes out different every time (worlds of generation 37 or newer) |
| `/giantwreck list` · `/giantwreck key` | List the giant ships of the game (with their size) · lay that ship's wreck six blocks in front of you, whatever the planet's own roll said — a new wreck every time, on any world's ground (not on a gas giant, not in space) |
| `/settime day\|night\|noon\|midnight\|dawn\|dusk\|18:30\|6.5\|0.5` | Set the local time of day of the world you stand in: a word, a clock time, an hour from 1 to 24 or a part of the day below 1. Not out in space |
| `/setweather clear\|clouds\|rain\|storm\|fog\|blizzard\|heatwave\|…` | Set the weather of the world you stand in (every weather key works; `cloudy` is accepted for `clouds`). It arrives at once and holds **everywhere on the planet for five minutes** at full strength, whatever the biome or the height; then the world's own weather takes over again. What falls still follows the world: `rain` is snow on a frozen world and a sandstorm on a dry desert |
| `/giant colossus\|sandworm\|leviathan\|sky` | Summon this world's colossus, sandworm, leviathan or sky giant near you (a sandworm needs a sand sea, a leviathan a deep sea) — for testing |
| `/sol` · `/system key` | Make **Sol** (our solar system) — or another hand-made star system by its key — join the galaxy at once, at its pinned spot past the rim; the star map shows it to everyone |
| `/technician where` | Say where the small Grand Technician of this world is awake (see *Lost civilizations*) |
| `/technician here` · `/technician move` | On foot, on any world: wake one right beside you, without an eye and without red fluid · bring the one that is awake to you |
| `/technician speak` | Let it speak as if it had its Language Memory |
| `/technician reset` | Let it sleep again: it is gone, somebody can wake one anew (the eye that was used does not come back), and you yourself have never met it |
| `/technician refill` | Fill the red fluid in the giant dwelling's tank up again |
| `/giant guardian` | Lay a **guardian giant that can wake** about 30 blocks in front of you (its feet toward you) on fairly flat, dry ground — a new one each time, for testing the boss fight; `/tp giant` takes you to the giants of this world |
| `/spstower list` · `/spstower key [post\|nopost]` | List the guide-tower ruins of the game · lay that ruin in front of you, with or without its guard post (worlds of generation 47 and later); `/tp tower [n]` takes you to the towers of this world |
| `/cruiser` · `/cruiser echo` | Call the escort cruiser (the space boss) into your current flight — it arrives about twelve seconds later · the story's cruiser that carries ECHO |
| `/otherside` · `/otherside on` · `/otherside off` | Cross to the other side or come back, without Crossing disc and rune gate — for testing |
| `/arachnid` | Summon this world's arachnid near you (rolls one into the world's fauna first if it has none) — for testing |
| `/biped` | Summon a begging herd of this world's bipeds near you (Mini-Michi-Paul on a tropical world; rolls a begging biped into the world's fauna first if it has none) — for testing |
| `/hound` | Summon this world's Schuppenhund near you (rolls this world's one into the fauna first if it has none) — for testing |
| `/wanderer` | Call one of this world's wanderers to you right now — at any hour, without waiting (new worlds only; you must be on foot in the open, 60 m from a village, base, hut or camp, with no hostile near) — for testing |
| `/guest` | A friendly visitor comes to your nearest base right now — by train when your base has a stop on a line to a far town, otherwise on foot (stand by your base's core by day) — for testing |
| `/railtrip [Town]` | A villager takes the train right now on the monorail line nearest you (at any hour; the line needs stops at two places and a train on autopilot that takes villagers); `/railtrip Testville` picks the town they set off from — for testing |
| `/fly` | Toggle free flight for yourself (no gravity). In **Creative/Sandbox** worlds everybody can already fly — double-tap **Space**; this is the per-player admin cheat for the other modes |
| `/god` | Toggle invulnerability |
| `/instant` | Toggle instant building: blocks, ship and station parts are placed without materials. Crafting is only free in Sandbox |
| `/ai Prompt` | Generate an AI mission (content tool, not a cheat; needs the optional AI backend — see §5 → *Dynamic AI text* and [SELF_HOSTING.md](../developer/SELF_HOSTING.md) §8) |
| `/help admin` | List the admin commands in chat (`/admin` does the same) |

**Player names with spaces** work everywhere a command takes one: the name is simply the rest of the
line, so `/tpp mincraft Fan` teleports you to *mincraft Fan*. Capitalisation does not matter, quoting
the name is allowed (`/tpp "mincraft Fan"`) and a leading `@` is ignored. In `/give` the name comes
last for the same reason — `/give iron_plate 5 mincraft Fan`; without a count it follows the item
directly and gives one (`/give iron_plate mincraft Fan`). Don't know the exact spelling? `/players`
lists everyone.

#### Named teleport targets

Typing coordinates to get to the village you can see on the map is silly, so `/tp` also takes a **target
word**. Targets are addressed by **kind + number** — never by name, because settlement names are generated
and easy to mistype. The numbering is stable for a world: `village2` is the same village tomorrow.

| Word | Where it takes you |
|---|---|
| `ship` | Your own parked ship (the medbay heal tank — same spot the suit teleporter recalls to) |
| `pad` | A landing pad |
| `city` | A city or town — the G.D.S. metropolis too (`stadt` also works) |
| `village` / `ruin` | An inhabited village or hamlet / a ruined settlement (`settlement`, `dorf`, `siedlung` also work) |
| `railruin` | An abandoned monorail station (`bahnhofsruine` also works) |
| `guardianstation` | A Guardian station, on the platform beside the track — `guardianstation 1` is where the Guardian train waits, `guardianstation 2` the other end of the line. Its robots are awake when you arrive (`/god` helps); a planet without a Guardian line has none (`guardiantrain`, `wächterbahnhof`, `wächterzug` also work) |
| `vault` | A buried vault's surface pillar ring |
| `ancient` | A buried ancient ruin ("Alte Städte") — beside the top of its shaft: the hatch in a G.D.S. city street, or the vent tower in the open land (`ancients`, `altstadt` also work) |
| `landmark` | A landmark (a giant building) — on the ground right in front of it (`landmarks`, `bauwerk`, `wahrzeichen` also work) |
| `civ` | A ruin of a lost civilization — on the ground right in front of it; beside a sunken city of the Grand Technicians that is the **sea floor**, so you arrive under water (`civilization`, `zivilisation`, `volk`, `grosstechniker`, `labyrinth`, `maze` also work) |
| `giantwreck` | A giant ship wreck: first the ones on this planet (on the ground right in front of it, listed with the ship's name), then the ones **in space** of this star system — those you go straight **aboard**, as if you had flown there; the list says *in space at* and the planet the wreck drifts at instead of a distance, and when you leave the wreck you fly on **at that planet** — often not the one you came from, the jump's message says so (`giantwrecks`, `giant_wreck`, `giantship`, `riesenschiff`, `riesenwrack` also work) |
| `giant` | A guardian giant of this world, listed with its state (*lying*, *awake* or *defeated*) — you land 12 to 16 blocks from it, by its feet (in front of an awake one), never inside it; a world without one says so (`giants`, `guardiangiant`, `gigant` also work) |
| `wreck` | The crashed ship — even before an NPC has pointed you at it |
| `factory` | A factory's production terminal |
| `camp` | A bandit camp (`bandit` also works) |
| `lodge` | A hut in the wild — `lodge 1` is the nearest, `lodge 2` the next (`hut`, `hütte` also work; new worlds only) |
| `outpost` | A pioneer's outpost — `outpost 1` is the nearest (`pioneer`, `pionier`, `außenposten` also work; new worlds only) |
| `monument` | A rune monument |
| `treasure` | A hidden loot chest |
| `base` / `beacon` / `beam` / `station` | Something a player built here |

Write the number straight after the word or separated by a space — `/tp village2` and `/tp village 2` are
the same thing, and leaving it off means the first one. **`/tp` on its own lists everything on the planet you are
standing on** — its header names that planet (aboard a station: the station) — with the exact word to type and how far
away it is, so you never have to guess a number — always the whole list, however long; scroll up in the chat window to
see its start. A list in the chat from another planet does not count here: after a jump to a wreck in space and a
landing somewhere else, type `/tp` again. A wreck in space belongs to the planet it is listed with (*in space at …*).
When a planet has none of the word you typed, the answer names the planet and the kinds it does have, with their
counts (`pad (2), ruin (1), giantwreck (1)`). Settlements are listed under the name the map shows — a ruin as
*Ruins of …* in your language. While you fly in
space, `/tp` only knows the giant wrecks of the system (`/tp giantwreck`); for everything else, land first.

Two limits worth knowing: this only ever resolves on the body you are **currently standing on** (the
cross-body jump is `/goto`, fleet admin only — the one exception is `/ressaw`, which flies you into a buried G.D.S.
ruin on another planet), and it does not work while you are flying in space — land first.

#### Inspection (admins) — who is here and what have they built

Unlike the cheats above, these are **not** gated by the "admin cheats" world option: they are moderation tools,
and that option is off by default on hosted worlds.

| Command | Effect |
|---|---|
| `/players` | Every player this world knows — role, body, position and when they were last seen. Offline players come from the save |
| `/builds [Player]` | Named structures (bases, beacons, beam pads, stations) with owner, body and a ready-to-use `/goto` line; optionally for one player |
| `/where Player` | One player's body, position and last-seen time — works while they are offline |
| `/basewalls` | Why animals do (not) spawn in a yard: the nearest base core, the enclosure fill at your feet level (cells reached, budget, fail-open — and, on a big base right after a change, that a refresh is still running: ask again in a few seconds), whether your own cell reads enclosed / sealed / open **for animals**, and the rules (2-high walls, hinge doors leak, unloaded chunks read as open; walking Guardian robots step up two blocks and are stopped by a wall of three or more and by water two or more blocks deep, hovering scan-drones and flying Boarding Guardians by four or more; fliers are not). Since #2542 also the **air at your cell** and why there is none (leaky — since #2649 every closed room of a base breathes, however big, and every door holds air) and the air rules; since #2614 a leak names where the air gets out (the block or the opening, its coordinates and its height) |
| `/creatures` | Creature footing within 64 blocks: per animal its species and motion class, feet height, the real ground of its column, the delta between them, the generator's noise surface and a verdict (ok / floating / BURIED) — the readout for "animals standing in the ground" reports |
| `/silence Player [Minutes]` | Pauses that player's chat for a while (10 minutes by default, a day at most). They are told how long, and can keep playing — see below |
| `/unsilence Player` | Ends the pause right away |
| `/kick Player` | Ends that player's session right now. **Momentary** — they can come back; to keep someone out for good, block them in *Manage world → Manage players* (below) |
| `/paintwipe Player` (or `#designId`) | Removes that player's painted block designs **everywhere at once** (or a single design by id, taken from the report log). Wiped designs stay wiped across restarts |
| `/shapewipe Player` (or `#formId`) | The same for player-designed block shapes (reachable from chat since #3389) |
| `/texturewipe Key\|Player\|all` | Takes published world textures back — one texture, everything a player published, or all |
| `/posterwipe Player\|#Id\|all` | Takes posters down in this world and in the ships standing in it — everything a player hung, one poster by its id (from the report), or all. No blank poster comes back |
| `/signwipe Player\|#Id\|all` | Takes signs and pinboards down in this world and in the ships standing in it — everything a player put up, one by its id (from the report), or all. Nothing comes back. `/posterwipe` leaves signs alone |
| `/festival` · `/festival Key` · `/festival calendar` · `/festival on\|off` | What festival is on · switch one on for the whole world (e.g. `christmas` — it brings the Advent calendar —, `halloween`, `hanami`) · back to the date · festivals on or off. Saved with the world and announced to everyone; see *Festivals* in §5 (reachable from chat since #3389) |
| `/incident` · `/incident start Key` · `/incident stop` | Lists the open mini events and every key · starts one where you stand, without waiting for its turn (the place must fit: a flight, a planet, a village, a base, a station) · ends the one at your place. See *Mini events (incidents)* in §5 |
| `/announce Message` · `/restart Minutes [Message]` · `/cancelrestart` | A notice to everyone online · a restart countdown with warnings · call the countdown off |
| `/mode Player survival\|creative\|world` | Per-player game mode — see *Per-player mode* below |
| `/gamemode sandbox\|adventure\|explorer\|hard\|creative` | The whole world's mode — see *World mode* below. Alone it names the current mode |

#### `/silence` — a pause instead of a kick

Between "say something" and "end their session" there used to be nothing. `/silence Player 5` gives the
channel five minutes of quiet: the player is **told how long** it lasts, keeps playing normally, and their
chat comes back on its own — you do not have to remember to undo it. `/unsilence Player` ends it early.
The minutes must be more than 0 (`/silence Player 0` only shows how the command works); a player whose
name ends in a number is reached by putting the minutes after it, `/silence Agent 0 5`.

It is the same pause the server applies by itself when someone floods the channel, so a player only ever
sees one kind of "chat is paused for you" message, whether a person or the anti-spam decided it.

**Note the name.** It is deliberately *not* `/mute`: **`/mute Player`** is every player's own command for
hiding someone from their own screen (§Chat), it never reaches the server and nobody is told. One word
must not mean two different things depending on who types it.

#### Per-player mode — one world, mixed Survival and Creative

A shared world normally has ONE mode. As **world admin** you can give a single player their own: with
`/mode Player creative` (or the **Player modes** rows on the Character tab, listed there only for admins)
that player plays **Creative** — free crafting and research, creative flight (double-tap **Space**), no
oxygen/hunger/temperature, no damage of any kind, and machines, bandits, aggressive creatures and space hostiles
ignore them — while everyone
else keeps playing the world as it is. The classic family setup: the kid builds carefree in the shared
survival world, the parent keeps the survival challenge. It also works the other way round
(`/mode Player survival` in a Sandbox world: air, hunger, falls and hostile ships count for them again, but on foot nothing
attacks them, because a Sandbox world has no attackers), `/mode Player world` puts them back on the world's mode,
and the setting **persists** — it survives rejoins and restarts until an admin changes it. Like the other
tools in this section it is moderation, not a cheat: it works even when admin cheats are off. The world's
own difficulty sliders (oxygen/hunger rates, hazards) still apply to a survival-playing player, and world
options like PvP are never per-player. (The `allowPlayerStructureDamage` and `shipDamageByPlayers` rules in
`server.json` are not implemented yet and change nothing, #3225.)

#### World mode — switching a running world

The modes of the new-world screen can be switched later: **`/gamemode sandbox`** (also `/mode sandbox`,
`/modus`, and the German words `entdecker`, `abenteuer`, `kreativ`, `sandkasten`). **Explorer** is the normal survival game;
**Adventure** (`/gamemode adventure`) is Explorer without harm from an empty stomach;
**Creative** — no longer on the new-world screen, but worlds that have it keep it — keeps survival but everybody flies and gets every blueprint, every ship but the two Guardian ships (those
you still find as wrecks) and the creative kit;
**Sandbox** also hands out the Guardian drone and the Guardian UFO, and adds free crafting, no oxygen or hunger (not even on a spacewalk), no planet machines or bandits and **no
damage at all** — no lava or fall hurts you, aggressive animals and space hostiles leave you and your ship alone — and the
inventory's **All items** page.
**`/gamemode hard`** (also `überlebenskampf`) turns the world into **Hard Survival** (see *Death & respawn*): machines
and bandits Extreme, enemies in space Frequent (Extreme stays), hazards Hard, oxygen and hunger Normal, and a death means watching until
revived. Where space combat was off (a hosted world), it is switched on, so your ship can defend itself; it stays on
afterwards. Switching to another mode ends that death rule and puts the levels back to normal; a level you changed by hand
in the world rules stays as you set it.
The change is saved with the world and reaches everyone online at once. With the switch to Sandbox the machines and robbers
that are around **go away**, and a hold-up ends without a loss. Only a robber you were asked to catch or drive out stays:
he stands there calmly, so you can still finish the mission. Guardian ships in space stay too, but they never attack and
**fly past you at a distance**. Back in another mode, machines and robbers come again as in a fresh world. Going back to Explorer takes nothing away:
unlocked blueprints, ships and kit items stay. World admins only; it works with cheats off.

#### Blocking players from your own hosted world

Your world, your rules: open the **Official Worlds** menu (or the worlds page on the portal),
pick *Manage world → Manage players*. You get everyone who has ever played on that world, and for
each of them two buttons: **kick** (out now, may return) and **block** (cannot join again). An
optional reason is shown to the player when they try to come back. Blocking follows the *account*,
so changing the in-game name does not get around it — and it only ever affects **this** world; the
rest of the game stays open to them. Unblocking is one click in the same list.

#### Observer mode (fleet admin only)

Reserved for the operator of the installation (`BBS_FLEET_ADMINS`, see
[SELF_HOSTING.md](../developer/SELF_HOSTING.md)). The owner of an individual world does **not** get it.

To reach a world: sign in on the Official Worlds screen with a **developer account** (registered with the
secret claim code) — an extra **"All worlds (operator)"** section then lists every world on the fleet,
private and password-protected ones included, each with a Play button. Joining as the fleet-admin player name
skips the world password (child-safety oversight, issue #495); once in, `/spectate on` observes invisibly.

| Command | Effect |
|---|---|
| `/spectate on\|off` | Enter/leave observer mode: invisible to players, creatures and NPCs, invulnerable, free flight through walls, no ship, no landing pad, no player slot |
| `/goto Player` | Travel to that player's body and jump to their position (works for offline players via their last position) |
| `/goto base\|beacon\|beam\|station Name` | Jump to a named structure anywhere in the save |
| `/goto BodyId X Y Z` | Jump to raw coordinates on any body — this is the cross-body teleport `/tp` is not (`/tp` names landmarks, but only on the body you are already on) |
| `/say Text` | Speak while observing. Chat is muted by default in observer mode, so a stray line can't give you away |

While observing you fly with WASD (in the direction you look), Space/Ctrl for up/down, Shift for a burst of
speed, and the mouse wheel to set the cruise speed. You may still **mine** blocks — removing an offensive build
is the one in-world moderation lever there is, and every removal is written to the server log.

An observer also leaves the **story** alone: a `/goto` to another star maps nothing for the world's story and
grows no frontier, VEGA stays silent (no tips, no story lines — the lines you missed arrive when you leave observer
mode), and VEGA's "another pilot is nearby" tip never names you to the players you are watching. A `/goto` made
**without** observer mode is booked the same quiet way: it is a teleport, not a voyage — no "first hyperjump", no new
system for the story, no frontier, no explorer achievement.

The fleet admin panel's per-world page lists the same players and structures plus **build hotspots** (clusters
of changed blocks — how you find a house built without a base core), each with a `/goto` line to paste here.

#### Story / finale testing (skip ahead to the endgame)
These fast-track the story so you can read the full arc and reach the **Guardian finale** (the dialogue-duel
boss) without grinding the whole playthrough. Same admin + `CheatsAllowed` gating as above.

| Command | Effect |
|---|---|
| `/story [Player]` | Print the story status (fragments, kills, milestones, beats revealed, finale revealed/defeated, the player's story track and chapter) and the player stories of you or the named player (state, running part, current step) — admin role only, works with cheats off |
| `/advance [n]` | Advance the shared arc by `n` milestones (default 1), revealing any beats you cross |
| `/revealfinale` | Drive the arc to completion: reveal all narrator beats **and** place the Guardian finale system on the star map |
| `/lore` | Reveal **every** story fragment and personal memory to you (fills the Journal); also completes the readable beats |
| `/jumpdrive` | Fit a **jump generator** (`jump_generator`) to your active ship so you can hyperjump between star systems |
| `/gotocore` | Reveal the finale (if needed) and drop you straight into the Guardian core chamber — **skips the flight and the orbital gauntlet** |
| `/sounders [status]` | *The Sounders' Song*: whether it runs for you, the running chapter, words / discs / Echoes collected, Song of Return, Roll, Bridge Song, Soundi |
| `/sounders start` | Start *The Sounders' Song* for you now (as if you had played a rune stone) |
| `/sounders chapter <1-11>` | Make that chapter run now — the chapters before it are skipped |
| `/sounders items` | Hand over the Song Spindle, the socket discs, a collectible disc, the Resonance Blaster and the obsidian armour, mark every story disc decoded and unlock the four Sounder blueprints |
| `/sounders echo` | Call the next Echo right next to you (no rune stones needed; it stays while chapter 5 runs and the hearing disc is in the socket) |
| `/sounders song` | Learn the Song of Return — **Ornemis** appears on your star chart |
| `/sounders soaniri` | Learn the song and land straight on **Soaniri** (no jump generator needed) |
| `/sounders tower` | On Soaniri: stand on the Choir Tower's platform among its eight pipes |
| `/sounders soundi` | Get the story Soundi as your travelling companion now |
| `/sounders cross` | Get what a crossing needs (the blueprint, the obsidian chest piece, the Crossing disc in its slot) and step to the other side where you stand |
| `/sounders crack` | Mend the crack of the rune gate you stand in (the real side answers as after the mend game) |
| `/sounders choir` | Let chapter 11's song run now: be on the other side at the Choir Tower's foot — or at the gate you crossed at — and play a tone on the melody bar |

Two ways to test the finale:
- **Full run:** `/revealfinale` → `/jumpdrive` → (optionally `/god`) → open the star map and hyperjump to
  *Guardian Core* → survive the orbital gauntlet → land → descend the aperture shaft → hold to hack the core →
  win the argument duel.
- **Shortcut:** `/lore` (to read everything) → `/gotocore` → hack the core and win the duel.

The duel cannot be lost — wrong rebuttals are dismissed and you stay on the node — so just keep trying each
option (the answer buttons; only a player on the Guardian Core can answer) until the core concedes and shuts down.
The stand-down scene then plays right there in the chamber as soon as no machine is close and you are not climbing
or flying; while something still holds it back, VEGA says once that she has something to show you (#3387). To watch it
again without winning: `/cutscene vega_protocol fin.standdown` (and `resolution` for the ending).

**Testing a festival or the Advent calendar** (admin role only — works with cheats off): `/festival christmas` switches
Christmas on for the world, and with it the Advent calendar on the menu button — every door is open while a festival is
switched on by hand. `/festival halloween`, `/festival hanami` … work the same way, `/festival` alone says what is on, and
`/festival calendar` hands back to the real date. Testing before 1 December spoils nothing: the doors you open count for
the previous season, so this year's doors are still shut for the real Advent (what a test door unlocked stays unlocked).

**Testing an ancient ruin:** `/tp ancient` (then `ancient2` …) stands you beside the shaft of a buried G.D.S. ruin on the
planet you are on. **`/ressaw`** (cheats on) goes all the way: it drops you **inside** the nearest ruin, on dry floor beside
the diving-suit crate — on this planet if it has one; otherwise it works out from the world seed which planets hide a ruin
(nearest first: this star system, then the closest systems), flies you there without a jump generator and drops you in after the
landing. `/ressaw 2` takes the second-nearest, `/ressaw list` names them all. Now and then a ruin finds no room on its
planet when you land (no dry ground for its tower, or the planet was built on before) — the answer says so, that planet
leaves the list, and `/ressaw` again takes you to the next one. A world created before the ruins existed (generation 35)
answers that it has none. Like a fleet admin's `/goto`, the trip counts as a teleport: no "first hyperjump", no story step,
no explorer achievement.

Testing *The Sounders' Song* (cheats on): `/sounders chapter 2` and a ring of eight rune stones around an ancient brick
for the shrine puzzle · `/sounders chapter 3` + `/sounders items` for the spindle, discs, blaster and armour ·
`/sounders chapter 5`, wear the obsidian chest with the hearing disc, then `/sounders echo` · `/sounders chapter 6` and the
ring again for the Song of Return · `/sounders soaniri` → `/sounders chapter 8` → `/sounders tower` for the finale (talk to
Roll, then strike the pipes); walk up to the Soundi that follows you for the sing duel.

**Tutorial controls** (admin role only — works with cheats off): `/tutorial skip [Player]` skips the basic training of you
or the named player, `/tutorial restart [Player]` runs it again from part 1, `/tutorial chapter <id> [Player]` jumps to a
part (e.g. `/tutorial chapter b6` — earlier parts count as skipped, a finished one is replayed), and
`/tutorial policy auto|courses|optin|off` sets the world's tutorial rule for everyone (`courses` = *Short courses only*).

**Story scene preview** (admin role only — works with cheats off, changes nothing): `/cutscene <pack> <id>` plays a story
pack's scene for you alone, e.g. `/cutscene vega_protocol prologue`; `/cutscene <pack> __recap` shows the "story so far"
card. Developers can also start the game with `-devSeq` (or use a development build) and press **F9** for a list of every
scene to play locally.

The client parses these slash-commands and sends an `AdminCommandIntent`; `/bump` is special — the client
captures a screenshot and sends it as a `BumpReport` (falling back to a plain chat message the server
intercepts if the screenshot fails). Non-admins typing a command just get a rejection toast.

---

## 8. For maintainers
When you change a keybind, add a feature, or add a command/cheat, update the matching section above in the
same commit. Keep the tables accurate against the code (controls live in `PlayerController*.cs` — the on-foot
key polls in `PlayerController.cs`'s `Update`, the actions in its `PlayerController.<Concern>.cs` files — and
`PlayerVehicleDrive.cs` (speeder), `PlayerInteractions.cs`, `SpaceView*.cs` (flight in `SpaceView.Flight.cs` and
`SpaceTargetLock.cs`, EVA in `SpaceView.Eva.cs`), `GameMenu.cs`, `WorldMap.cs`, `ChatUi.cs`; commands in
`GameServer.HandleChat` / `HandleAdminCommand`, the admin verbs in the `AdminCommandTable` of
`GameServerAdminCommands.cs`).
