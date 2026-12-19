#!/bin/sh
# In-game countdown before a scheduled host reboot (#4478). Runs ON the VPS as root, once a minute,
# from bbs-reboot-warning.timer — installed by hand, see deploy/README.md § "Host reboots with an
# in-game warning".
#
# It never reboots anything itself. When logind has a reboot scheduled (`shutdown -r <hh:mm>` from
# unattended-upgrades' automatic reboot, or `shutdown -r +5` by hand) and that reboot is WARN_SECONDS away, it sends ONE
# restart countdown (#249) to every active hosted world through the WorldHost admin API. The countdown
# ends SAVE_MARGIN seconds before the reboot, so every world has saved and stopped itself by then.
# A countdown whose reboot was cancelled (`shutdown -c`) or moved out of the window is cancelled in game.
# If anything here fails, the reboot still happens exactly as scheduled — only without the warning.
#
# The admin token is read from the WorldHost .env at run time and handed to curl on stdin, so it never
# shows up on a command line.
set -eu

WARN_SECONDS="${BBS_REBOOT_WARN_SECONDS:-300}"
SAVE_MARGIN="${BBS_REBOOT_SAVE_MARGIN:-10}"
ENV_FILE="${BBS_WORLDHOST_ENV:-/opt/bbs/worldhost/.env}"
WORLDHOST_CONTAINER="${BBS_WORLDHOST_CONTAINER:-bbs-worldhost}"
DOCKER_NETWORK="${BBS_DOCKER_NETWORK:-bbs-hosted}"
WORLDHOST_PORT="${BBS_WORLDHOST_PORT:-31417}"
# Test hooks (deploy/README.md): a hand-written schedule file, a separate state file, one world instead of the fleet.
# Do NOT test with `shutdown -k`: on systemd 257 it writes MODE=poweroff like a real shutdown.
SCHEDULED="${BBS_SHUTDOWN_FILE:-/run/systemd/shutdown/scheduled}"
STATE="${BBS_REBOOT_WARN_STATE:-/run/bbs-reboot-warning.state}" # tmpfs: the reboot itself clears it
WORLD="${BBS_REBOOT_WARN_WORLD:-}"

log() {
    # Under systemd the <5> prefix files the line at notice level, which passes the unit's LogLevelMax=notice.
    if [ -n "${JOURNAL_STREAM:-}" ]; then printf '<5>%s\n' "$*"; else printf '%s\n' "$*"; fi
}

case "$WORLD" in
    *[!0-9a-f]*) log "BBS_REBOOT_WARN_WORLD must be a world id (hex)."; exit 2 ;;
esac

# announce <kind> <seconds> — 1 = restart countdown, 2 = cancel. Logs the result line; succeeds on HTTP 200.
# A failed countdown leaves no state behind, so the next minute's run tries again with the time that is left.
announce() {
    kind="$1"
    seconds="$2"
    token=$(sed -n 's/^BBS_WH_ADMIN_TOKEN=//p' "$ENV_FILE" 2>/dev/null | tail -n 1 | tr -d '\r' | sed 's/^"\(.*\)"$/\1/')
    if [ -z "$token" ]; then
        log "No BBS_WH_ADMIN_TOKEN in $ENV_FILE — cannot announce."
        return 1
    fi

    ip=$(docker inspect -f "{{with index .NetworkSettings.Networks \"$DOCKER_NETWORK\"}}{{.IPAddress}}{{end}}" \
        "$WORLDHOST_CONTAINER" 2>/dev/null || true)
    if [ -z "$ip" ]; then
        log "WorldHost container $WORLDHOST_CONTAINER not reachable on $DOCKER_NETWORK — cannot announce."
        return 1
    fi

    if [ -n "$WORLD" ]; then
        body=$(printf '{"kind":%d,"seconds":%d,"worldId":"%s"}' "$kind" "$seconds" "$WORLD")
    else
        body=$(printf '{"kind":%d,"seconds":%d}' "$kind" "$seconds")
    fi

    result=$(printf 'X-Admin-Token: %s\n' "$token" | curl -sS -m 15 -w ' HTTP %{http_code}' \
        -H @- -H 'Content-Type: application/json' --data "$body" \
        "http://$ip:$WORLDHOST_PORT/api/admin/announce" 2>&1) || true
    log "announce kind=$kind seconds=$seconds target=${WORLD:-fleet}: $result"
    case "$result" in
        *' HTTP 200') return 0 ;;
        *) return 1 ;;
    esac
}

# cancel_announced — called when no announced reboot is pending any more.
cancel_announced() {
    [ -f "$STATE" ] || return 0
    announced=$(cat "$STATE")
    rm -f "$STATE"
    case "$announced" in
        '' | *[!0-9]*) return 0 ;;
    esac
    # Only a countdown that is still running needs a cancel; a finished one has already stopped the worlds.
    if [ "$(date +%s)" -lt $((announced / 1000000 - SAVE_MARGIN)) ]; then
        log "Announced reboot is no longer scheduled — cancelling the countdown."
        announce 2 0 || true
    fi
}

if [ ! -f "$SCHEDULED" ]; then
    cancel_announced
    exit 0
fi

usec=$(sed -n 's/^USEC=//p' "$SCHEDULED")
mode=$(sed -n 's/^MODE=//p' "$SCHEDULED")
case "$mode" in
    reboot | soft-reboot | kexec | poweroff | halt) ;; # the host goes down either way
    *) exit 0 ;;
esac
case "$usec" in
    '' | *[!0-9]*) log "Unreadable USEC in $SCHEDULED."; exit 1 ;;
esac

remaining=$((usec / 1000000 - $(date +%s)))

if [ "$remaining" -le "$SAVE_MARGIN" ]; then
    exit 0 # too late for a useful countdown; the worlds save on SIGTERM anyway
fi

if [ "$remaining" -gt "$WARN_SECONDS" ]; then
    # Not in the window yet. A countdown we sent for a different time (the reboot was moved) must go.
    if [ -f "$STATE" ] && [ "$(cat "$STATE")" != "$usec" ]; then
        cancel_announced
    fi
    exit 0
fi

if [ -f "$STATE" ] && [ "$(cat "$STATE")" = "$usec" ]; then
    exit 0 # this reboot is already announced
fi

if announce 1 $((remaining - SAVE_MARGIN)); then
    printf '%s\n' "$usec" > "$STATE"
fi
