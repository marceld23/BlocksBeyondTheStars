// Plant bodies (PlantBodies.cs / PlantForms.cs): small plants as bodies — a rosette of pointed leaves, a
// flower on round stems with a head of small balls or petals, a bush of small cubes with round berries — drawn near the
// camera as GPU instances in place of the plant's crossed picture, which stays in the chunk mesh as the far picture.
//
// FORM WITHOUT COLOUR: the mesh carries no colour. Every vertex has a brightness and the
// weights of the colour slots; the palette comes from the world, per instance:
//   main   = the species' colour on this world (the same tint the crossed picture wears, turned by the season), at the
//            brightness of the species' own tile (the block atlas at its one-texel-per-tile mip) — so near and far match;
//   second = young leaves and a blossom's middle: the main colour lighter and toward yellow;
//   accent = blossoms, berries, leaf tips: one of the species' three accent colours, by the formula of the crossed
//            picture (FloraAccent.hlsl) — a meadow of one species keeps its mix of colours;
//   dark   = stems and twigs: toward the world's wood colour.
// Each slot is a small ramp, not grey times one colour: the dark end is cooler, the light end warmer.
// Every part moves for itself in the wind: the whole plant bows from its root (by the height of each part), and each
// leaf tip, ball and cube trembles with its own phase. A ball or a cube moves as one piece. The plant leans away from
// whoever walks through it (GroundPush.hlsl); a cactus, a cap and a crystal have no bend and stand.
// Lit like a block face with its own normal (the world light of AtmosphereCommon), thin parts let the sun through.
// Casts its own shadow near the eye; beyond, the crossed picture casts (the block shader switches at the same distance).
// URP only.
Shader "BlocksBeyondTheStars/PlantBody"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "AtmosphereCommon.hlsl" // wind, weather traces, haze and the look's globals
        #include "LookSurface.hlsl"      // the smooth noise inside a crystal and the sky its facets mirror
        #include "FloraAccent.hlsl"      // the season's turn of a plant tint and the accent colours' hue maths
        #include "FigureLight.hlsl"      // which way the lamps lie from here
        #include "GroundPush.hlsl"       // who the plants give way to

        // Per instance (MaterialPropertyBlock arrays):
        //   _PbTile   xy unused, z = skylight of the plant's cell,
        //             w = which of the three accent colours the plant wears (0 = the species has none), or 8 = the plant
        //             keeps its own colours (a crop, an authored plant): _PbTint and _PbAccent ARE its colours
        //   _PbTint   rgb = the species' colour on this world (shader-ready) — or a fruit's, a dyed or a bred plant's own;
        //             a = the plant's own wind phase 0..1, plus 2 for a plant in water (it sways as in a current)
        //   _PbLight  rgb = placed block light at the cell, a = the plant's own glow (0 = none, under BBTS_SOFT_GLOW = the soft
        //             glow of a growth form: by night only, and only its crystal, its tips or its blossoms)
        //   _PbAccent rgb = the colour of the leaves in the species' own tile (its brightness and hue feed the tint's
        //             recipe) — or, for a plant that keeps its own colours, its accent colour
        UNITY_INSTANCING_BUFFER_START(BbtsPlantBodyProps)
            UNITY_DEFINE_INSTANCED_PROP(float4, _PbTile)
            UNITY_DEFINE_INSTANCED_PROP(float4, _PbTint)
            UNITY_DEFINE_INSTANCED_PROP(float4, _PbLight)
            UNITY_DEFINE_INSTANCED_PROP(float4, _PbAccent)
        UNITY_INSTANCING_BUFFER_END(BbtsPlantBodyProps)

        #include "GpuInstances.hlsl" // #4046: on a buffer draw the instance comes from the graphics card
        void BbtsPlantBodyInstance()
        {
            #if defined(BBTS_GPU_INSTANCES)
                BBTS_GPU_INSTANCE(inst)
                _PbTile = inst.a;
                _PbTint = inst.b;
                _PbLight = inst.c;
                _PbAccent = inst.d;
            #endif
        }

        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

        float4 _Sc_LookWood; // the world's wood colour (a > 0.5 = set); PlantBodies.UseWorld

        struct BodyAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;     // r = brightness, g = second-colour weight, b = accent weight, a = bend (0 root … top)
            float4 part : TEXCOORD0;  // x = the part's wind phase 0..1, y = dark weight (stem), z = thin (lets light through), w = flutter
            float3 pivot : TEXCOORD1; // the point the wind is read at (object space): a ball or cube moves as one piece
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct BodyVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 wp : TEXCOORD0;
            float3 rest : TEXCOORD1;   // the world position at rest (the sun shadow is looked up there: the wind does not move it through the pattern)
            float3 wn : TEXCOORD2;
            float4 tone : TEXCOORD3;   // rgb = the vertex colour as above, a = the height over the plant's foot (m)
            float4 main : TEXCOORD4;   // rgb = the main colour, a = skylight
            float4 accent : TEXCOORD5; // rgb = the accent colour, a = thin
            float4 bl : TEXCOORD6;     // rgb = placed block light, a = dark weight
            float4 inner : TEXCOORD7;  // xyz = from the foot of its own part (a cluster's single crystal) to here (m), a = the plant's own glow
            float hold : TEXCOORD8;    // how firmly the strongest colours are held back: 0 for a plant in colours of its own (a dyed flower)
        #ifdef BBTS_FIGURE_LIGHT
            float4 aim : TEXCOORD9;    // xyz = the way to the lamps from the plant's cell, w = how much there is one
        #endif
        };

        // The species' accent colour: the hue of its tint turned by a species-dependent amount, three related picks
        // (the formula of BbtsFloraTint, so a body's blossom has the colour its crossed picture shows).
        float3 BbtsBodyAccent(float3 tint, float pick)
        {
        #ifdef UNITY_COLORSPACE_GAMMA
            float3 tg = tint;
        #else
            float3 tg = sqrt(max(tint, 0.0));
        #endif
            float3 hsv = BbtsRgbToHsv(tg);
            float baseHue = frac(hsv.x + 0.33 + (hsv.y - 0.45) * 0.8);
            float3 acc = pick < 1.5 ? BbtsHsvToRgb(float3(baseHue, 0.80, 1.0))
                : pick < 2.5 ? BbtsHsvToRgb(float3(frac(baseHue + 0.08), 0.70, 1.0))
                : BbtsHsvToRgb(float3(frac(baseHue + 0.94), 0.28, 1.0));
        #ifndef UNITY_COLORSPACE_GAMMA
            acc = acc * acc;
        #endif
            return acc;
        }

        // The swayed world position of a vertex. `eye` is the main camera (the shadow pass renders from the sun's view
        // and passes the published eye), `reach` how far from it the body is drawn at all. Returns false for a plant out
        // of reach: the caller collapses it.
        bool BbtsBodyPosition(BodyAttributes v, float4 tile, float4 tint, float3 eye, float reach, out float3 wp, out float3 rest)
        {
            rest = TransformObjectToWorld(v.positionOS.xyz);
            wp = rest;
            float3 root = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
            if (distance(root, eye) > reach)
            {
                return false;
            }

            // The plant bows from its root: the slow wave of the plants, read at the part's pivot, scaled by its height.
            // Where the wind does not reach (a roof, a cave) only the indoor draught is left.
            float3 pivot = TransformObjectToWorld(v.pivot);
            float bend = v.color.a;
            float shelter = tint.a > 1.5 ? 1.0 : BbtsSwayShelter(tile.z); // a plant in water keeps its sway under cover
            wp += lerp(BbtsDraught(pivot, bend), BbtsWindSway(pivot, false, true, bend) * 0.8, shelter);

            // … and every part trembles for itself: a leaf's tip more than its base, a ball or cube as one piece.
            if (_Sc_Wind.w > 0.5 && v.part.w > 0.0)
            {
                float wind = length(_Sc_Wind.xz);
                float2 dir = wind > 0.01 ? _Sc_Wind.xz / wind : float2(0.7071, 0.7071);
                float phase = (v.part.x + tint.a) * 6.2832 + root.x * 1.7 + root.z * 2.3;
                float t = _Sc_Wind.y;
                float wave = sin(t * 1.9 + phase) * 0.6 + sin(t * 3.1 + phase * 1.3) * 0.4;
                wp += float3(dir.x, 0.2, dir.y) * (wave * 0.011 * v.part.w * (0.4 + 0.6 * saturate(wind)) * lerp(0.25, 1.0, shelter));
            }

            // It leans away from whoever walks through it: read at the part's pivot, so no ball or petal is pulled out of shape.
            // Here and nowhere else, so the picture, the depth and the shadow lean together. A strand in water or from a ceiling
            // runs on through several cells, each a body with a root of its own: pushed, it would tear at every joint, so it stays.
            bool runsOn = tint.a > 1.5 || TransformObjectToWorld(float3(0.0, 1.0, 0.0)).y < root.y;
            wp += BbtsGroundPush(pivot, root.y, runsOn ? 0.0 : bend, 0.15, 0.12);
            return true;
        }

        // Whether this plant is drawn as a body, or as the picture in the chunk mesh. Decided once for the whole plant, at the
        // middle of its cell, where the picture asks as well: exactly one of the two stands there. Dissolved into each
        // other pixel by pixel, a field of plants at the end of the range showed as a coarse raster of dots — nothing smooths
        // the noise over time here. A hanging plant is turned over and has its root at the cell's ceiling, so its own
        // upward axis leads into the cell either way.
        bool BbtsBodyIsNear(float3 eye)
        {
            float3 root = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
            float3 up = TransformObjectToWorld(float3(0.0, 1.0, 0.0)) - root;
            float3 cell = floor(root + up * (0.3 / max(length(up), 1e-3))) + 0.5;
            return BbtsPlantNearShare(cell, eye) >= 0.5;
        }

        void BbtsBodyFill(BodyAttributes v, inout BodyVaryings o)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            float4 tile = UNITY_ACCESS_INSTANCED_PROP(BbtsPlantBodyProps, _PbTile);
            float4 tint = UNITY_ACCESS_INSTANCED_PROP(BbtsPlantBodyProps, _PbTint);
            float4 light = UNITY_ACCESS_INSTANCED_PROP(BbtsPlantBodyProps, _PbLight);

            float3 wp, rest;
            if (!BbtsBodyPosition(v, tile, tint, _WorldSpaceCameraPos, _Sc_LookPlant.x + 1.0, wp, rest)
                || !BbtsBodyIsNear(_WorldSpaceCameraPos))
            {
                o.positionCS = float4(2.0, 2.0, 2.0, 1.0); // collapsed to one point outside the view: no fragments
                return;
            }

            o.positionCS = TransformWorldToHClip(wp);
            o.wp = wp;
            o.rest = rest;
            o.wn = TransformObjectToWorldNormal(v.normalOS);
            // The last weight, how far the wind moves the part, has done its work; the fragment needs the height over the plant's
            // foot instead (metres). A strand in water or from a ceiling runs on through several cells and has no foot in each.
            bool hangs = TransformObjectToWorld(float3(0.0, 1.0, 0.0)).y < TransformObjectToWorld(float3(0.0, 0.0, 0.0)).y;
            o.tone = float4(v.color.rgb, hangs || tint.a > 1.5 ? 0.3 : rest.y - TransformObjectToWorld(float3(0.0, 0.0, 0.0)).y);

            // The main colour: the crossed picture's own recipe (luminance x species tint x 1.6, at 85 %), with the
            // colour of the tile's LEAVES in place of its texels (PlantBodies reads it from the tile: the brighter half
            // of its pixels — the tile's plain average is far darker than the plant the eye sees).
            const float3 lumW = float3(0.299, 0.587, 0.114);
            float3 tileRgb = UNITY_ACCESS_INSTANCED_PROP(BbtsPlantBodyProps, _PbAccent).rgb;
            float3 species = BbtsSeasonTint(tint.rgb);
            float3 accent = tile.w > 0.5 ? BbtsBodyAccent(species, tile.w) : float3(0.0, 0.0, 0.0);
            o.main = float4(lerp(tileRgb, dot(tileRgb, lumW) * species * 1.6, 0.85) * 1.1, tile.z);
            if (tile.w > 7.5)
            {
                // A plant that keeps its own colours: both are given (read from its tile), no tint and no season.
                o.main.rgb = tint.rgb * 1.1;
                accent = tileRgb;
            }

            o.accent = float4(accent, v.part.z);
            o.bl = float4(light.rgb, v.part.y);
            o.inner = float4(rest - TransformObjectToWorld(v.pivot), light.a);
            o.hold = tile.w > 7.5 ? 0.0 : _Sc_LookStyle.x;
        }

        BodyVaryings BbtsBodyVert(BodyAttributes v)
        {
            BodyVaryings o = (BodyVaryings)0;
            BbtsBodyFill(v, o);
            return o;
        }

        // The same for the picture itself: with the way to the lamps, which the depth passes have no use for.
        BodyVaryings BbtsBodyVertLit(BodyAttributes v)
        {
            BodyVaryings o = (BodyVaryings)0;
            BbtsBodyFill(v, o);
        #ifdef BBTS_FIGURE_LIGHT
            o.aim = float4(0.0, 1.0, 0.0, 0.0);
            UNITY_BRANCH
            if (dot(o.bl.rgb, float3(1.0, 1.0, 1.0)) > 0.002) // most plants stand in no lamp's light
            {
                o.aim = BbtsFigureAim(TransformObjectToWorld(float3(0.0, 0.4, 0.0))); // one answer for the whole plant
            }
        #endif
            return o;
        }

        // The colour of a fragment before the light: the slots mixed by the vertex's weights, times the slot's ramp.
        float3 BbtsBodyAlbedo(BodyVaryings i)
        {
            const float3 lumW = float3(0.299, 0.587, 0.114);
            float3 main = i.main.rgb;
            float lum = dot(main, lumW);
            float3 second = lerp(main, lum * float3(1.30, 1.22, 0.55), 0.45) * 1.25;
            float3 wood = _Sc_LookWood.a > 0.5 ? _Sc_LookWood.rgb : main * 0.5;
            float3 dark = lerp(main * 0.7, wood, 0.5);
            // A species without an accent colour wears the second colour there (lighter leaf tips, no blossoms).
            float3 accent = dot(i.accent.rgb, float3(1.0, 1.0, 1.0)) > 0.001 ? i.accent.rgb : second;

            float3 albedo = lerp(main, second, saturate(i.tone.g));
            albedo = lerp(albedo, accent, saturate(i.tone.b));
            albedo = lerp(albedo, dark, saturate(i.bl.a));
            return albedo * lerp(float3(0.50, 0.57, 0.68), float3(1.12, 1.06, 0.93), saturate(i.tone.r));
        }

        // The colour of a crystal's inner light: the stone's hue, deepened, for light that has gone a long way through a coloured
        // stone keeps only its own colour. A blue stone leans to violet, like an amethyst (its glow does too, GlowHalos.cs); a
        // violet, green or cyan one stays as it is.
        float3 BbtsGemHue(float3 stone)
        {
            float3 hue = stone / max(max(stone.r, stone.g), max(stone.b, 0.02));
            hue.r += saturate(hue.b - hue.g) * saturate(hue.b - hue.r) * max(0.55 - hue.r, 0.0);
            return pow(max(hue, 1e-4), 1.35);
        }

        // How light a facet is cut: its own tone, by the way it looks. Neighbours differ strongly also where the light on them is
        // the same (in the shade, at night) — without that a crystal is a smooth cone.
        float BbtsGemCut(float3 N)
        {
            float cut = 0.5 + 0.5 * sin(dot(N, float3(7.3, 4.7, 9.1)) + 1.3);
            return 0.30 + 1.25 * cut * cut;
        }

        // The light in a crystal: a bright point in its foot and a wide shine around it, seen through the facet. The look bends at
        // every facet, so each one shows the light in another place, as a cut stone does. `foot` = from the crystal's foot to the
        // surface, `into` = the look inside the stone, `cloudy` = 0..1 the clouds in it, `cut` = the facet's tone,
        // `straight` = 0..1 how straight one looks into the facet.
        float3 BbtsGemLight(float3 hue, float3 foot, float3 into, float cloudy, float cut, float straight)
        {
            float3 from = foot - float3(0.0, 0.12, 0.0);
            float3 off = from + into * max(-dot(from, into), 0.0);
            float d2 = dot(off, off);
            float wide = 1.0 / (1.0 + d2 / 0.022);
            float3 light = hue * ((0.22 + wide * (0.5 + 1.1 * cloudy)) * 1.7 * cut * (0.35 + 0.65 * straight));
            light += (hue * 0.45 + 0.55) * (1.7 * exp(-d2 / 0.0007));

            // Small bright flaws deeper in the stone: they wander behind the facet as one walks past.
            float3 cell = (foot + into * 0.12) * 18.0;
            float3 at = frac(cell) - 0.5;
            float pick = frac(sin(dot(floor(cell), float3(127.1, 311.7, 74.7))) * 43758.5453);
            return light + (hue * 0.5 + 0.5) * (step(0.86, pick) * 0.8 * exp(-30.0 * dot(at, at)));
        }
        ENDHLSL

        Pass
        {
            Name "PlantBodyForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex BbtsBodyVertLit
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:BbtsPlantBodyInstance
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MeadowLight.hlsl" // _Sc_Light, _Sc_SunDir, the headlamp and the faded sun shadow

            half4 frag(BodyVaryings i) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float3 N = normalize(i.wn);
                // The "thin" channel also marks a cut stone (2): a crystal's facets (PlantForms.AddGem). Unless the gem look
                // (_Sc_LookGem) is on, it is lit like the prisms before (half thin).
                bool cut = i.accent.a > 1.5;
                bool gem = cut && _Sc_LookGem > 0.5;
                float thin = cut ? (gem ? 0.0 : 0.5) : i.accent.a;
                if (thin > 0.5 && dot(N, V) < 0.0)
                {
                    N = -N; // a leaf or petal seen from below
                }

                float3 albedo = BbtsBodyAlbedo(i);
                float facing = saturate(dot(N, V));
                float3 gemHue = float3(0.0, 0.0, 0.0);
                float cutTone = 1.0;
                if (gem)
                {
                    // The body of the stone is deep and saturated, light only on some of its facets.
                    float3 stone = i.main.rgb;
                    gemHue = BbtsGemHue(stone);
                    cutTone = BbtsGemCut(N);
                    albedo = gemHue * (max(stone.r, max(stone.g, stone.b)) * cutTone * (0.50 + 0.70 * saturate(i.tone.r)));
                }
                else
                {
                    albedo = BbtsHoldChroma(albedo, i.hold); // like the ground they stand on
                    // The foot of a plant stands in its own shade and its upper parts lie free, the tips lightest of all: a body on
                    // the ground, not a cut-out. By the real height and not by how far the wind bends the part: a cactus, a
                    // pumpkin and a cushion hardly bend and lay in the foot's shade up to the top.
                    albedo *= lerp(0.70, 1.0, smoothstep(0.0, 0.16, i.tone.a)) * (1.0 + 0.22 * smoothstep(0.10, 0.55, i.tone.a));
                }

                float sky = saturate(i.main.a);
                float gloss = 0.0;
                float snowCap = BbtsWeatherSurface(albedo, gloss, i.wp, N, sky); // wet darkens, snow settles on what faces up

                float3 light = (_Sc_Light.a < 0.5) ? float3(1.0, 1.0, 1.0) : _Sc_Light.rgb;
                // A crystal keeps its hue under a coloured star: a violet stone in an orange evening would be a brown one.
                float3 onBody = gem ? lerp(dot(light, float3(0.2126, 0.7152, 0.0722)).xxx, light, 0.45) : light;
                float3 L = normalize(_Sc_SunDir.xyz);
                // A soft terminator: small round things read rounder when the light wraps a little.
                float ndl = saturate((dot(N, L) + 0.3) / 1.3);
                float sunOpen = saturate(sky * 2.0);
                float shadow = (ndl * sky > 0.0) ? BbtsMeadowSunShadow(i.rest) * BbtsCloudShade(i.wp) : 0.0;

                float amb = BbtsSkyAmbient(sky);
                // By day a body has a lit and a shaded side like a block (BlockAtlas.shader): the side toward the sun's half of the
                // sky is brighter in the shade as well, the other one lies in the plant's own shade, and upright parts take
                // more of the sun than the ground.
                float byDay = _Sc_LookDay.x * _Sc_Look.x;
                float flatSun = length(L.xz);
                float toward = dot(N.xz, L.xz) / max(flatSun, 1e-3) * saturate(flatSun * 4.0);
                float skyForm = 1.0 + byDay * (toward > 0.0 ? 0.24 : 0.20) * toward;
                float sunForm = 1.0 + byDay * 0.24 * (1.0 - saturate(abs(N.y) * 1.5));
                float3 col = albedo * (BbtsWorldLight(onBody, amb * skyForm, BbtsSunFacing(ndl) * sunOpen * shadow * sunForm, N) + BbtsDarkFloor());

                // The night floor: a faint cool fill on open-sky surfaces while the sun light is weak.
                col += BbtsNightBody(albedo) * BbtsNightFill(light, N, sky);

                // Thin parts let the sun through when it stands behind them (the plants' #2403 term).
                float back = pow(saturate(dot(-V, L)), 3.0);
                col += albedo * light * (back * 0.45 * thin) * sunOpen * shadow * sky;

                // Under water the sun's caustics dance on what faces up (the block shader's #2401 term; 0 above water).
                col += albedo * light * (BbtsCaustics(i.wp, normalize(N + float3(0.0, 0.6, 0.0)), sky) * 0.7);

                // The rim light: a warm edge where a ball, a cube or a stem turns away from the eye.
                if (_Sc_Look3.w > 0.0)
                {
                    float rim = pow(1.0 - saturate(dot(N, V)), 3.0) * (0.35 + 0.65 * saturate(dot(-V, L) * 0.5 + 0.5));
                    col += albedo * light * (_Sc_Look3.w * rim * 1.1) * sunOpen * sky * lerp(1.0, 0.4, thin);
                }

                // Its own light is the plant's glow: a quarter of it in full daylight, half as strong again in the dark (#2822, #2858).
                float awake = BbtsPlantGlowDaylight(L.y, sky); // 0.25 in full daylight … 1 in the dark
                awake *= 1.0 + 0.55 * saturate(awake * 1.3333 - 0.3333);
                // A growth form's soft glow is worked out apart, so by day the plant is the one that stands on a world without it.
                bool soft = i.inner.a < BBTS_SOFT_GLOW;
                float glow = soft ? 0.0 : i.inner.a;
                float softly = soft && i.inner.a > 0.001 ? i.inner.a * BbtsSoftGlow(L.y, sky) : 0.0;

                if (gem)
                {
                    float3 body = gemHue * max(i.main.r, max(i.main.g, i.main.b));
                    // The sun behind the stone shines through it; a facet that mirrors the sun flashes.
                    col += body * light * (pow(saturate(dot(-V, L)), 2.0) * 0.7) * sunOpen * shadow * sky;
                    col += light * (pow(saturate(dot(reflect(-V, N), L)), 40.0) * 1.4) * sunOpen * shadow * sky;
                    // A polished facet mirrors the sky and the ground; each facet another piece of it.
                    float3 mirrored = BbtsMirrorWorld(reflect(-V, N), _Sc_FogSky.rgb, _Sc_AmbGround.rgb * 0.45, 0.25);
                    col += mirrored * ((0.04 + 0.50 * pow(1.0 - facing, 4.0)) * lerp(0.15, 1.0, sky));
                    // Lit from within, by day as well: a crystal is never dull and never milky. It is deep in colour and only
                    // the point of light in its foot is nearly white.
                    float3 into = refract(-V, N, 0.62);
                    float3 inside = i.wp + into * 0.30;
                    float cloudy = BbtsNoise2(inside.xz * 7.0 + inside.y * float2(3.1, -4.3)).x;
                    float3 inner = BbtsGemLight(gemHue, i.inner.xyz, into, cloudy, cutTone, facing * facing);
                    col += inner * (((0.12 + glow) * (0.55 + 0.45 * awake) + 2.0 * softly) * BbtsGlowBreath(i.wp));
                }

                // Placed lights and the headlamp.
                float3 lampHere = BbtsLampLight(i.bl.rgb, i.wp, BbtsLampSky(i.bl.rgb, sky, 1.0 - BbtsCabin(i.wp))); // no redder than the ground under it
                float lampShare = 1.5; // about what the block beside it gets
                #ifdef BBTS_FIGURE_LIGHT
                    // Beside a lamp or a pool of lava a ball, a stem and a leaf show their round form: lit toward it, dim behind.
                    float lampWrap = saturate((dot(N, i.aim.xyz) + 0.35) / 1.35);
                    lampShare = lerp(lampShare, lerp(0.75, 2.1, lampWrap), i.aim.w * (1.0 - 0.5 * thin));
                #endif
                col += albedo * lampHere * (lampShare * BbtsOpenDayGlow(lampHere, sky));
                col += BbtsHeadlamps(i.wp, N, V, albedo, float3(0.04, 0.04, 0.04), 0.8);
                col = BbtsSnowLight(col, albedo, snowCap); // #4348: snow on a plant never glares either

                // A glowing plant shines itself, like its crossed picture: it breathes slowly and fades to a quarter in
                // daylight (#2822, #2858) — pushed past white, so the bloom catches it. In the dark it is a lamp of its own
                // among black shapes and shines half as strong again; by day that share is gone. Its sides shine less than what
                // faces the eye, so a glowing cap or ball stays round. (A crystal has its light inside, above.)
                // Of a growth form with blossoms they alone shine, of a coral its light tips; a crystal without the gem look shines whole.
                float part = i.inner.a > BBTS_SOFT_GLOW_PART ? 1.0 : BBTS_SOFT_GLOW_PART_SCALE
                    * saturate(dot(i.accent.rgb, float3(1.0, 1.0, 1.0)) > 0.001 ? i.tone.b : max(i.tone.g, i.tone.b));
                float shine = glow * awake + softly * part;
                if (shine > 0.0 && !gem)
                {
                    col += albedo * (shine * 3.0 * lerp(0.55, 1.10, facing * facing) * BbtsGlowBreath(i.wp));
                }

                return half4(BbtsApplyHaze(col, i.wp, sky), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:BbtsPlantBodyInstance
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection; // set by URP while rendering the shadow map

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 wp : TEXCOORD0;
            };

            ShadowVaryings shadowVert(BodyAttributes v)
            {
                ShadowVaryings o = (ShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 tile = UNITY_ACCESS_INSTANCED_PROP(BbtsPlantBodyProps, _PbTile);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(BbtsPlantBodyProps, _PbTint);

                // The body casts up to its shadow range from the eye; beyond it the crossed picture casts.
                float3 wp, rest;
                if (!BbtsBodyPosition(v, tile, tint, _Sc_LookEye.xyz, _Sc_LookPlant.z + 1.0, wp, rest))
                {
                    o.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                    return o;
                }

                float3 wn = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(wp, wn, _LightDirection));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                o.wp = wp;
                return o;
            }

            half4 shadowFrag(ShadowVaryings i) : SV_Target
            {
                clip(_Sc_LookPlant.z - distance(i.wp, _Sc_LookEye.xyz));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex BbtsBodyVert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:BbtsPlantBodyInstance

            half4 depthFrag(BodyVaryings i) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // #4361: the same pass once more as URP's depth + normals prepass, which the indirect light needs (IndirectLight.hlsl).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            ColorMask RGBA

            HLSLPROGRAM
            #pragma vertex BbtsBodyVert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:BbtsPlantBodyInstance

            #include "IndirectLight.hlsl" // #4361: the face normal for the depth + normals prepass
            half4 depthFrag(BodyVaryings i) : SV_Target
            {
                return BbtsFlatNormal(i.positionCS);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
