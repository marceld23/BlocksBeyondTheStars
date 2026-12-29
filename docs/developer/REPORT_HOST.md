# ReportHost — the bug-report inbox

A standalone service (`src/BlocksBeyondTheStars.ReportHost/`) that receives the game's **F1 player
feedback** and **automatic crash reports**, stores them, and serves them back to the developer. It
speaks **exactly the wire contract the game already uses** against the original Wix/Velo endpoint, so
neither the client (`FeedbackUploader`) nor the server (`CrashReportUploader`) needs any change — you
only point an endpoint URL (and key) at it.

It is deliberately **independent of the game/hosted-worlds deployment**: one small container, one data
volume, no Docker socket, no game protocol. A self-hoster can run their own instance (or none — every
credential defaults to off, and nothing in the game phones home without an operator-set key).

```
game client (F1 feedback) ──┐                                   ┌── admin UI  /admin        (Basic Auth)
                            ├── POST /api/bugreport ──► SQLite ──┼── read API /api/reports   (x-report-read-key)
game server (crash flush) ──┘    (x-bugreport-key)    + files    └── screenshots
```

## Endpoints

| Method & path | Auth | Purpose |
|---|---|---|
| `POST /api/bugreport` | header `x-bugreport-key` | Ingest — same JSON body the game sends to Wix; responds `{ ok, bugReportId }` |
| `GET /api/reports?since=&status=&category=&source=&limit=&cursor=` | header `x-report-read-key` | Delta-sync list: `{ items, nextCursor, hasMore }`, ascending `createdAt` |
| `GET /api/reports/{id}` | read key | One report (full, incl. parsed `reportJson` without the reply key) |
| `GET /api/reports/{id}/screenshot` | read key | The screenshot image |
| `GET /api/reports/{id}/attachment/{index}` | read key | One file of a submission (texture, ship, structure, avatar), as a named download (see *Texture submissions* / *Creation submissions*) |
| `PATCH /api/reports/{id}` `{"status":"new\|triaged\|waiting_for_player\|player_replied\|done"}` | admin Basic Auth, JSON content type | Triage from scripts/CI — covers the whole report pair (#1380); the answer lists the rows changed as `reportIds` |
| `DELETE /api/reports/{id}` | admin Basic Auth | Permanent delete of the report and its paired half (incl. screenshots + reply threads) |
| `POST /api/reports/{id}/replies` `{"text","question":bool,"fixedInVersion"?}` | admin Basic Auth, JSON content type | Developer answer / follow-up question (#1327) — scriptable twin of the detail-page form |
| `GET /api/replies?key=&since=&ids=` | header `x-bugreport-key` | **Client poll**: threads of this reply key with unread developer entries, plus `gone` for the remembered `ids` the key can no longer read (CORS on) |
| `POST /api/replies/ack` `{"key","replyIds":[]}` | header `x-bugreport-key` | Client marks shown developer entries read |
| `POST /api/replies` `{"key","reportId","text"}` | header `x-bugreport-key` | The player's in-game answer to a question (max 3 per report) |
| `GET /api/replies/mine?key=` | header `x-bugreport-key` | **In-game postbox** (#4470): every report of this reply key, newest first, at most 50 — title, category, status, version and the thread only; without the `/bump` twins and crash reports (CORS on) |
| `GET /admin`, `/admin/report/{id}` | admin Basic Auth | Server-rendered admin UI: list, filters, detail, screenshot, status buttons, reply thread + form, delete |
| `POST /admin/report/{id}/reply`, `/status`, `/delete` | admin Basic Auth + `csrf` form field | The detail page's forms (see *Admin CSRF guard* below) |
| `GET /admin/report/{id}/attachment/{index}`, `…/{index}/view` | admin Basic Auth | The same file for the operator (PNG, raw tile, JSON or gzip); `/view` serves a PNG inline for the detail page's preview |
| `GET /admin/export?status=&category=` | admin Basic Auth | One-click JSON file download of everything matching the filters (the UI's "Download JSON" button): every stored column except the reporter's reply key, which is also stripped from the exported copy of the payload (`ReportJson`; the database keeps it), so the file carries no reply key (#2921). Caveat: `PlayerId` is still exported, and for client-direct reports (desktop, play.\*) that is the install's player token, from which the reply key can be re-derived (`FeedbackReplyKey.Derive`) |
| `GET /healthz` | none | Liveness |
| `GET /api/whatsnew?v=&p=[&k=update][&ls=]`, `GET /api/whatsnew/lang/{code}` | none (public content, CORS on) | The game's "What's new?" feed and one community-language file; the feed fetch counts the game start or the update restart and may carry a late session length (see *Release notes and game starts*) |
| `POST /api/playtime?v=&p=&s=` | none (CORS on, per-IP limit) | The game's direct session-length report when it quits (see *Session lengths*) |
| `PUT /api/whatsnew/files/{name}` | header `x-whatsnew-key` | Replaces one release-notes file |
| `GET /admin/starts?days=&updates=&short=`, `/admin/starts.csv?days=` | admin Basic Auth | The game-start statistics page and its CSV export |
| `GET /api/playtests`, `/api/playtests/mine`, `/admin/playtests…`, `POST /api/reports/{id}/confirm` … | see there | The playtest catalogue of the game's Test Pilot page and the confirm of a playtest report — [PLAYTEST_TASKS.md](PLAYTEST_TASKS.md) |

List items are camelCase (`id`, `title`, `description`, `email`, `gameVersion`, …, `status`,
`createdAt` ISO-8601 UTC, `screenshotUrl` or null, `attachments` — `[{ index, fileName, mimeType, bytes, url }]`,
empty for everything but a submission —, `reportJson` as a parsed object: the stored payload minus the
client's top-level `replyKey`, so neither the list nor the single report ever carries a reply key, #2921). `since` and the
keyset `cursor` (`<createdUnix>:<id>`, returned as `nextCursor`) are both exclusive, so a puller that
stores the last `createdAt`/cursor never re-fetches or skips rows.

A typical pull loop (PowerShell):

```powershell
$h = @{ 'x-report-read-key' = $env:BBS_REPORTS_READ_KEY }
$page = Invoke-RestMethod "https://reports.example.com/api/reports?since=2026-07-01T00:00:00Z&limit=100" -Headers $h
$page.items | ForEach-Object { "{0}  {1}  {2}" -f $_.createdAt, $_.category, $_.title }
# follow $page.nextCursor while $page.hasMore
```

## Configuration (`BBS_REPORTS_*` env vars)

| Variable | Default | Meaning |
|---|---|---|
| `BBS_REPORTS_BIND` / `BBS_REPORTS_PORT` | `127.0.0.1` / `31418` | Bind address/port (the Docker image defaults bind to `0.0.0.0`) |
| `BBS_REPORTS_DATA_DIR` | `reporthost` (`/data` in Docker) | Holds `reports.db` + `screenshots/` + `attachments/` |
| `BBS_REPORTS_WRITE_KEY` | *(empty = ingest rejects everything)* | The `x-bugreport-key` clients must present — a spam gate, not a secret (it ships in the client) |
| `BBS_REPORTS_READ_KEY` | *(empty = read API off)* | Independently rotatable key for pull scripts / CI |
| `BBS_REPORTS_ADMIN_USER` / `BBS_REPORTS_ADMIN_PASSWORD` | *(empty = admin UI off)* | Basic-Auth credentials for `/admin` and the mutating API |
| `BBS_REPORTS_MAX_BODY_BYTES` | `4000000` | Kestrel request cap (fits report + ~1.5 MB screenshot) |
| `BBS_REPORTS_INGEST_PER_MINUTE` | `10` | Per-IP fixed-window rate limit for `POST /api/bugreport` only (`0` = off) |
| `BBS_REPORTS_REPLY_PER_MINUTE` | `30` | Per-**reply-key** fixed-window rate limit for the player reply routes `/api/replies*` (`0` = off) — separate from ingest on purpose (#1352): every install polls for answers, so a LAN class behind one NAT must never spend the report budget on polls |
| `BBS_REPORTS_PLAYTEST_PER_MINUTE` | `60` | Per-IP fixed-window rate limit for the playtest catalogue fetch `GET /api/playtests` only (`0` = off) — its own budget for the same reason as the reply limiter: every client fetches the catalogue |
| `BBS_REPORTS_RETENTION_DAYS` | `0` (keep forever) | Prune reports + screenshots after N days — reports can carry an e-mail, so this is also a privacy lever |
| `BBS_REPORTS_SUBMISSION_RETENTION_DAYS` | `365` | Delete submissions (texture, ship, structure, avatar) that were **not adopted** after N days (`0` = keep) — the promise the submit dialog and the privacy page make. The older name `BBS_REPORTS_TEXTURE_RETENTION_DAYS` still works; the new one wins when both are set |
| `BBS_REPORTS_MAX_ATTACHMENT_BYTES` | `400000` | Size cap per attachment of a texture or avatar submission (at most 4 files) |
| `BBS_REPORTS_MAX_CREATION_ATTACHMENT_BYTES` | `2000000` | Size cap per attachment of a ship or structure submission (the client sends ≤ 1.5 MB, gzipped above 300 KB); the body cap above still applies |
| `BBS_REPORTS_TRUST_PROXY` | `false` | Rate-limit on the first `X-Forwarded-For` entry — only behind a trusted proxy |
| `BBS_REPORTS_WHATSNEW_KEY` | *(empty = upload off)* | The `x-whatsnew-key` the release-notes upload `PUT /api/whatsnew/files/{name}` must present |
| `BBS_REPORTS_START_COUNT_PER_MINUTE` | `20` | Per-IP fixed-window cap on how many feed fetches are counted as game starts (`0` = no cap); a fetch above it is still answered, only not counted |
| `BBS_REPORTS_PLAYTIME` | *(empty = on)* | `off`, `0` or `false` (any case) switch the session-length intake off: `ls` on the feed fetch is ignored and `POST /api/playtime` answers `204` without counting. Starts and update restarts are counted either way |
| `BBS_REPORTS_PLAYTIME_PER_MINUTE` | `120` | Per-IP fixed-window cap on direct session-length reports `POST /api/playtime` (`0` = no cap); above it the answer is `429` and nothing is counted. Its own budget, apart from the start count. 120 because a school class shares one IP and the browser reports about once a minute per player in the first five minutes (#4477) |

Everything fails closed: with no keys configured the service stores nothing, serves nothing and admin
is off. Ingest guards: description required (max 5000 chars), oversized/broken screenshots are dropped
while the report is kept (mirroring the client), screenshots are stored as files (never base64 in the
database), `429` on rate limit, `413` past the body cap.

Incoming reports are bucketed at ingest: `category` = `crash` when the payload's `reportJson.kind` is
set (as `CrashReportWriter` does), the submission category when `reportJson.reportType` is
`<category>-submission` for one of `texture`, `ship`, `structure`, `avatar` (`ReportIngest.SubmissionCategoryOf`; one
`IsSubmission` rule decides attachments and retention), otherwise `feedback`; `source`/`kind` are lifted out of
`reportJson` for filtering.

## Release notes and game starts

The inbox serves the files of the game's **What's new?** dialog and counts game starts from the fetches.

**Files.** Thirteen names are accepted and nothing else: the feed `whatsnew.json` (German and English) and one file per
community language, `<code>.json` for `es fr it ja ko nl pl pt ru tr uk zh`. They live under
`<BBS_REPORTS_DATA_DIR>/whatsnew/`, are loaded at start and held in memory with their ETag (the quoted SHA-256 hex of the
bytes). Code: `WhatsNewStore.cs`, `ReportHostWhatsNewEndpoints.cs`.

| Route | Behaviour |
|---|---|
| `GET /api/whatsnew?v=<version>&p=<platform>` | The feed as `application/json; charset=utf-8` with `ETag` and `Cache-Control: no-cache`; `304` when `If-None-Match` names the ETag (a weak `W/` form counts too); `404` while no feed is stored |
| `GET /api/whatsnew/lang/{code}` | One language file, the same ETag / `304` / `404` rules; never counts |
| `PUT /api/whatsnew/files/{name}` | Replaces one file. `403` without the right `x-whatsnew-key` (and always while `BBS_REPORTS_WHATSNEW_KEY` is empty), `404` for a name not on the list, `400 {"error":"invalid_file"}` unless the body is JSON of the expected shape — the feed an object with an `entries` array whose items each have a non-empty string `version`, a language file an object with a string `language` and an `entries` array. Answers `{"ok":true,"name":…,"etag":…}` and logs one line |

Both GETs need no key and send `Access-Control-Allow-Origin: *` (and `Access-Control-Expose-Headers: ETag`), so the
browser build can fetch them as simple GETs; an `OPTIONS` preflight is answered too. A write goes to a temporary file in
the same folder and then replaces the old file, so a reader never gets half a file. Files only change through an
authorised upload with the key.

**Counting.** Every feed fetch that carries both `v` and `p` and is answered with `200` or `304` counts as one game start.
`p` is one of `win`, `linux`, `mac`, `web`, `glitch`; anything else is counted as `other`. `v` must be a release version
`YYYY.M.N` (`^\d{4}\.\d{1,2}\.\d{1,3}$`); anything else, a development build for instance, is counted as `other`. A fetch
without both parameters is answered and not counted. Each client IP adds at most `BBS_REPORTS_START_COUNT_PER_MINUTE`
starts a minute (in memory only); above that the fetch is still answered. Stored is a table
`start_count(day, version, platform, count)` in its own file `startcounts.db` — the UTC date, the version, the platform
and the count, **no IP address, no id and no time of day**. A start goes into an in-memory buffer that is written once a
minute and when the service stops. Code: `StartCountStore.cs`.

**Update restarts.** An in-app update quits the game and starts it again; that second start would count one player
twice. The game marks it with `k=update` on its feed fetch, and the inbox counts it in its own table
`update_restart(day, version, platform, count)` instead of `start_count` — same normalisation, same per-IP limit, same
buffer. Any other `k` value is ignored (a normal start). The statistics page hides update restarts from the start
figures by default and shows them as a figure of their own. Code: `StartCountStore.Playtime.cs`.

**Session lengths.** How long the game was open — from the start of the process to its quit, at most 24 hours
(`86400` seconds; longer lengths are clamped). A length arrives in one of two ways:

| How | Request | Booked |
|---|---|---|
| Direct, when the game quits (the browser build via `navigator.sendBeacon` when its page is hidden, frozen or goes away, and on an interim cadence while it is visible — see below) | `POST /api/playtime?v=<version>&p=<platform>&s=<seconds>[&r=<seconds already reported>]`, body empty and never read | `late=0`, on the day the session **started** (UTC day of now − `s`) |
| Late, with the next start, when the direct report never arrived (crash, kill, no network, browser closed) | `ls=<seconds>` on the feed fetch, next to `v` and `p` | `late=1`, on the day it **arrives**, under that fetch's `v` and `p` |

`s` and `ls` are whole seconds — ASCII digits only, no sign, no fraction. `POST /api/playtime` answers `204` when the
length is counted, `400 {"error":"invalid_parameters"}` without `v` or `p` or with an `s` that is not an integer of at
least 1, and `429` above `BBS_REPORTS_PLAYTIME_PER_MINUTE` reports a minute from one client IP (its own limiter, apart
from the start count); CORS is open (`Access-Control-Allow-Origin: *`, an `OPTIONS` preflight is answered with
`POST, OPTIONS`). The game treats every `2xx` and `4xx` answer as done and keeps its record only after a network error
or a `5xx`, to send it late with its next start. On the feed fetch, `ls` is only taken when the start itself is counted
(the per-IP start limit), and an `ls` that is not a positive integer is ignored. With `BBS_REPORTS_PLAYTIME=off` both
ways count nothing (`POST` still answers `204`). Stored is a table
`playtime(day, version, platform, bucket, late, count, seconds)` in `startcounts.db`: the ten length buckets
`<1 min`, `1–2 min`, `2–5 min`, `5–10 min`, `10–15 min`, `15–30 min`, `30–60 min`, `1–2 h`, `2–4 h`, `>4 h` (lower
bounds 0, 60, 120, 300, 600, 900, 1800, 3600, 7200, 14400 seconds), direct or late, the count and the sum of the
seconds — **nothing per session, no IP address, no id and no time of day**. Lengths share the starts' buffer and
once-a-minute write. Code: `StartCountStore.Playtime.cs`, `ReportHostPlaytimeEndpoints.cs`.

**Corrections (`r`, #4475).** The browser reports one session several times, so the inbox must not count every report
as a new session — and must still keep no identifier. A report with `r` (the seconds this session already reported,
ASCII digits like `s`) of at least 1 moves that session from the bucket of `r` to the bucket of `s`: the old bucket
loses one session and `r` seconds, the new one gains one session and `s` seconds; inside one bucket only the seconds
grow by `s − r`. The number of sessions stays the same, so the coverage on the statistics page stays right. `r`
missing or `0` is a new session (every older game version), `r` equal to `s` books nothing (`204`), an `r` above `s` or
not an integer is `400`. A correction is booked on the start day like its first report (the browser's count runs
without gaps inside a session, so now − `s` meets the same day). Stored rows never drop below zero; a correction whose
first report never arrived only updates rows that exist, and a row left with no session is deleted. **Deploy order:**
the inbox must run this code before a game release that sends `r` — an older inbox counts each correction as a new
session.

**The browser's reports (#4474, #4476).** `client/Assets/Plugins/BbsPlaytime.jslib` sends a beacon when the page is
hidden (`visibilitychange`), frozen (`freeze`) or goes away (`pagehide`), and an interim one while it is visible on the
cadence of `PlaytimeRules.NextLiveReport` (15 s, then every minute up to 5 minutes, then every 5 minutes — every bucket
edge is reached; Unity asks one second after each step, because the page's own clock runs up to a second behind the session's — `PlaytimeRules.LiveReportDue`). A queued beacon counts as delivered; the page's local session record exists only while nothing of the
session is reported, so the late path (`ls`) never counts a reported session twice. A page hidden for more than
30 minutes ends its session at the moment it was hidden (the time after does not count); shown again, it starts a new
session without `r`. The desktop game still reports once, when it quits, and its length stays the time the program was
open.

**Statistics page.** `/admin/starts` (Basic Auth, linked from the report list as *Starts*) shows, for the range picked
with `?days=7|30|90|all` (default 30): the starts of today, yesterday, the last 7 and the last 30 days, each against the
period before, and the update restarts of the range; the starts per period stacked by platform; the starts and share
per platform; version × platform, newest version first; a line of the share of each day's starts on the newest release
counted up to that day (how fast an update reaches the players); the raw period × platform table; the session lengths;
and the time of the last file upload with the newest version the feed announces. Four switches, plain links that keep
the range and each other: `updates=1` adds the update restarts to the starts (default: hidden); `short=1|2|5|10`
(default `0`, no filter) shows **starts adjusted** — the starts less the sessions shorter than that many minutes (direct
and late, each on the day it is booked, per day × platform, never below zero), which takes screenshot runs and similar
short starts out of the key figures, the platform chart and the platform and per-period tables (the version table and
the newest-version line follow only `updates`); `by=week` (#4467) runs the time axis of the platform chart, the two
session charts and the two per-period tables in Monday-to-Sunday weeks (UTC; the first and the last week are cut to the
range) instead of days — the newest-version line stays per day; `view=share` draws the platform chart as each period's
platform shares (100 % stacked) instead of its starts. The **Session length** section shows the sessions of the range
(direct and late), the total time the game was open, the average, the approximate median (the bucket that holds it);
over time (#4467) the sessions per period stacked in four length bands folded from the ten buckets (`>1 h`,
`10–60 min`, `1–10 min`, `<1 min`, longest at the bottom, one blue ramp) and the play time per period in hours stacked by
platform, with a per-period table of every value (sessions per band, average, play time, play time per platform); the
ten buckets with direct and late apart; and per platform the coverage: the share of the platform's starts (without
update restarts — an update restart continues its session) with a direct length, a late length or none. Coverage is
approximate, because a late length is booked on the day it arrives; for the same reason a late length sits in the
period it arrived in. The browser's coverage is lower than the desktop game's (a closed tab reports late or never), so
its play time is under-counted, and one session left open counts up to 24 h — the page says both under the play-time
chart. The charts are inline SVG drawn on the server (no script, no external files), every column chart through
`StartsCharts.StackedColumns`. `/admin/starts.csv` exports the raw rows of the range, whatever the switches say, as
`kind,day,version,platform,bucket,late,count,seconds`: `start` and `update_restart` rows (bucket, late and seconds
empty) and `playtime` rows. Code: `StartsReport.cs` (+ `.Periods.cs`: the switches and the time axis),
`SessionLengthStats.cs` and `SessionTimeline.cs` (the numbers), `ReportHostStartsPages.cs` (+ `.Sessions.cs`,
`.Timeline.cs`) and `StartsCharts.cs` (+ `.Sessions.cs`) (the page), `ReportHostStartsEndpoints.cs` (the routes).

## Texture submissions (#1966)

The texture editor's **Submit to the developers** button sends an ordinary report whose `reportJson` carries

```json
{ "reportType": "texture-submission",
  "texture": { "key": "campfire", "kind": "tile", "frames": 1, "fps": 0, "nickname": "Screelit",
               "consent": { "self": true, "grant": true, "age": true, "textVersion": 1 } } }
```

and, at the payload root next to `screenshot`, `attachments: [{ fileName, mimeType, base64 }]` — the picture
as a PNG and the texture in the game's raw tile format.

- **Category `texture`** — its own filter in the admin list, so submissions neither drown in the feedback nor
  count as crashes.
- **Attachments are files**, like screenshots: `attachments/<reportId>_<index>.<ext>`, a row each in
  `report_attachment`. Only `image/png`, `application/octet-stream`, `application/json` and `application/gzip` are
  stored; the file name is rebuilt by the server (`<category><index>.<ext>`, e.g. `texture0.png`, `ship0.gz`) and
  never taken from the client. A file over the cap, of another type or with broken base64 is dropped and the report
  kept. Only a submission may carry attachments at all. The base64 never reaches the database.
- **Consent travels with the row.** The three checkboxes of the submit dialog (painted it myself / the developers
  may use, change and distribute it in every version and on every platform / 16 or older, or the parents
  agreed) and the version of the text the player saw stay in `reportJson`. `tools/pull_submissions.py`
  refuses to unpack a submission without all three.
- **Retention.** A submission that was not adopted is deleted after `BBS_REPORTS_SUBMISSION_RETENTION_DAYS`
  (default 365) — row, reply thread and files (`ReportStore.PruneSubmissions`, every submission category). *Adopted* means the operator set **fixed in version** (the
  release that ships the texture); that also tells the player in the game. Deleting a report by hand removes
  its files as well.
- **Adopting one:** `python tools/pull_submissions.py --kind texture --fetch` (or the old
  `tools/pull_texture_submissions.py`, now a wrapper for exactly that) unpacks each submission into the
  bundle layout "Export for the game" writes; `python tools/merge_texture.py <bundle>` copies it into the
  game. Credit the painter in `NOTICES.md` under the **nickname** they gave, never a real name.

## Creation submissions — ships, stations/towns, avatar skins (#3262)

The Ship Designer, the Station/Village editor and the Avatar Designer send the same kind of report (built by the client's
`CreationSubmission`, see [PLAYER_FEEDBACK.md](PLAYER_FEEDBACK.md)):

```json
{ "reportType": "ship-submission",
  "ship": { "key": "star_hopper", "name": "Star Hopper", "nickname": "Layex", "note": "…", "gameVersion": "2026.11.7",
            "blockFingerprint": "…", "formatVersion": 1, "cellCount": 564, "basedOn": "hammerhead",
            "payload": { "fileName": "ship.json.gz", "mimeType": "application/gzip", "bytes": 31000, "rawBytes": 412000 },
            "consent": { "self": true, "grant": true, "age": true, "textVersion": 1 } } }
```

(`structure-submission` / `avatar-submission` alike; a structure adds `structureKind` and `kit`). The one attachment
is the export bundle as a JSON document `{ formatVersion, kind, key, files: { "<name>.json": {…} } }` — compact
`application/json`, gzipped above 300 KB — and the preview PNG rides in `screenshot`.

- **Categories `ship`, `structure`, `avatar`** next to `texture` — each its own filter in the admin list.
- **Caps:** a ship or structure file may be up to `BBS_REPORTS_MAX_CREATION_ATTACHMENT_BYTES` (2 MB; the client stops
  at 1.5 MB), an avatar file `BBS_REPORTS_MAX_ATTACHMENT_BYTES` (400 KB; a skin is ~30 KB); the 4 MB body cap stays.
- **The detail card is a review sheet** (`SubmissionCard`): the preview, name / nickname / note / key / cell count /
  game version / format / `basedOn`, the consent state (an incomplete one is flagged "do not adopt"), the file as a
  download — and **every free text inside the file** (ship name and description, device labels and configs, sign
  texts, …; a "structural" field such as a block id is listed too when its value is not a plain key), deduplicated
  with a count. Players are often children and a name or label becomes visible to everyone once adopted — read the
  list before adopting. A gzip that unpacks past 32 MB is not opened.
- **Block fingerprint warning:** the card compares the submission's `blockFingerprint` with the one of the block set
  this inbox was **built from** (`data/blocks.json` is embedded into the ReportHost assembly,
  `GameContent.FingerprintOfBlockKeys`). A mismatch means blocks may have been renamed or removed since — the pull tool
  then lists the unknown keys. Rebuild/redeploy the reports image with a release so "this inbox's build" stays current.
- **Retention** as for textures (`BBS_REPORTS_SUBMISSION_RETENTION_DAYS`, 365 days unless adopted).
- **Adopting one:** `python tools/pull_submissions.py --kind ship|structure|avatar [--fetch]` — consent check, unpack
  into `analysis/submissions/{ship,station,settlement,avatar}_exports/<key>/` (the editors' own export layout, plus a
  `submission.json` with author, report id, `basedOn` and the **unknown block keys** checked against
  `data/blocks.json`; a ship whose layout is cell for cell a shipped one — or a station / town module that is cell for cell a
  template of `data/station_templates.json` / `settlement_templates.json`, device settings included — is flagged
  `IDENTICAL TO SHIPPED <key>` and gets `identicalTo` there — nothing to adopt, answer the player kindly, #4065, #4067; a finished
  building copied out of a new world is brought back to its plain plan first, #4820,
  [STRUCTURE_PIPELINE.md](STRUCTURE_PIPELINE.md) §7.1), then `tools/merge_ship.py` / `tools/merge_structure.py <dir>` (the latter also folds a
  `kit.json`) or `tools/gen_pioneer_skins.py --from-skin <dir>/skin.json --key … --author <nickname>` (a pioneer's look) — or, for a
  skin that should be a **template every player can pick** (#3770),
  `tools/gen_festive_skins.py --from-skin <dir>/skin.json --key …` (kept 1:1 with its face in `data/skins.json`; add
  `skin.<key>.name`). Names are never
  copied into the locale files automatically; ship stats are re-balanced by hand at merge. Credit the author in
  `NOTICES.md` under the nickname and set *fixed in version*.
- **Deploy order:** the reports image must be deployed **before** a client release that sends these kinds — an older
  inbox files them as plain `feedback` and keeps no attachment.
- **HUD frames (#3319, category `hud`, `hud-submission`):** the character editor's HUD mode sends `hud.json`
  (`formatVersion`, `key`, `name`, `size`, the four 32 × 32 tiles `corner`/`top`/`side`/`bottom`, `twinkle`,
  `twinkleColors`) with a 960 × 540 picture of the frame; capped like an avatar (client 100 KB, inbox
  `BBS_REPORTS_MAX_ATTACHMENT_BYTES`). The tile strings are structural fields, so the card does not list them as free
  text. Adopt with `python tools/pull_submissions.py --kind hud --fetch`, then `tools/gen_hud_frames.py --from-hud
  <dir>/hud.json --key … --author <nickname>` (the generator keeps adopted frames in `data/hud_frames.json`; add the
  `hudframe.<key>.name` texts). The in-game appearance editor has the Submit button too (skins and frames).

## Reply threads — answering players in-game (#1327)

Every report row has a **reply thread** (`report_reply`: `author dev|player`, `text`, `is_question`,
`seen_unix`) and two extra columns: `reply_key` and `fixed_in_version`. The thread is what the game client
pulls and shows (see [PLAYER_FEEDBACK](PLAYER_FEEDBACK.md)).

**Who may read a thread — the reply key.** The client sends `replyKey` with each report: lowercase-hex
`SHA256("bbs-reply:" + <install secret>)` (`Shared/Feedback/FeedbackReplyKey.cs`, shared by client and
inbox). The secret is the install's name-claim token (desktop, play.*) or the Glitch install id (arcade);
the key is one-way, so a leaked key reads replies but can never claim a name. A **client-direct** report
that arrives **without** a well-formed key (pre-#1327 client) gets one derived from its `playerId` at
ingest, and `BackfillReplyKeys()` does the same once at startup for rows stored before the feature — older
reporters become answerable as soon as they update. **Server forwards** (`reportJson.source == "server"`:
`/bump`, paint/shape reports, crashes) are the exception (#1359): their `playerId` is the public player
**name**, and a key derived from that would be guessable by anyone who knows the name — and is never what
the client polls with. Such a row carries only the key the client passed through `/bump`
(`BumpReport.ReplyKey`, #1359 clients) or none at all; `RevokeNameDerivedServerKeys()` blanks the
name-derived keys older stores had already stamped, once at startup. A row without a key → the admin
page says so instead of offering a form. `PUT`-style overwrite/clear: `ReportStore.SetReplyKey` (no HTTP
route on purpose).

**Operator side.** The detail page shows the conversation and a form: a textarea, a *this is a question*
checkbox and a *fixed in version* field. A plain answer leaves the status alone; a **question** flips the
report to `waiting_for_player`. `POST /api/reports/{id}/replies` is the JSON twin for scripts.

**Player side (all gated by the write key + a per-reply-key limiter — `BBS_REPORTS_REPLY_PER_MINUTE`, *not* the
per-IP ingest limiter, see #1352 — CORS-enabled for browser builds):**
`GET /api/replies?key=…&since=…&ids=…` returns
`{ items: [ { reportId, title, status, fixedInVersion, createdUnix, replies: [ { id, author, text, isQuestion, createdUnix, seen } ], unseenIds: [] } ], gone: [] }`
— only threads with an unread developer entry (created after `since`, unix seconds, optional). `ids` (optional,
comma-separated, at most 50) are the report ids the client still remembers in its `sent.json`; `gone` lists the
ones among them this key can no longer read — deleted, pruned by retention, or stored under a different key —
and the client forgets them on the spot (`SentReportsLog.Forget`, #1369), so a deleted report is not polled for
up to 90 days. Only ids the client named are ever reported, so nothing is enumerable.
`POST /api/replies/ack` marks those ids read (scoped to the key — foreign ids are ignored). `POST /api/replies`
appends the player's answer: requires the key to own the report, at least one developer entry to answer
(no unsolicited threads), and at most **3** player answers per report (`409 reply_limit`); it flips the status
to `player_replied` and pings `BBS_REPORTS_NOTIFY_URL` like a new report. Text is capped like a description
and HTML-encoded on render — it is hostile input like everything else a player types.

`GET /api/replies/mine?key=…` (#4470) is the in-game postbox's list ("My reports"): **every** row of the key, newest
first, capped at 50 (`ReportStore.MaxOwnReports`), in the poll's item shape plus `category` — `{ items: [ { reportId,
category, title, status, fixedInVersion, createdUnix, replies, unseenIds } ] }`. It leaves out the server forwards
(`source == "server"` — the `/bump` twin of a client report carries the same key since #1359 and would show it twice) and
`crash` rows (an automatic crash report is no report the player wrote). Description, e-mail, screenshot and player id
are never in it: on a shared school PC the next child must not read the last one's text. Same write key, same
per-reply-key limiter and CORS as the other `/api/replies*` routes; a malformed key is a `400`.

**Read API.** `GET /api/reports/{id}` now includes `fixedInVersion` and `replies` (the key itself is never
exposed). Delete and retention pruning remove threads with their report.

**Arcade reports filed before the reply channel cannot be answered in-game.** The glitch.fun arcade client
hashes its *Glitch install id* into the reply key (the browser-local `PlayerToken` there resets with every
deployment, #1177), but such a report's stored `playerId` IS that browser-local token — so the key the inbox
back-filled from it is one the arcade install never polls with. That is not repairable after the fact (the
inbox never learns the install id). The detail page recognises the case — a `WebGLPlayer` report whose key was
derived from the player id rather than sent by the client (`ReportHostPages.KeyOrigin`) — and says **"No
in-game reply possible"**: answer those reporters through the old channel (the e-mail on the report, the
portal, itch/Discord). Desktop reports from before the channel are fine: there the player id is the same
token the client hashes. A play.* browser report from that era would match too, but the page cannot tell
the two browser origins apart and errs on the side of the warning.

## Admin CSRF guard (#1369)

The admin UI sits behind Basic Auth, and a browser re-sends Basic credentials on **any** request to the
origin — including a form auto-submitted by a page the operator happens to have open elsewhere. Since #1327 a
form POST can put text in front of a player, so every admin form carries a token a foreign page cannot know:

- `AdminCsrf` draws **one random 32-byte token per process** at start-up. `ReportHostPages.Detail` renders it
  as a hidden `csrf` field in every form (reply, each status button, delete).
- `POST /admin/report/{id}/reply`, `/status` and `/delete` compare the submitted field with the token
  (fixed-time, `BasicAuth.TokenEquals`) **after** the Basic-Auth check and answer **403** on a mismatch — the
  token is a second factor, never a substitute for the credentials.
- The scriptable JSON routes (`PATCH /api/reports/{id}`, `POST /api/reports/{id}/replies`) instead require an
  `application/json` content type (**415** otherwise): an HTML form can only send urlencoded, multipart or
  `text/plain` bodies, so a forged form cannot reach them. Scripts already send JSON; nothing changes for them.
- No cookie, no per-session table on purpose: the inbox is one process for one operator. A container restart
  merely makes an already-open detail page's next submit fail with 403 — reload the page and try again. Running
  several replicas behind one hostname would need a shared token (not supported; the inbox is a single container).

## Running it

```bash
# local dev (all surfaces on, loopback only)
BBS_REPORTS_WRITE_KEY=dev BBS_REPORTS_READ_KEY=dev-read \
BBS_REPORTS_ADMIN_USER=dev BBS_REPORTS_ADMIN_PASSWORD=dev \
  dotnet run --project src/BlocksBeyondTheStars.ReportHost

# Docker
BBS_REPORTS_WRITE_KEY=... BBS_REPORTS_ADMIN_USER=me BBS_REPORTS_ADMIN_PASSWORD=... \
  docker compose -f docker-compose.reports.yml up -d
```

The compose file maps the port to `127.0.0.1` only. For a public deployment, terminate TLS in a
reverse proxy and forward to the container (Caddyfile site):

```
reports.example.com {
    reverse_proxy reports:31418
}
```

## Pointing the game at it

- **Server crash reports** — configurable today, no code change:
  `BBS_CRASH_REPORT_ENDPOINT=https://reports.example.com/api/bugreport` and
  `BBS_CRASH_REPORT_KEY=<write key>` (or `CrashReportEndpoint`/`CrashReportApiKey` in `server.json`).
  Self-hosters can run their own inbox this way; the default stays **off** (no phone-home).
- **Hosted-worlds fleet** (#363) — WorldHost forwards its `BBS_WH_CRASH_REPORT_KEY` (and the optional
  `BBS_WH_CRASH_REPORT_ENDPOINT` override) into every world container as the two variables above, so
  fleet crashes land in the inbox too. Worlds pick the key up on their next wake. Empty = off, same
  no-phone-home default as everywhere else.
- **Singleplayer** — `LocalServerLauncher` passes the client's baked-in feedback key to the bundled
  server as `BBS_CRASH_REPORT_KEY` (release builds only; dev builds carry an empty key), so SP server
  crashes upload automatically. No new exposure: it is the same spam-gate key the client already ships.
- **`/bump` snapshots** — any server with a configured sink (SP, fleet, opted-in self-hosts) also
  forwards each `/bump`/F1 snapshot to the inbox, wire-shaped like a crash report but **without**
  `reportJson.kind` so it is filed under category *feedback* with `source: "server"` and
  `reportJson.reportType: "bump"`. When the client sent a screenshot it rides along as a top-level
  `screenshot` node (base64 JPG), so it stores + shows in the admin detail view exactly like an F1
  screenshot — the server forward is the reliable path for it, since the client-direct F1 upload may not
  run on older builds. Oversized shots are dropped upstream (2 MB cap) / by the ReportHost base64 cap,
  keeping the report either way. The reporter's `replyKey` rides along as a top-level node when the client
  sent one with the `/bump` (#1359), so both halves of one report share the thread credential. The local
  `bumps/` file stays authoritative.
- **One F1 report = two rows, one admin row** — an in-game F1 report reaches the inbox twice by design
  (client-direct + server forward; see above). Ingest keeps both (it must never drop a player report) and the
  read API returns both; only the admin list collapses the pair (`ReportHostPages.GroupDuplicates`) into one
  row with a `+1` link to the other half: same category and version, stamped within 8 s, one description
  containing the other, and the **same reporter** — by reply key when both halves carry one, by player
  **name** otherwise. Not by `playerId`: the client row carries the install token, the server row the
  player name, so the two never agree (the original #618 check compared exactly that and never paired a
  single report in production — #1359). **Operator actions cover the pair** (#1380): a status change or
  delete on either half — the detail-page buttons, `PATCH` / `DELETE /api/reports/{id}` — applies to both
  rows (`ReportPairActions`, resolving the pair through `ReportStore.Around` + `ReportHostPages.PairOf`),
  the reply-driven flips (`waiting_for_player` on a question, `player_replied` on an answer) are mirrored
  from the keyed half onto the other, and at startup `ReportStore.SyncPairStatuses` settles pairs that
  were triaged apart before this on their most advanced state. Before, "mark done" on the list's row left
  the other half `new` (a lone row under the status filter) and a delete left it behind under the server's
  `Bump [world]: …` title.
- **`/reportpaint` / `/reportshape` reports** (#938) — any server with a configured sink also forwards
  each in-game paint/shape report to the inbox, shaped like a `/bump` (no `reportJson.kind` → category
  *feedback*, `source: "server"`) with `reportJson.reportType: "paint-report"` / `"shape-report"` and
  the design id, owner, reporter and block position under `reportJson.report`. Before this, those
  reports only existed as a row in the world's own `paint_report` table plus a server log line —
  invisible to the fleet operator. The local row stays authoritative; the wipe commands
  (`/paintwipe #id`, `/shapewipe #id`) work from the forwarded id.
- **Client F1 feedback** — the endpoint is the `FeedbackUploader.DefaultEndpoint` constant (by design
  the client always reports to the *official* inbox, from any server). Since the cutover it points at
  `https://reports.blocksbeyondthestars.de/api/bugreport`; the CI secret `BBS_BUGREPORT_API_KEY`
  (release environment) must hold that deployment's `BBS_REPORTS_WRITE_KEY`. Builds released before
  the cutover keep posting to the legacy Wix endpoint until players update.
- Smoke test: `scripts/test-feedback-endpoint.ps1` can be pointed at
  `http://localhost:31418/api/bugreport` with the write key.

## Operator push notifications (#938)

`BBS_REPORTS_NOTIFY_URL` (empty = off) makes the inbox POST one short plain-text message per stored
report — body + `Title`/`Tags` headers, which is the [ntfy](https://ntfy.sh) publish contract, so an
ntfy topic URL works out of the box (and most generic webhook receivers too). Fire-and-forget: one
attempt, 10 s timeout, failures swallowed — the stored report is the source of truth.
Note: in-game F1 feedback arrives twice by design (client-direct + server `/bump` forward), so those
ping twice. Use a dedicated, unguessably-named topic; the messages contain report titles and player
names.

## Code map

| Concern | File |
|---|---|
| Entry point (env → store → run) | `src/BlocksBeyondTheStars.ReportHost/Program.cs` |
| Wiring | `src/BlocksBeyondTheStars.ReportHost/ReportHostApp.cs` (`Create(config, store, notifier, args)` — limiters, CSRF token, start-up store maintenance, the player-route CORS, `/healthz` and `/`, then the three route groups below; the tests start the same app in-process) |
| Shared per-process state + gates of the routes | `src/BlocksBeyondTheStars.ReportHost/ReportHostRuntime.cs` |
| Player routes (report submission, reply threads) | `src/BlocksBeyondTheStars.ReportHost/ReportHostPlayerEndpoints.cs` |
| Operator API (`/api/reports*`: keyed read API, scriptable admin mutations) | `src/BlocksBeyondTheStars.ReportHost/ReportHostApiEndpoints.cs` (JSON shapes in `ReportApiJson.cs`) |
| Admin UI routes (Basic Auth, CSRF forms, file views) | `src/BlocksBeyondTheStars.ReportHost/ReportHostAdminEndpoints.cs` |
| Config (env) | `src/BlocksBeyondTheStars.ReportHost/ReportHostConfig.cs` |
| Payload parsing/validation | `src/BlocksBeyondTheStars.ReportHost/ReportIngest.cs` |
| SQLite + screenshot store | `src/BlocksBeyondTheStars.ReportHost/ReportStore.cs` |
| Admin pages (server-rendered) | `src/BlocksBeyondTheStars.ReportHost/ReportHostPages.cs` |
| Rate limiter / Basic Auth / admin CSRF token | `IngestRateLimiter.cs` / `src/BlocksBeyondTheStars.Shared/Security/BasicAuth.cs` (one implementation shared with the WorldHost admin UI) / `AdminCsrf.cs` |
| Submissions: pull + adopt | `tools/pull_submissions.py --kind texture\|ship\|structure\|avatar` → `tools/merge_texture.py` / `merge_ship.py` / `merge_structure.py` / `gen_pioneer_skins.py --from-skin` |
| Release notes + game starts (files, counting, update restarts, session lengths, statistics page) | `WhatsNewStore.cs`, `StartCountStore.cs` (+ `.Playtime.cs`), `ReportHostWhatsNewEndpoints.cs`, `ReportHostPlaytimeEndpoints.cs`, `ReportHostStartsEndpoints.cs`, `StartsReport.cs` (+ `.Periods.cs`), `SessionLengthStats.cs`, `SessionTimeline.cs`, `ReportHostStartsPages.cs` (+ `.Sessions.cs`, `.Timeline.cs`), `StartsCharts.cs` (+ `.Sessions.cs`) — tests `StartCountStoreTests.cs`, `StartCountPlaytimeTests.cs`, `StartsTimelineTests.cs`, `ReportHostWhatsNewHttpTests.cs`, `ReportHostPlaytimeHttpTests.cs` |
| Submission review card (free text, fingerprint) | `src/BlocksBeyondTheStars.ReportHost/ReportHostSubmissionCard.cs` (+ `.FreeText.cs`) |
| Tests | `tests/BlocksBeyondTheStars.Tests/ReportHostTests.cs` (store, parsing, pages) · `ReportHostTextureSubmissionTests.cs` (category, attachments, retention, download routes) · `ReportHostCreationSubmissionTests.cs` (ship/structure/avatar categories, caps, gzip, retention, review card, fingerprint) · `ReportHostHttpTests.cs` (the real app over HTTP on a loopback port: reply routes, limiter split) · `ReportHostReplyLifecycleTests.cs` (`gone` marker; admin CSRF + JSON gate on a second host with the admin UI on) · `ReportHostRouteTableTests.cs` (the complete route table, pinned) · `ReportHostReadApiHttpTests.cs` (read API, `/healthz`, `/`, admin list, export, screenshots, operator reply and DELETE over HTTP: status codes, headers and JSON shapes) |
| Image / compose | `Dockerfile.reports` / `docker-compose.reports.yml` |

The admin pages HTML-encode every stored string — report content is hostile input rendered in the
operator's browser.

## Privacy

Reports may include an optional player e-mail plus a screenshot. Use `BBS_REPORTS_RETENTION_DAYS` for
automatic expiry, and the admin UI's delete (or `DELETE /api/reports/{id}`) for individual removal —
deletion always removes the screenshot file too (and the reply thread).

The player-facing wording lives on the portal privacy page (`WorldHostPortalPages.Privacy`, #1329): the
`privacy.summary.reports` paragraph in all 14 portal locales plus the German authoritative sections 2 and 5
describe what an in-game report carries, the one-way reply key, in-game answers, retention ("kept until we
delete them — no automatic expiry at the moment", which matches the official inbox's `RETENTION_DAYS=0`
default) and deletion on request via the legal e-mail address. If you enable retention on the official
inbox, update that paragraph.
