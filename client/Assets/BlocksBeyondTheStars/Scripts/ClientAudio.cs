// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The game's audio router (M26). Loads the bundled SFX from <c>Resources/audio</c> and plays
    /// them on gameplay events; falls back to a few code-synth tones where no recording exists
    /// (craft / reject / scan). Other components reach it through the static <see cref="Instance"/>
    /// — <see cref="Cue"/> for 2D one-shots, <see cref="At"/> for 3D positional sounds (creatures),
    /// <see cref="SetAmbience"/> for the looping weather bed (heard through a roof, #2805), with a night layer over it
    /// after dusk (#2825, <see cref="NightAmbience"/>). Respects master/SFX volumes from
    /// <see cref="ClientSettings"/>. Recorded SFX are ElevenLabs-generated (see NOTICES / SOUND_DESIGN).
    /// </summary>
    public sealed partial class ClientAudio : MonoBehaviour
    {
        public GameBootstrap Game;
        public ClientSettings Settings;

        /// <summary>Set in Awake so any component can play a cue without a wired reference.</summary>
        public static ClientAudio Instance { get; private set; }

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private AudioSource _src;       // 2D one-shots
        private MuffledBed _bed;        // looping weather/biome/cave bed — heard through a roof since #2805
        private MuffledBed _night;      // the night layer on top of it (#2825)
        private AudioSource _hum;       // looping ship interior hum (procedural)
        private AudioSource _fluid;     // looping lava/water bed when near a fluid
        private AudioSource _drill;     // looping drill while mining
        private AudioSource _jet;       // looping jetpack thrust while firing
        private AudioSource _glide;     // looping wind past the glider's wings while gliding (#2296)
        private AudioSource _speeder;   // looping hover-speeder engine while driving
        private AudioSource _boat;      // looping outboard-motor putter while driving a boat (#1215)

        // Underwater muffle: a low-pass on this GameObject filters every source on it — and ClientMusic lives
        // on the same object, so the music ducks too. Engages when the player's head is inside a fluid block.
        private const float UnderwaterCutoff = 680f;   // Hz — heavily muffled while submerged
        private const float OpenCutoff = 22000f;        // Hz — effectively off above water
        private AudioLowPassFilter _lowpass;
        private bool _submerged;                        // true while the head is in water/lava (for 3D one-shots)

        /// <summary>True while the player's head is inside water/lava — the music director reads this to
        /// muffle background music underwater the same way SFX are muffled here.</summary>
        public bool Submerged => _submerged;

        private AudioClip _ok, _err, _blip; // procedural fallbacks (no recorded equivalent)

        private bool _subscribed;
        private float _lastHull = -1f, _lastShield = -1f;
        private readonly PainCries _pain = new PainCries();
        private string _ambienceId = string.Empty;
        private string _envBedId = "wind_light"; // last weather/biome bed; cave bed overrides it underground
        private string _fluidId = string.Empty;
        private float _fluidGain = FluidBedLevel; // the fluid bed's share of the SFX level (a campfire is quieter, #2806)
        private float _fluidScanTimer;
        private float _caveScanTimer;
        private float _drillRefresh = -10f;
        private float _jetRefresh = -10f;
        private float _glideRefresh = -10f;
        private float _speederRefresh = -10f;
        private float _speederIntensity;
        private bool _speederBoost;
        private bool _speederIsBoat;    // which vehicle loop SpeederTick feeds: the speeder's or the boat's
        private float _thunderTimer;

        // #900: sound travels slower than light — a strike schedules its rumble instead of playing it at once.
        private string _pendingThunder;
        private float _thunderDelay;
        private readonly System.Random _rng = new System.Random();

        // #2495: ambience ducking under a cutscene — the director sets the level per scene (CutsceneRules.AmbienceDuck: a card
        // 0.7, a staged scene 0.4) and 1 again at its end; the factor eases there (DuckFadeSeconds for the whole range) and
        // scales only the ambience beds (weather/biome/cave bed, water/lava/fire bed, the ship's hum) and thunder. Cues,
        // player-action loops, creatures, the narrator's voice and the music keep their level.
        private const float DuckFadeSeconds = 1f;
        private float _duck = 1f;
        private float _duckTarget = 1f;

        // #2805: thunder heard through a roof rolls in muffled at this share of its open-air level.
        private const float ThunderRoofLevel = 0.5f;

        // The fluid bed's level (water/lava/fire/fence), and a lit campfire's — a little quieter than a spreading fire (#2806).
        private const float FluidBedLevel = 0.4f;
        private const float CampfireLevel = 0.28f;

        // The two quietest block beds, under the campfire's level: a beehive's buzz (#4271) and a fan's hum (#4269).
        private const string HiveBuzzClip = "hive_buzz";
        private const string FanHumClip = "fan_hum";
        private const float HiveBuzzLevel = 0.2f;
        private const float FanHumLevel = 0.16f;

        private const string CaveBed = "amb_cave";

        // #2825: the night layer — see NightAmbience for what plays where. It sits under the day bed (which eases to
        // NightDayBedLevel while a night loop plays), re-reads the surroundings every HabitatScanSeconds at night only, and
        // changes its loop only after NightPickConfirmScans scans in a row agree.
        private const float NightLayerLevel = 0.2f;
        private const float NightDayBedLevel = 0.7f;
        private const float NightFadePerSecond = 0.1f;
        private const float HabitatScanSeconds = 2f;
        private const int HabitatReach = 12;
        private const int NightPickConfirmScans = 3;
        private string _nightPick = NightAmbience.None;
        private string _nightBiome;
        private string _nightCandidate;
        private int _nightPending;
        private float _habitatScanTimer;

        private void Awake()
        {
            Instance = this;

            foreach (var clip in Resources.LoadAll<AudioClip>("audio"))
            {
                _clips[clip.name] = clip;
                _bundled.Add(clip); // #3580: only file clips can drop their decoded data and decode again
            }

            // Fill any cue that has no bundled recording with a code-synthesized version, so the whole
            // game is audible even with no recorded assets (recordings, when present, take priority).
            foreach (var id in ProceduralAudio.KnownIds.Concat(ProceduralAudio.CrystalIds).Concat(ProceduralAudio.NoteIds).Concat(ProceduralAudio.BioIds).Concat(ProceduralAudio.TargetIds).Concat(ProceduralAudio.GloveIds).Concat(ProceduralAudio.RopeIds))
            {
                if (!_clips.ContainsKey(id))
                {
                    var c = ProceduralAudio.Generate(id);
                    if (c != null)
                    {
                        _clips[id] = c;
                    }
                }
            }

            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 0f;

            // The bed and the night layer live on their own child objects, each with its own low-pass (#2805/#2825): a filter
            // here would muffle every source on this object.
            _bed = new MuffledBed(transform, "ambience_bed");
            _night = new MuffledBed(transform, "night_bed");

            _hum = gameObject.AddComponent<AudioSource>();
            _hum.playOnAwake = true;
            _hum.loop = true;
            _hum.spatialBlend = 0f;
            _hum.clip = Hum();
            _hum.volume = 0f;
            _hum.Play();

            _fluid = gameObject.AddComponent<AudioSource>();
            _fluid.playOnAwake = false;
            _fluid.loop = true;
            _fluid.spatialBlend = 0f;
            _fluid.volume = 0f;

            _drill = gameObject.AddComponent<AudioSource>();
            _drill.playOnAwake = false;
            _drill.loop = true;
            _drill.spatialBlend = 0f;
            _drill.volume = 0f;
            if (_clips.TryGetValue("drill_loop", out var drillClip))
            {
                _drill.clip = drillClip;
                _drill.Play();
            }

            _jet = gameObject.AddComponent<AudioSource>();
            _jet.playOnAwake = false;
            _jet.loop = true;
            _jet.spatialBlend = 0f;
            _jet.volume = 0f;
            _jet.clip = _clips.TryGetValue("jetpack_loop", out var jetClip) ? jetClip : JetClip();
            _jet.Play();

            // #2296: the glider's wind — a recorded seamless loop; without it the glide is simply quiet.
            _glide = gameObject.AddComponent<AudioSource>();
            _glide.playOnAwake = false;
            _glide.loop = true;
            _glide.spatialBlend = 0f;
            _glide.volume = 0f;
            if (_clips.TryGetValue("glider_wind", out var glideClip))
            {
                _glide.clip = glideClip;
                _glide.Play();
            }

            // #2322: the energy rope's winch — a recorded seamless loop (a synthesised hum stands in without it).
            _rope = gameObject.AddComponent<AudioSource>();
            _rope.playOnAwake = false;
            _rope.loop = true;
            _rope.spatialBlend = 0f;
            _rope.volume = 0f;
            if (_clips.TryGetValue("rope_reel", out var ropeClip))
            {
                _rope.clip = ropeClip;
                _rope.Play();
            }

            _speeder = gameObject.AddComponent<AudioSource>();
            _speeder.playOnAwake = false;
            _speeder.loop = true;
            _speeder.spatialBlend = 0f;
            _speeder.volume = 0f;
            _speeder.clip = _clips.TryGetValue("vehicle_engine_loop", out var spClip) ? spClip
                : (_clips.TryGetValue("jetpack_loop", out var jc2) ? jc2 : JetClip()); // recorded engine, else a rumble
            _speeder.Play();

            // Boat (#1215): the recorded outboard putter, else the speeder's loop pitched down in Update.
            _boat = gameObject.AddComponent<AudioSource>();
            _boat.playOnAwake = false;
            _boat.loop = true;
            _boat.spatialBlend = 0f;
            _boat.volume = 0f;
            _boat.clip = _clips.TryGetValue("boat_engine_loop", out var boatClip) ? boatClip : _speeder.clip;
            _boat.Play();

            _ok = Recorded("ui_confirm") ?? Tone(660f, 0.12f, 0.4f); // the recorded UI set, else the old tones
            _err = Recorded("ui_error") ?? Tone(110f, 0.20f, 0.5f);
            _blip = Tone(900f, 0.06f, 0.35f);

            _lowpass = gameObject.AddComponent<AudioLowPassFilter>();
            _lowpass.cutoffFrequency = OpenCutoff; // starts open (above water)
            _lowpass.lowpassResonanceQ = 1f;
        }

        private void Update()
        {
            TickNoteSequences(); // #3345: the beat of the server's melodies (rune words, puzzle prompts)
            if (!_subscribed && Game?.Network != null)
            {
                var n = Game.Network;
                Game.BlockChangeApplied += OnBlockApplied; // old→new transition, not the raw message (#655)
                n.CraftCompleted += m =>
                {
                    // A station with its own recorded craft sound (the algae tank's bubbles, the decontaminator's rinse, #3238)
                    // plays it instead of the generic confirm beep.
                    string stationCue = m.Success && Game.Content?.GetRecipe(m.RecipeKey) is { } recipe ? StationCraftCue(recipe.Station) : null;
                    if (stationCue != null)
                    {
                        Cue(stationCue);
                        return;
                    }

                    Play2D(m.Success ? _ok : _err);
                };
                n.ActionRejected += _ => Play2D(_err);
                n.ScanResultReceived += _ => Play2D(_blip);
                n.ShipCombatStatusChanged += OnShip;
                n.PlayerStateUpdated += OnPlayerHealth;
                // #2151: the destruction sound is played by the flight view, which still knows WHAT was destroyed
                // (an asteroid breaks, a ship explodes) — every SpaceEntityDestroyed used to crunch like rock.
                n.SpaceClosed += m => { if (m.ShipDisabled) Cue("space_death"); };
                n.WorldEnvironmentReceived += OnEnvironment;
                n.StationBoardedReceived += _ => Cue("station_board");
                Game.HyperjumpStarted += () => Cue("hyperspace_jump");
                n.WorldResetReceived += OnPlaceReset; // #3580: a move to another place releases long decoded clips (browser)
                _subscribed = true;
            }

            TickAudioRelease(Time.unscaledDeltaTime); // #3580
            float sfx = SfxVol();
            _duck = Mathf.MoveTowards(_duck, _duckTarget, Time.deltaTime / DuckFadeSeconds);
            float bed = sfx * _duck * AmbienceVol(); // #2495: the ambience beds' level (ducked under a cutscene)
            TickMix(bed, _ambienceId); // #3241 vacuum + suit tone, #3247 rain on the hull

            // Ship interior hum swells while aboard, fades out on foot.
            if (_hum != null)
            {
                float target = (Game != null && Game.Aboard && !ShipHumOverride) ? bed * 0.45f : 0f;
                _hum.volume = Mathf.MoveTowards(_hum.volume, target, Time.deltaTime * 0.6f);
            }

            // Where the planet's weather and nights can be heard: on its surface (not in space, the flight view or on a
            // station), through a roof when the sky is covered (#2805: the ship, a house, a cave).
            bool onPlanet = OnPlanet();
            bool roofed = onPlanet && !Game.ExposedToSky;
            float night = onPlanet ? NightAmbience.NightLevel(Game.LocalTimeOfDay) : 0f;
            bool weatherBed = IsWeatherBed(_ambienceId);

            // Weather bed fades to a level scaled by weather intensity. #2805: under any roof a weather bed keeps playing at
            // about a third, muffled — rain on the hull instead of the silence it used to fall to. Away from the planet's sky
            // altogether it still falls silent. The biome and cave beds are left as they are; a biome bed eases down a little
            // while a night loop plays over it (#2825).
            if (_bed != null && _bed.Clip != null)
            {
                // The smoothed intensity (#900), so a bed swells and fades with the episode instead of
                // jumping at every 5 s broadcast.
                float intensity = Game != null ? Game.WeatherIntensity : (Game?.Environment?.Intensity ?? 0.4f);
                float target = bed * Mathf.Clamp(0.2f + 0.45f * intensity, 0.18f, 0.6f) * BedShare(_ambienceId);
                if (weatherBed && Game != null && !Game.ExposedToSky && !onPlanet)
                {
                    target = 0f;
                }
                else if (!weatherBed && _ambienceId != CaveBed && _nightPick.Length > 0)
                {
                    target *= Mathf.Lerp(1f, NightDayBedLevel, night);
                }

                _bed.Tick(target, 0.8f, weatherBed && roofed, _submerged, Time.deltaTime);
            }

            // Occasional thunder during a rain thunderstorm — and in an acid one (#2063/#2064). #2805: under a roof it rolls
            // in muffled and softer instead of not at all.
            if (onPlanet && Game.Environment.Weather is "storm" or "toxic_storm"
                && Game.Environment.Precipitation is "rain" or "drizzle" or "acid")
            {
                _thunderTimer -= Time.deltaTime;
                if (_thunderTimer <= 0f)
                {
                    _thunderTimer = 8f + (float)_rng.NextDouble() * 12f;
                    // #900: the strike is seen before it is heard. A random "distance" delays the rumble by
                    // up to ~6 s and picks the matching take — close cracks arrive almost at once, distant
                    // ones roll in late and low.
                    float distance = (float)_rng.NextDouble();
                    _thunderDelay = 0.1f + distance * 5.8f;
                    _pendingThunder = distance < 0.25f ? "thunder_2" : distance < 0.7f ? "thunder_1" : "thunder_3";
                    Preload(_pendingThunder); // the muffled take is baked from the samples, which must be loaded by then
                }
            }

            if (_pendingThunder != null)
            {
                _thunderDelay -= Time.deltaTime;
                if (_thunderDelay <= 0f)
                {
                    // weather: ducked with the beds (#2495); through a roof muffled and softer (#2805)
                    if (roofed)
                    {
                        CueThroughRoof(_pendingThunder, _duck * ThunderRoofLevel);
                    }
                    else
                    {
                        Cue(_pendingThunder, _duck);
                    }

                    _pendingThunder = null;
                }
            }

            // Drill loop while mining (PlayerController calls DrillTick each frame it drills).
            if (_drill != null && _drill.clip != null)
            {
                bool on = Time.time - _drillRefresh < 0.15f;
                _drill.volume = Mathf.MoveTowards(_drill.volume, on ? sfx * 0.4f : 0f, Time.deltaTime * 4f);
            }

            // Jetpack thrust loop while firing (PlayerController calls JetTick each frame it thrusts).
            if (_jet != null && _jet.clip != null)
            {
                bool on = Time.time - _jetRefresh < 0.15f;
                _jet.volume = Mathf.MoveTowards(_jet.volume, on ? sfx * 0.5f : 0f, Time.deltaTime * 5f);
            }

            // Glider wind loop while gliding (PlayerController calls GlideTick each frame it glides). Levelled like every bed
            // since #3237 (it was mastered ~20 dB quiet and played at 0.95); a slower fade than the jet — the wind swells.
            if (_glide != null && _glide.clip != null)
            {
                bool on = Time.time - _glideRefresh < 0.15f;
                _glide.volume = Mathf.MoveTowards(_glide.volume, on ? sfx * 0.45f : 0f, Time.deltaTime * 2.5f);
            }

            // The rope's winch while it reels (PlayerController calls RopeTick each frame of a pull, #2322).
            if (_rope != null && _rope.clip != null)
            {
                bool on = Time.time - _ropeRefresh < 0.15f;
                _rope.volume = Mathf.MoveTowards(_rope.volume, on ? sfx * 0.6f : 0f, Time.deltaTime * 4f);
            }

            // Hover-speeder engine loop while driving (PlayerController calls SpeederTick each frame). Volume +
            // pitch track the throttle; boost lifts the pitch.
            if (_speeder != null && _speeder.clip != null)
            {
                bool on = Time.time - _speederRefresh < 0.15f && !_speederIsBoat;
                _speeder.volume = Mathf.MoveTowards(_speeder.volume, on ? sfx * (0.34f + 0.30f * _speederIntensity) : 0f, Time.deltaTime * 6f);
                float targetPitch = on ? (0.78f + 0.5f * _speederIntensity) * (_speederBoost ? 1.18f : 1f) : 0.78f;
                _speeder.pitch = Mathf.MoveTowards(_speeder.pitch, targetPitch, Time.deltaTime * 2.5f);
            }

            // Boat loop (#1215): same throttle feed, a gentler volume/pitch curve — a putter, not a turbine.
            if (_boat != null && _boat.clip != null)
            {
                bool on = Time.time - _speederRefresh < 0.15f && _speederIsBoat;
                _boat.volume = Mathf.MoveTowards(_boat.volume, on ? sfx * (0.28f + 0.26f * _speederIntensity) : 0f, Time.deltaTime * 5f);
                float targetPitch = on ? (0.92f + 0.3f * _speederIntensity) * (_speederBoost ? 1.1f : 1f) : 0.92f;
                _boat.pitch = Mathf.MoveTowards(_boat.pitch, targetPitch, Time.deltaTime * 2f);
            }

            // Underwater muffle: sweep the low-pass toward a heavy cut while the head is submerged, back to
            // open above water. Sampled per frame (one block lookup) so a quick dunk responds promptly.
            if (_lowpass != null)
            {
                _submerged = HeadInFluid();
                float target = _submerged ? UnderwaterCutoff : OpenCutoff;
                _lowpass.cutoffFrequency = Mathf.MoveTowards(_lowpass.cutoffFrequency, target, Time.deltaTime * 45000f);
            }

            // Lava/water ambience when near a fluid (throttled block scan around the player).
            _fluidScanTimer -= Time.deltaTime;
            if (_fluidScanTimer <= 0f)
            {
                _fluidScanTimer = 0.5f;
                UpdateFluidAmbience();
            }

            // Swap to the cave bed when the player ducks underground, back to the sky bed when they surface
            // (item 21 — cave echo). Throttled; the underground test is cheap (a sky-exposure flag).
            _caveScanTimer -= Time.deltaTime;
            if (_caveScanTimer <= 0f)
            {
                _caveScanTimer = 0.5f;
                RefreshAmbience();
            }

            if (_fluid != null && _fluid.clip != null)
            {
                _fluid.volume = Mathf.MoveTowards(_fluid.volume, _fluidId.Length == 0 ? 0f : bed * _fluidGain, Time.deltaTime * 0.8f);
            }

            // #2825: the night layer — crickets, frogs, a night wind, a hum or chimes, picked from what this world and spot
            // have (NightAmbience). In at dusk, out at dawn; only while no weather bed plays (rain and storms take over);
            // through a roof like the weather bed. A loop change fades the old one out before the new one fades in.
            _habitatScanTimer -= Time.deltaTime;
            if (_habitatScanTimer <= 0f)
            {
                _habitatScanTimer = HabitatScanSeconds;
                if (night > 0f)
                {
                    UpdateNightPick();
                }
            }

            if (_night != null)
            {
                var want = _nightPick.Length > 0 && _clips.TryGetValue(_nightPick, out var nightClip) ? nightClip : null;
                if (_night.Clip != want && _night.Level <= 0f)
                {
                    _night.SetClip(want);
                }

                bool sounding = want != null && _night.Clip == want && onPlanet && !weatherBed;
                _night.Tick(sounding ? bed * NightLayerLevel * night : 0f, NightFadePerSecond, roofed, _submerged, Time.deltaTime);
            }
        }

        /// <summary>#2805/#2825: the player is on a planet's surface world, where its weather and its nights are heard — not
        /// in space, in the flight view, on a spacewalk, above the atmosphere line or aboard a station.</summary>
        private bool OnPlanet()
            => Game != null && Game.Environment != null && !Game.InSpace && !Game.SpaceViewActive && !Game.InEva
               && !Game.OnFootInSpace && string.IsNullOrEmpty(Game.StationName);

        /// <summary>The beds that ARE the weather (not the planet's own biome bed): rain, storm, wind, sand, ash, the events.</summary>
        private static bool IsWeatherBed(string id)
            => id is "rain_loop" or "storm_loop" or "sandstorm_loop" or "ash_loop"
                or "wind_strong" or "gale_loop" or "blizzard_loop" or "drizzle_loop" or "acid_hiss"
                or "ion_crackle" or "spore_amb" or "meteor_streak" or "toxic_storm_loop";

        /// <summary>#2825: re-reads the night loop from the world's data and a sparse scan of the surroundings. While a loop is
        /// audible a change waits for <see cref="NightPickConfirmScans"/> scans in a row (~6 s) — walking along a forest edge
        /// or past a pond must not flip the layer back and forth; the first pick of a night is taken at once.</summary>
        private void UpdateNightPick()
        {
            string pick = NightAmbience.None;
            if (OnPlanet() && Game.World != null && Game.Content != null)
            {
                var planet = Game.Content.GetPlanet(Game.Environment.Biome ?? string.Empty);
                pick = NightAmbience.Pick(planet, Game.Environment, ScanSurroundings());
            }

            if (pick == _nightPick)
            {
                _nightCandidate = null;
                _nightPending = 0;
                return;
            }

            if (_night != null && _night.Level > 0f)
            {
                if (pick != _nightCandidate)
                {
                    _nightCandidate = pick;
                    _nightPending = 1;
                    return;
                }

                if (++_nightPending < NightPickConfirmScans)
                {
                    return;
                }
            }

            _nightPick = pick;
            _nightCandidate = null;
            _nightPending = 0;
        }

        /// <summary>#2825: what grows and flows around the player — every second cell of a 25 × 9 × 25 block box (845 reads,
        /// every <see cref="HabitatScanSeconds"/> and only at night).</summary>
        private NightAmbience.Surroundings ScanSurroundings()
        {
            var p = Game.PlayerPosition;
            int px = Mathf.FloorToInt(p.x), py = Mathf.FloorToInt(p.y), pz = Mathf.FloorToInt(p.z);
            int vegetation = 0;
            bool water = false, lava = false;
            for (int dx = -HabitatReach; dx <= HabitatReach; dx += 2)
            {
                for (int dy = -4; dy <= 4; dy += 2)
                {
                    for (int dz = -HabitatReach; dz <= HabitatReach; dz += 2)
                    {
                        var def = Game.Content.BlockById(Game.World.GetBlock(px + dx, py + dy, pz + dz));
                        if (def == null)
                        {
                            continue;
                        }

                        if (NightAmbience.IsVegetation(def.Key, def.Category))
                        {
                            vegetation++;
                        }
                        else if (NightAmbience.IsWater(def.Key))
                        {
                            water = true;
                        }
                        else if (NightAmbience.IsLava(def.Key))
                        {
                            lava = true;
                        }
                    }
                }
            }

            return new NightAmbience.Surroundings(vegetation, water, lava);
        }

        /// <summary>Asks a clip's samples to load ahead of a cue that needs them (a browser fetches audio on demand).</summary>
        private void Preload(string id)
        {
            if (_clips.TryGetValue(id, out var clip) && clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
        }

        /// <summary>#2805: a 2D one-shot heard through a roof — the underwater bake (<see cref="SampleKit.Muffle"/>) when the
        /// clip's samples can be read, else the dry clip; the caller lowers the level either way.</summary>
        private void CueThroughRoof(string id, float vol)
        {
            if (!_clips.TryGetValue(id, out var clip) || clip == null)
            {
                return;
            }

            bool readable = clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.loadState == AudioDataLoadState.Loaded;
            Play2D(readable ? SampleKit.Muffle(clip) : clip, vol);
        }

        /// <summary>Called by the player controller each frame it is actively drilling; keeps the drill loop alive.
        /// <paramref name="loop"/>: a tool's own sound instead of the drill's (#4928).</summary>
        public void DrillTick(string loop = null)
        {
            _drillRefresh = Time.time;
            var clip = Clip(loop ?? "drill_loop");
            if (_drill != null && clip != null && _drill.clip != clip)
            {
                _drill.clip = clip;
                _drill.Play();
            }
        }

        /// <summary>Called each frame the jetpack is firing; keeps the thrust loop alive (fades out otherwise).</summary>
        public void JetTick() => _jetRefresh = Time.time;

        /// <summary>Called each frame the glider is open (#2296); keeps the wind loop alive (fades out otherwise).</summary>
        public void GlideTick() => _glideRefresh = Time.time;

        /// <summary>Called each frame the energy rope's winch reels (#2322); keeps the hum alive (fades out otherwise).</summary>
        public void RopeTick() => _ropeRefresh = Time.time;

        private AudioSource _rope;         // the winch loop of the energy rope gun (#2322)
        private float _ropeRefresh = -10f;

        /// <summary>One-shot startup chirp when boarding/igniting a speeder — or the splash of stepping into a
        /// boat (#1215).</summary>
        public void SpeederStart(bool boat = false) => Cue(boat ? "boat_splash" : "vehicle_startup", boat ? 0.8f : 0.7f);

        /// <summary>Shuts the engine loop down + plays the power-down one-shot when dismounting (a boat gets a
        /// quiet splash instead of a turbine spin-down).</summary>
        public void SpeederStop(bool boat = false)
        {
            _speederRefresh = -10f;
            _speederIntensity = 0f;
            _speederBoost = false;
            _speederIsBoat = false;
            Cue(boat ? "boat_splash" : "vehicle_shutdown", boat ? 0.45f : 0.6f);
        }

        /// <summary>Called each frame while driving: keeps the engine loop alive and feeds it the throttle
        /// (0..1) + boost so its volume/pitch track the speed. <paramref name="boat"/> picks the boat loop.</summary>
        public void SpeederTick(float intensity, bool boost, bool boat = false)
        {
            _speederRefresh = Time.time;
            _speederIntensity = Mathf.Clamp01(intensity);
            _speederBoost = boost;
            _speederIsBoat = boat;
        }

        /// <summary>True when the player's head (≈ the camera/ears, ~1.5 above the player root) sits inside a
        /// water or lava block — the cue to muffle the world underwater.</summary>
        private bool HeadInFluid()
        {
            if (Game?.World == null || Game.Content == null)
            {
                return false;
            }

            // #1902: water by the shared wet-cell rule (a submerged kelp stalk muffles too); the old
            // Contains("water") also matched the water_spout block standing on dry land.
            var head = Game.PlayerPosition + Vector3.up * 1.5f;
            if (Game.IsWaterAt(head))
            {
                return true;
            }

            return Game.Content.BlockById(Game.World.GetBlock(
                Mathf.FloorToInt(head.x), Mathf.FloorToInt(head.y), Mathf.FloorToInt(head.z)))?.Key == "lava";
        }

        private void UpdateFluidAmbience()
        {
            if (Game?.World == null || Game.Content == null)
            {
                SetFluid(string.Empty);
                return;
            }

            var p = Game.PlayerPosition;
            int px = Mathf.FloorToInt(p.x), py = Mathf.FloorToInt(p.y), pz = Mathf.FloorToInt(p.z);
            string found = string.Empty;   // fire / lava take precedence and short-circuit the scan
            string waterBed = string.Empty; // best water bed seen so far (a waterfall outranks calm water)
            bool campfire = false;          // a lit campfire nearby (#2806) — outranks water, not a spreading fire or lava
            bool fence = false;             // energy fence/gate nearby — soft hum bed when no fluid plays
            bool vent = false;              // a geyser vent nearby (#3275) — its steam hiss
            bool hive = false, fan = false; // a beehive (#4271) or a fan (#4269) nearby — the quietest beds of all
            bool stop = false;
            for (int dx = -3; dx <= 3 && !stop; dx++)
            {
                for (int dy = -2; dy <= 2 && !stop; dy++)
                {
                    for (int dz = -3; dz <= 3 && !stop; dz++)
                    {
                        string k = Game.Content.BlockById(Game.World.GetBlock(px + dx, py + dy, pz + dz))?.Key ?? string.Empty;
                        if (k == "fire") { found = "fire_crackle"; stop = true; } // a fire nearby crackles (item 30)
                        else if (k.Contains("lava")) { found = LavaBedFor(px + dx, py + dy, pz + dz); stop = true; }
                        else if (k == "campfire") { campfire = true; } // lit only — the cold one is "campfire_off"
                        else if (k.Contains("water"))
                        {
                            // The loudest water (a waterfall) needs no further classifying; the scan goes on for a
                            // campfire, which outranks it (#2806) — no early stop, so the result never hangs on the
                            // order the cells are read in.
                            if (waterBed != "water_fall")
                            {
                                string bed = WaterBedFor(px + dx, py + dy, pz + dz);
                                if (WaterRank(bed) > WaterRank(waterBed)) waterBed = bed;
                            }
                        }
                        else if (k == "energy_fence" || k == "energy_gate") { fence = true; }
                        else if (k == "geyser_vent") { vent = true; } // #3275: the vent's steady steam hisses
                        else if (k == "beehive" || k == "beehive_full") { hive = true; }
                        else if (k == "fan") { fan = true; }
                    }
                }
            }

            if (found.Length == 0 && campfire)
            {
                found = "fire_crackle"; // a campfire you sit at crackles over the brook beside it, a little softer (#2806)
            }

            found = QuietBed(found, waterBed.Length > 0, vent, fence, hive, fan);
            _fluidGain = BedGain(found, campfire && !stop);
            SetFluid(found.Length == 0 ? waterBed : found);
        }

        /// <summary>The beds under fire and lava, loudest first: a geyser vent's hiss (#3275) plays over water; only when no
        /// water plays come the energy fence's hum, then a beehive's buzz (#4271), then a fan's hum (#4269). Empty = the water
        /// bed, or silence. The hive and the fan play only when their clip exists — a missing clip must not leave the last
        /// bed running.</summary>
        private string QuietBed(string found, bool water, bool vent, bool fence, bool hive, bool fan)
        {
            if (found.Length > 0 || vent)
            {
                return found.Length > 0 ? found : "vent_hiss";
            }

            if (water)
            {
                return string.Empty;
            }

            if (fence)
            {
                return "energy_fence_hum";
            }

            if (hive && _clips.ContainsKey(HiveBuzzClip))
            {
                return HiveBuzzClip;
            }

            return fan && _clips.ContainsKey(FanHumClip) ? FanHumClip : string.Empty;
        }

        /// <summary>A bed's share of the SFX level: a lit campfire (#2806), a hive and a fan play quieter than the rest.</summary>
        private static float BedGain(string bed, bool campfire) => bed switch
        {
            "fire_crackle" when campfire => CampfireLevel,
            HiveBuzzClip => HiveBuzzLevel,
            FanHumClip => FanHumLevel,
            _ => FluidBedLevel,
        };

        /// <summary>Loudness rank of a water bed, so the nearest-but-calm cell never drowns out a waterfall
        /// in range: waterfall &gt; brook &gt; surf &gt; shore.</summary>
        private static int WaterRank(string bed) => bed switch
        {
            "water_fall" => 4,
            "water_brook" => 3,
            "water_surf" => 2,
            "water_shore" => 1,
            _ => 0,
        };

        /// <summary>Picks the looping lava bed: a falling lava column or its impact (drop &gt; three, same gate
        /// as the lavafall embers) roars as <c>lava_fall</c>; otherwise the calm <c>lava_bubble</c> blubber.</summary>
        private string LavaBedFor(int wx, int wy, int wz)
        {
            var id = Game.World.GetBlock(wx, wy, wz);
            if (WaterfallDetect.IsFalling(Game.World.GetBlock, id, wx, wy, wz)
                || WaterfallDetect.ImpactDrop(Game.World.GetBlock, id, wx, wy, wz, 24) >= 4)
            {
                return "lava_fall";
            }

            return "lava_bubble";
        }

        /// <summary>Picks the looping water bed for a nearby water cell using the SAME surface
        /// classification the mesher feeds the shader: a falling column (a waterfall) → its loud rush;
        /// flowing river/brook → babble, open water → rolling surf, calm bounded lake/pond → the soft
        /// generic shoreline lap.</summary>
        private string WaterBedFor(int wx, int wy, int wz)
        {
            var world = Game.World;
            var id = world.GetBlock(wx, wy, wz);

            // A waterfall takes priority over the calm beds: the cell is either part of the falling column
            // itself, or the landing it pours onto (drop > three blocks, the same gate the mist VFX uses).
            // Inferred from block ids exactly like WaterfallMistView, so it works on every world / old save.
            // #4728: by the rule the water is drawn with, so the open side of a calm lake is no waterfall.
            var probe = Game.WaterProbeNow();
            if (probe.RunsFree(wx, wy, wz) || probe.FreeDrop(wx, wy, wz, 24) >= 4)
            {
                return "water_fall";
            }

            // Climb to this column's water surface — the classification reads the surface layer.
            int top = wy;
            for (int i = 0; i < 8 && world.GetBlock(wx, top + 1, wz).Value == id.Value; i++)
            {
                top++;
            }

            if (!world.GetBlock(wx, top + 1, wz).IsAir)
            {
                return "water_shore"; // roofed water (cave pool under rock) — keep the generic bed
            }

            var data = WaterSurface.Classify(world.GetBlock, id, wx, top, wz);
            if (data.Channel > 0.5f)
            {
                return "water_brook";
            }

            return data.Open > 0.5f ? "water_surf" : "water_shore";
        }

        private void SetFluid(string id)
        {
            if (id == _fluidId)
            {
                return;
            }

            _fluidId = id;
            if (id.Length > 0 && _clips.TryGetValue(id, out var clip))
            {
                _fluid.clip = clip;
                _fluid.volume = 0f;
                _fluid.Play();
            }
        }

        // --- public cue API (used by other components via Instance) ---

        /// <summary>Plays a 2D one-shot by clip name (no-op if missing).</summary>
        public void Cue(string id, float vol = 1f)
        {
            if (_clips.TryGetValue(Take(id), out var clip)) // a rotating family plays its next take (ClientAudio.Takes.cs)
            {
                Play2D(clip, vol);
            }
        }

        /// <summary>True when a clip with this id exists (bundled recording or procedural fallback).</summary>
        public bool Has(string id) => _clips.ContainsKey(id);

        /// <summary>Plays a 3D positional one-shot by clip name, with an optional pitch (creatures). When
        /// <paramref name="echo"/> is set the clip gets a cave reverb tail (item 21 — cave dwellers).
        /// Cave reverb + underwater muffle are baked into the clip via <see cref="SampleKit"/> instead of
        /// filter components — Unity Web silently ignores AudioReverbFilter/AudioLowPassFilter (#878), the
        /// baked variant sounds the same on every platform.</summary>
        public void At(string id, Vector3 pos, float pitch = 1f, float vol = 1f, bool echo = false)
        {
            if (!_clips.TryGetValue(Take(id), out var clip) || clip == null)
            {
                return;
            }

            if (echo)
            {
                clip = SampleKit.CaveReverb(clip);
            }

            AtClip(clip, pos, pitch, vol, id);
        }

        /// <summary>Plays an already-resolved clip positionally — the path generated creature voices take,
        /// since their variant is baked ahead of time rather than looked up by name (#903). The underwater
        /// muffle still applies here, so a baked voice ducks under water like every other one-shot.</summary>
        public void AtClip(AudioClip clip, Vector3 pos, float pitch = 1f, float vol = 1f, string label = "voice")
            => PlayAt(clip, pos, pitch, vol, label, AudioMixRules.CategoryFor(label)); // #3249: budget, occlusion, range

        /// <summary>#2592: plays the clip <paramref name="id"/> on a CALLER-OWNED positional source — the NPC voices keep their
        /// own babble/reaction channels so the voice budget can fade and cut them (a pooled one-shot has no handle). Same
        /// spatial setup, SFX volume and underwater muffle as <see cref="AtClip"/>. Returns the clip's length in seconds
        /// (0 = no such clip, nothing played).</summary>
        public float PlayVoiceOn(AudioSource src, string id, Vector3 pos, float pitch, float vol)
        {
            if (src == null || !_clips.TryGetValue(id, out var clip) || clip == null)
            {
                return 0f;
            }

            if (_submerged)
            {
                clip = SampleKit.Muffle(clip);
            }

            src.transform.position = pos;
            src.clip = clip;
            src.spatialBlend = 1f;
            src.minDistance = 4f;
            src.maxDistance = 20f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(vol * SfxVol());
            src.Play();
            return clip.length;
        }

        /// <summary>#2592: master × SFX — the level a caller-owned voice channel scales by when it changes its volume live
        /// (the NPC babble ducking under VEGA).</summary>
        public float SfxLevel => SfxVol();

        private readonly List<AudioSource> _sfxPool = new List<AudioSource>();
        private int _sfxPoolNext;
        private const int SfxPoolMax = 24;

        /// <summary>A free pooled spatial AudioSource (idle one first; a new one up to the cap; else the oldest
        /// in round-robin, which cuts the longest-running one-shot — same audible behaviour as Unity's own voice
        /// limit).</summary>
        private AudioSource PooledSfxSource()
        {
            for (int i = 0; i < _sfxPool.Count; i++)
            {
                var s = _sfxPool[i];
                if (s != null && !s.isPlaying)
                {
                    return s;
                }
            }

            if (_sfxPool.Count < SfxPoolMax)
            {
                var go = new GameObject("sfx_pooled");
                go.transform.SetParent(transform, false);
                var created = go.AddComponent<AudioSource>();
                created.playOnAwake = false;
                _sfxPool.Add(created);
                return created;
            }

            _sfxPoolNext = (_sfxPoolNext + 1) % _sfxPool.Count;
            var reused = _sfxPool[_sfxPoolNext];
            reused.Stop();
            return reused;
        }

        /// <summary>The raw clip behind a cue id, or null — creature voices need the AudioClip itself to
        /// bake a species variant from it.</summary>
        public AudioClip Clip(string id) => _clips.TryGetValue(id, out var clip) ? clip : null;

        /// <summary>#3140: the effects level (master × effects) for a component that runs its own looping source — the
        /// transition cover's cloud wind. A fallback level while no audio component exists.</summary>
        public static float EffectsVolume => Instance != null ? Instance.SfxVol() : 0.8f;

        /// <summary>#2495: the level the ambience beds duck to while a cutscene plays (<c>CutsceneRules.AmbienceDuck</c>; 1 =
        /// not ducked). Set by the director every scene frame and back to 1 at the scene's end; the beds ease there.</summary>
        public void SetCutsceneDuck(float level) => _duckTarget = Mathf.Clamp01(level);

        /// <summary>Switches the looping weather/ambience bed (crossfades via the volume in Update).</summary>
        public void SetAmbience(string id)
        {
            if (_bed == null || id == _ambienceId || !_clips.TryGetValue(id, out var clip))
            {
                return;
            }

            _ambienceId = id;
            _bed.SetClip(clip); // starts silent; Update fades it up (and plays it)
        }

        private void OnEnvironment(WorldEnvironment e)
        {
            // The bad-weather bed is driven by the precipitation type (snow/hail howl, sandstorm hisses,
            // ash roars); otherwise the planet's biome ambience plays.
            // The weather STATE decides first for the events that have their own voice (#900) — an ion storm
            // crackles and a gale howls with nothing falling at all — then the precipitation form, then the
            // planet's own biome ambience.
            _envBedId = e.Weather switch
            {
                "ion_storm" => "ion_crackle",
                "gale" => "gale_loop",
                "blizzard" => "blizzard_loop",
                "acid_rain" => "acid_hiss",
                "toxic_storm" => "toxic_storm_loop", // #2064
                "spore_bloom" => "spore_amb",
                "fog" or "ground_fog" => "wind_light",
                _ => e.Precipitation switch
                {
                    "sandstorm" or "dust" => "sandstorm_loop",
                    "ash" => "ash_loop",
                    "meteor" => "meteor_streak",
                    "hail" or "snow" or "sleet" => "wind_strong",
                    "drizzle" => "drizzle_loop",
                    "rain" => e.Weather == "storm" ? "storm_loop" : "rain_loop",
                    "acid" => e.Weather == "storm" ? "toxic_storm_loop" : "acid_hiss", // #2063: a type whose ladder rain is acid
                    _ => BiomeBed(e.Biome),
                },
            };
            RefreshAmbience();

            // #2825: another world — its night is its own; the old loop fades out and the next scan picks afresh.
            if (e.Biome != _nightBiome)
            {
                _nightBiome = e.Biome;
                _nightPick = NightAmbience.None;
                _nightCandidate = null;
                _nightPending = 0;
                _habitatScanTimer = 0f;
            }
        }

        /// <summary>Chooses the active ambience bed: the cave bed when the player is underground on a planet (item 21 —
        /// cave echo) — under a ceiling of natural ground, not under a built roof or leaves (#4500, <see cref="CaveCeiling"/>)
        /// — otherwise the weather/biome bed from the last environment update. Bad weather outside wins over the cave bed
        /// (#2805): the storm is heard through the rock or the roof, muffled.</summary>
        private void RefreshAmbience()
        {
            bool underground = Game != null && Game.Environment != null && !Game.ExposedToSky
                && !Game.Aboard && !Game.InSpace && UnderNaturalCeiling(Game);
            SetAmbience(underground && !IsWeatherBed(_envBedId) ? CaveBed : _envBedId);
        }

        /// <summary>#4500: whether the first block over the player's head is natural ground (a cave), not a built roof — the
        /// cave bed here and the cave music (<see cref="ClientMusic"/>) ask the same.</summary>
        internal static bool UnderNaturalCeiling(GameBootstrap game)
        {
            var world = game.World;
            var content = game.Content;
            if (world == null || content == null)
            {
                return false;
            }

            var p = game.PlayerPosition;
            int px = Mathf.FloorToInt(p.x), py = Mathf.FloorToInt(p.y), pz = Mathf.FloorToInt(p.z);
            return CaveCeiling.IsCave(py + 2, py + CaveCeiling.Reach, y =>
            {
                var id = world.GetBlock(px, y, pz);
                return id.IsAir ? null : content.BlockById(id)?.Category ?? string.Empty;
            });
        }

        // The planet's profession key (PlanetType.Key) doubles as the ambience key. New world types (item 21)
        // get their own bed; close relatives reuse an existing one.
        private static string BiomeBed(string biome) => biome switch
        {
            "jungle" or "forest" or "savanna" => "amb_forest",
            "desert" or "salt_flats" => "amb_desert",
            "ice" or "tundra" => "amb_ice",
            "lava" => "amb_lava",
            "ashen" => "amb_ashen",       // volcanic wasteland — heat shimmer + distant bubbling
            "swamp" => "amb_swamp",
            "ocean" => "amb_ocean",        // surf
            "fungal" => "amb_fungal",      // eerie spore-forest hum
            "corrupted" => "amb_corrupted", // distorted murmur
            "toxic_world" or "toxica_maxima" => "amb_toxic", // #2068: the dead, bubbling hum of a poisoned world
            "arena_nigra" => "amb_black_dunes", // #2079: hot wind over black dunes, distant lava
            "gas_giant" => "amb_gas_giant", // #2112: an endless wind over a bottomless sea of cold gas, thunder far below
            "skylands" or "highland" => "amb_wind_high", // thin high-altitude wind
            _ => "wind_light", // rocky / crystal / varied / asteroid → light wind
        };

        private void OnBlockApplied(Vector3i pos, BlockId oldId, BlockId newId, bool moved)
        {
            if (moved)
            {
                return; // #3173: a bridge deck, a piston, a thaw — the machine plays its own sound, no mining crunch or knock
            }

            // Fluid-sim steps (#655): the server broadcasts EVERY spread/drain cell as a block change, so
            // flowing water used to hammer the place-knock (and draining water the mining crunch) several
            // times a second. Water/lava transitions play no per-cell cue — the looping fluid bed IS the
            // water sound — and instead kick an immediate bed rescan so the rush reacts right away
            // instead of on the 0.5 s scan beat.
            string oldKey = Game?.Content?.BlockById(oldId)?.Key ?? string.Empty;
            string newKey = Game?.Content?.BlockById(newId)?.Key ?? string.Empty;
            if (oldKey.Contains("water") || oldKey.Contains("lava")
                || newKey.Contains("water") || newKey.Contains("lava"))
            {
                _fluidScanTimer = 0f;
                return;
            }

            // Positional (#655 follow-up): the cue plays AT the changed cell (scene space — the world wraps
            // in longitude) instead of flat 2D at full volume. Your own mining target sits well inside the
            // 4 m full-volume radius so the hand-feel is unchanged; another player's edits across the map
            // attenuate away instead of knocking in your ear.
            var at = Game != null
                ? Game.ScenePos(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f)
                : new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f);
            // Mined → the material's own break sound (#2151: it used to be a random pick of the four); placed → its knock.
            bool mined = newId.Value == 0;
            At(mined ? MineCue(oldKey) : PlaceCue(newKey), at, mined ? 0.92f + (float)_rng.NextDouble() * 0.16f : 1f);
        }

        /// <summary>The break sound of a mined block by its material (key heuristic, like the footsteps): crystals and
        /// glass ring, ores and metal clank, soft ground thuds, everything else is stone.</summary>
        public static string MineCue(string blockKey)
        {
            string k = blockKey ?? string.Empty;
            if (k.Contains("crystal") || k.Contains("conduit") || k.Contains("glass") || k.Contains("gem") || k.Contains("ice") || k.Contains("quartz") || k.Contains("prism")) // #3340: the Ressaw conduit rings like the crystal one
            {
                return "mine_crystal";
            }

            if (k.Contains("ore") || k.Contains("metal") || k.Contains("iron") || k.Contains("steel") || k.Contains("titanium")
                || k.Contains("copper") || k.Contains("gold") || k.Contains("hull") || k.Contains("panel") || k.Contains("machine"))
            {
                return "mine_metal";
            }

            if (k.Contains("dirt") || k.Contains("sand") || k.Contains("grass") || k.Contains("soil") || k.Contains("mud")
                || k.Contains("snow") || k.Contains("clay") || k.Contains("gravel") || k.Contains("leaf") || k.Contains("leaves")
                || k.Contains("moss") || k.Contains("tuft") || k.Contains("vine") || k.Contains("ash") || k.Contains("peat") || k.Contains("plant") || k.Contains("flower"))
            {
                return "mine_dirt";
            }

            return "mine_stone";
        }

        private void OnShip(ShipCombatStatus s)
        {
            if (_lastShield >= 0f && s.Shield < _lastShield - 0.1f)
            {
                Cue("ship_shield_hit", HitLevel(_lastShield - s.Shield));
            }
            else if (_lastHull >= 0f && s.Hull < _lastHull - 0.1f)
            {
                Cue("ship_hull_hit", HitLevel(_lastHull - s.Hull));
            }

            _lastHull = s.Hull;
            _lastShield = s.Shield;
        }

        /// <summary>Plays a pain cue when the on-foot player's health drops (not on heal/respawn), rarely while only hunger
        /// costs health (#4847).</summary>
        private void OnPlayerHealth(BlocksBeyondTheStars.Networking.Messages.PlayerStateUpdate m)
        {
            if (_pain.Update(m.Health, m.HurtByHungerOnly, Time.time))
            {
                Voice("hurt_player"); // #3767: in the figure's own voice
            }
        }

        private void Play2D(AudioClip clip, float vol = 1f)
        {
            if (clip != null)
            {
                _src.PlayOneShot(clip, Mathf.Clamp01(vol * SfxVol() * UiShare(clip)));
            }
        }


        // --- Crystal Net device sounds (#2052) ---

        private readonly Dictionary<int, AudioSource> _fxLoops = new Dictionary<int, AudioSource>();

        /// <summary>A device plays a sound at a cell: a one-shot through the pooled emitters, or a loop that keeps
        /// playing until its stop arrives (nothing is re-sent per beat). Alarm sirens honour the mute setting —
        /// the siren still blinks, only the wail goes quiet.</summary>
        public void Fx(BlocksBeyondTheStars.Networking.Messages.SoundFx m, Vector3 pos)
        {
            if (m == null || string.IsNullOrEmpty(m.SoundId))
            {
                return;
            }

            if (m.Stop)
            {
                StopFxLoop(m.SourceId);
                return;
            }

            bool alarm = m.SoundId.StartsWith("alarm_siren", System.StringComparison.Ordinal);
            if (!m.Loop)
            {
                // #2647: the NPC work cues (a hunter's bow shot, a felled tree coming down) are quiet and short-range.
                var cam = Camera.main;
                if (cam != null && !NpcWorkTools.FxAudible(m.SoundId, Vector3.Distance(cam.transform.position, pos)))
                {
                    return;
                }

                At(m.SoundId, pos, m.Pitch <= 0f ? 1f : m.Pitch, NpcWorkTools.FxVolume(m.SoundId, alarm ? 0.9f : 0.8f));
                return;
            }

            if (!_clips.TryGetValue(m.SoundId, out var clip) || clip == null)
            {
                return;
            }

            StopFxLoop(m.SourceId);
            var go = new GameObject("fx_loop_" + m.SourceId);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.clip = clip;
            src.loop = true;
            src.spatialBlend = 1f;
            src.minDistance = 6f;
            src.maxDistance = alarm ? 48f : 24f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.pitch = m.Pitch <= 0f ? 1f : m.Pitch;
            src.volume = Mathf.Clamp01(0.8f * SfxVol());
            src.mute = alarm && (Settings?.MuteAlarms ?? false);
            src.Play();
            _fxLoops[m.SourceId] = src;
        }

        private void StopFxLoop(int sourceId)
        {
            if (_fxLoops.TryGetValue(sourceId, out var old))
            {
                _fxLoops.Remove(sourceId);
                if (old != null)
                {
                    old.Stop();
                    Destroy(old.gameObject);
                }
            }
        }

        /// <summary>Settings → mute alarms flipped: running sirens follow at once.</summary>
        public void ApplyAlarmMute()
        {
            bool mute = (Settings?.MuteAlarms ?? false);
            foreach (var kv in _fxLoops)
            {
                if (kv.Value != null && kv.Value.clip != null && kv.Value.clip.name.StartsWith("alarm_siren", System.StringComparison.Ordinal))
                {
                    kv.Value.mute = mute;
                }
            }
        }

        /// <summary>Every device loop stops (a world change, a disconnect).</summary>
        public void StopAllFxLoops()
        {
            foreach (var kv in _fxLoops)
            {
                if (kv.Value != null)
                {
                    kv.Value.Stop();
                    Destroy(kv.Value.gameObject);
                }
            }

            _fxLoops.Clear();
        }

        /// <summary>The effects level. The master bus is <c>AudioListener.volume</c> (ClientSettings.Apply) and scales every
        /// source already — multiplying it in here as well made effects follow master² (#3237).</summary>
        private float SfxVol() => Settings?.SfxVolume ?? 0.8f;

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_subscribed && Game?.Network != null)
            {
                Game.BlockChangeApplied -= OnBlockApplied;
                Game.Network.ShipCombatStatusChanged -= OnShip;
                Game.Network.PlayerStateUpdated -= OnPlayerHealth;
                Game.Network.WorldEnvironmentReceived -= OnEnvironment;
                Game.Network.WorldResetReceived -= OnPlaceReset;
            }

            _bed?.Dispose(); // the browser's baked muffled copies (#2805) — code-created clips are never collected
            _night?.Dispose();
        }
    }
}
