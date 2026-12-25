// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How the great body of a planet's sky and the moon beside it are drawn (<see cref="GreatBodyRules"/> has the rule which, how
    /// wide and where; <see cref="SkyBodiesView"/> owns the sphere). The disc lies in the sky, not before it: by day only the light
    /// it throws back is added to the sky the domes have drawn, so its shaded side is the sky itself and its foot melts into
    /// the haze; when the stars come out it begins to cover them, and at night it is a clear globe with its true phase. All of
    /// that is <c>GreatBody</c> in <c>SkyBodyPhase.shader</c>; on the lower presets and in the browser two reads of the map (the ground
    /// and its mean colour) and the functions of the sky, but no noise.
    /// </summary>
    internal sealed class GreatSkyBody
    {
        /// <summary>The great body stands behind every other one, so a small moon passes before it and never sinks into it.</summary>
        private const float FarBehind = 1.4f;

        /// <summary>The order of the sky at the end of the opaque queue: after the domes (2499) by the queue, and among themselves by the
        /// sorting order: the moon first, whose depth keeps the great body out of its disc, then that one, then its ring.</summary>
        private const int MoonOrder = 1, BodyOrder = 2, RingOrder = 3;

        /// <summary>From this share of its distance on a globe is too wide for <c>BbtsRoundBody</c>, which lets a world the ship flies up to
        /// have its wide-angle look. In the sky a disc is round wherever in the picture it stands.</summary>
        private const float RoundShare = 0.12f;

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

        private readonly bool _great;     // the great body; false = the moon beside it
        private readonly float _width;    // degrees
        private readonly float _bearing, _sweep, _peak;
        private float _turn;              // away from the sun, one value for a whole passage
        private float _rise;              // the passage that turn was chosen for
        private bool _planned, _worn;

        /// <summary><paramref name="bearing"/>, <paramref name="sweep"/> and <paramref name="peak"/> in degrees.</summary>
        public GreatSkyBody(bool great, float width, float bearing, float sweep, float peak)
        {
            (_great, _width, _bearing, _sweep, _peak) = (great, width, bearing, sweep, peak);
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

            float away = _great ? distance * FarBehind : distance;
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
            // or nothing. There the light comes from between the sun and the eye: still from the sun's side, about half a disc even
            // beside the sun, and the side turned away is the sky. The true phase returns with the night.
            mat.SetVector(PhaseSunDirId, (sunDir - (to.normalized * (0.80f * day))).normalized);
            mat.SetFloat(DayLightId, air ? day : 0f);
            mat.SetFloat(RoundId, Mathf.Min(body.transform.lossyScale.x * 0.5f, RoundShare * to.magnitude));

            bool fine = HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;
            mat.SetFloat(DetailId, !fine ? 0f : planet != null && planet.IsGasWorld ? 0.5f : 1f);
            mat.SetFloat(OctavesId, !fine ? 0f : FxKit.Preset >= QualityPreset.High ? 4f : 2f);
            mat.color = ShaderColor.Srgb(tint);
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
            body.sortingOrder = !on ? 0 : _great ? BodyOrder : MoonOrder;
            body.sharedMaterial.renderQueue = on ? RingBand.SkyRenderQueue : -1; // -1 = the shader's own
        }

        private static float Smooth(float x) => x * x * (3f - (2f * x));
    }
}
