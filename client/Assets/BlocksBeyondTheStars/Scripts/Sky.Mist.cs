// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The haze of the Sky (#2393, #2406, #3270–#3272): the distance veil, the underwater murk, the height fog with its wisps
    /// (#3271) and its own lit colour (the world's <c>MistColor</c>, #3269), the cloud band at altitude (#3272), the colour a
    /// fog, dust or ion-storm episode gives all of it (#3270) and the cloud shadows. The rules are <see cref="MistLook"/>
    /// (Client.Core, tested headless); this file turns them into the globals <c>AtmosphereCommon.hlsl</c> reads (its header
    /// lists the layouts). Unity's own fog is only mirrored for the few legacy <c>Unlit/*</c> materials
    /// (<see cref="MirrorLegacyFog"/>) — the project's shaders never read it, and the Sky is its only writer.
    /// </summary>
    public sealed partial class Sky
    {
        private static readonly int MistWispId = Shader.PropertyToID("_Sc_MistWisp");
        private static readonly int MistCamId = Shader.PropertyToID("_Sc_MistCam");
        private static readonly int MistColorId = Shader.PropertyToID("_Sc_MistColor");
        private static readonly int MistFloorId = Shader.PropertyToID("_Sc_MistFloor"); // the low ground the mist cards stand on (MistCard.shader)
        private static readonly int CloudBandId = Shader.PropertyToID("_Sc_CloudBand");
        private static readonly int CloudBandColorId = Shader.PropertyToID("_Sc_CloudBandColor");
        private static readonly int AirFarId = Shader.PropertyToID("_Sc_AirFar"); // clear air, see AtmosphereCommon.hlsl
        private static readonly int AirSkyId = Shader.PropertyToID("_Sc_AirSky");
        private static readonly int AirCoolId = Shader.PropertyToID("_Sc_AirCool");

        private float _airStorm; // how far fog weather, a sandstorm or ash has taken over the air, 0..1

        private static readonly int DistSoftId = Shader.PropertyToID("_Sc_DistSoft"); // #3461/#3462, see AtmosphereCommon.hlsl
        private static readonly int DistSoftRangeId = Shader.PropertyToID("_Sc_DistSoftRange"); // #3481, see AtmosphereCommon.hlsl

        /// <summary>#3462: the "Soft distance" switch, already gated to High on a desktop client
        /// (<see cref="DistanceSoftView.EnabledFor"/>; wired by WorldRig, pushed live by the settings). Off until wired.</summary>
        public bool DistanceSoftEnabled;

        /// <summary>#3480: the "Soft distance" switch as stored — it governs the texture softening on every preset (the browser
        /// has no row and keeps the default, on). Wired by WorldRig, pushed live by the settings.</summary>
        public bool TextureSoftEnabled = true;

        /// <summary>#3462: the player's Reduced effects — keeps the far field sharp (the blur is a comfort risk).</summary>
        public bool ReducedEffects;

        /// <summary>#3462: the soft-distance blur's largest blend right now (0 = nothing to draw: no air, indoors, under
        /// water, the haze or the switch off, the flight view). <see cref="DistanceSoftView"/> enqueues its pass only above 0.</summary>
        public float DistanceBlur01 { get; private set; }

        /// <summary>Seconds the cloud band takes to come or go completely when the weather changes.</summary>
        private const float BandEaseSeconds = 20f;

        /// <summary>#3272: 0..1 how much of the world's cloud band the weather brings right now (eased over ~20 s; 0 for a world
        /// without a band, in an airless sky, in the flight view or with "Cloud fog" off). Independent of where the camera is,
        /// so the cloud deck can read it from above, below or inside a cave.</summary>
        public float CloudBandCover01 { get; private set; }

        /// <summary>#3271: 0..1 the world's height-fog strength right now — its mist amount × the time of day × the weather
        /// (<see cref="MistLook.HeightFogStrength"/>). Independent of the player's switches and of where the camera is; 0 in an
        /// airless sky and in the flight view. The mist cards read it.</summary>
        public float MistStrength01 { get; private set; }

        /// <summary>#3271: the lit mist colour (sRGB, alpha 1): the world's own mist colour under the daylight (a dark blue-grey
        /// at night, never black), tinted by a fog, dust or ion-storm episode and a festival; on a world without a mist colour
        /// of its own, the sky colour. The mist cards and the cloud deck tint with it.</summary>
        public Color MistColorLit { get; private set; } = Color.white;

        private byte[] _noiseG, _noiseB;  // CPU copies of the noise texture's even green and blue sheets (CloudNoiseSheet)
        private Vector2 _mistUv;          // the wisp sheet's wind drift (texture units, wrapped)
        private Vector4 _mistCam = new Vector4(1f, 0.5f, 1f, 0f); // _Sc_MistCam, see AtmosphereCommon.hlsl
        private float _bandCover;         // eased cover (CloudBandCover01)
        private bool _bandEased;          // false until the first band frame on this world (snaps)
        private float _bandBaseY, _bandTopY;
        private static float _inCloud;    // 0..1 the camera stands in the band: the sky behind turns cloud, the sun dims

        /// <summary>How far the camera stands inside a cloud (0..1), for what hangs in the sky behind it (GreatSkyBody).</summary>
        internal static float InCloud01 => _inCloud;
        private Color _bandColorSrgb = Color.white;
        private MistRgb _tintColor = new MistRgb(1f, 1f, 1f); // the weather's haze colour (#3270), eased
        private float _tintSky, _tintMist;                    // ... and its eased weights
        private float _nextAtmosphereLog;

        /// <summary>A small tiling noise texture (#2394), baked once, no asset: red = the cloud-shadow sheet (unchanged), green
        /// and blue = two even sheets the mist's wisps morph between and the cloud band reads its holes off (#3271/#3272). The
        /// green and blue bytes stay on the CPU too, for the camera's wisp factor and the camera-in-cloud value.</summary>
        private Texture2D BuildCloudNoise()
        {
            byte[] shadow = CloudNoiseSheet.Bake(CloudNoiseSheet.ShadowSeed);
            _noiseG = CloudNoiseSheet.BakeEven(CloudNoiseSheet.WispSeedA);
            _noiseB = CloudNoiseSheet.BakeEven(CloudNoiseSheet.WispSeedB);
            int size = CloudNoiseSheet.Size;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "CloudShadowNoise",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(shadow[i], _noiseG[i], _noiseB[i], 255);
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>#3271: the wisp sheet drifts downwind, slower than the clouds (a calm day still creeps).</summary>
        private void TickMistDrift(Vector2 windDir, float worldDt)
        {
            float freq = MistLook.WispFrequency(Game?.Environment?.MistWispiness ?? 0.5f);
            float speed = 0.3f + 2.2f * (Game != null ? Game.WindSpeed : 0f); // m/s
            // uv = position × freq + drift: subtracting moves the pattern along +windDir, the way the grit and the leaves go.
            _mistUv -= windDir * (speed * worldDt * freq);
            _mistUv = new Vector2(Mathf.Repeat(_mistUv.x, 1f), Mathf.Repeat(_mistUv.y, 1f));
        }

        /// <summary>
        /// Distance fog in the sky colour, so the world fades into the horizon. Storms pull it in, night thickens it a little;
        /// airless bodies (space sky) and the space view stay clear. Then the underwater murk, the height fog with its wisps and
        /// colour, the cloud band and the cloud shadows — every value a global the shared haze applies. #3414: what is LOOKED at
        /// (the night's haze distance, the water murk's and the mist's colours) takes <paramref name="seenDay"/>, the day night
        /// sight raises; what the sun DOES (the height fog's time of day, the cloud shadows) keeps the real <paramref name="day"/>.
        /// </summary>
        private void ApplyFog(Color sky, Color sun, float weatherIntensity, float day, float seenDay, bool spaceSky)
        {
            bool fog = !spaceSky && (Game == null || !Game.SpaceViewActive);
            if (Game != null)
            {
                Game.FogActive = fog; // #1822: the renderer cull reads it
            }

            if (!fog)
            {
                SetCloudShadow(Vector4.zero);
                ClearMist();
                SetFog(ThinAir(seenDay)); // off, but for the far ground of an airless world
                PublishSkyVeil(true, 0f, 1f, 0f); // #4089: a space sky never gets the water's veil — the stars stay
                return;
            }

            AirLook.PublishThinGlow(Color.clear); // the haze would take the last moon's glow for its colour
            var env = Game?.Environment;
            float airDensity = env?.AtmosphereDensity ?? 0.4f;
            float tod = env != null ? Game.LocalTimeOfDay : 0.5f;
            // Scale the fog to the actual render distance (view-distance chunks × 16-block chunk), so the haze engages WITHIN
            // the streamed terrain instead of beyond it and softly hides the chunk pop-in at the boundary.
            float renderDist = Mathf.Max(32f, ViewChunks * 16f);
            float far = DistanceFogEnd(env, renderDist, airDensity, weatherIntensity, seenDay, tod);
            far = PilotSight(far);

            // Where the haze begins, as a fraction of the far edge: thin/clear-air worlds stay CRISP across the near + mid
            // distance and only veil the far edge (high start), while soupy worlds haze from much closer in (low start).
            // Weather that already crushed `far` keeps its near, dense look — a small `far` lands the haze close anyway.
            float fogStart = DistanceSoftLook.HazeStart(far, airDensity);
            MirrorLegacyFog(sky, fogStart, far);

            // The actual visible haze: an explicit distance blend the shaders apply. Reaches FULL opacity at the far edge, so
            // the last ring dissolves completely into the sky colour before it appears; per-world character lives in WHERE the
            // haze sits, not how opaque it gets. Faded out indoors via _indoor so the cabin never hazes.
            float maxHaze = (FogEnabled ? 1f : 0f) * Mathf.Clamp01(1f - _indoor); // 0 indoors (aboard at dusk the share went past 1: a negative haze) or when the player disabled fog
            ApplyUnderwater(sky, seenDay, airDensity, ref fogStart, ref far, ref maxHaze);
            SetFog(new Vector4(fogStart, far, maxHaze, (FogEnabled || _submerged > 0.001f) ? 1f : 0f));
            PublishSkyVeil(spaceSky, fogStart, far, maxHaze);
            ApplyDistanceSoft(env, renderDist, airDensity);

            float exposure = Probe != null ? Probe.CameraExposure : 1f;
            float mist = ApplyHeightFog(env, tod, day, exposure);
            ApplyMistColours(env, sky, sun, seenDay, weatherIntensity);
            ApplyCloudBand(env, weatherIntensity);
            PublishAir(env, sky, renderDist, far, airDensity, weatherIntensity, seenDay, mist);
            Shader.SetGlobalVector(MistCamId, _mistCam);
            float cover = ApplyCloudShadows(env, weatherIntensity, day, exposure);
            LogAtmosphere(fogStart, far, maxHaze, mist, exposure, tod, cover);
        }

        /// <summary>A world without air has no haze, but its far ground falls off into the thin glow along the horizon
        /// (<see cref="AirLook.ThinGlow"/>, drawn by <see cref="FarRanges"/>): bright ground that ran on to the last block unchanged stood
        /// like a wall before the black sky. The near and middle ground stays razor-sharp, over a lava lake too. Nothing where there is no
        /// ground (<see cref="AirLook.AirlessGround"/>), and neither glow nor fall-off with the haze switched off: a band behind ground that
        /// runs on unchanged is the same wall.</summary>
        private Vector4 ThinAir(float day)
        {
            var env = Game?.Environment;
            Color glow = FogEnabled && AirLook.AirlessGround(Game) ? AirLook.ThinGlow(env.SkyColor, _glowNow, day) : Color.clear;
            AirLook.PublishThinGlow(glow);
            if (glow.a <= 0f)
            {
                return FogOff;
            }

            // The haze blends toward the glow here (BbtsHazeMix); _Sc_FogSky stays the black sky, for hulls, crystals and ice mirror it.
            // Neither the last world's mist may lie in it nor the hot mist of a lava lake, which goes by the exposure in w: at 0 there
            // is none, and a face takes the glow by its own skylight, so caves stay dark.
            Shader.SetGlobalVector(FogHeightId, new Vector4(0f, 1f, 0f, 0f));
            float end = Mathf.Max(Mathf.Max(32f, ViewChunks * 16f), FarSight);
            return new Vector4(Mathf.Min(140f, 0.45f * end), end, 0.8f * (1f - Mathf.Clamp01(_indoor)), 1f);
        }

        /// <summary>How clean the day's air is (<see cref="AirLook"/>): under a high sun in calm weather, and less of it the more fog, dust
        /// or standing mist the air of this world holds. A misty world keeps part of its mist at noon too.</summary>
        private void SetCleanAir(float sunHeight, float weatherIntensity, Color star, bool none)
        {
            float standing = Mathf.Max(PersistentMist(Game?.Environment), 0.4f * Ramp(0.5f, 0.9f, MistStrength01));
            AirLook.SetDay(!none, sunHeight, weatherIntensity, Mathf.Max(standing, Mathf.Max(_airStorm, _tintSky)), PaintedSky(Game), PlainStar(star));
        }

        /// <summary>
        /// #3461/#3462: the distance softness (<see cref="DistanceSoftLook"/>) — the texture softening along the haze and the
        /// soft-distance blur's blend and band, both only where the world has air (the server sends density 0 for every
        /// airless world, the crystal world included, so it stays as sharp as the moons) and faded out indoors and under
        /// water; the blur also steps back underground (a long tunnel is not "far away in the air") — keyed on
        /// <see cref="AtmosphereProbe.UndergroundFactor"/>, not on the camera's open-sky exposure, which is 0 under any tree
        /// crown and would switch the blur off for a player looking out of a forest over a valley. No env yet = no air.
        /// w carries the atlas mip with one texel per tile (Potato's mip limit halves the atlas).
        /// <para>#3480: the "Soft distance" switch governs the texture softening too. #3481: both run on the world's
        /// clear-weather haze range (<see cref="DistanceSoftLook.ClearHaze"/>) — the weather still hazes the view in, but no
        /// longer drags the softening close — and the blur band starts no nearer than the streamed chunks' edge
        /// (<paramref name="renderDist"/>): the range goes out as <c>_Sc_DistSoftRange</c> (x/y the texture ramp, z the
        /// blur band's end).</para>
        /// </summary>
        private void ApplyDistanceSoft(WorldEnvironment env, float renderDist, float airDensity)
        {
            float density = env?.AtmosphereDensity ?? 0f;
            float open = (1f - _indoor) * (1f - _submerged);
            float aboveGround = Probe != null ? 1f - Probe.UndergroundFactor : 1f;
            float fade = DistanceSoftLook.TextureFade(density, TextureSoftEnabled, FogEnabled) * open;
            DistanceBlur01 = DistanceSoftLook.BlurBlend(density, DistanceSoftEnabled, FogEnabled, ReducedEffects) * open * Mathf.Clamp01(aboveGround);
            int meanMip = DistanceSoftLook.TileMeanMip(BlockTextureAtlas.Tile, QualitySettings.globalTextureMipmapLimit);
            int farView = FarSight;
            float baseFar = BlocksBeyondTheStars.Client.FarTerrain.FarHaze.BaseFar(renderDist, farView, airDensity);
            var (clearStart, clearEnd) = DistanceSoftLook.ClearHaze(baseFar, renderDist, PersistentMist(env), airDensity);
            float band = DistanceSoftLook.BlurBandStart(clearStart, clearEnd, renderDist);
            Shader.SetGlobalVector(DistSoftId, new Vector4(fade, DistanceBlur01, band, meanMip));
            Shader.SetGlobalVector(DistSoftRangeId, new Vector4(clearStart, clearEnd, Mathf.Max(clearEnd, band + 1f), 0f));
        }

        /// <summary>
        /// Clear air over far land. The linear haze is full about halfway to the end of the far view, so on a clear day everything
        /// behind it was one flat tone under a hard line. While the air is clear a veil takes over that thickens evenly up to the
        /// horizon: ridge stands behind ridge, each paler than the one before it. How thick it is follows the world's air (a thin
        /// sky shows the land almost to the end, a soupy one closes in early) and whatever pulls the haze in for a while (dawn, the
        /// night, a festival). Bad weather, a world that is never clear and the water keep the plain haze.
        /// <para>With it go the light the haze ends in — the sky dome's own along the horizon, so land and sky meet without a
        /// line —, how much the ground mist may hide in clear air (the mistiest worlds keep more of theirs) and the sky's second,
        /// cooler hue across from the sun. A sky painted in the data keeps its one colour.</para>
        /// <para>Under a high sun the air is clean (<see cref="AirLook"/>): the ground mist hides less, the star's side of the sky warms
        /// hardly more than any other, and the second hue turns less and may have a little more colour.</para>
        /// </summary>
        private void PublishAir(WorldEnvironment env, Color sky, float renderDist, float far, float airDensity, float weatherIntensity, float seenDay, float mist)
        {
            bool storm = string.Equals(env?.Weather, "fog", System.StringComparison.Ordinal) || env?.Precipitation is "sandstorm" or "ash";
            float above = (1f - _submerged) * (1f - _inCloud);
            _airStorm = Mathf.MoveTowards(_airStorm, storm ? 1f : 0f, Time.deltaTime / 4f); // the air clears and thickens, it does not switch
            float clear = (1f - _airStorm) * above * (1f - Mathf.Clamp01(weatherIntensity)) * (1f - Mathf.Clamp01(PersistentMist(env))) * (1f - Mathf.Clamp01(_tintSky));

            int farView = FarSight;
            float density = Mathf.Clamp01(airDensity);
            float pulledIn = BlocksBeyondTheStars.Client.FarTerrain.FarHaze.BaseFar(renderDist, farView, airDensity) / Mathf.Max(far, 1f);
            float thick = 2.6f * Mathf.Lerp(0.7f, 1.2f, density) * Mathf.Clamp(pulledIn, 1f, 3f)
                          * Mathf.Lerp(0.35f, 1f, Ramp(0.05f, 0.3f, density)) * (1f + (1.5f * Ramp(0.6f, 1f, density)));
            float free = Mathf.Lerp(66f, 110f, DayWeight(seenDay, false));
            Shader.SetGlobalVector(AirFarId, new Vector4(farView, free, thick, farView > renderDist ? clear * (Game.Views.FarSight is { } sight ? sight.VeilShare(renderDist) : 1f) : 0f));

            bool painted = PaintedSky(Game);
            float hides = Mathf.Lerp(0.55f, 0.9f, Mathf.InverseLerp(0.3f, 0.8f, mist));
            Shader.SetGlobalVector(AirSkyId, new Vector4(above, clear, AirLook.MistHides(hides), painted ? 0f : AirLook.WarmSide));
            AirLook.PublishAir(sky, above);

            (float turn, float sat, float side) = AirLook.CoolSide();
            Color cool = CoolSide(sky, turn, sat);
            float share = painted ? 0f : side * (GameLook.HazeHueNow / 0.7f) * (1f - (0.6f * GlowField)) * clear;
            Shader.SetGlobalVector(AirCoolId, new Vector4(cool.r, cool.g, cool.b, share));
        }

        /// <summary>The sky's second hue (linear, luminance 1): its own hue turned a part of the way toward violet and greyer, so an
        /// orange sky runs into mauve or rose across from the sun and a green one into sea green or blue. Nothing but this world's sky decides it. A hue
        /// about as far from violet either way (yellow-green) turns less, so no change of the light makes it jump.
        /// <paramref name="most"/> = the widest turn (degrees), <paramref name="cap"/> = the most colour it takes over from the sky.</summary>
        private static Color CoolSide(Color sky, float most, float cap)
        {
            const float Violet = 270f;
            Color.RGBToHSV(sky, out float hue, out float sat, out _);
            float way = Mathf.DeltaAngle(hue * 360f, Violet);
            float turn = Mathf.Min(Mathf.Abs(way), most, (180f - Mathf.Abs(way)) * 1.5f);
            hue = Mathf.Repeat((hue * 360f) + (Mathf.Sign(way) * turn), 360f) / 360f;
            return HueOf(ShaderColor.Srgb(Color.HSVToRGB(hue, Mathf.Min(sat * 0.8f, cap) + 0.04f, 1f)));
        }

        /// <summary>Where the distance haze is complete (metres): the far-view range by the air's thinness, pulled in by storms,
        /// the night, fog weather, a festival's cosy haze, sand and ash storms and the dawn/dusk valley haze.</summary>
        private float DistanceFogEnd(WorldEnvironment env, float renderDist, float airDensity, float weatherIntensity, float day, float tod)
        {
            // Per-world air thickness sets where the haze sits. The multiplier is capped so the haze never sits past the
            // streamed terrain edge (#388). #1822: with far terrain behind the chunks the haze no longer has to hide their
            // edge — it reaches out toward the far-view range, by how thin the air is (FarHaze).
            int farView = FarSight;
            float far = BlocksBeyondTheStars.Client.FarTerrain.FarHaze.BaseFar(renderDist, farView, airDensity);

            far *= Mathf.Lerp(1f, 0.8f, weatherIntensity); // storms haze in a bit more
            far *= Mathf.Lerp(0.9f, 1f, day);                // night a touch hazier than day

            // Fog weather (a transient state like rain/storm): a real pea-souper — well inside the view.
            if (string.Equals(env?.Weather, "fog", System.StringComparison.Ordinal))
            {
                far = Mathf.Min(far, renderDist * Mathf.Lerp(0.5f, 0.28f, Mathf.Clamp01(weatherIntensity)));
            }

            // #3004: a festival's cosy haze pulls the fog in a little (never a pea-souper: at most 40 % nearer).
            var festivalFx = FestivalMood.Effects(Game);
            if (festivalFx != null && festivalFx.FogBoost > 0f)
            {
                far *= 1f - 0.4f * Mathf.Clamp01(festivalFx.FogBoost);
            }

            // Sandstorms / ash storms CRUSH visibility — a wall of dust you can get lost in.
            string precip = env?.Precipitation ?? string.Empty;
            if (precip is "sandstorm" or "ash")
            {
                far = Mathf.Min(far, renderDist * 0.3f);
            }

            // Dawn/dusk valley fog: a soft haze band around sunrise/sunset on calm days, burning off toward noon.
            float dawn = Mathf.Max(0f, 1f - Mathf.Abs(tod - 0.27f) * 14f) + Mathf.Max(0f, 1f - Mathf.Abs(tod - 0.73f) * 14f);
            if (dawn > 0f && weatherIntensity < 0.4f)
            {
                far = Mathf.Lerp(far, far * 0.7f, dawn);
            }

            // #3269 follow-up: a world that is never clear (the gas giants) keeps its view short, the haze swelling and thinning.
            return MistLook.PersistentFar(far, renderDist, PersistentMist(env));
        }

        /// <summary>How far the far land lets the haze reach (blocks); 0 without far land.</summary>
        private int FarSight => Game != null ? Game.HazeSightNow : 0;

        /// <summary>A pilot over a planet sees at least a little way through every weather, and never past the end of the land; on foot
        /// <paramref name="far"/> stays as it is.</summary>
        private float PilotSight(float far)
        {
            float aloft = Game != null && Game.Views.FarSight is { } sight ? sight.Aloft : 0f;
            return aloft <= 0f ? far : Mathf.Lerp(far, AirSight.HazeEnd(far, FarSight > 0 ? FarSight : float.MaxValue, airborne: true), aloft);
        }

        /// <summary>The haze that never burns off on this world right now (0 on every world without a mist floor).</summary>
        private float PersistentMist(WorldEnvironment env)
            => env == null ? 0f : MistLook.PersistentMist(env.MistAmount, env.MistFloor, Game != null ? Game.WorldTime : Time.time);

        /// <summary>#3270: Unity's own fog. Only the few materials still on Unity's legacy <c>Unlit/Color</c> and
        /// <c>Unlit/Transparent</c> shaders read it (geyser cubes, lava falls, mining sparks, unlit creature parts, ship build
        /// and damage effects, drop-packet icons); every project shader hazes through AtmosphereCommon. Mirrored from the real
        /// distance haze — the same (weather-tinted) sky colour, start and end, off with the haze switch — so those objects
        /// fade with the landscape instead of standing out of it. The Sky is its only writer.</summary>
        private void MirrorLegacyFog(Color sky, float start, float end)
        {
            RenderSettings.fog = FogEnabled;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sky;
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = end;
        }

        /// <summary>#2401: under water the view closes in to a few metres in the water's own colour (clear seas see farther
        /// than murky swamps — the atmosphere density stands in for the water's clarity), independent of the player's haze
        /// switch: this is the water, not the weather. Eased over ~0.3 s so a dive does not snap. #3335: in Ressaw the murk is
        /// its own milky white — it glows, so neither the world's water colour nor the night dims it — and the view closes in
        /// sooner: milky, you make out shapes, not detail. #3644: the Grand Technicians' red fluid closes in the same way, in its
        /// own glowing red. #3699: a planet type may name its water's own view (<c>waterView</c> — the sea worlds see ~30 m);
        /// the reach comes from <see cref="UnderwaterView"/> and is published as <see cref="UnderwaterReach"/>.</summary>
        private void ApplyUnderwater(Color sky, float day, float airDensity, ref float fogStart, ref float far, ref float maxHaze)
        {
            bool under = UnderwaterEnabled && Camera != null && Game != null && !Game.SpaceViewActive
                         && Game.IsWaterAt(Camera.transform.position);
            _submerged = Mathf.MoveTowards(_submerged, under ? 1f : 0f, Time.deltaTime * 3.5f);
            UnderwaterFog = _submerged;
            float surfaceY = under ? WaterSurfaceAbove(Camera.transform.position) : 0f;
            if (under)
            {
                _murkLook = LiquidLookAt(Camera.transform.position); // kept while the murk fades out after surfacing
                _waterDepth = surfaceY - Camera.transform.position.y; // #4089: the sky veil's depth, latched the same way
            }

            if (_submerged > 0.001f)
            {
                bool glowing = LiquidLook.GlowsStill(_murkLook); // #3335/#3644: Ressaw, the red fluid
                float waterFar = UnderwaterView.FarFor(_murkLook, PlanetWaterView(), airDensity, SuitSight()); // #3699, #4930
                UnderwaterReach = waterFar;
                fogStart = Mathf.Lerp(fogStart, 0.5f, _submerged);
                far = Mathf.Lerp(far, waterFar, _submerged);
                maxHaze = Mathf.Lerp(maxHaze, 1f, _submerged);
                Color water = glowing ? (_murkLook == LiquidLookKind.RedFluid ? RedFluidMurk : RessawMurk)
                    : WaterColours.Blend(new Color(0.08f, 0.26f, 0.42f), Game.Environment, 0.8f, Time.time) * Mathf.Lerp(0.6f, 1f, day);
                Color deep = Color.Lerp(sky, water, _submerged);
                deep.a = 1f;
                Shader.SetGlobalColor(FogSkyId, ShaderColor.Srgb(deep));
                Shader.SetGlobalVector(FogSunId, new Vector4(0f, 0f, 0f, 0f)); // no golden haze under water
            }

            Shader.SetGlobalVector(UnderwaterId, new Vector4(under ? 1f : 0f, surfaceY, Time.time, 0f));
            // #2414: the sea surface (from the far-terrain world info the server sends on join) keeps wet ground and snow
            // caps off the seabed; a world without a sea (or before the info arrived) publishes a very low value.
            Shader.SetGlobalFloat(SeaLevelId, Game?.FarView != null ? Game.FarView.SeaSurfaceY : -1e9f);
        }

        /// <summary>#4930: how much further the worn suit sees in the camera's water: the full Aquaris armour, else 1.</summary>
        private float SuitSight()
            => Game.WearsAquarisSuit() && Game.IsPlainWaterAt(Camera.transform.position, whenDry: true)
                ? BlocksBeyondTheStars.Shared.State.AquarisSuitRules.ViewFactor
                : 1f;

        /// <summary>#4089: the sky veil — the murk the atmosphere dome lays over the open sky while the camera is under water.
        /// The haze covers only geometry, so wherever no chunk was streamed (the floor of a deep trench, the surface above a
        /// diver deeper than the near column) the sky colour and the stars showed instead of deep water. Publishes
        /// <c>_Sc_UnderwaterSky</c> (x = strength 0..1, y = the camera's depth below the surface in metres; Atmosphere.shader
        /// reads it with the haze range in <c>_Sc_Fog</c>) and keeps the same numbers for <see cref="UnderwaterSkyCover"/>.
        /// Off wherever the sky is space — the flight view, a station, an airless body, on foot in space
        /// (<see cref="UnderwaterView.SkyVeilAmount"/>): a station where you dig "down" keeps its stars.</summary>
        private void PublishSkyVeil(bool spaceSky, float hazeStart, float hazeEnd, float maxHaze)
        {
            bool spaceView = Game != null && Game.SpaceViewActive;
            bool station = Game != null && !string.IsNullOrEmpty(Game.StationName);
            bool onFootInSpace = Game != null && Game.OnFootInSpace;
            UnderwaterSky = UnderwaterView.SkyVeilAmount(_submerged, spaceView, station, spaceSky, onFootInSpace);
            _veilDepth = _waterDepth;
            _veilStart = hazeStart;
            _veilEnd = hazeEnd;
            _veilMax = maxHaze;
            Shader.SetGlobalVector(UnderwaterSkyId, new Vector4(UnderwaterSky, _waterDepth, 0f, 0f));
        }

        /// <summary>#4089: how much the underwater murk hides of the open sky in a view direction whose world-space up share
        /// is <paramref name="dirY"/> (0..1, <see cref="UnderwaterView.SkyCover"/>) — for the sky objects the atmosphere dome
        /// cannot cover (the moons write depth; the clouds, the aurora and the ring band draw after it). 0 above water.</summary>
        public static float UnderwaterSkyCover(float dirY)
            => UnderwaterView.SkyCover(UnderwaterSky, _veilDepth, _veilStart, _veilEnd, _veilMax, dirY);

        /// <summary>#4089: the sky veil's strength (0..1): the eased underwater share on a planet with a sky, 0 everywhere
        /// else. The starfield fades out by it.</summary>
        public static float UnderwaterSky { get; private set; }

        private static readonly int UnderwaterSkyId = Shader.PropertyToID("_Sc_UnderwaterSky");
        private static float _veilDepth, _veilStart, _veilEnd = 1f, _veilMax;
        private float _waterDepth; // #4089: the camera's depth below the water surface (m), latched while the murk fades out

        /// <summary>#3335: the murk in Ressaw — a milky, faintly lilac white (the liquid glows: no day/night dimming).</summary>
        private static readonly Color RessawMurk = new Color(0.80f, 0.81f, 0.88f);

        /// <summary>#3644: the murk in the Grand Technicians' red fluid — a glowing deep red (no day/night dimming either).</summary>
        private static readonly Color RedFluidMurk = new Color(0.62f, 0.10f, 0.10f);

        /// <summary>#3699: the planet type's own water view (m), 0 = none (the world's air decides).</summary>
        private double PlanetWaterView()
            => Game?.Content != null && Game.Environment != null ? Game.Content.GetPlanet(Game.Environment.Biome ?? string.Empty)?.WaterView ?? 0.0 : 0.0;

        private LiquidLookKind _murkLook; // #3335: the look of the camera's liquid (latched while submerged)

        /// <summary>#3335: the look of the liquid in the cell holding <paramref name="p"/> (<see cref="LiquidLook"/>).</summary>
        private LiquidLookKind LiquidLookAt(Vector3 p)
            => Game.World != null && Game.Content != null
                ? LiquidLook.Of(Game.Content.BlockById(Game.World.GetBlock(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z)))?.Key)
                : LiquidLookKind.Water;

        /// <summary>The world Y of the water surface above a submerged point: walk up through the water cells (the
        /// caustics only play on faces below it).</summary>
        private float WaterSurfaceAbove(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z), y = Mathf.FloorToInt(p.y);
            for (int i = 0; i < 48; i++)
            {
                if (!Game.IsWaterAt(new Vector3(x + 0.5f, y + i + 0.5f, z + 0.5f)))
                {
                    return y + i;
                }
            }

            return y + 48;
        }

        /// <summary>#2406: height fog — mist in the low ground. The floor comes from the probe (the valleys around the player);
        /// the strength from the world's mist amount (#3269: the server's value, the air density already in it), the time of
        /// day and the weather (<see cref="MistLook"/>). The camera's own exposure fades it out underground; the shaders mask it
        /// further with the skylight. Returns the strength the shaders get (0 with the switch off).</summary>
        private float ApplyHeightFog(WorldEnvironment env, float tod, float day, float exposure)
        {
            string weather = env?.Weather ?? string.Empty;
            float world = env != null && Probe != null
                ? MistLook.HeightFogStrength(env.MistAmount, tod, day, weather, PersistentMist(env)) // the gas giants never clear
                : 0f;
            MistStrength01 = world;
            float mist = HeightFogEnabled ? world : 0f;
            float ground = Probe != null ? Probe.FogFloor : 0f;
            float floor = MistLook.FogFloor(ground, weather);
            Shader.SetGlobalFloat(MistFloorId, ground);
            Shader.SetGlobalVector(FogHeightId, new Vector4(floor, MistLook.Falloff(mist), mist, exposure));
            ApplyWisps(env, mist);
            return mist;
        }

        /// <summary>#3271: the wisps — the world's wispiness (0 with the switch off: the smooth blanket), the noise frequency,
        /// the wind drift, the slow morph between the two sheets, and the wisp factor at the camera (read on the CPU off the
        /// same bytes the GPU samples, so the shader needs one texture fetch less).</summary>
        private void ApplyWisps(WorldEnvironment env, float mist)
        {
            float wispiness = env?.MistWispiness ?? 0f;
            float strength = mist > 0f ? MistLook.WispStrength(wispiness, FogWispsEnabled) : 0f;
            float freq = MistLook.WispFrequency(wispiness);
            float morph = MistLook.Morph(_windTime);
            float contrast = MistLook.MorphContrast(morph);
            Shader.SetGlobalVector(MistWispId, new Vector4(strength, freq, _mistUv.x, _mistUv.y));

            float camFactor = 1f;
            if (strength > 0f && Camera != null)
            {
                Vector3 p = Camera.transform.position;
                float u = (p.x + p.y * MistLook.WispShearX) * freq + _mistUv.x;
                float v = (p.z + p.y * MistLook.WispShearZ) * freq + _mistUv.y;
                camFactor = MistLook.WispFactor(strength, CloudNoiseSheet.Sample(_noiseG, u, v), CloudNoiseSheet.Sample(_noiseB, u, v), morph, contrast);
            }

            _mistCam.x = camFactor;
            _mistCam.y = morph;
            _mistCam.z = contrast;
        }

        /// <summary>#3271/#3272: the lit colours of the mist and the cloud band. A world without a mist colour of its own keeps
        /// the haze colour for its mist (the look before #3271) unless a fog episode or a festival tints it; the band always
        /// takes the world's lit cloud colour.</summary>
        private void ApplyMistColours(WorldEnvironment env, Color sky, Color sun, float day, float weatherIntensity)
        {
            int mistColor = env?.MistColor ?? -1;
            MistRgb skyRgb = ToRgb(sky), sunRgb = ToRgb(sun);
            MistRgb lit = MistLook.LitMist(mistColor, skyRgb, sunRgb, day, weatherIntensity);
            bool own = mistColor >= 0;
            if (own)
            {
                lit = MistLook.ApplyTint(lit, _tintColor, _tintMist);
            }
            else if (_tintMist > _tintSky + 0.01f)
            {
                // A colourless mist follows the sky, which carries the sky share of the tint already; ground fog tints the mist
                // only, so the rest goes on here.
                lit = MistLook.ApplyTint(lit, _tintColor, _tintMist - _tintSky);
                own = true;
            }

            // #3004: a festival's fog tint (Halloween's violet-grey, Hanami's pink) colours the valley mist; it used to go to
            // Unity's fog only, which no project shader reads (#3270). Brightness kept, so it never glows at night.
            var festivalFx = FestivalMood.Effects(Game);
            if (festivalFx != null && FestivalMood.TryParseTint(festivalFx.FogTint, out var festivalTint))
            {
                lit = MistLook.ApplyTint(lit, ToRgb(festivalTint), 0.5f);
                own = true;
            }

            // #4720: a mist with a colour of its own lies on the ground and takes the ground's day level; a colourless one is the
            // sky, which has it. The cloud band below stays with the clouds, the cloud sea and the landing cover (#3635).
            MistColorLit = own ? SunDistanceLook.OnMist(ToColor(lit)) : ToColor(lit);
            Color mistLinear = ShaderColor.Srgb(MistColorLit);
            Shader.SetGlobalVector(MistColorId, new Vector4(mistLinear.r, mistLinear.g, mistLinear.b, own ? 1f : 0f));

            MistRgb cloud = MistLook.LitCloud(env?.CloudColor ?? 0xEDEFF2, mistColor, skyRgb, sunRgb, day, weatherIntensity);
            _bandColorSrgb = ToColor(MistLook.ApplyTint(cloud, _tintColor, _tintMist));
            Color bandLinear = ShaderColor.Srgb(_bandColorSrgb);
            Shader.SetGlobalVector(CloudBandColorId, new Vector4(bandLinear.r, bandLinear.g, bandLinear.b, 1f));
        }

        /// <summary>#3272: the cloud band — its cover from the weather (<see cref="MistLook.BandCover"/>, eased so clouds form
        /// and clear over ~20 s), its camera gate (none underground, aboard or under water) and how far the camera stands in
        /// it right now (the sky behind turns to cloud, the sun dims).</summary>
        private void ApplyCloudBand(WorldEnvironment env, float weatherIntensity)
        {
            float baseY = env?.CloudBaseY ?? 0f, topY = env?.CloudTopY ?? 0f;
            float target = env != null ? MistLook.BandCover(env.Weather, weatherIntensity, env.CloudDensity, baseY, topY, CloudFogEnabled) : 0f;
            bool snap = !_bandEased || (Game != null && Game.CaptureEnvActive)
                        || !Mathf.Approximately(baseY, _bandBaseY) || !Mathf.Approximately(topY, _bandTopY);
            _bandCover = snap ? target : Mathf.MoveTowards(_bandCover, target, Time.deltaTime / BandEaseSeconds);
            _bandEased = true;
            _bandBaseY = baseY;
            _bandTopY = topY;
            CloudBandCover01 = _bandCover;

            float gate = (Probe != null ? 1f - Probe.UndergroundFactor : 1f) * (1f - _indoor) * (1f - _submerged);
            _mistCam.w = gate;
            Shader.SetGlobalVector(CloudBandId, new Vector4(baseY, topY, _bandCover, MistLook.BandEdge(baseY, topY)));

            _inCloud = 0f;
            if (_bandCover > 0.001f && Camera != null && FogEnabled)
            {
                Vector3 c = Camera.transform.position;
                float n = CloudNoiseSheet.Sample(_noiseG, (c.x + _cloudOffset.x) / MistLook.BandHoleTile, (c.z + _cloudOffset.y) / MistLook.BandHoleTile);
                _inCloud = MistLook.BandDensityAt(c.y, baseY, topY) * MistLook.BandFill(n, _bandCover) * gate;
            }
        }

        /// <summary>#3272: the camera background while the camera stands in a cloud — the sky behind turns to the cloud's colour,
        /// so the open sky does not shine blue through a cloud the terrain has vanished into.</summary>
        private Color InCloudSky(Color sky) => _inCloud > 0.001f ? Color.Lerp(sky, _bandColorSrgb, _inCloud * 0.9f) : sky;

        /// <summary>#2394: cloud shadows — the sheet drifts with the wind (Update accumulates the offset); cover follows the
        /// planet's cloud density and the weather; the strength is capped at a quarter of the direct sun so no scene turns
        /// gloomy, and it fades out at low sun and in airless skies. Returns the cover.</summary>
        private float ApplyCloudShadows(WorldEnvironment env, float weatherIntensity, float day, float exposure)
        {
            float cover = Mathf.Clamp01((env?.CloudDensity ?? 0.45f) * 0.9f + weatherIntensity * 0.4f);
            float strength = CloudShadowsEnabled ? 0.25f * Mathf.Clamp01(day * 2f) * exposure : 0f;
            SetCloudShadow(new Vector4(cover, _cloudOffset.x, _cloudOffset.y, strength));
            return cover;
        }

        /// <summary>#3270: a fog, dust, ion-storm or storm episode tints the sky — and with it the distance haze, the camera
        /// background and Unity's legacy fog — toward its colour (<see cref="MistLook.WeatherTint"/>; fog in the world's own
        /// mist colour, #3634), keeping the sky's brightness so the night never glows; the weights ease over ~2 s. Before,
        /// these colours went to Unity's fog only (<c>WeatherFx3D</c>), which none of the project's shaders read.</summary>
        private Color WeatherHazeSky(Color sky, float weatherIntensity)
        {
            var env = Game?.Environment;
            HazeTint target = env != null
                ? MistLook.WeatherTint(env.Weather, env.Precipitation, weatherIntensity, ToRgb(WeatherFx3D.GritWash), env.MistColor)
                : HazeTint.None;
            bool snap = Game != null && Game.CaptureEnvActive;
            float step = Time.deltaTime * 0.5f;
            _tintSky = snap ? target.SkyWeight : Mathf.MoveTowards(_tintSky, target.SkyWeight, step);
            _tintMist = snap ? target.MistWeight : Mathf.MoveTowards(_tintMist, target.MistWeight, step);
            if (target.SkyWeight > 0f || target.MistWeight > 0f)
            {
                _tintColor = snap ? target.Color : MistRgb.Lerp(_tintColor, target.Color, Mathf.Clamp01(Time.deltaTime * 2f));
            }

            if (_tintSky <= 0.001f)
            {
                return sky;
            }

            MistRgb tinted = MistLook.ApplyTint(ToRgb(sky), _tintColor, _tintSky);
            return new Color(tinted.R, tinted.G, tinted.B, sky.a);
        }

        /// <summary>No haze at all (an airless sky, the flight view, the menu): the mist, the band and the colours off.</summary>
        private void ClearMist()
        {
            MistStrength01 = 0f;
            CloudBandCover01 = 0f;
            _bandCover = 0f;
            _bandEased = false;
            _inCloud = 0f;
            _mistCam.w = 0f;
            Shader.SetGlobalVector(MistWispId, Vector4.zero);
            Shader.SetGlobalVector(MistColorId, Vector4.zero);
            Shader.SetGlobalVector(CloudBandId, Vector4.zero);
            Shader.SetGlobalVector(MistCamId, _mistCam);
            Shader.SetGlobalVector(AirFarId, Vector4.zero);
            Shader.SetGlobalVector(AirSkyId, Vector4.zero);
            Shader.SetGlobalVector(AirCoolId, Vector4.zero);
            AirLook.AirGone();
            DistanceBlur01 = 0f; // #3461/#3462: no distance softness without a haze
            Shader.SetGlobalVector(DistSoftId, Vector4.zero);
            Shader.SetGlobalVector(DistSoftRangeId, Vector4.zero); // #3481
            Shader.SetGlobalFloat(SeaLevelId, -1e9f); // no haze, no sea: the last world's height would lay its lake ice and end the light beams here
            RenderSettings.fog = false;
        }

        /// <summary>Capture diagnostics (#2405): one line every two seconds while a capture pins the environment, so a
        /// look-check run's Player.log says what the atmosphere globals were.</summary>
        private void LogAtmosphere(float fogStart, float far, float maxHaze, float mist, float exposure, float tod, float cover)
        {
            if (Game == null || !Game.CaptureEnvActive || Time.unscaledTime < _nextAtmosphereLog)
            {
                return;
            }

            _nextAtmosphereLog = Time.unscaledTime + 2f;
            Vector4 height = Shader.GetGlobalVector(FogHeightId);
            Debug.Log($"[Atmosphere] fog start={fogStart:F1} end={far:F1} max={maxHaze:F2} | mist={mist:F2} floor={height.x:F1} k={height.y:F3} exposure={exposure:F2} wisp={Shader.GetGlobalVector(MistWispId)} cam={_mistCam} mistColor={MistColorLit} | band cover={_bandCover:F2} inCloud={_inCloud:F2} y={_bandBaseY:F0}..{_bandTopY:F0} | tint sky={_tintSky:F2} mist={_tintMist:F2} | distSoft={Shader.GetGlobalVector(DistSoftId)} | air far={Shader.GetGlobalVector(AirFarId)} sky={Shader.GetGlobalVector(AirSkyId)} cool={Shader.GetGlobalVector(AirCoolId)} clean={AirLook.Clean:F2}/{AirLook.SkyClean:F2} glow={GlowField:F2} melt={_melt} | adaptEv={(Probe != null ? Probe.AdaptationEv : 0f):F2} modelLight={_modelLight:F2} biome={Game.Environment?.Biome} tod={tod:F2} | cloud cover={cover:F2} strength={_cloudShadowVector.w:F2} | wet={_wet:F2} snow={_snow:F2} submerged={_submerged:F2} | aboard={Game.Aboard} station='{Game.StationName}' sky={Game.ExposedToSky} indoor={_indoor:F2} pos={Game.PlayerPosition} | globals surface={Shader.GetGlobalVector(SurfaceId)} height={height} cloud={Shader.GetGlobalVector(CloudShadowId)} noise={(Shader.GetGlobalTexture(CloudNoiseId) != null)} | lights={Game.World?.LightSourceCount ?? -1} natural={Game.World?.NaturalLightSourceCount ?? -1} emitters={BlocksBeyondTheStars.Client.ClientWorld.NaturalEmittersLight}");
        }

        private static MistRgb ToRgb(Color c) => new MistRgb(c.r, c.g, c.b);

        private static Color ToColor(MistRgb c) => new Color(c.R, c.G, c.B, 1f);
    }
}
