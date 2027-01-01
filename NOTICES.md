# NOTICES

Blocks Beyond the Stars is licensed under the GNU Affero General Public License v3.0 or later
(AGPL-3.0-or-later — see `LICENSE`). This file records attribution
for third-party software and assets bundled with the project. Add every new dependency or
asset here **with its licence** before bundling it.

## Bundled assets (textures, models, audio, fonts)

**Textures painted by players.** A texture that reaches the game through the in-game *Submit to the
developers* button (or as an export bundle in a pull request) is credited here under the **nickname** its
painter gave — never a real name, and "anonymous" when they chose *No name*. The submitter confirmed that
they painted it themselves and that it may be used, changed and distributed with the game in all versions and
on all platforms; `tools/ai-assets/texture_provenance.json` records the same nickname per texture key, which
also keeps the generator scripts from painting over it.

- `rune_stone` — **Screelit** (submission 2026-10-15, #2631): the music notes in a blue-to-green gradient over the
  stone frame. At the painter's request the tile was refined rather than taken 1:1 — rounder note heads, even strokes,
  a smoother gradient and one added gold note — by the deterministic script `tools/ai-assets/refine_rune_stone.py`
  (no model), which keeps every note where he painted it.
- `rune_stone_verdant`, `_desert`, `_frost`, `_volcanic`, `_marsh`, `_rock`, `_crystal`, `_toxic` — **Screelit** (#3289,
  his idea): his rune stone in the colours of the eight biome palettes — each of his notes recoloured where it stands and
  the stone frame tinted toward the biome, by the deterministic script `tools/ai-assets/recolour_biome_looks.py` (no model).
- `metal_panel` — **Screelit** (submission 2026-11-01, #3086): the hull panel without its sixteen corner rivets (247 of
  4096 pixels repainted), taken over 1:1 as he asked.
- Since the calm tile set (2026-11-22, see *Block textures* below) these ten tiles are his designs redrawn in the calm
  style: the image model got his tile as the reference and kept its layout and colours, so the credit stays his; the
  bytes he submitted are no longer the ones the game ships.

**Skins painted by players.** A skin sent in with the character editor's *Submit* button is credited the same way —
under the nickname its painter gave, with the same three confirmations.

- Skin template `green_spacesuit` ("Layex", `data/skins.json`) — **Layex** (submission 2026-11-17, #3770):
  the green suit with the dark visor face, taken over 1:1 (the three suit colours, the four paintings and the face)
  as a free template for everybody, as the painter asked ("a template for people who are not good at this"). First
  shipped as "Green spacesuit"; renamed after its painter at their request (#4283).
- Skin template `sps_astronaut` ("Screelit", `data/skins.json`) — **Layex** (submission 2026-12-06, #4282): the
  near-black suit with neon-blue light stripes, blue belt pockets, a tall helmet with a blue visor and a black face with
  one green dot, taken over 1:1 (the three suit colours, the four paintings and the face) as a free template for
  everybody. First shipped as "SPS Astronaut"; renamed "Screelit" at its painter's request (#4484). The helmet follows
  the corrected version its painter sent in (submission 2026-12-20 as Screelit, #4511), with its stripes four pixels
  wide instead of three, so the cross on the top sits in the exact middle; `drayeck` wears the same helmet.
- Skin template `drayeck` ("Drayeck", `data/skins.json`) — **Drayeck** (submission 2026-12-19, #4483; the same painter
  as `sps_astronaut`): "the team mate of Screelit" — the Screelit suit with a new torso, a chest plate with three
  upright light tubes and shoulder pads, taken over 1:1 (the three suit colours, the four paintings and the face) as a
  free template for everybody; the name is the one its painter asked for.
- Skin template `maguett` ("Maguett", `data/skins.json`) — **Maguett** (submission 2026-12-24, #4616; the same painter as
  `sps_astronaut` and `drayeck`): the team mate of Drayeck and Screelit — the Screelit suit with turquoise lights at the
  belt and the knees, blue cuffs right across the sleeves and other corners on the visor frame, taken over 1:1 (the three
  suit colours, the four paintings and the face) as a free template for everybody; the name is the one its painter asked for.
  On 2026-12-26 its painter's second version took its place (submission 2026-12-25, #4686), with new paintings on torso and arms
  and a new face. Since 2026-12-30 it is the third version (submission 2026-12-29, #4851): the torso alone is new, with a
  turquoise collar, lamps at the shoulders and on the back, a band round the hips and a turquoise belt buckle. The colours are
  the same.
- Skin template `blue_spacesuit` ("Blue spacesuit", `data/skins.json`) — **Jafar (school club)** (submission "Mein Skin"
  from the character editor, 2026-11-11, #4032): the blue suit with grey trousers, a painted blue face with big dark
  eyes and a wide smile and a line drawing on the helmet, taken over 1:1 (the three suit colours, the helmet painting
  and the face) as a free template for everybody.

**Sound effects:** `client/Assets/Resources/audio/*.mp3` (713 files, incl. the eleven clips of the grav boots and of the Aquaris things (#4918, #4924, #4928, 2027-01-01): `grav_jump`, `grav_bounce`, `aquaris_gather`, `aquaris_click`, `aquaris_ring_shot`, `aquaris_triangle_shot`, `aquaris_wake`, `aquaris_tones`, `aquaris_tones_2`, `aquaris_tones_3` and the loop `aquaris_cone_hum` — put together by `tools/audio/aquaris_batch.py`, which also records every prompt, from `gen_sound.py` takes (`eleven_text_to_sound_v3`, the loop `eleven_text_to_sound_v2`, two rolls per prompt) and soft tones and noise made by that script, levelled by `tools/audio/level_clips.py` —, the three takes of a growling stomach `stomach_growl`, `stomach_growl_2` and `stomach_growl_3` (#4847, `gen_sound.py --influence 0.5` with the model `eleven_text_to_sound_v3`, the better of two rolls each, 2026-12-30, prompts in `docs/developer/SOUND_DESIGN.md` §52, levelled by `tools/audio/level_clips.py`), the four clips of a ship shaken by the air (#4804, `gen_sound.py`, 2026-12-29, prompts in `tools/audio/air_rumble_batch.py`, which also finishes them, levelled by `tools/audio/level_clips.py`): the loops `entry_rumble_loop` (the rush of a dive, with a layer of filtered noise made by that script) and `hull_rattle_loop` (a rattling hull), made with the model `eleven_text_to_sound_v2`, and the bumps `air_bump` and `air_bump_2` (`eleven_text_to_sound_v3`); the body part's install cue `body_install` (#4537, `gen_sound.py --influence 0.5`, one take with the model `eleven_text_to_sound_v3`, 2026-12-22, prompt in `docs/developer/SOUND_DESIGN.md` §50, levelled by `tools/audio/level_clips.py`), the eight clips of the alien visitors ML11 and Zorby (#4411, `gen_sound.py --influence 0.5`, one take each with the model `eleven_text_to_sound_v3` — `zorby_bye` is the second roll —, 2026-12-15, prompts in `docs/developer/SOUND_DESIGN.md` §49, imported and levelled by `tools/audio/level_clips.py --import`): ML11's `ml11_hello`, `ml11_thanks` and `ml11_bye` and Zorby's `zorby_hello`, `zorby_giggle` and `zorby_bye` (short English words and a giggle in two small cartoon voices) and the two effect cues `visitor_pop` (a soft sparkle pop) and `visitor_whoosh` (something small zooming past); the toilet's flush `toilet_flush` (#4340, `gen_sound.py`, one take with the model `eleven_text_to_sound_v3`, 2026-12-11: a short, cartoon-friendly flush — a lever click, then a quick swirl of water gurgling away; levelled by `tools/audio/level_clips.py`), the six clips of the hives and gems (#4269, #4270, #4275, `gen_sound.py`, 2026-12-05, prompts in `docs/developer/SOUND_DESIGN.md` §48, imported and levelled by `tools/audio/level_clips.py --import`): the two loops `fan_hum` (a small fan's steady hum; the first of three rolls, chosen by measurement) and `hive_buzz` (bees humming in a hive; the second of two rolls, chosen by measurement), made with the model `eleven_text_to_sound_v2`, the only one that loops, and the Dignarkdinner's glassy voice `animal_crystal_call` and `animal_crystal_alarm`, each as `_a` and `_b` (model `eleven_text_to_sound_v3`, one take each, via `tools/audio/earth_animal_calls.py`, which records every prompt); the coin sound of a trade for credits `ui_coin` (#4241, `gen_sound.py --influence 0.5`, one take with the model `eleven_text_to_sound_v3`, 2026-12-05: two small coins clinking into a tray; trimmed and levelled as an interface sound by `tools/audio/level_clips.py --import`), the energy bow's three cues `energy_bow_draw` (a warm hum rising as the string of energy is pulled), `energy_bow_ready` (a soft ping at a full draw) and `energy_bow_shot` (a string twang and the whoosh of an arrow of light) (#4185, `gen_sound.py`, one take each with the model `eleven_text_to_sound_v3` — the draw is the third roll —, 2026-12-03, prompts in `docs/developer/SOUND_DESIGN.md` §46, levelled by `tools/audio/level_clips.py`), the drinking sound `drink` (#4187, `gen_sound.py --influence 0.5`, one take with the model `eleven_text_to_sound_v3`, 2026-12-03: two quick soft gulps from a cup; trimmed and levelled by `tools/audio/level_clips.py --import`); the random mini events' six clips (#4169, `gen_sound.py`, one take each with the model `eleven_text_to_sound_v3`, 2026-12-02, prompts in `docs/developer/SOUND_DESIGN.md` §44, levelled by `tools/audio/level_clips.py`): `incident_drive_fault` (a ship's drive winding down, two soft warning beeps), `incident_drive_restart` (a turbine spooling up to a steady hum and a chime), `vega_hiccup` (the ship computer's small hiccup) and the Tumblis' cheerful gibberish `tumbli_chirp_1`…`_3`; the photo posters' two cues `poster_hang` (paper unrolled and pressed onto a wall) and `poster_peel` (a poster pulled off a wall) (#4145, `gen_sound.py`, one take each with the model `eleven_text_to_sound_v3`, 2026-12-02, levelled by `tools/audio/level_clips.py`), the school club animals' ten calls (#4123–#4125, `gen_sound.py` via `tools/audio/earth_animal_calls.py`, which records every prompt, 2026-12-01, two takes each, levelled by `tools/audio/level_clips.py`): `animal_horse_neigh`, `animal_horse_snort`, `animal_sparkle_chime` (the Glitzerpferd's soft glitter), `animal_pig_grunt` and `animal_pig_squeal`, each as `_a` and `_b`; the Signal Pistol's three firework cues `flare_launch` (a pop and a rising whistle), `firework_burst` (a deep round boom) and `firework_crackle` (glitter crackling) (#4105, `gen_sound.py`, one take each with the model `eleven_text_to_sound_v3`, 2026-11-29, prompts in `docs/developer/SOUND_DESIGN.md` §43, levelled by `tools/audio/level_clips.py`), the Blast Cube's detonator beep `blast_cube_beep` (#4100, `gen_sound.py`, one take with the model `eleven_text_to_sound_v3`, 2026-11-29: a short bright electronic chirp, levelled by `tools/audio/level_clips.py`), the twelve Earth animals' 44 calls (#3973-#3975, `gen_sound.py` via `tools/audio/earth_animal_calls.py`, which records every prompt, model `eleven_text_to_sound_v3`, 2026-11-23; two takes each, both signed off by the maintainer): `animal_dog_bark`, `_growl`, `_whine`, `animal_cat_meow`, `_purr`, `_hiss`, `animal_rabbit_squeak`, `_thump`, `animal_cow_moo`, `animal_sheep_baa`, `animal_chicken_cluck`, `_crow`, `animal_monkey_call`, `_screech`, `animal_parrot_squawk`, `_whistle`, `animal_elephant_trumpet`, `_rumble`, `animal_eagle_scream`, `animal_dolphin_click`, `_whistle` and `animal_whale_song`, each as `_a` and `_b`; the thirteen clips of the sky-lights and the other side (#3912, `gen_sound.py`, 2026-11-21; two takes each and six of the two warps, one chosen by the maintainer; twelve made with the model `eleven_text_to_sound_v3`, the loop `guardian_beam_loop` with `eleven_text_to_sound_v2`, the only one that loops; prompts in `docs/developer/SOUND_DESIGN.md` §42): `lights_to_blue` (an old machine powering up into a calm tone — a guide tower's or a cruiser bridge's lights turning blue), `tank_opens` (a stasis tank's hiss, draining and servo), the Guardian laser's held beam `guardian_beam_loop` and its `guardian_beam_end`, the escort cruiser's `mega_laser_charge` / `mega_laser_fire` and its `cruiser_warp_in` / `cruiser_warp_out`, the crossing `otherside_cross` / `otherside_return`, a sound block's `sound_shape` / `sound_dissolve` and a mended crack's `crack_mend`; the figure's second recorded voice (#3826, `gen_sound.py` via `tools/audio/voice_batch.py`, which records every prompt, 2026-11-19): all eleven voice sounds once more in a woman's voice, under the same names with the prefix `v2_` - `v2_hurt_player` (+`_2`/`_3`), `v2_player_death`, `v2_climb_strain`, `v2_surface_gasp`, `v2_breath_exhale` (+`_2`), `v2_breath_quick` and `v2_breath_effort` (+`_2`); the figure's four extra voice clips (#3767, `gen_sound.py` via `tools/audio/voice_batch.py`, which records every prompt, 2026-11-17: the pain grunts `hurt_player_2`/`_3` and the breaths of effort `breath_effort`/`_2`, all in a neutral voice the game retunes per player); the space-combat package's eight clips (#3762, `gen_sound.py`, one take each, 2026-11-17): `ship_missile` (a rocket leaving its rack), `ship_missile_hit` (a muffled boom), `ship_scatter` (three plasma bolts at once), `ship_ion` (a rising hum and a discharge), `ship_roll` (an airy whoosh), `ship_boost` (an afterburner igniting), `heavy_shot_charge` (a rising electric whine) and `heavy_shot_fire` (a thick energy blast); the feel pass's 62 clips (`gen_sound.py` via `tools/audio/aaa_feel_batch.py`, which records every prompt, 2026-11-17): the emote cues `emote_wave`, `emote_nod`, `emote_point`, `emote_head_shake`, `emote_dance`, `emote_clap`, `emote_sit`, `emote_cheer` (+`_2`), `emote_bow` (+`_2`), further takes of mining (`mine_stone_2`/`_3`, `mine_metal_2`/`_3`, `mine_crystal_2`/`_3`, `mine_dirt_2`/`_3`), melee (`melee_swing_2`/`_3`, `melee_hit_2`/`_3`), the weapons (`weapon_laser_2`, `weapon_plasma_2`/`_3`, `weapon_gauss_2`, `weapon_scrap_2`), landing and jumping (`land_2`/`_3`, `jump_2`), placing a block by material (`place_stone`, `place_metal`, `place_crystal`, `place_wood`, `place_glass`, each with a `_2`, and `place_dirt` with `_2`/`_3`), the hit ticks `hit_confirm` / `hit_confirm_defeat`, the interface set `ui_click`, `ui_hover` (this one is not generated: a short tone synthesised by `tools/audio/synth_ui_hover.py`), `ui_open`, `ui_close`, `ui_tab`, `ui_confirm`, `ui_back`, `ui_error`, `ui_success`, `ui_toast`, `tech_unlock`, and the five musical accents `sting_new_planet`, `sting_site_found`, `sting_blueprint`, `sting_achievement`, `sting_home`; the guardian giants' ten clips `giant_step` (a heavy servo footstep), `giant_flicker` (a broken lamp's buzz), `giant_wake` (a power-up hum with relays clicking on), `giant_rise` (groaning metal getting up), `giant_laser_charge` / `giant_laser_beam` (an energy whine and a sizzling beam), `giant_throw` / `giant_rock_impact` (a rock torn out and crashing down), `giant_summon` (an electronic calling pulse) and `giant_collapse` (a giant machine crashing down) (#3684, `gen_sound.py`, one take each, 2026-11-15), the monorail's friendly two-tone `train_horn` (one ElevenLabs take of a soft horn note, cut into a high and a lower note a major third apart with ffmpeg — #3658, `gen_sound.py`, 2026-11-15), the giant ship wrecks' loops `amb_giant_hull` (soft metal creaks and distant groans in a big empty hull — two takes mixed), `amb_giant_crystal` (a soft resonant crystal hum) and `amb_giant_greenhouse` (water trickling between plant beds over a quiet air hum — two takes mixed) (#3623, `gen_sound.py`, 2026-11-14), the school club landmarks' loops `amb_soaniri_castle` (Soundis calling softly between castle walls), `amb_singer_choir` (a gentle wordless humming choir), `amb_mine_drip` (water dripping into a still pool in a cave — the old mine) and `amb_portasseum_wind` (wind echoing through the arches of an empty amphitheatre) (#3483, `gen_sound.py`, 2026-11-12), the Ressaw blocks' `ressaw_crack` (a glassy crystal crack) and `ressaw_leak` (a liquid seep) (#3343, `gen_sound.py`, 2026-11-07), the Sounders story pack's 37 clips (#3363,
2026-11-07): the Soundi's 14 calls `soundi_call_01`…`soundi_call_14` — the project owner's own ElevenLabs takes, made
for the game's animated series (2026-09-21/26) and copied over unchanged except for the levelling — and 23 new
`gen_sound.py` clips: the Echoes' hums `echo_hum_1`…`_4`, the Eldest's `elder_hum_1`/`_2`, the Soundrak's
`soundrak_scream_1`…`_3`, the Qualis' `quali_song_1`/`_2`, the Soundelings' `soundeling_coo_1`…`_3`, the singing plants'
loops `plant_chime_reed_loop`, `plant_bell_bloom_loop`, `plant_harp_vine_loop`, the ambience bed `amb_sounder`, the
Resonance Blaster's `blaster_pulse_1`/`_2`, the sound chamber's `chamber_open`, the Song Spindle's `spindle_spin` and
`disc_insert`; the Schuppenhund's barks `creature_call_bark_deep`/`_bark_rough` (#3328, `gen_sound.py`, 2026-11-07), the friendly hunter robot's beeps `creature_call_robot_chirp`/`_beep`/`_trill` (#3295, `gen_sound.py`, 2026-11-06), the steady geyser-vent hiss `vent_hiss` (#3275, `gen_sound.py`, 2026-11-06), the sound-immersion set of 2026-11-05 (#3237–#3249, `gen_sound.py` via `tools/audio/sound_immersion_batch.py`, which records every prompt): three takes of footsteps on ten surfaces (`step_*`, `step_*_2`, `step_*_3`), `land_heavy`, `water_splash_in`/`_out`, `swim_stroke` (+`_2`), `underwater_bubbles`, `surface_gasp`, `breath_exhale` (+`_2`), `breath_quick`, `heartbeat_soft`, `suit_room_tone`, `suit_thruster` (+`_2`), `wing_flap` (+`_2`), `slither_loop`, the creature calls `creature_call_ethereal` (+`_2`), `_chime_drone`, `_buzz` (+`_2`), `_rattle`, `_gibber_squeal`, `_click_hiss`, `rain_on_hull`, `ship_cooling_tick` (+`_2`), `ship_exterior_idle`, `reactor_hum`, `life_support_cycle`, `cargo_creak` (+`_2`), `hull_creak` (+`_2`), `engine_boost`, `rcs_puff` (+`_2`), `cockpit_ambience`, `shield_recharge`, and re-takes of `climb_grab`, `climb_slide`, `drizzle_loop`, `weapon_scrap`, `mine_stone`, `creature_call_echo_click`, `creature_call_flutter`; every clip loudness-levelled by `tools/audio/level_clips.py`; `night_amb`, `npc_human_greet` and `npc_alien_greet` removed as unused; and the seamless transitions' `reentry_roar`, `ship_touchdown`, `engine_ignite`, `sonic_boom`,
`hangar_doors_close`, `hangar_doors_open` and the `cloud_rush` wind loop (#3140–#3142, `gen_sound.py`, 2026-11-03),
the NPCs' wordless speech voices
`npc_voice_{human,robot}_{f,m,n}_{1..3}` (18 clips: human female/male/neutral and robot bright/deep/neutral, each a
questioning, an exclaiming and an explaining take of language-neutral gibberish, #2592, `gen_sound.py`, 2026-10-14),
VEGA's three chapter stings `chapter_sting`,
`chapter_sting_memory`, `chapter_sting_reveal` (#2474, `gen_sound.py`, 2026-10-12), the debris fields' `debris_bump` /
`salvage_capsule` and the raider's `raider_warp_in` (#2358, `gen_sound.py`, 2026-10-06), the energy rope gun's four cues
`rope_fire`/`rope_anchor`/`rope_reel`/`rope_release` (#2322, `gen_sound.py`, 2026-10-05), the splash intro, the
`terrain_scan` prospecting pulse (Feature 40), the boat's outboard loop `boat_engine_loop` + `boat_splash`
(#1215, `gen_sound.py`), the
`jumave_sting` studio-splash whoosh-tada, the door SFX `door_slide_open`/`door_slide_close`/`door_hinge`
the death cues `space_death`/`player_death`, the base sentry's shot `sentry_shot` (#1214, `gen_sound.py`),
the companion guard growl `creature_companion_growl`
(+ `_2` second take, #1210, `gen_sound.py`), the per-species creature calls `creature_call_*`
(incl. the `*_2` second takes of all 22 calls + the habitat calls `burble`/`sizzle`/`keen`/`thrum`,
#879, and the bipeds' gibberish "meins, meins!" set `creature_call_gibber`/`_high`/`_chatter`/`_grumble`, #2083,
via `tools/ai-assets/gen_sound.py`), the
item-21 world ambiences `amb_ocean`/`amb_ashen`/`amb_fungal`/`amb_corrupted`/`amb_wind_high` + the
`geyser_erupt` eruption, the planet-enemy vocals `enemy_growl`/`enemy_attack`/`enemy_hurt`/`enemy_die`,
the ship-AI radio chirp `ai_blip` (VEGA companion), the water-body ambient loops
`water_surf`/`water_brook` (coastal surf + flowing brook), the beam-block teleporter cues
`beam_teleport` (jump whoosh) + `beam_idle` (pad idle hum loop), the algae-tank craft cue
`algae_tank_craft` (bubbling harvest blub, via `tools/ai-assets/gen_sound.py`), the energy-fence
ambience `energy_fence_hum` (soft force-field hum loop, same `gen_sound.py`), and the VEGA
voice chatter `vega_chatter_1..3` (non-verbal vocoder radio babble played while VEGA's lines type
out, same `gen_sound.py`), and the giants' six one-shots `giant_stomp`, `sandworm_breach`,
`sandworm_strike`, `sandworm_dive`, `sandworm_rumble`, `thumper_thump` (the colossus footfall, the sandworm's
breach / strike / dive / approach rumble, the thumper's piston thud — same `gen_sound.py`, 2026-09-26), and the
Crystal Net's sixteen device clips (#2052/#2058: the siren loops `alarm_siren_0..2`, the chimes `chime_0..3`, the
horns `horn_0..2`, the machine cues `auto_drill_loop`/`clone_tank_bubble`/`fabricator_craft`/`caller_whistle` and
the `crystal_switch`/`crystal_button` clicks — same `gen_sound.py`, 2026-09-27; the melody block's notes are
synthesised in code), Crystal Net 2's twelve clips (#2270: `phase_shimmer`, `trapdoor_open`, `trapdoor_close`,
`force_field_on`, `force_field_off`, `bridge_motor`, `piston_push`, `piston_retract`, the `lift_motor` loop,
`lift_arrive`, `dice_roll`, `remote_click` — same `gen_sound.py`, 2026-10-04), the suit package's seven clips (#2289–#2296: `gear_equip`, `stealth_on`, `stealth_off`, `radar_contact`, `spring_jump`, `glider_open`, the `glider_wind` loop — same `gen_sound.py`, 2026-10-04), and Toxica-Maxima's three clips (#2071: the poisoned-world ambience `amb_toxic`, the acid-storm bed
`toxic_storm_loop`, the decontaminator's rinse `decontaminate` — same `gen_sound.py`, 2026-09-27), and Arena Nigra's
two clips (#2079: the black-dunes ambience `amb_black_dunes`, the worm's `sandworm_swallow` — same `gen_sound.py`,
2026-09-27), the drill laser's cut `drill_laser_zap` (#2108, same `gen_sound.py`, 2026-09-27), and the leviathan's four
clips `leviathan_breach`, `leviathan_strike`, `leviathan_dive`, `leviathan_wake` (#2111, same `gen_sound.py`, 2026-09-27), and
the gas giant's `amb_gas_giant` bed and `sky_giant_call` (#2112, same `gen_sound.py`, 2026-09-27), and the wall climber's
three clips `climb_grab`, `climb_strain`, `climb_slide` (#2193, same `gen_sound.py`, 2026-10-03), and the bio lab's six
clips `bio_lab_analyse`, `bio_lab_mix`, `bio_lab_fail`, `bio_effect_start`, `bio_effect_end`, `bio_sample_take` (#2210, same
`gen_sound.py`, 2026-10-03), and the space package's twelve clips `ship_scan_lock`, `ship_scan_charge`, `ship_scan_complete`,
`ship_scan_hostile`, `planet_scan_overview`, `pod_beacon`, `pod_rescue`, `anomaly_hum`, `anomaly_react`, `wormhole_hum`,
`wormhole_enter`, `wormhole_exit` (#2237/#2241/#2242, same `gen_sound.py`, 2026-10-04), and the flight target
lock's four cues `target_lock`, `target_lock_hostile`, `target_cycle`, `target_lost` (#2283, same `gen_sound.py`,
2026-10-04), and the glove weapons' five cues `glove_whoosh`, `glove_shock_blast`, `glove_energy_hit`, `glove_charge`,
`glove_stagger` (#2278, same `gen_sound.py`, 2026-10-04), and the derelict guardian bay's release cue `guardian_bay`
(#2635, same `gen_sound.py`, 2026-10-15), and the wilderness folk's three work cues `npc_bow_shot` (a hunter's bow),
`npc_axe_chop` (a woodcutter's axe) and `tree_fall` (a felled tree coming down) (#2647, same `gen_sound.py`, 2026-10-15),
and the night layer's five loops `night_crickets`, `night_frogs`, `night_wind`, `night_hum`, `night_chimes` (#2825, same
`gen_sound.py`, 2026-10-19), and the festival banner's nine jingles `festival_harvest`, `festival_halloween`,
`festival_lights`, `festival_newyear`, `festival_blossoms`, `festival_colours`, `festival_stars`, `festival_midsummer`,
`festival_children` (#3025, same `gen_sound.py`, 2026-10-30), and the tank spider's two clips `tank_spider_inflate` (its
swelling tank's hiss, shaped into a 1.4 s crescendo with ffmpeg) and `tank_spider_burst` (the burst's pop) (#3096, same
`gen_sound.py`, 2026-11-01), and the held items' three flourish cues `drill_spinup`, `gun_reload`, `blade_twirl` (#3095,
same `gen_sound.py`, 2026-11-01), and the hunter shuttle's warp chirp `hunter_shuttle_warp` (#3097, same `gen_sound.py`,
2026-11-01), and the Advent calendar's door cue `calendar_door_open` (#3316, raised +15 dB with ffmpeg) and Rudolpho's
sleigh-bell jingle `reindeer_bells` (#3322) (same `gen_sound.py`, 2026-11-07), and the sixteen sounds of the lively
places — the beds and room loops `amb_place_village`, `_town`, `_market`, `_tavern`, `_workshop`, `_well` and
`amb_station_deck`, `_hangar`, `_canteen`, `_lab`, the market stall `amb_place_stall`, and the cues `place_arrive`, `place_market_bell`,
`place_platform_bell`, `station_gong` and `npc_broom_sweep` (same `gen_sound.py`, 2026-11-20; prompts in
`docs/developer/SOUND_DESIGN.md` §41))
are **AI-generated** with the
**ElevenLabs** text-to-sound-effects API by the project owner — see `tools/ai-assets/gen_batch.py`
for the exact prompts and `docs/developer/SOUND_DESIGN.md` for the catalogue. They are AI-synthesised audio
(not third-party copyrighted recordings); use is governed by the **ElevenLabs Terms of Service**
for the generating account's plan. Background **music** comes in two player-selectable styles: (1) the
**Synth** style, generated **entirely in code** at run time (`SynthComposer`, no recorded assets — the
four earlier ElevenLabs ambient loops `music_menu|planet|space|combat` were removed with it); and (2) the
**Tracks** library of instrumental ambient tracks in `client/Music/*.mp3` (shipped under
`StreamingAssets/music/` and streamed on demand): 40 tracks (23 base tracks + 12 `_2` B-sides + 5
finale/boss tracks) composed with the **Suno** text-to-music service by the project owner, plus 11 tracks
(nine `_3` third variants + `music_planet_night_2` + `music_planet_sunrise_2`), the Sounders story pack's 3 tracks
`sounders_soaniri`, `sounders_great_song`, `sounders_bridge_song` (#3363, 2026-11-07) and the on-foot tension pool's 3
tracks `music_tension`, `music_tension_2`, `music_tension_3` (2026-11-17) composed with the
**ElevenLabs Music API** (`tools/ai-assets/gen_music.py`) — 57 tracks in total; see
`docs/developer/MUSIC_TRACKS.md` for every track's prompt, source and in-game context. All are
AI-synthesised instrumental audio (not third-party recordings); use is governed by the **Suno** resp.
**ElevenLabs Terms of Service** for the generating account's plan. The remaining UI/feedback cues stay
**generated procedurally in code** (`ClientMusic`, `ClientAudio`).

**UI icons:** `client/Assets/Resources/icons/*.png` (60 files, incl. menu category icons, the world-map
marker set `map_*` and the VEGA avatar `icon_vega`) are **AI-generated** with the
**OpenAI** image API (`gpt-image-1-mini`, transparent cyan line icons — see
`tools/ai-assets/gen_icons.py`; the world-map marker set `map_*` was regenerated as bold filled
white-ink pictograms for tintability/legibility — see `tools/ai-assets/gen_map_icons.py`; the
player-marker safe set `map_mark_flag/home/ore/danger/water/star/heart/question` (#1217) and the wilderness hut
marker `map_lodge` (#2647, `gen_map_icons.py --only map_lodge`, 2026-10-15) were generated the same way; the 19 icons of
the UI layout overhaul — `btn_back`, `btn_close`, `btn_continue`, `btn_delete`, `btn_dice`, `btn_editors`,
`btn_multiplayer`, `btn_new`, `btn_pause`, `ed_shape`, `ed_texture` and the settings categories `set_*` (#3662,
`gen_icons.py --only …`, 2026-11-15, recoloured to the set's cyan) and the editor shell's `btn_save`, `btn_load`,
`btn_undo`, `btn_redo` (mirrored `btn_undo`) and `btn_submit` (#3688, same way, 2026-11-15), and the 20 pictograms of
the bio lab's symbol set `bio_*` (#3718, `tools/ai-assets/gen_bio_icons.py`, 2026-11-16: bold filled white ink like the
map markers; the set's 14 group, reaction and plate marks `bio_group_*`, `bio_react_*`, `bio_hex` are drawn in code with
Pillow, not AI-generated), and the symbols of the Body page — `bio_lungs`, `bio_brain` (same script) and `cat_samples`
(`gen_icons.py`), 2026-12-23, `gpt-image-2.6-sunburst`; `bio_climate` is composed in code from `bio_heat` and `bio_cold`
(#4546) — too; and the eighteen pictures of the lively places — fifteen door signs
`place_sign_<function>` (a painted wooden board with one pictogram, opaque) and the three station emblems
`place_station_trade`, `_mining`, `_research` (a round metal emblem, its white paper cut away) —
`tools/ai-assets/gen_image.py`, 2026-11-20, scaled to 128 px and reduced to 96 colours with Pillow) — and a sixteenth
door sign, the supermarket's `place_sign_supermarket` (#4199, 2026-12-03, the same way with
`gpt-image-2.6-sunburst`) — and the three door signs of the city buildings, `place_sign_pharmacy`,
`place_sign_town_hall` and `place_sign_garage` (#4221, 2026-12-04, the same way, one take each) — the police
station's `place_sign_police` (#4480, 2026-12-19, the same way, one take), the restaurant's
`place_sign_restaurant` (#4592, 2026-12-23, the same way, one take) and the implant shop's
`place_sign_implant_shop` (#4619, 2026-12-24, the same way, one take) — and the three signs of the town life,
`place_sign_school`, `place_sign_scrapyard` and `place_sign_fire_station` (#4682–#4684, 2026-12-26, the same way, one take
each) — and the postbox
tab's envelope `btn_postbox` and the admin cue's crossed-out eye `hud_invisible` (#4471/#4473, `gen_icons.py --only …`
with `gpt-image-2.6-sunburst`, the model it uses since `gpt-image-1-mini` was retired, 2026-12-19, one take each;
`btn_postbox` recoloured to the set's cyan, `hud_invisible` to white ink for runtime tinting like the other `hud_*`
icons); the map marks `map_trader` (a pair of scales) and `map_robot_camp` (a robot's head) are drawn in code with Pillow
(#4667, `gen_map_icons.py --drawn`, 2026-12-26), not AI-generated; all others are AI-synthesised images, use governed by the OpenAI usage terms for the generating account.

**Item / module icons:** `client/Assets/Resources/icons/item_*.png` (content-styled inventory icons for
non-block items, ship modules — among them the space-combat package's six, `item_missile_launcher`,
`item_scatter_cannon`, `item_ion_pulse`, `item_point_defense`, `item_afterburner` and `item_maneuvering_thrusters`
(#3758/#3759, `gen_item_icons.py`, 2026-11-17) — and the Signal Pistol's `item_flare_gun` (#4104, `gen_item_icons.py`,
2026-11-29) and the blank poster's `item_poster` (#4145, `gen_item_icons.py --only poster`, 2026-12-02) and the energy bow's `item_energy_bow` (#4185, `gen_item_icons.py --only energy_bow`, model `gpt-image-2.6-sunburst`, the second roll, 2026-12-03) and the hives and gems' six, `item_honey`, `item_toxic_honey` (the honey jar without its colour: the client tints a poisonous twin green), `item_honey_bread`, `item_honey_milk`, `item_quartz` and `item_lapis_lazuli` (#4270/#4274, `gen_item_icons.py --only <key>`, model `gpt-image-2.6-sunburst`, 2026-12-05) and the Guardian ships' two module icons, `item_guardian_scanner` and `item_cargo_hold_small` (#4433, `gen_item_icons.py --only <key>`, model `gpt-image-2.6-sunburst`, 2026-12-17) and the seven icons of Justus' reports of 2026-12-18, the alien slime's `item_alien_slime` (#4445), the Guardian spear's `item_guardian_spear` (#4449) and the DISTRU set `item_distru_helmet`, `item_distru_suit`, `item_distru_leggings`, `item_distru_boots` and `item_atom_blaster` (#4446) (`gen_item_icons.py --only <key>`, model `gpt-image-2.6-sunburst`, one take each, 2026-12-18) and the Guardian speeder pair `item_guardian_speeder` and `item_guardian_speeder_plan` (#4504, `gen_item_icons.py --only <key>`, model `gpt-image-2.6-sunburst`, one take each, 2026-12-20) and the twenty icons of bionics and cyberware — `item_cell_culture`, `item_neurochip`, `item_symbiosis_core` and the seventeen body parts — (#4537, `gen_item_icons.py --only <key>`, model `gpt-image-2.6-sunburst`, 2026-12-22) —, space tools, the Task-5 metal ingots + alloy/electronic components, the
VEGA ship-AI set `item_ai_memory_fragment`/`item_ai_core_mk2`/`item_ai_core_mk3`, the creature-taming
set `item_creature_translator`/`item_forage_bait`/`item_meat_bait`/`item_nectar_lure`, and the
material-variety tier `item_diamond`/`item_diamond_drill`/`item_polymer`/`item_biofuel`/`item_bronze_gear`/`item_brass_fitting`,
the algae-tank food `item_algae_ration`, the fruit set (#2038: `item_fruit_round`/`item_fruit_long`/`item_fruit_grape`/`item_fruit_banana` and their `item_toxic_fruit_*` twins), the player-designed-form pair
`item_shape_tool`/`item_shape_stencil`, the boat `item_boat` (#1215), the farmed cereal `item_grain` (#1204), the campfire meals `item_hearty_stew`/`item_algae_soup`/`item_mushroom_skewer` (#1203), the burger restaurant's `item_burger` (#3499, 2026-11-11), the grown villages' pen products and their dishes `item_egg`/`item_milk`/`item_wool`/`item_fried_egg`/`item_pancake` (#3597, 2026-11-14), the sandworm thumper `item_thumper` (#2002), and the Crystal Net's 24 device icons (#2045/#2058/#2092: `item_crystal_conduit`, `item_crystal_switch`, `item_crystal_button`, `item_step_plate`, `item_proximity_sensor`, `item_daylight_sensor`, `item_storage_sensor`, `item_watcher`, `item_logic_block`, `item_timer_block`, `item_alarm_siren`, `item_chime`, `item_horn`, `item_melody_block`, `item_announcer`, `item_fabricator`, `item_caller`, `item_clone_tank`, `item_auto_drill_1`/`_2`/`_3`, `item_matter_sender`, `item_matter_receiver`, `item_device_eye`), the contaminated meat `item_toxic_meat` (#2066) and the decontaminator ship module `item_decontaminator` (#2067), and the oil package's `item_fluid_pump` + `item_lubricant` (#2106/#2107), the suit boots `item_boots` (#2110) and the monorail's `item_rail_linker`, `item_rail_cab`, `item_wagon_seats`, `item_wagon_sleeper`, `item_wagon_bar` (#2113), and the planet scanner ship module `item_planet_scanner` (#2140), and the climbing gear `item_climbing_gloves` + `item_climbing_claws` (#2192), the bio lab set `item_bio_lab`/`item_bio_sample`/`item_mineral_sample`/`item_bio_sampler`/`item_seedling`/`item_prep_injector`/`item_prep_gel`/`item_prep_bar`/`item_prep_capsule`/`item_prep_coating` (#2210), the ship scanner set `item_ship_scanner`/`item_quantum_scanner`/`item_sensor_lens`/`item_quantum_sensor` (#2237/#2240), and Crystal Net 2's 13 icons (#2270: `item_phase_block`, `item_trapdoor`, `item_bridge_motor`, `item_piston`, `item_lift_motor`, `item_lift_stop`, `item_signal_display`, `item_dice_block`, `item_signal_sender`, `item_signal_receiver`, `item_environment_sensor`, `item_ship_sensor`, `item_remote_control`), the lift gate's `item_lift_gate` (#3174, 2026-11-04), and the glove weapons `item_shock_gloves` + `item_energy_gloves` (#2278, 2026-10-04), the police shock cuffs `item_shock_cuffs` (#4481, 2026-12-19), and the suit package's six icons (#2294–#2297: `item_titan_helmet`, `item_titan_chest`, `item_titan_legs`, `item_spring_boots`, `item_glider`, `item_suit_battery`), and the energy rope gun `item_energy_rope_gun` (#2322, 2026-10-05), and the hand-made wooden tools `item_wood_pickaxe`/`item_wood_club`/`item_wood_spear` (#2536, 2026-10-13), and the derelict stations' crate finds `item_spoiled_food` + `item_derelict_log` (#2633, 2026-10-15), and the Quantum Teleporter `item_quantum_teleporter` (#2995, 2026-10-29), and the pumpkin set `item_pumpkin`/`item_toxic_pumpkin`/`item_pumpkin_seed`/`item_pumpkin_lantern` (#3005, 2026-10-30), and the festival decorations `item_gift_box`/`item_paper_lantern`/`item_diya_lamp`/`item_marigold_seed` (#3024, 2026-10-30), and the garden pair `item_flower_seed`/`item_bush_cutting` (#4001/#4003, 2026-11-24), and the companion name tag `item_name_tag` (#3035, 2026-10-30), and the storage bag `item_storage_bag` (#3099, 2026-11-01), and the door key `item_door_key` (#4620, 2026-12-24), and Justus' three sets (#3290–#3292, 2026-11-06: the guardian set `item_guardian_plate`/`item_guardian_helmet`/`item_guardian_chest`/`item_guardian_legs`/`item_guardian_sword`/`item_guardian_drill`, the robber disguise `item_robber_cloth`/`item_robber_mask`/`item_robber_jacket` and the flower set `item_blue_blossom`/`item_flower_wreath`/`item_flower_bracelets`), and the finale's reward `item_robot_core` (#3294) and the friendly hunter robot `item_hunter_robot` (#3295, 2026-11-06), Rudolpho's star bell `item_star_bell` (#3322, 2026-11-07), and the buried G.D.S. ruins' set (#3343, 2026-11-07: the Ressaw canister `item_ressaw`, `item_ressaw_crystal`, the diving suit `item_ressaw_helmet`/`item_ressaw_suit`/`item_ressaw_leggings`/`item_ressaw_boots`, `item_ressaw_drill`, `item_ressaw_lamp`, `item_ressaw_conduit` and the G.D.S. log `item_gds_log`), and the Sounders story pack's icons (#3363, 2026-11-07:
`item_song_disc`, `item_resonance_blaster`, `item_obsidian_helmet`, `item_obsidian_chest`, `item_obsidian_legs`,
`item_song_spindle`, plus the eight disc colour variants `item_song_disc_beginning`, `_builders`, `_hearing`, `_hunger`,
`_great_song`, `_voices`, `_calm`, `_light` — made from `item_song_disc` by the deterministic script
`tools/ai-assets/recolour_song_discs.py`, no model), and the guardian giants' memory core `item_guardian_giant_core`
(#3685, 2026-11-15), and the set boots `item_titan_boots`, `item_guardian_boots`, `item_obsidian_boots` (#3862,
2026-11-20), and the five icons of the sky-lights and the other side (#3912, 2026-11-21: the hacking chip
`item_hacking_chip`, the sleeper's `item_guardian_plasma_rusted` — scaled to 112 px on its 128 px canvas with Pillow,
the object ran edge to edge —, the `item_guardian_laser` rebuilt from it, ECHO's `item_echo_memory_core`, and the
crossing disc `item_song_disc_crossing`: the ninth colour variant of `item_song_disc`, made by
`recolour_song_discs.py --only crossing`, no model)) are
**AI-generated** with the same **OpenAI** image API
(`gpt-image-1-mini`, full-colour transparent object icons — see `tools/ai-assets/gen_item_icons.py`);
same OpenAI usage terms. The food pair `item_bread` and `item_nutrient_paste` (#4121, 2026-12-01) came from the same
script with `gpt-image-2.6-sunburst` (quality low, transparent), the model that replaced the retired `gpt-image-1-mini`; so did the six drinks `item_berry_juice`, `item_fruit_juice`, `item_milkshake`, `item_leaf_tea`, `item_hot_cocoa` and `item_iced_tea` (#4187, 2026-12-03, one take each) and the Blocks Restaurant's `item_fries` (#4221, 2026-12-04, `gen_item_icons.py --only fries`, one take) and the wooden sign's `item_sign` (#4249, 2026-12-05, `gen_item_icons.py --only sign`, one take) and the holo sign's `item_holo_sign` (#4258, 2026-12-05, `gen_item_icons.py --only holo_sign`, one take) and the
screens' and the item frame's `item_flat_screen`, `item_holo_screen` and `item_item_frame` (#4337/#4338, 2026-12-11,
`gen_item_icons.py --only <key>`, one take each) and the restaurant's thirteen dishes, sauces and drinks (#4589/#4590:
`item_steak`, `item_ham`, `item_roast_beef`, `item_roast_poultry`, `item_berry_sauce`, `item_mushroom_sauce`,
`item_fire_sauce`, `item_steak_plate`, `item_roast_plate`, `item_kids_punch`, `item_star_lemonade`, `item_comet_cola`,
`item_nebula_smoothie`), the photo frame's `item_photo_frame` (#4584), the pinboard's `item_pinboard` (#4585) and the holo
computer's `item_holo_computer` (#4583) (all 2026-12-23, the same way, one take each) and the three dishes without meat
`item_veggie_burger` (the second take), `item_vegetable_plate` and `item_tomato_noodles` (one take each) (#4680, 2026-12-26,
the same way) and the twenty-one of 2027-01-01 (#4918-#4930): the grav boots' `item_grav_boots`, the rocket hang glider's
`item_rocket_glider` (the second take), the rifles' `item_scrap_rifle`, `item_gauss_rifle`, `item_laser_rifle`,
`item_atom_rifle`, `item_plasma_rifle`, `item_guardian_rifle` and their part `item_rifle_frame`, the red fluid's
`item_gt_fluid`, the Language Memory's `item_language_memory` and the Aquaris things' `item_aquaris_light`,
`item_aquaris_ring`, `item_aquaris_triangle`, `item_aquaris_drill` (the second take; one carved sign was painted over with
the stone's own colour in Pillow), `item_aquaris_pump`, `item_aquaris_scanner` (the second take), `item_aquaris_helmet`,
`item_aquaris_chest` (the second take), `item_aquaris_legs` and `item_aquaris_boots` (the others one take each, the same way).
The gold on `item_guardian_spear` was recoloured to steel by a script (#4678, 2026-12-26). Block-backed materials reuse their in-game block atlas tile instead — except the energy
fence, whose former block tile (the AI-generated pylon picture of `gen_textures.py`, same OpenAI usage terms) stays its
inventory icon as `client/Assets/Resources/icons/block_energy_fence.png` (#3085, 2026-11-01). The growth forms' icons
`block_flora_prismcluster.png`, `block_flora_orbcluster.png`, `block_flora_bigtuft.png`, `block_flora_ledgevine.png`,
`block_flora_fingercoral.png` and `block_flora_blossomvine.png`, their six tiles of the same names without `block_`, and the
icons of what they are grown from — `item_ledgevine_cutting`, `item_coral_fragment`, `item_blossomvine_cutting`,
`item_orb_seed` and `item_tuft_seed` — (all 2026-12-25) are renderings of the game's own plant bodies
(`PlantForms.Growth*.cs`) and of simple shapes built by a script, no model.

**The calm tile set (2026-11-22).** Every bundled tile in `client/Assets/Resources/textures/*.bytes` except the 16 coat
pattern masks `creature_pattern_*` and the 5 horn ramps `creature_horn_*` (pure data, unchanged) was replaced by a tile in
a calm, soft style — 583 tiles, 14 of them new keys. The descriptions below name what each tile shows and when it came
in; how today's pixels were made is recorded per key in `tools/ai-assets/texture_provenance.json`, by the scripts in
`tools/ai-assets/calm_tiles/` (see its `README.md`):
- 487 tiles were **redrawn by AI** with the **OpenAI** image API (`gpt-image-2.6-sunburst`, quality low, image edit with
  the previous tile as the reference, `restyle_tiles.py`) and reduced to 64 px by `build_tiles.py` (cut-outs keep the
  previous alpha exactly; hides, suit and tool surfaces are healed to wrap and keep the previous mean colour); five of
  them (`fifi_stem`, `saguaro`, `paul_stem`, `paul_petals`, `burger_bun`) also had a seam repaired by
  `heal_built_seams.py` (no model).
- 80 ground, rock, bark, plank, metal and ore tiles are a **greyscale form generated by AI** with the same model
  (`gen_calm_tiles.py`; for the 30 two-material tiles also a mask of the second material) and **coloured by script** with
  the previous tile's colours (`build_tiles.py`).
- 3 device-form material tiles (`devform_embers`, `devform_liquid_teal`, `devform_liquid_green`) are **generated by AI**
  with the same model (`gen_device_tiles.py`).
- 13 are **drawn by script, no model**: the six other device-form tiles (`devform_metal_dark`, `devform_metal_light`,
  `devform_deck`, `devform_screen`, `devform_vent`, `devform_lamp_amber`, `make_raster_tiles.py`), the grass sides
  `face_grass_side`, `face_alien_grass_side`, `face_mycelium_side` (composed from the calm top and dirt tiles,
  `make_sod.py`), `mushroom_cap` and its gills `face_mushroom_cap_bottom` (`make_mushroom_cap.py`), the geyser's
  `geyser_hole` (cut out of the calm `geyser_vent`, `make_geyser_hole.py`) and `burger_patty` (grooves that wrap, in the
  colours of its redrawn tile, `heal_built_seams.py`).
**Natural rock and ore tiles (round 6, 2026-11-24, #4000).** 39 rock and ore tiles of the set above were made again as
natural stone of up to three materials (`tools/ai-assets/calm_tiles/rock_tiles.py`): 37 **redrawn by AI** with the same
OpenAI model and settings, image edit with the tile from before the calm set as the reference (the 14 rocks `stone`,
`granite`, `basalt`, `deepslate`, `sandstone`, `scree`, `dripstone`, `travertine`, `coral_rock`, `sulfur_stone`,
`moss_stone`, `tainted_stone`, `silicate`, `asteroid_rock`, and the 23 ores incl. `carbon` and the four tainted ores),
and 2 new keys **generated by AI** from text (`bedrock`, `obsidian`, which were painted in code before); all reduced to
64 px with healed seams and a set contrast by the same script. The bush sapling's tile `flora_sapling_bush` (#4003) is
**redrawn by AI** the same way from the calm `flora_sapling_fruit_round` as the reference (`make_bush_sapling.py`), its
black ground cut by `bake_leaf_alpha.py`. Same OpenAI usage terms as below.
Mars's ground tiles `red_sand` and `red_rock` (#4018) are the AI-made `sand` and `stone` tiles above **recoloured by a
script** (`make_mars_tiles.py`, no model call): the form kept pixel by pixel, the colour rust red. Same OpenAI usage terms
as below.
The school club's `bricks` tile (#4031) is **generated by AI**: the OpenAI image API (`gpt-image-2.6-sunburst`, quality
low, image edit of a flat brick layout drawn by `make_bricks_tile.py`) painted the bricks, and the same script reduced the
picture to 64 px and snapped its joints to the micro-cube raster. Same OpenAI usage terms as below.
The grey masonry tiles `cut_stone` and `stone_bricks` (#4259) are **generated by AI** the same way: the OpenAI image API
(`gpt-image-2.6-sunburst`, quality low, image edit of a flat layout guide drawn by `make_masonry_tiles.py`) painted the stones,
and the same script reduced each picture to 64 px and snapped its joints to the micro-cube raster. Same OpenAI usage terms as
below.
The metal tiles `iron_wall`, `steel_wall` and `steel_floor` of the calm set had the dark joints drawn into them lifted **by a
script** (#4604, `soften_metal_seams.py`, no model call); panels, rivets and highlights are untouched. Same OpenAI usage terms
as below.
The Blast Cube's `blast_cube` tile (#4100) is **generated by AI** from text: the OpenAI image API (`gpt-image-2.6-sunburst`,
quality low, `make_blast_cube_tile.py`) painted the front of the cube, and the same script reduced it to 64 px. Same OpenAI
usage terms as below.
The tiles of the hives and gems (#4269, #4270, #4274, 2026-12-05) are **drawn by a script** (`make_hives_gems_tiles.py`,
no model call, fixed seeds): the fan `fan` with its seven further frames `fan__anim` (a three-blade rotor behind a guard; the
frame takes the mean colour of the AI-made `face_industrial_side`), the log hive `beehive` / `beehive_full` (two fibre bands,
a flight hole and a landing board drawn onto the AI-made `wood_log` bark; the full one with comb and honey) and its lid
`face_beehive_top`, the ores `quartz_ore` and `lapis_ore` (crystals and lenses drawn onto the AI-made `stone` tile) and the
gem blocks `quartz_block` and `lapis_block` (wrapping noise, no source tile). Same OpenAI usage terms as below for the
tiles they are drawn onto.
The furnishings' material tiles (#4335, #4339, 2026-12-11) are **drawn by script, no model** (`make_raster_tiles.py`, on
the 8 px micro-cube raster): the furniture lamps' device-form tiles `devform_lamp_shade`, `devform_lamp_shade_off` and
`devform_brass`, the woven `cushion` block tile, and the kitchen and bath tiles (#4340): the white glazed
`devform_ceramic`, the brushed `devform_steel` and the stove's top `devform_hob`. The modern lamps' milky glass
`devform_lamp_diffuser` and `devform_lamp_diffuser_off` (#4586, 2026-12-23) come from the same script, and the four
displays of the holo computer — `holo_computer`, `holo_computer_lava`, `holo_computer_paint`, `holo_computer_gpt` (#4583,
2026-12-23) — are drawn pixel by pixel by `tools/ai-assets/make_computer_displays.py`, no model either.
The tiles under the flames (#4519, #4521, 2026-12-21) are **drawn by a script** (`make_fire_tiles.py`, no model call,
fixed seeds), each from a tile of the set above: the charred block `fire_charred` (the `ash` tile darkened, with a
wrapping net of glowing cracks), the ember bed `fire_embers` (a ragged patch of the same ash with coals, the rest cut
out), the charred crown `fire_charred_leaves` (the cut-out of `tree_leaves` burnt thinner, charcoal with glowing
edges) and the torch's stick `torch_stick` (the `torch` tile with its painted flame cut away and the head left
glowing). Same OpenAI usage terms as below for the tiles they are drawn from.
The player-designed tiles above (`rune_stone` and its eight biome looks, `metal_panel`) and the school club's designs
(the Fifi and Paul plants, the giant burger) were redrawn the same way, with their own tile as the reference. Same OpenAI
usage terms as below.

**Block textures:** `client/Assets/Resources/textures/*.bytes` (raw 64x64 RGBA32 tiles, incl. the full flora set — every `flora_*` block, kelp + lily included; eight of them re-generated as side-view billboards on black in #2773: `flora_coral`, `flora_lily`, `flora_orchid`, `flora_palm`, `flora_rockflower`, `flora_saltgrass`, `flora_seagrass`, `flora_snowbush` — wood-log/tree-leaves, the Task-5 metal/rare-earth ores + alloy blocks, the item-21 `geyser_vent`, the `base_core` planet-base cornerstone, the `beam_block` teleporter pad, the `base_pad` landing pad marker (#3069), the material-variety set (`detoxifier`, `diamond_ore`, `insulated_wall`, the 13 metal storage blocks `iron_block`…`titanium_block`), the `algae_tank` food machine, the `heal_tank` base regen unit, the `energy_fence`/`energy_gate` creature-pen pair (the fence re-generated in #3085, 2026-11-01, as the side of a fence segment — rails and beams with see-through gaps cut by `bake_fence_alpha.py` — plus its emitter-rail top `face_energy_fence_top`), the monument masonry `ancient_brick` (its partner `rune_stone` is player-painted since #2631 — see above) with its eight biome recolours `ancient_brick_<palette>` (#3289 — made from it by the deterministic script `tools/ai-assets/recolour_biome_looks.py`, no model), the greenhouse farming pair (`flora_cropberry`, `hydro_tray`) plus the two further crops (`flora_cropgrain`, `flora_cropshroom`, #1204), the low-tech furniture batch (`bed`, `campfire`, `wood_crate`, `lantern`, `rug`, `flower_pot`), the placeable-block image fill-in (#868: `ladder`, `stairs`, `station_core`, `station_vendor`, `mission_board`, `station_container`), the factory trio (#1050: `machine_block`, `factory_pipe`, `factory_terminal`), the base `sentry_post` turret (#1214), the landscape-variety terrain set (#1647: `moss_stone`, `tar`, `bone`, `sandstone`, `scree`), the school-club wave-3 set (#1756: the scrap blocks `scrap_pile`/`scrap_metal`/`broken_machine`/`rusted_panel`, the gaming gear `gaming_pc`/`gaming_monitor`/`gaming_keyboard`/`gaming_mouse`, the Paul flower `paul_stem`/`paul_leaf`/`paul_petals`, and the flora `flora_sunblossom`/`flora_tulip`/`flora_hangkelp`), the cave flora of terrain generation 11 (`flora_cavecap`, `flora_glowmoss`, `flora_glowthread`, `flora_prismbloom`), the plantable `flora_sapling` (#1774), the giant tree pair (#1783: `giant_log`, `giant_leaves`), the NPC profession posts (2026-09: `clinic_post`, `shop_counter`, `arms_rack`, `sage_lectern`, `tamer_post`, `quarry_post`, `streamer_post`, `press_desk`) with the doctor's `stretcher`, the ship cabin's `crew_bunk` (#1942), Titas' `sulfur_stone`, the fruit of the fruit trees (#2038: `flora_fruit_round`, `flora_fruit_long`, `flora_fruit_grape`, `flora_fruit_banana`), the sandworm `thumper` (#2002), the Crystal Net's 24 device tiles (#2045/#2058/#2092: `crystal_conduit`, `crystal_switch`, `crystal_button`, `step_plate`, `proximity_sensor`, `daylight_sensor`, `storage_sensor`, `watcher`, `logic_block`, `timer_block`, `alarm_siren`, `chime`, `horn`, `melody_block`, `announcer`, `fabricator`, `caller`, `clone_tank`, `auto_drill_1`/`_2`/`_3`, `matter_sender`, `matter_receiver`, `device_eye` — the unlit lamp twins `*_off` have no tile of their own, the atlas darkens the lit one), Crystal Net 2's 17 tiles (#2270: `phase_block`, `phase_block_open`, `trapdoor`, `trapdoor_open`, `bridge_motor`, `bridge_deck`, `piston`, `piston_head`, `lift_motor`, `lift_stop`, `lift_platform`, `signal_display`, `dice_block`, `signal_sender`, `signal_receiver`, `environment_sensor`, `ship_sensor` — the `force_field_off`, `campfire_off` and `forge_off` twins have none, the atlas darkens the lit tile), Toxica-Maxima's tainted set (#2066/#2067: `tainted_soil`, `tainted_subsoil`, `tainted_stone`, `tainted_iron_ore`, `tainted_copper_ore`, `tainted_titanium_ore`, `tainted_diamond_ore`, `tainted_log` and the `decontaminator` station), Arena Nigra's `black_sand` (#2079), Sophie's Fifi plant (#2085: `fifi_stem`, `fifi_leaf`, `fifi_blossom`, `flora_fifi_berries`), the oil package's `oil` (#2106 — **not** AI-generated: a seeded procedural PIL script, recorded as hand-made in `tools/ai-assets/texture_provenance.json`) and its `drill_laser` machine (#2108), the gas giant's `gas` sea (#2112 — procedural like the oil, recorded the same way), the pumpkin pair (#3005, 2026-10-30: `flora_pumpkin` — a solid plant body the mesher recolours per cell — and the carved `pumpkin_lantern`), the festival decorations (#3024, 2026-10-30: `gift_box`, `paper_lantern`, `diya_lamp` and the flower billboard `flora_marigold`), the `transport_crate` with its lid `face_transport_crate_top` (#3098, 2026-11-01), the school club's wooden planks (#3181, 2026-11-04: `wood_planks`, `wood_planks_light`, `wood_planks_mahogany`), the lift gate pair (#3174, 2026-11-04: `lift_gate`, `lift_gate_open` — the side of a barrier segment like the energy fence, cut by `bake_fence_alpha.py --key`, sharing the fence's top tile), the monorail's `rail_pylon`, `rail_stop` and `rail_post` (#2113), the 33 face tiles that give the object blocks their own sides, tops and lids (#2124: the shared casings `face_tech_side`/`_top`, `face_crystal_side`/`_top`, `face_light_side`/`_top`, `face_wood_side`/`_top`, `face_plastic_side`/`_top`, `face_rust_side`/`_top`, `face_industrial_side`/`_top` and the bespoke `face_workbench_side`, `face_forge_side`, `face_forge_top`, `face_crate_top`, `face_wood_crate_top`, `face_radio_beacon_top`, `face_base_core_side`, `face_container_side`, `face_detoxifier_top`, `face_algae_tank_top`, `face_heal_tank_top`, `face_hydro_tray_side`, `face_gaming_pc_side`, `face_sage_lectern_side`, `face_sage_lectern_top`, `face_rail_pylon_top`, `face_alarm_siren_top`, `face_matter_sender_top`, `face_matter_receiver_top` — no blocks of their own, named by `faces[].tile` in `data/blocks.json`), and the Guardian machines'
`enemy_robot` circuit-plating tile, #1338, the bio lab front `bio_lab`, #2210, the derelict stations' guardian bay
`guardian_spawner`, #2635, the 59 flora looks of #2832 — textures, not blocks: `tree_leaves_look2`…`_look12`,
`pine_needles_look2`…`_look6`, `palm_frond_look2`…`_look6`, `giant_leaves_look2`…`_look6`, `flora_bush_look2`…`_look8`,
`flora_plant_look2`…`_look8`, `flora_grasstuft_look2`…`_look8`, `flora_fern_look2`…`_look6`, `flora_flower_look2`…`_look8`
— the twelve generation-28 species of #2833 (`flora_berrybush`, `flora_blossombush`, `flora_featherbush`,
`flora_droopbush`, `flora_needlebush`, `flora_frostberry`, `flora_clover`, `flora_daisy`, `flora_thistle`, `flora_herb`,
`flora_foxtail`, `flora_lupine`) and the twelve held-tool materials of #2836 (`held_metal`, `held_darkmetal`,
`held_wood`, `held_plastic`, `held_rubber`, `held_glass`, `held_energy`, `held_crystal`, `held_leather`, `held_stone`,
`held_bone`, `held_carbon`; 2026-10-19) and the 28 tree-variety tiles of #2850/#2851/#2853/#2855 (the leaf slots
`tree_leaves_b` and `tree_leaves_c`, the leaf pool `tree_leaves_look13`…`_look24`, the blossom crown `blossom_leaves` with
`blossom_leaves_look2`…`_look4`, the bark looks `wood_log_look2`…`_look6`, the pale bark `wood_log_b` with
`wood_log_b_look2`…`_look3`, the `saguaro` cactus and the lantern tree's `flora_lantern_fruit`; 2026-10-20) and the seven sapling kinds of #2977–#2980
(`flora_sapling_conifer`, `flora_sapling_fruit_round`, `flora_sapling_fruit_long`, `flora_sapling_fruit_grape`,
`flora_sapling_fruit_banana`, `flora_sapling_fifi`, `flora_sapling_mahogany`; 2026-10-27) and the buried G.D.S. ruins' set of #3343 (the still liquid `ressaw`, the
crystal-glass `ressaw_block` with its `ressaw_block_cracked` stage, `ressaw_crystal_ore`, `ressaw_conduit` and the fronts
of the three ruin props `gds_skull`, `gds_diving_helmet`, `gds_guardian_head`; 2026-11-07), and the Sounders story pack's
nine tiles (#3363, 2026-11-07: the `song_spindle` picture, `carved_obsidian`, `resonance_crystal`, `chime_moss` and the
singing plants `chime_reed`, `bell_bloom`, `bell_bloom_open`, `harp_vine`, `echo_flower` — side-view billboards on black,
cut by `bake_leaf_alpha.py`; the moss and the five plants recoloured into light green and light blue on 2026-11-08 by the
deterministic script `tools/ai-assets/recolour_soaniri.py`, #3423, no model), the landmarks' six decoration tiles (#3498, 2026-11-11:
`mine_track`, `mine_cart`, `dripstone`, `burger_bun`, `burger_patty`, `burger_cheese`), and the school club landmarks' six
building materials (#3483, 2026-11-12: `travertine`, `blackened_sandstone`, `verdigris_copper`, `burger_lettuce`,
`burger_tomato`, `burger_bun_sesame` — the tomato and the sesame bun made seamless afterwards by the deterministic
`tools/ai-assets/heal_seams.py`, no model), and the lost civilizations' fifteen tiles (#3644/#3645, 2026-11-14: the
Grand Technicians' `glyph_stone`, `glyph_stone_band`, `dark_sandstone`, `gt_eye`, the red fluid `gt_fluid` and their mural
`gt_mural_0` … `gt_mural_7` — one 1536x1024 picture, `gpt-image-1-mini` at medium quality, cut into 4 x 2 tiles by the
deterministic `tools/ai-assets/cut_mural.py` — and the Labyrinth Builders' `maze_stone`, `maze_stone_carved`), and the four
tiles of the sky-lights and the other side (#3912, 2026-11-21: the relay console's front `sps_console`, the capsule tank
cell `capsule_tank` with its opened twin `capsule_tank_open` — the sealed tile with its window taken out and its lamp
switched off by the deterministic `tools/ai-assets/open_capsule_tank.py`, no model — and the other side's `sound_block`,
turned into pure greys by a post-process step of `gen_textures.py`), and the four tiles of the SPS headquarters (#3986,
2026-11-24: the ancient server rack's front `server_rack` and its still-blinking twin `server_rack_lit`, the `cable_tray`
and the dead `core_pillar`), and the fronts of the city services' five machines (#4199, 2026-12-03: `vending_machine`,
`return_machine`, `poster_machine`, `arcade_machine`, `parcel_station` — made with `gpt-image-2.6-sunburst`, the model
`gen_textures.py` uses since `gpt-image-1-mini` was retired), and the fronts of the city buildings' two machines (#4221,
2026-12-04, the same model, one take each: the Blocks Restaurant's `order_kiosk` and the tuning garage's
`tuning_console`), and the pictures of the four furniture lamps (#4339, 2026-12-11, the same model, one take each:
`table_lamp`, `floor_lamp`, `ceiling_lamp`, `wall_lamp` — their unlit `*_off` twins have none, the atlas darkens the lit
tile), and the pictures of the kitchen, bath and wardrobe blocks (#4340, 2026-12-11, the same model, one take each:
`stove`, `fridge`, `wardrobe`, `toilet`, `sink`, `bathtub`), and the pictures of the three modern lamps and the light switch
(#4586/#4587, 2026-12-23, the same model, one take each: `neon_tube`, `light_panel`, `ring_lamp`, `light_switch`), and the alien slime of the giant wrecks (#4445, 2026-12-18, the
same model, one take: `alien_slime` — the five failing wreck lamps `*_flicker` of #4444 have no picture, the atlas darkens
the lit tile)) are
**AI-generated** with the same **OpenAI** image API (`gpt-image-1-mini`, 64px pixel-art tiles — see
`tools/ai-assets/gen_textures.py`, bundled as raw bytes by `bundle_textures.py`), loaded into the
block atlas at runtime via `Texture2D.LoadRawTextureData`; same OpenAI usage terms.

**Surface forms:** `client/SurfaceForms/form_*.bytes` (ten raw 512 x 512 height pictures of ground, rock, bark and wood, read
by the desktop client on Medium and High for the relief up close). Nine — `sand`, `earth`, `rock`, `layered_rock`,
`coarse_rock`, `snow`, `ice`, `bark`, `wood` — are **AI-generated** from text with the **OpenAI** image API
(`gpt-image-2.6-sunburst`, quality medium, 2026-12-25, one take each, prompts in
`tools/ai-assets/surface_forms/gen_surface_forms.py`) and then made to wrap, denoised and levelled by
`build_surface_forms.py`; same OpenAI usage terms. `form_crystal` is **calculated by that script**, no model call.

**Codex circuit diagrams:** `data/wiki/img/circuit_*.png` (#2259) are composed by `tools/wiki/gen_circuit_diagrams.py`
(Pillow) from the AI-generated item icons above plus drawn grid, wire, lamp and door shapes; same OpenAI usage terms
for the icon parts.

**Avatar/creature textures:** `client/Assets/Resources/textures/avatar_*.bytes` (suit/armor/visor/skin, plus the titanium plates `avatar_armor_titan` and the glider fabric `avatar_glider`, #2294/#2296;
the seams of the clothes, `avatar_cloth_body` and `avatar_cloth_arm`, are drawn by `tools/ai-assets/draw_avatar_cloth.py`, no model call, #4777)
and `creature_*.bytes` (the hide tiles: scales/fur/chitin/hide/slime/feathers/spots/stripes/warty/plated/finned/tentacled,
the skin-variety set mossy/crystalline/metallic/banded/shaggy/spined/mottled/iridescent/barkskin/veined, the school-club
flowerling's `creature_petal`, #1760, the bipeds' smooth `creature_skin`, #2083, the sky giant's and leviathan's
`creature_slick`, #2829, and the hide-variety wave of #2831: finefeathers/down/wool/leather/quilted/fungal/barkmoss/
coarsescales/finescales/lizard/bristles/crystalveins/cracked/honeycomb/ridged/velvet/snake/roughbark/pebbled/knobbly/
coralskin/wrinkled/featherscales/lichen) are **AI-generated** with OpenAI `gpt-image-1-mini` via
`tools/ai-assets/gen_creatures.py` (the avatar tiles via `gen_avatar.py`) — grayscale tileable 64px tiles that the
avatar/creatures tint by colour; same OpenAI usage terms. 17 of the hide tiles had their wrap-around seams healed by
`tools/ai-assets/heal_seams.py` (#2860) — still the same AI-generated assets, not new ones. The 16 coat pattern masks
`creature_pattern_*` (#2863: giraffe/dalmatian/pinto/cheetah/jaguar/tabby/brindle/okapi/ladybird/poisonfrog/
salamander/eyespots/tortoise/diamondback/chevrons/lengthwise — two-tone generations thresholded into binary masks) and
the 5 horn tiles `creature_horn_*` (#2867: ridged/grain/spiral/crystal/bark, grayscale) are **AI-generated** the same
way via `tools/ai-assets/gen_coat_tiles.py`; same OpenAI usage terms. The eight original coat patterns of #2830 are not
assets: they are drawn in code (`src/BlocksBeyondTheStars.Client.Core/Creatures/CoatMasks.cs`).

**UI font:**

- `client/Assets/Resources/fonts/Rajdhani-Medium.ttf` — Rajdhani, by Indian Type Foundry —
  SIL Open Font License 1.1 (bundled as `Rajdhani-OFL.txt` next to the font) —
  https://fonts.google.com/specimen/Rajdhani. The same file, with the same licence text next to it, ships with the browser
  loading page (`client/Assets/WebGLTemplates/BlocksBeyondTheStars/TemplateData/`, #3706).
- `client/Assets/Resources/fonts/NotoSans-Medium.ttf` and `NotoSansJP-/KR-/SC-Medium.otf` — Noto Sans and
  Noto Sans CJK (the fallbacks for Cyrillic/Greek and the CJK locales), by the Noto Project Authors — SIL Open Font
  License 1.1 (bundled as `NotoSans-OFL.txt` / `NotoSansCJK-OFL.txt` next to the fonts) — https://notofonts.github.io
- `client/Assets/Resources/fonts/NotoSansSymbols2-Subset.ttf` — a subset of Noto Sans Symbols 2 (Regular), by the
  Noto Project Authors — SIL Open Font License 1.1 (bundled as `NotoSansSymbols2-OFL.txt` next to the font; no
  Reserved Font Name) — https://github.com/notofonts/symbols. It carries only the weather glyphs, the small
  arrows (◀ ▶ ▼ ► ◄) and the radio-call ☎ Rajdhani lacks (#2571) and is a fallback for the HUD and the menus. Made
  from the Google Fonts copy with fontTools: `pyftsubset NotoSansSymbols2-Regular.ttf
  --unicodes=U+2600-2602,U+2605,U+260E,U+2623,U+26A1,U+2744,U+274B,U+25B2,U+25B6,U+25BA,U+25BC,U+25C0,U+25C4
  --output-file=NotoSansSymbols2-Subset.ttf --name-IDs='*' --name-languages='*' --no-hinting --layout-features=''
  --notdef-outline` — add a code point there to give a new weather glyph a shape. The Xbox pad's Menu and View symbols
  (☰ U+2630, ⧉ U+29C9, #4566) are not Noto's: the project draws them into the subset with `tools/add_pad_glyphs.py`, which
  has to run again after a rebuild.

**Planet maps** (`data/maps/*.bbmap`, #3978) — derived by `tools/planet_maps` (resampled and classified); the raw data
is never bundled. Sources (public domain unless noted):

- `data/maps/earth.bbmap` (elevation) — ETOPO1 1 Arc-Minute Global Relief Model, ice surface — NOAA (U.S. Government
  work) — public domain — Amante, C. and B.W. Eakins, 2009, NOAA Technical Memorandum NESDIS NGDC-24,
  doi:10.7289/V5C8276M — read through NOAA CoastWatch ERDDAP (`etopo180`).
- `data/maps/earth.bbmap` (biome classes) — Present and future Köppen–Geiger climate classification maps at 1-km
  resolution, V1, present-day map at 0.0833° — **CC BY 4.0** (https://creativecommons.org/licenses/by/4.0/) — Beck,
  H.E., N.E. Zimmermann, T.R. McVicar, N. Vergopolan, A. Berg, E.F. Wood, 2018, Scientific Data 5:180214,
  doi:10.1038/sdata.2018.214 — data doi:10.6084/m9.figshare.6396959. Changed: resampled to 2048 × 1024 by area share
  and regrouped into the game's eight biome classes.
- `data/maps/earth.bbmap` (biome refinement: forest, open tundra, glaciers) — Natural Earth I, land cover (`NE1_LR_LC`)
  — public domain — made with Natural Earth, https://www.naturalearthdata.com.
- `data/maps/moon.bbmap` — LRO LOLA Gridded Data Record `LDEM_4` — NASA Planetary Data System, Geosciences Node —
  public domain — https://pds-geosciences.wustl.edu.
- `data/maps/mars.bbmap` — MGS MOLA Mission Experiment Gridded Data Record `MEGT90N000CB` — NASA Planetary Data System,
  Geosciences Node — public domain — https://pds-geosciences.wustl.edu.
- `data/maps/venus.bbmap` — Venus Magellan Global Topography 4641m (v2) — NASA / USGS Astrogeology Science Center —
  public domain — originators P.G. Ford, G.H. Pettengill, F. Liu, J. Quigley; Ford, P.G. and G.H. Pettengill, 1992,
  J. Geophys. Res. 97, 13103–13114, doi:10.1029/92JE01085 — https://astrogeology.usgs.gov.
- `data/maps/mercury.bbmap` — Mercury MESSENGER Global DEM 665m (v2) — NASA / USGS Astrogeology Science Center — public
  domain — Becker, K.J. et al., 2016, First Global Digital Elevation Model of Mercury, LPSC 47, abstract 2959 —
  https://astrogeology.usgs.gov.

**No third-party models** are bundled — the rest of the visuals remain runtime-generated
(vertex/atlas block colours, code-built avatars + logo, procedural UI panels). See
`docs/developer/CLIENT_SHELL_AND_ASSETS.md` for the placeholder strategy and asset folder layout.

When real assets are added, list each here as:

```
- <asset path> — <source/author> — <licence> — <link>
```

Only **permissive** licences (e.g. CC0, CC-BY with attribution, OFL for fonts) are accepted.
Copyleft (e.g. CC-BY-SA for code-coupled assets) and non-commercial (CC-*-NC) assets are
**not** bundled. Note this stays deliberately permissive even though the project code is now
AGPL-3.0: every bundled asset and library must remain permissive or owned so the founders can
also ship the closed-platform (console) build — see the licensing note in
[CONTRIBUTING.md](CONTRIBUTING.md).

## Third-party libraries

Server / shared (.NET, via NuGet — see each project's `.csproj` for exact versions):

- **LiteNetLib** — MIT — reliable UDP transport (`BlocksBeyondTheStars.Networking`).
- **MessagePack-CSharp** — MIT — network serialization (`NetCodec`).
- **Microsoft.Data.Sqlite** — MIT — SQLite persistence (`BlocksBeyondTheStars.Persistence`).
- **System.Text.Json** — MIT — config/definition/locale serialization.
- **xUnit** — Apache-2.0 — test framework (test project only, not shipped).

Client (Unity, bundled in `client/Assets/Plugins` — vendored by `scripts/sync-velopack-libs.ps1`):

- **Velopack** — MIT — in-app installer/auto-update runtime (`ClientUpdater`); the `vpk` CLI
  (also MIT) builds the Setup.exe + update feed in `scripts/publish-client-installer.ps1`.
- **Newtonsoft.Json** — MIT — pulled in as a Velopack runtime dependency (client only).
- **.NET BCL polyfills** — MIT (.NET Foundation) — the `System.*` and `Microsoft.Bcl.*` support
  DLLs alongside the libraries above (e.g. `System.Memory`, `System.Buffers`,
  `System.Text.Json`, `System.Runtime.CompilerServices.Unsafe`, `Microsoft.Bcl.AsyncInterfaces`),
  shipped so the netstandard2.1 libs run under the Unity Mono runtime.

Client (Unity, UPM packages compiled into / shipped with the player — see `client/Packages/manifest.json`):

- **UniTask** — MIT — Cysharp — zero-allocation async/await for Unity (`com.cysharp.unitask`).
  https://github.com/Cysharp/UniTask
- **Concentus** — BSD-3-Clause (© Xiph.Org Foundation, Skype Ltd., Microsoft, Jean-Marc Valin,
  Logan Stromberg and others; a pure-C# port of the Opus codec) — the **live voice-chat** codec, shipped
  in the standard build (the `BBS_VOICE` define is on by default). Pulled in as a `Client.Core` NuGet
  reference and vendored into `client/Assets/Plugins` by `scripts/sync-client-libs.ps1`. Players can turn
  voice off in Settings. See `docs/developer/VOICE_CHAT.md`. https://github.com/lostromb/concentus

The Unity client additionally uses the Unity engine and its first-party packages (URP, Burst,
Collections, Mathematics, ShaderGraph, TextMeshPro, the test framework, etc.) under the Unity
Companion / Unity software licence; the engine runtime is redistributed as part of any Unity
player, the editor-only packages are not.

## Shipped with the build

The Windows installer (`scripts/publish-client-installer.ps1`) copies this `NOTICES.md` (as
`THIRD-PARTY-NOTICES.txt`) and the project `LICENSE` (as `LICENSE.txt`) into the player folder
before packing, so every distribution — Setup.exe, the portable zip **and** the MSI — carries the
full attribution. The in-game
**Credits** screen also names the key third-party software and points players at these files.
