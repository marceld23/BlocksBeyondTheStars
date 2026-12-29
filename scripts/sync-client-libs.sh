#!/usr/bin/env bash
# Builds the shared netstandard2.1 libraries and copies them (plus their dependencies and
# the data/ content) into the Unity client so it can reference the exact same game code as
# the server.
#
# Run this after changing BlocksBeyondTheStars.Shared / WorldGeneration / Networking / Client.Core,
# then refresh the Unity Editor. DLLs land in client/Assets/Plugins; content lands in
# client/Assets/StreamingAssets/data; the music library (client/Music) lands in
# client/Assets/StreamingAssets/music, the surface forms (client/SurfaceForms) in .../surface_forms,
# the landscape of the first-start film (client/FilmSet) in .../film_set.
set -euo pipefail

REPO="$(cd "$(dirname "$0")/.." && pwd)"
PLUGINS="$REPO/client/Assets/Plugins"
STREAMING="$REPO/client/Assets/StreamingAssets/data"
MUSIC="$REPO/client/Assets/StreamingAssets/music"
FORMS="$REPO/client/Assets/StreamingAssets/surface_forms"
FILM="$REPO/client/Assets/StreamingAssets/film_set"

mkdir -p "$PLUGINS"
mkdir -p "$STREAMING"
mkdir -p "$MUSIC"
mkdir -p "$FORMS"
mkdir -p "$FILM"

# "project[:framework]" — the last two are multi-target; Unity consumes their netstandard2.1
# library flavor (the in-browser singleplayer server + managed persistence). Keep in sync with
# scripts/sync-client-libs.ps1.
PROJECTS=(
    "src/BlocksBeyondTheStars.Shared"
    "src/BlocksBeyondTheStars.WorldGeneration"
    "src/BlocksBeyondTheStars.Networking"
    "src/BlocksBeyondTheStars.Client.Core"
    "src/BlocksBeyondTheStars.Persistence:netstandard2.1"
    "src/BlocksBeyondTheStars.GameServer:netstandard2.1"
)

TEMP="$(mktemp -d)"
trap 'rm -rf "$TEMP"' EXIT

for entry in "${PROJECTS[@]}"; do
    p="${entry%%:*}"
    fw="${entry#*:}"
    fwargs=()
    if [ "$fw" != "$entry" ]; then
        fwargs=(-f "$fw")
    fi
    echo "==> Publishing $p ${fwargs[*]:-} ..."
    name="$(basename "$p")"
    out="$TEMP/$name"
    # ${arr[@]+"${arr[@]}"} — expand to nothing when the array is empty; plain "${fwargs[@]}" aborts
    # on bash < 4.4 under set -u (macOS ships bash 3.2), which killed the first single-target project (#4457).
    dotnet publish "$REPO/$p" -c Release ${fwargs[@]+"${fwargs[@]}"} -o "$out" >/dev/null
    find "$out" -name '*.dll' -exec cp -f {} "$PLUGINS/" \;
done

# Copy data-driven content into StreamingAssets. This also carries the in-game wiki
# (data/wiki/: article list + per-language texts) and arcade catalogue (data/minigames/catalog.json), both read by the native UI.
cp -r "$REPO/data/"* "$STREAMING/"

# Copy the background-music library (client/Music/*.mp3, tracked) into StreamingAssets/music. It lives
# OUTSIDE Assets/ on purpose: as a Resources asset Unity baked all 40 tracks (164 MB) into the WebGL
# player data file that every browser visitor downloads before the first frame (#1167). As raw
# StreamingAssets files ClientMusic streams each track on demand instead. Keep it out of
# StreamingAssets/data — that folder's manifest is prefetched eagerly by the browser client.
cp -f "$REPO/client/Music/"*.mp3 "$MUSIC/"

# Copy the surface forms (client/SurfaceForms/*.bytes, tracked): raw height the desktop client reads on Medium and High.
# Outside Assets/ for the same reason as the music; BuildScript takes the folder out of a WebGL build again.
cp -f "$REPO/client/SurfaceForms/"*.bytes "$FORMS/"

# Copy the landscape of the first-start film (client/FilmSet/shore.bytes, tracked, made by `Tools filmset bake`): desktop only, like
# the forms above.
cp -f "$REPO/client/FilmSet/"*.bytes "$FILM/"

echo "Synced libraries to $PLUGINS"
echo "Synced content to $STREAMING"
echo "Synced music to $MUSIC"
echo "Synced surface forms to $FORMS"
echo "Synced film set to $FILM"
echo "Note: if Unity reports a duplicate of a System.* assembly it already ships, delete that DLL from Plugins."
