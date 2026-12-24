// Additive atmospheric scattering glow drawn on a dome behind the world on planets with air. It does NOT
// replace the camera's sky colour (Sky.cs still clears to the day/night sky) — it ADDS a horizon brightening
// band + a soft sun-scattering halo (Mie) that warms toward orange when the sun is low, so dawn/dusk glow and
// the horizon read like a real atmosphere instead of a flat fill. Additive + ZWrite Off at the end of the opaque
// queue (Geometry+499, #1513): drawn after the terrain so the depth test rejects covered pixels instead of shading
// the whole sky first; it can only ever brighten the open sky (never black it out), and additive-over-opaque is
// order-independent, so the picture is unchanged. The vertex shader pushes the dome to the far plane (#1582), so
// covered pixels are rejected at ANY distance, not only inside the dome's radius. Reads the
// same sky globals Sky.cs sets: _Sc_SunDir (dir TO the sun), _Sc_Sky (sky colour), _Sc_Light (sun colour ×
// brightness; dark at night → the glow self-fades). Dual-pipeline (URP + Built-in RP).
// #4089: under water (URP pass) the same dome also lays the water's murk over the open sky, per view direction — the
// haze covers only geometry, so the empty sky behind a diver (an unstreamed trench floor) showed the sky and the stars.
Shader "BlocksBeyondTheStars/Atmosphere"
{
    Properties
    {
        _Brightness ("Brightness", Float) = 1
        _Ranges ("Far ranges (1 = the ring of mountains on the horizon, 0 = the dome)", Float) = 0
        [HideInInspector] _DepthOn ("Writes depth", Float) = 0
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Geometry+499" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite [_DepthOn]
        // Additive while the output alpha is 0 (only ever brightens the sky). An alpha
        // above 0 lays the zenith colour over the sky by that share — the same pass draws the gradient and the glow.
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AtmosphereCommon.hlsl" // #4089: the haze range (_Sc_Fog) and colour (BbtsHazeColor) of the sky veil

            // SRP Batcher (#573): per-MATERIAL properties in UnityPerMaterial; the _Sc_* globals below stay out.
            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
                float _Ranges;
                float _DepthOn;
            CBUFFER_END

            float4 _Sc_SunDir; // world-space direction TO the sun
            float4 _Sc_Sky;    // current sky colour
            float4 _Sc_Light;  // sun colour × day brightness (a>0.5 = set)
            float4 _Sc_SkyZenith; // Rgb = the sky's colour overhead (linear), a = the gradient's strength (0 = none)
            float4 _Sc_RangeLook;     // the far ranges (FarRanges.cs): x = how much of them shows, y = their height, z = this world's own turn 0..1, w = 0 flat-topped .. 1 peaks
            float _Sc_RangeSink;      // how far the ranges' level line lies below the eye's: seen from high up they sink with the land before them
            float4 _Sc_RangeLand[16]; // 64 directions around the player: how high the land behind the far view stands there (0 = open sea)
            float4 _Sc_RangeEdge[16]; // the same directions: how far the last land the far view shows rises over the level line (a slope)
            float4 _Sc_UnderwaterSky; // #4089: x = the sky veil's strength 0..1 (0 above water and under a space sky), y = the camera's depth below the water surface (m)

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                // #1582: the dome draws at the END of the opaque queue with ZWrite Off (#1513), so its depth test must
                // reject exactly the pixels an opaque draw already covers — at ANY distance, not only nearer than the
                // dome's 0.45 × far radius (a moon beyond it got stars painted across it). Push the vertex to the far
                // plane (a hair inside it, so no driver clips it): the dome is at infinity, its radius stops mattering.
                #if UNITY_REVERSED_Z
                    o.positionCS.z = o.positionCS.w * (_Ranges > 0.5 ? 8.8e-6 : 1.0e-6); // reversed-Z: far plane = 0
                #else
                    o.positionCS.z = o.positionCS.w * (1.0 - (_Ranges > 0.5 ? 17.6e-6 : 1.0e-6)); // far plane = w
                #endif
                // The far ranges stand just before every moon and cloud (SkyDepth.hlsl) and behind all land the far view shows.
                o.dir = normalize(v.positionOS.xyz); // dome is camera-centred → object dir ≈ view dir
                return o;
            }

            // The light the air adds to the sky's own colour in the direction d.
            half3 Scatter(float3 d)
            {
                float3 sun = normalize(_Sc_SunDir.xyz);
                float3 sky = _Sc_Sky.rgb;
                float3 sunCol = (_Sc_Light.a < 0.5) ? float3(1, 1, 1) : _Sc_Light.rgb;

                float sd = saturate(dot(d, sun));
                float mie = pow(sd, 8.0) * 0.5 + pow(sd, 64.0) * 1.2; // broad halo + tight near-sun glow
                float3 glow = sunCol * BbtsLowSunTint(sun.y) * mie;
                // The band along the horizon with the glow of a low sun, and the star's side of the sky by day — the same
                // functions the haze over the last land ends in (BbtsHorizon), so no line shows between land and sky.
                return glow + BbtsHorizonBand(d, sky, sunCol) + BbtsSkyWarm(d, sky) + BbtsNightGlow(d);
            }

            // #4089: how much the underwater murk hides of the open sky in direction d — the same formula as
            // UnderwaterView.SkyCover (Client.Core, unit-tested). An upward ray crosses depth / d.y metres of water before
            // it leaves through the surface and is hazed like a surface at that distance; a flat or downward ray never
            // reaches the surface and is fully hidden.
            float UnderwaterSkyCover(float3 d)
            {
                if (_Sc_UnderwaterSky.x <= 0.0)
                {
                    return 0.0;
                }

                float haze = 1.0;
                if (d.y > 1.0e-4)
                {
                    float toSurface = max(0.0, _Sc_UnderwaterSky.y) / d.y;
                    haze = saturate((toSurface - _Sc_Fog.x) / max(1.0, _Sc_Fog.y - _Sc_Fog.x));
                }

                return saturate(_Sc_UnderwaterSky.x) * saturate(_Sc_Fog.z) * haze;
            }

            // The sky the dome draws in the direction d: rgb to add, a = how much of the clear colour it hides.
            half4 SkyDome(float3 d)
            {
                // The sky gradient — the camera clears to the horizon's colour (the haze fades the far land
                // into exactly that), and the zenith colour comes in with the height above the horizon. A window stays
                // clear around the sun: its disc is drawn before this dome and must not be veiled.
                float zenith = _Sc_SkyZenith.a * _Brightness * smoothstep(0.0, 0.40, saturate(d.y));
                zenith *= 1.0 - pow(saturate(dot(d, normalize(_Sc_SunDir.xyz))), 12.0);
                // Across from the sun the sky's second, cooler hue lies over it, under the zenith's colour.
                float4 cool = BbtsSkyCool(d, _Sc_Sky.rgb);
                cool.a *= _Brightness;
                half4 col;
                col.rgb = Scatter(d) * (_Brightness * (1.0 - cool.a)) + cool.rgb * (cool.a * (1.0 - zenith)) + _Sc_SkyZenith.rgb * zenith;
                col.a = 1.0 - (1.0 - zenith) * (1.0 - cool.a);
                return col;
            }

            // In the direction `turn` (0..1 around): x = how high the land stands behind the far view, y = the edge of the land before it.
            float2 RangeLand(float turn)
            {
                float at = frac(turn) * 64.0;
                int a = min((int)at, 63);
                int b = a == 63 ? 0 : a + 1;
                float4 ia = _Sc_RangeLand[a >> 2], ib = _Sc_RangeLand[b >> 2];
                float4 pa = float4((a & 3) == 0, (a & 3) == 1, (a & 3) == 2, (a & 3) == 3);
                float4 pb = float4((b & 3) == 0, (b & 3) == 1, (b & 3) == 2, (b & 3) == 3);
                return lerp(float2(dot(ia, pa), dot(_Sc_RangeEdge[a >> 2], pa)), float2(dot(ib, pb), dot(_Sc_RangeEdge[b >> 2], pb)), smoothstep(0.0, 1.0, frac(at)));
            }

            // One range's crest around the horizon: x = its height 0..1, y = its slope -1..1. Whole numbers of waves, so it closes.
            float2 RangeCrest(float turn, float4 waves, float swell, float own)
            {
                float around = turn * 6.2831853;
                float4 s, c;
                sincos(around * waves * 0.5 + own * float4(9.1, 23.7, 41.3, 67.9), s, c);
                float4 peaks = 1.0 - abs(s);
                float4 share = float4(0.46, 0.28, 0.17, 0.09);
                float h = dot(peaks, share);
                h = lerp(smoothstep(0.24, 0.52, h) * 0.62 + h * 0.18, h * 1.25, _Sc_RangeLook.w); // tables or peaks
                float2 far = sin(around * float2(swell, swell + 1.0) + own * float2(17.0, 5.0));
                return float2(h * saturate(0.74 + 0.26 * far.x + 0.20 * far.y), dot(share, -sign(s) * c));
            }

            // The ranges behind the last land: three rows of block mountains, each paler than the one before it, their feet in
            // the haze. They are made of the sky behind them, darker and cooler, so they fit every world at every hour.
            half4 FarRanges(float3 d, float2 pixel)
            {
                float turn = atan2(d.x, d.z) * 0.15915494 + 0.5;
                float level = d.y / max(length(d.xz), 1e-3) + _Sc_RangeSink;
                float2 there = RangeLand(turn);
                float land = there.x * _Sc_RangeLook.y;
                float soft = max(fwidth(level) * 0.7, 1e-5);
                clip(min(min(0.150 * land + there.y + 0.01 - level, level - there.y + 0.045), land - 0.02)); // over open sea there is nothing, not even a foot below the level line

                half4 dome = SkyDome(d);
                float3 sky = _Sc_Sky.rgb * (1.0 - dome.a) + dome.rgb;
                float lum = dot(sky, float3(0.2126, 0.7152, 0.0722));
                float day = saturate(_Sc_FogSun.a * 2.0);
                float3 cool = lerp(sky, _Sc_AirCool.rgb * lum, saturate(_Sc_AirCool.a * 2.0));
                float side = dot(float2(d.z, -d.x), _Sc_FogSunDir.xz) * day; // how far a slope that rises along the horizon turns from the sun
                float3 col = sky;
                float shown = 0.0;
                [unroll] for (int k = 2; k >= 0; k--)
                {
                    float back = k * 0.5;
                    float cells = k == 0 ? 720.0 : (k == 1 ? 1080.0 : 1620.0); // the blocks of a range, smaller the farther it stands
                    float size = 0.0034 - 0.0014 * back;
                    float4 waves = k == 0 ? float4(11, 27, 61, 143) : (k == 1 ? float4(8, 21, 47, 109) : float4(5, 14, 33, 79));
                    // A range stands on the edge of the land before it, in whole blocks: over rising ground it rises with it.
                    float cell = (floor(turn * cells) + 0.5) / cells;
                    float up = level - floor(RangeLand(cell).y / size) * size;
                    float2 crest = RangeCrest(cell, waves, 2.0 + k, _Sc_RangeLook.z * (k + 1.0) + 0.31 * k);
                    float top = land * lerp(0.052, 0.120, back) * crest.x;
                    top = (floor(top / size) + 0.5) * size * step(size, top);
                    float cover = smoothstep(-soft, soft, top - up);
                    // The faces of the slopes, broken into spurs that run down from the crest.
                    float spur = RangeCrest(turn + (top - up) * (0.55 - 0.25 * back), waves.yzwx, 2.0, _Sc_RangeLook.z + k).y;
                    float shade = 1.0 - (crest.y * 0.5 + spur * 0.5) * side * lerp(0.42, 0.18, back);
                    float dark = lerp(lerp(0.44, 0.70, back), lerp(0.46, 0.68, back), day); // linear light: about three quarters of the sky's on the screen
                    float3 rock = lerp(sky, cool, lerp(0.32, 0.18, back)) * (dark * shade);
                    // Its foot lies in the mist over the far land, as deep in it as the range is far: a low one hardly shows at all.
                    float foot = smoothstep(0.0, lerp(0.045, 0.080, back), up) * smoothstep(0.02, 0.30, land);
                    col = lerp(col, lerp(sky, rock, foot), cover);
                    shown = max(shown, cover);
                }

                // While the air closes the ring dissolves: an opaque ring in the sky's colour would cut its shape out of clouds, sun and moons.
                clip(min(shown - 0.02, saturate(_Sc_RangeLook.x * 2.5) - 0.999 * frac(52.9829189 * frac(dot(floor(pixel), float2(0.06711056, 0.00583715))))));
                return half4(lerp(sky, col, saturate(_Sc_RangeLook.x)), 1.0);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                if (_Ranges > 0.5)
                {
                    return FarRanges(d, i.positionCS.xy);
                }

                half4 col = SkyDome(d);

                // #4089: under water the haze covers only geometry; where no chunk was streamed (a deep trench's floor, the
                // surface above a deep diver) this dome is the only thing drawn, so it lays the murk over the sky — and over
                // the sun disc and its rays, drawn before it. The colour is the one fully hazed terrain fades into at the
                // murk's far edge, so the hazed walls and the empty water meet without a seam. Blend One OneMinusSrcAlpha:
                // rgb·(1 − v) + murk·v with alpha a + v − a·v gives (1 − v)·(today's sky) + v·murk.
                float veil = UnderwaterSkyCover(d);
                if (veil > 0.0)
                {
                    float3 murk = BbtsHazeColor(_WorldSpaceCameraPos + d * _Sc_Fog.y);
                    col.rgb = col.rgb * (1.0 - veil) + murk * veil;
                    col.a = col.a + veil - col.a * veil;
                }

                return col;
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP (fallback) ----------------
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Geometry+499" }
        Cull Off
        ZWrite Off
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Brightness;
            float4 _Sc_SunDir;
            float4 _Sc_Sky;
            float4 _Sc_Light;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                #if UNITY_REVERSED_Z
                    o.pos.z = o.pos.w * 1.0e-6;         // #1582: dome at the far plane (reversed-Z: far = 0)
                #else
                    o.pos.z = o.pos.w * (1.0 - 1.0e-6); // #1582: dome at the far plane (far = w)
                #endif
                o.dir = normalize(v.vertex.xyz);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = normalize(_Sc_SunDir.xyz);
                float3 sky = _Sc_Sky.rgb;
                float3 sunCol = (_Sc_Light.a < 0.5) ? float3(1, 1, 1) : _Sc_Light.rgb;

                float up = saturate(d.y);
                float horizon = pow(1.0 - up, 3.0);
                float sd = saturate(dot(d, sun));
                float mie = pow(sd, 8.0) * 0.5 + pow(sd, 64.0) * 1.2;
                float sunLow = saturate(1.0 - abs(sun.y) * 2.0);
                float3 warm = lerp(float3(1, 1, 1), float3(1.0, 0.55, 0.25), sunLow);

                float3 glow = sunCol * warm * mie;
                float3 horizonCol = sky * horizon * 0.5;
                float azim = saturate(dot(normalize(float3(d.x, 0, d.z) + 1e-5), normalize(float3(sun.x, 0, sun.z) + 1e-5)));
                horizonCol += sunCol * warm * horizon * pow(azim, 3.0) * sunLow * 1.1;
                return fixed4((glow + horizonCol) * _Brightness, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
