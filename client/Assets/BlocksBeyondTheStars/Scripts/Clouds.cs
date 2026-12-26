// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The surface cloud layer (weather). A two-layer dome of camera-facing cloud billboards drifting
    /// with the wind around the player. There are three cloud archetypes — puffy <b>cumulus</b> and broad flat
    /// <b>stratus</b> low down, thin wispy <b>cirrus</b> high up — each from its own pool of silhouettes
    /// (<see cref="HeapSilhouettes"/>; no two neighbours share one). Each puff drifts at its own speed (near clouds faster),
    /// slowly swells and fades on a lifecycle, and is lit from the real sun direction so it has a bright and a
    /// shadowed side (warm at sunset). Colour, count and opacity come from the authoritative
    /// <see cref="Networking.Messages.WorldEnvironment"/>: each planet has its own base cloud colour + density,
    /// and the live weather thickens/darkens them, raises low storm towers and hides the high cirrus in storms.
    /// Hidden in space, on airless bodies, and on planets with no cloud cover. Built-in/URP, always-included
    /// <c>BlocksBeyondTheStars/Cloud</c> shader.
    /// <para>#3202: the drift and the look live in <see cref="CloudDeck"/> (Client.Core): each cloud's azimuth advances by
    /// one world step, so a weather flip or a wind ramp changes the speed and never where the clouds are; cover, darkening,
    /// wind, storm towers and cirrus ease toward the new weather over ~10 s and single clouds fade in and out. The deck
    /// snaps when it re-appears (after space, a hyperjump, another world) and on a capture snap.</para>
    /// <para>#3272: the dome rides with the camera, so on a summit or the lift it used to float "above" you. Climbing through
    /// the world's cloud band (<c>CloudBaseY</c>..<c>CloudTopY</c>) fades the low cumulus and stratus out
    /// (<see cref="CloudSeaRules.DomeLowFade"/>); above it the sea of clouds (<see cref="CloudSea"/>) lies below and only
    /// the high cirrus stay overhead.</para>
    /// </summary>
    public sealed partial class Clouds : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        private const int ClassicClouds = 20;
        private const int HighFrom = 14;       // clouds [HighFrom..ClassicClouds) are the high cirrus layer

        /// <summary>Billowy clouds: ten more low clouds behind the classic twenty — shown on the High preset.</summary>
        private const int MaxClouds = ClassicClouds + 10;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ShadeColorId = Shader.PropertyToID("_ShadeColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int CloudSunDirId = Shader.PropertyToID("_CloudSunDir");
        private static readonly int SunShadeId = Shader.PropertyToID("_SunShade");
        private static readonly int SkyDepthId = Shader.PropertyToID("_SkyDepth");
        private static readonly int BulgeId = Shader.PropertyToID("_Bulge");
        private static readonly int BillowId = Shader.PropertyToID("_Billow");
        private static readonly int ScSunDirId = Shader.PropertyToID("_Sc_SunDir");

        private readonly Transform[] _clouds = new Transform[MaxClouds];
        private readonly Material[] _mats = new Material[MaxClouds];
        private readonly float[] _angle = new float[MaxClouds];   // starting azimuth around the camera (radians)
        private readonly float[] _elev = new float[MaxClouds];    // elevation above the horizon (radians)
        private readonly float[] _dist = new float[MaxClouds];
        private readonly float[] _size = new float[MaxClouds];
        private readonly float[] _aspect = new float[MaxClouds];  // width / height
        private readonly float[] _vscale = new float[MaxClouds];  // vertical scale (flat stratus < cumulus)
        private readonly float[] _drift = new float[MaxClouds];   // per-cloud wind multiplier (near = faster)
        private readonly float[] _phase = new float[MaxClouds];   // lifecycle phase offset
        private readonly float[] _pulse = new float[MaxClouds];   // lifecycle speed
        private readonly bool[] _high = new bool[MaxClouds];      // the high cirrus layer
        private bool _built;

        private CloudDeck _deck;       // #3202: accumulated drift + eased look (Client.Core)
        private bool _shown;           // the deck was on screen last frame (re-appearing snaps instead of easing)
        private bool _snapPending;     // a capture asked every eased look to settle (GameBootstrap.CaptureSnap)
        private string _shownBiome;    // the world the deck last showed — another world snaps
        private Sky _sky;              // the smoothed day fraction (sits on the same rig object)
        private bool _skyLooked;
        private float _lowFade = 1f;   // #3272: how much of the LOW clouds stays at the camera's height (cirrus unaffected)
        private readonly CloudMirror _mirror = new CloudMirror(MaxClouds); // the deck as the water shows it
        private float _fair;           // how far the star itself lights the deck (WeatherLook.Fair, eased like the deck)

        private void Awake()
        {
            var shader = Shader.Find("BlocksBeyondTheStars/Cloud");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Transparent");
            }

            Texture2D[] textures = HeapSilhouettes(); // cumulus and stratus as heaps of round billows, cirrus as wisps of ice

            var rng = new System.Random(20260602);
            // Shuffled per-archetype pools so adjacent clouds rarely repeat a silhouette.
            int[] cumulus = Shuffle(new[] { 0, 1, 2, 3, 4, 5 }, rng);
            int[] stratus = Shuffle(new[] { 6, 7, 8 }, rng);
            int[] cirrus = Shuffle(new[] { 9, 10, 11 }, rng);
            int ci = 0, si = 0, ri = 0;

            for (int i = 0; i < MaxClouds; i++)
            {
                BuildCloud(i, shader, textures, rng, cumulus, stratus, cirrus, ref ci, ref si, ref ri);
            }

            _deck = new CloudDeck(_angle, _drift);
            _built = true;
        }

        /// <summary>Builds cloud <paramref name="i"/>: its quad, its silhouette and place in the dome
        /// (<see cref="PlaceInDome"/>), its material and its lifecycle. One step per cloud, drawing from the shared
        /// <paramref name="rng"/> in the dome's fixed order, so every cloud keeps the look it always had.</summary>
        private void BuildCloud(int i, Shader shader, Texture2D[] textures, System.Random rng,
            int[] cumulus, int[] stratus, int[] cirrus, ref int ci, ref int si, ref int ri)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Cloud" + i;
            var col = quad.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            bool high = i >= HighFrom && i < ClassicClouds;
            int texIndex = PlaceInDome(i, high, rng, cumulus, stratus, cirrus, ref ci, ref si, ref ri);
            var mat = new Material(shader) { mainTexture = textures[texIndex] };
            mat.renderQueue = 3000;
            mat.SetFloat(SunShadeId, 1f);
            mat.SetFloat(SkyDepthId, 2f); // the far land reaches further out than the cards stand
            // A billow heap is lit ball by ball (cirrus stays a soft card); the part above 1 is the seed of its outline, and the
            // bulge, which it does not need, tells the shader where its flat base lies. Soft cards fake a volume from the UV.
            bool heap = texIndex < Heaps;
            mat.SetFloat(BillowId, heap ? 1f + (i * 0.17f) : 0f);
            mat.SetFloat(BulgeId, !heap ? 1f : texIndex < 6 ? CumulusBase : BankBase);
            _mirror.Shape(i, texIndex, !heap ? 0f : texIndex < 6 ? CumulusBase : BankBase);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _mats[i] = mat;
            _high[i] = high;
            _clouds[i] = quad.transform;
            _clouds[i].SetParent(transform, false);
            _clouds[i].gameObject.SetActive(false);

            _angle[i] = (float)(rng.NextDouble() * System.Math.PI * 2.0);
            _drift[i] = 200f / _dist[i];                                  // near clouds appear to drift faster
            _phase[i] = (float)(rng.NextDouble() * System.Math.PI * 2.0);
            _pulse[i] = 0.05f + (float)rng.NextDouble() * 0.08f;
        }

        /// <summary>Cloud <paramref name="i"/>'s silhouette from the archetype pools (returned) and its elevation, distance,
        /// aspect, vertical scale and size: the far low bank of the High preset's additional clouds, the high cirrus,
        /// broad flat stratus or puffy cumulus. A cumulus' size is rolled so that most are small and a few are large
        /// (<see cref="MostlySmall"/>): the small ones show how far away the large ones stand, and between them the sky stays
        /// open. The wisps hang between the low clouds and the zenith, where they are seen from the ground.</summary>
        private int PlaceInDome(int i, bool high, System.Random rng, int[] cumulus, int[] stratus, int[] cirrus, ref int ci, ref int si, ref int ri)
        {
            bool extra = i >= ClassicClouds; // the High preset's additional low clouds
            int texIndex;
            if (extra)
            {
                // Low toward the horizon and far out: the bank of cumulus the eye reads as "a sky full of clouds".
                bool slab = rng.NextDouble() < 0.25;
                texIndex = slab ? stratus[si++ % stratus.Length] : cumulus[ci++ % cumulus.Length];
                _elev[i] = 0.05f + (float)rng.NextDouble() * 0.24f;       // ~3°..17°
                _dist[i] = 210f + (float)rng.NextDouble() * 90f;
                _aspect[i] = slab ? 2.6f + (float)rng.NextDouble() * 1.0f : 1.8f + (float)rng.NextDouble() * 0.6f;
                _vscale[i] = slab ? 0.62f : 1.0f;
                _size[i] = slab ? 70f + (float)rng.NextDouble() * 65f : 58f + MostlySmall(rng) * 84f;
            }
            else if (high)
            {
                texIndex = cirrus[ri++ % cirrus.Length];
                _elev[i] = 0.24f + (float)rng.NextDouble() * 0.56f;       // ~14°..46°
                _dist[i] = 280f + (float)rng.NextDouble() * 60f;
                _aspect[i] = 2.6f + (float)rng.NextDouble() * 1.9f;
                _vscale[i] = 0.45f;
                _size[i] = 60f + (float)rng.NextDouble() * 60f;
            }
            else if (rng.NextDouble() < 0.3)
            {
                // Broad flat stratus.
                texIndex = stratus[si++ % stratus.Length];
                _elev[i] = 0.06f + (float)rng.NextDouble() * 0.26f;       // ~3°..18° (low)
                _dist[i] = 160f + (float)rng.NextDouble() * 100f;
                _aspect[i] = 2.5f + (float)rng.NextDouble() * 1.2f; // longer cards drew its billows out into streaks
                _vscale[i] = 0.62f;
                _size[i] = 66f + (float)rng.NextDouble() * 72f;
            }
            else
            {
                // Puffy cumulus.
                texIndex = cumulus[ci++ % cumulus.Length];
                _elev[i] = 0.10f + (float)rng.NextDouble() * 0.44f;       // ~6°..31°
                _dist[i] = 160f + (float)rng.NextDouble() * 110f;
                _aspect[i] = 1.8f + (float)rng.NextDouble() * 0.6f; // about the shape the heap is built in, so its heads stay round
                _vscale[i] = 1.0f;
                _size[i] = 54f + MostlySmall(rng) * 86f;
            }

            return texIndex;
        }

        /// <summary>One draw, 0..1, that comes out small more often than large.</summary>
        private static float MostlySmall(System.Random rng)
        {
            float roll = (float)rng.NextDouble();
            return roll * Mathf.Sqrt(roll);
        }

        private void OnEnable() => GameBootstrap.CaptureSnap += OnCaptureSnap;

        /// <summary>A capture asks every eased look to settle (#2405): the next frame snaps instead of easing.</summary>
        private void OnCaptureSnap() => _snapPending = true;

        private void Update()
        {
            if (!_built || Camera == null)
            {
                return;
            }

            var env = Game != null ? Game.Environment : null;
            bool show = env != null && !env.SpaceSky && !Game.SpaceViewActive && env.CloudDensity > 0.001f && !LookProbe.CloudsOff;
            if (!show)
            {
                HideAll();
                _shown = false;
                return;
            }

            // World time, not frame time (#908): the deck drifts, eases and boils on this clock, so it parks itself while
            // the world is held instead of sailing on over a frozen landscape.
            float worldDt = Game.WorldDeltaTime;
            CloudStyle look = TickDeck(env, worldDt);

            // Day brightness (mirrors Sky): clouds darken at night. The Sky's own smoothed day fraction — the raw local
            // time only moves on the server's 5 s heartbeat (#3202).
            float tod = SkyDayFraction();
            float sunHeight = Mathf.Sin((tod - 0.25f) * Mathf.PI * 2f);
            // #3414: under night sight the clouds are lit like the sky around them (the raised day of NightSightRules).
            float day = NightSightRules.SeenDay(Mathf.Clamp01(sunHeight * 0.5f + 0.5f), BioSenses.NightSight);
            Color tint = CloudTint(env, day, look.Darken);
            float opacity = Mathf.Lerp(0.68f, 0.95f, look.Cover); // of the wisps; a billow heap is solid

            // #4089: under water the deck fades with the murk half-way up the sky — the clouds draw after the atmosphere
            // dome's veil, and a deep diver saw them through the unstreamed surface above. 0 above water.
            opacity *= 1f - Sky.UnderwaterSkyCover(0.5f);
            _clear = 1f - Sky.UnderwaterSkyCover(0.5f);

            AirLook.PublishClouds();
            Vector4 sunDir = LightDirection(tint, env);
            Vector3 camPos = Camera.transform.position;
            // #3272: climbing through the world's cloud band, the low clouds fade out — they no longer hover overhead while
            // you stand in a cloud or look down on the sea of clouds (CloudSea). The high cirrus stay.
            _lowFade = CloudSeaRules.DomeLowFade(camPos.y, env.CloudBaseY, env.CloudTopY);
            float t = Game.WorldTime; // the constant-rate lifecycle only — the drift is accumulated in the deck
            _mirror.Look(Camera);
            for (int i = 0; i < MaxClouds; i++)
            {
                PlaceCloud(i, camPos, t, look, opacity, sunDir);
            }

            _mirror.Publish(_paint.Lit.linear, _paint.Shade.linear, sunDir);
        }

        /// <summary>World-space direction toward the light on the clouds, so each has a lit and a shadowed side: the sun's (shared with
        /// Sky/SkyBodies), straight up before the first lighting update. Sets the billow clouds' colours on the way.</summary>
        private Vector4 LightDirection(Color tint, BlocksBeyondTheStars.Networking.Messages.WorldEnvironment env)
        {
            Vector4 sunDir = Shader.GetGlobalVector(ScSunDirId);
            if (((Vector3)sunDir).sqrMagnitude < 1e-4f)
            {
                sunDir = new Vector4(0f, 1f, 0f, 0f);
            }

            return BillowColours(tint, env, sunDir);
        }

        /// <summary>One frame of the deck (#3202): snap or ease the look toward the weather's target, then drift every cloud
        /// by one world step at the eased wind. Snaps when the deck re-appears, on another world and on a capture snap.</summary>
        private CloudStyle TickDeck(BlocksBeyondTheStars.Networking.Messages.WorldEnvironment env, float worldDt)
        {
            // Cover: per-planet base raised by the live weather. Storms also raise low cloud "towers" (stormTall) and pull
            // the thin high cirrus out of the sky (cirrusFade). #2174: one table for every view that shows weather.
            CloudStyle target = CloudDeck.Target(env.Weather, env.CloudDensity);
            if (!_shown || _snapPending || !string.Equals(_shownBiome, env.Biome, System.StringComparison.Ordinal))
            {
                _deck.Snap(target);
                _fair = WeatherLook.Fair(env.Weather);
                _shown = true;
                _snapPending = false;
                _shownBiome = env.Biome;
            }
            else
            {
                _deck.EaseToward(target, worldDt);
                _fair = Mathf.MoveTowards(_fair, WeatherLook.Fair(env.Weather), worldDt / CloudDeck.EaseSeconds);
            }

            // The authoritative wind (#900, already smoothed by GameBootstrap) rides on top of the per-state scale, so the
            // sky's drift speed and the precipitation's slant agree with each other instead of each guessing on its own.
            CloudStyle look = _deck.Look;
            _deck.Drift(worldDt, look.WindScale * (0.6f + 1.8f * Game.WindSpeed));
            return look;
        }

        /// <summary>A fair deck's own colour in full light (linear), and in its alpha how bright that body is. A cloud is white
        /// vapour with this world's hue in it. A world whose TYPE names a light cloud lifts it well above the painted tint, a gloomy
        /// world less; a type whose clouds are dark ash or smoke, and a sky painted in the data, keep their dark body and show their
        /// shape by the light on it alone.</summary>
        private Color CloudBody(BlocksBeyondTheStars.Networking.Messages.WorldEnvironment env)
        {
            Color own = ShaderColor.Srgb(Rgb(env.CloudColor));
            Color type = Rgb(Game.Content?.GetPlanet(env.Biome ?? string.Empty)?.CloudColor ?? env.CloudColor);
            WorldHarmony harmony = Game.FloraHarmony;
            bool gloomy = harmony.Active && harmony.Mood == WorldMood.Gloomy;
            float lift = Sky.PaintedSky(Game)
                ? 0f
                : Mathf.Lerp(0.06f, gloomy ? 0.35f : 0.6f, Ramp(0.42f, 0.62f, type.maxColorComponent));
            float bright = Mathf.Lerp(own.maxColorComponent, 1f, lift);
            Color body = Color.Lerp(Color.white, Hue(own), 0.3f) * bright; // the star brings the world's hue as well
            body.a = bright;
            return body;
        }

        private static Color Rgb(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        /// <summary>The Sky's smoothed local day fraction (it sits on the same rig object), or the raw local time without one.</summary>
        private float SkyDayFraction()
        {
            if (!_skyLooked)
            {
                _skyLooked = true;
                _sky = GetComponent<Sky>();
            }

            return _sky != null ? _sky.DayFraction : Game.LocalTimeOfDay;
        }

        /// <summary>The deck's colour: the planet's cloud colour, darkened by night and storms, with a touch of the star's
        /// colour by day (#3125) and more at low sun (sunset glow) — the rule the cloud sea and the landing cover share
        /// (<see cref="CoverLook.DeckColour"/>, #3635).</summary>
        private static Color CloudTint(BlocksBeyondTheStars.Networking.Messages.WorldEnvironment env, float day, float darken)
        {
            MistRgb lit = CoverLook.DeckColour(env.CloudColor, -1, 0f, env.SunColor, day, darken);
            return new Color(lit.R, lit.G, lit.B, 1f);
        }

        /// <summary>How much of cloud <paramref name="i"/> the cover shows, 0..1: each cloud fades in and out with its share of the
        /// cover instead of popping (#3202). The additional low clouds [ClassicClouds..) fade in over the cover like the classic
        /// ones, on High only. From Medium up the wisps come first: thin ice stands in a sky that has hardly a cloud yet, and it is
        /// what ties the single heaps together.</summary>
        private float Presence(int i, float cover)
        {
            if (i >= ClassicClouds)
            {
                return FxKit.Preset == QualityPreset.High && HighDetails.DesktopClass
                    ? CloudDeck.Presence(i - ClassicClouds, MaxClouds - ClassicClouds, cover)
                    : 0f;
            }

            return _high[i] && FxKit.Preset >= QualityPreset.Medium
                ? CloudDeck.Presence(i - HighFrom, ClassicClouds - HighFrom, 0.35f + cover)
                : CloudDeck.Presence(i, ClassicClouds, cover);
        }

        /// <summary>Positions, sizes and colours cloud <paramref name="i"/> for this frame — or hides it when the cover does
        /// not reach it (or it is high cirrus in heavy weather).</summary>
        private void PlaceCloud(int i, Vector3 camPos, float t, in CloudStyle look, float opacity, Vector4 sunDir)
        {
            float presence = Presence(i, look.Cover);
            float climb = _high[i] ? 1f : _lowFade;
            bool active = presence * climb > 0.001f && !(_high[i] && look.CirrusFade <= 0.01f);
            if (_clouds[i].gameObject.activeSelf != active)
            {
                _clouds[i].gameObject.SetActive(active);
            }

            if (!active)
            {
                return;
            }

            // Lifecycle: each puff slowly swells and fades, and gently bobs — clouds form and dissipate
            // instead of riding a rigid ring.
            float life = 0.6f + 0.4f * Mathf.Sin(t * _pulse[i] + _phase[i]);
            float sizeMul = 0.82f + 0.32f * life;
            float alphaLife = 0.55f + 0.45f * life;
            float elev = _elev[i] + 0.015f * Mathf.Sin(t * 0.04f + _phase[i]);

            float a = _deck.Angle(i);
            float ce = Mathf.Cos(elev);
            Vector3 dir = new Vector3(Mathf.Cos(a) * ce, Mathf.Sin(elev), Mathf.Sin(a) * ce);
            _clouds[i].position = camPos + dir * _dist[i];
            _clouds[i].rotation = Quaternion.LookRotation(camPos - _clouds[i].position);

            // Storm towers: a low cloud grows as a whole and only a third of the way beyond that in height — a heap drawn out to
            // twice its height is a row of columns, its heads no longer round.
            float tower = _high[i] ? 0f : look.StormTall;
            float s = _size[i] * sizeMul * (1f + (0.3f * tower));
            float vs = _vscale[i] * (1f + (0.35f * tower));
            _clouds[i].localScale = new Vector3(s * _aspect[i], s * vs, s);

            float alpha = opacity * alphaLife * presence * climb;
            float body = 1f;
            if (_high[i])
            {
                alpha *= look.CirrusFade;       // cirrus is thinner / fades first
            }
            else
            {
                // A billow cloud is a solid body: forming, dissolving and the climb through the deck let it grow out of its core
                // or shrink back into it (body). Only the murk under water makes it see-through: thinned as a whole, two of them
                // behind each other look like sheets of paper laid over one another.
                alpha = _clear;
                body = presence * climb * (0.7f + 0.3f * life);
            }

            ColourCloud(i, alpha, body, sunDir);
            _mirror.Add(i, dir, 0.5f * s * _aspect[i] / _dist[i], 0.5f * s * vs / _dist[i], alpha * body * (_high[i] ? 0.4f : 1f));
        }

        /// <summary>The colour step of <see cref="PlaceCloud"/>: cloud <paramref name="i"/>'s lit and shaded colour at
        /// this frame's <paramref name="alpha"/>, how much of its <paramref name="body"/> has grown (billow clouds, in the shade
        /// colour's alpha), and the direction its shader lights it from.</summary>
        private void ColourCloud(int i, float alpha, float body, Vector4 sunDir)
        {
            // Lit in the sun's hue, shaded in the sky's, the light through the thin outline (set once a frame in BillowColours).
            _mats[i].SetColor(ColorId, new Color(_paint.Lit.r, _paint.Lit.g, _paint.Lit.b, Mathf.Clamp01(alpha)));
            _mats[i].SetColor(ShadeColorId, new Color(_paint.Shade.r, _paint.Shade.g, _paint.Shade.b, Mathf.Clamp01(body)));
            _mats[i].SetColor(RimColorId, _paint.Rim);
            _mats[i].SetVector(CloudSunDirId, sunDir);
        }

        /// <summary>One frame's colours of the whole deck: the side toward the light, the shade, and the light that comes through
        /// the thin outline.</summary>
        private readonly struct DeckPaint
        {
            public DeckPaint(Color lit, Color shade, Color rim) => (Lit, Shade, Rim) = (lit, shade, rim);

            public Color Lit { get; }

            public Color Shade { get; }

            public Color Rim { get; }

            public static DeckPaint Mix(in DeckPaint a, in DeckPaint b, float t)
                => new DeckPaint(Color.Lerp(a.Lit, b.Lit, t), Color.Lerp(a.Shade, b.Shade, t), Color.Lerp(a.Rim, b.Rim, t));

            /// <summary>As <see cref="Material.SetColor"/> wants them: the shader's colour properties are declared as colours, and Unity
            /// converts such a property from sRGB to linear on the way in, so the paint is stored sRGB-encoded and arrives
            /// linear.</summary>
            public DeckPaint Encoded() => new DeckPaint(Lit.gamma, Shade.gamma, Rim.gamma);
        }

        private DeckPaint _paint;  // of this frame, sRGB-encoded
        private float _clear = 1f; // 0 in the murk under water, 1 above it

        /// <summary>Billowy clouds: this frame's colours, and the direction (returned) they are lit from. In calm weather the star
        /// itself lights the deck (<see cref="DayPaint"/>, <see cref="NightPaint"/>), on every world: a dark one shows dark bodies
        /// with lit crowns and bright edges, never black cut-outs. The more a weather hides the sun (<see cref="_fair"/> 0), the
        /// more the deck takes the planet's darkened <paramref name="tint"/> and the light that comes from the whole sky above it
        /// (<see cref="StormPaint"/>).</summary>
        private Vector4 BillowColours(Color tint, BlocksBeyondTheStars.Networking.Messages.WorldEnvironment env, Vector4 toSun)
        {
            Vector4 behind = Shader.GetGlobalVector(SkyColorId);
            var sky = new Color(behind.x, behind.y, behind.z);
            Color cloud = CloudBody(env);
            float night = 1f - Ramp(-0.3f, -0.12f, toSun.y);
            DeckPaint fair = DeckPaint.Mix(DayPaint(cloud, sky, toSun.y), NightPaint(sky, toSun.y), night);
            _paint = DeckPaint.Mix(StormPaint(ShaderColor.Srgb(tint), sky, toSun.y), fair, _fair).Encoded();

            // Once the sun is well below the horizon a fair deck is lit from the other side of the sky, where a full moon stands;
            // the two paints let the light go out in between, so nobody sees it change sides.
            Vector3 star = toSun.y < SunGone ? -(Vector3)toSun : (Vector3)toSun;
            Vector3 veiled = ((Vector3)toSun * 0.5f) + (Vector3.up * 0.75f);
            Vector3 from = Vector3.Lerp(veiled, star, _fair);
            return from.sqrMagnitude > 0.01f ? from.normalized : Vector3.up;
        }

        private const float SunGone = -0.2f; // the sun's height (sine) at which the light on the clouds changes from sun to moon

        /// <summary>A fair deck by day (linear), from the cloud's own body colour (<see cref="CloudBody"/>). The lit side is that
        /// colour in the star's light, which it keeps until the star is well under the horizon. The shade is the sky's light in the
        /// hue of this world's shade: about a third of the lit side by day, deeper in the evening, darker on a dark body, never a
        /// hole in the sky behind. The lower the star stands, the further the two hues part — the light toward peach, the shade
        /// toward mauve: a yellow light over a blue shade would meet in olive. The rim is the light itself, by day in a deeper shade
        /// of the star's own hue, or it would melt into the lit side behind it. In clean air under a high sun
        /// (<see cref="AirLook.SkyClean"/>) a cloud is white rather than the star's yellow, and its shade takes the colour of
        /// the sky overhead.</summary>
        private static DeckPaint DayPaint(Color cloud, Color sky, float sunHeight)
        {
            float direct = Ramp(-0.16f, 0.12f, sunHeight), high = Ramp(-0.02f, 0.5f, sunHeight), evening = 1f - Ramp(0.08f, 0.55f, sunHeight);
            float skyLum = Luminance(sky);
            float shadeLum = Mathf.Max(skyLum * Mathf.Lerp(0.6f, Mathf.Lerp(0.34f, 0.42f, high), direct), (0.05f + (0.28f * high)) * direct);
            shadeLum *= Mathf.Lerp(0.18f, 1f, cloud.a);

            float clean = AirLook.SkyClean * AirLook.CloudLight;
            Vector4 overhead = Shader.GetGlobalVector(SkyZenithId);
            Color around = Color.Lerp(Hue(sky), Hue(new Color(overhead.x, overhead.y, overhead.z)), 0.7f * clean);
            Color shade = Color.Lerp(around, Hue(Sky.CloudShadeHue), 0.6f) * Color.Lerp(Color.white, Mauve, evening);
            shade = Color.Lerp(Color.white, Hue(cloud), 0.4f) * Color.Lerp(shade, Color.white, 0.35f);
            shade *= shadeLum / Mathf.Max(Luminance(shade), 1e-3f);

            Color warm = Color.Lerp(Color.white, Hue(Sky.PlainSunHue), Mathf.Lerp(0.75f, 0.40f, clean)) * Color.Lerp(Color.white, Peach, evening);
            Color lit = shade + (cloud * warm * (1.4f * direct));
            Color edge = Color.Lerp(warm, warm * warm, 0.8f * (1f - evening));
            Color rim = (edge * (Mathf.Lerp(1f, cloud.a, 0.4f) * Mathf.Lerp(1.35f, 1.25f, evening) * direct)) + (sky * Mathf.Lerp(0.4f, 0.5f, evening));
            return new DeckPaint(lit, shade, rim);
        }

        private static readonly Color Mauve = new Color(1f, 0.74f, 0.94f), Peach = new Color(1f, 0.8f, 0.7f);

        /// <summary>A fair deck at night (linear). Its body hangs on the sky's own brightness and stands a little above it, so a cloud
        /// is a dim shape and not a hole in the stars; the moon, once it is up across from the sun, draws a thin silver-blue edge
        /// round it and lies faintly on its crowns.</summary>
        private static DeckPaint NightPaint(Color sky, float sunHeight)
        {
            float skyLum = Luminance(sky), moon = Ramp(-SunGone, 0.34f, -sunHeight);
            Color dim = Color.Lerp(Hue(sky), Color.white, 0.3f);
            dim *= ((skyLum * 1.5f) + 0.011f) / Mathf.Max(Luminance(dim), 1e-3f);
            Color lit = dim + (Moonlight * (((skyLum * 1.5f) + 0.038f) * moon));
            return new DeckPaint(lit, dim, Moonlight * (((skyLum * 6f) + 0.34f) * moon));
        }

        private static readonly Color Moonlight = new Color(0.58f, 0.81f, 1f);

        /// <summary>The deck of a bad weather from its darkened tint and the sky it is hung in (all linear): the crowns still catch
        /// the light of the whole sky and the bellies sink away from it, so a storm is a heavy moulded mass and not a flat lid. Only
        /// the HUES of the two lights count — each is scaled so its strongest channel is 1, so a deep blue sky cannot push the shade
        /// past the tint and a low orange sun does not burn the lit side out. The crowns take a third of the sky's light and the
        /// bellies an eighth, so even black ash shows its shape, and by night the deck stays just above black, or it would cut holes
        /// into the sky.</summary>
        private static DeckPaint StormPaint(Color tint, Color sky, float sunHeight)
        {
            float evening = 1f - Ramp(0.08f, 0.55f, sunHeight), night = 1f - Ramp(-0.3f, -0.12f, sunHeight);
            Color warm = Color.Lerp(Color.white, Hue(Sky.PlainSunHue), 0.62f) * Color.Lerp(Color.white, Peach, evening);
            Color dim = Color.Lerp(Hue(sky), Color.white, 0.3f) * (((Luminance(sky) * 1.4f) + 0.012f) * night);
            Color lit = Color.Lerp(tint * warm * 2f, sky, 0.32f) + dim;
            Color shade = Color.Lerp(tint * Color.Lerp(Color.white, Hue(Sky.PlainShadeHue), 0.7f) * 0.45f, sky, 0.12f) + (dim * 0.6f);
            return new DeckPaint(lit, shade, lit * Mathf.Lerp(0.5f, 0.25f, Ramp(0f, 0.24f, sunHeight))); // the band is wide by day (_Sc_LookDay.x): no bright edges
        }

        /// <summary>A linear colour scaled so its strongest channel is 1 (white for black).</summary>
        private static Color Hue(Color c)
        {
            float top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return top > 1e-4f ? new Color(c.r / top, c.g / top, c.b / top) : Color.white;
        }

        private static float Luminance(Color c) => (0.2126f * c.r) + (0.7152f * c.g) + (0.0722f * c.b);

        private static readonly int SkyColorId = Shader.PropertyToID("_Sc_Sky");
        private static readonly int SkyZenithId = Shader.PropertyToID("_Sc_SkyZenith");

        private void HideAll()
        {
            _mirror.Clear();
            if (!_built)
            {
                return;
            }

            for (int i = 0; i < MaxClouds; i++)
            {
                if (_clouds[i] != null && _clouds[i].gameObject.activeSelf)
                {
                    _clouds[i].gameObject.SetActive(false);
                }
            }
        }

        private void OnDisable()
        {
            GameBootstrap.CaptureSnap -= OnCaptureSnap;
            HideAll();
            _shown = false; // re-enabled later: snap, there is nothing on screen to ease from
        }

        private static int[] Shuffle(int[] a, System.Random rng)
        {
            for (int i = a.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (a[i], a[j]) = (a[j], a[i]);
            }

            return a;
        }

        // --- Lightweight value-noise fBm (no Unity Perlin dependency, deterministic per seed) ---
        private static float Fbm(float x, float y, int seed)
        {
            float sum = 0f, amp = 0.5f, freq = 1f;
            for (int o = 0; o < 4; o++)
            {
                sum += amp * ValueNoise(x * freq, y * freq, seed + o * 131);
                freq *= 2f;
                amp *= 0.5f;
            }

            return sum;
        }

        private static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3f - 2f * xf), v = yf * yf * (3f - 2f * yf);
            float v00 = Hash01(xi, yi, seed), v10 = Hash01(xi + 1, yi, seed);
            float v01 = Hash01(xi, yi + 1, seed), v11 = Hash01(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(v00, v10, u), Mathf.Lerp(v01, v11, u), v);
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }
    }

    /// <summary>The cloud deck as still water shows it. The clouds are see-through cards, so the colour copy and the depth the
    /// water's mirror is marched through do not know them; the eight that fill the most of the sky in view go to the water shader instead:
    /// where each stands, how large it looks, how dense it is, and the deck's two colours (<c>BbtsSeaSky</c> in
    /// WaterSurface.hlsl). Only on the presets whose water has a mirror.</summary>
    internal sealed class CloudMirror
    {
        private const int Cards = 8; // BBTS_MIRROR_CLOUDS

        private static readonly int CardId = Shader.PropertyToID("_Sc_CloudCard");
        private static readonly int CardSizeId = Shader.PropertyToID("_Sc_CloudCardSize");
        private static readonly int LitId = Shader.PropertyToID("_Sc_CloudLit");
        private static readonly int ShadeId = Shader.PropertyToID("_Sc_CloudShade");
        private static readonly int FromId = Shader.PropertyToID("_Sc_CloudFrom");

        private readonly Vector4[] _where = new Vector4[Cards]; // xyz = the direction it stands in, w = its cover
        private readonly Vector4[] _size = new Vector4[Cards];  // xy = 1 / its half width and height, zw = its shape
        private readonly float[] _sky = new float[Cards + 1];   // the sky each covers, largest first; the last one just misses
        private readonly Vector2[] _shape; // of every cloud: x = its silhouette (a slice of CloudShapes), y = where its flat base lies on the card
        private int _count;
        private bool _shown;
        private Vector3 _ahead = Vector3.forward; // where the camera looks, level
        private float _aside = Mathf.PI;          // how far to either side of that its picture reaches (radians)

        /// <summary>Only the water of these presets mirrors the clouds: below, the list is not even gathered.</summary>
        private static bool Runs => FxKit.Preset >= QualityPreset.Medium;

        /// <param name="clouds">How many clouds the deck has.</param>
        public CloudMirror(int clouds)
        {
            _shape = new Vector2[clouds];
        }

        /// <summary>Which silhouette <paramref name="cloud"/> has and where its flat base lies (0..1 up the card).</summary>
        public void Shape(int cloud, int silhouette, float flatBase) => _shape[cloud] = new Vector2(silhouette, flatBase);

        /// <summary>Where this frame's camera looks. The lower corners of its picture reach farthest to the side, and all around once
        /// it looks at its own feet.</summary>
        public void Look(Camera camera)
        {
            if (!Runs)
            {
                return;
            }

            Transform eye = camera.transform;
            Vector3 way = eye.forward;
            float level = Mathf.Sqrt((way.x * way.x) + (way.z * way.z));
            float tall = Mathf.Tan(0.5f * camera.fieldOfView * Mathf.Deg2Rad);
            _ahead = (way * level) - (eye.up * way.y);
            _aside = Mathf.Atan2(tall * camera.aspect, level - (tall * Mathf.Abs(way.y)));
        }

        /// <summary>1 for a cloud whose image can lie in the picture, falling to a twentieth 20 degrees beside it. Ranked by size alone,
        /// clouds behind the viewer took places in the mirror, and neighbours of the mirrored ones were missing from the lake.</summary>
        private float InView(Vector3 dir, float halfWidth)
        {
            float level = Mathf.Max(Mathf.Sqrt((dir.x * dir.x) + (dir.z * dir.z)), 1e-3f);
            float off = Mathf.Acos(Mathf.Clamp(((dir.x * _ahead.x) + (dir.z * _ahead.z)) / level, -1f, 1f));
            return Mathf.Lerp(1f, 0.05f, (off - (halfWidth / level) - _aside) / 0.35f);
        }

        /// <summary>One cloud of this frame: its direction from the camera, half its width and height over its distance, and
        /// its opacity.</summary>
        public void Add(int cloud, Vector3 dir, float halfWidth, float halfHeight, float alpha)
        {
            if (!Runs)
            {
                return;
            }

            float sky = halfWidth * halfHeight * alpha * InView(dir, halfWidth);
            int at = _count;
            while (at > 0 && _sky[at - 1] < sky)
            {
                at--;
            }

            if (at > Cards)
            {
                return;
            }

            for (int k = Mathf.Min(_count, Cards); k > at; k--)
            {
                _sky[k] = _sky[k - 1];
                if (k < Cards)
                {
                    _where[k] = _where[k - 1];
                    _size[k] = _size[k - 1];
                }
            }

            _sky[at] = sky;
            if (at < Cards)
            {
                _where[at] = new Vector4(dir.x, dir.y, dir.z, Mathf.Clamp01(alpha));
                _size[at] = new Vector4(1f / Mathf.Max(halfWidth, 0.01f), 1f / Mathf.Max(halfHeight, 0.01f), _shape[cloud].x, _shape[cloud].y);
            }

            _count = Mathf.Min(_count + 1, Cards + 1);
        }

        /// <summary>Hands this frame's clouds, the deck's two colours (linear) and the direction it is lit <paramref name="from"/> to the
        /// water and starts the next frame. A cloud about to lose its place to a larger one fades out of the mirror first, so none
        /// pops.</summary>
        public void Publish(Color lit, Color shade, Vector4 from)
        {
            if (!Runs)
            {
                Clear();
                return;
            }

            float next = _count > Cards ? _sky[Cards] : 0f;
            for (int k = 0; k < Cards; k++)
            {
                _where[k].w = k < _count ? _where[k].w * Mathf.Clamp01((_sky[k] - next) / Mathf.Max(0.25f * _sky[k], 1e-6f)) : 0f;
            }

            Shader.SetGlobalVectorArray(CardId, _where);
            Shader.SetGlobalVectorArray(CardSizeId, _size);
            Shader.SetGlobalVector(LitId, new Vector4(lit.r, lit.g, lit.b, 1f));
            Shader.SetGlobalVector(ShadeId, new Vector4(shade.r, shade.g, shade.b, 1f));
            Shader.SetGlobalVector(FromId, from);
            _count = 0;
            _shown = true;
        }

        /// <summary>No clouds in the water: none in the sky, or a preset without a mirror.</summary>
        public void Clear()
        {
            _count = 0;
            if (!_shown)
            {
                return;
            }

            System.Array.Clear(_where, 0, Cards);
            Shader.SetGlobalVectorArray(CardId, _where);
            _shown = false;
        }
    }
}
