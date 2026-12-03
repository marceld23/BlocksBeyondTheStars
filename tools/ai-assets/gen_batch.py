# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate the full M26 sound-effect set from ElevenLabs in one approved batch.

This is the *batch* counterpart to gen_sound.py (which stays one-file-per-run). It only runs when
invoked explicitly and the user has approved the whole set. Each entry is still a separate API call;
the run is **resumable** (existing non-empty out/<id>.mp3 files are skipped) and tolerant of single
failures (they are retried once, then recorded and skipped so the batch completes).

The catalogue mirrors docs/developer/SOUND_DESIGN.md. Outputs land in out/ (git-ignored); chosen files are
moved into the Unity client and logged in NOTICES.md afterwards.

Usage:
    uv run gen_batch.py            # generate everything missing
    uv run gen_batch.py --dry-run  # just list what would be generated
"""
from __future__ import annotations

import argparse
import os
import sys
import time
from pathlib import Path

from dotenv import load_dotenv

OUT = Path("out")


def build_catalogue() -> list[tuple[str, str, float, bool]]:
    """Returns (id, prompt, duration_seconds, loop) for every sound. Keep prompts ASCII."""
    s: list[tuple[str, str, float, bool]] = []

    # --- Player actions: mining (per material), place, loot, eat, heal ---
    s += [
        ("mine_stone",   "short punchy pickaxe hitting solid stone rock, dry mining impact", 1.0, False),
        ("mine_metal",   "short metallic clang mining a metal ore vein, sci-fi", 1.0, False),
        ("mine_crystal", "short crystalline shatter chime mining a glowing crystal", 1.0, False),
        ("mine_dirt",    "short soft dig scoop into dirt and gravel", 1.0, False),
        ("place_block",  "short solid thunk placing a heavy block, construction", 1.0, False),
        ("loot",         "short sci-fi container unlock and item pickup chime", 1.0, False),
        ("eat",          "short organic chewing and swallow gulp eating", 1.0, False),
        ("heal",         "short warm healing energy restore, soft rising chime", 1.0, False),
    ]

    # --- Tools & weapons ---
    s += [
        ("drill_loop",    "looping handheld mining drill motor whirring", 5.0, True),
        ("drill_impact",  "short drill bit grinding burst into hard rock", 1.0, False),
        ("weapon_scrap",  "short crude makeshift scrap pistol shot, rattly metallic pop with a small mechanical clack, low-tech and weak", 1.0, False),
        ("weapon_gauss",  "short kinetic gauss coilgun shot, sharp metallic snap", 1.0, False),
        ("weapon_laser",  "short sci-fi laser pistol zap shot", 1.0, False),
        ("weapon_plasma", "short heavy plasma blaster discharge, deep energy boom", 1.0, False),
        ("weapon_charge", "short sci-fi energy weapon charging whine before firing", 1.0, False),
        ("melee_swing",   "short fast whoosh of a blade swinging through air", 1.0, False),
        ("melee_hit",     "short blade impact thud hitting a target", 1.0, False),
        ("hurt_player",   "short human pain grunt taking damage, sci-fi suit impact", 0.7, False),
    ]

    # --- Movement: footsteps per surface + jump/land ---
    for sid, surf in [("rock", "hard rock"), ("sand", "soft sand"), ("metal", "metal deck"),
                      ("grass", "grass"), ("snow", "crunchy snow")]:
        s.append((f"step_{sid}", f"single footstep on {surf}, boot, close up", 1.0, False))
    s += [
        ("jump", "short suit servo jump effort with a light whoosh", 1.0, False),
        ("land", "short boots landing thud on the ground", 1.0, False),
    ]

    # --- Ship as a place: doors ---
    s += [
        ("door_open",  "sci-fi sliding airlock door opening with a pneumatic hiss", 1.5, False),
        ("door_close", "sci-fi sliding airlock door closing with a pneumatic clunk", 1.5, False),
    ]

    # --- Ship systems & space ---
    s += [
        ("engine_idle",       "looping low spaceship engine idle hum in space", 5.0, True),
        ("engine_thrust",     "looping spaceship engine thrust accelerating jet roar", 5.0, True),
        ("ship_launch",       "powerful spaceship liftoff launch roar rising", 2.5, False),
        ("ship_landing",      "spaceship descending and settling with landing thrusters", 2.5, False),
        ("hyperspace_charge", "sci-fi hyperdrive charging up rising energy whine", 2.5, False),
        ("hyperspace_jump",   "sci-fi hyperspace jump warp whoosh fast departure", 1.5, False),
        ("ship_weapon",       "spaceship cannon firing an energy bolt in space", 1.0, False),
        ("ship_hull_hit",     "heavy impact on a spaceship hull, metallic boom", 1.0, False),
        ("ship_shield_hit",   "energy shield absorbing a hit, shimmering buzz", 1.0, False),
        ("ship_destroyed",    "large spaceship exploding with debris, space boom", 2.0, False),
        ("asteroid_break",    "asteroid cracking and shattering into rubble", 1.5, False),
    ]

    # --- Flight target lock (#2283): short, soft, kid-friendly — never an alarm. 0.5 s is the API minimum;
    # generated one by one with gen_sound.py --influence 0.5 on 2026-10-04 (the files came back 0.48 s). ---
    s += [
        ("target_lock",         "short friendly two-tone sci-fi target lock beep, soft rising chime, clean and gentle, kid-friendly game interface sound, no alarm", 0.5, False),
        ("target_cycle",        "very short soft sci-fi interface click, gentle single tick, clean, quiet, kid-friendly game menu sound", 0.5, False),
        ("target_lost",         "short soft falling electronic blip, gentle descending tone, sci-fi game interface, calm, no alarm", 0.5, False),
        ("target_lock_hostile", "short slightly sharper sci-fi target lock beep, two quick bright tones, attentive but friendly, kid-friendly game sound, no siren, no alarm", 0.5, False),
    ]

    # --- Glove weapons (#2278): air, crackle and a cartoon boing — never a blow that sounds like it hurts. Generated one
    # by one with gen_sound.py --influence 0.5 on 2026-10-04 (glove_whoosh came back at the 0.5 s API minimum). ---
    s += [
        ("glove_whoosh",      "short fast whoosh of a padded sci-fi glove punching through air, light and snappy, no impact", 0.5, False),
        ("glove_shock_blast", "short soft sci-fi shockwave push, a deep airy whump with a crackle of static electricity, like a burst of compressed air, not an explosion, friendly", 1.0, False),
        ("glove_energy_hit",  "short bright electric zap impact of an energy-charged glove punch hitting a target, crackling sparks, punchy but not violent", 0.7, False),
        ("glove_charge",      "very short rising electric hum of sci-fi gloves charging up, static crackle building, ends abruptly", 0.6, False),
        ("glove_stagger",     "short cartoonish dizzy wobble sound, a soft springy boing with little twinkling chimes, playful", 0.8, False),
    ]

    # --- Energy rope gun (#2317): the shot, the hook biting, the winch loop, the rope fizzling free. Generated one by
    # one with gen_sound.py --influence 0.5 on 2026-10-05; friendly and springy, never a weapon. ---
    s += [
        ("rope_fire",    "short sci-fi energy launcher shot, a quick bright zip-whoosh of a glowing rope shooting out, light and springy, no explosion", 0.6, False),
        ("rope_anchor",  "short sci-fi energy hook latching onto rock, a soft thunk with a crisp electric click and a tiny shimmering chime, friendly", 0.5, False),
        ("rope_reel",    "seamless loop of a soft sci-fi winch reeling in a humming energy rope, gentle whirring motor with a light electric hum, steady, not harsh", 3.0, True),
        ("rope_release", "very short sci-fi energy rope snapping free and fizzling out, a soft twang and a quick fading electric sparkle", 0.5, False),
    ]

    # --- Debris fields + raiders (#2358): the rubble tapping the shield, a salvage capsule pulled aboard, the raider's
    # warp-in. Generated one by one with gen_sound.py --influence 0.5 on 2026-10-06. ---
    s += [
        ("debris_bump",     "short dull metallic clank of a small piece of space debris bumping a ship's energy shield, a soft thud with a brief electric fizz, no explosion, muted", 0.8, False),
        ("salvage_capsule", "short sci-fi salvage capsule being pulled into a cargo hold, a soft mechanical latch click followed by a small warm two-note chime, friendly", 1.2, False),
        ("raider_warp_in",  "short ominous sci-fi warp arrival of a raider ship, a deep reverse whoosh ending in a low heavy thump with a brief metallic rattle, menacing but not frightening", 1.6, False),
    ]

    # --- Held-item flourishes (#3095): a drill's test spin, a gun's cosmetic reload, a blade's twirl — played quietly once
    # an item is drawn. Generated one by one with gen_sound.py --influence 0.5 on 2026-11-01. ---
    s += [
        ("drill_spinup", "short handheld sci-fi power drill test spin, a quick rising electric whirr that spins up and winds back down, light and clean, no impact, toy-like game sound", 0.8, False),
        ("gun_reload",   "short sci-fi energy pistol cosmetic reload, a crisp mechanical click-clack of a power cell snapping in, then a tiny soft rising charge chirp, friendly game sound, no shot", 0.8, False),
        ("blade_twirl",  "very short light airy swish of a small glowing energy blade twirled in the hand, a quick whirling whoosh with a faint shimmering hum, no impact", 0.6, False),
    ]

    # --- The hunter shuttle (#3097): its warp in and out of a flight. Generated with gen_sound.py --influence 0.5 on
    # 2026-11-01. ---
    s += [
        ("hunter_shuttle_warp", "short sci-fi warp of a small robotic shuttle, a quick electronic whoosh with two rising robotic scanner chirps and a light hover hum, alert but friendly, not scary, game sound", 1.4, False),
    ]

    # --- The Advent calendar (#3316) and Rudolpho (#3322): a calendar door opening (raised +15 dB with ffmpeg to sit with
    # the other UI cues) and the sleigh-bell jingle Rudolpho arrives with. Generated with gen_sound.py --influence 0.5 on
    # 2026-11-07. ---
    s += [
        ("calendar_door_open", "short cosy sound of a small paper advent calendar door being opened, a soft cardboard creak and a gentle pop, followed by a tiny bright magical sparkle chime, gentle and friendly game sound, no music, no voice", 1.0, False),
        ("reindeer_bells", "short soft cheerful sleigh bell jingle, a small cluster of bright little jingle bells shaken gently twice, warm and cosy, festive and friendly, no music, no voice, clean game sound", 1.5, False),
    ]

    # --- The energy bow (#4185): the string of energy being drawn (a hum that rises over the 0.9 s of a full draw and
    # then holds quietly — the game stops it when the draw ends), the soft tone of a full draw, and the arrow leaving.
    # Generated one by one with gen_sound.py --influence 0.5 on 2026-12-03 (the draw with --influence 0.6: its first two
    # rolls were a 40 Hz drone no small speaker plays and a whine up to 9 kHz; this one glides from about 150 to 300 Hz). ---
    s += [
        ("energy_bow_draw",  "soft warm mellow electric hum of a glowing sci-fi energy string being pulled taut, a smooth mid-pitched tone gliding steadily upward in pitch for one second like a singing wine glass, then holding as a gentle steady warm shimmer, round and pleasant, not shrill, not piercing, no deep bass, no rumble, no impact, no shot, no voice, game sound", 2.0, False),
        ("energy_bow_ready", "very short soft bright crystalline ping, one clean gentle sci-fi tone that says fully charged, quick decay, quiet and friendly, no alarm, no voice, game interface sound", 0.5, False),
        ("energy_bow_shot",  "short sci-fi energy bow shot, a crisp electric string twang immediately followed by a quick airy whoosh of an arrow of light flying away, clean and punchy, light, no explosion, no voice, game sound", 0.9, False),
    ]

    # --- Creatures: 6 voice banks (size x disposition) x 5 states; pitch-shifted per creature in game ---
    sizes = [("small", "small"), ("medium", "medium-sized"), ("large", "huge hulking")]
    disps = [("calm", "docile gentle"), ("hostile", "vicious aggressive")]
    states = [
        ("idle",   "idle murmur chirp"),
        ("alert",  "startled alert call"),
        ("attack", "aggressive attack lunge snarl"),
        ("hurt",   "pained yelp when struck"),
        ("die",    "dying death groan"),
    ]
    for size_id, size_tx in sizes:
        for disp_id, disp_tx in disps:
            for st_id, st_tx in states:
                sid = f"creature_{size_id}_{disp_id}_{st_id}"
                prompt = f"{size_tx} {disp_tx} alien creature, {st_tx}, organic monster sound, no music"
                s.append((sid, prompt, 1.0, False))

    # --- NPCs: human + alien, NON-VERBAL only (no speech) ---
    npc_states = [
        ("idle",  "quiet idle murmur"),
        ("greet", "friendly greeting acknowledgement"),
        ("ack",   "short affirmative grunt"),
        ("trade", "pleased trade-confirm hum"),
        ("alert", "alarmed startled call"),
    ]
    for kind, ktx in [("human", "human"), ("alien", "alien")]:
        for st_id, st_tx in npc_states:
            sid = f"npc_{kind}_{st_id}"
            prompt = f"{ktx} {st_tx}, non-verbal vocalization only, grunt or chirp, absolutely no words or speech"
            s.append((sid, prompt, 1.0, False))

    # --- NPC speech voices (#2592): wordless, language-neutral babble chained while a speech bubble shows (like VEGA's
    # chatter). Human female/male/neutral and robot bright/deep/neutral, three intonations each; the client picks the
    # voice from the NPC's look (a bearded NPC never gets a female voice) — see docs/developer/SOUND_DESIGN.md §9.
    # Generated with --influence 0.6.
    babble_human = ("speaking cheerful gibberish made of nonsense syllables, like Simlish, natural warm voice, no real words, "
                    "no recognizable language, close dry recording, single speaker")
    babble_robot = ("speaking garbled synthetic gibberish syllables through a vocoder, robotic electronic voice, no real words, "
                    "no recognizable language, single speaker")
    voices = [
        ("human_f", "a friendly woman", babble_human),
        ("human_m", "a friendly man", babble_human),
        ("human_n", "a friendly young person with a soft androgynous mid-pitched voice", babble_human),
        ("robot_f", "a friendly little robot with a bright high-pitched voice", babble_robot),
        ("robot_m", "a friendly robot with a deep low-pitched voice", babble_robot),
        ("robot_n", "a friendly robot with a neutral mid-pitched voice", babble_robot),
    ]
    tones = ["asking a curious question", "happily exclaiming", "calmly explaining"]
    for vid, who, how in voices:
        for i, tone in enumerate(tones, start=1):
            s.append((f"npc_voice_{vid}_{i}", f"{who} {how}, {tone}", 1.6, False))

    # --- Weather & environment ambience (loops + thunder one-shots) ---
    s += [
        ("wind_light",  "gentle wind breeze ambience", 5.0, True),
        ("wind_strong", "strong howling wind ambience", 5.0, True),
        ("rain_loop",   "steady rain falling ambience", 5.0, True),
        ("storm_loop",  "heavy thunderstorm rain and wind ambience", 5.0, True),
        ("thunder_1",   "distant thunder rumble", 2.0, False),
        ("thunder_2",   "close thunder crack and boom", 2.0, False),
        ("thunder_3",   "long rolling thunder", 2.5, False),
        ("amb_forest",  "alien forest ambience with birds and insects", 6.0, True),
        ("amb_desert",  "barren desert wind ambience", 6.0, True),
        ("amb_ice",     "cold icy tundra wind ambience", 6.0, True),
        ("amb_lava",    "bubbling lava volcanic ambience", 6.0, True),
        ("amb_swamp",   "swamp bog ambience with frogs and bubbles", 6.0, True),
        ("amb_cave",    "dark cave dripping water echo ambience", 6.0, True),
        ("lava_bubble", "lava bubbling and hissing loop", 5.0, True),
        ("water_shore", "water lapping against a shore loop", 5.0, True),
        ("night_amb",   "alien night ambience with crickets and distant calls", 6.0, True),
    ]

    return s


def main() -> None:
    ap = argparse.ArgumentParser(description="Generate the full M26 SFX set (approved batch).")
    ap.add_argument("--dry-run", action="store_true", help="list the catalogue without calling the API")
    args = ap.parse_args()

    catalogue = build_catalogue()
    print(f"[batch] catalogue: {len(catalogue)} sounds")

    if args.dry_run:
        for i, (sid, prompt, dur, loop) in enumerate(catalogue, 1):
            print(f"  {i:3d}. {sid:28s} {'loop ' if loop else '     '}{dur:>4}s  {prompt}")
        return

    load_dotenv()
    key = os.environ.get("ELEVENLABS_API_KEY")
    if not key:
        sys.exit("ELEVENLABS_API_KEY is not set (put it in .env or the environment).")

    from elevenlabs.client import ElevenLabs

    client = ElevenLabs(api_key=key)
    OUT.mkdir(parents=True, exist_ok=True)

    done = skipped = failed = 0
    failures: list[str] = []
    total = len(catalogue)

    for i, (sid, prompt, dur, loop) in enumerate(catalogue, 1):
        out = OUT / f"{sid}.mp3"
        if out.exists() and out.stat().st_size > 0:
            skipped += 1
            print(f"[{i}/{total}] {sid}: skip (exists)")
            continue

        kwargs = dict(text=prompt, prompt_influence=0.3,
                      model_id="eleven_text_to_sound_v2", output_format="mp3_44100_128")
        if dur > 0:
            kwargs["duration_seconds"] = dur
        if loop:
            kwargs["loop"] = True

        ok = False
        for attempt in (1, 2):
            try:
                audio = client.text_to_sound_effects.convert(**kwargs)
                data = audio if isinstance(audio, (bytes, bytearray)) else b"".join(audio)
                out.write_bytes(data)
                done += 1
                ok = True
                print(f"[{i}/{total}] {sid}: ok ({len(data)} bytes)")
                break
            except Exception as exc:  # noqa: BLE001 - keep the batch going
                print(f"[{i}/{total}] {sid}: attempt {attempt} failed: {exc}")
                time.sleep(2)

        if not ok:
            failed += 1
            failures.append(sid)

    print(f"\n[batch] done. generated={done} skipped={skipped} failed={failed} of {total}")
    if failures:
        print("[batch] failed ids: " + ", ".join(failures))
        print("[batch] re-run to retry just the failures (existing files are skipped).")


if __name__ == "__main__":
    main()
