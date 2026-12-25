// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The finer air of the look on a desktop client on Medium and High (<see cref="GameLook.FineLight"/>): clean air under a high
    /// sun, the moon's light on a dark night, the thin glow over the ground of a world without air, and what the far ranges and
    /// the clouds are drawn with. <see cref="Sky"/>, <see cref="Clouds"/> and <see cref="FarRanges"/> ask here; the shaders read
    /// the globals (layouts in <c>AtmosphereCommon.hlsl</c>, <c>Atmosphere.shader</c> and <c>Cloud.shader</c>). Every strength in
    /// them is 0 on Low, Potato, phones and in the browser, and 0 is the plain picture. Two values go out there all the same and
    /// change nothing: the zenith's plain rise (0.40, what the shader takes without one) and the hue of a night air nothing has.
    /// <para>Clean air: a yellow star, a pale sky and the mist of the valleys once added up to one yellow-brown film over a whole
    /// midday picture. While the sun stands high the near and middle ground now stay clear, the haze builds up behind them in
    /// steps and cooler than the land, and the sky is clear in this world's own hue. A low sun keeps the gold, the glow and the
    /// mist of its evening exactly as they were.</para>
    /// </summary>
    internal static class AirLook
    {
        /// <summary>Measurement switches like the ones of <see cref="LookProbe"/>, which sets them by their tokens (all off in
        /// play). Day air and day sky with their former haze, gold and star tint: <c>cleanair=off</c>.</summary>
        public static bool AirOff;

        /// <summary>The far ranges as the former three on the level line: <c>rangelayers=off</c>.</summary>
        public static bool RangeLayersOff;

        /// <summary>The clouds in their former light: <c>cloudlight=off</c>.</summary>
        public static bool CloudLightOff;

        /// <summary>No glow and no fall-off over a world without air: <c>thinglow=off</c>.</summary>
        public static bool ThinGlowOff;

        /// <summary>Nights without the moon's side and the thin night air: <c>nightrim=off</c>.</summary>
        public static bool NightRimOff;

        private static readonly int AirLookId = Shader.PropertyToID("_Sc_AirLook");
        private static readonly int NightLookId = Shader.PropertyToID("_Sc_NightLook");
        private static readonly int NightAirId = Shader.PropertyToID("_Sc_NightAir");
        private static readonly int CloudLookId = Shader.PropertyToID("_Sc_CloudLook");
        private static readonly int ThinGlowId = Shader.PropertyToID("_Sc_ThinGlow");

        /// <summary>The sun's height (sine) from which the air is an evening's and at which it is a clear day's.</summary>
        private const float EveningEnds = 0.32f, DayBegins = 0.60f;

        /// <summary>The share of the star's hue in the sky of a clean day (0.4 otherwise: under a yellow star every blue sky turned
        /// grey-green and every pale one khaki).</summary>
        private const float CleanStarTint = 0.12f;

        /// <summary>How clean the air is right now, 0..1: 1 under a high sun in calm weather on a world with air.</summary>
        internal static float Clean { get; private set; }

        /// <summary>How far the sky's and the light's colours follow it, 0..1: a sky painted in the data stays as it is painted, and
        /// under an orange, red or blue star the day keeps most of that star's colour.</summary>
        internal static float SkyClean { get; private set; }

        /// <summary>Whether the player stands on a body of its own: not in the flight view, on foot in open space, in a station or in a
        /// ship out in space. The last one is a world too, with a black sky and a day of its own, but there is no land outside its
        /// windows and no moon over it.</summary>
        internal static bool OnGround(GameBootstrap game)
            => game != null && game.Environment != null && !game.SpaceViewActive && !game.OnFootInSpace
               && string.IsNullOrEmpty(game.StationName) && game.LoadingPlanetType != "ship_interior";

        /// <summary>Whether ground of a world without air lies under a black sky here. A moon's sky is black everywhere
        /// (<see cref="OnGround"/>); a world without air that has a day sky of its own shows the black one to whoever stands above
        /// its atmosphere line, on a high crystal hill, and the ground below ran on to its last block there as well.</summary>
        internal static bool AirlessGround(GameBootstrap game)
        {
            var env = game != null ? game.Environment : null;
            if (env == null)
            {
                return false;
            }

            bool hill = game.OnFootAbovePlanet && env.AtmosphereDensity <= 0.05f && !game.SpaceViewActive && !game.InEva
                && game.LoadingPlanetType != "ship_interior";
            return hill || (env.SpaceSky && OnGround(game));
        }

        /// <summary>Works out this frame's clean air. <paramref name="haze"/> = the largest share of the air that a fog, a sandstorm
        /// or a world's own standing mist holds, <paramref name="plainStar"/> = 1 for a white to yellow star.</summary>
        internal static void SetDay(bool air, float sunHeight, float weather, float haze, bool painted, float plainStar)
        {
            Clean = air && !AirOff && GameLook.FineLight
                ? Ramp(EveningEnds, DayBegins, sunHeight) * (1f - Ramp(0.10f, 0.70f, weather)) * (1f - Mathf.Clamp01(haze))
                : 0f;
            SkyClean = painted ? 0f : Clean * Mathf.Lerp(0.4f, 1f, plainStar);
        }

        /// <summary>The share of the star's hue the day's sky takes.</summary>
        internal static float StarTint(float plain) => Mathf.Lerp(plain, CleanStarTint, SkyClean);

        /// <summary>The loss of green and blue in the sunlight on the ground (linear) and how much of it counts. Under a high sun the
        /// light is a pale peach: gold at noon laid the same yellow over grass, sand and stone. The gold belongs to the evening, but
        /// two fifths of it stay at noon too, on the lit faces only: without any the sunny side of a street had no sun in it.</summary>
        internal static (Color Hue, float Share) SunWarmth(Color gold, float share)
            => (Color.Lerp(gold, new Color(1f, 0.50f, 0.40f), NoonPeach * SkyClean), Mathf.Lerp(share, 0.75f, NoonPeach * SkyClean));

        /// <summary>How far the light of a clean noon goes from the evening's gold to the plain peach.</summary>
        private const float NoonPeach = 0.6f;

        /// <summary>The day's own sky colour (sRGB) in clean air: this world's hue without the dust. A blue to turquoise sky gets clear
        /// and leans a little to azure; a yellow one becomes a pale cream to peach, an orange or red one keeps its colour; a grey,
        /// rose or greenish one without a strong colour turns to a soft lilac or a sea blue. A strong green, violet or red sky is
        /// that world's mood and stays.</summary>
        internal static Color CleanSky(Color sky)
        {
            Color.RGBToHSV(sky, out float hue, out float sat, out float value);
            float angle = hue * 360f;
            float cool = BlueSky(angle), warm = WarmSky(angle);
            float pale = 1f - Ramp(0.10f, 0.42f, sat), up = Mathf.Min(1f, value + (0.40f * Mathf.Max(0f, 0.86f - value)));

            Color clear = Color.HSVToRGB(Turned(angle, 212f, 14f), Mathf.Max(sat, Mathf.Min(0.50f, sat + 0.24f)), up);
            float held = Mathf.Lerp(0.62f, 0.26f, Ramp(30f, 46f, angle)); // yellow is what greys and browns a picture, orange is a mood
            Color cream = Color.HSVToRGB(Turned(angle, 24f, 16f), Mathf.Min(sat, held), Mathf.Max(up, Mathf.Min(1f, value * 1.03f)));
            Color soft = Color.Lerp(sky, Color.HSVToRGB((angle > 180f || angle < 30f ? 228f : 196f) / 360f, 0.26f, up), pale);
            Color clean = (clear * cool) + (cream * warm) + (soft * (1f - cool - warm));
            clean.a = sky.a;
            return clean;
        }

        /// <summary>The colour overhead in clean air (linear): a clear blue that keeps this world's own turn of it, at least so bright
        /// as a share of the horizon — more of it over a blue horizon than over a cream one, or no blue would be left. A strongly green,
        /// violet or red sky keeps the zenith of its own colour. <paramref name="share"/> = how clean the sky is.</summary>
        internal static Color CleanZenith(Color zenith, Color horizon, float share)
        {
            if (share <= 0f)
            {
                return zenith;
            }

            float lum = Luminance(zenith), level = Luminance(horizon);
            Color hue = lum > 1e-4f ? zenith / lum : Color.white;
            var blue = new Color(Mathf.Clamp(hue.r, 0.27f, 0.46f), Mathf.Max(hue.g, 0.55f), Mathf.Max(hue.b, 2.05f));
            Color.RGBToHSV(horizon.gamma, out float hor, out float sat, out _);
            float cool = BlueSky(hor * 360f), mood = (1f - cool - WarmSky(hor * 360f)) * Ramp(0.20f, 0.42f, sat);
            blue *= Mathf.Max(lum, Mathf.Lerp(0.38f, 0.56f, cool) * level) / Mathf.Max(Luminance(blue), 1e-4f);
            return Color.Lerp(zenith, blue, share * (1f - mood));
        }

        /// <summary>How far the sky's second hue turns from its first toward violet (degrees), how much colour it may have and the share
        /// it covers. A warm horizon needs a wide turn to end in a cool distance; a blue sky is cool already.</summary>
        internal static (float Turn, float Sat, float Share) CoolSide(Color sky)
        {
            Color.RGBToHSV(sky, out float hue, out _, out _);
            float turn = Mathf.Lerp(75f, 38f, BlueSky(hue * 360f));
            return (Mathf.Lerp(55f, turn, SkyClean), Mathf.Lerp(0.26f, 0.32f, SkyClean), Mathf.Lerp(0.5f, 0.62f, SkyClean));
        }

        /// <summary>The most the ground mist may hide on a clean day.</summary>
        internal static float MistHides(float plain) => plain * Mathf.Lerp(1f, 0.76f, Clean);

        /// <summary>How much the star's side of the sky gains: under a high sun hardly more than any other side.</summary>
        internal static float WarmSide => Mathf.Lerp(1f, 0.30f, SkyClean);

        /// <summary>Tells the haze and the sky dome how clean the air is; <paramref name="above"/> = 0 in the murk under water. The
        /// zenith's blue comes lower down over a cream horizon than over a blue one, which is blue already.</summary>
        internal static void PublishAir(Color sky, float above)
        {
            Color.RGBToHSV(sky, out float hue, out _, out _);
            float rise = Mathf.Lerp(0.40f, Mathf.Lerp(0.30f, 0.38f, BlueSky(hue * 360f)), SkyClean);
            Shader.SetGlobalVector(AirLookId, new Vector4(Clean * above, 0.55f * Clean * above, rise, 0f));
        }

        /// <summary>No air (an airless world, the flight view, the menu).</summary>
        internal static void AirGone() => Shader.SetGlobalVector(AirLookId, Vector4.zero);

        /// <summary>
        /// The night: how strongly the sides turned to the moon take its light, how much of it black things give back, and the thin
        /// cool air between the eye and them. A bare trunk, a tower or a dark rock is nearly black by its own colour, and a light that
        /// is multiplied by black leaves a hole in the picture. <paramref name="air"/> = how much of the night air counts (0
        /// without air and under water), <paramref name="seenDay"/> = the day the player sees (night sight has no dark),
        /// <paramref name="clouds"/> = the weather between the moon and the land: a storm's deck shows no moon, so no side is its.
        /// </summary>
        internal static void PublishNight(Color sky, float sunY, float seenDay, bool planet, float clouds, float air)
        {
            float night = planet && !NightRimOff && GameLook.FineLight ? 1f - Ramp(0.16f, 0.40f, seenDay) : 0f;
            float moon = Ramp(0.20f, 0.34f, -sunY) * (1f - (0.8f * Mathf.Clamp01(clouds))); // the moon stands across from the sun (BbtsMoonUp)
            Shader.SetGlobalVector(NightLookId, new Vector4(night * moon, 0f, night, 0f));

            float lum = Luminance(sky);
            Color own = lum > 1e-4f ? sky / lum : Color.white;
            Color hue = Color.Lerp(new Color(0.62f, 0.98f, 1.75f), own, 0.25f) * 0.060f;
            Shader.SetGlobalVector(NightAirId, new Vector4(hue.r, hue.g, hue.b, 0.26f * night * air)); // a pale mist between the trees; more dims the far lights
        }

        /// <summary>The clouds take their finer light: 1 on a desktop client on Medium and High.</summary>
        internal static float CloudLight => GameLook.FineLight && !CloudLightOff ? 1f : 0f;

        /// <summary>The clouds' light for the shader; the small heads on their bodies, the costly part of it, on High only.</summary>
        internal static void PublishClouds()
            => Shader.SetGlobalVector(CloudLookId, new Vector4(CloudLight, FxKit.Preset == QualityPreset.High ? CloudLight : 0f, 0f, 0f));

        /// <summary>
        /// A world without air: the light its ground and its lights throw into the little dust above it, as a thin band along the
        /// horizon, and the same colour the far ground falls off into — else bright ground stands like a wall before a black
        /// sky. rgb = linear, a = 1 while it is drawn. The hue is this world's own (the sky colour its data names) with that of the
        /// crystals and lights around (<paramref name="lights"/>, <c>_Sc_LookGlowHaze</c>); the stars above the band stay.
        /// </summary>
        internal static Color ThinGlow(int skyColor, Vector4 lights, float day)
        {
            if (ThinGlowOff || !GameLook.FineLight)
            {
                return Color.clear;
            }

            var own = ShaderColor.Srgb(new Color(((skyColor >> 16) & 0xFF) / 255f, ((skyColor >> 8) & 0xFF) / 255f, (skyColor & 0xFF) / 255f));
            var around = new Color(lights.x, lights.y, lights.z);
            Color hue = Color.Lerp(own / Mathf.Max(Luminance(own), 1e-3f), around / Mathf.Max(Luminance(around), 1e-3f), 0.5f * Mathf.Clamp01(lights.w));
            hue = Color.Lerp(hue, new Color(0.45f, 0.95f, 2.6f), 0.45f); // against the black of space every horizon reads blue
            hue *= Mathf.Lerp(0.030f, 0.115f, day) / Mathf.Max(Luminance(hue), 1e-3f);
            hue.a = 1f;
            return hue;
        }

        internal static void PublishThinGlow(Color glow) => Shader.SetGlobalVector(ThinGlowId, glow);

        /// <summary>The far ranges' closed rows on this preset (x; 0 = the former three). Nothing grows on their crests: at that
        /// distance a tree of its own size is smaller than a pixel, and larger ones stood as toys on a mountain.</summary>
        internal static Vector4 RangeStyle()
            => RangeLayersOff || !GameLook.FineLight ? Vector4.zero : new Vector4(FxKit.Preset == QualityPreset.High ? 4f : 3f, 0f, 0f, 0f);

        /// <summary>Nothing of it anywhere (the menu, the flight view).</summary>
        internal static void Off()
        {
            Clean = SkyClean = 0f;
            AirGone();
            Shader.SetGlobalVector(NightLookId, Vector4.zero);
            Shader.SetGlobalVector(NightAirId, Vector4.zero);
            Shader.SetGlobalVector(ThinGlowId, Vector4.zero);
        }

        /// <summary>1 for a blue to turquoise hue (degrees), 0 for every other one, without a jump.</summary>
        private static float BlueSky(float angle) => Ramp(140f, 172f, angle) * (1f - Ramp(232f, 262f, angle));

        /// <summary>1 for an orange to yellow hue (degrees), 0 for every other one, without a jump.</summary>
        private static float WarmSky(float angle) => Ramp(8f, 24f, angle) * (1f - Ramp(62f, 88f, angle));

        /// <summary>A hue (degrees) turned toward <paramref name="to"/> by at most <paramref name="most"/>, as 0..1.</summary>
        private static float Turned(float angle, float to, float most)
            => Mathf.Repeat(angle + Mathf.Clamp(Mathf.DeltaAngle(angle, to), -most, most), 360f) / 360f;

        private static float Ramp(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

        private static float Luminance(Color linear) => (0.2126f * linear.r) + (0.7152f * linear.g) + (0.0722f * linear.b);
    }
}
