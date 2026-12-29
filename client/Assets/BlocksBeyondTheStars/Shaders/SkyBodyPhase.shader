// Sun-lit celestial-body shader: lights a sphere from a per-material sun direction so a terminator / crescent /
// gibbous / full phase emerges naturally (like the Earth's moon) as the body is viewed from an angle. Used by the
// orbital bodies in the surface sky (SkyBodiesView — fed the LOCAL sun's sky direction) and by the planets/moons in
// the orbit/space view (SpaceView — fed each body's TRUE direction to the system star). A soft terminator and a dim
// "earthshine" floor on the night side keep it readable. Distant, unshadowed ambience: no scene Light, no shadows.
//
// DUAL-PIPELINE (URP migration): SubShader 1 is the URP port (HLSL), SubShader 2 the Built-in RP pass (CG).
// #3462: the URP pass writes stencil bit 64 — the soft distance's composite skips those pixels (sky bodies always sharp).
// _SkyDepth (player report 2026-11-27, see SkyDepth.hlsl): in the SURFACE sky the body moves into a thin depth band just
// in front of the far plane, so terrain at any distance covers it — a setting moon at 460 m stood in front of every
// mountain the far view draws beyond that. 0 (the default) = real depth: the space view, the cockpit hologram.
// _Round (the flight view on desktop presets from Medium up, the great body of a planet's sky on all of them): the globe's radius,
// to draw it round at the side of a wide picture (OrbitBody.hlsl). 0 (the default) = the plain projection.
// _Vista (GreatSkyBody.cs): the one wide body of a planet's sky and the moon beside it, blended over the finished sky (GreatBody
// below). 0 (the default) = an opaque globe, as every other body and the whole space view are.
Shader "BlocksBeyondTheStars/SkyBodyPhase"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Texture", 2D) = "white" {}
        // xyz = world-space direction TO the sun (set per-material each frame). w unused.
        _PhaseSunDir ("Sun Direction", Vector) = (0, 0, 1, 0)
        _Earthshine ("Night-side floor", Range(0, 0.4)) = 0.2
        _NightGrey ("Night side toward moonlight (orbit view)", Range(0, 1)) = 0
        _TermSoft ("Terminator softness", Range(0.001, 0.4)) = 0.07
        _LimbDark ("Limb darkening", Range(0, 1)) = 0.35
        // 0 = pure sun-lit phase (space view + night surface). 1 = fully front-lit visible disc. The surface sky
        // (SkyBodiesView) ramps this up with daylight: by day the sun and every visible body share the upper
        // hemisphere, so the pure phase shows only the unlit far side ("new moon") and reads as a black
        // silhouette against the bright sky. Front-lighting it by day keeps the body a visible feature; the
        // true crescent/phase is preserved at night/twilight where it looks right. Default 0 → space view unchanged.
        _DayLight ("Daytime front-lit blend", Range(0, 1)) = 0
        _SkyDepth ("Sky depth (0 off, 1 by distance)", Float) = 0
        _Atmo ("Air over the disc (orbit view), a = density", Color) = (0, 0, 0, 0)
        _Detail ("Fine structure (orbit view)", Range(0, 1)) = 0
        _Octaves ("Sizes of noise in the coasts (0 = the coarse bend)", Range(0, 4)) = 0
        _Round ("Globe radius, drawn round at the picture's side (0 = off)", Float) = 0
        _Vista ("Great body of a planet's sky: x 1 with air, 2 without, y covers the stars, z seen, w haze (0 = off)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _SrcBlend ("Source blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination blend", Float) = 0
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Back
        ZWrite On

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend] // One Zero: a globe covers what is behind it. One OneMinusSrcAlpha: GreatBody
            // #3462: mark the body's pixels (stencil bit 64) so the soft distance (DistanceSoft.shader) leaves the moons and
            // planets of the surface sky sharp — they sit at 60–460 m, right inside the haze band it blurs. Nothing else in
            // the world pass uses the stencil (UiHolo's is the UI's own).
            Stencil
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Replace
            }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FxCommon.hlsl" // #2153: hash for the planet-scanner resource dots
            #include "SkyDepth.hlsl"
            #include "OrbitBody.hlsl"
            #include "AtmosphereCommon.hlsl" // the parts of the sky, for GreatBody
            #include "FarBend.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            // SRP Batcher (#573): per-MATERIAL properties in UnityPerMaterial. Sky bodies are the textbook case —
            // every planet/moon is its own material with its own phase direction, so the batcher can only keep
            // them in one SetPass if the properties live here.
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _PhaseSunDir;
                float _Earthshine;
                float _TermSoft;
                float _LimbDark;
                float _DayLight;
                float _SkyDepth;
                float4 _Atmo;
                float4 _MainTex_TexelSize;
                float _Detail;
                float _Octaves;
                float _Round;
                float _NightGrey;
                float4 _Vista;
            CBUFFER_END

            float4 _Sc_SkyZenith; // rgb = the sky's colour overhead (linear), a = the gradient's strength (Sky.Look.cs)
            float4 _Sc_Sky; // global: current sky colour (linear, set by Sky.cs) — daytime atmosphere wash
            float4 _Sc_Light; // global: the star's light, as the dome takes it

            // #2153: the ship's planet scanner sweeps the body it scans (globals set by FxPlanetScan in the flight view).
            float4 _Sc_BodyScan;      // xyz world centre of the scanned body, w its radius (0 = no scan running)
            float4 _Sc_BodyScanP;     // x band height (+1 north pole → -1 south pole), y sweep strength, z resource-dot strength, w seed
            float4 _Sc_BodyScanCol;   // rgb sweep colour
            float4 _Sc_BodyScanOre[4]; // rgb colours of the found resources, a = 1 when the slot is used

            float BodyNoise(float3 p)
            {
                float3 c = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float2 a = c.xy + c.z * 37.17;
                float2 b = a + 37.17;
                float lo = lerp(lerp(BbtsHash21(a), BbtsHash21(a + float2(1, 0)), f.x), lerp(BbtsHash21(a + float2(0, 1)), BbtsHash21(a + float2(1, 1)), f.x), f.y);
                float hi = lerp(lerp(BbtsHash21(b), BbtsHash21(b + float2(1, 0)), f.x), lerp(BbtsHash21(b + float2(0, 1)), BbtsHash21(b + float2(1, 1)), f.x), f.y);
                return lerp(lo, hi, f.z);
            }

            float BodyScanHash(float3 c) { return BbtsHash21(c.xy + c.z * 7.13); }

            // The sweep band, the scanned-area grid and the glowing resource points — 0 on every other body.
            float3 BodyScan(float3 wp)
            {
                float3 rel = wp - _Sc_BodyScan.xyz;
                float rl = length(rel);
                if (_Sc_BodyScan.w <= 0.0 || abs(rl - _Sc_BodyScan.w) > _Sc_BodyScan.w * 0.1)
                {
                    return float3(0, 0, 0);
                }

                float3 d = rel / max(rl, 1e-4);
                float off = (d.y - _Sc_BodyScanP.x) / 0.07;
                float band = exp(-off * off);
                float scanned = saturate((d.y - _Sc_BodyScanP.x) * 6.0); // the part the band has already passed
                float meridians = pow(abs(sin(atan2(d.z, d.x) * 9.0)), 60.0) + pow(abs(sin(d.y * 14.0)), 60.0);
                float3 col = _Sc_BodyScanCol.rgb * (band * 1.8 + meridians * 0.22 * scanned) * _Sc_BodyScanP.y;

                if (_Sc_BodyScanP.z > 0.0)
                {
                    float3 q = d * 7.0 + _Sc_BodyScanP.w;
                    float3 cell = floor(q);
                    float h = BodyScanHash(cell);
                    float h2 = BodyScanHash(cell + 11.0);
                    int k = (int)floor(h2 * 4.0);
                    float4 ore = k == 0 ? _Sc_BodyScanOre[0] : k == 1 ? _Sc_BodyScanOre[1] : k == 2 ? _Sc_BodyScanOre[2] : _Sc_BodyScanOre[3];
                    if (ore.a > 0.5 && h < 0.4)
                    {
                        float spot = 1.0 - smoothstep(0.06, 0.2, length(frac(q) - 0.5));
                        float pulse = 0.75 + 0.25 * sin(_Time.y * 4.0 + h * 40.0);
                        col += ore.rgb * spot * pulse * 2.2 * _Sc_BodyScanP.z * scanned;
                    }
                }

                return col;
            }

            struct Attributes { float4 positionOS : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 wn : TEXCOORD0; float2 uv : TEXCOORD1; float3 wp : TEXCOORD2; float3 on : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = BbtsSkyDepth(TransformWorldToHClip(wp), wp, _WorldSpaceCameraPos, _SkyDepth);
                o.positionCS = BbtsRoundBody(o.positionCS, TransformObjectToWorld(float3(0.0, 0.0, 0.0)), _Round);
                o.wn = TransformObjectToWorldNormal(v.normal);
                o.wp = wp; // world position → world-space view dir for limb darkening
                o.on = v.normal; // object space: the fine structure turns with the globe
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            // The ground of a globe seen from a ship, drawn from its small map. A cell of the map is 40 pixels wide when the ship is
            // near, and a cell with a wood in it beside one without is a square on the globe. Noise in several sizes bends the lookup by
            // more than a cell, so what was a square is an island with bays; the same noise gives the ground its uneven tone and tilts
            // the light on it, which shows as hills along the evening line.
            float3 OrbitGround(Varyings i, inout float3 N)
            {
                float3 on = normalize(i.on);
                float3 at = on * (_MainTex_TexelSize.z * 0.058); // the widest wave is about three cells of the map
                float3 w = OrbitFbm(at, max(length(ddx(at)), length(ddy(at))), _Octaves);
                float2 uvDx = ddx(i.uv);
                float2 uvDy = ddy(i.uv);
                float2 t = i.uv * _MainTex_TexelSize.zw + w.xy * (3.0 * _Detail);

                // Half a cell of blend keeps an edge that reads as a coast; a gas world's bands (half detail) keep the soft blend.
                float2 blend = clamp((abs(uvDx) + abs(uvDy)) * _MainTex_TexelSize.zw * 1.5, 0.5, 1.0);
                blend = lerp(float2(1.0, 1.0), blend, saturate(_Detail * 2.0 - 1.0));
                float2 seam = floor(t + 0.5);
                float2 uv = (seam + clamp((t - seam) / blend, -0.5, 0.5)) * _MainTex_TexelSize.xy;
                float3 tex = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, uvDx, uvDy).rgb;
                // The next coarser picture of the map mixed in: a single cell of another colour is a tint in the land, not a stain on it.
                float3 land = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, uvDx + _MainTex_TexelSize.xy * float2(3.0, 0.0), uvDy).rgb;
                tex = lerp(tex, land, 0.35 * saturate(_Detail * 2.0 - 1.0));
                N = normalize(N + (w - dot(w, N) * N) * (0.42 * _Detail));
                return tex * (1.0 + w.z * (0.42 * _Detail));
            }

            // The sky the dome shows in the direction d: SkyDome and Scatter in Atmosphere.shader, term by term. In the evening it is drawn
            // over the finished sky; whatever it left out would be a dark disc in the afterglow. So the wide glow of the sun
            // belongs to it as well: the great body keeps clear of the sun's disc, but not of that glow.
            float3 SkyBehind(float3 d)
            {
                float3 sky = _Sc_Sky.rgb;
                float halo = saturate(dot(d, normalize(_Sc_FogSunDir.xyz + float3(0.0, 1e-4, 0.0))));
                d = BbtsSkyDip(d);
                float zenith = _Sc_SkyZenith.a * BbtsZenithRise(d.y) * (1.0 - pow(halo, 12.0));
                float4 cool = BbtsSkyCool(d, sky);
                float3 low = BbtsHorizonBand(d, sky, _Sc_Light.rgb) + BbtsSkyWarm(d, sky) + BbtsNightGlow(d);
                low += _Sc_Light.rgb * BbtsLowSunTint(_Sc_FogSunDir.y) * (pow(halo, 8.0) * 0.5 + pow(halo, 64.0) * 1.2);
                return (sky * (1.0 - zenith) + low) * (1.0 - cool.a) + cool.rgb * (cool.a * (1.0 - zenith)) + _Sc_SkyZenith.rgb * zenith;
            }

            // The great body of a planet's sky (GreatSkyBody.cs), blended over the finished sky. All the air lies before it, so by day it
            // only adds the light it throws back: its shaded side is the sky, never a dark disc, and its lit side a pale picture of its
            // own ground, in every sky by the same step brighter than that sky. As the stars come out it covers them
            // (_Vista.y) and turns into the clear globe of the night. Low over the horizon it melts into the haze, and its rim is
            // drawn just inside the mesh and a pixel soft, so no corner of the mesh shows.
            half4 GreatBody(Varyings i, float3 tex, float3 N)
            {
                float3 w = float3(0.2126, 0.7152, 0.0722);
                float3 look = normalize(i.wp - _WorldSpaceCameraPos);
                float facing = saturate(-dot(normalize(i.wn), look));
                float outward = sqrt(1.0 - facing * facing); // 0 in the middle of the disc, 1 at its rim
                float seen = saturate((0.997 - outward) / max(1.3 * fwidth(outward), 1e-5));
                seen *= smoothstep(-0.03, _Vista.w, look.y) * _Vista.z * (1.0 - BbtsSkyObjectHaze());

                float3 ground = _Color.rgb * tex;
                float ndl = dot(N, normalize(_PhaseSunDir.xyz));
                float turned = smoothstep(-0.10, 0.12, ndl) * saturate(0.42 + 0.80 * ndl);
                // Moonlight has little colour, and a disc this wide in its full daylight would outshine every lamp under it.
                float3 clear = lerp(dot(ground, w).xxx * float3(0.90, 0.98, 1.16), ground, 0.60);
                clear *= _Earthshine * 0.35 * float3(0.80, 0.94, 1.35) * (0.4 + 0.6 * facing) + 0.62 * turned;
                if (_Vista.x > 1.5)
                {
                    return half4(clear * seen, seen); // no air: a globe before the black sky at every hour
                }

                float3 sky = SkyBehind(look);
                float level = dot(sky, w);
                float3 mean = _Color.rgb * SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, float2(0.5, 0.5), 9.0).rgb;
                // Through all that air only the broad shapes of its land arrive: small stains and hills made marbled paper of the disc.
                float3 broad = _Color.rgb * SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv, max(0.0, log2(_MainTex_TexelSize.z / 80.0))).rgb;
                ground = lerp(ground, broad, 0.70);
                ndl = lerp(ndl, dot(normalize(i.wn), normalize(_PhaseSunDir.xyz)), 0.75);
                float3 pale = clamp(lerp(float3(1.0, 1.0, 1.0), ground / max(dot(mean, w), 0.02), 0.48), 0.25, 1.9);
                pale *= lerp(float3(1.0, 1.0, 1.0), BbtsLowSunTint(_Sc_FogSunDir.y), 0.55) * lerp(float3(1.0, 1.0, 1.0), sky / max(level, 1e-3), 0.30);
                float rim = outward * outward * outward * outward;
                // Medium and High (the only ones with _Octaves): the light ends on the disc instead of thinning out over all of it. Past that line
                // lies only the body's own air in the colour of the sky, a touch brighter toward the rim: the globe stays whole, and no
                // part of it is darker than the sky.
                bool shaded = _Octaves > 0.0;
                float lit = shaded ? smoothstep(-0.20, 0.70, ndl) : smoothstep(-0.25, 0.85, ndl);
                float3 hazy = shaded ? sky * ((0.06 + 0.12 * rim) * (1.0 - lit)) : float3(0.0, 0.0, 0.0);
                lit *= 1.0 + 0.55 * rim; // its own air shines at the rim
                // Under a dark day sky (a lava world, a storm) the same step would stand out twice as far, so there it is smaller.
                float open = saturate(level * 5.0);
                float3 day = pale * (lit * (level * (0.45 + 0.50 * open) + 0.04 * open)) + hazy;
                return half4((sky * _Vista.y + lerp(clear, day, _DayLight)) * seen, _Vista.y * seen);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.wn);
                float3 L = normalize(_PhaseSunDir.xyz);
                float3 tex;
                float termSoft = _TermSoft;
                if (_Octaves > 0.0)
                {
                    tex = OrbitGround(i, N);
                    termSoft = _Atmo.a > 0.0 ? 0.26 : 0.12; // air carries the light over into the night, bare rock hardly does
                }
                else if (_Detail > 0.0)
                {
                    // The map is a few dozen texels across the disc. Bending the lookup by up to a texel turns its straight
                    // steps into coasts, and a fine grain and an uneven edge of night give the ground a scale.
                    float3 on = normalize(i.on);
                    float3 w = float3(BodyNoise(on * 13.0), BodyNoise(on * 13.0 + 19.1), BodyNoise(on * 31.0 + 7.7)) - 0.5;
                    float2 uvDx = ddx(i.uv);
                    float2 uvDy = ddy(i.uv);
                    float2 t = i.uv * _MainTex_TexelSize.zw + w.xy * (1.8 * _Detail);

                    // Crisp coasts: the blend between two texels is squeezed to about a screen pixel around their common edge
                    // (never below a third of a texel). Half detail — a gas world's bands — keeps the soft blend.
                    float2 blend = clamp((abs(uvDx) + abs(uvDy)) * _MainTex_TexelSize.zw * 1.5, 0.35, 1.0);
                    blend = lerp(float2(1.0, 1.0), blend, saturate(_Detail * 2.0 - 1.0));
                    float2 seam = floor(t + 0.5);
                    float2 uv = (seam + clamp((t - seam) / blend, -0.5, 0.5)) * _MainTex_TexelSize.xy;
                    float grain = (w.z + (BodyNoise(on * 6.0 + 3.3) - 0.5)) * _Detail;
                    tex = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, uvDx, uvDy).rgb * (1.0 + grain * 0.24);
                    N = normalize(N + (w - dot(w, N) * N) * (0.22 * _Detail));
                }
                else
                {
                    tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                }

                if (_Vista.x > 0.0)
                {
                    return GreatBody(i, tex, N);
                }

                float ndl = dot(N, L);
                // Crisp terminator (the lit fraction of the visible disc IS the phase) over a soft wrap floor so
                // the night side / day-time bodies read as a faint disc instead of a pure-black silhouette.
                float lit = smoothstep(-termSoft, termSoft, ndl);
                float wrap = saturate(ndl * 0.5 + 0.5);
                float shade = max(lit, wrap * wrap * 0.35);
                // Daytime: lift the sun-lit phase toward a fully front-lit disc so a back-lit body is a visible
                // lit disc (limb darkening still gives it round depth) instead of a black silhouette. At night
                // (_DayLight → 0) the crisp phase is untouched.
                float3 night = float3(1.0, 1.0, 1.0);
                if (_Detail > 0.0)
                {
                    // Seen from orbit a world is round: brightest where the star stands overhead and falling off toward the
                    // evening, and its night side lies in the faint cool light of the gas clouds: well below the day, but basalt and
                    // other black ground keep enough of it to stand out from the void.
                    shade = max(shade * saturate(0.42 + 0.95 * ndl) * 1.12, wrap * wrap * 0.14);
                    night = float3(0.80, 0.94, 1.35) * lerp(1.0, 0.65, _Detail);
                }

                shade = lerp(shade, 1.0, _DayLight);
                // A picture that is mostly night (the start film): a pure deep blue has hardly any light of its own there, moonlight on water has.
                float3 dark = lerp(tex, dot(tex, float3(0.2126, 0.7152, 0.0722)) * float3(0.70, 1.15, 1.50), _NightGrey * _Detail);
                float3 col = _Color.rgb * ((dark + 0.06 * _Detail) * _Earthshine * night + tex * ((1.0 - _Earthshine) * shade));
                // Limb darkening via the world-space view direction: bright at the disc centre (normal toward the
                // camera), dimmer at the rim — a rounder read. (The old view-space-z form was inverted.)
                float3 Vw = normalize(_WorldSpaceCameraPos - i.wp);
                float facing = saturate(dot(normalize(i.wn), Vw)); // ~1 at centre, ~0 at the rim
                col *= lerp(1.0 - _LimbDark, 1.0, facing);
                // Daytime atmosphere wash (#585): the disc's albedo tops out at a fraction of the daytime sky's
                // brightness, so even front-lit it read as a dark silhouette. The air in front of the body
                // scatters the sky colour over it — wash toward the sky (like the real daytime Moon: pale,
                // sky-tinted, never black). Scaled by the sky's own luminance so airless (black-sky) worlds and
                // the night sky get no wash, and gated by _DayLight so the space view (0) is untouched.
                float skyLum = dot(_Sc_Sky.rgb, float3(0.299, 0.587, 0.114));
                col = lerp(col, _Sc_Sky.rgb * 1.05, _DayLight * 0.55 * saturate(skyLum * 4.0));
                if (_Atmo.a > 0.0)
                {
                    // The air in front of the ground: thin over the middle of the disc, thick toward the edge, warm at dusk. Unlit
                    // air covers nothing: the night side stays as bright as _Earthshine makes it.
                    float soft = dot(normalize(i.wn), L);
                    float day = smoothstep(-0.20, 0.38, soft);
                    float dusk = saturate(1.0 - abs(soft - 0.07) * 5.0); // on the lit side of the evening line: beyond it, it made the night red
                    float3 air = _Atmo.rgb * day + float3(1.0, 0.46, 0.20) * (dusk * 0.22);
                    col = lerp(col, air, saturate(_Atmo.a * (0.07 + 0.63 * pow(1.0 - facing, 2.2))) * max(day, dusk));
                }

                col += BodyScan(i.wp);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP ----------------
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Back
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "SkyDepth.hlsl"

            fixed4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _PhaseSunDir;
            float _Earthshine;
            float _TermSoft;
            float _LimbDark;
            float _DayLight;
            float _SkyDepth;
            float4 _Sc_Sky; // global: current sky colour (linear, set by Sky.cs) — daytime atmosphere wash

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float2 uv : TEXCOORD1; float3 wp : TEXCOORD2; };

            v2f vert(appdata v)
            {
                v2f o;
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; // world pos for world-space view dir limb darkening
                o.pos = BbtsSkyDepth(UnityObjectToClipPos(v.vertex), o.wp, _WorldSpaceCameraPos, _SkyDepth);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.wn);
                float3 L = normalize(_PhaseSunDir.xyz);
                float ndl = dot(N, L);
                float lit = smoothstep(-_TermSoft, _TermSoft, ndl);
                float wrap = saturate(ndl * 0.5 + 0.5);
                float shade = max(lit, wrap * wrap * 0.35);
                // Daytime front-lit lift (see URP pass) so back-lit bodies read as a lit disc, not a black
                // silhouette; the night phase (_DayLight → 0) is untouched.
                shade = lerp(shade, 1.0, _DayLight);
                fixed3 tex = tex2D(_MainTex, i.uv).rgb;
                fixed3 col = _Color.rgb * tex * (_Earthshine + (1.0 - _Earthshine) * shade);
                float3 Vw = normalize(_WorldSpaceCameraPos - i.wp);
                float facing = saturate(dot(N, Vw)); // ~1 at centre, ~0 at the rim
                col *= lerp(1.0 - _LimbDark, 1.0, facing);
                // Daytime atmosphere wash (#585) — see the URP pass: sky-luminance-scaled blend toward the sky
                // colour so day-sky bodies read pale instead of silhouette-dark; no-op in space (_DayLight = 0).
                float skyLum = dot(_Sc_Sky.rgb, float3(0.299, 0.587, 0.114));
                col = lerp(col, _Sc_Sky.rgb * 1.05, _DayLight * 0.55 * saturate(skyLum * 4.0));
                return fixed4(col, 1);
            }
            ENDCG
        }
    }

    Fallback "BlocksBeyondTheStars/LitColor"
}
