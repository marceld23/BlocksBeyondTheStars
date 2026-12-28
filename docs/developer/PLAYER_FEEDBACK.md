# Player Feedback ("Spieler Feedback")

The **F1** hotkey (**F2** in browser builds — F1 is the browser's own help key, see
`FeedbackUi.Hotkey`) lets any player send a bug report **or** a feature wish — one
form, no type distinction: a title, a description, an optional e-mail, and a short note that game data plus
a screenshot are attached. On send the client posts the report to the official report inbox (the
ReportHost on the VPS — see [REPORT_HOST](REPORT_HOST.md)) and also fires the existing `/bump`
snapshot. (The key is advertised in the on-foot HUD controls hint, `ui.hud.hint`, and in the space-flight
cruise hint, `ui.space.controls`, via the `{feedback_key}` placeholder — it works in both modes;
only menus/chat/death-prompt block it. A lean variant works in the main menu as well — see
[In the main menu](#in-the-main-menu-2523).)

**The world is held while the dialog is open (#1330).** Opening the form sends the same `PauseIntent` the
Esc menu sends (see the pause notes on #612/#908/#973): in singleplayer the world stops — and saves — the
moment the dialog appears, so typing a report costs no hunger, daylight or a creature sneaking up; with
other players joined it only counts as "this player is in a menu" until everyone else is too. Every close
path (Esc, Cancel, the auto-close after a send) releases it. Every holder — the Esc menu (`menu`), this
dialog (`feedback`), the reply overlay (`feedback_reply`) and later a held cutscene (`cutscene`) — registers
by name with the world's **`WorldHoldArbiter`** (`Client.Core`, `GameBootstrap.WorldHold`, #2461): the
intent goes out with the first holder and the release only with the last one, so closing the report dialog over
the pause menu (or the menu under a held cutscene) no longer lets the world run on — the server still keeps one
pause flag per session and was not changed. The arbiter wraps one pure `WorldHoldIntent`, which repeats the
intent every 15 s — the keep-alive the server uses to drop a client that died behind its menu. The screenshot is captured *before* the hold, so it still
shows live play; the `/bump` snapshot is on the server's paused allow-list (`PausedMayHandle`, #995).

This is deliberately **player-facing** and separate from the developer `/bump` chat command (which still
exists and produces the rich local diagnostic snapshot — see [BUG_REPORTS](BUG_REPORTS.md) if present, or
`GameServerBump.cs`).

**A second way in: the mayor (#4209).** In a city of a world of terrain generation 52 the town hall's mayor opens
this very form: **E** at the mayor calls `FeedbackUi.OpenForMayor()`, which runs the ordinary `Open()` (the same hold,
the same screenshot, the same send) and writes the mayor's line `ui.mayor.feedback_intro` into the status row. It
opens only where the feedback key would (`FeedbackUi.CanLaunchInWorld`); otherwise the mayor answers like any
resident. The mayor is recognised on the client by the nameplate key (`MayorTalk`, Client.Core) — the server knows
nothing of it. See [CITY_BUILDINGS.md](CITY_BUILDINGS.md) §3.

## Flow

```
F1  (F2 on WebGL)
   │  capture full-frame JPG  (HUD visible, dialog NOT yet shown)
   ▼
FeedbackUi dialog  (title, description, optional e-mail, privacy hint)
   │  world HELD from here (PauseIntent — same hold as the Esc menu, keep-alive every 15 s; released on close, #1330)
   │  Send  (body serialized ONCE on the main thread)
   ├──────────────► HTTPS POST ──►  reports.blocksbeyondthestars.de/api/bugreport
   │                desktop: FeedbackUploader.UploadRawJson on a background Task
   │                WebGL:   UnityWebRequest coroutine (no HttpClient/threads in WASM;
   │                         the ReportHost answers the CORS preflight)
   │                on failure ──► FeedbackSpool (persistentDataPath/feedback) — retried on later
   │                              session starts, max 5 attempts, then parked in givenup/
   └──────────────► NetworkClient.SendBumpReport()  ──►  GameServer  (rich local snapshot on own/SP server)
                                                            │  when a crash-upload sink is configured
                                                            └──► same snapshot (minus image) ──► report inbox
```

### The way back: developer replies in the game (#1328)

```
world loads ──► FeedbackUi.Start: replyKey = SHA256("bbs-reply:" + secret)   secret = PlayerToken (desktop, play.*)
                                                                             │        Glitch install id (arcade)
   after 12 s, then every 10 min, ONLY while feedback/sent.json holds a report < 90 days old:
   GET reports.../api/replies?key=<replyKey>   ──► { items: [ thread with unread dev entries … ] }
        │ desktop: FeedbackReplyClient (HttpClient, background Task)   WebGL: UnityWebRequest coroutine
        ▼
   HUD line "The developers replied to your report: <title>"  +  modal (thread, "Fixed in version …")
        ├── OK / Esc ─────────► POST /api/replies/ack { key, replyIds }          (shown once, never again)
        └── question pending ─► answer box ─► POST /api/replies { key, reportId, text } ─► ack
```

- **The reply key** (`Shared/Feedback/FeedbackReplyKey.cs`) is sent with every report (`FeedbackReport.ReplyKey`).
  It is one-way, so the inbox can hand replies to exactly this install without the install secret ever
  being used as a credential. Desktop and play.bbts.de hash `ClientSettings.PlayerToken` (stable — the
  `/play/` path never changes); the glitch.fun arcade hashes `GlitchIntegration.ArcadeInstallId`, because the
  browser-local token there resets with every deployment (#1177) while the install id follows the player.
  The inbox derives the same key from `playerId` for reports sent by older clients, so those stay answerable.
- **`feedback/sent.json`** (`SentReportsLog`, Client.Core) remembers `{ id, title, sentUnix }` per accepted
  upload (the inbox's `bugReportId`), pruned at 90 days / 50 entries. It is the poll gate: an install that never
  sent feedback makes **zero** requests. Browser builds flush it with `WebGlStorage.Sync()` and adopt it from a
  previous glitch.fun deployment like the settings file.
- **Display**: `FeedbackUi` owns a second modal (own menu owner, so it never fights the F1 dialog): title,
  the thread as "Developers: … / Developers ask: … / You answered: …", the fixed-in line; **OK** acknowledges
  the shown ids (fire-and-forget) and the next queued thread follows. When the newest entry of the thread is a
  developer question (no player answer after it — derived from the thread, not from the report's status, so an
  operator who flips the status by hand does not hide the box, #1369), an answer box + **Send answer** appear;
  the answer posts, acks, closes.
- **Forgetting**: every poll names the report ids `sent.json` still holds (`ids=`), and the inbox answers with
  the ones this key can no longer read (deleted, pruned, or stored under a different key) as `gone`; those
  leave `sent.json` at once (`SentReportsLog.Forget`), so a deleted report is not polled for up to 90 days
  (#1369).
  Threads are queued while another menu/chat/death prompt owns the screen. Strings: `ui.feedback.reply.*`.
- Failures are silent (one log line); a 4xx never retries the same request. A `429` on a poll is the reply
  key's **own** per-minute budget (`BBS_REPORTS_REPLY_PER_MINUTE`, 30 by default) — never the network's report
  budget: the reply routes do not touch the per-IP ingest limiter, so a class of 30 behind one NAT can all
  poll and still file a report (#1352).

### My reports — the postbox (#4471) and "Answer later" (#4472)

The form has two tabs (`UiKit.AddSegmented`): **New report** — the form, now on its own layer so the tab can hide
it — and **My reports**, `FeedbackPostboxPane` (its own class; `FeedbackUi.Postbox.cs` wires it, so the form keeps
its state count under the client-state ratchet).

```
tab opens ──► rows from sent.json + the offline spool at once ("queued" for spooled bodies)
          ──► GET reports.../api/replies/mine?key=<replyKey>   (only now — no background traffic)
                └─► every row of the key: { reportId, category, title, status, fixedInVersion, createdUnix,
                                             replies, unseenIds }        — never description / e-mail / screenshot
          ──► FeedbackPostbox.Build(server, local, queued): merged by id, newest first
row ──► detail: the conversation + version line; unread dev lines are acked on open (and dropped from the
        reply pop-up queue); a pending question gets an answer box (POST /api/replies, then a re-fetch)
```

- **What a row shows** is deliberate: title, kind (report, texture, ship, station or town, skin, HUD frame, Test Pilot
  report — from the row's `category`), how long ago, and a status chip. Never the description, the e-mail or the
  screenshot — school PCs are shared, and the route does not even send those fields.
- **States** (`FeedbackPostbox.StateOf`, Client.Core): `Queued` (still in the spool) · `Sent` (no developer line yet) ·
  `Read` (`triaged`/`waiting_for_player`, or any developer line) · `Question` (the thread's newest entry is a developer
  question — the same `AwaitsAnswer` rule as the reply window, so a hand-flipped status hides nothing) · `Answered`
  (`player_replied` and the player wrote last) · `Done`. A done submission's version reads "In the game from version
  …", a report's "Fixed in version …".
- **Offline / older inbox / no key**: the rows this device remembers stand alone (sent, or question when marked), with
  a hint. The route is new in #4470 — until the inbox runs it, every install sees its local list.
- **"Answer later" (#4472).** The reply window's left button reads **Answer later** while a question waits. Showing a
  question marks it in `sent.json` (`SentReport.OpenQuestion`, `SetOpenQuestion`); closing the window acks the lines
  as before, but the mark stays until an answer is sent (from the window or from My reports). A question on a report
  this device did not send (a submission, another device) is recorded first so it is counted and keeps the poll alive.
  Each poll and each list fetch re-syncs the marks with the threads (`FeedbackPostbox.SyncOpenQuestions`).
- **The menu's number** — `UiPostboxMark` on the main menu's Feedback button reads `FeedbackUi.PostboxAttention`: the
  reports with an open question, a reply still queued to pop up, or unread lines in the last list, each once (cached
  for 5 s — the mark asks twice a second, the marks live in a file). With a number, the button opens My reports.

### Why client-direct for the web upload

The web POST is sent **from the client**, not relayed through the game server, so feedback reaches the
developers even when the player is on someone else's dedicated server. It is fully decoupled from the game
protocol. The parallel `/bump` message is kept so that, when the player *is* on their own / singleplayer
server, the server still writes its rich snapshot (inventory, position, surroundings, 30 s history).

What the snapshot carries (`GameServer.CaptureBump` in `GameServerBump.cs`): `player` (state, inventory,
rations, worn gear), `tutorial`, `location`, `environment`, `ship`, `surroundings` (every non-air block in a
9×7×9 box; since #3101 a cell in a non-cube form also carries `shape` — `Fence`, `Panel`, … or `custom:<index>` — with its
`yaw` and `up` face) plus `surroundingsCensus` (a block-type histogram of a 25×13×25 box, shaped cells counted apart as
`<key>#<Form>`, e.g. `stone#Fence`), `nearby`, `space` (the flight
instance while in space; the planet lists stay empty then) and `historyBefore` (one sample per second, ~30 s).
`nearby` lists, within 24 blocks, `creatures`, `npcs`, `players`, `containers` and `doors`, and since #2555
within 64 blocks the planet `machines` — the Guardian robots, scan-drones and bandits (`_planetEnemies` +
`_bandits`), each with `kind`, `Hostile`, position, `Hull`, `motion` (`patrolling`, `pausing`, `chasing`,
`fleeing`, `dazed`, or `leavingWater` for a walking robot on its way out of deep water, #2554), `water` on its
feet (`dry`, `wading`, `deep`) and `banditPhase` for a bandit. `tutorial` (#2555) holds `activeSteps` (the
player's running story-pack steps, `PlayerState.StepProgress`: key `<pack>:<step>` → events counted) and
`milestones` — only the `story:tutorial:*` and `vega:hint:*` names from `PlayerState.Milestones`, so a report
shows which training step the player was on and which tips VEGA had already given. `story` (#3386) holds the world
story — `id`, `worldChapter` / `worldChapterId`, `beatsRevealed`, `guardianSystemRevealed`, `guardianDefeated`,
`coreHacked`, `duelNode` (−1 outside the duel) — whether the reporter's `trackStarted`, and their `milestones` of every
non-tutorial pack (beats, the cutscene ledger `story:<pack>:cut:<id>` with its `:sent` keys, starts, opt-outs) plus the
`reward:*` keys, so "the cutscene did not come" can be answered from the report. `rules` holds the world's `gameMode`,
`planetEnemies` and `bandits` with the verdicts the game uses (`planetEnemiesActive`, `banditsActive`), and `missions` the
missions the reporter holds (`id`, `status`, `progress` per objective; turned-in ones stay out). Nothing of this keeps a
per-tick history.

### Server-side snapshot forwarding (singleplayer + fleet)

The rich `/bump` snapshot no longer stays local-only: when the server has a crash-upload sink configured
(`CrashReportEndpoint` + `CrashReportApiKey`, see [REPORT_HOST](REPORT_HOST.md)), `GameServer` also posts
the snapshot to the inbox — wrapped in the same wire shape as crash reports (`reportJson.reportType:
"bump"`, `source: "server"`, deliberately **no** `reportJson.kind` so the inbox files it under category
*feedback*, not *crash*). When the client attached a screenshot it rides along as a top-level `screenshot`
node (base64 JPG) so the inbox stores + shows it like an F1 screenshot — this is the reliable path for the
picture, since the client-direct F1 upload may not run on older/native builds. The send is one best-effort
background attempt; the on-disk `bumps/` file remains the source of truth.

Who has a sink: **singleplayer** — `LocalServerLauncher` hands the client's baked-in feedback key to the
bundled server as `BBS_CRASH_REPORT_KEY` (release builds only; dev builds have an empty key and stay
local-only). This also means SP server **crash reports** now upload automatically. A dev checkout that has
the key anyway (a local `BugReportBuildSecrets.Generated.cs`) uploads as well, and its server sends every queued
file in `<repo>/bugreports/crashes/` — the folder a server running inside the checkout writes to. That is why the
test projects never divert there (#4459, `BugReportPaths.IsInTestsFolder`): a test server keeps its crash and
`/bump` files in its temp world, so the faults tests provoke on purpose never reach the inbox. **Hosted fleet** —
world instances get the key from the WorldHost (`BBS_WH_CRASH_REPORT_KEY`, #363). **Self-hosted
dedicated servers** — off by default (no phone-home), opt-in via the config/env above.

## In the main menu (#2523)

The hotkey also works in the shell: `AppShell` adds a second `FeedbackUi` to itself with `Shell` set instead of
`Game` ("shell mode"). It is awake only on `FeedbackUi.IsShellFeedbackScreen` phases — main menu, world list,
Settings, Credits, the Editors overview — and only while no world is loaded (`AppShell.CurrentBoot == null`, so
Settings opened from the pause menu stays the world's). Splash, intro, loading and the editors themselves are
left out: the hand-off into a world must not wait on a form, and the editors' own keys and canvases own the screen.

- **Same form, same path, less data.** Title, description, optional e-mail and a screenshot of the menu go out as
  the same client-direct upload (WebGL: the same `UnityWebRequest` transport) under the same reply key
  (`FeedbackUi.ReplyKeyFor`). There is no world, so no `/bump`, no world hold and no game stats: the world keys
  (`location`, `worldSeed`, `health`, …) are dropped and `reportJson.source = "menu"` plus
  `reportJson.shellScreen` (the phase) say where the player was. The privacy note is `ui.feedback.hint_menu`;
  a build without the inbox key says `ui.feedback.not_configured` (in a world the `/bump` snapshot is still
  written locally, so that path keeps `sent_local`).
- **Hotkey guard.** It does not open while a text field has focus (`UiKit.TextFieldFocused`, which includes the
  pad's on-screen keyboard) or while Settings waits for "press a key" (`UiSettings.CapturingKey`) — F1 may be
  the very key being bound.
- **Modality without a world.** There is no menu-owner arbiter in the shell, so the dialog's own scrim blocks
  clicks, `FeedbackUi.ShellOwnsCancel` keeps AppShell's cancel (Esc / pad B) from also leaving the screen
  underneath (it covers the frame the dialog closed in, whichever `Update` runs first), and
  `FeedbackUi.ShellModalOpen` suspends the menu screens' pad focus like the What's-new modal does (#2165).
- **Replies.** The shell instance polls and shows developer replies in the menu too, under the same rules
  (only with a report in `sent.json`). While a world is loaded it sleeps — the world's own instance polls —
  closes anything it had open without acknowledging it and drops its queue, so a thread is shown by whichever
  instance is awake. Because `SentReportsLog` caches its file on first use and the shell instance lives as long
  as the app, shell mode opens the log fresh for every read and write (as `CreationSubmitDialog` does).
- **Spool.** Only the world's instance flushes `FeedbackSpool` at its start — two instances draining it at once
  could send a queued report twice — so a report queued offline from the menu goes out with the next world.
- **Language.** The dialogs are built once per instance; the shell instance rebuilds them when Settings changed
  the language (a new `Localizer`) before it shows one again.

## Textures in reports (#1964) and texture submissions (#1965)

**Every F1 report and every client crash report** carries a `reportJson.texturePack` node:
`{ replaced, localEnabled, localCount, localKeys[≤24], worldShown, worldCount, worldKeys[≤24] }`. Players can
repaint the game for themselves (texture pack) and admins for a whole world (world textures), so "the grass
looks wrong" is no longer a statement about the game's own grass. Keys only, never pixels.
`GameTextures.ReportInfo` is an immutable snapshot rebuilt on every layer change — the crash reporter reads it
on the log callback's thread, where the live layers must not be touched.

## Companions in reports (#4581)

**Every F1 report from inside a world** carries a `reportJson.companions` list (`CompanionReportInfo`, at most 16 entries):
`{ name, species, bodyPlan, kind, travels, following, present, knockedOut, home }`, read from the roster the server sent. A
robot whose record had lost its kind (#4580: `bodyPlan` "Robot" with an empty `kind`) gave no answer to E in three reports
in a row, and nothing in them showed why. Without companions the key is missing.

## How the frame was drawn (#2844) and browser screenshots (#2845)

**Every F1 report** carries a `reportJson.graphics` node (`GraphicsReportInfo`, filled by `FeedbackUi`):
`{ api, uvStartsAtTop, preset, presetAuto, visorEffects, visorPipeline, hudOrientation, renderScale, msaa,
antialiasing, hdr, screen, captureCover? }`. `hudOrientation` is the composite's own verdict on the visor HUD texture
at the last check (a 1×1 probe the shader writes) — `normal`, `flipped` (the composite turned it the right way up,
#2843), `nomarker`, `unknown` (no async readback, WebGL 2) or `off` (no visor pipeline). An upside-down HUD in a
report that says `normal` means the fault sat on the world's side of the composite, not in the HUD texture. `captureCover` appears only when the screenshot had to be cut (below). The upside-down browser HUD
(#2512) could not be pinned down from a report until these keys existed.

The screenshot goes through `GpuReadback.CaptureScreen`. On WebGPU the read is asynchronous and always RGBA32 —
WebGPU answered an RGB24 request with four bytes per pixel, which the old code laid out as three, so every browser
screenshot arrived as three squeezed copies. The capture texture is cleared to a sentinel colour (magenta, alpha 0)
before the frame is copied in, and the result is cut to the rows and columns the frame actually covered: in the
browser the copied back buffer can be smaller than `Screen.width × Screen.height`, and the frame then filled only
part of the texture. The pixel work (`ReadbackPixels`) lives in Client.Core and is tested headless.

**"Submit to the developers"** in the texture editor offers a painted texture for the game itself. It rides
this channel — same endpoint, spam key, spool, reply thread — but is its own dialog
(`CreationSubmitDialog`, which serves ships, stations/towns and skins too since #3262), because it asks for something else: three explicit consents (painted it myself /
the developers may use, change and distribute it / 16 or older, or the parents agreed). Nothing is sent
until all three are ticked, but Submit stays clickable: pressed with a box still open, it names what is
missing (`ui.tex.submit.need_consent`) and rings the open boxes in amber (#2576) — a button that was merely off
looked clickable and did nothing. Consent is never remembered between textures.

- The consent sentences are laid out as a point-anchored rect (position + size) with best fit 15→11, so the
  whole sentence fits its box in every language. Do not inset a `UiKit.AddButton` label with
  `offsetMin`/`offsetMax`: that is an inset only on a stretched rect — on the button's point-anchored label it
  produced a width of −24 and all three sentences vanished (#2575). `CreationSubmitDialogEditModeTests` builds
  the real dialog and checks the fit in all 14 languages, for every kind.

- The body is built by `TextureSubmission.Build` (Client.Core, unit-tested): `reportJson.reportType =
  "texture-submission"`, `reportJson.texture { key, kind, name, nickname, frames, fps, consent{…, textVersion} }`
  and root-level `attachments` (PNG strip + raw tile). The inbox files it under category `texture` — see
  *Texture submissions* in [REPORT_HOST.md](REPORT_HOST.md).
- **Data minimisation is part of the contract with the player**, who is often a child: the dialog says "no
  e-mail, no location", so the builder sends neither, nor machine facts, nor a screenshot, nor the install
  token (`playerId` stays empty — the one-way reply key is the anonymous id), and `playerName` is the
  NICKNAME typed for this purpose (or empty for "no name"), not the in-game name.
- The consent wording lives in `ui.tex.submit.check_1..3`. Changing what one of the sentences MEANS requires
  bumping `TextureSubmission.ConsentTextVersion`, which is stored with every submission.
- It works in the main menu, without a world: a body that could not be delivered goes to the shared
  `FeedbackSpool`, which the next world session flushes; an accepted one is recorded in `SentReportsLog`, so
  the reply poll runs and the answer ("ships in version …") reaches the player in the game.
- A build without the inbox key (local, fork) cannot submit and says so; "Export" still works.

### Ships, stations/towns and avatar skins (#3262)

The Ship Designer, the Station/Village editor (station and settlement mode) and the Avatar Designer have a **Submit**
button next to Save / Export skin. They share the texture's dialog — renamed `CreationSubmitDialog`, one dialog for
all four kinds — and its flow (consents, nickname or "no name", spool, `SentReportsLog`, reply thread). Per kind the
dialog has its own title, intro, name label, the first two consent sentences, "what is sent" and the thank-you
(`ui.submit.<kind>.*`, `CreationSubmitDialog.TextKey`); the age consent, nickname, note and buttons are shared, and
the texture keeps its approved `ui.tex.submit.*` wording unchanged.

- The body is built by `CreationSubmission.Build` (Client.Core, unit-tested in `CreationSubmissionTests`):
  `reportJson.reportType = "<kind>-submission"` (`ship`, `structure`, `avatar`) and `reportJson.<kind> { key, name,
  nickname, note, gameVersion, blockFingerprint (GameContent.BlockFingerprint), formatVersion: 1, cellCount, basedOn,
  payload{fileName, mimeType, bytes, rawBytes}, consent{self, grant, age, textVersion} }` (+ `structureKind` and
  `kit` for a structure). Never a top-level `reportJson.kind` — the inbox would file it as a crash.
- **One attachment**: a compact JSON document `{ formatVersion, kind, key, files: { "ship.json": {…},
  "layout.json": {…} } }` — the editor's own export files by name (a structure adds `kit.json` when its module
  belongs to a kit; a skin is `skin.json`). Above 300 KB it is gzipped (`application/gzip`). The **preview PNG**
  (640×360 from a throwaway clone of the editor camera into a RenderTexture + `GpuReadback`,
  `EditorPreviewCapture`; the avatar's from an `AvatarPreviewRig`) rides in the ordinary `screenshot` field.
- **Caps** (`CreationSubmission.MaxPayloadBytes` / `MaxCells`): ship and structure ≤ 1.5 MB after compression,
  avatar ≤ 100 KB; a structure ≤ 60 000 cells. Above a cap nothing is sent and the dialog says so
  (`ui.submit.too_large`, `ui.submit.too_many_cells`); the structure editor checks the cell cap and runs
  `ValidateForExport` (ports, seal, door lanes) before it even opens the dialog. A preview above 1 MB is dropped,
  never the creation. The key is reduced to `[a-z0-9_]` (the pull tool's folder name); the typed name travels as is.
- `basedOn` is the shipped ship/template the player loaded as a starting point (LOAD → built-in), or the shipped key
  the design still carries — the reviewer sees at once whether it is a remix. The Ship Designer keeps it across Save
  and LOAD (#4064): the export's `ship.json` and the user ship file `usercontent/ship_types/<key>.json` carry a
  `basedOn` field (the server and `tools/merge_ship.py` ignore it), because the user-content copy of a shipped ship
  goes under `<key>_2` and its key no longer tells. A ship without the field (saved before) falls back to the shipped
  ship it still is cell for cell (`ShippedShipMatch`, Client.Core).
- **An unchanged shipped ship is not sent (#4065).** Before the dialog opens, the Ship Designer compares the build with
  every shipped layout (`ShippedShipMatch.Find`: position, kind, id, tint, glow and shape of every cell; a shift of the
  whole build is ignored). A match refuses with `ui.submit.unchanged_ship` ("This is still the game's ship “…”, block
  for block …"), like an empty build — stats, texts and the cabin frame alone are nothing a reviewer can adopt, and the
  "I made it myself" consent would not hold. One painted, added or removed block is enough. The first ship submission
  (2026-11-27) was exactly that case: the shipped Hammerhead with its stats turned up.
- **The Station / Village editor does the same (#4067).** `structure.json` (`MetaJson`) and the user-content template
  (`TemplateJson`) carry `basedOn` (the server's template loader and `tools/merge_structure.py` ignore it), and both
  loaders — the user-template section and an export bundle — pass it back into `ApplyTemplate` (a copy of a shipped
  template stays based on that template). Submit compares the build, as Save exports it (`ExportCell`), with every shipped
  template of the editor's mode (`ShippedTemplateMatch.Find` over `GameContent.StationTemplates` /
  `SettlementTemplates` — on the client those hold only the shipped ones): position, kind, id, tint, glow, shape **and**
  port, mode, config, label, keep, a whole-build shift ignored. A match refuses with `ui.submit.unchanged_structure`; a
  renamed template or another tier is no change, one new sign text or device setting is. Known gap: a few old templates
  that authored doors as blocks heal into door markers on load, so their copy no longer compares equal and is sent as
  before.
- The same data minimisation as for textures: no e-mail, no install token, no machine facts; `playerName` is the
  nickname. The free text inside the files (ship name/description, device labels and configs, the skin's name) is
  listed on the inbox card for a human review — see *Creation submissions* in [REPORT_HOST.md](REPORT_HOST.md).
- The Avatar Designer's **Export** now writes the whole skin (colours as `#RRGGBB`, `facePixels`, `torsoPixels`,
  `armPixels`, `legPixels`, `helmetPixels`, `formatVersion: 2`) — the format `tools/gen_pioneer_skins.py --from-skin`
  reads; the old export dropped everything but the four colours.
- Saving no longer tells players to run tools: `ui.ed.saved_ship` / `ui.ed.saved_structure` point at Submit.

### HUD frames, and skins from inside a world (#3319)

The shared character editor (`FaceEditor`) has its own **Submit** button (`FaceEditor.Submit.cs`) in both hosts — the
main menu's Avatar Designer and the in-game *Appearance* editor, which had no submit button before. In *Character* mode
it sends the skin (`skin.json`, kind `avatar`, as above; the logic moved from `AvatarEditor.Submit.cs` to
`AppearanceSubmit`); in *HUD frame* mode the new kind **`hud`** (`CreationSubmission.KindHud`, cap 100 KB):
`hud.json` from `HudFrameSubmissionFile` (`formatVersion`, `key`, `name`, `size`, the four 32 × 32 tiles
`corner`/`top`/`side`/`bottom` in the pixel editor's base32 palette, `twinkle`, `twinkleColors`) and a 960 × 540 PNG of
the frame (`HudFrameComposer`) as the preview. Texts `ui.submit.hud.*`. The canvas is committed before the dialog
opens. The inbox side is in [REPORT_HOST.md](REPORT_HOST.md) (category `hud`; deploy the reports image first).

## Code map

| Concern | File |
|---|---|
| Payload model | `src/BlocksBeyondTheStars.Client.Core/Feedback/FeedbackReport.cs` |
| HTTP uploader (testable, no Unity) | `src/BlocksBeyondTheStars.Client.Core/Feedback/FeedbackUploader.cs` |
| Bounded offline retry queue | `src/BlocksBeyondTheStars.Client.Core/Feedback/FeedbackSpool.cs` |
| Reply key derivation (shared with the inbox) | `src/BlocksBeyondTheStars.Shared/Feedback/FeedbackReplyKey.cs` |
| Sent-reports memory = the poll gate | `src/BlocksBeyondTheStars.Client.Core/Feedback/SentReportsLog.cs` |
| Reply poll / ack / answer client (testable, no Unity) | `src/BlocksBeyondTheStars.Client.Core/Feedback/FeedbackReplyClient.cs` |
| Tests (reply key, sent log, reply client vs local `HttpListener`) | `tests/BlocksBeyondTheStars.Client.Tests/FeedbackReplyTests.cs` |
| WebGL transport (POST + generic JSON request) | `client/Assets/BlocksBeyondTheStars/Scripts/FeedbackWebGlTransport.cs` |
| Tests (local `HttpListener` endpoint) | `tests/BlocksBeyondTheStars.Client.Tests/FeedbackUploaderTests.cs` |
| Tests (spool life cycle) | `tests/BlocksBeyondTheStars.Client.Tests/FeedbackSpoolTests.cs` |
| UI + capture + dual send | `client/Assets/BlocksBeyondTheStars/Scripts/FeedbackUi.cs` |
| My reports: rules (merge, states, keys) / pane / tabs + "Answer later" / menu number | `src/BlocksBeyondTheStars.Client.Core/Feedback/FeedbackPostbox.cs` / `client/Assets/BlocksBeyondTheStars/Scripts/FeedbackPostboxPane.cs` / `FeedbackUi.Postbox.cs` / `UiPostboxMark.cs` |
| Tests (postbox states, merge, open-question marks, the mine route) | `tests/BlocksBeyondTheStars.Client.Tests/FeedbackPostboxTests.cs` · `FeedbackReplyTests.cs` |
| Texture submission: body / dialog | `src/BlocksBeyondTheStars.Client.Core/Feedback/TextureSubmission.cs` / `client/Assets/BlocksBeyondTheStars/Scripts/CreationSubmitDialog.cs` (+ `.Send.cs`) |
| Ship / structure / avatar submission: body / preview / editors | `src/BlocksBeyondTheStars.Client.Core/Feedback/CreationSubmission.cs` / `client/Assets/BlocksBeyondTheStars/Scripts/EditorPreviewCapture.cs` / `ShipEditor.Submit.cs`, `StructureEditor.Submit.cs`, `AvatarEditor.Submit.cs` |
| Texture-pack note in reports | `src/BlocksBeyondTheStars.Client.Core/Feedback/TexturePackReportInfo.cs` (snapshot kept by `GameTextures.ReportInfo`) |
| Tests (submission body, consent gate, texture-pack note) | `tests/BlocksBeyondTheStars.Client.Tests/TextureSubmissionTests.cs` · `CreationSubmissionTests.cs` (shape, gzip, caps, consent, no personal data) |
| Tests (submit dialog: consent layout in 14 languages × 4 kinds, missing-consent hint) | `client/Assets/Tests/EditMode/CreationSubmitDialogEditModeTests.cs` |
| Wired into the world | `client/Assets/BlocksBeyondTheStars/Scripts/WorldRig.cs` |
| Wired into the menu (shell mode, #2523) | `client/Assets/BlocksBeyondTheStars/Scripts/AppShell.cs` |
| API key (build secret) | `client/Assets/BlocksBeyondTheStars/Scripts/BugReportBuildSecrets.cs` |
| Icons | `client/Assets/Resources/icons/btn_feedback.png`, `btn_postbox.png` (the My reports tab) |
| Strings | `data/locales/{de,en}.json` — `ui.feedback.*`, `ui.postbox.*`, `ui.contribute.feedback` |

The uploader lives in the Unity-free `Client.Core` assembly and uses `System.Net.Http.HttpClient` (not
`UnityWebRequest`) so the **exact same code** runs in the Unity player and in the headless test suite, which
points it at a local `HttpListener` ("simulierte lokale Schnittstelle"). Only the blocking HTTP POST runs on
a background `Task`; the report (which reads Unity APIs) is built and serialized on the main thread first.
**Exception: WebGL** — WASM has neither sockets nor threads, so `FeedbackUi` posts the identical serialized
body via a `UnityWebRequest` coroutine instead (same endpoint + `x-bugreport-key` header; the ReportHost's
CORS answer on `/api/bugreport` makes the cross-origin call possible from play.* / glitch.fun pages).

A failed upload is never lost: the body is queued in `FeedbackSpool` (`persistentDataPath/feedback`,
IndexedDB-backed on WebGL) and retried on later session starts — bounded to `MaxAttempts = 5` per report
(counted in the file name), after which the file is parked in `givenup/` for a manual send. The player sees
`ui.feedback.queued` instead of an error.

## The API key (spam gate, not a secret)

The key only gates spam/abuse for the alpha — it ships inside the client and can be extracted, so the
endpoint must accept feedback **only**, cap payload size, and rate-limit. The ReportHost does exactly
that (see [REPORT_HOST](REPORT_HOST.md)); the CI secret's value is its `BBS_REPORTS_WRITE_KEY`.
(Historical: the original inbox was a Wix/Velo function at `www.blocksbeyondthestars.com/_functions/bugreport`
on the same wire contract — builds released before the cutover still post there.)

`BugReportBuildSecrets.ApiKey` is empty in committed/dev builds (so dev builds never post to production;
the dialog then reports `sent_local` after writing the `/bump` snapshot). A release build injects the real
key via a **git-ignored** partial that implements `ApplyApiKey`:

```
client/Assets/BlocksBeyondTheStars/Scripts/BugReportBuildSecrets.Generated.cs   (git-ignored)
```

### CI step (release builds)

The release workflows write the partial from the GitHub **Environment secret** `BBS_BUGREPORT_API_KEY`
(scoped to the `release` environment / `v*` tags) — never echo it:

```yaml
- name: Generate feedback API-key secret
  shell: pwsh
  env:
    BBS_BUGREPORT_API_KEY: ${{ secrets.BBS_BUGREPORT_API_KEY }}
  run: |
    $path = "client/Assets/BlocksBeyondTheStars/Scripts/BugReportBuildSecrets.Generated.cs"
    @"
    namespace BlocksBeyondTheStars.Build
    {
        public static partial class BugReportBuildSecrets
        {
            static partial void ApplyApiKey(ref string key) => key = "$env:BBS_BUGREPORT_API_KEY";
        }
    }
    "@ | Set-Content $path
```

## Open items

- Set the `BBS_BUGREPORT_API_KEY` Environment secret to the deployed ReportHost's write key (the old
  `WIX_BUGREPORT_API_KEY` secret is obsolete after the cutover).
- Keep the legacy Wix endpoint accepting until pre-cutover builds have died out, then retire its key.
- Keep the portal privacy page in step with `ui.feedback.hint`: `privacy.summary.reports` (all 14 portal
  locales, `src/BlocksBeyondTheStars.WorldHost/Locales/`) plus the German sections 2 and 5 of
  `WorldHostPortalPages.Privacy` describe what an in-game report carries, the one-way reply key, in-game
  answers, retention (no automatic expiry on the official inbox today) and deletion on request (#1329).
