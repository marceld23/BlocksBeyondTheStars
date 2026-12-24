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

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            // SRP Batcher (#573): per-MATERIAL properties in UnityPerMaterial (texture handles stay outside).
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _SkyDepth;
                float4 _RingSun;
                float _Fine;
                float4 _SkyWash;
                float _Horizon;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 rel : TEXCOORD1; float3 wp : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = BbtsSkyDepth(TransformWorldToHClip(wp), wp, _WorldSpaceCameraPos, _SkyDepth);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wp = wp;
                o.rel = wp - TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                return o;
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

                    // The shadow keeps a trace of cool light from the ring's lit rest, so the ring is not cut off there.
                    col *= lerp(float3(0.105, 0.12, 0.155), float3(1.0, 1.0, 1.0), shadow) * glow;
                }

                // By day the sky's own light lies in front of the ring: added, so not even the dimmest strand is darker than
                // the sky (#585). Near the horizon the air is too thick to see it.
                col += _SkyWash.rgb;
                if (_Horizon > 0.0)
                {
                    a *= smoothstep(0.0, _Horizon, look.y);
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
