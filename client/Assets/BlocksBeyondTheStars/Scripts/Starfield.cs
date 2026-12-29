// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A twinkling starfield drawn behind the world. A dome of additive star sprites surrounds the camera
    /// (following its position, scaled to sit just inside the far plane) and fades in when the sky is dark:
    /// out in space, on airless bodies, inside an orbital station (seen through its windows), and at night
    /// on a planet — then fades back out toward noon. Each star pulses on its own phase so the field
    /// shimmers. Opaque geometry drawn afterwards paints over it, so stars only show in open sky.
    /// </summary>
    public sealed class Starfield : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        /// <summary>Menu attract-scene mode: when ≥ 0 the field runs WITHOUT a live <see cref="Game"/> at this fixed
        /// brightness (0..1), so the shell screens get the same real starfield the world uses. Default −1 = driven
        /// by the game's day/space state.</summary>
        public float MenuBrightness = -1f;

        /// <summary>#3140/#3141: how much of the space-view sky the stars may fill (0..1). The flight view's landing descent
        /// fades it out as the destination's sky comes up, the climb out of the clouds fades it back in; 1 otherwise.</summary>
        public static float SkyFade = 1f;

        /// <summary>The desktop presets from Medium up show the fine sky: many faint pinpricks and a star band. The rest show
        /// 1500 larger, evenly spread stars — a pinprick is smaller than one of their pixels.</summary>
        private static bool FineSky => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        /// <summary>The axis of the star band across the sky; Nebula.shader draws its glow and dust around the same one.</summary>
        private static readonly Vector3 BandAxis = new Vector3(0.35f, 0.80f, 0.48f).normalized;

        private const float MaxBrightness = 1.3f; // additive cap (per-star dots, so the sky as a whole stays dark)

        /// <summary>The factor on the fine sky's stars; each star's own brightness is in the mesh.</summary>
        private static readonly float FineGain = 1.3f;

        /// <summary>The share of the fine sky's stars that are big: brighter, with a faint halo and four short rays.</summary>
        private const float BigShare = 0.035f;

        private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
        private static readonly int FineId = Shader.PropertyToID("_Fine");

        private Transform _dome;
        private MeshRenderer _renderer;
        private Material _mat;
        private Texture2D _dot;
        private Mesh _domeMesh;
        private float _brightness; // smoothed 0..1 fade
        private bool _builtFine;   // which sky the mesh was built for

        private void Awake()
        {
            var shader = Shader.Find("BlocksBeyondTheStars/Starfield");
            if (shader == null)
            {
                enabled = false;
                return;
            }

            _builtFine = FineSky;
            _dot = BuildDotTexture();
            _mat = new Material(shader) { mainTexture = _dot };

            var go = new GameObject("Starfield");
            go.transform.SetParent(transform, false);
            _domeMesh = BuildDomeMesh(_builtFine);
            go.AddComponent<MeshFilter>().sharedMesh = _domeMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            _renderer = mr;
            _dome = go.transform;
            ApplyBrightness(0f);
        }

        /// <summary>Frees the dome mesh, the dot texture and the material with the field (#2477: the cutscene director's
        /// synthetic stages build a field of their own; the menu backdrop is rebuilt on every visit) — Unity never collects
        /// them.</summary>
        private void OnDestroy()
        {
            if (_domeMesh != null)
            {
                Destroy(_domeMesh);
            }

            if (_dot != null)
            {
                Destroy(_dot);
            }

            if (_mat != null)
            {
                Destroy(_mat);
            }
        }

        /// <summary>Builds the other sky when the player changed the graphics preset.</summary>
        private void FollowPreset()
        {
            if (_builtFine == FineSky)
            {
                return;
            }

            _builtFine = FineSky;
            Destroy(_domeMesh);
            _domeMesh = BuildDomeMesh(_builtFine);
            _dome.GetComponent<MeshFilter>().sharedMesh = _domeMesh;
        }

        /// <summary>Writes the shader brightness and switches the renderer off entirely while the field is dark
        /// (#1513): the additive sprites (1500, or 3600 fine ones) cover the whole sky and used to be drawn — and shaded — at
        /// brightness 0 all day long on a planet, pure fill rate for nothing.</summary>
        private void ApplyBrightness(float value)
        {
            _mat.SetFloat(BrightnessId, _builtFine ? value * FineGain : value);
            _mat.SetFloat(FineId, _builtFine ? 1f : 0f);
            bool visible = value > 0.001f;
            if (_renderer != null && _renderer.enabled != visible)
            {
                _renderer.enabled = visible;
            }
        }

        private void LateUpdate()
        {
            if (_dome == null || Camera == null)
            {
                return;
            }

            // Sit the dome on the camera so the stars stay at "infinity"; scale it to ride just inside the
            // far plane (which the space view enlarges), keeping the angular star size constant everywhere.
            // The radius is about clipping and star size only: the shader pushes every dome vertex to the far
            // plane (#1582), so opaque geometry BEYOND this radius still covers the stars.
            _dome.SetPositionAndRotation(Camera.transform.position, Quaternion.identity);
            float r = Mathf.Max(200f, Camera.farClipPlane) * 0.45f;
            _dome.localScale = new Vector3(r, r, r);
            FollowPreset();

            // Menu attract scene: no game, just a fixed full-strength field.
            if (MenuBrightness >= 0f)
            {
                _brightness = Mathf.Clamp01(MenuBrightness);
                ApplyBrightness(_brightness * MaxBrightness);
                return;
            }

            if (Game == null)
            {
                return;
            }

            // Out in true space / on an airless body / inside a station the stars are there instantly (no slow
            // fade-in — that's why none seemed to show on entering space); a planet keeps the soft dusk/dawn fade.
            bool hardSky = Game.SpaceViewActive || !string.IsNullOrEmpty(Game.StationName)
                           || (Game.Environment != null && Game.Environment.SpaceSky) || Game.OnFootInSpace;
            float target = Mathf.Max(TargetBrightness(), Game.Views.FarSight is { } sight ? sight.Space01 : 0f); // up in a ship they come out by day

            // Follow rate for the planet dusk/dawn fade. On a planet the target already ramps gradually across
            // twilight (it tracks the sun height, so its speed scales with the world's day length), and this rate
            // only needs to smooth jitter and ease a sudden jump — crossing the terminator on a speeder, or a
            // teleport. Scale it to the day length so a short-day world's quicker dusk still keeps its stars in
            // step, while a long-day world eases in gently; clamped so it never snaps and never crawls.
            float dayLen = Game.Environment != null ? Mathf.Max(30f, Game.Environment.DayLengthSeconds) : 600f;
            float rate = Mathf.Clamp(240f / dayLen, 0.25f, 1.0f);
            _brightness = hardSky ? target : Mathf.MoveTowards(_brightness, target, Time.deltaTime * rate);
            float fade = Game.SpaceViewActive ? Mathf.Clamp01(SkyFade) : 1f;
            // #3414: night sight lights the sky like day, but the stars stay out by the sun's height — a boost keeps their
            // contrast against the brighter sky (never in the flight view, which night sight leaves alone).
            float boost = Game.SpaceViewActive ? 1f : NightSightRules.StarBoost(BioSenses.NightSight);
            // #4089: under water on a planet the stars go out — the dome covers the whole sphere, below the horizon too, and
            // showed through every unstreamed chunk (a deep trench's floor). Sky.UnderwaterSky is 0 under every space sky
            // (flight view, station, airless body), so the stars there stay exactly as they are.
            float underwater = 1f - Sky.UnderwaterSky;
            ApplyBrightness(_brightness * MaxBrightness * fade * boost * underwater);
        }

        /// <summary>How visible the stars should be: full in space / on airless worlds / inside a station,
        /// fading in through dusk to full at deep night on a planet, and out toward noon.</summary>
        private float TargetBrightness()
        {
            bool boarded = !string.IsNullOrEmpty(Game.StationName);
            var env = Game.Environment;
            bool spaceSky = Game.SpaceViewActive || boarded || (env != null && env.SpaceSky) || Game.OnFootInSpace;
            if (spaceSky)
            {
                return 1f;
            }

            // Stars come up as the sun sinks past the horizon and fill in through nautical dusk — matched to Sky's
            // twilight so they rise as the warm horizon glow fades rather than popping on above a still-bright sky.
            // They begin to show just before the sun reaches the horizon (0.12) and reach full once it is ~24° down
            // (-0.4), smoothstepped for a soft wash. Symmetric at dawn: they sink back as the sun climbs out.
            float sunHeight = Mathf.Sin((Game.LocalTimeOfDay - 0.25f) * Mathf.PI * 2f);
            float t = Mathf.Clamp01((0.12f - sunHeight) / 0.52f);
            return t * t * (3f - 2f * t); // full deep-night, gone by well after sunrise
        }

        /// <summary>The sprite of a plain star: a soft round dot (bright core → transparent rim). The fine sky's stars are drawn
        /// by the shader itself.</summary>
        private static Texture2D BuildDotTexture()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Clamp01(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f));
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Builds the unit-sphere dome of star quads (billboarded toward the centre/camera), each
        /// with a colour + per-star twinkle (phase, speed) packed into UV1. The fine sky adds the star's radius in pixels and its
        /// brightness there, and in UV2 its middle and how big it is, so that the shader can lay it out on the screen.</summary>
        private static Mesh BuildDomeMesh(bool fine)
        {
            int count = fine ? 3600 : 1500;
            var verts = new Vector3[count * 4];
            var uvs = new Vector2[count * 4];
            var uv2 = new Vector4[count * 4]; // x = twinkle phase, y = twinkle speed, z = radius in pixels, w = brightness
            var middles = new Vector4[count * 4]; // xyz = the star's middle, w = 0..1 how big
            var cols = new Color[count * 4];
            var tris = new int[count * 6];

            var rng = new System.Random(20260606); // fixed seed → a stable sky
            for (int s = 0; s < count; s++)
            {
                Vector3 dir = RandomOnSphere(rng);
                if (fine && s % 5 < 2)
                {
                    float off = Vector3.Dot(dir, BandAxis);
                    dir = (dir - (BandAxis * (off * 0.82f))).normalized; // two in five crowd into the band
                }

                float roll = (float)rng.NextDouble();
                float big = Mathf.Clamp01((roll - 1f + BigShare) / BigShare);
                var (radius, bright) = FineStarSize(roll * roll * roll, big);
                float h = 0.006f + 0.007f * roll; // angular half-size of a plain star
                Color tint = fine ? FineStarColor(rng) : StarColor(rng);
                float phase = (float)(rng.NextDouble() * Mathf.PI * 2f);
                float speed = 0.6f + 1.8f * (float)rng.NextDouble();

                int v = s * 4;
                PlaceQuad(verts, uvs, v, dir, h);
                for (int k = 0; k < 4; k++)
                {
                    uv2[v + k] = new Vector4(phase, speed, radius, bright);
                    middles[v + k] = new Vector4(dir.x, dir.y, dir.z, big);
                    cols[v + k] = tint;
                }

                int t = s * 6;
                tris[t + 0] = v + 0; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v + 0; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }

            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv2);
            if (fine)
            {
                mesh.SetUVs(2, middles);
            }

            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4f); // always in view (we follow the camera)
            return mesh;
        }

        /// <summary>The fine sky: many faint pinpricks, few bright ones — equal blurred dots read as snow, not as a sky. The radius is
        /// in pixels. Without <see cref="SpaceLook"/> the stars are more alike; a sky keeps the stars it was built with.</summary>
        private static (float Radius, float Bright) FineStarSize(float cube, float big) => SpaceLook.Off
            ? (0.64f + (0.32f * cube) + (0.45f * big), 0.38f + (1.35f * cube) + (2.6f * big))
            : (0.56f + (0.42f * cube) + (0.62f * big), 0.30f + (1.75f * cube) + (3.0f * big));

        private static void PlaceQuad(Vector3[] verts, Vector2[] uvs, int v, Vector3 dir, float h)
        {
            Vector3 up = Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Normalize(Vector3.Cross(up, dir));
            Vector3 up2 = Vector3.Cross(dir, right);
            verts[v + 0] = dir - right * h - up2 * h;
            verts[v + 1] = dir - right * h + up2 * h;
            verts[v + 2] = dir + right * h + up2 * h;
            verts[v + 3] = dir + right * h - up2 * h;
            uvs[v + 0] = new Vector2(0, 0);
            uvs[v + 1] = new Vector2(0, 1);
            uvs[v + 2] = new Vector2(1, 1);
            uvs[v + 3] = new Vector2(1, 0);
        }

        private static Vector3 RandomOnSphere(System.Random rng)
        {
            // Uniform point on the unit sphere (z uniform, azimuth uniform).
            float z = 2f * (float)rng.NextDouble() - 1f;
            float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            return new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), z);
        }

        /// <summary>The fine sky's hues: white, blue-white, yellow, a few orange and deep blue ones. A crisp point can carry more
        /// colour than a blurred dot before the sky looks like confetti.</summary>
        private static Color FineStarColor(System.Random rng)
        {
            double roll = rng.NextDouble();
            if (SpaceLook.Off)
            {
                return roll < 0.45 ? new Color(1f, 1f, 1f)
                    : roll < 0.67 ? new Color(0.70f, 0.82f, 1f)
                    : roll < 0.85 ? new Color(1f, 0.83f, 0.62f)
                    : roll < 0.95 ? new Color(1f, 0.62f, 0.36f)
                    : new Color(0.48f, 0.62f, 1f);
            }

            return roll < 0.38 ? new Color(1f, 1f, 1f)
                : roll < 0.63 ? new Color(0.66f, 0.80f, 1f)
                : roll < 0.83 ? new Color(1f, 0.81f, 0.57f)
                : roll < 0.94 ? new Color(1f, 0.58f, 0.32f)
                : new Color(0.44f, 0.59f, 1f);
        }

        /// <summary>Mostly white stars with a scattering of warm + cool tints, at varied brightness.</summary>
        private static Color StarColor(System.Random rng)
        {
            float b = 0.55f + 0.45f * (float)rng.NextDouble();
            double roll = rng.NextDouble();
            Color c = roll < 0.15 ? new Color(0.75f, 0.83f, 1f)   // blue-white
                    : roll < 0.30 ? new Color(1f, 0.86f, 0.7f)    // warm
                    : new Color(1f, 1f, 1f);                      // white
            return new Color(c.r * b, c.g * b, c.b * b, 1f);
        }
    }
}
