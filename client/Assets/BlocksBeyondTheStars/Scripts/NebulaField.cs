// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A procedural nebula backdrop drawn behind the <see cref="Starfield"/> in deep space, so the void reads
    /// with colour and depth instead of flat black — the biggest single look gap for a space game. A dome of
    /// coloured gas clouds (generated in <c>BlocksBeyondTheStars/Nebula</c>) follows the camera. It is RE-SEEDED
    /// PER STAR SYSTEM — patch positions, hues and cloud density all vary by system id — so jumping between
    /// systems shows a visibly different nebula (the rebuild only happens when the system actually changes).
    /// It fades to full in true space / on airless bodies / inside an orbital station, and on a lived-in planet
    /// it lingers as a faint NIGHT glow, washed out by thick air and gone by day. On the desktop presets from Medium up
    /// the sky is drawn once per system into a cube map (layers of gas, dust, the galaxy's disc) and only looked up
    /// afterwards; elsewhere per-vertex colour places the patches and the shader carves the wisps. Additive + ZWrite Off, so
    /// ships/asteroids/planets paint over it. Sits just inside the star dome so the stars read in front.
    /// </summary>
    public sealed class NebulaField : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        /// <summary>Menu attract-scene mode: when ≥ 0 the nebula runs WITHOUT a live <see cref="Game"/> at this fixed
        /// brightness (0..1) and a fixed <see cref="MenuSeed"/>, so the shell screens get the same real gas backdrop
        /// the world uses. Default −1 = driven by the game's space/night state + per-system re-seed.</summary>
        public float MenuBrightness = -1f;

        /// <summary>The fixed nebula seed used in menu mode (ignored unless <see cref="MenuBrightness"/> ≥ 0).</summary>
        public int MenuSeed = 1337;

        private static readonly float MaxBrightness = 0.36f; // additive cap — keep the void mostly dark, clouds a soft glow

        /// <summary>The drawn sky: how many clouds lie round it, and the size of one cube face. A 70° view of a 1440p screen
        /// shows about one face, and gas is soft, so 1024 is enough: 25 MB. Medium halves the side: 6 MB.</summary>
        private const int Clouds = 6;
        private const int FaceHigh = 1024;
        private const int FaceMedium = 512;

        /// <summary>One system's three hues: the wide thin gas, the dense gas, and the thin gas of every other cloud. Violet or
        /// magenta stands against teal, azure or ember in each, so that no sky is a single colour; none is a plain green, which
        /// reads as fog, not as gas.</summary>
        private static readonly Vector3[] Hues =
        {
            new Vector3(0.72f, 0.86f, 0.52f), // violet, magenta, teal
            new Vector3(0.63f, 0.80f, 0.51f), // indigo, orchid, teal
            new Vector3(0.79f, 0.94f, 0.55f), // purple, rose, azure
            new Vector3(0.57f, 0.77f, 0.92f), // azure, violet, rose
            new Vector3(0.69f, 0.53f, 0.05f), // indigo, teal, ember
            new Vector3(0.87f, 0.74f, 0.56f), // magenta, violet, azure
            new Vector3(0.52f, 0.62f, 0.85f), // teal, blue, magenta
            new Vector3(0.03f, 0.91f, 0.61f), // ember, rose, blue
        };

        private Transform _dome;
        private MeshFilter _filter;
        private Mesh _mesh;
        private Material _mat;
        private float _brightness;        // smoothed 0..1 fade
        private string _builtForSystem = "\0"; // system id the current dome mesh was seeded for
        private bool _menuBuilt;               // menu mode: the dome was built for _menuSeedBuilt
        private int _menuSeedBuilt;
        private int _seed = 1;                 // what the dome was built for; the drawn sky follows it
        private RenderTexture _sky;            // the drawn sky, null on the tiers that show the plain clouds
        private int _skySeed;                  // the seed the drawn sky holds
        private bool _deepSpace = true;        // no air above: the void shows its own deep blue

        private void Awake()
        {
            var shader = Shader.Find("BlocksBeyondTheStars/Nebula");
            if (shader == null)
            {
                enabled = false;
                return;
            }

            _mat = new Material(shader);

            var go = new GameObject("Nebula");
            go.transform.SetParent(transform, false);
            _filter = go.AddComponent<MeshFilter>();
            _mesh = BuildDomeMesh(1); // placeholder until the current system is known; replaced in LateUpdate
            _filter.sharedMesh = _mesh;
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

        /// <summary>Frees the dome mesh and the material with the field (#2477: the cutscene director's synthetic stages build
        /// a field of their own; the menu backdrop is rebuilt on every visit) — Unity never collects either.</summary>
        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }

            if (_mat != null)
            {
                Destroy(_mat);
            }

            FreeSky();
        }

        private void FreeSky()
        {
            if (_sky != null)
            {
                _sky.Release();
                Destroy(_sky);
                _sky = null;
            }
        }

        private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
        private static readonly int DetailId = Shader.PropertyToID("_Detail");
        private static readonly int DepthId = Shader.PropertyToID("_Depth");
        private static readonly int SkyId = Shader.PropertyToID("_NebulaTex");
        private static readonly int GasAtId = Shader.PropertyToID("_GasAt");
        private static readonly int GasDeepId = Shader.PropertyToID("_GasDeep");
        private static readonly int GasWarmId = Shader.PropertyToID("_GasWarm");
        private static readonly int GasSeedId = Shader.PropertyToID("_GasSeed");
        private static readonly int GasFaceId = Shader.PropertyToID("_GasFace");
        private MeshRenderer _renderer;

        /// <summary>Writes the shader brightness and switches the renderer off while the gas is dark (#1513): the
        /// dome covers the whole sky and its two per-pixel fbm evaluations used to run by day at brightness 0. The sky is drawn
        /// here too, so a system whose gas is never seen costs nothing.</summary>
        private void ApplyBrightness(float value)
        {
            bool visible = value > 0.001f;
            _mat.SetFloat(BrightnessId, value);
            _mat.SetFloat(DetailId, visible && DrawnSkyReady() ? (_deepSpace ? 1f : 0.2f) : 0f); // follows a preset change
            _mat.SetFloat(DepthId, _deepSpace && SpaceLook.Fine ? 1f : 0f);
            if (_renderer != null && _renderer.enabled != visible)
            {
                _renderer.enabled = visible;
            }
        }

        /// <summary>True while the cube map holds this system's sky; draws it when the system, the preset or the graphics device
        /// changed. That is about 6 million pixels of layered noise on High: a few milliseconds of a desktop card, once per
        /// system, in the moment the sky changes anyway.</summary>
        private bool DrawnSkyReady()
        {
            if (!HighDetails.DesktopClass || FxKit.Preset < QualityPreset.Medium)
            {
                FreeSky();
                return false;
            }

            int size = FxKit.Preset >= QualityPreset.High ? FaceHigh : FaceMedium;
            if (_sky != null && _sky.width == size && _sky.IsCreated() && _skySeed == _seed)
            {
                return true;
            }

            int pass = _mat.FindPass("NebulaBake");
            if (pass < 0)
            {
                return false; // the built-in pipeline's shader has only the plain clouds
            }

            if (_sky == null || _sky.width != size)
            {
                FreeSky();
                _sky = NewSky(size);
            }

            if (!_sky.IsCreated() && !_sky.Create())
            {
                return false;
            }

            DrawSky(pass, size);
            _skySeed = _seed;
            _mat.SetTexture(SkyId, _sky);
            return true;
        }

        private static RenderTexture NewSky(int size)
        {
            // Light only, no alpha: the packed float format is half the size of a half-float one.
            const GraphicsFormat packed = GraphicsFormat.B10G11R11_UFloatPack32;
            bool ok = SystemInfo.IsFormatSupported(packed, GraphicsFormatUsage.Render) && SystemInfo.IsFormatSupported(packed, GraphicsFormatUsage.Linear);
            return new RenderTexture(new RenderTextureDescriptor(size, size, ok ? packed : GraphicsFormat.R16G16B16A16_SFloat, 0) { dimension = TextureDimension.Cube })
            {
                name = "Nebula sky",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
        }

        private void DrawSky(int pass, int size)
        {
            var at = new Vector4[Clouds];
            var deep = new Vector4[Clouds];
            var warm = new Vector4[Clouds];
            Vector4 place = PlanSky(new System.Random(_seed), at, deep, warm);
            using (var cmd = new CommandBuffer { name = "Nebula sky" })
            {
                cmd.SetGlobalVectorArray(GasAtId, at);
                cmd.SetGlobalVectorArray(GasDeepId, deep);
                cmd.SetGlobalVectorArray(GasWarmId, warm);
                cmd.SetGlobalVector(GasSeedId, place);
                for (int face = 0; face < 6; face++)
                {
                    cmd.SetRenderTarget(_sky, 0, (CubemapFace)face);
                    cmd.SetGlobalVector(GasFaceId, new Vector4(face, 1f / size, 0f, 0f));
                    cmd.DrawProcedural(Matrix4x4.identity, _mat, pass, MeshTopology.Triangles, 3);
                }

                Graphics.ExecuteCommandBuffer(cmd);
            }
        }

        /// <summary>Where a system's clouds lie and which hues they have, all from its seed. The clouds stand on a spiral round
        /// the whole sphere, turned and shaken at random: a random spread alone leaves half the sky empty in some systems.</summary>
        private static Vector4 PlanSky(System.Random rng, Vector4[] at, Vector4[] deep, Vector4[] warm)
        {
            float Next() => (float)rng.NextDouble();
            Vector3 hues = Hues[rng.Next(Hues.Length)];
            float lean = (Next() - 0.5f) * 0.08f;
            var place = new Vector4(Next() * 60f, Next() * 60f, Next() * 60f, 0f);
            float turn = Next() * 360f;
            Quaternion tilt = Quaternion.Euler(Next() * 180f, Next() * 360f, 0f);
            for (int k = 0; k < at.Length; k++)
            {
                float z = 1f - (((2f * k) + 1f) / at.Length);
                float a = (turn * Mathf.Deg2Rad) + (k * 2.399963f); // the golden angle
                float r = Mathf.Sqrt(1f - (z * z));
                Vector3 dir = tilt * new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), z);
                dir = (dir + new Vector3(Next() - 0.5f, Next() - 0.5f, Next() - 0.5f) * 0.5f).normalized;
                at[k] = new Vector4(dir.x, dir.y, dir.z, 3.2f + (3f * Next()));

                bool other = k % 2 == 1;
                float thin = other ? hues.z : hues.x;
                float dense = other && Next() < 0.5f ? hues.x : hues.y;
                deep[k] = Gas(thin + lean + ((Next() - 0.5f) * 0.05f), 0.80f, 0.62f);
                warm[k] = Gas(dense + lean + ((Next() - 0.5f) * 0.05f), 0.72f, 0.86f);
                deep[k].w = 0.55f + (0.55f * Next());
            }

            return place;
        }

        private static Vector4 Gas(float hue, float saturation, float value)
        {
            hue = Mathf.Repeat(hue, 1f);
            Color c = Color.HSVToRGB(hue > 0.18f && hue < 0.49f ? 0.49f : hue, saturation, value).linear;
            return new Vector4(c.r, c.g, c.b, 0f);
        }

        private void LateUpdate()
        {
            if (_dome == null || Camera == null)
            {
                return;
            }

            // Ride the camera at "infinity", just inside the star dome (0.44 of the far plane) so stars layer
            // in front of the gas. Distance only sets placement — every vertex is a pure direction.
            _dome.SetPositionAndRotation(Camera.transform.position, Quaternion.identity);
            float r = Mathf.Max(200f, Camera.farClipPlane) * 0.44f; // clipping only — the shader draws at the far plane (#1582)
            _dome.localScale = new Vector3(r, r, r);

            // Menu attract scene: no game — build the fixed-seed dome once and hold a fixed brightness. The seed is compared
            // as a number (#2477: the cutscene director's synthetic stages run this mode in-game — no string per frame).
            if (MenuBrightness >= 0f)
            {
                if (!_menuBuilt || MenuSeed != _menuSeedBuilt)
                {
                    _menuBuilt = true;
                    _menuSeedBuilt = MenuSeed;
                    _builtForSystem = "menu:" + MenuSeed;
                    var prev = _mesh;
                    _seed = MenuSeed;
                    _mesh = BuildDomeMesh(MenuSeed);
                    _filter.sharedMesh = _mesh;
                    if (prev != null)
                    {
                        Destroy(prev);
                    }
                }

                _deepSpace = true;
                _brightness = Mathf.Clamp01(MenuBrightness);
                ApplyBrightness(_brightness * MaxBrightness);
                return;
            }

            if (Game == null)
            {
                return;
            }

            // Re-seed the nebula per star system so each system reads distinct (patch positions, hues AND cloud
            // density all vary). Rebuilds only when the system actually changes — a rare event, so the alloc is
            // fine; the old mesh is freed.
            string sysKey = CurrentSystemKey();
            if (sysKey != null && sysKey != _builtForSystem)
            {
                _builtForSystem = sysKey;
                _menuBuilt = false; // the dome is a system's now
                var old = _mesh;
                _seed = StableHash(sysKey);
                _mesh = BuildDomeMesh(_seed);
                _filter.sharedMesh = _mesh;
                if (old != null)
                {
                    Destroy(old);
                }
            }

            // Hard space sky (space view / airless body / station): present instantly, full strength.
            bool spaceSky = Game.SpaceViewActive || !string.IsNullOrEmpty(Game.StationName)
                            || (Game.Environment != null && Game.Environment.SpaceSky) || Game.OnFootInSpace;

            _deepSpace = spaceSky;
            float target;
            if (spaceSky)
            {
                target = Game.SpaceViewActive ? Mathf.Clamp01(Starfield.SkyFade) : 1f; // goes with the stars on the way down and up
                _brightness = target; // no slow fade in true space
            }
            else
            {
                // On a lived-in planet the nebula is only a faint NIGHT glow — invisible by day, and washed out
                // by thick atmosphere (thin air → clearer, thick air → barely there). Mirrors the Starfield's
                // dusk/dawn fade so stars and nebula come and go together.
                float night = NightFactor();
                float air = Game.Environment != null ? Mathf.Clamp01((float)Game.Environment.AtmosphereDensity) : 0.4f;
                target = Mathf.Max(night * Mathf.Lerp(0.55f, 0.12f, air), Game.Views.FarSight is { } sight ? sight.Space01 : 0f); // up in a ship it comes out
                _brightness = Mathf.MoveTowards(_brightness, target, Time.deltaTime * 0.7f);
            }

            ApplyBrightness(_brightness * MaxBrightness * (1f - Sky.UnderwaterSky));
        }

        /// <summary>Night strength 0..1 from the local time of day — mirrors the Starfield's dusk/dawn curve so
        /// the gas only glows once the stars do.</summary>
        private float NightFactor()
        {
            float sunHeight = Mathf.Sin((Game.LocalTimeOfDay - 0.25f) * Mathf.PI * 2f);
            float day = Mathf.Clamp01(sunHeight * 0.5f + 0.5f);
            return Mathf.Clamp01(1f - day * 1.4f);
        }

        /// <summary>The id of the star system the player is currently in (the system whose bodies contain the
        /// active location), or null if the map hasn't arrived yet.</summary>
        private string CurrentSystemKey()
        {
            var map = Game?.StarMap;
            if (map?.Systems == null)
            {
                return null;
            }

            string active = map.ActiveLocationId;
            if (string.IsNullOrEmpty(active))
            {
                return null;
            }

            foreach (var s in map.Systems)
            {
                if (s?.Bodies == null)
                {
                    continue;
                }

                foreach (var b in s.Bodies)
                {
                    if (b.Id == active)
                    {
                        return s.Id;
                    }
                }
            }

            return null;
        }

        private static int StableHash(string s)
        {
            int h = 0;
            foreach (char c in s ?? string.Empty)
            {
                h = h * 31 + c;
            }

            return h & 0x7fffffff;
        }

        /// <summary>Builds a unit UV-sphere dome with a per-vertex nebula tint, SEEDED per star system: a handful
        /// of large coloured patches (count, direction, hue and tightness all from the seed) summed across the
        /// sphere, in cool sci-fi hues rotated by a per-system hue shift. The shader turns this smooth tint
        /// field into wispy clouds via fbm noise.</summary>
        private static Mesh BuildDomeMesh(int seed)
        {
            const int rings = 24;    // latitude bands
            const int sectors = 48;  // longitude segments
            int vCount = (rings + 1) * (sectors + 1);

            var verts = new Vector3[vCount];
            var cols = new Color[vCount];
            var tris = new int[rings * sectors * 6];

            // Per-system variation: patch count, a whole-system hue rotation, and a cloud "tightness" (higher
            // exponent → smaller, sparser blobs; lower → broad, dense gas). Each patch picks a base hue + soft
            // brightness, then the system hue-shift rotates the lot so no two systems share a palette.
            var rng = new System.Random(seed);
            int patches = 4 + rng.Next(4);                          // 4..7 patches
            float densityExp = 5f + (float)rng.NextDouble() * 5f;   // 5..10 — cloud tightness/density
            float hueShift = (float)rng.NextDouble();               // 0..1 system-wide hue rotation
            var pDir = new Vector3[patches];
            var pCol = new Color[patches];
            Color[] palette =
            {
                new Color(0.45f, 0.20f, 0.75f), // violet
                new Color(0.15f, 0.45f, 0.85f), // blue
                new Color(0.15f, 0.70f, 0.65f), // teal
                new Color(0.80f, 0.25f, 0.55f), // magenta
                new Color(0.85f, 0.45f, 0.20f), // faint ember
                new Color(0.30f, 0.35f, 0.80f), // indigo
            };
            for (int p = 0; p < patches; p++)
            {
                pDir[p] = RandomOnSphere(rng);
                pCol[p] = ShiftHue(palette[rng.Next(palette.Length)], hueShift) * (0.55f + 0.45f * (float)rng.NextDouble());
            }

            int vi = 0;
            for (int ring = 0; ring <= rings; ring++)
            {
                float v = (float)ring / rings;        // 0..1 pole-to-pole
                float theta = v * Mathf.PI;            // 0..π
                float sinT = Mathf.Sin(theta), cosT = Mathf.Cos(theta);
                for (int sec = 0; sec <= sectors; sec++)
                {
                    float u = (float)sec / sectors;
                    float phi = u * Mathf.PI * 2f;
                    var dir = new Vector3(sinT * Mathf.Cos(phi), cosT, sinT * Mathf.Sin(phi));
                    verts[vi] = dir;

                    Color c = Color.black;
                    for (int p = 0; p < patches; p++)
                    {
                        float align = Mathf.Clamp01(Vector3.Dot(dir, pDir[p])); // 1 at the patch centre
                        float fall = Mathf.Pow(align, densityExp);              // tightness varies per system
                        c += pCol[p] * fall;
                    }

                    c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                    cols[vi] = c;
                    vi++;
                }
            }

            int ti = 0;
            int stride = sectors + 1;
            for (int ring = 0; ring < rings; ring++)
            {
                for (int sec = 0; sec < sectors; sec++)
                {
                    int a = ring * stride + sec;
                    int b = a + stride;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                }
            }

            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4f); // always in view (we follow the camera)
            return mesh;
        }

        /// <summary>Rotates a colour's hue by <paramref name="shift"/> (0..1) keeping saturation/value — the
        /// per-system recolour that makes each system's nebula its own.</summary>
        private static Color ShiftHue(Color c, float shift)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(Mathf.Repeat(h + shift, 1f), s, v);
        }

        private static Vector3 RandomOnSphere(System.Random rng)
        {
            float z = 2f * (float)rng.NextDouble() - 1f;
            float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            return new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), z);
        }
    }
}
