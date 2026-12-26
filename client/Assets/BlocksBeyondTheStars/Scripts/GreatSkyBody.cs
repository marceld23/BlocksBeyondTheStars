// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How the great body of a planet's sky and the moon beside it are drawn (<see cref="GreatBodyRules"/> has the rule which, how
    /// wide and where; <see cref="SkyBodiesView"/> owns the sphere). The disc lies in the sky, not before it: by day only the light
    /// it throws back is added to the sky the domes have drawn, so its shaded side is the sky itself and its foot melts into
    /// the haze; when the stars come out it begins to cover them, and at night it is a clear globe with its true phase. From
    /// Medium up on the desktop the line between its lit and its shaded side lies by day where the sun really puts it (<see cref="LightFrom"/>).
    /// All of that is <c>GreatBody</c> in <c>SkyBodyPhase.shader</c>; on the lower presets and in the browser two reads of the map (the ground
    /// and its mean colour) and the functions of the sky, but no noise.
    /// <para>From Medium up on the desktop the other discs of the sky are drawn the same way (<see cref="IsSmall"/>): an opaque globe in
    /// one flat tone looked like a paper dot pasted on the sky. They keep their size, their path and their hour.</para>
    /// </summary>
    internal sealed class GreatSkyBody
    {
        /// <summary>The great body stands behind every other one, so a small moon passes before it and never sinks into it.</summary>
        private const float FarBehind = 1.4f;

        /// <summary>The order of the sky at the end of the opaque queue: after the domes (2499) by the queue, and among themselves by the
        /// sorting order: the moon first, whose depth keeps the great body out of its disc, then that one, then the rings of both, then
        /// the planet's own ring band. The small discs before the moon count down from its order (<see cref="LineUp"/>), and there are fewer than twenty.</summary>
        private const int MoonOrder = 20, BodyOrder = 21, RingOrder = 22;

        /// <summary>The order of the planet's own ring (<see cref="RingBand"/>), which circles in front of every other body.</summary>
        internal const int BandOrder = 23;

        /// <summary>A small moon at night is nearly as bright as the globe it was: only a wide disc would outshine the lamps under it. (By
        /// day the shader weighs the ground against its own mean, and this falls out.)</summary>
        private const float SmallGain = 2.6f;

        /// <summary>From this share of its distance on a globe is too wide for <c>BbtsRoundBody</c>, which lets a world the ship flies up to
        /// have its wide-angle look. In the sky a disc is round wherever in the picture it stands.</summary>
        private const float RoundShare = 0.12f;

        /// <summary>How much of a disc is lit at least by day, as the cosine at its middle (1 = full, 0 = half, -1 = none).</summary>
        private const float LeastLit = -0.12f;

        private static readonly int VistaId = Shader.PropertyToID("_Vista");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int PhaseSunDirId = Shader.PropertyToID("_PhaseSunDir");
        private static readonly int DayLightId = Shader.PropertyToID("_DayLight");
        private static readonly int DetailId = Shader.PropertyToID("_Detail");
        private static readonly int OctavesId = Shader.PropertyToID("_Octaves");
        private static readonly int RoundId = Shader.PropertyToID("_Round");
        private static readonly int HorizonId = Shader.PropertyToID("_Horizon");
        private static readonly int SkyWashId = Shader.PropertyToID("_SkyWash");

        private readonly bool _great;     // the great body; false = the moon beside it, or a small disc
        private readonly float _width;    // degrees
        private readonly float _bearing, _sweep, _peak;
        private float _turn;              // away from the sun, one value for a whole passage
        private float _rise;              // the passage that turn was chosen for
        private bool _planned, _worn;
        private float _share;             // of the sky's distance
        private int _order;

        /// <summary><paramref name="bearing"/>, <paramref name="sweep"/> and <paramref name="peak"/> in degrees.</summary>
        public GreatSkyBody(bool great, float width, float bearing, float sweep, float peak, bool small = false)
        {
            (_great, _width, _bearing, _sweep, _peak, IsSmall) = (great, width, bearing, sweep, peak, small);
            (_share, _order) = great ? (FarBehind, BodyOrder) : (1f, MoonOrder);
        }

        /// <summary>One of the other discs of the sky: neither the great body nor the moon beside it.</summary>
        public bool IsSmall { get; }

        /// <summary>How far it reaches toward the eye, in radii of its globe: its ring as well, so that no ring lies over a nearer disc.</summary>
        internal float Reach { get; set; } = 1f;

        /// <summary>Stands the discs before the great body one before the other: the moon beside it last, the widest of the small ones
        /// before it, and so on. The nearest is drawn first (<see cref="SkyDiscRow"/>).</summary>
        public static void LineUp(List<GreatSkyBody> discs)
        {
            discs.RemoveAll(d => d == null || d._great);
            discs.Sort((a, b) => a.IsSmall != b.IsSmall ? (a.IsSmall ? 1 : -1) : b._width.CompareTo(a._width));
            float share = 1f;
            for (int i = 0; i < discs.Count; i++)
            {
                (discs[i]._share, discs[i]._order) = (share, MoonOrder - i);
                share = SkyDiscRow.Before(share, discs[i]._width * discs[i].Reach);
            }
        }

        /// <summary>The map width of its bake: the great body fills a fifth of the picture and takes the one the flight view gives the
        /// planet under the ship, a moon the small one.</summary>
        public int MapWidth => _great ? OrbitBodyBuilder.NearMapWidth : OrbitBodyBuilder.MapWidth;

        /// <summary>How much light by day and how many stars there are at the sun's height <paramref name="sunHeight"/> (the sine of the
        /// untilted path, as <see cref="Starfield"/> takes it).</summary>
        internal static (float Day, float Stars) Hour(float sunHeight)
            => (Smooth(Mathf.InverseLerp(-0.12f, 0.22f, sunHeight)), Smooth(Mathf.InverseLerp(0.12f, -0.40f, sunHeight)));

        /// <summary>Puts the sphere into the sky for this frame. False while no part of the disc is over the horizon, or water hides
        /// it. <paramref name="cyclesPerDay"/> = how often it goes round in one local day.</summary>
        public bool Place(Transform sphere, Vector3 eye, float distance, float clock, float timeOfDay, float cyclesPerDay)
        {
            float cycle = GreatBodyRules.Cycle(clock);
            if (_great)
            {
                // One turn for a whole passage: chosen on arrival, and for every new passage while nobody sees the sphere.
                float rise = GreatBodyRules.RiseHour(cycle, timeOfDay, cyclesPerDay);
                if (!_planned || (!sphere.gameObject.activeSelf && GreatBodyRules.OtherPassage(rise, _rise)))
                {
                    _turn = GreatBodyRules.TurnFromSun(cycle, timeOfDay, cyclesPerDay, _bearing, _sweep, _peak, _width, ToSun);
                    (_rise, _planned) = (rise, true);
                    LogPassage(cycle, timeOfDay);
                }
            }

            var way = GreatBodyRules.Direction(cycle, _bearing + _turn, _sweep, _peak);
            if (!GreatBodyRules.InSight(way.Y, _width) || Sky.UnderwaterSkyCover(way.Y) >= 0.5f) // #4089: the murk hides it like every sky body
            {
                return false;
            }

            float away = distance * _share;
            sphere.position = eye + (new Vector3(way.X, way.Y, way.Z) * away);
            sphere.localScale = Vector3.one * (2f * away * Mathf.Sin(_width * 0.5f * Mathf.Deg2Rad));
            return true;
        }

        /// <summary>Where to look for it: it is up for less than half of the day, and a picture that shall show it needs its hour.</summary>
        private void LogPassage(float cycle, float timeOfDay)
        {
            float height = _peak * Mathf.Sin(cycle * Mathf.PI * 2f), bearing = Mathf.Repeat(_bearing + _turn + ((cycle - 0.25f) * _sweep), 360f);
            Debug.Log($"[SkyBodies] great body {height:F0} degrees high at bearing {bearing:F0} now, time {timeOfDay:F2}; turned {_turn:F0} degrees away from the sun; "
                + $"at its highest ({_peak:F0} degrees, bearing {Mathf.Repeat(_bearing + _turn, 360f):F0}) with the clock set to {Mathf.Repeat(timeOfDay + 0.25f - cycle, 1f):F2}");
        }

        private static System.Numerics.Vector3 ToSun(float timeOfDay)
        {
            Vector3 to = GameLook.SunRotation(timeOfDay) * Vector3.back;
            return new System.Numerics.Vector3(to.x, to.y, to.z);
        }

        /// <summary>What the sky does with the disc right now. The switches are set every frame: set once after the material was made they
        /// did not reach the shader on WebGPU (#2843).</summary>
        public void Dress(Renderer body, Material mat, Color tint, Vector3 eye, Vector3 sunDir, float sunHeight, GameBootstrap game,
            PlanetType planet)
        {
            Wear(body, true);
            bool air = !game.Environment.SpaceSky;
            var (day, stars) = Hour(sunHeight);
            Vector3 to = body.transform.position - eye;
            float cover = Mathf.Clamp01(2f * Sky.UnderwaterSkyCover(to.normalized.y));
            float weather = air ? 0.92f * Smooth(Mathf.InverseLerp(0.30f, 0.95f, game.WeatherIntensity)) : 0f;
            float haze = air ? Mathf.Lerp(0.10f, 0.30f, day) : 0.04f;
            mat.SetVector(VistaId, new Vector4(air ? 1f : 2f, air ? Mathf.Clamp01(stars * 4f) : 1f, (1f - weather) * (1f - cover) * (1f - Sky.InCloud01), haze));
            mat.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat(DstBlendId, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

            // By day the sun and every body over the horizon share one half of the sky, and the true phase would be a thin crescent
            // or nothing. The low presets, the browser and a sky without air (nothing there veils the shaded side) move the light most of the way to the eye. The true phase returns with the night.
            bool fine = HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;
            Vector3 light = fine && air ? LightFrom(sunDir, to.normalized, day) : (sunDir - (to.normalized * (0.80f * day))).normalized;
            mat.SetVector(PhaseSunDirId, light);
            mat.SetFloat(DayLightId, air ? day : 0f);
            mat.SetFloat(RoundId, Mathf.Min(body.transform.lossyScale.x * 0.5f, RoundShare * to.magnitude));

            mat.SetFloat(DetailId, !fine ? 0f : planet != null && planet.IsGasWorld ? 0.5f : 1f);
            mat.SetFloat(OctavesId, !fine ? 0f : FxKit.Preset >= QualityPreset.High ? 4f : 2f);
            Color c = ShaderColor.Srgb(tint);
            mat.color = IsSmall ? new Color(c.r * SmallGain, c.g * SmallGain, c.b * SmallGain, c.a) : c;
        }

        /// <summary>Where the light on the disc comes from. Lit from the eye it was a flat plate, so it is the sun itself: the shade lies on the
        /// side turned away from it, as wide as it truly is. Only by day, when the sun stands behind the body, does the light swing round
        /// so far that nearly half of the disc is lit, or nothing of the body would be left in a bright sky.</summary>
        private static Vector3 LightFrom(Vector3 toSun, Vector3 toBody, float day)
        {
            toSun = toSun.normalized;
            float lit = Vector3.Dot(toSun, -toBody);
            Vector3 across = (toSun + (toBody * lit)).normalized; // the sun's side of the disc: this never changes
            float over = lit - LeastLit;
            float least = Mathf.Min(1f, LeastLit + (0.5f * (over + Mathf.Sqrt((over * over) + 0.06f)))); // eased, so the line never stops with a jerk
            lit = Mathf.Lerp(lit, least, day);
            return (across * Mathf.Sqrt(Mathf.Max(0f, 1f - (lit * lit)))) - (toBody * lit);
        }

        /// <summary>Its ring: drawn round with it, gone in the same haze, crisp by day too. (Only the planet's own ring band, which spans
        /// the whole sky, turns into one soft arc by day.)</summary>
        public void DressRing(Renderer ring, Material mat, Material body, Color tint, Vector4 sky, float sunHeight)
        {
            if (ring.sortingOrder != RingOrder)
            {
                ring.sortingOrder = RingOrder;
            }

            Vector4 vista = body.GetVector(VistaId);
            float day = vista.x < 1.5f ? Hour(sunHeight).Day : 0f;
            tint.a = Mathf.Lerp(0.55f, 0.34f, day) * vista.z;
            mat.color = ShaderColor.Srgb(tint);
            mat.SetVector(SkyWashId, new Vector4(sky.x * day, sky.y * day, sky.z * day, 0f));
            mat.SetFloat(HorizonId, vista.w);
            mat.SetFloat(RoundId, body.GetFloat(RoundId));
        }

        /// <summary>Back to a sky body like the others: in a station, in space, with the switch off.</summary>
        public void Leave(Renderer body, Material mat, Renderer ring, Material ringMat)
        {
            _planned = false;
            if (!_worn)
            {
                return;
            }

            Wear(body, false);
            mat.SetVector(VistaId, Vector4.zero);
            mat.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat(DstBlendId, (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat(RoundId, 0f);
            mat.SetFloat(DetailId, 0f);
            mat.SetFloat(OctavesId, 0f);
            if (ring != null)
            {
                ring.sortingOrder = 0;
                ringMat.SetFloat(HorizonId, 0f);
                ringMat.SetFloat(RoundId, 0f);
            }
        }

        private void Wear(Renderer body, bool on)
        {
            if (_worn == on)
            {
                return;
            }

            _worn = on;
            body.sortingOrder = on ? _order : 0;
            body.sharedMaterial.renderQueue = on ? RingBand.SkyRenderQueue : -1; // -1 = the shader's own
        }

        private static float Smooth(float x) => x * x * (3f - (2f * x));
    }
}
