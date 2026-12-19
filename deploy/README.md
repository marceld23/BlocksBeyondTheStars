# Fleet deployment (`deploy/`) — VPS `bbs-host-1`

This folder is the source of truth for what runs on the hosted-worlds VPS
(31.70.113.90, Debian 13). `deploy.yml` (GitHub Actions, manual dispatch, `production`
environment with an approval gate) rsyncs these folders to `/opt/bbs/` and runs
`remote-deploy.sh` over SSH. Architecture: `docs/developer/HOSTED_WORLDS.md`; the
bug-report inbox: `docs/developer/REPORT_HOST.md`.

| Folder | Service | Image | Cadence |
|---|---|---|---|
| `caddy/` | caddy-docker-proxy (TLS + routing) | `lucaslorentz/caddy-docker-proxy` | rarely (config change) |
| `worldhost/` | hosted-worlds control plane | `ghcr.io/marceld23/blocks-beyond-the-stars-worldhost` (`worldhost-image.yml`) | on service change |
| `reports/` | bug-report inbox | `ghcr.io/marceld23/blocks-beyond-the-stars-reports` (`reports-image.yml`) | on service change |
| `ai/` | LLM texts (NPC lines/missions) | `ghcr.io/marceld23/blocks-beyond-the-stars-ai` (`ai-image.yml`) | on service change |

Per-world game containers are NOT deployed from here — WorldHost starts them on demand from the
dedicated-server image pinned in `/opt/bbs/worldhost/.env` (`BBS_WH_SERVER_IMAGE`; that image is
built by `docker.yml` on release tags). Each world container runs with hard resource fences
(`BBS_WH_INSTANCE_MEMORY`/`_CPUS`, pids cap) and the fleet keeps at most `BBS_WH_MAX_ACTIVE`
instances awake — overload degrades to a friendly "no capacity" error, never an OOM'd host.

The `ai/` service is **internal-only**: no published port, no Caddy labels — world containers reach
it as `http://ai:8077` on the shared network, and the LLM provider's API key never leaves
`/opt/bbs/ai/.env`. The operator admin UI lives at `https://<portal>/admin`
(`BBS_WH_ADMIN_USER`/`_PASSWORD`) and at `https://<reports>/admin` for the bug-report inbox.

In the instance table, **stop** is the normal lever: it saves the world and shuts the container down
cleanly. The row flips to `stopped` immediately while the container drains behind it (up to the ~180 s
stop-timeout), so a world can still show up in `docker ps` for a moment after the page says stopped.
**kill** next to it is the emergency lever for an instance that will not go down — `docker kill`, no
drain, no save, everything since the world's last autosave is lost.

## Secrets model

- GitHub holds exactly **one** deploy secret: `DEPLOY_SSH_KEY` (environment `production`), a
  dedicated ed25519 key for the `bbs` user. The VPS host key is pinned in `deploy.yml`.
- **All service secrets live only on the host** in `/opt/bbs/<service>/.env` (mode 600, owner
  `bbs`) — created once from the `.env.example` files here. CI never reads or writes them;
  `remote-deploy.sh` rewrites only the `*_TAG` line when a deploy pins a new image version.

## Version pinning & rollback

The image workflows publish `:latest` plus an immutable `:sha-<short>` on every main push that
touches the service. Deploys should pin `sha-<short>` (dispatch input); rollback = rerun the deploy
with the previous sha. Rolling the game-server fleet = edit `BBS_WH_SERVER_IMAGE` in
`/opt/bbs/worldhost/.env` and redeploy `worldhost` — running worlds keep their image until their
idle shutdown, new wakes use the new pin.

## Browser client at /play (WebGL build)

The portal serves the Unity WebGL browser client at `https://<portal>/play` — the My-Worlds Play
button deep-links into it with the world's wss URL + join token, so browser players land in their
world with one click. The build is injected out-of-band (the worldhost image cannot build Unity):

```sh
# on the VPS, once per client release that ships a webgl*.zip asset (run as root — the
# extracted files are root-owned). Clear the folder IN PLACE: it is bind-mounted read-only
# into the running container, so `rm -rf webgl && mkdir webgl` would replace the directory
# inode and silently break the mount until the next container recreate.
cd /opt/bbs/worldhost
find webgl -mindepth 1 -delete
curl -fL -o /tmp/webgl.zip "https://github.com/marceld23/BlocksBeyondTheStars/releases/download/v<version>/BlocksBeyondTheStars-webgl-<version>.zip"
unzip -q /tmp/webgl.zip -d webgl && rm /tmp/webgl.zip
cat webgl/version.txt   # must print <version>
```

The folder is bind-mounted read-only at `/app/webgl` (`BBS_WH_WEBGL_DIR`). Empty folder = a friendly
"not installed" page. The deep-link needs a build that understands the `hosted_token`/`world_id`
query parameters (v0.8.0+).

## Per-release runbook — rolling the fleet to a new game version

Proven on v0.8.4/v0.8.5. Precondition: `release.yml` is green for tag `vX.Y.Z` (it publishes the
dedicated-server image `ghcr.io/marceld23/blocks-beyond-the-stars-server:X.Y.Z` and the
`BlocksBeyondTheStars-webgl-X.Y.Z.zip` release asset).

1. **Pre-pull the game-server image** on the host, so the first world wake doesn't pay the pull:
   `docker pull ghcr.io/marceld23/blocks-beyond-the-stars-server:X.Y.Z`
2. **Update the fleet pin** (this is *not* covered by `deploy.yml`, which only rewrites the
   control-plane `*_TAG` lines): back up and edit `/opt/bbs/worldhost/.env` →
   `BBS_WH_SERVER_IMAGE=ghcr.io/marceld23/blocks-beyond-the-stars-server:X.Y.Z`
   (`cp .env .env.bak.pre-XYZ` first — that backup is also the rollback path).
3. **Redeploy `worldhost`** via the Deploy (VPS) workflow (service=`worldhost`; set
   `worldhost_tag=sha-<short>` when the control plane itself changed since the last deploy —
   check `worldhost-image.yml` runs). The `production` environment gate must be approved.
4. **Recycle the keep-awake arcade pool worlds.** They never idle-exit
   (`BBS_WH_GLITCH_KEEP_AWAKE`), so unlike normal worlds they would keep the old image forever:
   `docker rm -f -v bbs-world-<id>` per pool world — WorldHost re-wakes each on the new pin within
   ~20 s via the crash→re-wake path. Verify the image with `docker ps`.
   Normal hosted worlds need nothing: they pick up the new pin on their next wake.
5. **Refresh `/play`** with the release's `webgl` zip — see the in-place snippet above.
   Verify: portal `/play` answers 200 and `webgl/version.txt` prints `X.Y.Z`.
6. **Config check:** scan the release notes for new env knobs. Defaults are chosen to work for
   this fleet unless the notes say otherwise — only edit `/opt/bbs/*/.env` when a knob's default
   does not fit.

Rollback = restore the `.env` backup, redeploy `worldhost`, recycle the pool worlds again. If the newer
release raised the save version, every world that already woke on it (pool worlds included) now carries
that version: the older image refuses it with exit code 3, and WorldHost shows it as "needs a server
update" on the portal and "needs newer server" on `/admin` instead of restarting it (#2464; the reaper logs
one error per world). To keep such a world on the older image, restore its
`worlds/<id>/saves/<id>/backups/pre-upgrade_<UTC time>.db` (or `pre-remap_…`) copy over `world.db` while it
is stopped (remove a leftover `world.db-wal`/`world.db-shm` beside it), then press **wake** on `/admin`.

## Disk hygiene (#1414)

On 2026-08-30 the host sat at 121 GB / 237 GB: **92 GB of orphaned anonymous Docker volumes** plus
17 GB of unused images. Every world wake had created three anonymous volumes (the image's
`/app/config`, `/app/clients`, `/app/webgl` VOLUMEs — only `/app/saves` is bind-mounted) and the
entrypoint filled `/app/clients` with the ~1 GB client installers; `docker rm -f` without `-v` then
left them behind. Fixed in the launcher (`rm -v`, `BBS_FETCH_CLIENT=0`) and the Dockerfile (only
saves + config are VOLUMEs).

Belt-and-braces on the host: `/etc/cron.weekly/bbs-docker-prune` (hand-installed, not in the repo)

```sh
docker volume prune -f                          # dangling anonymous volumes only (named netdata/caddy stay)
docker image prune -af --filter "until=720h"    # images unused for 30+ days
logger -t bbs-docker-prune "weekly prune done: $(df -h / | awk 'NR==2{print $3" used, "$4" free"}')"
```

It never touches containers, so sleeping `bbs-world-*` objects keep their logs. Check it ran with
`journalctl -t bbs-docker-prune`; the quick health check is `docker system df` (RECLAIMABLE should be ≈ 0).

## Host reboots with an in-game warning (#4478)

The host installs Debian's security updates by itself (unattended-upgrades) and, since 2026-12-19, also
reboots by itself at a quiet night-time hour when an installed update needs it (kernel, libc, dbus …):
`Unattended-Upgrade::Automatic-Reboot "true"` plus an `Automatic-Reboot-Time` in
`/etc/apt/apt.conf.d/52unattended-upgrades-local` (hand-installed; Debian's own `50unattended-upgrades`
stays untouched). unattended-upgrades runs in the morning, so the reboot lands in the following night.
The Docker packages come from Docker's own apt repository, which unattended-upgrades deliberately does not
cover: updating them restarts the daemon and with it every container, so that stays a manual step.

Before such a reboot every hosted world shows its players the restart countdown of #249 — the localized
"Server restart in 4:59" banner that cannot be dismissed and turns red in the last minute. At zero each
world saves and stops itself; the host goes down ten seconds later. The pieces are in `deploy/host/`:

- `bbs-reboot-warning.timer` starts the service on every full minute (to the second).
- `bbs-reboot-warning.sh` reads the shutdown logind has scheduled (`/run/systemd/shutdown/scheduled`,
  `USEC=` + `MODE=`). Once a reboot or power-off is five minutes away it sends ONE countdown to
  `POST /api/admin/announce` for the whole fleet, ending ten seconds before the shutdown. A countdown whose
  shutdown was cancelled or moved out of the window is cancelled in game. It reaches WorldHost through the
  container's address on the `bbs-hosted` network and reads `BBS_WH_ADMIN_TOKEN` from
  `/opt/bbs/worldhost/.env` at run time, handing it to curl on stdin — the token is never on a command line.
- It **never reboots anything itself**. If it fails, the reboot still happens as scheduled, only without the
  warning — and the SIGTERM path still saves every world.

Logs: `journalctl -u bbs-reboot-warning` shows only real announcements and cancels; the routine minute runs
are kept out by `LogLevelMax=notice`.

**Install** (as root, once — `deploy.yml` does not sync `deploy/host/`; needs curl and Docker):

```sh
install -m 0755 deploy/host/bbs-reboot-warning.sh /usr/local/sbin/
install -m 0644 deploy/host/bbs-reboot-warning.service deploy/host/bbs-reboot-warning.timer /etc/systemd/system/
systemctl daemon-reload && systemctl enable --now bbs-reboot-warning.timer
```

**Maintenance by hand:** reboot with `shutdown -r +5`, not `systemctl reboot` (which gives nobody a
warning). `shutdown -c` calls it off, and the banner is cancelled within a minute. A shutdown scheduled
with less than five minutes to go is announced at the next full minute with the time that is left.

**Testing without a reboot** — a hand-written schedule file, a separate state file and one world:

```sh
W=<id of one running world>
export BBS_SHUTDOWN_FILE=/run/bbs-rw.fake BBS_REBOOT_WARN_STATE=/run/bbs-rw.state BBS_REBOOT_WARN_WORLD=$W
printf 'USEC=%s000000\nMODE=reboot\n' "$(( $(date +%s) + 300 ))" > "$BBS_SHUTDOWN_FILE"
/usr/local/sbin/bbs-reboot-warning.sh      # announce kind=1 seconds=290 … {"reached":1,"targets":1} HTTP 200
docker logs --since 1m "bbs-world-$W" | grep -i maintenance   # Maintenance restart scheduled in 290 s.
sleep 3; rm "$BBS_SHUTDOWN_FILE"
/usr/local/sbin/bbs-reboot-warning.sh      # announce kind=2 … HTTP 200 → "Maintenance restart cancelled."
```

Leave a few seconds between the countdown and the cancel: an instance applies only the newest notice that
arrived within one tick, so a cancel right behind the countdown swallows it silently. Do **not** test with
`shutdown -k`: on systemd 257 it schedules the shutdown as `MODE=poweroff`, exactly like a real one.

## One-time host prerequisites (already done on bbs-host-1, 2026-07-04)

Deploy user `bbs` (docker group), ufw (22, 80, 443/tcp+udp, 32000-32999/udp), Docker Engine +
compose plugin, shared network `docker network create bbs-hosted`, `/opt/bbs/{caddy,worldhost,reports}`
with the real `.env` files, and the deploy public key in `~bbs/.ssh/authorized_keys`
(`no-agent-forwarding,no-port-forwarding,no-X11-forwarding`). DNS (Strato, manual): A `play`,
wildcard A `*.play` and A `reports` → the VPS.
