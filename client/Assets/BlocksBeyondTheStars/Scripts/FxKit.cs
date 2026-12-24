// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The shared effect toolkit of the VFX overhaul (#2152) — every weapon, scanner, mining, gadget and flight effect
    /// is built from these parts instead of spawning its own GameObjects, ParticleSystems and Materials:
    /// <list type="bullet">
    /// <item><b>Shared emitters</b>: one world-space <see cref="ParticleSystem"/> per particle kind (<see cref="Kind"/>),
    /// fed through <see cref="ParticleSystem.Emit(ParticleSystem.EmitParams, int)"/> — no GameObject churn, one draw call
    /// per kind, a budget per quality preset.</item>
    /// <item><b>Cached materials</b>: one per shader + style (+ colour where a colour must be baked in), never one per spawn
    /// (the old <c>WeaponFx.Mat</c> / <c>SpaceView.Unlit</c> leaked a Material per effect cube, #2151).</item>
    /// <item><b>Pooled renderers</b> for beams (LineRenderer + <c>FxBeam</c>), rings (<c>FxRing</c> quads), shells
    /// (<c>FxShell</c> spheres) and holograms (<c>FxHolo</c> cubes), animated by a single tween list.</item>
    /// <item><b>Density</b>: every count goes through <see cref="Scaled"/> (quality preset × Reduced effects), and every
    /// large flash through <see cref="FlashScale"/> (the Reduce-flashes setting, XAG 118 / WCAG 2.3.1).</item>
    /// </list>
    /// Render-only: nothing here touches game state. Lives on the world root (WorldRig); <see cref="Ensure"/> creates a
    /// stand-alone host for callers outside a world.
    /// </summary>
    public sealed partial class FxKit : MonoBehaviour
    {
        public static FxKit Instance { get; private set; }

        /// <summary>The live kit, created on demand (a world rig normally adds it up front).</summary>
        public static FxKit Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            var go = new GameObject("FxKit");
            var kit = go.AddComponent<FxKit>();
            if (Instance == null)
            {
                Instance = kit; // edit mode (an off-screen preview): Awake has not run
            }

            return kit;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            Instance = null;
            FxLights.Reset();
            FxScanWave.Stop();
            _tweens.Clear();
        }

        // ---------------------------------------------------------------- configuration

        public static QualityPreset Preset { get; private set; } = QualityPreset.Medium;
        public static bool ReducedEffects { get; private set; }

        /// <summary>Screen-shake strength 0..1 (the accessibility slider, default 0.7).</summary>
        public static float ScreenShake { get; private set; } = 0.7f;

        /// <summary>The Reduce-flashes setting: large and full-screen flashes are clamped (photosensitivity).</summary>
        public static bool ReduceFlashes { get; private set; }

        /// <summary>The Camera-motion comfort setting — off flattens every camera shake, kick and FOV punch.</summary>
        public static bool CameraMotion { get; private set; } = true;

        /// <summary>Pushes the player's settings in (world start and every live settings change).</summary>
        public static void Configure(QualityPreset preset, bool reducedEffects, float screenShake, bool reduceFlashes, bool cameraMotion)
        {
            Preset = preset;
            ReducedEffects = reducedEffects;
            ScreenShake = Mathf.Clamp01(screenShake);
            ReduceFlashes = reduceFlashes;
            CameraMotion = cameraMotion;
            FxLights.MaxLights = preset switch
            {
                QualityPreset.Potato => 2,
                QualityPreset.Low => 4,
                _ => FxLights.Slots,
            };
            Instance?.ApplyBudgets();
        }

        /// <summary>Particle density for the current preset (Potato 0.35 … High 1), halved by Reduced effects.</summary>
        public static float Density
        {
            get
            {
                float d = Preset switch
                {
                    QualityPreset.Potato => 0.35f,
                    QualityPreset.Low => 0.6f,
                    QualityPreset.Medium => 0.85f,
                    _ => 1f,
                };
                return ReducedEffects ? d * 0.5f : d;
            }
        }

        /// <summary>A particle count scaled by <see cref="Density"/> (never below one).</summary>
        public static int Scaled(int count) => Mathf.Max(1, Mathf.RoundToInt(count * Density));

        /// <summary>Brightness factor for large flashes — 1, or a clamp when Reduce flashes is on.</summary>
        public static float FlashScale => ReduceFlashes ? 0.35f : 1f;

        /// <summary>True when the optional extra layers (secondary sparks, afterimages, smoke) are worth drawing.</summary>
        public static bool Rich => Preset >= QualityPreset.Medium && !ReducedEffects;

        /// <summary>Linear colour for a mesh/particle stream from an sRGB-authored colour (the project renders Linear).</summary>
        public static Color Lin(Color c) => ShaderColor.Srgb(c);

        // ---------------------------------------------------------------- shared emitters

        /// <summary>The shared particle kinds. Each is ONE world-space ParticleSystem.</summary>
        public enum Kind
        {
            /// <summary>Additive streaks stretched along their velocity, falling under gravity (impacts, drills).</summary>
            Sparks,

            /// <summary>Additive soft dots without gravity (sparkles, data motes, embers, trails).</summary>
            Motes,

            /// <summary>Additive glow cards that swell and fade fast (muzzle flashes, impact flashes, cores).</summary>
            Glow,

            /// <summary>Alpha-blended dust that drifts out and settles.</summary>
            Dust,

            /// <summary>Alpha-blended soft puffs that rise and grow (smoke, steam, the defeat puff). Since #3274 textured,
            /// sun-lit and eroding (<c>ParticleSmoke</c>), each turning slowly; a speed limit drags fast puffs to a drift.</summary>
            Smoke,

            /// <summary>Lit mesh cubes tumbling under gravity (block chips, robot parts, rubble).</summary>
            Debris,

            /// <summary>Lit mesh cubes tumbling WITHOUT gravity (space rubble, wreck parts).</summary>
            DebrisFloat,

            /// <summary>Big, long-lived smoke puffs for tall columns (#3277: volcano craters): the <see cref="Smoke"/> look
            /// without its speed limit or lift — they keep the velocity they were given and swell a lot.</summary>
            Plume,

            /// <summary>Alpha-blended streaks stretched along their velocity, falling under gravity (#3275: a geyser's
            /// water droplets). Unlike <see cref="Sparks"/> they do not glow.</summary>
            Spray,

            /// <summary>Additive firework stars (#4105): stretched, slowed by drag, sinking under light gravity, cooling as
            /// they burn out (<c>FxKit.Firework.cs</c>).</summary>
            Firework,

            /// <summary>The <see cref="Firework"/> stars with light trails — only where <see cref="FireworkTrails"/>.</summary>
            FireworkTrail,
        }

        private readonly Dictionary<Kind, ParticleSystem> _emitters = new Dictionary<Kind, ParticleSystem>();

        private static readonly Dictionary<Kind, int> BaseBudget = new Dictionary<Kind, int>
        {
            [Kind.Sparks] = 600,
            [Kind.Motes] = 700,
            [Kind.Glow] = 160,
            [Kind.Dust] = 300,
            [Kind.Smoke] = 240, // #3274/#3275: + the vents' steady steam and eruptions
            [Kind.Debris] = 220,
            [Kind.DebrisFloat] = 160,
            [Kind.Plume] = 140,
            [Kind.Spray] = 240,
            [Kind.Firework] = 720, // #4105: four big bursts at once at High
            [Kind.FireworkTrail] = 360,
        };

        /// <summary>Emits ONE particle of <paramref name="kind"/>. Colours are sRGB-authored (converted here).</summary>
        public static void Emit(Kind kind, Vector3 position, Vector3 velocity, float size, float life, Color color)
        {
            if (GameLook.TexturedDebris && (kind == Kind.Debris || kind == Kind.DebrisFloat))
            {
                EmitDebris(kind, position, velocity, size, life, color, default); // A plain cube, its tile data cleared
                return;
            }

            var ps = Ensure().Emitter(kind);
            if (ps == null)
            {
                return;
            }

            EmitLinear(ps, kind, position, velocity, size, life, Lin(color));
        }

        /// <summary>The emission itself, with the colour already linear (the textured debris of FxKit.Debris.cs hands a
        /// world tint straight through).</summary>
        private static void EmitLinear(ParticleSystem ps, Kind kind, Vector3 position, Vector3 velocity, float size, float life, Color linear)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize = size,
                startLifetime = Mathf.Max(0.02f, life),
                startColor = linear,
                applyShapeToPosition = false,
            };
            if (kind == Kind.Debris || kind == Kind.DebrisFloat)
            {
                ep.rotation3D = new Vector3(UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f));
                ep.angularVelocity3D = UnityEngine.Random.insideUnitSphere * 540f;
            }
            else if (kind == Kind.Smoke || kind == Kind.Plume)
            {
                // #3274: every puff at its own angle, turning slowly (the big column puffs slower still).
                ep.rotation = UnityEngine.Random.Range(0f, 360f);
                ep.angularVelocity = UnityEngine.Random.Range(-1f, 1f) * (kind == Kind.Plume ? 9f : 22f);
            }

            ps.Emit(ep, 1);
        }

        /// <summary>A burst of <paramref name="count"/> (density-scaled) particles flung out of a point inside a cone
        /// around <paramref name="direction"/> (zero = all around).</summary>
        public static void Burst(Kind kind, Vector3 at, int count, Vector3 direction, float coneDegrees, float speedMin, float speedMax,
            float sizeMin, float sizeMax, float lifeMin, float lifeMax, Color color, Color? color2 = null)
        {
            int n = Scaled(count);
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = direction.sqrMagnitude > 1e-6f
                    ? RandomInCone(direction.normalized, coneDegrees)
                    : UnityEngine.Random.onUnitSphere;
                var c = color2.HasValue ? Color.Lerp(color, color2.Value, UnityEngine.Random.value) : color;
                Emit(kind, at, dir * UnityEngine.Random.Range(speedMin, speedMax), UnityEngine.Random.Range(sizeMin, sizeMax),
                    UnityEngine.Random.Range(lifeMin, lifeMax), c);
            }
        }

        /// <summary>A soft glow card at a point (muzzle / impact flash): additive, swells and fades within <paramref name="life"/>.</summary>
        public static void Flash(Vector3 at, Color color, float size, float life = 0.12f)
            => Emit(Kind.Glow, at, Vector3.zero, size, life, color);

        /// <summary>A random direction within <paramref name="degrees"/> of <paramref name="axis"/>.</summary>
        public static Vector3 RandomInCone(Vector3 axis, float degrees)
        {
            var rot = Quaternion.FromToRotation(Vector3.forward, axis);
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = Mathf.Tan(Mathf.Clamp(degrees, 0f, 89f) * Mathf.Deg2Rad) * Mathf.Sqrt(UnityEngine.Random.value);
            return (rot * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 1f)).normalized;
        }

        private ParticleSystem Emitter(Kind kind)
        {
            if (_emitters.TryGetValue(kind, out var ps) && ps != null)
            {
                return ps;
            }

            ps = BuildEmitter(kind);
            _emitters[kind] = ps;
            return ps;
        }

        private void ApplyBudgets()
        {
            foreach (var kv in _emitters)
            {
                if (kv.Value != null)
                {
                    var main = kv.Value.main;
                    main.maxParticles = Mathf.Max(16, Mathf.RoundToInt(BaseBudget[kv.Key] * Mathf.Max(0.35f, Density)));
                }
            }
        }

        private ParticleSystem BuildEmitter(Kind kind)
        {
            Material mat = MaterialFor(kind);
            if (mat == null)
            {
                return null;
            }

            bool debris = kind == Kind.Debris || kind == Kind.DebrisFloat;
            var go = new GameObject("Fx" + kind);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ConfigureModules(ps, kind, debris);
            ConfigureRenderer(go.GetComponent<ParticleSystemRenderer>(), kind, mat);
            if (debris)
            {
                ConfigureDebrisTiles(ps, go.GetComponent<ParticleSystemRenderer>()); // a tile piece per cube
            }

            ps.Play();
            return ps;
        }

        /// <summary>The particle system's modules for a kind — budget, gravity, lifetime colour and size, the debris'
        /// own rotation and the smoke's drag — set while it is stopped, before the renderer is configured.</summary>
        private void ConfigureModules(ParticleSystem ps, Kind kind, bool debris)
        {
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(16, Mathf.RoundToInt(BaseBudget[kind] * Mathf.Max(0.35f, Density)));
            main.gravityModifier = GravityFor(kind);
            if (debris)
            {
                main.startRotation3D = true;
                main.startSize3D = false;
            }

            var em = ps.emission;
            em.enabled = false; // everything comes through Emit()

            var shape = ps.shape;
            shape.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(IsFirework(kind) ? FireworkGradient() : AlphaOverLifetime(kind));

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = SizeOverLifetime(kind);

            if (debris)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = false; // angular velocity comes per particle through EmitParams
            }

            if (IsFirework(kind))
            {
                ConfigureFireworkModules(ps, kind); // #4105: drag (and the trails)
            }

            if (kind == Kind.Smoke || kind == Kind.Dust)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 0.6f;
                limit.dampen = 0.08f;
            }
        }

        /// <summary>The material a kind draws with (null when its shader is missing from the build).</summary>
        private static Material MaterialFor(Kind kind) => kind switch
        {
            Kind.Debris or Kind.DebrisFloat => DebrisMaterial(),
            Kind.Smoke or Kind.Plume => SmokeMaterial(),
            Kind.Dust => SoftAlphaMaterial(),
            Kind.Spray => StreakMaterial(),
            Kind.Glow => GlowMaterial(),
            Kind.Sparks => SparkStreakMaterial(),
            Kind.Firework or Kind.FireworkTrail => FireworkMaterial(),
            _ => SparkMaterial(),
        };

        private static float GravityFor(Kind kind) => kind switch
        {
            Kind.Sparks => 1.1f,
            Kind.Dust => 0.18f,
            Kind.Smoke => -0.06f,
            Kind.Debris => 1.3f,
            Kind.Spray => 1f,
            Kind.Firework or Kind.FireworkTrail => 0.3f, // #4105: the stars sink once the drag has slowed them
            _ => 0f,
        };

        /// <summary>The colour-over-lifetime gradient: white (the start colour carries the hue) with the kind's alpha curve.</summary>
        private static Gradient AlphaOverLifetime(Kind kind)
        {
            GradientAlphaKey[] alpha = kind switch
            {
                Kind.Glow => new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.35f), new GradientAlphaKey(0f, 1f) },
                Kind.Smoke or Kind.Dust => new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.12f), new GradientAlphaKey(0.45f, 0.6f), new GradientAlphaKey(0f, 1f) },
                Kind.Plume => new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.1f), new GradientAlphaKey(0.6f, 0.55f), new GradientAlphaKey(0f, 1f) },
                Kind.Spray => new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) },
                Kind.Debris or Kind.DebrisFloat => new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) },
                _ => new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) },
            };
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alpha);
            return grad;
        }

        private static ParticleSystem.MinMaxCurve SizeOverLifetime(Kind kind) => kind switch
        {
            Kind.Glow => new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.25f, 1f), new Keyframe(1f, 1.15f))),
            Kind.Smoke => new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 1.8f))),
            Kind.Plume => new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.3f, 1f), new Keyframe(1f, 1.75f))),
            Kind.Dust => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 1.4f)),
            Kind.Spray => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.6f)),
            Kind.Debris or Kind.DebrisFloat => new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f))),
            Kind.Firework or Kind.FireworkTrail => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.55f)),
            _ => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f)),
        };

        private static void ConfigureRenderer(ParticleSystemRenderer r, Kind kind, Material mat)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortMode = ParticleSystemSortMode.None;
            switch (kind)
            {
                case Kind.Debris:
                case Kind.DebrisFloat:
                    r.renderMode = ParticleSystemRenderMode.Mesh;
                    r.mesh = CubeMesh;
                    r.alignment = ParticleSystemRenderSpace.World;
                    break;
                case Kind.Sparks:
                    r.renderMode = ParticleSystemRenderMode.Stretch;
                    r.velocityScale = 0.035f;
                    r.lengthScale = 1.6f;
                    break;
                case Kind.Spray:
                    r.renderMode = ParticleSystemRenderMode.Stretch;
                    r.velocityScale = 0.05f;
                    r.lengthScale = 1.5f;
                    break;
                case Kind.Smoke:
                case Kind.Plume:
                    ConfigureSmokeRenderer(r);
                    break;
                case Kind.Firework:
                case Kind.FireworkTrail:
                    ConfigureFireworkRenderer(r, kind);
                    break;
                default:
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
            }
        }

        // ---------------------------------------------------------------- materials, textures, meshes

        private static Material _sparkMat, _glowMat, _softAlphaMat, _debrisMat;
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static Texture2D _dot, _softDot;
        private static Mesh _cube, _sphere, _quad, _globe;

        /// <summary>Additive soft-dot particle material at a moderate HDR boost (sparks, motes).</summary>
        public static Material SparkMaterial() => _sparkMat != null ? _sparkMat : (_sparkMat = ParticleMat("BlocksBeyondTheStars/Particle", Dot, 2.2f));

        /// <summary>Additive streaks for flying sparks: a firm glowing line — a round dot pulled long only reads as a smear.</summary>
        public static Material SparkStreakMaterial() => _sparkStreakMat != null ? _sparkStreakMat : (_sparkStreakMat = ParticleMat("BlocksBeyondTheStars/Particle", Streak, 2.8f));

        private static Material _sparkStreakMat;

        /// <summary>Additive glow-card material with a strong HDR boost so flashes bloom.</summary>
        public static Material GlowMaterial() => _glowMat != null ? _glowMat : (_glowMat = ParticleMat("BlocksBeyondTheStars/Particle", GlowDot, 3.2f));

        /// <summary>Alpha-blended soft-dot material (dust, smoke).</summary>
        public static Material SoftAlphaMaterial() => _softAlphaMat != null ? _softAlphaMat : (_softAlphaMat = ParticleMat("BlocksBeyondTheStars/ParticleAlpha", SoftDot, 1f));

        /// <summary>Lit vertex-colour material for mesh-particle debris.</summary>
        public static Material DebrisMaterial()
        {
            if (_debrisMat != null)
            {
                return _debrisMat;
            }

            var shader = Shader.Find("BlocksBeyondTheStars/FxDebris") ?? Shader.Find("BlocksBeyondTheStars/VertexColorOpaque");
            if (shader == null)
            {
                return null;
            }

            _debrisMat = new Material(shader) { name = "FxDebris" };
            return _debrisMat;
        }

        private static Material ParticleMat(string shaderName, Texture2D tex, float intensity)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                return null;
            }

            var m = new Material(shader) { mainTexture = tex, name = shaderName + "@" + intensity };
            if (m.HasProperty("_Intensity"))
            {
                m.SetFloat("_Intensity", intensity);
            }

            return m;
        }

        /// <summary>A cached material for <paramref name="shaderName"/>, keyed by <paramref name="key"/>; <paramref name="setup"/>
        /// runs once when it is created. Returns null when the shader is missing from the build.</summary>
        public static Material Cached(string shaderName, string key, Action<Material> setup = null)
        {
            string k = shaderName + "|" + key;
            if (Cache.TryGetValue(k, out var m) && m != null)
            {
                return m;
            }

            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                return null;
            }

            m = new Material(shader) { name = k };
            setup?.Invoke(m);
            Cache[k] = m;
            return m;
        }

        /// <summary>A cached opaque <c>Unlit/Color</c> material per colour (the legacy cube parts and fallbacks).</summary>
        public static Material Unlit(Color srgb)
        {
            var c32 = (Color32)srgb;
            string key = c32.r + "," + c32.g + "," + c32.b;
            return Cached("Unlit/Color", key, m => m.color = Lin(srgb))
                   ?? Cached("BlocksBeyondTheStars/VertexColorOpaque", key);
        }

        /// <summary>A soft round dot with a bright core (sparks, motes).</summary>
        public static Texture2D Dot => _dot != null ? _dot : (_dot = MakeDot(48, 1.8f));

        /// <summary>A wider, softer dot (glow cards, smoke, dust).</summary>
        public static Texture2D SoftDot => _softDot != null ? _softDot : (_softDot = MakeDot(48, 2.6f));

        /// <summary>A light source seen by the eye: a small hot core in a wide faint halo (flashes, glow cards, lamps).</summary>
        public static Texture2D GlowDot => _glowDot != null ? _glowDot : (_glowDot = MakeDot(64, 0f));

        private static Texture2D _glowDot;

        /// <summary>A streak for stretched particles (#2399: rain, sleet, grit): a firm core across its width and soft
        /// ends along it — a soft dot stretched eight times is a faint line with faint ends, which read as no rain.</summary>
        public static Texture2D Streak => _streak != null ? _streak : (_streak = MakeStreak(16, 64));

        /// <summary>Alpha-blended material for stretched streaks (<see cref="Streak"/>); sibling of <see cref="SoftAlphaMaterial"/>.</summary>
        public static Material StreakMaterial() => _streakMat != null ? _streakMat : (_streakMat = ParticleMat("BlocksBeyondTheStars/ParticleAlpha", Streak, 1f));

        private static Texture2D _streak;
        private static Material _streakMat;

        private static Texture2D MakeStreak(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            float cx = (w - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float ends = Mathf.Clamp01(Mathf.Min(v, 1f - v) * 5f); // fades over the outer fifth at each end
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Abs(x - cx) / cx;
                    float across = 1f - d * d;                                   // firm core, rounded edge
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(across) * ends);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D MakeDot(int n, float power)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Clamp01(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c);
                    float a = power > 0f
                        ? Mathf.Pow(Mathf.Clamp01(1f - d), power)
                        : Mathf.Clamp01((0.8f * Mathf.Exp(-26f * d * d)) + (0.42f * Mathf.Pow(Mathf.Clamp01(1f - d), 2.6f))); // 0 = the glow's own profile
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        public static Mesh CubeMesh => _cube != null ? _cube : (_cube = PrimitiveMesh(PrimitiveType.Cube));

        public static Mesh SphereMesh => _sphere != null ? _sphere : (_sphere = PrimitiveMesh(PrimitiveType.Sphere));

        /// <summary>A unit quad in the XY plane (normal −Z), UV 0..1.</summary>
        public static Mesh QuadMesh => _quad != null ? _quad : (_quad = PrimitiveMesh(PrimitiveType.Quad));

        /// <summary>The planet globe (#3127): radius 0.5 like <see cref="SphereMesh"/>, 48 × 24 segments, a pole vertex
        /// per segment so the equirect planet map runs into the poles without the primitive's sheared wedges
        /// (<see cref="GlobeMeshData"/> has the layout). Worn by the orbit planets with their haze and cloud shell and by
        /// the bodies in the surface sky; <see cref="PlanetWeatherVisuals"/> measures its mapping. FX pulses keep
        /// <see cref="SphereMesh"/>.</summary>
        public static Mesh GlobeMesh => _globe != null ? _globe : (_globe = BuildGlobeMesh());

        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
            return mesh;
        }

        private static Mesh BuildGlobeMesh()
        {
            var data = GlobeMeshData.Build(GlobeMeshData.DefaultLonSegments, GlobeMeshData.DefaultLatSegments);
            int n = data.VertexCount;
            var vertices = new Vector3[n];
            var normals = new Vector3[n];
            var uvs = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                vertices[i] = new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]);
                normals[i] = new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]);
                uvs[i] = new Vector2(data.Uvs[i * 2], data.Uvs[i * 2 + 1]);
            }

            var mesh = new Mesh { name = "Globe" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = data.Triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- pooled renderers

        private readonly Stack<LineRenderer> _beamPool = new Stack<LineRenderer>();
        private readonly Stack<MeshRenderer> _meshPool = new Stack<MeshRenderer>();
        private static MaterialPropertyBlock _mpb;

        public static MaterialPropertyBlock Block => _mpb ??= new MaterialPropertyBlock();

        /// <summary>A pooled LineRenderer (world space, Tile texture mode, no shadows) with <paramref name="material"/>.
        /// Give it back with <see cref="ReleaseBeam"/>.</summary>
        public LineRenderer RentBeam(Material material)
        {
            LineRenderer lr = null;
            while (_beamPool.Count > 0 && lr == null)
            {
                lr = _beamPool.Pop();
            }

            if (lr == null)
            {
                var go = new GameObject("FxBeam");
                go.transform.SetParent(transform, false);
                lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.textureMode = LineTextureMode.Tile;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.numCapVertices = 2;
                lr.alignment = LineAlignment.View;
            }

            lr.gameObject.SetActive(true);
            lr.sharedMaterial = material;
            lr.positionCount = 2;
            return lr;
        }

        public void ReleaseBeam(LineRenderer lr)
        {
            if (lr == null)
            {
                return;
            }

            lr.gameObject.SetActive(false);
            _beamPool.Push(lr);
        }

        /// <summary>A pooled MeshRenderer showing <paramref name="mesh"/> with <paramref name="material"/>; per-instance
        /// values go through <see cref="Block"/>. Give it back with <see cref="ReleaseMesh"/>.</summary>
        public MeshRenderer RentMesh(Mesh mesh, Material material)
        {
            MeshRenderer mr = null;
            while (_meshPool.Count > 0 && mr == null)
            {
                mr = _meshPool.Pop();
            }

            if (mr == null)
            {
                var go = new GameObject("FxMesh");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            mr.GetComponent<MeshFilter>().sharedMesh = mesh;
            mr.sharedMaterial = material;
            mr.SetPropertyBlock(null);
            mr.transform.SetParent(transform, false);
            mr.transform.localScale = Vector3.one;
            mr.transform.rotation = Quaternion.identity;
            mr.gameObject.SetActive(true);
            return mr;
        }

        public void ReleaseMesh(MeshRenderer mr)
        {
            if (mr == null)
            {
                return;
            }

            mr.SetPropertyBlock(null);
            mr.gameObject.SetActive(false);
            mr.transform.SetParent(transform, false);
            _meshPool.Push(mr);
        }

        // ---------------------------------------------------------------- tweens

        private sealed class Tween
        {
            public float Age;
            public float Duration;
            public Action<float> Step;
            public Action Done;
            public UnityEngine.Object Owner;
            public bool HasOwner;
        }

        private readonly List<Tween> _tweens = new List<Tween>();
        private readonly List<Tween> _adding = new List<Tween>();

        /// <summary>Runs <paramref name="step"/>(t = 0..1) every frame for <paramref name="duration"/> seconds, then
        /// <paramref name="done"/>. With an <paramref name="owner"/>, the tween stops silently once the owner is destroyed.</summary>
        public static void Animate(float duration, Action<float> step, Action done = null, UnityEngine.Object owner = null)
        {
            var kit = Ensure();
            kit._adding.Add(new Tween { Duration = Mathf.Max(0.0001f, duration), Step = step, Done = done, Owner = owner, HasOwner = owner != null });
        }

        /// <summary>Runs <paramref name="action"/> after <paramref name="seconds"/>.</summary>
        public static void Delay(float seconds, Action action, UnityEngine.Object owner = null)
            => Animate(Mathf.Max(0.0001f, seconds), null, action, owner);

        private void Update()
        {
            if (_adding.Count > 0)
            {
                _tweens.AddRange(_adding);
                _adding.Clear();
            }

            float dt = Time.deltaTime;
            for (int i = _tweens.Count - 1; i >= 0; i--)
            {
                var tw = _tweens[i];
                if (tw.HasOwner && tw.Owner == null)
                {
                    _tweens.RemoveAt(i);
                    continue;
                }

                tw.Age += dt;
                float t = Mathf.Clamp01(tw.Age / tw.Duration);
                try
                {
                    tw.Step?.Invoke(t);
                    if (t >= 1f)
                    {
                        _tweens.RemoveAt(i);
                        tw.Done?.Invoke();
                    }
                }
                catch (Exception e)
                {
                    _tweens.Remove(tw);
                    Debug.LogWarning("[FxKit] effect step failed: " + e.Message);
                }
            }

            FxScanWave.Tick(dt);
        }

        private void LateUpdate()
        {
            FxLights.Upload(Camera.main != null ? Camera.main.transform.position : Vector3.zero, Time.deltaTime);
        }

        // ---------------------------------------------------------------- composite helpers

        /// <summary>A layered beam from <paramref name="from"/> to <paramref name="to"/> that fades over <paramref name="life"/>.
        /// <paramref name="material"/> comes from <see cref="BeamMaterial"/>.</summary>
        public static void Beam(Vector3 from, Vector3 to, Color color, float width, float life, Material material, Func<Vector3> follow = null)
        {
            if (material == null)
            {
                return;
            }

            var kit = Ensure();
            var lr = kit.RentBeam(material);
            var lin = Lin(color);
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            Animate(life, t =>
            {
                if (follow != null)
                {
                    lr.SetPosition(0, follow());
                }

                float k = 1f - t;
                lr.widthMultiplier = width * Mathf.Lerp(1f, 0.25f, t * t);
                var c = new Color(lin.r, lin.g, lin.b, k * k);
                lr.startColor = c;
                lr.endColor = new Color(c.r, c.g, c.b, c.a * 0.85f);
            }, () => kit.ReleaseBeam(lr), lr);
        }

        /// <summary>The beam styles that are raw energy: filaments wind around their core and they sink softly into what they hit
        /// (desktop, Medium and up). Scan fans, ropes, gates and aiming lines keep the plain beam.</summary>
        private static readonly HashSet<string> StrandedBeams = new HashSet<string>
        {
            "laser", "rail", "arc", "mining_beam", "held_beam", "giant_laser", "energy_arrow", "engine_core",
            "heavy_beam", "drill_beam", "ion_arc", "hostile_heavy", "hostile_mega", "wormholearc",
        };

        /// <summary>The FxBeam material for a beam look; one per style key.</summary>
        public static Material BeamMaterial(string style, Color core, float coreWidth = 0.3f, float noiseScale = 1.2f, float noiseSpeed = 9f,
            float pulse = 0f, float intensity = 2.5f)
        {
            var c32 = (Color32)core;
            return Cached("BlocksBeyondTheStars/FxBeam", style + "/" + c32.r + "," + c32.g + "," + c32.b, m =>
            {
                m.SetColor("_Color2", Lin(core));
                m.SetFloat("_CoreWidth", coreWidth);
                m.SetFloat("_NoiseScale", noiseScale);
                m.SetFloat("_NoiseSpeed", noiseSpeed);
                m.SetFloat("_Pulse", pulse);
                m.SetFloat("_Intensity", intensity);
                m.SetFloat("_Strands", HighDetails.DesktopClass && StrandedBeams.Contains(style) ? 1f : 0f);
            });
        }

        /// <summary>An expanding ring: flat on a surface (<paramref name="normal"/> set) or facing the camera (normal zero).</summary>
        public static void Ring(Vector3 at, Vector3 normal, Color color, float startRadius, float endRadius, float life,
            float thickness = 0.12f, float fill = 0.06f, float lines = 0f, float intensity = 2f)
        {
            var mat = Cached("BlocksBeyondTheStars/FxRing", "ring");
            if (mat == null)
            {
                return;
            }

            var kit = Ensure();
            var mr = kit.RentMesh(QuadMesh, mat);
            var tr = mr.transform;
            tr.position = at;
            bool billboard = normal.sqrMagnitude < 1e-6f;
            var lin = Lin(color);
            Animate(life, t =>
            {
                float e = 1f - (1f - t) * (1f - t); // ease out
                float r = Mathf.Lerp(startRadius, endRadius, e);
                tr.localScale = new Vector3(r * 2f, r * 2f, 1f);
                if (billboard)
                {
                    var cam = Camera.main;
                    if (cam != null)
                    {
                        tr.rotation = Quaternion.LookRotation(tr.position - cam.transform.position);
                    }
                }
                else
                {
                    tr.rotation = Quaternion.LookRotation(-normal);
                }

                var b = Block;
                b.Clear();
                b.SetColor("_Color", new Color(lin.r, lin.g, lin.b, (1f - t) * (1f - t)));
                b.SetFloat("_Thickness", thickness);
                b.SetFloat("_Fill", fill);
                b.SetFloat("_Lines", lines);
                b.SetFloat("_Intensity", intensity);
                mr.SetPropertyBlock(b);
            }, () => kit.ReleaseMesh(mr), mr);
        }

        /// <summary>An expanding fresnel shell (scan pulses, shockwave spheres).</summary>
        public static void Shell(Vector3 at, Color color, float startRadius, float endRadius, float life, float rimPower = 2.5f,
            float fill = 0.02f, float intensity = 1.4f)
        {
            var mat = Cached("BlocksBeyondTheStars/FxShell", "pulse");
            if (mat == null)
            {
                return;
            }

            var kit = Ensure();
            var mr = kit.RentMesh(SphereMesh, mat);
            var tr = mr.transform;
            tr.position = at;
            var lin = Lin(color);
            Animate(life, t =>
            {
                float e = 1f - (1f - t) * (1f - t);
                float r = Mathf.Lerp(startRadius, endRadius, e);
                tr.localScale = Vector3.one * (r * 2f);
                var b = Block;
                b.Clear();
                b.SetColor("_Color", new Color(lin.r, lin.g, lin.b, 1f - t));
                b.SetFloat("_RimPower", rimPower);
                b.SetFloat("_Fill", fill);
                b.SetFloat("_Intensity", intensity);
                mr.SetPropertyBlock(b);
            }, () => kit.ReleaseMesh(mr), mr);
        }
    }
}
