# Self-Hosting a Blocks Beyond the Stars Server

Blocks Beyond the Stars is designed so players can host their own server on a Windows PC, a Linux box,
or a VPS — without installing .NET (the packages are self-contained).

## 1. Get a server package

Download or build a package for your platform:

| Platform | Package |
|---|---|
| Windows x64 | `blocks-beyond-the-stars-server-win-x64.zip` |
| Linux x64 | `blocks-beyond-the-stars-server-linux-x64.zip` |
| Linux ARM64 | `blocks-beyond-the-stars-server-linux-arm64.zip` |

Build them yourself from a checkout with the .NET 10 SDK:

```powershell
./scripts/publish-server.ps1                 # Windows
```
```bash
./scripts/publish-server.sh                  # Linux/macOS
```

## 2. Run

```text
1. Unzip the package.
2. Run the server executable:
     Windows:  BlocksBeyondTheStars.GameServer.exe
     Linux:    ./BlocksBeyondTheStars.GameServer
3. A default config/server.json is created on first launch.
4. (Optional) Run the admin UI:  BlocksBeyondTheStars.Api(.exe)
5. Friends connect to your IP on the gameplay port.
```

On low-power ARM64 boards, prefer an SSD over a microSD/eMMC for the world database to
reduce wear and improve autosave performance.

## 3. Configuration (`config/server.json`)

Created on first run; editable directly or through the admin UI.

| Key | Meaning | Default |
|---|---|---|
| `serverName` | Display name | `Blocks Beyond the Stars Server` |
| `worldName` | Save folder under `saves/` | `world_001` |
| `gameplayPort` | UDP gameplay port for native clients; also the HTTP/WebSocket port when WebSocket is enabled | `31415` |
| `adminPort` | HTTP port for the admin UI | `31416` |
| `maxPlayers` | Connection cap | `12` |
| `serverPassword` | Required to join (empty = none) | `""` |
| `whitelistEnabled` / `whitelist` | Restrict who may join | `false` / `[]` |
| `adminPlayers` | Player names granted the Admin role on join (CLI: `--admins "a,b"`) | `[]` |
| — | Allow admin cheat commands (`/tp`, `/give`, …) in every mode (CLI only: `--admin-cheats true`; the bundled singleplayer/host launcher always passes it) | `false` |
| `adminPassword` | Required for admin API calls | `""` |
| `autoSaveIntervalMinutes` | Autosave cadence | `5` |
| `backupIntervalMinutes` | Minutes of **play** between two rotating backups (`0` = off) — see §6 | `60` |
| `backupKeepCount` | How many rotating backups of each kind are kept (1–50) | `5` |
| `viewDistanceChunks` | Chunk stream radius | `4` |
| `nearColumnRadiusChunks` | Radius (chunks) around each player where the full vertical column streams and stays loaded — the guaranteed reach of bases, air, fluids, NPC paths and the Crystal Net (2–8; the in-browser game uses 3) — see below | `4` |
| `nearColumnChunksUp` | Chunks above the player's chunk a near column streams (2–3; 3 down is fixed; the in-browser game uses 2) | `3` |
| `maxAnchoredChunks` | Chunks per world kept loaded away from the players for Crystal Nets, lifts and base builds while someone is on that body (0 = off, at most 8192; the in-browser game uses 128) — see below | `512` |
| `tickRate` | Simulation Hz (10–20 recommended) | `15` |
| `seed` | World seed of a NEW world, any `long` incl. negative (plain ASCII digits, read the same in every system language); 0 = derive it from the world name. An existing world keeps the seed stored in its save. The game's own new-world form always passes one (random unless the player typed one). | `0` |
| `world.starSystemCount` / `world.hiddenStarMap` | The galaxy a NEW world is created with: its size (1–64; CLI `--systems`) and whether each player charts its star map (CLI `--hidden-map`, see [HIDDEN_STAR_MAP.md](HIDDEN_STAR_MAP.md)). A first `server.json` is written with `36` / `true`; a file from an older version keeps its values (12 open systems) until you change them. An existing world keeps the galaxy it was created with. | `36` / `true` |
| `startPlanet` | Starting planet type | `varied` |
| `adminBindAddress` | Admin UI bind address | `127.0.0.1` |
| `gameplayBindAddress` | Which interfaces the native UDP gameplay port binds: empty = every interface, `127.0.0.1` = this machine only, or one IPv4 address (`--bind`, `BBS_BIND`) | *(empty)* |
| `enableWebSocket` | Enable browser/WebGL WebSocket gameplay transport | `false` |
| `webSocketBindAddress` | WebSocket HTTP bind host (`+` for all interfaces/reverse proxies) | `localhost` |
| `databaseProvider` | Save backend: `sqlite` or `postgresql` | `sqlite` |
| `postgresConnectionString` | PostgreSQL connection string (prefer env/secret) | `""` |
| `aiLevel` | Optional AI text backend: `Off`, `TextOnly` (AI only re-words NPC/VEGA text), `Suggest` (AI missions land as drafts), `Auto` (published) — see §8 | `Off` |
| `aiBackendUrl` | Base URL of the optional AI backend | `http://127.0.0.1:8077` |
| `aiTimeoutSeconds` | HTTP timeout for AI-backend calls (players never wait on it — AI lines upgrade later) | `35` |
| `aiLinesPerMinute` | Per-world budget for AI-personalised NPC/VEGA lines (bucket of 6, at most 2 requests at once; `0` = none) | `4` |

**Machine catch-up (#2269).** A world sleeps while nobody is on it. When a player comes back, the Crystal Net
machines that were running when the world stopped (drills, drill lasers, matter senders, fabricators, harvesting
pots and trays) catch up for at most `rules.machineCatchUpMinutes` of the absence (`0` = off; CLI
`--machine-catchup <minutes>`, at most 1440; world admins change it in-game under the world rules; default `60`).
The work is bounded per machine and spread over the first ticks after the return (32 block edits per tick, one
transaction each), so a large base costs a short burst, never a long stall.

**Bases per world (#2996) and base yield (#2999).** `rules.basesPerWorld` caps the base cores one player may found on one
planet, moon or asteroid field (CLI `--bases-per-world 1|2|3|5|8|12`, default `5`; `1` is the old one-base rule; lowering it never
removes a base that stands). `rules.baseYieldPercent` sets how fast base cores and player stations gather resources for their
builder (CLI `--base-yield 0|50|100|200` — Off / Half / Normal (default) / Double, the same steps as in-game). The yield is computed from the wall clock when a store is read, so it costs nothing while nobody plays. World admins
change both in-game under the world rules.

**Sleep until morning (#4848).** `rules.nightSkip` says how many players must choose it in a bed before the night of their
world is skipped (CLI `--night-skip off|1|2|3|all`; world admins change it in-game under the world rules; default `all` =
everybody on foot on that world). Only that world's time of day moves, never the system clock.

**"Back to my ship" (#2286).** The pause menu's rescue teleport for a player stuck on foot: back aboard the own ship
when it is landed on the same body, never in a fight or while falling, once every three minutes, no device or energy
(the server checks every gate; see `GameServerReturnToShip.cs`). It is a world rule — `rules.returnToShip`, CLI
`--return-to-ship true|false`, world admins toggle it in-game under the world rules — on by default and **off on the
`dangerous` preset**, so a hard world keeps the walk back.

**Tutorial (#2466).** Whether the tutorial story pack runs: `rules.tutorialPolicy` = `Auto` (default — every new player
starts it and can skip it at any time; a brand-new player with a current client is asked once whether they want it,
#2499), `Courses` ("Short courses only", #2498 — new players skip the basic training
silently and the story starts at once, while VEGA still offers the short courses at their moments; a player already in the
training keeps it), `OptIn` (offered, starts only on the player's request — veteran servers) or `Off` (no training, no
courses); CLI `--tutorial auto|courses|optin|off` for a fresh world (the save keeps its rule afterwards). The save stores
the rule as a number and `Courses` is the appended 3: a server older than #2498 reads such a save as `Auto`; in a
`config/server.json` write `Courses` only for a server that knows it. An admin changes it on a running
world in the in-game world rules (Tab → Character, *Tutorial*) or with the chat command `/tutorial policy <value>`. The
story choice (`--story none`) never switches the tutorial off. No preset switches it off (`family` = `Auto`).

**Main story and story pace (#2472).** `--story <id>` picks the world's main story for a fresh world (an installed
world-story pack; `none` = no story, sandbox; empty = the default VEGA story) and `--story-density sparse|normal|dense`
how fast it unfolds — both are what the game's world-creation **Stories** page emits (together with `--tutorial`, only
values that differ from the defaults), and both are baked into the save like every world option. The pace is
live-editable by a world admin (in-game world rules, *Story pace*; `SetWorldRulesIntent.StoryDensity`): a faster pace
reveals the beats its score already covers at once, a slower one never takes a heard beat back. The main story is
switchable live too (#2506, in-game world rules, *Main story*): switching VEGA off and on again keeps the world's and the
players' progress, and on a restart the save's last choice wins over `--story`. Hosted worlds (WorldHost,
glitch) pass no story flag, so they run VEGA with the tutorial on `Auto`; an uploaded singleplayer save keeps the rules it
was created with.

**Side stories (#3347).** `--disable-stories <id>,<id>` switches installed side stories off for a fresh world — the
world-creation **Stories** page lists every side story (kind `side`, not the festival stories, which follow `--festivals`)
with a switch, default on, and emits only the ones switched off. A switched-off story never starts in that world and brings
nothing (no lore, dialogs, texts or star systems); the save keeps the list in its rules (`GameRules.DisabledStoryPacks`).
Each player can still switch a running side story off for themselves in the Journal.

### Environment-variable overrides (containers)

Every key above can also be set with a `BBS_*` environment variable, which is the natural way to
configure the [Docker image](#10-running-in-docker). Precedence is **`server.json` < environment <
command line**, so env vars override the file but the in-game host's CLI flags still win.

| Variable | Maps to | Variable | Maps to |
|---|---|---|---|
| `BBS_SERVER_NAME` | `serverName` | `BBS_ADMIN_PASSWORD` | `adminPassword` |
| `BBS_WORLD` | `worldName` | `BBS_ADMIN_BIND` | `adminBindAddress` |
| `BBS_PORT` (`BBS_GAMEPLAY_PORT`) | `gameplayPort` | `BBS_ENABLE_WEBSOCKET` | `enableWebSocket` |
| `BBS_ADMIN_PORT` | `adminPort` | `BBS_WEBSOCKET_BIND` | `webSocketBindAddress` |
| `BBS_MAX_PLAYERS` | `maxPlayers` | `BBS_SAVES` | `savesRoot` |
| `BBS_PASSWORD` (`BBS_SERVER_PASSWORD`) | `serverPassword` | `BBS_DATA` | `dataDir` |
| `BBS_ADMINS` | `adminPlayers` (comma-separated) | `BBS_USERCONTENT` | `userContentDir` |
| `BBS_FLEET_ADMINS` | `fleetAdminPlayers` (comma-separated) | `BBS_NO_PLAYER_ADMINS` | `noPlayerAdmins` (`1`/`true`; default off) |
| `BBS_SEED` | `seed` | `BBS_TICK_RATE` | `tickRate` |
| `BBS_START_PLANET` | `startPlanet` | `BBS_VIEW_DISTANCE` | `viewDistanceChunks` |
| `BBS_FREE_FLIGHT` | `rules.freeSpaceFlight` | `BBS_SPACE_COMBAT` | `rules.spaceCombat` |
| `BBS_SHIP_WEAPONS` | `rules.shipWeapons` | `BBS_SPACE_NPCS` | `rules.spaceNpcEnemies` |
| `BBS_DATABASE_PROVIDER` (`BBS_DATABASE`) | `databaseProvider` | `BBS_POSTGRES_CONNECTION_STRING` (`DATABASE_URL`) | `postgresConnectionString` |
| `BBS_AI_LEVEL` | `aiLevel` | `BBS_AI_BACKEND_URL` | `aiBackendUrl` |
| `BBS_AI_TIMEOUT_SECONDS` | `aiTimeoutSeconds` | `BBS_AI_LINES_PER_MINUTE` | `aiLinesPerMinute` |
| `BBS_CHUNK_STREAM_PER_TICK` | `chunkStreamPerTick` | `BBS_CHUNK_STREAM_BUDGET_MS` | `chunkStreamBudgetMs` |
| `BBS_CHUNK_GEN_WORKERS` | `chunkGenWorkers` (default 2, 0 = generate inline on the tick) | `BBS_TICK_TIMING_LOG_SECONDS` | `tickTimingLogSeconds` |
| `BBS_BACKUP_INTERVAL_MINUTES` | `backupIntervalMinutes` | `BBS_BACKUP_KEEP` | `backupKeepCount` |
| `BBS_NEAR_COLUMN_RADIUS` | `nearColumnRadiusChunks` (default 4, 2–8) | `BBS_NEAR_COLUMN_UP` | `nearColumnChunksUp` (default 3, 2–3) |
| `BBS_MAX_ANCHORED_CHUNKS` | `maxAnchoredChunks` (default 512, 0 = off) | `BBS_ALLOW_USER_SHIP_CRAFTING` | `allowUserShipCrafting` (default off) |
| `BBS_BIND` | `gameplayBindAddress` (default empty = every interface) | | |

**Bind address of the gameplay port** (`gameplayBindAddress`, `--bind`, `BBS_BIND`): empty binds every interface (IPv4
and IPv6) — what a server other machines join needs. `127.0.0.1` binds this machine only, and one IPv4 address binds
that interface. The game's bundled singleplayer server is started with `--bind 127.0.0.1`, which is also why Windows
Firewall has nothing to ask about there — see [WINDOWS_FIREWALL.md](WINDOWS_FIREWALL.md).

The table lists the common ones. The complete list — every `BBS_*` variable and `--switch` with its aliases, fallback
variables and a one-line description — is the option table `ServerConfigOptions.All` in
[`ServerConfigOptions.cs`](../../src/BlocksBeyondTheStars.Shared/Configuration/ServerConfigOptions.cs); the server logs
the variables it applied at start-up.

**User ships** (`userContentDir/ship_types/<key>.json`, #3520): the ship editor's Save also writes each designed ship
there as one file (definition + layout). The server checks every file at start and drops a broken one with a warning
in the log. It never adds them to the shipped ships, and it refuses the keys the game reserves (`custom`, `starter`, any
shipped ship or layout). By default a user ship only flies as an NPC: a raider or a trader (`"uses": ["npc"]`, also what
a file without `uses` means). A hull wider than the 17 × 17 landing square never lands; a ship joins only worlds that
enable its `pack`. Add `"wreck"` to let new worlds crash it as a wreck — a player who repairs that wreck claims the ship.
`"craft"` lets the server accept a craft request for it only while `allowUserShipCrafting` (CLI
`--allow-user-ship-crafting true`, env `BBS_ALLOW_USER_SHIP_CRAFTING=1`) is on — the file sets the cost and blueprint, so
leave it off unless you trust the files in that folder. **This version's build menu does not list user ships**, so
players cannot craft them from the game yet whatever the option says. An owned user ship whose file you remove keeps its
name and comes back whole when the file returns; meanwhile it flies as the starter hull (the log says so).

**Structure chances** (`intercityRailChance`, `railRuinChance`, `landmarkChance`): unset by default — the chances then
come from `data/structure_types.json`. A `server.json` written before that file existed holds the old defaults (0.6, 0.35,
0.34) explicitly; the server reads exactly those values as "not set", so the data file decides. Any other value stays an
override, and the server logs once per kind when it differs from the data file.

**Fallen guardian giants** (#3680): `placeGuardianGiants` (default `true`) is the host's switch — off, the server lays no
giant on a body stamped from then on (one a world already has stays). `guardianGiantChance` (unset by default, then the
`guardian_giant` chance of `data/structure_types.json`, 0.34 — a first giant on about every third body, terrain generation
44+) overrides the chance of the first giant; any value you store counts. Both are `server.json` keys only.

**Giant ship wrecks** (#3625): `placeGiantWrecks` (default `true`) is the host's switch. Off, the server lays no giant ship
wreck on a planet stamped from then on (a planet wreck a world already has stays — it is part of the terrain) and keeps
every wreck in SPACE out of the world, an existing one too: no body on the star map, no contact; what the save holds of them
(their pins, flight spots, changes, interior, chests) is kept, and they come back as they were when you switch it on again.
`giantWreckChance` (unset by default, then the `giant_wreck` chance of `data/structure_types.json`, 0.05 — about every 20th
planet, terrain generation 42+) overrides the planet chance; it never had a written-out default, so any value you store
counts. Both are `server.json` keys only. How often the galaxy holds them is a world option like the derelicts: CLI
`--giant-wrecks off|veryrare|rare|normal|frequent` for a fresh world (the save keeps it; one wreck always drifts in the start
system unless it is `off`, which also keeps the planets free of them). The ruins of the SPS guide towers (#3893, terrain
generation 47) have the same three handles: `placeSpsTowers` (default on), `spsTowerChance` (unset = the `sps_tower` chance
of `data/structure_types.json`, 0.18) and the world option `--sps-towers off|veryrare|rare|normal|frequent`; unless they are
off, the first world with an inhabited settlement that a save visits carries one for sure
([SPS_TOWERS.md](SPS_TOWERS.md)). The giant wrecks are built from `data/giant_ships/*.json` plus the
user content folder's `giant_ship_templates/`; a broken file is dropped with a warning in the log. Building a wreck in space
takes about a second for a big ship on a desktop (several on a Raspberry Pi) and allocates 43–59 MB while it runs (about
7–15 MB stay); with `chunkGenWorkers` above 0 it runs ahead on one background thread for the systems where players fly or
sit aboard their ship, with 0 the start system's wreck is built during the boot.

**Chunk generation workers** (`chunkGenWorkers`, CLI `--chunk-gen-workers`): first-visit chunks are generated on this
many background threads, each with its own world generator and its terrain memos — about 20 MB per thread for one player
at view distance 8, about 45 MB at view distance 16 (measured 2026-11-14 on terrain generation 40). A streaming pass still
sends exactly the chunks it always sent; it just stops waiting on one core. On a small container with little RAM, `1`
keeps most of the gain. The workers run at normal priority while the tick waits for chunks and below it while they work
ahead, for a tenth of a second per chunk at most (#4911), so that the tick does not wait for a thread that gets no time on
a machine whose cores are all busy. A chunk takes about 1.5–2 ms to generate today, well inside the 240 chunks per second one player
can be sent (16 per tick at 15 Hz), so extra workers mainly help when several players explore at once. The server the
desktop game starts for singleplayer and "host a game" picks the count from the machine (#3581): 2 up to 8 logical
processors, 3 at 10, 4 from 12 on, and 2 whenever the machine has less than 12 GB of memory. A `BBS_CHUNK_GEN_WORKERS` set
in the player's environment wins over that.

**Near full-column radius** (`nearColumnRadiusChunks`, CLI `--near-column-radius`; `nearColumnChunksUp`, CLI
`--near-column-up`; #3208): within this many chunks of a player (16 blocks each) the server streams the whole vertical
column — 3 chunks down and `nearColumnChunksUp` chunks up — so those chunks are loaded on the server; farther out only
the thin band around the terrain surface is. It is the guaranteed reach of every system that only reads loaded chunks:
base walls and air, NPC paths, drones, fluids, the Crystal Net, drills. The default 4 / 3 means 64 blocks sideways and
48 blocks down and up (before #3208 it was 3 / 2: 48 sideways, 32 up). It never reaches past a player's own streaming
radius (view distance + 1), so a player with a view distance below 3 gets less. Each step costs memory per player: at
view distance 4, going from 3 / 2 to 4 / 3 adds roughly 180 chunks (≈ 1.4 MB of voxels) per player on the server and
as many on the client — most of them all-air chunks above the ground, which are cheap to send and to mesh. On a
Raspberry Pi with many players, `3` / `2` restores the old footprint. The in-browser game keeps 3 / 2.

**Anchored chunks** (`maxAnchoredChunks`, CLI `--max-anchored-chunks`; #3211): while at least one player is on a body,
the server also keeps a sparse set of that body's chunks loaded wherever they are, so a Crystal Net machine park or a base
a few hundred blocks away keeps working: every chunk with a Crystal Net cell plus each lift's shaft, then the chunks with
player builds inside each base's reach (nearest the base core first). Only chunks that actually hold something are kept,
never a whole box. The cap is per occupied world (8 KB of voxels per chunk: the default 512 ≈ 4 MB); when it cuts, whole
networks are kept smallest first and base builds nearest the core, and the server logs one line. A body nobody is on still
loads and simulates nothing — its machines catch up when someone comes back (see *Machine catch-up* above). Missing
anchored chunks are loaded a few per tick after a player arrives, never all at once. `0` turns anchoring off (only players
keep chunks loaded). The in-browser game uses 128.

### Fleet admin vs. world admin

`BBS_ADMINS` grants the in-game **Admin** role: cheats, announcements, restarts. The first player to join a
world becomes its **WorldAdmin** and keeps those powers for their own world. On a hosted fleet the first-joiner rule
is off while `BBS_WORLD_OWNER` is set: there the owner account is the WorldAdmin, not whoever joins first (#2486).

`BBS_NO_PLAYER_ADMINS=1` (CLI `--no-player-admins true`, `server.json` `noPlayerAdmins`) is for a server where every
player is an anonymous guest, like the glitch.fun arcade worlds, which the WorldHost starts with it. No saved player
role grants admin there. A player whose saved role is Admin or WorldAdmin is demoted to Player when they join, and the
change is saved and logged. A fresh world's first joiner is not made WorldAdmin either. Admin then comes only from the
configuration: names in `BBS_ADMINS` and a verified `BBS_WORLD_OWNER` keep their role, and fleet admins keep their
powers because those were never a role. Off by default; leave it off for a normal community server, or nobody can
change its world rules in-game.

**The in-game admin view** (F8, [ADMIN_MODE.md](ADMIN_MODE.md)) — players and positions, event log, direct chat,
reports, jump and follow — is open to every admin of a world, without cheats. On a self-hosted, LAN or singleplayer
world a world admin uses it **invisibly** (no damage, free flight). On an official hosted fleet world (an instance with
a join-token secret) a world owner who is not a fleet admin gets the **visible** variant only: the panel, but no
invisibility, jump or follow, no positions (the body only), and their direct lines are screened and logged — a
child-safety rule. There, a player's "Call an admin" also reaches the operators (notify channel + report inbox,
`reportType` `admin-call`), since the owner may be away for days. Reports filed in the world are stored in the save's
`player_report` table, so a world admin sees them even when no report inbox is configured.

`BBS_FLEET_ADMINS` is a step above and means "operator of this installation". It unlocks the invisible **observer
mode** (`/spectate`) and the cross-body `/goto` everywhere, and the invisible admin view on hosted worlds, because those
reach into worlds other people own. Two deliberate properties:

- It is **never written into a save.** Roles live in the player record, and player records travel with an
  exported/re-uploaded world — an operator-level role stored there would follow the world onto machines the
  operator does not control. The elevation is recomputed from config on every join.
- It is **not a world option.** A world owner cannot switch off the operator's ability to look at their world,
  which would defeat the point on a hosted fleet. The role is the whole gate; the "admin cheats" world option
  does not apply.

On a hosted fleet, set `fleetAdmins` on the WorldHost (`BBS_WH_FLEET_ADMINS`) — it forwards the list to every
world container as `BBS_FLEET_ADMINS`. Left empty (the default), observer mode is off for the entire fleet.

Reaching **any** world (issue #495): a fleet admin signed in with a **developer account** (one registered with
the secret `BBS_WH_RESERVED_CLAIM_CODE`) sees an extra "All worlds (operator)" section in the client's
Official Worlds screen — every world on the fleet, private ones included — and joins password-protected worlds
without the password. The gate is double-locked: developer account **and** fleet-admin join name. Config load
auto-adds every fleet-admin name to `ReservedNames`, so the name that carries this power can never be
registered or played by anyone else. Name matching is case-insensitive on both sides.

`BBS_FREE_FLIGHT=true` is useful for hosted WebGL realms where every player should be allowed to launch and fly
manually right away. It also upgrades older world metadata that was saved before free flight became the default,
while leaving the rest of that world's saved rules intact.

### Player names & name verification

A player's name keys their server-side state (inventory, position, role). Two protections
are built in: a name that is **currently online** cannot join a second time, and the first
join under a name **claims** it with a per-install client secret — later joins must present
the same secret or are rejected ("name belongs to another player"). Only a hash of the
secret is stored in the save. The very first player ever to join a fresh world becomes its
**WorldAdmin** (unless a hosted owner or `noPlayerAdmins` is configured, see above); names listed in
`adminPlayers` get the Admin role on join.

> **In-game hosting:** the client's **Open to friends** switch in *My worlds* (#3664; it was the main menu's **Host
> Game**) runs this same server as a
> child process (any singleplayer save, "open to LAN" style) with `--max-players`,
> an optional `--password`, and the host's name in `--admins`. On Windows the host screen
> first checks that the firewall lets other machines reach that server and offers to add
> the one rule it needs ([WINDOWS_FIREWALL.md](WINDOWS_FIREWALL.md)).

## 4. Ports & networking

- **Native gameplay**: UDP `gameplayPort` (default 31415). Forward this on your router for
  desktop native clients. The port binds every interface unless `gameplayBindAddress` says
  otherwise. On a Windows host, add an inbound allow rule for the server (UDP, that port):
  Windows Firewall asks once when the server first starts, and an account without
  administrator rights only gets block rules from that dialog.
- **Browser/WebGL gameplay**: when `enableWebSocket=true`, the server also listens for HTTP/WebSocket
  upgrades on `gameplayPort`. Browsers connect with `ws://` or `wss://`; reverse proxies and managed
  hosts must allow WebSocket upgrade traffic to the game server. Azure Container Apps should use HTTP/auto
  ingress to target port 31415 for WebGL, then clients use the app's `wss://...` URL. Native UDP clients
  still need a UDP-capable host.
- **Connection limits (both transports)**: a connection that has not joined the world within **30 s** is
  closed (#3194) — silent connections, ones that only sent something else and ones whose join was refused — so
  nobody can hold the transport slots without logging in. The log says `Connection N did not join within 30s —
  closing it.` A browser client that stops reading what the server sends is dropped once more than **32 MB** wait
  for it or one write is blocked for **60 s** (#3195; log: `Dropped browser WebSocket connection N: it is not reading
  what the server sends (…)`); a normal join of a whole view needs a few MB at most. Incoming packets whose declared
  LZ4 size is more than LZ4 can produce from the bytes received are dropped before anything is allocated (#3190).
- **Admin UI**: HTTP `adminPort` (default 31416), bound to `127.0.0.1` by default so it
  is **not** reachable from outside. Only change `adminBindAddress` if you understand the
  risk, and always set an `adminPassword` first.

## 5. Admin UI (dashboard + HTTP API)

The admin UI is its own small executable, **`BlocksBeyondTheStars.Api(.exe)`**, shipped in the
server package next to the game server. It reads the **same `config/server.json`**
(resolved relative to its own folder), so run it from the server install directory. Start
it and open the dashboard in a browser:

```text
http://127.0.0.1:31416/        i.e. http://<adminBindAddress>:<adminPort>/
```

The dashboard shows server/world status and lets you edit the configuration, create and
list backups, tail the server log, and manage admin missions / content packs. If an
`adminPassword` is configured, enter it in the dashboard's password field — it is sent as
an `X-Admin-Password` header with every API call. Without a password the UI relies on the
loopback bind and shows a warning in the status. Live operations on a *running* server
(kick/ban, start/stop) are intentionally not part of this UI.

From a source checkout the same UI runs with
`dotnet run --project src/BlocksBeyondTheStars.Api`. Note that it then resolves
`config/server.json` relative to its **own build folder** (`bin/Debug/net10.0/`), not the
game server's — for a shared config run both executables from one published install
directory.

### HTTP API

Everything the dashboard does is plain HTTP under `/api` (JSON; add the
`X-Admin-Password` header when a password is set):

| Route | Meaning |
|---|---|
| `GET /api/status` | Server/world snapshot (name, world, ports, players, backups, warnings) |
| `GET` / `PUT /api/config` | Read / replace `config/server.json` |
| `GET` / `POST /api/backups` | List / create a world backup |
| `GET /api/logs?lines=200` | Tail the server log |
| `GET` / `POST /api/missions`, `DELETE /api/missions/{id}` | Admin mission editor |
| `GET` / `POST /api/content-pack` | Export / import a content pack |

Example call without the dashboard:

```powershell
Invoke-RestMethod http://127.0.0.1:31416/api/status -Headers @{ 'X-Admin-Password' = '<password>' }
# or: curl -H "X-Admin-Password: <password>" http://127.0.0.1:31416/api/status
```

The host also serves a public-facing **`/portal`** landing page — a polished page with the
JuMaVe Games + game logos, one-click client downloads (Windows `Setup.exe` at `/download`, Linux
`.AppImage` at `/download-linux`, experimental macOS zip at `/download-mac`) and the in-app update URL.
See §9 for distributing the client this way.

## 6. Backups & saves

- SQLite remains the default. A world lives in `saves/<worldName>/world.db` with `backups/` and
  `logs/` alongside — fully portable; copy the folder to move or back up a local/self-hosted world.
- PostgreSQL is opt-in for hosted dedicated servers: set `databaseProvider` to `postgresql` (or
  `BBS_DATABASE_PROVIDER=postgresql`) and provide `postgresConnectionString` through an environment
  secret such as `BBS_POSTGRES_CONNECTION_STRING`. Each world is isolated into its own schema named
  from the world name, while logs, bug reports and JSON backup exports still use `saves/<worldName>/`.
- SQLite backups are transactionally consistent `.db` copies (`VACUUM INTO`). PostgreSQL backups are
  JSON table-export snapshots (`*.postgresql.json`) for inspection/operator recovery workflows; the game does
  not yet include an importer that restores those snapshots. For production PostgreSQL operations, also use the
  provider's built-in point-in-time backups.
- Create backups from the admin UI or the Tools CLI (`BlocksBeyondTheStars.Tools backup saves <world>`).
  The Tools CLI also honors `BBS_DATABASE_PROVIDER=postgresql` + `BBS_POSTGRES_CONNECTION_STRING`.
- **Rotating backups** run by themselves: after every `backupIntervalMinutes` of play (real time with at
  least one player online; the count is saved with the world and carries across restarts, an idle server
  takes none) the world is saved and copied to `backups/auto_<UTC time>` on a background thread. The newest
  `backupKeepCount` are kept; hand-made backups (`backup_…`) are never deleted. `0` minutes switches them off
  (CLI `--backup-interval-minutes`, `--backup-keep`). Disk use is bounded: at most `backupKeepCount` copies of
  the save per kind. For a large PostgreSQL world each copy is a full JSON export — operators with managed
  point-in-time backups can set the interval to `0`.
- **Before a game update rewrites a save** (the block ids of a save are remapped on its first open when the
  block set changed) the server writes `backups/pre-remap_<UTC time>` first. If the update would *remove*
  block types from the world and that copy cannot be written, the server refuses to start and leaves the
  world unchanged; an update that only moves ids starts with a warning.
- **Before the one-time repair of self-built ship hulls** (#2751: a hull an update before v2026.10.4 left in old
  block ids, so the ship "needs a helm / engine / door") the server writes `backups/pre-hull-repair_<UTC time>`;
  each repaired ship is named in an INFO line. The `pre-remap_…` copy that update took is read (never changed) to
  learn which older version misread the hull — keep it until the repair has run, it settles most doubtful hulls. A
  hull that still cannot be read back with certainty is left as it is and named in a WARN line — that copy still
  holds it as it was; a ship that may just be being rebuilt (its core in place, only a helm, engine or door
  missing, or a construction site) is touched only with that copy, otherwise named in an INFO line. The pass runs
  once per world, and never in a world created after v2026.10.4 (terrain generation 21 or later).
- **Before a newer server stamps an older save with its save version** (#2464) it writes
  `backups/pre-upgrade_<UTC time>` — after the stamp the older version refuses to open the world, so this
  copy is the way back if you roll the server back. One copy per upgrade (the `pre-remap_…` copy stands in
  when a remap runs at the same time), bounded by `backupKeepCount`; a copy that cannot be written only
  logs a warning — the stamp itself changes nothing else.
- **A save from a newer build is not opened by an older one**: the server exits with code `3` and one log
  line containing `[fatal] save-too-new` (the logger puts the UTC time and `[ERROR]` in front); the save is
  untouched. Update the server — or, after a rollback, restore the world's `pre-upgrade_…` copy. A hosted
  fleet (WorldHost) refuses such a save already at upload and shows a world whose save its server image
  refused as "needs a server update" instead of retrying it (HOSTED_WORLDS.md).
- **Client and server must have the same block set.** The join carries a content fingerprint; a mismatch is
  refused in both directions with "This server runs a different version of the game". During a fleet roll a
  world still running the old image refuses clients of the new build until it restarts on the matching image.
- The world is `seed + parameters + player edits`: the procedural terrain is regenerated,
  only your changes are stored, keeping saves small.

## 7. Singleplayer & in-game hosting

Singleplayer launches the **same** dedicated server as a bundled child process bound to
loopback (`--bind 127.0.0.1`), so there is no separate code path — what works solo works in
multiplayer — and nothing but the local client can reach it. The **Open to friends** switch in
*My worlds* (formerly the main menu's **Host Game**) opens that exact path to friends: it binds
every interface, raises the player cap, adds an optional join password, and announces the host's
LAN address in-game. Because friends dial in, hosting is the one case that needs a Windows
Firewall rule; the host screen checks for it before the world starts (see
[WINDOWS_FIREWALL.md](WINDOWS_FIREWALL.md)).

## 8. Optional AI backend (dynamic LLM text)

The server can use the optional Python service in [`ai-backend/`](../../ai-backend/) for
dynamic flavour text: **NPC greetings** (personal speech bubbles at vendors and mission
boards), **mission-board flavour text**, occasional **VEGA ship-AI banter**, and
admin-generated missions (`/ai <prompt>` in chat). The game is fully playable without it —
every AI text has a localized scripted fallback (DE+EN), and with `aiLevel = Off` (the
default) the server never contacts the backend.

> **Running in Docker?** The image bundles this backend and starts it automatically when you mount its
> `.env` — you don't run the steps below by hand. See [§10 → Optional AI text backend](#optional-ai-text-backend-in-the-container).

1. **Start the backend** (from a repo checkout; needs [uv](https://docs.astral.sh/uv/)):

   ```bash
   cd ai-backend
   uv run uvicorn app.main:app --host 127.0.0.1 --port 8077
   ```

2. **(Optional) Configure an LLM provider.** Copy `ai-backend/.env.example` to
   `ai-backend/.env` and set the OpenAI-compatible endpoint — **LM Studio** (self-hosted),
   **OpenAI**, or **Claude**, selected purely by env:

   ```bash
   BBTS_AI_BASE_URL=http://localhost:1234/v1   # e.g. LM Studio
   BBTS_AI_MODEL=local-model
   BBTS_AI_API_KEY=lm-studio                   # ignored by LM Studio
   ```

   With **no** provider configured the backend still works and returns deterministic
   bilingual template text.

3. **Point the game server at it** in `config/server.json`: set `aiLevel` to `Suggest`
   (valid AI missions are stored as inactive drafts for admin review) or `Auto` (valid AI
   missions are published immediately); `aiBackendUrl` defaults to
   `http://127.0.0.1:8077`. Any level other than `Off` also enables the greeting / board
   text / VEGA banter endpoints. Restart the server after the change.

4. **Verify**: `http://127.0.0.1:8077/health` should return
   `{ "status": "ok", "llm": true|false }` (`llm` says whether a model is configured).
   In-game, an admin can type `/ai <prompt>` in chat to generate a mission.

The C# server stays authoritative: AI mission plans are validated against the loaded
content and reward counts are clamped; greetings are flavour only. Backend errors are
logged and the game continues with the static text — it never crashes the server. Endpoint
details: [ai-backend/README.md](../../ai-backend/README.md); design:
[AI_MISSION_BACKEND.md](AI_MISSION_BACKEND.md).

## 9. Distributing the client from the server (installer + auto-update)

Players can install the Windows client straight from the server's own web page — no manual
zip hand-off. This uses [Velopack](https://velopack.io) (MIT) for the installer and updates.

**Build the installer** (needs a built client and the `vpk` CLI — auto-installed on first run):

```powershell
./scripts/sync-velopack-libs.ps1     # ONCE: vendor the Velopack runtime into the client, then refresh Unity
./scripts/build-client.ps1           # build the Windows player (includes the update runtime)
./scripts/publish-client-installer.ps1 -ServeDir <your server install dir>
```

That produces `BlocksBeyondTheStars-win-Setup.exe` plus an update feed
(`releases.win.json` + `*-full.nupkg`) and, with `-ServeDir`, copies them into the install's
`clients/` folder so the API serves them. Add `-Msi` to also build the machine-wide WiX MSI.

> The release version comes from `PlayerSettings.bundleVersion` (the single source of truth) unless you pass
> `-Version`; local/dev builds carry `0.1.0-dev`, which Velopack accepts (it requires `packVersion >= 0.0.1`).
> For *public* downloads you usually don't build by hand: pushing a git tag `vX.Y.Z` makes CI publish a GitHub
> Release with the Setup.exe + MSI + Portable.zip — see
> [DEVELOPER.md → Releases & versioning](DEVELOPER.md#releases-github-actions--versioning). The self-host
> portal below is the LAN/own-server channel; the two are complementary.

**On the host:** start `BlocksBeyondTheStars.Api`, and (for LAN/internet reach) bind it beyond loopback —
set `adminBindAddress` to the LAN IP or `0.0.0.0` **and** set an `adminPassword` first (§4). Only `/api/*`
is password-gated; `/portal`, `/download`, `/download-linux`, `/download-mac` and `/updates` stay public so players can reach them.

**Players:**

1. Open `http://<server-ip>:<adminPort>/portal` (default port 31416) in a browser.
2. Click **Download the Windows client** (served from `/download`) and run the installer
   (per-user, no admin rights; an unsigned build shows a one-time SmartScreen "More info → Run anyway").
   On Linux, click **Download the Linux client (AppImage)** (served from `/download-linux`), then
   `chmod +x` the `.AppImage` and run it. On macOS, click **Download the macOS client (experimental)**
   (served from `/download-mac`), unzip it and clear the Gatekeeper quarantine
   (`xattr -dr com.apple.quarantine BlocksBeyondTheStars.app`) since the build is unsigned.
3. Launch the game and **Join** the server's IP on the gameplay port (default 31415).
4. **Auto-update:** in **Settings → Software update**, paste the update URL shown on the portal
   (`http://<server-ip>:<adminPort>/updates`) and use **Check for updates**. Publishing a higher
   version with the script above lets installed clients self-update from the server.

Updates only apply to an *installed* client (not a dev/Editor or portable-zip run). Each published
version must be higher than the last.

### Play in the browser (no install)

The server can also serve the **WebGL browser client** at `http://<server>:<adminPort>/play/`. The portal's
**Play in the browser** button deep-links to it with the server host/port pre-filled (`/play/?server_host=…&server_port=31415`;
the slashless `/play` redirects there, keeping the query — the Unity page references its assets relatively, #218).
No download, no install — players just open the link, pick a pilot name and press Play (the deep-linked
menu hides the manual server picker, #221). Joining your server from the browser goes over WebSocket, so
`BBS_ENABLE_WEBSOCKET=true` is required. (The browser build has its own singleplayer — the real server runs inside
the tab and saves in the browser — but it cannot host a world for others.)

Plain `http://` is fine for this page: the WebGL player allows HTTP downloads from its own origin (its data, locale
files and music load from the page's address). Builds up to v2026.11.18 did not — opened from a LAN or Internet
address over plain HTTP they showed a menu of raw text keys and reported "Insecure connection not allowed" crashes
(only `localhost` worked); use a build from after that release, or HTTPS.

The browser build is **not** baked into the server image (it needs Unity, which can't run in the image). You
get it onto the server one of two ways:

- **Mount a locally-built folder** (works today): build the WebGL player on a machine with Unity
  (`BlocksBeyondTheStars → Build WebGL Player`, or headless `-buildMethod …BuildScript.BuildWebGL`), then
  bind-mount `client/Build/WebGL` at `/app/webgl` (see the Docker section below).
- **Auto-fetch from a release** (`BBS_FETCH_WEBGL=1`): once a release ships a `webgl*.zip` asset, the
  entrypoint downloads and unzips it into `/app/webgl`. A mounted build always wins.

If no build is present, `/play` shows a friendly "not installed yet" page instead of a blank 404.

**The TLS rule (read this before exposing it publicly):** a browser will only open the gameplay WebSocket
if the scheme is allowed for the page it is on.

| Where the page is reached | Gameplay WebSocket | Works? |
|---|---|---|
| `http://localhost:31416/play` (same machine) | `ws://localhost:31415` | ✅ browsers exempt `localhost` |
| `http://<lan-ip>:31416/play` (home LAN over http) | `ws://<lan-ip>:31415` | ✅ page is http, so `ws://` is not mixed content |
| `https://<domain>/play` (public, https) | **must be `wss://`** | ❌ unless the WebSocket has TLS — an https page **cannot** open a plain `ws://` |

The server's WebSocket gateway has **no built-in TLS**, so **public browser play needs a TLS-terminating
reverse proxy in front of the gameplay port.** Use the ready-made Caddy setup
(`docker-compose.tls.yml` + `docker/Caddyfile`, see below) which auto-provisions a Let's Encrypt
certificate, or front it with Cloudflare Tunnel / a PaaS ingress (Fly.io, Railway, Azure Container Apps —
the latter is what the original Glitch web build used). localhost and LAN-over-http need none of this.

**Where to host it (rough cost):** you do **not** need Azure or any specific cloud, and SQLite (the default)
is fine — no managed database required.

| Option | Cost (approx.) | TLS | Notes |
|---|---|---|---|
| Home PC/NAS + Cloudflare Tunnel | free (electricity) | free (Cloudflare) | the machine must stay on while people play |
| Small EU VPS (e.g. Hetzner/Netcup) | ~€4–6/month | free (Caddy + Let's Encrypt) | the typical hobby choice; `docker-compose.tls.yml` is built for this |
| PaaS (Fly.io / Railway) | free–~€10/month | free (managed) | an always-on WebSocket server may exceed free tiers |
| Azure Container Apps + managed PostgreSQL | ~€20–40+/month | free (managed ingress) | only worth it for a large always-on realm |

You can also host just the **server** on a cheap VPS and serve the static browser build for free elsewhere
(itch.io, GitHub Pages, Glitch) pointed at it with `?server_host=…` — then you only pay for the server.

## 10. Running in Docker

The dedicated server (game server **and** admin/portal/download UI, plus the optional AI text backend)
can run as a single Linux container. This is **optional**, but a tagged release **does** build and
publish the image to the GitHub Container Registry (GHCR), so you can just pull it:

```bash
docker pull ghcr.io/marceld23/blocks-beyond-the-stars-server:latest   # or a :X.Y.Z version tag
```

You can also build it yourself (`docker compose build` / `docker build`) or trigger the standalone
[`Docker`](../../.github/workflows/docker.yml) workflow from the Actions tab. The server is
Linux x64+ARM64 native, so the container runs on Linux, macOS, Windows (Docker Desktop / WSL2), a NAS
or a VPS. The **game client stays Windows-only** — the container hosts the server and hands the Windows
installer out via `/download`.

**One image, asymmetric processes.** [`Dockerfile`](../../Dockerfile) publishes the headless projects
onto the .NET 10 ASP.NET runtime image and runs them through
[`docker/entrypoint.sh`](../../docker/entrypoint.sh) under `tini` (PID 1). The split is deliberate:

- the **game server** is the critical foreground process — it receives the shutdown signal and saves
  the world before exiting;
- the **admin API** is a best-effort sidecar — it auto-restarts and never takes the game server (and
  the players on it) down with it;
- the **AI text backend** (Python) is baked in but only started when you provide its `.env` (below) —
  also a best-effort, auto-restarting sidecar.

`docker stop` sends `SIGTERM`, which the server handles directly: it drains and saves the world, then
exits 0. Give it time with a `stop_grace_period`/`--stop-timeout` of ~180 s — generous enough that even a
stop during the initial world generation of a brand-new world still ends in a clean save instead of a
SIGKILL.

Do **not** rewire the entrypoint to send `SIGINT` instead (issue #519): the game server runs as a shell
background job, POSIX has a non-interactive shell start those with `SIGINT`/`SIGQUIT` set to `SIG_IGN`, that
disposition survives `exec`, and .NET keeps an inherited `SIG_IGN` rather than installing its own handler.
A `SIGINT` sent from here is silently discarded and the container ends up SIGKILLed after the grace period
with everything since the last autosave lost. `SIGTERM` is the one signal a shell never takes away.

### Try it locally (Docker Desktop)

A quick end-to-end test on your own machine (Docker Desktop on Windows/macOS/Linux):

1. **Run it** (throwaway — no volumes, so the world is discarded on `rm`):

   ```bash
   docker run -d --name bbts -p 31415:31415/udp -p 31416:31416/tcp \
     -e BBS_ADMIN_PASSWORD=test123 -e BBS_SERVER_NAME="Local Test" \
     ghcr.io/marceld23/blocks-beyond-the-stars-server:latest
   ```

   Docker pulls the image automatically. Add `-e BBS_FETCH_CLIENT=0` to skip the GitHub
   client-installer download for a pure offline server test.

   To test a WebGL/browser client against the container, also publish the TCP/WebSocket gameplay port and
   enable the WebSocket listener:

   ```bash
   docker run -d --name bbts-web \
     -p 31415:31415/udp -p 31415:31415/tcp -p 31416:31416/tcp \
     -e BBS_ENABLE_WEBSOCKET=true -e BBS_WEBSOCKET_BIND=+ \
     -e BBS_ADMIN_PASSWORD=test123 -e BBS_SERVER_NAME="Local WebGL Test" \
     ghcr.io/marceld23/blocks-beyond-the-stars-server:latest
   ```

2. **Check it's up** — open the admin dashboard at <http://localhost:31416/> and the public portal at
   <http://localhost:31416/portal>. `BBS_ADMIN_PASSWORD` gates the `/api/*` calls (the dashboard
   prompts for it); the dashboard/portal pages themselves are public.

3. **Connect the game** — launch the Windows client → **Join** → host **`127.0.0.1`**, port **`31415`**.

4. **Watch it** — `docker logs -f bbts`, or in **Docker Desktop → Containers → `bbts`** use the
   **Logs / Inspect / Exec** tabs.

5. **Stop cleanly** — `docker stop bbts` (SIGTERM → the world is saved), then `docker rm bbts`.

For a test that survives restarts, add the named volumes shown under [Volumes](#volumes-what-to-persist).

### Quick start (Compose)

```bash
docker compose up -d        # build + run (see docker-compose.yml)
docker compose logs -f      # follow the server log
docker compose down         # SIGTERM -> clean world save, then stop
```

Configure with the `BBS_*` environment variables (see §3). At minimum set `BBS_ADMIN_PASSWORD` before
exposing the admin port. Ports: **31415/udp** (native client), **31415/tcp** (browser WebSocket, only
when `BBS_ENABLE_WEBSOCKET=true`), **31416/tcp** (admin + portal + download).

> **Fail closed:** the container binds the admin UI to `0.0.0.0`. Without `BBS_ADMIN_PASSWORD` the
> `/api` admin endpoints (config, backups, missions, content packs, logs) answer **401** on such a
> non-loopback bind — only the public pages (`/portal`, `/play`, `/download*`, `/updates`) stay up.
> Set the password (env var or `adminPassword` in `server_config.json`) to enable the dashboard.

### Or plain `docker run`

```bash
docker build -t bbts-server .
docker run -d --name bbts \
  -p 31415:31415/udp -p 31415:31415/tcp -p 127.0.0.1:31416:31416/tcp \
  -e BBS_ADMIN_PASSWORD=change-me -e BBS_MAX_PLAYERS=12 \
  -v bbts-saves:/app/saves -v bbts-config:/app/config -v bbts-clients:/app/clients \
  --stop-timeout 60 bbts-server
```

### Volumes (what to persist)

| Volume | Holds |
|---|---|
| `/app/saves` | SQLite world + `backups/` + `logs/` **and `/bump` bug reports** (`<world>/bumps/`) |
| `/app/config` | `server.json` (created on first run; env vars override it) |
| `/app/clients` | the published clients the portal serves: Windows `*Setup.exe` at `/download` + Linux `*.AppImage` at `/download-linux` + experimental macOS `*-osx-*-Portable.zip` at `/download-mac` |
| `/app/webgl` | the Unity WebGL browser build served at `/play` — bind-mount a local `client/Build/WebGL`, or let `BBS_FETCH_WEBGL=1` fetch the release `webgl*.zip` |

### Browser play from the container

To serve the in-browser client (§"Play in the browser"), put a WebGL build on the `/app/webgl` volume —
either bind-mount a locally-built `client/Build/WebGL` (`-v "$PWD/client/Build/WebGL:/app/webgl:ro"`) or set
`BBS_ENABLE_WEBSOCKET=true` + `BBS_FETCH_WEBGL=1` to auto-pull it from the release. Then open
`http://localhost:31416/play`. For a **public** deployment (https), use `docker-compose.tls.yml` — it adds a
Caddy reverse proxy that auto-provisions TLS so `wss://` works (a plain `docker run` over the public internet
will fail the WebSocket on https). See the TLS table in §9.

```bash
BBS_DOMAIN=play.example.com BBS_ADMIN_PASSWORD=change-me \
  docker compose -f docker-compose.tls.yml up -d
```

### PostgreSQL instead of SQLite (optional)

SQLite (the default) needs no setup and is right for most self-hosted realms. For a larger/long-running
realm you can switch the authoritative world store to **PostgreSQL** with the overlay compose file — it adds
a `postgres:16-alpine` service and points the server at it (`BBS_DATABASE_PROVIDER=postgresql` +
`BBS_POSTGRES_CONNECTION_STRING`):

```bash
docker compose -f docker-compose.yml -f docker-compose.postgres.yml up -d
# public TLS: docker compose -f docker-compose.tls.yml -f docker-compose.postgres.yml up -d
```

Override `POSTGRES_DB` / `POSTGRES_USER` / `POSTGRES_PASSWORD` via a `.env` file or the shell. The world then
lives in Postgres (back it up with `pg_dump`); the `saves` volume still holds logs and `/bump` reports.

### Client download from the container

A Linux container can't *build* the clients, so on start the entrypoint pulls the newest `*Setup.exe`,
`*.AppImage` **and** the experimental `*-osx-*-Portable.zip` from the latest GitHub Release into
`/app/clients` (best-effort; each asset is fetched independently, so a missing one never blocks the
others — controlled by `BBS_FETCH_CLIENT=1`/`0` and `BBS_CLIENT_REPO`). The portal (`/portal`) and the
one-click `/download` (Windows) / `/download-linux` (Linux AppImage) / `/download-mac` (macOS zip) routes
then work as in §9. Without them the portal still runs and the download routes report "nothing published
yet"; you can instead drop a `Setup.exe` / `.AppImage` / macOS zip into the `clients` volume yourself.

### Bug reports (`/bump`) in a container

The in-game **bug report / `/bump`** feature works unchanged from a container: the client sends the
report (with its screenshot) over the network and the server writes a JSON snapshot (+ the JPG) to
`saves/<world>/bumps/`. Because that lives on the **`saves` volume**, reports survive restarts and are
retrievable from the host — browse the volume, or `docker cp bbts:/app/saves/<world>/bumps ./bumps`.
(Reports only divert to a repo's `bugreports/server/` when the server runs from inside the game's own source
checkout – a folder above it holds `BlocksBeyondTheStars.sln` (#3223) – which a normal container is not; any other
git repository above an install is ignored.)

### Optional AI text backend in the container

The Python AI backend from §8 is **bundled into the image** (its own venv) but **only starts when you
configure it** — otherwise no Python process runs. It is enabled when either:

- an **`ai-backend/.env`** file is mounted into the container at `/app/ai-backend/.env` (the normal
  way — copy [`ai-backend/.env.example`](../../ai-backend/.env.example) and fill in one provider), or
- a **`BBTS_AI_BASE_URL`** environment variable is set on the container.

Set `BBS_AI_BACKEND=1`/`0` to force it on/off explicitly. When it starts it listens on the in-container
`127.0.0.1:8077`, which is the game server's default `aiBackendUrl` — so you only need to turn the
server's usage on with **`BBS_AI_LEVEL=TextOnly`** (NPC/VEGA lines and board flavour only, no AI missions),
**`Suggest`** (AI missions as drafts) or **`Auto`** (published); any non-`Off` value also enables NPC greetings /
board flavour / VEGA banter (see §8), paced by `BBS_AI_LINES_PER_MINUTE` (default 4, `0` = authored lines only).
With no `.env` and `BBS_AI_LEVEL=Off` (the defaults), the game is fully AI-free and no backend runs.

```yaml
# docker-compose.yml — enable the bundled AI backend
services:
  server:
    environment:
      BBS_AI_LEVEL: "Suggest"
    volumes:
      - ./ai-backend/.env:/app/ai-backend/.env:ro
```

> Bundling LangChain/LangGraph makes the image noticeably larger. The AI backend is still entirely
> optional and the game runs identically without it; only the image size grows.

## 11. Optional: your own bug-report inbox (ReportHost)

By default a self-hosted server **never phones home**: automatic crash reports are only written to the
local `crashreports/` folder, and uploading stays off until you set an endpoint key. If you want your
players' server crashes collected in one place **you** control, run the standalone **ReportHost**
container (SQLite + screenshots, keyed read API, Basic-Auth admin UI) and point your game server at it:

```bash
# 1) run the inbox (see docker-compose.reports.yml / docs/developer/REPORT_HOST.md)
BBS_REPORTS_WRITE_KEY=my-write-key BBS_REPORTS_ADMIN_USER=me BBS_REPORTS_ADMIN_PASSWORD=secret \
  docker compose -f docker-compose.reports.yml up -d

# 2) tell the game server to upload its crash reports there
#    (docker-compose.yml → services.server.environment, or config/server.json)
BBS_CRASH_REPORT_ENDPOINT: "http://reports-host:31418/api/bugreport"
BBS_CRASH_REPORT_KEY: "my-write-key"
```

Reports are then browsable at `http://localhost:31418/admin` (Basic Auth). The player-facing **F1
feedback** dialog is unaffected — it reports to the official developers regardless of which server the
player is on. Full endpoint/config reference: [REPORT_HOST.md](REPORT_HOST.md).

## 12. Optional: moderation pings, name screening (#938) + chat filter (#1207)

Three opt-in knobs for operators of public servers (all empty/off by default) — plus the chat filter,
which is ON by default and has its own switch below:

- `BBS_NOTIFY_URL` — an [ntfy](https://ntfy.sh) topic URL (or any webhook accepting a plain-text
  POST). The server pings it, fire-and-forget, when a player files `/reportpaint` / `/reportshape`
  and when someone joins under a watch-listed name. Use a dedicated topic with an unguessable name.
- `BBS_BLOCKED_WORDS` — comma-separated EXTENSION of the built-in name block list (substring-matched
  with case/diacritic/separator/leetspeak folding; joins under a matching name are rejected). Only
  long, unambiguous terms belong here.
- `BBS_WATCH_WORDS` — comma-separated EXTENSION of the built-in watch list: joins are ALLOWED but
  logged and pinged to `BBS_NOTIFY_URL`. Short entries match whole name tokens only; prefix an entry
  with `=` to pin it to token-only matching (e.g. `=support`).

Both lists ship with sensible defaults (slurs and unambiguous extremist terms blocked; extremist
number codes, serial-killer names and authority impersonation watched), so most operators never need
to touch them. `/reportpaint`/`/reportshape` rows also land in your ReportHost inbox automatically
when section 11 is configured.

**Chat content filter (#1207, on by default).** Every chat line is screened server-side before it is
relayed: profanity is masked (`***`, the sender is told once per session), slurs/hate terms drop the
line (the sender is told), phone numbers (10+ digits) / e-mail addresses / links / social `@handles`
(3–32 characters, #1296) are masked in *Filtered* and drop the line in *Safe*. Whole-word matching after case/diacritic/leet/repeat/homoglyph folding — German
compounds ("Assistent", "Klasse") pass; watch-list hits are relayed but pinged to `BBS_NOTIFY_URL`.
Nothing about the line is logged beyond the matched list entry. Knobs:

- `BBS_CHAT_FILTER` / `--chat-filter` — `mask` (default: the world rule decides), `off` (no screening on
  any world of this server — a private family LAN), `strict` (forces *Safe* on every world — a public
  kids' fleet). Never stored in a save.
- `BBS_FESTIVALS` / `--festivals` — the festivals of the real-world calendar (#3001,
  [FESTIVALS.md](FESTIVALS.md)): empty (default: each world's `Festivals` rule and the calendar decide), `off` (no
  festivals on any world of this server), or a festival key such as `halloween` or `diwali` (that festival on every
  world, whatever the date). Never stored in a save; the bundled singleplayer host passes the client's setting this
  way. The world admin's `/festival <key>|calendar|on|off` sits below it.
- `--chat-mode open|filtered|safe` — the WORLD rule (`GameRules.ChatMode`, persisted with the world; the
  `family` and `peaceful-creative` presets use `safe`). A `safe` launch rule is lifted onto an existing
  save that still carries the `filtered` default.
- `BBS_CHAT_BLOCKED_WORDS`, `BBS_CHAT_MASKED_WORDS`, `BBS_CHAT_WATCH_WORDS` — comma-separated EXTENSIONS
  of the built-in lists (whole-word; blocked entries of ≥5 characters also match with separators
  removed, e.g. "h.i.t.l.e.r"); `BBS_CHAT_ALLOW_WORDS` — words that never match (your escape hatch for a
  false positive in your community's language).

The default lists are EN+DE (`Shared/Moderation/ChatScreen.cs`); extend them for other languages via
the env vars above. Running a private LAN for your own family and want the raw chat? `BBS_CHAT_FILTER=off`.

### Anti-spam + temporary auto-mute (#1208)

Always on, nothing to configure. On top of the flat 700 ms per-line limit, two sliding windows end in the
same ten-minute chat cool-down:

| Trigger | Window |
|---|---|
| more than **6** accepted lines | 10 seconds |
| more than **3** filter hits (a line blocked or masked) | 5 minutes |

The sender is told immediately how long the pause lasts (`srv.chat.muted_until`), and you get one operator
ping per mute through `BBS_NOTIFY_URL` (title `chat auto-mute [<world>]`, tag `mute`) — the same channel the
name screen and watch-list hits already use.

Only chat is paused; the player keeps playing. **The counters and the mute live in RAM only** and are never
written to the save: a cool-down is not a mark on the record, and a server restart clears it. Since #1294
the mute is keyed by player id, so leaving and rejoining does *not* lift it — the cool-down simply runs out.
A watch-list hit is deliberately *not* counted — that line is relayed untouched and only pings you. A
*blocked* line is logged but does not ping you by itself; the ping comes with the auto-mute.

### An admin pauses a chat by hand (#1223)

`/silence Player [Minutes]` in chat (world admin / admin, like `/kick`) applies **the same** pause: the
player is told how long it lasts, keeps playing, and it ends on its own. `/unsilence Player` lifts it early.
Default 10 minutes, capped at a day — anything longer is a ban decision, and bans belong on the portal where
the world's identity lives. You get one `chat silenced [<world>]` ping per use.

It is deliberately **not** called `/mute`: that word is every player's own client-side command for hiding
someone from their own screen (#1209), it never reaches the server, and one word must not mean two different
things depending on who types it. There is **no gateway route** for this yet — it is an in-game verb only.

### Player reports without an account (#1222)

`/report Player [what happened]` also works **server-side** now, for everyone who has no portal account: an
arcade guest, a LAN player, anyone on your server. It needs no radio and no equipment (intercepted like
`/bump`), it is capped at 3 reports per player per 10 minutes, and it files one row through the same
ReportHost pipeline as §11 (`reportType: player-report`) plus one `player report [<world>]` ping.

The row carries the reported player's **last 10 chat lines** as evidence — the relayed text, so masked words
stay masked — and both players' arcade install ids when they have one. Those lines live in RAM per session
(20 per player) and are copied out **only** into a report a human actually filed; nothing about them is
persisted otherwise, and the reported player is never told.

### Names and AI text are screened too (#1221)

Every player-typed name — base, station, beacon label, beam pad, companion — goes through the same chat
lists before it is stored, and so does everything the optional AI backend writes (NPC greetings, mission
flavour). A refused name is rejected and the player asked for another; refused AI text falls back to the
authored, localized line, which is the same path the game takes when the backend is unreachable. All of it
follows `BBS_CHAT_FILTER`, so `off` really means off everywhere.
