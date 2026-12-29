// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The globals the look's shader branches read (values in <see cref="GameLook"/>) — the coloured ambient light, the
    /// sun's hue and direction for the models, the texture calm, the sky's zenith colour and the ranges of the near
    /// geometry. The layouts are listed in <c>AtmosphereCommon.hlsl</c>. Published every frame on a planet; the menu resets the
    /// model light and the gradient, the space view publishes a light of its own.
    /// </summary>
    public sealed partial class Sky
    {
        private static readonly int LookId = Shader.PropertyToID("_Sc_Look");
        private static readonly int Look2Id = Shader.PropertyToID("_Sc_Look2");
        private static readonly int Look3Id = Shader.PropertyToID("_Sc_Look3");
        private static readonly int AmbSkyId = Shader.PropertyToID("_Sc_AmbSky");
        private static readonly int AmbGroundId = Shader.PropertyToID("_Sc_AmbGround");
        private static readonly int LookSunHueId = Shader.PropertyToID("_Sc_LookSunHue");
        private static readonly int LookSunDirId = Shader.PropertyToID("_Sc_LookSunDir");
        private static readonly int LookModelId = Shader.PropertyToID("_Sc_LookModel");
        private static readonly int LookDayId = Shader.PropertyToID("_Sc_LookDay");
        private static readonly int SkyZenithId = Shader.PropertyToID("_Sc_SkyZenith");
        private static readonly int Look4Id = Shader.PropertyToID("_Sc_Look4");
        private static readonly int LookEyeId = Shader.PropertyToID("_Sc_LookEye");
        private static readonly int LookGrassId = Shader.PropertyToID("_Sc_LookGrass");
        private static readonly int LookGrassShadowId = Shader.PropertyToID("_Sc_LookGrassShadow");
        private static readonly int LookPlantId = Shader.PropertyToID("_Sc_LookPlant");
        private static readonly int LookCoatId = Shader.PropertyToID("_Sc_LookCoat");
        private static readonly int LookWaterId = Shader.PropertyToID("_Sc_LookWater");
        private static readonly int LookIceId = Shader.PropertyToID("_Sc_LookIce");
        private static readonly int LookGemId = Shader.PropertyToID("_Sc_LookGem");
        private static readonly int LookLeafId = Shader.PropertyToID("_Sc_LookLeaf");
        private static readonly int LookCrownMidId = Shader.PropertyToID("_Sc_LookCrownMid");
        private static readonly int LookStyleId = Shader.PropertyToID("_Sc_LookStyle");

        /// <summary>Publishes the look's globals for this frame and returns the hue of the shade (luminance 1),
        /// which the clouds take too (<see cref="CloudShadeHue"/>). <paramref name="tint"/> is the world light as composed (sRGB),
        /// <paramref name="star"/> the star's own light before <see cref="AdaptedLight"/> evens it out, <paramref name="zenithBase"/>
        /// the sky colour before the golden-hour glow, <paramref name="cleanBase"/> the same in the clean air of a high sun
        /// (<see cref="AirLook"/>), which only the zenith takes: the shade keeps its hue. An airless body and a station have no sky hue in the shadows and no
        /// gradient; a station has no day either, and its light is its own, not the star's. A sky painted in the data
        /// (<see cref="PaintedSky"/>) stays as it is painted, overhead and in the haze.</summary>
        private Color PublishLook(Color tint, Color star, Color zenithBase, Color cleanBase, float seenDay, float weatherIntensity, bool airless, bool station)
        {
            bool plainSky = airless || station;
            float byDay = DayWeight(seenDay, station);
            Color light = ShaderColor.Srgb(tint);
            float lum = Mathf.Max(Luminance(light), 1e-4f);
            Color lightHue = HueOf(light), starHue = station ? lightHue : HueOf(ShaderColor.Srgb(star));

            Color zenith = ShaderColor.Srgb(Zenith(zenithBase, byDay));
            Color shade = lightHue, skyHue = starHue;
            if (!plainSky)
            {
                skyHue = SkyHue(starHue, ShaderColor.Srgb(Zenith(zenithBase, 0f)));
                shade = ShadeHue(starHue, SkyHue(lightHue, zenith), zenith, byDay);
            }

            PlainSunHue = starHue;
            PlainShadeHue = Color.Lerp(starHue, skyHue, GameLook.PlainAmbSat);
            Color coldShade = plainSky ? shade : HueOf(Color.Lerp(shade, FrostShade, 0.7f * ColdWorld() * byDay));
            Color ambient = Color.Lerp(lightHue, coldShade, Mathf.Lerp(GameLook.PlainAmbSat, Mathf.Clamp01(GameLook.AmbSatNow), byDay));
            float level = ShadeLevel(PlainShadeHue, ambient, byDay);
            // A low sun lights the ground by a flat angle only: the shade sinks with it, or the long shadows of an evening drown.
            level *= Mathf.Lerp(0.70f, 1f, Mathf.Max(1f - byDay, Ramp(0.60f, 0.85f, seenDay)));
            PublishLookLight(Color.Lerp(ambient, lightHue, byDay), ambient, lum, level, Mathf.Lerp(GameLook.PlainSunShare, GameLook.SunShareNow, byDay));
            PublishClearAir(byDay, plainSky, station);

            bool ownSky = plainSky || PaintedSky(Game);
            if (!ownSky)
            {
                // Overhead an evening is rose to violet on most worlds. By day it gives way to blue on a blue one and to its own hue on every other (OwnSky).
                float lean = Mathf.Clamp01(GameLook.CounterHueNow * 1.25f) * byDay * (1f - (0.55f * EmberSky(zenithBase)));
                float high = HighDay(seenDay), evening = 1f - (high * OwnSky.BlueShare(ToRgb(cleanBase)));
                zenith = Color.Lerp(zenith, SkyBlue(shade, evening) * ZenithLevel(zenith, ShaderColor.Srgb(zenithBase)), lean);
                zenith = AirLook.CleanZenith(zenith, ShaderColor.Srgb(cleanBase), AirLook.SkyClean * byDay);
                zenith = Color.Lerp(zenith, ToColor(OwnSky.Overhead(ToRgb(cleanBase), ToRgb(zenith))), byDay * high);
            }

            PublishNearCrowns();
            PublishNearGround();
            PublishGlowHaze(); // the haze takes the colour of lava and crystals around (Sky.GlowHaze.cs)

            Shader.SetGlobalFloat(LookGemId, 1f); // crystals lit as cut stones
            PublishWindowGlow(station ? 0.2f : seenDay);

            // Water: turquoise shallows with the sun's web of light on the bed, and glitter on the surface; w = the clear first metre
            // (WaterShallows.hlsl). The shader takes it on Medium and High only, which the browser does not offer; the device class is
            // a second guard. y = the web's strength, z = the glitter's: heavy weather takes the direct sun that makes them; the plain
            // rules keep their own. x = which surface lies over it (WaterLook), 1 or 2, never 0 in a world.
            float clearShallows = HighDetails.DesktopClass && !LookProbe.ShallowsOff ? 1f : 0f;
            float web = 1f - (0.9f * Mathf.Clamp01(weatherIntensity) * clearShallows);
            Shader.SetGlobalVector(LookWaterId, new Vector4(WaterLook.Surface, web, WaterLook.GlitterLeft(weatherIntensity) * Mathf.Clamp(GameLook.WaterGlitterNow, 0f, 3f), clearShallows));
            Shader.SetGlobalVector(LookIceId, WaterLook.Ice);

            // The gradient: full by day, gone at night (the stars keep their sky) and thinner under heavy weather.
            float gradient = plainSky
                ? 0f
                : GameLook.ZenithAmount * Mathf.Clamp01(seenDay * 1.6f) * (1f - 0.6f * weatherIntensity);
            PublishZenith(zenith, gradient, Mathf.Clamp01(seenDay * 1.6f));
            return shade;
        }

        /// <summary>Sends the colour overhead and how much of it lies over the sky; on the way up in a ship it turns black.</summary>
        private void PublishZenith(Color zenith, float gradient, float day)
        {
            Color overhead = Color.Lerp(zenith, Color.black, AirSkyRules.Overhead(AirToSpace));
            gradient = AirSkyRules.ZenithStrength(gradient, day, AirToSpace);
            Shader.SetGlobalVector(SkyZenithId, new Vector4(overhead.r, overhead.g, overhead.b, gradient));
        }

        private static readonly Color SpaceBlack = new Color(0.01f, 0.01f, 0.03f); // the black of every sky without air (ApplyLighting)

        /// <summary>How far a flying ship has left the sky of this world behind, 0 on foot (<see cref="FarSightView.Space01"/>).</summary>
        private float AirToSpace => Game != null && Game.Views.FarSight is { } sight ? sight.Space01 : 0f;

        /// <summary>The sky by day as bright as a sky is against the land it lights: the same hue, lifted, with a soft shoulder that
        /// keeps the strongest channel below white. Night, heavy weather and a sky painted in the data stay as they are.
        /// By <paramref name="high"/> it is clear in this world's own hue (<see cref="OwnSky.Clear"/>), and as far as it is a
        /// <paramref name="blue"/> one it is clear before that too, by <see cref="ClearedSky"/>: early and late in the day.</summary>
        private Color LuminousSky(Color sky, float seenDay, float weatherIntensity, float blue, float high)
        {
            float amount = PaintedSky(Game) ? 0f : DayWeight(seenDay, false) * (1f - (0.7f * weatherIntensity)) * (1f - (0.55f * EmberSky(sky)));
            sky = Color.Lerp(sky, ClearedSky(sky), amount * blue * (1f - high));
            sky = Color.Lerp(sky, ToColor(OwnSky.Clear(ToRgb(sky))), amount * high);
            Color linear = ShaderColor.Srgb(sky);
            float top = Mathf.Max(linear.r, Mathf.Max(linear.g, linear.b), 1e-4f);
            float want = top * Mathf.Lerp(1f, 1.8f, amount);
            float held = Mathf.Lerp(want, want / (1f + (0.35f * want * want)), amount);
            Color lifted = linear * (Mathf.Max(held, top) / top * SunDistanceLook.Share); // #4720: in step with the light
            lifted.a = 1f;
            return lifted.gamma;
        }

        /// <summary>The day's share, and how clear the air is around the player (Medium and up): z = the metres at which the ground
        /// mist is full (it sets in at a fifth of them), so what stands close keeps its full colour while the valleys behind it lie
        /// in the mist; w = the largest share of the soft veil that sets in from two fifths of them on and parts the ridges into layers — by how thick the air is.
        /// Fog weather and a world that is never clear keep the mist right up to the eye; at night it comes closer.</summary>
        private void PublishClearAir(float byDay, bool plainSky, bool station)
        {
            var env = Game?.Environment;
            float clear = plainSky || FxKit.Preset < QualityPreset.Medium || string.Equals(env?.Weather, "fog", System.StringComparison.Ordinal)
                ? 0f
                : Mathf.Lerp(0.6f, 1f, byDay) * (1f - Mathf.Clamp01(PersistentMist(env))) * (1f - _submerged);
            float air = Mathf.Lerp(0.55f, 1.15f, Mathf.Clamp01(env?.AtmosphereDensity ?? 0f));
            Shader.SetGlobalVector(LookDayId, new Vector4(
                byDay, station ? 0f : 1f, clear * 110f, clear * air * 0.42f));
        }

        /// <summary>This frame's light without the look's even star light and counter colour, both at luminance 1 (linear): the
        /// star's own hue, and the shade in the sky's own hue. Clouds that stay dark are drawn in them (<see cref="Clouds"/>).</summary>
        internal static Color PlainSunHue { get; private set; } = Color.white;

        internal static Color PlainShadeHue { get; private set; } = Color.white;

        /// <summary>The shade's hue (linear, luminance 1) as the clouds take it; black = none (the menu).</summary>
        internal static Color CloudShadeHue { get; private set; }

        /// <summary>How far the day's look has taken over from the plain light: 0 at night, up to sunrise and in a station, 1 from
        /// the early morning on.</summary>
        private static float DayWeight(float seenDay, bool station) => station ? 0f : Ramp(0.5f, 0.62f, seenDay);

        /// <summary>How far the evening is over, 0..1: an evening's sky turns violet over the glow, a day's shows this world's own colour.</summary>
        private static float HighDay(float seenDay) => Ramp(0.58f, 0.85f, seenDay);

        /// <summary>Whether this world's sky colour is named by its type (<c>PlanetType.SkyColor</c>) instead of rolled.</summary>
        internal static bool PaintedSky(GameBootstrap game)
            => (game?.Content?.GetPlanet(game.Environment?.Biome ?? string.Empty)?.SkyColor ?? 0) > 0;

        /// <summary>The sky's own hue (luminance 1); a sky too dark to have one (deep night) gives <paramref name="light"/>.</summary>
        private static Color SkyHue(Color light, Color zenith)
            => Color.Lerp(light, HueOf(zenith), Ramp(0.0035f, 0.0045f, Luminance(zenith)));

        /// <summary>The hue of the shade (luminance 1): the sky's own (<paramref name="skyHue"/>) — and the closer that is to the
        /// star's, the more of the counter colour instead (<see cref="GameLook.CounterHueNow"/>). The counter colour is the one
        /// across the colour wheel from the middle between this star and this sky, so every world has its own. A cold star
        /// keeps the sky's cold shade, and at night there is no counter colour. All colours are linear.</summary>
        private static Color ShadeHue(Color starHue, Color skyHue, Color zenith, float byDay)
        {
            // Compared by the angle on the colour wheel: a pale yellow star and a deep amber sky are the same colour.
            Color.RGBToHSV(starHue, out float starAngle, out float starSat, out _);
            Color.RGBToHSV(zenith, out float skyAngle, out float skySat, out _);
            float apart = Mathf.Abs(Mathf.DeltaAngle(starAngle * 360f, skyAngle * 360f));
            float same = starHue.r > starHue.b ? (1f - Ramp(25f, 95f, apart)) * Mathf.InverseLerp(0.1f, 0.4f, starSat) : 0f;
            float own = 1f - (0.2f * Mathf.InverseLerp(0.55f, 0.97f, skySat)); // a deeply coloured sky keeps a little more of itself

            Color counter = Counter(HueOf(Color.Lerp(starHue, SkyHue(starHue, zenith), 0.5f)));
            Color shade = Color.Lerp(skyHue, counter, same * own * byDay * GameLook.CounterHueNow);
            // Green is the one channel a shade must not lead with: on yellow sand and on skin it turns to olive. Where it does, red
            // comes up beside it and the shade reads blue to violet; the world's own sky still decides which of the two. A shade that
            // is blue already needs less of it: on dark rock more red would make it purple.
            float blue = Ramp(1.2f, 2.0f, shade.b / Mathf.Max(shade.g, 1e-3f));
            shade.r = Mathf.Lerp(shade.r, Mathf.Max(shade.r, shade.g * 0.98f), byDay * 0.8f * (1f - (0.6f * blue)));
            shade.b = Mathf.Lerp(shade.b, Mathf.Max(shade.b, shade.g * 1.15f), byDay); // … and blue with it: a green sky's shade is slate, not khaki
            shade = HueOf(shade);
            return CapSaturation(shade, 1f - (0.12f * byDay));
        }

        /// <summary>A pale sky (sRGB) as a clear one: a sky with hardly a colour of its own reads as an overcast day, so the paler it is
        /// the more it takes the blue-green of clear air, at the same brightness. A sky with a colour — orange, green, violet, a
        /// yellow one — is that world's mood and stays, and so does the pale cream to rose of a dusty world.</summary>
        private static Color ClearedSky(Color sky)
        {
            Color.RGBToHSV(sky, out float hue, out float sat, out float bright);
            float dusty = 1f - Ramp(20f, 34f, Mathf.Abs(Mathf.DeltaAngle(hue * 360f, 35f)));
            float pale = (1f - Ramp(0.16f, 0.36f, sat)) * (1f - (dusty * Ramp(0.03f, 0.10f, sat))) * 0.85f;
            return Color.Lerp(sky, Color.HSVToRGB(0.535f, 0.50f, Mathf.Min(1f, bright * 1.06f)), pale);
        }

        /// <summary>The shade on snow and ice (linear, luminance 1): the deep blue one sees in every fold of a glacier.</summary>
        private static readonly Color FrostShade = new Color(0.52f, 1.02f, 1.90f);

        /// <summary>1 for a strongly red sky, 0 for every other one, without a jump: such a sky is dark and glowing by nature, and made as
        /// bright as a blue one it turns pink.</summary>
        private static float EmberSky(Color sky)
        {
            Color.RGBToHSV(sky, out float hue, out float sat, out _);
            return Ramp(0.35f, 0.65f, sat) * (1f - Ramp(16f, 30f, Mathf.Abs(Mathf.DeltaAngle(hue * 360f, 4f))));
        }

        /// <summary>The colour of the clear sky overhead from the shade's hue (both luminance 1): the same cool side, but richer, and with
        /// blue stronger than green, for a sky that is greyer than the shadows under it looks like dust. Toward the evening
        /// (<paramref name="evening"/> 1) red comes back into it and it turns violet over the glow at the horizon. By day only a blue
        /// world shows it (<see cref="OwnSky.BlueShare"/>).</summary>
        private static Color SkyBlue(Color shade, float evening)
        {
            float rich = 1.45f;
            var sky = new Color(1f + ((shade.r - 1f) * rich), 1f + ((shade.g - 1f) * rich), 1f + ((shade.b - 1f) * rich));
            sky.r = Mathf.Max(Mathf.Min(sky.r, 0.52f * shade.g), 0.25f);
            sky.r = Mathf.Lerp(sky.r, Mathf.Max(sky.r, 1.12f * shade.g), evening);
            sky.g = Mathf.Max(sky.g, 0.4f);
            sky.b = Mathf.Max(sky.b, Mathf.Min(sky.g * 1.5f, sky.b * 1.9f));
            sky.g = Mathf.Max(sky.g, sky.b / 2.4f); // clear air is azure, not ink: some green always stays beside the blue
            sky.r = Mathf.Max(sky.r, 0.28f * sky.g);
            return HueOf(sky);
        }

        /// <summary>How bright the sky is overhead (linear): as bright as its own zenith. A richer blue has far less luminance than a richer
        /// yellow, so under a blue or violet sky the zenith would sink to night; it keeps half of the horizon's.</summary>
        private static float ZenithLevel(Color zenith, Color horizon)
        {
            float blue = Ramp(1.5f, 4f, zenith.b / Mathf.Max(zenith.g, 1e-3f));
            return Mathf.Max(Luminance(zenith) * 1.15f, 0.5f * blue * Luminance(horizon));
        }

        /// <summary>The strongest-coloured grounds worlds are made of, as their tiles' mean colours (linear): red sand, grass, ice and
        /// alien grass. Each loses most in a shade of another hue; every other ground lies between them.</summary>
        private static readonly Color[] ShadeGrounds =
        {
            new Color(0.578f, 0.117f, 0.037f), new Color(0.034f, 0.240f, 0.016f),
            new Color(0.258f, 0.589f, 0.746f), new Color(0.031f, 0.0005f, 0.0896f),
        };

        /// <summary>The ambient's share for a shade of the hue <paramref name="now"/>. A counter hue has the light's luminance, but
        /// coloured ground gives less of it back, and least where the slider holds its colour back; the share makes up for that,
        /// so every ground lies equally deep in the shade, whatever its colour. At night it is the plain share.</summary>
        private static float ShadeLevel(Color plain, Color now, float byDay)
        {
            float held = GameLook.StyleVector.x, need = 1f;
            foreach (Color ground in ShadeGrounds)
            {
                need = Mathf.Max(need, Luminance(plain * ground) / Mathf.Max(Luminance(now * HoldChroma(ground, held)), 1e-3f));
            }

            float share = GameLook.AmbShareNow * Mathf.Min(need, 1.4f);
            return Mathf.Lerp(GameLook.PlainAmbShare, share, byDay);
        }

        /// <summary><c>BbtsHoldChroma</c> of AtmosphereCommon.hlsl: a linear colour with its saturation above 0.55 held back by
        /// <paramref name="amount"/>.</summary>
        private static Color HoldChroma(Color c, float amount)
        {
            float hi = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), lo = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            float sat = Mathf.Max((hi - lo) / Mathf.Max(hi, 1e-4f), 1e-4f);
            float share = (sat - (Mathf.Max(sat - 0.55f, 0f) * amount)) / sat, lum = Luminance(c);
            return new Color(lum + ((c.r - lum) * share), lum + ((c.g - lum) * share), lum + ((c.b - lum) * share));
        }

        /// <summary>Greys a hue of luminance 1 just enough that its weakest channel keeps 1 - <paramref name="cap"/> of its
        /// strongest: shade in a pure primary would hide what the things in it are made of.</summary>
        private static Color CapSaturation(Color hue, float cap)
        {
            float top = Mathf.Max(hue.r, Mathf.Max(hue.g, hue.b));
            float low = Mathf.Min(hue.r, Mathf.Min(hue.g, hue.b));
            float missing = ((1f - cap) * top) - low;
            return missing <= 0f ? hue : Color.Lerp(hue, Color.white, missing / (missing + cap));
        }

        /// <summary>The world's light on the ground: evened out by <paramref name="evened"/> (<see cref="EvenedShare"/>), so under a
        /// white to yellow star snow, sand and metal keep their own colours, while the sky, the haze and the glow around the
        /// star go on carrying its hue. The brightness stays the same.</summary>
        private static Color AdaptedLight(Color tint, float evened)
        {
            Color light = ShaderColor.Srgb(tint);
            float lum = Luminance(light);
            var calm = Color.Lerp(light, new Color(lum, lum, lum), GameLook.EyeAdaptNow * evened);
            calm.a = 1f;
            return calm.gamma;
        }

        /// <summary>The other side of the colour wheel from <paramref name="hue"/> (luminance 1): what the light lacks.</summary>
        private static Color Counter(Color hue)
        {
            static float Opposite(float c) => Mathf.Clamp(1f + ((1f - c) * 2.4f), 0.35f, 2.2f);
            return HueOf(new Color(Opposite(hue.r), Opposite(hue.g), Opposite(hue.b)));
        }

        /// <summary>A linear colour at luminance 1.</summary>
        private static Color HueOf(Color linear)
        {
            float lum = Mathf.Max(Luminance(linear), 1e-4f);
            return new Color(linear.r / lum, linear.g / lum, linear.b / lum);
        }

        /// <summary>The light itself: the shares of ambient and sun, the texture calm, the crown mode and flutter, the
        /// hand's share, the soft edges, grain and rim, and the two ambient colours with the sun's hue.
        /// <paramref name="ambientHue"/> is the ambient light from above at luminance 1.</summary>
        private static void PublishLookLight(Color lightHue, Color ambientHue, float lum, float ambShare, float sunShare)
        {
            // Both ambient colours carry the sun light's luminance, so the look moves hue and contrast, not brightness.
            Color ambSky = ambientHue * lum;
            Color ambGround = lightHue * (lum * GameLook.GroundLevel);

            int meanMip = DistanceSoftLook.TileMeanMip(BlockTextureAtlas.Tile, QualitySettings.globalTextureMipmapLimit);
            Shader.SetGlobalVector(LookId, new Vector4(1f, Mathf.Clamp01(GameLook.CalmNow), ambShare, sunShare));
            Shader.SetGlobalVector(Look2Id, new Vector4(
                meanMip, GameLook.CrownMode, Mathf.Clamp(GameLook.Flutter, 0f, 4f), Mathf.Clamp01(GameLook.Hand)));
            Shader.SetGlobalVector(Look3Id, new Vector4(
                Mathf.Clamp(GameLook.SoftEdgeNow, 0f, 0.4f), Mathf.Clamp01(GameLook.JointNow), Mathf.Clamp(GameLook.GrainNow, 0f, 2f),
                Mathf.Clamp(GameLook.RimNow, 0f, 2f)));
            Shader.SetGlobalVector(LookStyleId, GameLook.StyleVector); // the player's look slider (GameLook.Style.cs)
            Shader.SetGlobalVector(AmbSkyId, new Vector4(ambSky.r, ambSky.g, ambSky.b, 1f));
            Shader.SetGlobalVector(AmbGroundId, new Vector4(ambGround.r, ambGround.g, ambGround.b, 1f));
            Shader.SetGlobalVector(LookSunHueId, new Vector4(lightHue.r, lightHue.g, lightHue.b, lum));
            Shader.SetGlobalFloat(LookModelId, 1f);
        }

        /// <summary>Staged crowns: the range of the real clusters, the cross-fade's width and the band right at the eye in
        /// which a cube shrinks away, the leaf picture on their small cubes, and the eye with the clusters' shadow range
        /// (published for the shadow pass, which renders from the sun's view).</summary>
        private static void PublishNearCrowns()
        {
            float crownRange = GameLook.CrownRangeNow;
            float crownNear = Mathf.Max(0f, GameLook.CrownNear);
            Shader.SetGlobalVector(Look4Id, new Vector4(
                crownRange, Mathf.Clamp(GameLook.CrownFade, 0.5f, Mathf.Max(0.5f, crownRange)), crownNear, crownNear * 0.4f));
            Shader.SetGlobalVector(LookLeafId, GameLook.LeafPictureNow);
            Shader.SetGlobalVector(LookCrownMidId, GameLook.CrownMidNow); // the tufts of the middle distance (CrownTufts)

            var eye = Camera.main;
            if (eye != null)
            {
                Vector3 eyePos = eye.transform.position;
                Shader.SetGlobalVector(LookEyeId, new Vector4(eyePos.x, eyePos.y, eyePos.z, GameLook.CrownShadowNow));
            }
        }

        /// <summary>Grass clumps, plant bodies and fur: their ranges and the bands at their ends.</summary>
        private static void PublishNearGround()
        {
            // Grass clumps: their range, the last third of it over which they grow out of the ground, the height factor,
            // and how much the carpet under them is calmed; grass takes the softened sun shadow of the ground beneath it.
            float grassRange = GameLook.GrassRangeNow;
            Shader.SetGlobalVector(LookGrassId, new Vector4(
                grassRange, Mathf.Max(1f, grassRange * 0.35f), Mathf.Clamp(GameLook.GrassHeight, 0.2f, 3f),
                Mathf.Clamp01(GameLook.GrassCalm)));
            Shader.SetGlobalFloat(LookGrassShadowId, LookProbe.GrassShadowSingle ? 0f : 1f);
            if (HighDetails.Grass)
            {
                GameLook.ApplyCarpetAo(MeadowAssets.ShellMaterial); // the carpet out of the SSAO (it flickered there)
            }

            // Plant bodies: their range, the band at its end over which plant by plant changes to its crossed picture, and how far they cast their own
            // shadows. Zero until bodies can be drawn — a picture is never hidden without a body to take its place.
            bool plantsReady = PlantBodies.Ready;
            Shader.SetGlobalVector(LookPlantId, new Vector4(
                plantsReady ? GameLook.PlantRangeNow : 0f, GameLook.PlantFadeNow, plantsReady ? GameLook.PlantShadowNow : 0f, 0f));

            // Fur: the short felt's range and the band at its end over which the blades shrink away.
            GameLook.AdaptCoatRange();
            float coatRange = GameLook.CoatRangeNow;
            Shader.SetGlobalVector(LookCoatId, new Vector4(coatRange, Mathf.Min(4f, Mathf.Max(0.5f, coatRange * 0.25f)), 0f, 0f));
        }

        /// <summary>The sun's direction for the model light (the block shader's <c>_Sc_SunDir</c>, under a name every
        /// shader that includes AtmosphereCommon can read) and how far the ground's light is evened out under this star.</summary>
        private static void PublishLookSun(Vector3 toSun, float evened)
            => Shader.SetGlobalVector(LookSunDirId, new Vector4(toSun.x, toSun.y, toSun.z, evened));

        /// <summary>Menu: models keep the studio light, the sky dome draws no gradient, nothing mirrors
        /// the glow around a sun and no window is lit.</summary>
        private static void ResetLook()
        {
            Shader.SetGlobalFloat(LookModelId, 0f);
            Shader.SetGlobalVector(LookId, Vector4.zero); // blocks too: the last world's ambient light and sun share stayed on the menu's ship
            Shader.SetGlobalVector(SkyZenithId, Vector4.zero);
            CloudShadeHue = Color.clear;
            AirLook.Off();
            Shader.SetGlobalVector(LookDayId, Vector4.zero);
            Shader.SetGlobalVector(FogSunId, Vector4.zero);
            Shader.SetGlobalFloat(WindowGlowId, 0f);
            Shader.SetGlobalVector(GlowHazeId, Vector4.zero); // no lava or crystal glow on the menu's ship
            MeltAir.Off();
        }

        /// <summary>The sky straight overhead: the same hue, darker and more saturated than the horizon (by day as far as the look
        /// slider says).</summary>
        internal static Color Zenith(Color sky, float byDay)
        {
            Color.RGBToHSV(sky, out float h, out float s, out float v);
            float sat = Mathf.Lerp(GameLook.ZenithSat, GameLook.ZenithSatNow, byDay);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * sat + 0.08f), Mathf.Clamp01(v * GameLook.ZenithDark));
        }

        private static float Luminance(Color linear) => 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
    }
}
