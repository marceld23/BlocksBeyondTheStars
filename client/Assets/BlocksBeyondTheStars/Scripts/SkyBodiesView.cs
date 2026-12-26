// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Orbital bodies in the planet sky: the system's OTHER landable bodies — moons, neighbour planets and
    /// landable asteroids (never stations) — hang visibly in the sky from the surface. Each body follows its
    /// OWN deterministic sky cycle like the sun does: an orbit speed (fraction/multiple of the local day), a
    /// phase and a tilted path, all hashed from the system + current planet + body — so every planet has its
    /// own unique sky choreography (a slow huge moon here, two fast crossing asteroids there), stable across
    /// sessions. Bodies rise and set, are tinted by their planet type, sized by their real walkable size, and
    /// read a touch brighter at night. Pure client ambience driven by the star map; terrain occludes them.
    /// Aboard a station the set is the HOST body's (#1856) — the hull occludes it, the windows show it.
    /// <para>Player report 2026-11-27: the spheres sit ≤ 460 m from the eye, but the far view draws terrain to 1024 m
    /// (2048 m on High), so a rising or setting moon stood IN FRONT of every mountain beyond 460 m and its lower half was
    /// painted over the landscape. Bodies and their ring discs now draw in the sky depth band (<c>_SkyDepth</c> 1,
    /// SkyDepth.hlsl): just in front of the far plane, still ordered among themselves (a moon before its planet, a
    /// disc before/behind its sphere), so terrain and clouds at any distance cover them. The ring discs moved from 3001
    /// to the end of the opaque queue (<see cref="RingBand.SkyRenderQueue"/>) so water is drawn over them too.</para>
    /// <para>One of them is drawn as the great body of this sky, 16 to 28 degrees wide on a low path, with one moon beside it
    /// (<see cref="GreatBodyRules"/>, <see cref="GreatSkyBody"/>): only on the ground of a planet or moon. There the other discs are drawn
    /// like that moon from Medium up on the desktop (<see cref="SmallDiscsLieInTheSky"/>).</para>
    /// </summary>
    public sealed class SkyBodiesView : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>Reference seconds per "system day" — MUST match the server's GameServerWeather.SystemDaySeconds
        /// so the locally-advanced orbital clock stays in lockstep with the authoritative SystemTimeDays.</summary>
        private const float SystemDaySeconds = 600f;

        private sealed class SkyBody
        {
            public GameObject Go;
            public Material Mat;
            public Color Tint;
            public Material RingMat;      // planetary ring disc (#596), null for ring-less bodies
            public Color RingTint;        // the ring's seeded base colour (re-tinted per frame for daylight)
            public float Phase;          // 0..1 initial rise-time offset (hashed) — spreads bodies across the day
            public float OrbitPeriodDays; // signed synodic period; the body drifts relative to the sun by this →
                                          // its sun-lit phase waxes/wanes once per |period| (0 = no drift)
            public float BaseAz;         // compass bearing from the body's REAL relative system position (deg)
            public float Peak;           // max elevation of its daily arc (deg) — never the zenith, so paths spread
            public float Sweep;          // azimuth travel across the visible arc (deg) — an east→up→west drift
            public float Size;           // world-space sphere scale at the fixed sky distance
            public string BodyId;        // #2177: keys the body's live weather snapshot (its time of day)
            public Transform Ring;       // the ring disc, held still while the sphere turns
            public MeshRenderer RingDraw;
            public MeshRenderer Draw;
            public GreatSkyBody Great;   // how it lies in the sky as seen from the ground (null with the great body switched off)
            public Quaternion RingBase;
            public BlocksBeyondTheStars.Shared.Definitions.PlanetType Planet;
        }

        private static readonly int SunDirId = Shader.PropertyToID("_Sc_SunDir");
        private static readonly int PhaseSunDirId = Shader.PropertyToID("_PhaseSunDir");
        private static readonly int DayLightId = Shader.PropertyToID("_DayLight");
        private static readonly int SkyDepthId = Shader.PropertyToID("_SkyDepth");
        private static readonly int SkyWashId = Shader.PropertyToID("_SkyWash");
        private static readonly int SkyColorId = Shader.PropertyToID("_Sc_Sky");

        /// <summary><c>_SkyDepth</c> mode of the bodies and their rings: by distance (SkyDepth.hlsl).</summary>
        private const float SkyDepthByDistance = 1f;

        private readonly List<SkyBody> _bodies = new();
        private string _builtFor = "\0"; // ActiveLocationId the current set was built for
        private float _requestTimer;
        private bool _subscribed;
        private float _tod = -1f; // continuous local day clock (the env's TimeOfDay only steps per update)
        private double _sysDays = -1.0; // continuous local copy of the authoritative SystemTimeDays orbital clock

        private void Update()
        {
            if (Game == null || Game.Network == null)
            {
                return;
            }

            if (!_subscribed)
            {
                // Travelling to another body: the cached star map still carries the OLD ActiveLocationId, so
                // pin the built-for id to it (suppressing a stale rebuild), clear the sky and ask for a fresh
                // map — the new id then triggers the proper rebuild.
                Game.Network.WorldResetReceived += _ =>
                {
                    Clear();
                    _builtFor = Game.StarMap?.ActiveLocationId ?? "\0";
                    _requestTimer = 1.5f;
                    _tod = -1f; // new world, new day clock — resync from its first env update
                    // (_sysDays is server-wide + monotonic, so it stays — the orbits keep their continuity.)
                };
                _subscribed = true;
            }

            var map = Game.StarMap;
            if (map == null)
            {
                // The map normally arrives when the player first opens the cockpit chart — request it once
                // (retrying slowly) so the sky works straight after spawn too.
                _requestTimer -= Time.deltaTime;
                if (_requestTimer <= 0f)
                {
                    _requestTimer = 5f;
                    Game.Network.SendRequestStarMap();
                }

                return;
            }

            if (map.ActiveLocationId != _builtFor)
            {
                Rebuild(map);
            }

            bool show = !Game.SpaceViewActive && Game.Environment != null && _bodies.Count > 0;

            // Continuous day clock: the server's TimeOfDay only arrives in periodic steps — the slow sun hides
            // that, but our faster bodies would visibly JUMP between updates. Advance a local clock with world
            // time (the world's day length) and softly resync it to the authoritative value (wrap-aware).
            // World time, not frame time (#908): this local clock is why "night kept falling" behind the pause
            // menu even though the server had stopped broadcasting a new TimeOfDay.
            float dtWorld = Game.WorldDeltaTime;
            float target = Game.LocalTimeOfDay;
            if (_tod < 0f)
            {
                _tod = target;
            }

            float dayLen = Mathf.Max(30f, Game.Environment?.DayLengthSeconds > 1 ? (float)Game.Environment.DayLengthSeconds : 600f);
            _tod = Mathf.Repeat(_tod + dtWorld / dayLen, 1f);
            float err = Mathf.DeltaAngle(_tod * 360f, target * 360f) / 360f;
            _tod = Mathf.Repeat(_tod + err * Mathf.Min(1f, dtWorld * 0.4f), 1f);

            // The monotonic orbital clock: advance locally (fixed reference day) and softly resync to the
            // authoritative SystemTimeDays so the slow phase drift is a glide, not 5-second broadcast steps.
            double sysTarget = Game.Environment != null ? Game.Environment.SystemTimeDays : -1.0;
            if (_sysDays < 0.0)
            {
                _sysDays = sysTarget >= 0.0 ? sysTarget : 0.0;
            }

            _sysDays += dtWorld / SystemDaySeconds;
            if (sysTarget >= 0.0)
            {
                _sysDays += (sysTarget - _sysDays) * Mathf.Min(1f, dtWorld * 0.4f);
            }

            float day = Mathf.Clamp01(Mathf.Sin(_tod * Mathf.PI));
            // Direction TO the sun in the sky (set by Sky.cs each frame); lighting the body sphere with it makes
            // the correct phase + terminator emerge, with the bright limb pointing at the sun.
            Vector3 sunDir = Shader.GetGlobalVector(SunDirId);
            if (sunDir.sqrMagnitude < 1e-4f)
            {
                sunDir = Vector3.up; // before the first lighting update — harmless fallback
            }

            var cam = Camera.main;
            bool ground = cam != null && AirLook.OnGround(Game) && !LookProbe.BigPlanetOff;

            foreach (var b in _bodies)
            {
                if (!show || cam == null)
                {
                    if (b.Go.activeSelf)
                    {
                        b.Go.SetActive(false);
                    }

                    continue;
                }

                // The body's own sky cycle: a tilted arc, NOT a great circle through the zenith (which made
                // every body climb straight overhead and stack vertically). Elevation rides a sine — up over
                // the first half of the cycle, below the horizon (hidden) the second — capped at the body's
                // own Peak so it never reaches the zenith. Azimuth drifts across the sky during the visible
                // arc, centred on the body's REAL bearing at its peak. Uses the smoothed continuous clock so
                // motion is a glide, not server-update steps.
                // Crosses ~once per local day (the planet's rotation), but its rise time drifts slowly by its
                // orbital rate — so it rises a little earlier/later each day and, crucially, its angle to the
                // sun sweeps through a full cycle once per |OrbitPeriodDays|, driving the visible phase change.
                // Only the part of a round counts. (On an old world a float of all rounds moved in steps, and a wide disc with it.)
                float drift = b.OrbitPeriodDays != 0f ? (float)(_sysDays / b.OrbitPeriodDays % 1.0) : 0f;
                if (b.Great != null && DrawGreat(b, cam, ground, drift, dayLen, sunDir))
                {
                    continue;
                }

                float c = Mathf.Repeat(_tod + b.Phase + drift, 1f);
                float el = b.Peak * Mathf.Sin(c * Mathf.PI * 2f);
                float az = b.BaseAz + (c - 0.25f) * b.Sweep;
                float elRad = el * Mathf.Deg2Rad, azRad = az * Mathf.Deg2Rad;
                float cosEl = Mathf.Cos(elRad);
                var dir = new Vector3(cosEl * Mathf.Sin(azRad), Mathf.Sin(elRad), cosEl * Mathf.Cos(azRad));

                // #4089: under water a body goes once the murk holds more than half its direction — it writes depth, so the
                // atmosphere dome's veil cannot cover it (a deep diver saw the moons through the unstreamed surface above).
                bool up = dir.y > -0.04f && Sky.UnderwaterSkyCover(dir.y) < 0.5f;
                if (b.Go.activeSelf != up)
                {
                    b.Go.SetActive(up);
                }

                if (!up)
                {
                    continue;
                }

                float dist = Mathf.Clamp(cam.farClipPlane * 0.45f, 60f, 460f);
                b.Go.transform.position = cam.transform.position + dir * dist;
                b.Go.transform.localScale = Vector3.one * (b.Size * dist / 460f);

                // The phase shader does the sun-lit shading; feed it the current sky sun direction. Brightness is
                // now just an overall dim: bodies dominate the dark night sky and wash out toward day, fading at
                // the horizon. (The lit/unlit split across the disc is the phase, handled in the shader.)
                b.Mat.SetVector(PhaseSunDirId, sunDir);
                TurnToItsDay(b, sunDir);
                // Daytime the sun and every visible body share the upper sky, so the pure sun-lit phase only shows
                // the body's unlit far side ("new moon") — a black silhouette against the bright day sky. Ramp the
                // shader from its true phase (night) toward a fully front-lit disc (day) so bodies stay a visible
                // feature; the crescent/phase still reads at twilight and night. `day` is 0 at night → 1 at noon.
                b.Mat.SetFloat(DayLightId, day);
                // Report 2026-11-27: behind every terrain pixel at any distance. Set every frame like _DayLight — a
                // material switch set only once after `new Material` did not reach its shader on WebGPU (#2843).
                b.Mat.SetFloat(SkyDepthId, SkyDepthByDistance);
                float horizon = Mathf.Clamp01((dir.y + 0.04f) / 0.12f);
                // Overall brightness: a night boost so bodies dominate the dark sky, full strength by day — the
                // old 0.7 noon dim left the disc 3-4x darker than the ACES-tonemapped daytime sky, which still
                // read as a silhouette (#585). The shader's sky-colour atmosphere wash now balances the day look.
                b.Mat.color = ShaderColor.Srgb(b.Tint * Mathf.Lerp(1.25f, 1f, day) * horizon);

                // The ring here is unlit, so it needs the disc's daytime treatment CPU-side (#585): by day the live sky's light
                // lies in front of its own ice tint and it fades (pale, translucent bands, as RingBand.Dress has them), at night
                // it keeps the tint with the same night boost the disc gets.
                if (b.RingMat != null)
                {
                    var ringCol = b.RingTint * Mathf.Lerp(1.25f, 1f, day);
                    ringCol.a = Mathf.Lerp(0.62f, 0.38f, day) * horizon;
                    b.RingMat.color = ShaderColor.Srgb(ringCol);
                    b.RingMat.SetVector(SkyWashId, Shader.GetGlobalVector(SkyColorId) * day);
                    b.RingMat.SetFloat(SkyDepthId, SkyDepthByDistance);
                }
            }
        }

        /// <summary>#2177: the disc turns to the body's own time of day — its day side faces the sun, as in orbit.</summary>
        private void TurnToItsDay(SkyBody b, Vector3 sunDir)
        {
            if (Game.SystemWeather.TryGet(b.BodyId, out var bodyWeather))
            {
                PlanetWeatherVisuals.Spin(b.Go.transform, PlanetWeatherVisuals.TimeOfDay(Game, bodyWeather, b.Planet),
                    transform.InverseTransformDirection(sunDir));
                if (b.Ring != null)
                {
                    b.Ring.localRotation = Quaternion.Inverse(b.Go.transform.localRotation) * b.RingBase;
                }
            }
        }

        /// <summary>True where the small discs are drawn like the moon beside the great body. A black sky without air has nothing in it that
        /// they could stand out against, and there they stay the globes they are elsewhere.</summary>
        private bool SmallDiscsLieInTheSky
            => !LookProbe.SmallMoonsOff && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium && !Game.Environment.SpaceSky;

        /// <summary>A body as it lies in the sky over the ground of a planet or moon, by the same clock as the others. False where it is an
        /// opaque globe: away from that ground, and a small one on the low presets.</summary>
        private bool DrawGreat(SkyBody b, Camera cam, bool ground, float drift, float dayLength, Vector3 sunDir)
        {
            if (b.RingDraw != null)
            {
                b.RingDraw.enabled = ground || b.Size >= LeastRingedSize; // a small disc wears no ring
            }

            if (!ground || (b.Great.IsSmall && !SmallDiscsLieInTheSky))
            {
                b.Great.Leave(b.Draw, b.Mat, b.RingDraw, b.RingMat);
                return false;
            }

            float perDay = b.OrbitPeriodDays != 0f ? 1f + (dayLength / SystemDaySeconds / b.OrbitPeriodDays) : 1f;
            float distance = Mathf.Clamp(cam.farClipPlane * 0.45f, 60f, GreatBodyRules.SizeDistance);
            Vector3 eye = cam.transform.position;
            bool up = b.Great.Place(b.Go.transform, eye, distance, _tod + b.Phase + drift, _tod, perDay);
            if (b.Go.activeSelf != up)
            {
                b.Go.SetActive(up);
            }

            if (up)
            {
                TurnToItsDay(b, sunDir);
                float sunHeight = Mathf.Sin((_tod - 0.25f) * Mathf.PI * 2f);
                b.Great.Dress(b.Draw, b.Mat, b.Tint, eye, sunDir, sunHeight, Game, b.Planet);
                b.Mat.SetFloat(SkyDepthId, SkyDepthByDistance);
                if (b.RingMat != null)
                {
                    b.Great.DressRing(b.RingDraw, b.RingMat, b.Mat, b.RingTint, Shader.GetGlobalVector(SkyColorId), sunHeight);
                    b.RingMat.SetFloat(SkyDepthId, SkyDepthByDistance);
                }
            }

            return true;
        }

        private void Clear()
        {
            foreach (var b in _bodies)
            {
                if (b.Go != null)
                {
                    Destroy(b.Go);
                }
            }

            _bodies.Clear();
        }

        /// <summary>(Re)builds the sky set for the current body's system: every OTHER landable body — planets,
        /// moons, landable asteroids — with its own hashed sky-cycle parameters. Stations are never shown.</summary>
        private void Rebuild(StarMapData map)
        {
            _builtFor = map.ActiveLocationId;
            Clear();

            NetStarSystem system = FindActiveSystem(map);

            if (system == null)
            {
                return;
            }

            var (current, anchorId) = FindSkyAnchor(map, system);
            var candidates = PickSkyCandidates(map, system, current, anchorId);

            var (great, companion) = anchorId != map.ActiveLocationId ? (-1, -1) // aboard a station the sky stays as it is
                : GreatBodyRules.Pick(candidates.ConvertAll(b => new GreatBodyRules.Candidate(
                    b.Id, b.Kind == "Moon", WorldConstants.IsAsteroidType(b.PlanetType), Prominence(current, b))));
            for (int i = 0; i < candidates.Count; i++)
            {
                AddSkyBody(system, candidates[i], current, anchorId, i == great ? 1 : i == companion ? 2 : 0);
            }

            GreatSkyBody.LineUp(_bodies.ConvertAll(b => b.Great));
        }

        /// <summary>How the great body (<paramref name="part"/> 1), its moon (2) or a small disc (0) lies in the sky. All but the great
        /// one keep the bearing and the path they always had, a small disc its size too.</summary>
        private static GreatSkyBody GreatPart(NetBody body, string anchorId, int part, float size, float bearing, int h)
        {
            if (LookProbe.BigPlanetOff)
            {
                return null;
            }

            float seen = GreatBodyRules.WidthOf(size);
            if (part == 0)
            {
                return new GreatSkyBody(false, seen, bearing, SweepOf(h), PeakOf(h), small: true);
            }

            if (part == 2)
            {
                return new GreatSkyBody(false, GreatBodyRules.CompanionWidth(anchorId, body.Id, seen), bearing, SweepOf(h), PeakOf(h));
            }

            float width = GreatBodyRules.GreatWidth(anchorId, body.Id, WorldConstants.IsAsteroidType(body.PlanetType), seen);
            Debug.Log($"[SkyBodies] great body {body.Id} ({body.PlanetType}): {width:F0} degrees wide, bearing {Mathf.Repeat(bearing, 360f):F0}");
            return new GreatSkyBody(true, width, bearing, GreatBodyRules.Sweep(anchorId, body.Id), GreatBodyRules.Peak(anchorId, body.Id, width));
        }

        private static float PeakOf(int h) => 28f + (h % 47); // 28..74° — well below the zenith, so arcs spread out

        private static float SweepOf(int h) => 150f + ((h % 5) * 12f); // 150..198° east→up→west drift across the sky

        /// <summary>The system the player is currently in (null when the star map does not list the active location).</summary>
        private static NetStarSystem FindActiveSystem(StarMapData map)
        {
            // Find the system the player is currently in.
            NetStarSystem system = null;
            foreach (var s in map.Systems)
            {
                foreach (var body in s.Bodies)
                {
                    if (body.Id == map.ActiveLocationId)
                    {
                        system = s;
                        break;
                    }
                }

                if (system != null)
                {
                    break;
                }
            }

            return system;
        }

        /// <summary>The body the player stands on, and the id the sky is keyed on — aboard a station, its host body (#1856).</summary>
        private (NetBody current, string anchorId) FindSkyAnchor(StarMapData map, NetStarSystem system)
        {
            // The body the player stands on — its system position anchors the perspective: apparent sizes
            // follow real system-space distance (size ≈ radius / distance), so from a MOON its parent planet
            // looms huge overhead, from an asteroid nearby bodies read large, and from a planet the rest of
            // the system stays suitably small.
            NetBody current = null;
            foreach (var body in system.Bodies)
            {
                if (body.Id == map.ActiveLocationId)
                {
                    current = body;
                    break;
                }
            }

            // #1856: aboard a station the active body IS the station (the server now sends its body id). Its sky is
            // the sky of the body it orbits: anchor the perspective + the choreography on the HOST — the station's
            // ParentId when the server set it (player stations), else the nearest planet/moon of the system — and
            // leave the host itself out (it is the big backdrop sphere outside the windows, see StationBackdrop).
            string anchorId = map.ActiveLocationId;
            if (current != null && current.Kind == "SpaceStation")
            {
                var host = HostBodyOf(system, current);
                if (host != null)
                {
                    current = host;
                    anchorId = host.Id;
                }
            }

            return (current, anchorId);
        }

        /// <summary>#548: the other landable bodies of the system, capped to the most prominent ones.</summary>
        private static List<NetBody> PickSkyCandidates(StarMapData map, NetStarSystem system, NetBody current, string anchorId)
        {
            // Collect candidates first and CAP them (#548): an archetype system can carry many moons, and
            // every sky body costs a sphere + a texture bake per world load. Keep the most prominent ones
            // (apparent size ≈ real size / real distance); the far tail wouldn't read as more than a dot.
            const int MaxSkyBodies = 14;
            var candidates = new List<NetBody>();
            foreach (var body in system.Bodies)
            {
                bool isLandable = body.Kind is "Planet" or "Moon"
                    || WorldConstants.IsAsteroidType(body.PlanetType);
                if (isLandable && body.Id != map.ActiveLocationId && body.Id != anchorId)
                {
                    candidates.Add(body);
                }
            }

            if (candidates.Count > MaxSkyBodies)
            {
                candidates.Sort((a, b) => Prominence(current, b).CompareTo(Prominence(current, a)));
                candidates.RemoveRange(MaxSkyBodies, candidates.Count - MaxSkyBodies);
            }

            return candidates;
        }

        /// <summary>One body in the sky: its sphere, its material and map, its apparent size, rings and bearing, and its sky cycle.</summary>
        private void AddSkyBody(NetStarSystem system, NetBody body, NetBody current, string anchorId, int part)
        {
            // Deterministic per (current planet, body): the sky choreography is unique to each world. A station
            // keys on its host, so its windows show the host's sky (#1856).
            int h = Hash(anchorId + "|" + body.Id);

            // The body's REAL walkable circumference (incl. its archetype size bias, #549) — sizes the
            // sky disc below, so a 12000 giant genuinely looms larger than a 5000 dwarf. The server's value
            // (#2691: seeded by the world from terrain generation 26), never recomputed here.
            int bodyCirc = BodySize.CircumferenceOf(body);

            var (go, shader) = CreateSkyBodySphere(body);

            float apparent = ApparentSkySize(body, current);
            float baseAz = SkyAzimuth(body, current, h);
            var great = GreatPart(body, anchorId, part, apparent, baseAz, h);

            var (sunHue, planet, tint, mat, washTint) = CreateSkyBodyMaterial(system, body, bodyCirc, shader,
                great != null ? great.MapWidth : OrbitBodyBuilder.MapWidth);

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var (ringMat, ringTint, ringTf) = AttachSkyRing(body, go, great is { IsSmall: false } ? LeastRingedSize : apparent, sunHue);
            if (great != null && ringTf != null)
            {
                great.Reach = 2f * PlanetRings.OuterRadius;
            }

            _bodies.Add(new SkyBody
            {
                Go = go,
                Mat = mat,
                Tint = mat.mainTexture != null ? washTint : tint, // a cached map arrives before this body is listed
                RingMat = ringMat,
                RingTint = ringTint,
                Ring = ringTf,
                RingBase = ringTf != null ? ringTf.localRotation : Quaternion.identity,
                RingDraw = ringTf != null ? ringTf.GetComponent<MeshRenderer>() : null,
                Draw = mr,
                Great = great,
                // Initial rise-time offset spreads the bodies across the day; the authoritative per-system
                // orbital period (signed) then drifts each one relative to the sun → its phase waxes/wanes.
                Phase = (h >> 7) % 1000 / 1000f,
                OrbitPeriodDays = body.OrbitPeriodDays,
                BaseAz = baseAz,
                Peak = PeakOf(h),
                Sweep = SweepOf(h),
                Size = apparent,
                BodyId = body.Id,
                Planet = planet,
            });
        }

        /// <summary>The body's sphere (the orbit globe mesh, no collider) under this view, and the shader its material uses.</summary>
        private (GameObject go, Shader shader) CreateSkyBodySphere(NetBody body)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "SkyBody_" + body.Id;
            go.GetComponent<MeshFilter>().sharedMesh = FxKit.GlobeMesh; // #3127: the orbit globe, no wedges at the poles
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            go.transform.SetParent(transform, true);
            var shader = Shader.Find("BlocksBeyondTheStars/SkyBodyPhase")
                ?? Shader.Find("BlocksBeyondTheStars/LitColor") ?? Shader.Find("Unlit/Color");
            return (go, shader);
        }

        /// <summary>The body's material: the data-driven flat colour washed toward the star's hue, then its real map when the bake is
        /// ready (#2172, #3128).</summary>
        private (Color sunHue, BlocksBeyondTheStars.Shared.Definitions.PlanetType planet, Color tint, Material mat, Color washTint)
            CreateSkyBodyMaterial(NetStarSystem system, NetBody body, int bodyCirc, Shader shader, int mapWidth)
        {
            // Match the orbit/space view: a known planet type gets its REAL generated world map as a texture
            // (seas/ground/this world's vegetation), washed a touch toward the system star's hue, so the same body
            // reads the same from the surface as from orbit. The bake is keyed identically to the space view (so
            // it is shared) and runs off the main thread (#2172): the disc starts in the data-driven flat colour
            // and takes the map when it is ready.
            string locationKey = PlanetOrbitLook.LocationKeyFor(system.Name, body.Name);
            Color sunHue = SunHue();
            var planet = Game.Content?.GetPlanet(body.PlanetType ?? string.Empty);
            Color ground = PlanetOrbitLook.GroundColor(
                Game.Content, Game.Atlas, Game.WorldSeed, locationKey, body.PlanetType, TintFor(body.PlanetType),
                body.Id, Game.TerrainGeneration); // generation 48: in the world's harmony, like the baked map
            Color tint = Color.Lerp(ground, ground * sunHue, 0.35f);
            var mat = new Material(shader) { color = ShaderColor.Srgb(tint) };
            Color washTint = Color.Lerp(Color.white, sunHue, 0.35f); // light star-hue wash over the real map
            if (planet != null)
            {
                bool cratered = body.Kind == "Moon" && planet.IsAirless; // the server's rule for airless moons
                var request = WorldMinimap.MakeRequest(Game.Content, Game.Atlas, Game.WorldSeed, locationKey, body.PlanetType,
                    bodyCirc, mapWidth, mapWidth / 2, body.Id, Game.Terrain, cratered);
                WorldMinimap.RequestGlobe(request, (tex, _) => // #3128: the map with polar caps, as in orbit
                {
                    if (mat == null)
                    {
                        return;
                    }

                    mat.mainTexture = tex;
                    mat.mainTextureScale = Vector2.one;
                    foreach (var sb in _bodies)
                    {
                        if (sb.Mat == mat)
                        {
                            sb.Tint = washTint; // the per-frame brightness multiplies this
                        }
                    }
                });
            }

            return (sunHue, planet, tint, mat, washTint);
        }

        /// <summary>The body's apparent size from its real circumference over its real system-space distance (#549, #3970).</summary>
        private static float ApparentSkySize(NetBody body, NetBody current)
        {
            // Apparent size from REAL system-space distance: the body's true circumference (not just a
            // per-class band — #549: a 12000 giant should dwarf a 5000 world) divided by how far the body
            // is from the world we stand on. A moon's parent planet sits ~90-145 units away → it fills a
            // chunk of the sky; a neighbour planet hundreds of units out → a small disc; from an asteroid,
            // nearby planets/moons loom accordingly. 0.004 keeps the classic per-class midpoints
            // (asteroid ~10, moon ~18, planet ~39).
            // #3970: a body with a fixed drawn size (Sol's giants) looms by that size, not by its walkable one.
            float radius = 5f + BodySize.ApparentCircumferenceOf(body) * 0.004f;
            float dist = 600f; // fallback when coords are missing
            if (current != null)
            {
                float dx = body.SystemX - current.SystemX;
                float dy = body.SystemY - current.SystemY;
                float dz = body.SystemZ - current.SystemZ;
                dist = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            }

            float bodyScale = GameLook.BodyScale; // larger bodies in the sky
            float apparent = Mathf.Clamp(250f * radius / Mathf.Max(dist, 40f) * bodyScale, 4f, 120f * bodyScale);
            return apparent;
        }

        /// <summary>The apparent size from which a ringed body shows its ring.</summary>
        private const float LeastRingedSize = 14f;

        /// <summary>#596: the shared ring disc for a ringed body that looks large enough.</summary>
        private static (Material ringMat, Color ringTint, Transform ringTf) AttachSkyRing(NetBody body, GameObject go, float apparent,
            Color sunHue)
        {
            // Planetary rings (#596): attach the shared ring disc — it inherits the sphere's per-frame
            // position/scale. Only above ~14 units apparent size; a smaller disc mips the bands to mush.
            Material ringMat = null;
            Color ringTint = Color.clear;
            Transform ringTf = null;
            if (body.RingSeed != 0 && apparent >= LeastRingedSize)
            {
                var ringGo = PlanetRings.Attach(go.transform, body.RingSeed, sunHue, 0.6f, RingBand.SkyRenderQueue, out ringMat);
                ringTf = ringGo != null ? ringGo.transform : null;
                ringTint = PlanetRings.TintFor(body.RingSeed, sunHue);
            }

            return (ringMat, ringTint, ringTf);
        }

        /// <summary>The compass bearing of the body's real position relative to us, with a small hashed jitter.</summary>
        private static float SkyAzimuth(NetBody body, NetBody current, int h)
        {
            // Where in the sky it sits: the compass bearing of its REAL position relative to us, so each
            // body genuinely hangs in its own direction (this is what kills the vertical-line stacking the
            // old raw-hash azimuth caused). A small hashed jitter separates any two near-co-directional
            // bodies; a fallback bearing covers missing coords.
            float baseAz;
            if (current != null)
            {
                float adx = body.SystemX - current.SystemX;
                float adz = body.SystemZ - current.SystemZ;
                baseAz = Mathf.Atan2(adx, adz) * Mathf.Rad2Deg + ((h % 37) - 18);
            }
            else
            {
                baseAz = (h >> 3) % 360;
            }

            return baseAz;
        }

        /// <summary>How prominent <paramref name="b"/> looks from <paramref name="current"/>: its drawn size over its distance.</summary>
        private static float Prominence(NetBody current, NetBody b)
        {
            float d = 600f;
            if (current != null)
            {
                float dx = b.SystemX - current.SystemX, dy = b.SystemY - current.SystemY, dz = b.SystemZ - current.SystemZ;
                d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            }

            return BodySize.ApparentCircumferenceOf(b) / Mathf.Max(d, 40f); // #2691, #3970: the size the body is drawn at
        }

        /// <summary>The body a station orbits (#1856): its <c>ParentId</c> when the server set one (player
        /// stations carry their host), else the nearest planet/moon of the system by system-space distance
        /// (procedural stations share their host's coordinates). Null when the system holds no such body.</summary>
        private static NetBody HostBodyOf(NetStarSystem system, NetBody station)
        {
            if (!string.IsNullOrEmpty(station.ParentId))
            {
                foreach (var body in system.Bodies)
                {
                    if (body.Id == station.ParentId)
                    {
                        return body;
                    }
                }
            }

            NetBody nearest = null;
            float bestSq = float.MaxValue;
            foreach (var body in system.Bodies)
            {
                if (body.Kind != "Planet" && body.Kind != "Moon")
                {
                    continue;
                }

                float dx = body.SystemX - station.SystemX, dy = body.SystemY - station.SystemY, dz = body.SystemZ - station.SystemZ;
                float dsq = dx * dx + dy * dy + dz * dz;
                if (dsq < bestSq)
                {
                    bestSq = dsq;
                    nearest = body;
                }
            }

            return nearest;
        }

        /// <summary>Sky tint per planet type — fallback only (the data-driven
        /// <see cref="PlanetOrbitLook.GroundColor"/> is the primary source).</summary>
        private static Color TintFor(string planetType) => (planetType ?? string.Empty).ToLowerInvariant() switch
        {
            "ice" or "tundra" => new Color(0.82f, 0.90f, 0.96f),
            "lava" or "volcanic" => new Color(0.72f, 0.32f, 0.20f),
            "desert" or "salt_flats" or "savanna" => new Color(0.85f, 0.72f, 0.48f),
            "jungle" or "forest" or "swamp" => new Color(0.42f, 0.62f, 0.38f),
            "ocean" => new Color(0.32f, 0.50f, 0.78f),
            "crystal" or "crystal_living" => new Color(0.62f, 0.82f, 0.88f),
            "fungal" or "corrupted" => new Color(0.62f, 0.48f, 0.72f),
            "ashen" => new Color(0.45f, 0.42f, 0.42f),
            "asteroid" => new Color(0.55f, 0.52f, 0.48f),
            "asteroid_metallic" => new Color(0.42f, 0.41f, 0.44f),
            "asteroid_icy" => new Color(0.76f, 0.86f, 0.92f),
            "asteroid_carbon" => new Color(0.26f, 0.25f, 0.24f),
            "asteroid_crystal" => new Color(0.62f, 0.82f, 0.88f),
            "skylands" or "highland" => new Color(0.62f, 0.72f, 0.66f),
            _ => new Color(0.62f, 0.58f, 0.52f), // rocky + unknown
        };

        /// <summary>The system star's colour normalised to a pure hue (brightness removed), so it tints the body
        /// without darkening it — same light star-hue wash the orbit/space view applies. White when unknown.</summary>
        private Color SunHue()
        {
            int packed = Game?.Environment != null ? Game.Environment.SunColor : 0xFFF6E8;
            var c = new Color(((packed >> 16) & 0xFF) / 255f, ((packed >> 8) & 0xFF) / 255f, (packed & 0xFF) / 255f);
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return m > 0.001f ? new Color(c.r / m, c.g / m, c.b / m) : Color.white;
        }

        private static int Hash(string s)
        {
            int h = 0;
            foreach (char c in s ?? string.Empty)
            {
                h = h * 31 + c;
            }

            return h & 0x7fffffff;
        }
    }
}
