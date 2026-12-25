// Planetary ring disc (#596): alpha-blended, double-sided, tinted via _Color so the sky view can
// re-tint it per frame (daytime sky wash) without touching the mesh. The band pattern lives in
// _MainTex (u = radial across the ring, generated per RingSeed). ZWrite Off + Transparent queue:
// the opaque planet sphere occludes the far half, terrain occludes it near the horizon.
// _SkyDepth (player report 2026-11-27, see SkyDepth.hlsl): in the SURFACE sky the ring discs and the planet's own ring
// band move into a thin depth band just in front of the far plane, so terrain at ANY distance covers them (the ring
// "grew out of the landscape" in front of the far view). 0 = real depth (the space view, the cockpit hologram).
// Dual-pipeline (URP + Built-in RP), like every other shader here.
Shader "BlocksBeyondTheStars/PlanetRing"
{
    Properties
    {
        _MainTex ("Ring Bands", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _SkyDepth ("Sky depth (0 off, 1 by distance, 2 nearest sky layer)", Float) = 0
        _RingSun ("To the star (xyz), planet radius (w); 0 = unlit", Vector) = (0, 0, 0, 0)
        _Fine ("Fine strands (0 = the band picture alone)", Range(0, 1)) = 0
        _Sunlit ("The light's course over the ring, its divisions and its grain", Range(0, 1)) = 0
        _Round ("Globe radius, drawn round at the picture's side (0 = off)", Float) = 0
        _SkyWash ("Sky light in front of the ring by day (linear rgb)", Vector) = (0, 0, 0, 0)
        _Horizon ("Sine of the height where the ring is fully there (0 = down to the horizon)", Range(0, 1)) = 0
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SkyDepth.hlsl"
            #include "FxCommon.hlsl" // the noise
            #include "OrbitBody.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            // SRP Batcher (#573): per-MATERIAL properties in UnityPerMaterial (texture handles stay outside).
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _SkyDepth;
                float4 _RingSun;
                float _Fine;
                float _Sunlit;
                float _Round;
                float4 _SkyWash;
                float _Horizon;
            CBUFFER_END

            float4 _Sc_FogSunDir; // global: the direction to the sun

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 rel : TEXCOORD1; float3 wp : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float3 middle = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                o.positionCS = BbtsSkyDepth(TransformWorldToHClip(wp), wp, _WorldSpaceCameraPos, _SkyDepth);
                o.positionCS = BbtsRoundBody(o.positionCS, middle, _Round);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wp = wp;
                o.rel = wp - middle;
                return o;
            }

            // What the star does with a ring of ice and dust, for a ship that flies beside it. x = light, y = cover.
            // The side toward the star shines, the far side lies dim; thin divisions part the bands; up close the ring is a
            // stream of lumps, and here and there a clean face of ice throws the star back. `hue` leans each band a little to warm or cold.
            float2 RingLight(Varyings i, float3 look, float shadow, out float3 hue)
            {
                float3 star = _RingSun.xyz;
                float side = dot(normalize(i.rel), star);
                float light = lerp(0.36, 1.85, smoothstep(-0.25, 1.0, side));

                float row = _RingSun.w * 3.1; // no two rings share their bands
                float across = fwidth(i.uv.x);
                float2 held = saturate(1.4 - across * float2(23.0, 71.0) * 1.6); // on a far ring the hues of its bands run together
                float tone = (BbtsNoise(float2(i.uv.x * 23.0, row + 5.0)) - 0.5) * held.x + (BbtsNoise(float2(i.uv.x * 71.0, row + 7.0)) - 0.5) * 0.6 * held.y;
                hue = 1.0 + tone * float3(0.16, 0.0, -0.26);

                float cut = smoothstep(0.10, 0.26, BbtsNoise(float2(i.uv.x * 58.0, row + 31.0)));
                cut = lerp(1.0, cut, saturate(1.4 - across * 58.0 * 1.6));
                light *= lerp(0.55, 1.0, cut);

                // Lumps, longer along the stream than across it, in two sizes; each melts away before it is finer than a pixel.
                float2 lumps = float2(i.uv.x * 170.0, i.uv.y * 1150.0);
                float2 dust = lumps * 3.1 + 17.0;
                float2 step1 = fwidth(lumps);
                float coarse = max(step1.x, step1.y);
                float2 seen = saturate(1.35 - 0.9 * float2(coarse, coarse * 3.1));
                light *= 1.0 + (BbtsNoise(lumps) - 0.5) * 0.30 * seen.x + (BbtsNoise(dust) - 0.5) * 0.28 * seen.y;

                float2 cell = seen.y > 0.0 ? dust : lumps;
                float spark = smoothstep(0.978, 1.0, BbtsHash21(floor(cell))) * (1.0 - smoothstep(0.08, 0.42, length(frac(cell) - 0.5)));
                light += spark * (0.5 + 2.6 * pow(saturate(dot(look, star)), 2.0) + 0.9 * saturate(side)) * max(seen.x, seen.y) * shadow;

                // Its inner and outer rim thin out softly, and seen flat along its plane it is a thin veil, not a wall.
                float rim = smoothstep(0.0, 0.085, i.uv.x) * (1.0 - smoothstep(0.930, 0.998, i.uv.x));
                float3 axis = normalize(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
                float veil = lerp(0.50, 1.0, smoothstep(0.02, 0.32, abs(dot(look, axis))));
                return float2(light, lerp(0.30, 1.0, cut) * rim * veil);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float3 look = normalize(i.wp - _WorldSpaceCameraPos);
                float day = saturate(_SkyWash.w);
                if (day > 0.0)
                {
                    // Bright air washes the strands out: by day the ring is one broad, soft, pale arc without a hard edge, and
                    // it fades along its length toward the horizon. At night it stays the crisp ring.
                    float body = smoothstep(0.0, 0.40, i.uv.x) * (1.0 - smoothstep(0.55, 1.0, i.uv.x));
                    body *= smoothstep(0.03, 0.55, look.y);
                    t = lerp(t, half4(1.0, 1.0, 1.0, body * (0.75 + 0.25 * t.a)), day);
                }

                float3 col = _Color.rgb * t.rgb;
                float a = _Color.a * t.a;
                if (_RingSun.w > 0.0)
                {
                    // The star lights the ring, the planet throws its shadow across it, and against the light the ice glows.
                    float along = dot(i.rel, _RingSun.xyz);
                    float off = length(i.rel - _RingSun.xyz * along);
                    float shadow = along < 0.0 ? smoothstep(_RingSun.w * 0.97, _RingSun.w * 1.035, off) : 1.0;
                    if (_Sunlit > 0.0 && along < 0.0)
                    {
                        // The star is a disc and the planet has air: the farther behind the planet, the wider the shadow's edge.
                        float wide = 0.03 + 0.10 * saturate(along / (-2.2 * _RingSun.w));
                        shadow = smoothstep(1.0 - wide, 1.0 + wide, off / _RingSun.w);
                    }

                    float toward = dot(look, _RingSun.xyz);
                    float glow = 1.05 + 1.1 * pow(saturate(toward), 5.0);
                    if (_Fine > 0.0)
                    {
                        // The strands too fine for the band picture, in two widths, for a ship close to the ring; each width melts
                        // away before it gets finer than a pixel and would shimmer. The radius picks the row of the noise, so no
                        // two rings share their strands.
                        float2 per = float2(700.0, 1900.0);
                        float2 seen = saturate(1.4 - fwidth(i.uv.x) * per * 1.6);
                        float row = _RingSun.w * 3.1;
                        float2 n = float2(BbtsNoise(float2(i.uv.x * per.x, row)), BbtsNoise(float2(i.uv.x * per.y, row + 9.0))) - 0.5;
                        float strand = dot(n * seen, float2(0.8, 0.6)) * _Fine;
                        col *= 1.0 + 0.85 * strand;
                        a *= saturate(1.0 + 0.7 * strand);

                        // From a ship the dense ring is solid: stars and gas show only through its gaps and thin strands. How dense
                        // a strand is shows as light and dark instead, and the ring dims away from the star.
                        float thin = 1.0 - saturate(a);
                        thin *= thin * thin;
                        a = lerp(a, 1.0 - thin * thin, _Fine);
                        glow = lerp(glow, (0.46 + 1.3 * pow(saturate(toward), 4.0) + 0.35 * saturate(-toward)) * (0.50 + 0.62 * t.a), _Fine);

                        // The far half lies behind the planet's air: the bright line at the planet's edge stays in front of it.
                        float beyond = dot(i.rel, look);
                        float over = length(i.rel - look * beyond) / _RingSun.w - 1.0;
                        a *= 1.0 - (beyond > 0.0 ? 0.75 * _Fine * exp(-max(over, 0.0) / 0.014) : 0.0);
                    }

                    if (_Sunlit > 0.0)
                    {
                        float3 hue;
                        float2 sunlit = RingLight(i, look, shadow, hue);
                        col *= hue;
                        glow *= sunlit.x;
                        a *= sunlit.y;
                        col += col * float3(0.55, 0.12, -0.15) * (shadow * (1.0 - shadow) * 1.6); // the last light through the planet's air is red
                    }

                    // The shadow keeps a trace of cool light from the ring's lit rest, so the ring is not cut off there.
                    col *= lerp(float3(0.105, 0.12, 0.155), float3(1.0, 1.0, 1.0), shadow) * glow;
                }

                // By day the sky's own light lies in front of the ring: added, so not even the dimmest strand is darker than
                // the sky (#585). Near the horizon the air is too thick to see it.
                col += _SkyWash.rgb;
                if (_Horizon > 0.0)
                {
                    a *= smoothstep(0.0, _Horizon, look.y);
                    a *= 1.0 - smoothstep(0.970, 0.995, dot(look, _Sc_FogSunDir.xyz)); // no ring is seen in the glare of the sun
                }

                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP (fallback) ----------------
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "SkyDepth.hlsl"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _SkyDepth;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = BbtsSkyDepth(UnityObjectToClipPos(v.vertex), wp, _WorldSpaceCameraPos, _SkyDepth);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                return fixed4(_Color.rgb * t.rgb, _Color.a * t.a);
            }
            ENDCG
        }
    }

    Fallback Off
}
