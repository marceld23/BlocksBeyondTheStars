# In-Game Wiki + Data-Cube Arcade Minigames

Two in-game features, both rendered **natively in Unity** (no embedded browser):

1. **Codex (Wiki)** — an always-available in-game reference. The Tech/Ships/Blocks/Items/Recipes/Planet-Type
   chapters are generated live from the content JSON; the **Systems & Worlds** chapters are discovery-gated
   (only places the player has actually visited appear). Reached from a **Codex** button in the in-game menu
   header.
2. **DataQubes** — the player's collection of "data fragments": 22 bundled minigames (Blockfall,
   Asteroid Breaker, Circuit Weaver, Signal Tuner, Drone Rescue, Cargo Sorter, Blueprint Scramble, Orbit
   Slingshot, Laser Mirror Grid, Micro Miner, Star Map Memory, Alien Glyph Decoder, Reactor Balance, Oxygen
   Loop, Comet Courier, Docking Simulator, Data Fishing, Nanobot Repair, Planet Scanner, Void Solitaire, since
   #3352 the Note Key — which is also a **story minigame**, see below — and since #4154 the Start Sequence, the
   minigame of the drive-failure incident). The first 21 are **recovered from "data cubes"** scattered on planets
   (the Start Sequence joins the collection the first time a player restarts a failed drive, see
   [INCIDENTS.md](INCIDENTS.md)), then run from a **DataQubes** button in the menu
   header. All games share one C# **host** (`MinigameHost` + `Canvas2D`): a uniform shell
   (start/help/pause/result), an abstract input model and the blue-line theme. Finishing a run grants
   **knowledge points** (server-side, rating-scaled, repeatable). Highscores are local-only.

   A Creative world's "unlock all" option also recovers **every** data fragment up front (for testing).

> **History:** these features originally ran as HTML/JS inside an embedded browser (UnityWebBrowser/CEF).
> That whole layer was removed in PR #58 (native rewrite) — all 20 games were ported to C# and the Wiki now
> renders natively. Removing CEF also unblocked the Linux/macOS builds. The per-game `/// Port of web/...`
> doc-comments record where each game was ported from; the old `web/` source folder no longer exists. See ADR
> `docs/developer/adr/0009-embedded-browser-wiki-arcade.md` (superseded).

## How it fits together

```
Data cube on a planet (server entity, deterministic per body, some bodies have none)
   └─ press E ─→ UnlockGameIntent(cubeId, gameKey)  ─→ server validates proximity
                                                       ─→ PlayerState.UnlockedGames += key (persisted, SP+MP)
                                                       ─→ GameUnlocks (server→client) ─→ Arcade collection

Menu "Codex"/"DataQubes" button
   ├─ WikiUI      → renders articles natively: list articles.json + texts wiki/locales/<code>.json
                      (WikiArticleText) via WikiMarkup, {key:Action} tokens filled
   └─ ArcadeUI    → MinigameHostUI runs MinigameRegistry.Create(key) — a pure C# IMinigame
                      └─ on game-over: MinigameHost reports {score, rating} → server grants knowledge,
                         local best stored in ClientSettings
```

### Server (verified, built into the bundled server)
- `PlayerState.UnlockedGames` + `PlayerSnapshot.UnlockedGames` — persisted like `UnlockedBlueprints`.
- `GameServerDataCubes.cs` — `StampDataCubes()` scatters 0–N cubes per body (≈45% none), deterministic from
  the world seed; cubes are server entities (not blocks). `HandleUnlockGame()` validates proximity. The cube
  → game mapping reads the keys from the bundled `data/minigames/catalog.json` (resolved as
  `<DataDir>/minigames/catalog.json`).
- Net messages (`MinigameMessages.cs`, registered in `NetCodec` tags 118–121): `DataCubeList`,
  `UnlockGameIntent`, `GameUnlocks`, `MinigameResultIntent` (finished run → server grants knowledge points,
  5 per star newly earned on that game — a per-player best-rating ledger in `PlayerState.Milestones`
  (`arcade:<game>:star:N`) stops replays from farming research (#767), in
  `GameServerDataCubes.HandleMinigameResult`). The client reports **every** completed run (`ArcadeUI`) and
  leaves the dedupe to that ledger — it must not gate on the local personal best, which is per install
  and per game key, not per world (#1069).
- Gated by `ServerConfig.PlaceDataCubes` (default on). A Creative world (`CreativeUnlockAllBlueprints`) also
  unlocks every minigame via `UnlockAllGames`.

### Client / shared
- `MinigameRegistry` (`Client.Core`) — the authoritative list of native games, keyed and **ordered** the same
  as `data/minigames/catalog.json`. `Create(key)` yields a fresh `IMinigame`; `ForSeed(seed)` backs the
  cube → game mapping. Pure (Unity-free), unit-tested headless.
- `MinigameHost` (`Client.Core`) — the engine-free heart of the Arcade (the C# successor to the old shared JS
  framework): drives the start/help/pause/result shell, the input model and the result→knowledge bridge,
  drawing into a `Canvas2D`.
- `MinigameHostUI.cs` (Unity) — gives the host a uGUI body: a point-filtered `RawImage` fed from the game's
  `Canvas2D` each frame. Needs no UWB/CEF, so it builds on every platform.
- **Words on the canvas: `Canvas2D.Label` (#3382).** `Canvas2D.DrawText` rasterises with the built-in 5×7
  `BitmapFont`, which knows only A–Z, digits and a few signs — Cyrillic, CJK, even ä/ö/ü come out blank. So a canvas
  also carries a **label layer**: `canvas.Label(x, y, text, colour, scale, align, maxWidth)` / `LabelCentered(...)` take
  the same position and scale as `DrawText` but are not rasterised; `MinigameLabelLayer` (Unity) draws them over the
  surface with the real UI font (`UiKit.Font`, Rajdhani + the Noto fallbacks), scaled with the surface, a too-long text
  shrunk into `maxWidth` (default: the room to the canvas edge). Labels are retained like pixels — `Clear` drops them —
  and the uGUI texts are pooled, so per-frame redraws cost no GameObjects. Rule: **every localized word goes on a
  label; `DrawText` is for digits, scores and fixed ASCII only.** `Canvas2D.UndrawableText` remembers the last text
  `DrawText` could not spell; `MinigameLabelTests` runs every registered game with a Cyrillic fake localizer and fails
  when one draws a localized word with the bitmap font.
- `MinigameCatalog.cs` (Unity) — loads `StreamingAssets/data/minigames/catalog.json` for UI metadata
  (icon/title/desc + cube seed → game). On WebGL this comes from the cached StreamingAssets data folder.
- `WikiUI.cs` + `WikiArticleText` + `WikiMarkup` (`Client.Core`) — load the article list
  `StreamingAssets/data/wiki/articles.json` and the texts of the player's language (`wiki/locales/<code>.json`, with
  English beside it), and render the articles natively (discovery-gated Systems & Worlds chapters from the player's
  visited set). See **Codex articles** below for the storage, the fallback and the key tokens.
  A chapter is rendered as a **column of uGUI Texts**, split by `UiTextChunks.Split` (`Client.Core`) at
  paragraph boundaries into chunks of ≤ 10 000 characters: one uGUI `Text` past ~16 250 characters trips
  `VertexHelper`'s 65 000-vertex `ArgumentException` and draws **nothing** — the Guide and Items chapters
  went blank that way once the content grew (#1097). Articles and descriptions may grow freely; a new
  data-fed Text elsewhere must chunk the same way (or render per-entry rows like What's New).
- **Pictures (#2259).** An article body may hold `<img src="wiki/img/<name>.png">`. `WikiMarkup.Segments` cuts the
  body at its pictures (only plain `wiki/img/*.png` paths count — anything else is dropped), and the guide chapter
  draws each picture between its text blocks (`RawImage`, never wider than the column, at most its own size). The
  PNGs live in `data/wiki/img/` and ship with the rest of `data/` (desktop and browser alike). Keep them small (the
  six circuit diagrams are 9–20 KB each) and **wordless**, so one picture serves every language — the article text
  around it names the parts. The Crystal Net diagrams are drawn by `tools/wiki/gen_circuit_diagrams.py` from the
  game's own item icons (`py tools/wiki/gen_circuit_diagrams.py` from the repository root).
- `DataCubeView.cs` — renders the glowing cube (texture `Resources/props/data_cube`, point light, pulse),
  proximity hum (`data_cube_hum`), and the E label. `PlayerController` E-interact sends the download +
  plays `data_cube_download`.
- `GameBootstrap` mirrors `UnlockedGames` + builds the discovered-systems/worlds set for the Wiki.

### Content (source vs runtime)
`client/Assets/StreamingAssets/` is **git-ignored and generated** (like `client/Assets/Plugins`). The tracked
**source** lives under repo-root **`data/`** and is copied into `StreamingAssets/data/` by `scripts/sync-client-libs.ps1`
(run it after editing, then refresh Unity; the same script also syncs the music library `client/Music/` →
`StreamingAssets/music/`, see `MUSIC_TRACKS.md`). `data/` is also bundled into the dedicated-server build
(`scripts/publish-server.ps1`/`.sh`), so the server gets the catalogue too:
- `data/minigames/catalog.json` — the game catalogue (order is authoritative; see below).
- `data/wiki/articles.json` — the Codex guide's article list (ids, order); `data/wiki/locales/<code>.json` — the
  article texts per language (see **Codex articles** below).
- The rest of the UI text comes from the existing locale files (`data/locales/<code>.json`, also synced).
- **In-game information only.** The Wiki articles and the `*.desc` texts the Codex shows (planets, blocks, items,
  blueprints) describe a thing as the player meets it in the game. Who had the idea is credited in the Credits
  screen (`ui.credits.body`), the README, the changelog and the devblog, never in a description (#2182, guarded by
  `ContentTests.Descriptions_HoldInGameInformationOnly_NoCreditLines`).

### Codex articles (#2508)
- **Storage.** `data/wiki/articles.json` is the article **list**: `[ { "id": "welcome" }, … ]` — ids and order, no text.
  The **texts** are flat per-language tables `data/wiki/locales/<code>.json`, the format of the game's locale tables:
  `"wiki.<id>.title": "…"`, `"wiki.<id>.body": "<p>…</p>"`. English and German hold every article; the other twelve
  languages may hold any subset. `WikiArticleText` (`Client.Core`) reads the list, `en.json` and the player's table
  from the data folder (`StreamingAssetsCache.DataDir` — the browser build downloads the tables like any data file).
- **Fallback per article.** An article reads in the player's language only when that table has its title **and** its
  body; otherwise the whole article reads English — so a half-translated Codex, and an article added after the last
  translation pass, are normal states. A missing table reads English, a broken one too (WikiUI logs a warning).
- **Key tokens.** A body or title names a control as `{key:Action}` (a real `InputAction` such as `Interact`,
  `PlanetMap`, `FeedCreature`, or a pseudo-action `Jump`, `Crouch`, `Mine`, `Place`, …) — never as a key letter, a
  mouse button or a pad button. WikiUI fills them with `HudUi.ExpandKeyTokens` (prompt form, like the item
  descriptions): the player's bound key on the keyboard, the pad button, the touch label (or ACT for a verb without its
  own button). A body's tokens are filled **after** `WikiMarkup.ToUnityRichText`, so a glyph that looks like markup
  stays verbatim. Write the sentence so it reads with "E", "(X)", "LB" or "USE" alike; "({key:PlanetMap})" never shows
  doubled parentheses. Every action used needs its bracket word `ui.vega.act.<Action>` in all fourteen core tables.
- **Markup.** The body is the small HTML subset `WikiMarkup` converts (`<p> <ul> <li> <b> <i> <img src="wiki/img/…">
  <span class="link" data-link="…">`); `&amp;` for "&".
- **Adding an article.** Add `{ "id": "my-topic" }` at its place in `articles.json` (lower case, hyphens), then
  `wiki.my-topic.title` and `wiki.my-topic.body` to **both** `data/wiki/locales/en.json` and `de.json` (same position).
  The community languages follow with the next translation pass (`TRANSLATION_GUIDE.md`, Step 6); until then the
  article reads English there. Changing an English article's meaning: delete its two keys from the twelve community
  tables first, then re-translate.
- **Guards** (`CodexTextGuardTests`, client suite): the list and the EN/DE tables name the same articles; EN/DE name no
  key literally; every token is a real action with its bracket word in all fourteen tables; every table holds only
  articles English has, no blank text, the English tokens and the English markup — the same paragraphs, list items and
  pictures in the same order and, within each, the same inline tags (their order may follow the language's word
  order), properly nested. `WikiArticleTextTests` covers the reader and the fallback; a new table file must also be in
  `StreamingAssetsCache.FallbackManifest` (`StoryUiFixesClientTests.TheBuiltInFallbackList_MatchesTheDataFolder`).

### Generated assets (via `tools/ai-assets`, committed to the project)
- `Resources/props/data_cube.png` (OpenAI) — cube texture.
- `Resources/audio/data_cube_download.mp3`, `Resources/audio/data_cube_hum.mp3` (ElevenLabs) — SFX
  (ClientAudio loads clips by filename).

---

## Story minigames: the note key (#3352)

A minigame can also be opened **by the server, with a context** — today the Sounders pack's note-key minigame
(`note_key`, `NoteKeyGame`), the decoding of a Song Disc. The same game is the 21st catalogue entry and runs in the
DataQubes arcade with three random rune words. (Appending it moved the cube → game mapping from "seed mod 20" to
"seed mod 21", so existing cubes gave another game from then on; since #4154 the mapping is pinned, see
**Adding a new minigame** below.)

**Incidents open minigames too (#4154).** A random mini event ([INCIDENTS.md](INCIDENTS.md)) opens the same window for
any registered minigame: `StoryMinigameStart` with the context `incident:<incident id>` (`IncidentWire`) and the game's
key — the Start Sequence for a drive failure, the Signal Tuner for an unknown signal, the Circuit Weaver for a glitch
in the base core. `StoryMinigameRules` (Client.Core) decides which game runs, which texts the window shows (the game's
own title, the `ui.incident.minigame_*` lines) and when Skip is offered (`IncidentWire.FailuresBeforeSkip` = 2 failed
tries); the run reports only finished or failed (no answers), and the server trusts it — as it trusts an arcade
result — because an incident's reward is a few knowledge points. A result for a minigame the server did not open is
ignored.

**The Start Sequence (#4154).** `start_sequence`, `StartSequenceGame` + `StartSequenceRun` (Client.Core): six switches in
a 3 × 2 grid light up in an order, the player presses them in the same order; three rounds of 3, 4 and 5 switches, each
round extending the last. A wrong press shows the order again and counts a mistake; eight mistakes fail the run. Pointer
and touch press a switch; the arrows move a highlight, Confirm presses, Primary / Secondary / the on-canvas button show
the order again.

- **The game.** The Sounders' note alphabet (`Shared/Sounders/SounderAlphabet`): a letter is two tones, the first picks
  the row of a 7 × 4 table, the second the column. `NoteKeyPuzzle` (Client.Core, the rules) plays one word per round (a
  disc's phrase is three words, `SongDiscs`); a right pick writes the letter into the word and the table (it is learned), a
  wrong one costs a mistake and sings the letter again, three wrong picks on one letter show it (no dead end), and only
  eight mistakes fail the run. `NoteKeyRun` draws the word's slots, two "again" buttons and the table (headers named by
  `ui.note.names`); a sung tone lights its row (first tone) or column (second tone). Pointer: cells and headers; keys:
  arrows + Confirm, Primary = the word again, Secondary = the letter again.
- **Sound for minigames.** `MinigameApi.PlayNote(instrument, tone)` and `PlayPhrase(instrument, notes, noteSeconds)` (on
  the pause-aware game clock) go to `MinigameHost.NoteSink`; the Unity host (`MinigameHostUI`) plays them as the
  procedural cue `note_<instrument>_<tone>` through `ClientAudio`, a headless host has no sink and drops them.
- **The flow.** A Song Spindle singing a story disc the player has not decoded (`snd:disc:<disc>` missing) for a player
  whose Sounders pack runs → `StoryMinigameStart` (tag 330: game, context = the disc, its words, the letters the player
  already knows, the server's failure count). The client opens `StoryMinigameUI` (its own canvas, order 62, a modal with a
  `MinigameHostUI` in **story mode** — no "beat your best" lines, its Close closes the window) and reports every finished
  or failed run with `StoryMinigameResultIntent` (tag 331: the spelled words, `Completed`, or `Skip`). The server
  (`GameServerNoteKey.cs`) accepts only the disc it offered; right words decode the disc (milestone `snd:disc:<disc>`,
  `disc:decoded`, the hidden blueprint the disc carries becomes visible), anything else counts a failed try and re-sends
  the start with the new count. From two failed tries the window shows **Skip** (VEGA's offer) and the server accepts it.
  The intent passes the singleplayer pause (the window holds the world). Offers and counts are RAM-only: a player who left
  opens it again at the spindle.

---

## Adding a new minigame (author-only — not user-moddable)

A native minigame is a C# class plus one entry in the catalogue. Two files change:

### 1. Implement `IMinigame`
Add `<Name>Game.cs` under `src/BlocksBeyondTheStars.Client.Core/Minigames/Games/`. Implement the
`IMinigame` interface — the mechanic, update/draw against the `Canvas2D` the host hands you, and call the
host's completion API (`{score, rating 1..3}`) on finish. Words the player reads on the canvas are locale keys put
on the label layer (`canvas.Label`/`LabelCentered`), never `DrawText` — see **Words on the canvas** above. The host owns the shell (start/help/pause/result),
the input model and the result→knowledge bridge, so you don't wire rewards per game. Reusable engines live
alongside (e.g. `FlowPuzzleGame` powers Circuit Weaver + Oxygen Loop). Keep it engine-free (no `UnityEngine`)
so it stays headless-testable.

### 2. Register it in `MinigameRegistry` **and** `data/minigames/catalog.json`
- Append the factory to `MinigameRegistry.Entries` (`Client.Core/Minigames/MinigameRegistry.cs`).
- Append the matching entry to the `games` array in `data/minigames/catalog.json`:
  ```json
  {
    "key": "mygame",
    "icon": "🎲",
    "titleKey": "minigame.mygame.title",
    "descKey": "minigame.mygame.card_desc"
  }
  ```
  `titleKey`/`descKey` are locale keys — add the strings for every language to `data/locales/*.json`
  (the game's own `Title`/`Desc`/`Hint`/`Help` are `minigame.mygame.*` keys too).
- `key` must be unique and match the registry key. It's what gets stored in the player's collection.
- **Order is authoritative and must match the registry order:** a data cube maps its seed to a game by index —
  `seed mod MinigameRegistry.CubeGameCount`, which is pinned at **21** (#4154): a cube only ever holds one of the
  first 21 games. So appending a game no longer changes which game an existing cube gives — but a game appended
  after the first 21 is **never given by a cube** and must reach the player another way (the Start Sequence is
  added to `PlayerState.UnlockedGames` by the drive-failure incident; a Creative world's "unlock all" gives every
  game). Never change `CubeGameCount`; **reordering/removing changes which cube grants which game** (and would orphan
  keys already in players' saved collections). Unit tests guard that the registry and the catalogue stay in lockstep
  and that the Unity catalogue maps with the same rule.

### 3. Sync + test
- Run `scripts/sync-client-libs.ps1` (copies `data/* → StreamingAssets`), then refresh Unity.
- Headless: `dotnet test` exercises the registry/host and each game's logic without Unity.
- In-game: use a Creative world ("unlock all") to get every fragment in the DataQubes menu.

Scoring note: "higher is better" (rating 1–3 drives the knowledge reward). For move/time-based games convert
to a higher-is-better score + rating before reporting completion.

All player-facing text goes through `minigame.*` locale keys in `data/locales/*.json`; sound WAV/OGG/Opus only.
