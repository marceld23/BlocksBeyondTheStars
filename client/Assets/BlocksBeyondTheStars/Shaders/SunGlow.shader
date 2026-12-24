// Additive sun-disc glow billboard (M27). Drawn in the sky in the sun direction, tinted by the
// per-system sun colour. Soft radial glow texture, additive blend, depth-tested so terrain/hills
// occlude it (ZTest LEqual) but it never writes depth. Built-in render pipeline; always-included.
// DUAL-PIPELINE: URP HLSL SubShader first, original Built-in CG below.
Shader "BlocksBeyondTheStars/SunGlow"
{
    Properties
    {
        _MainTex ("Glow", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Corona ("The wide glow round a star (0 = plain round glow)", Range(0, 1)) = 0
        _Disc ("The star's own disc (0 = plain round glow)", Range(0, 1)) = 0
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "Queue" = "Background+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FxCommon.hlsl" // the noise

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _Corona;
                float _Disc;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half3 col = _Color.rgb * t.rgb * (t.a * _Color.a);
                if (_Corona + _Disc > 0.0)
                {
                    float2 p = i.uv * 2.0 - 1.0;
                    float r = length(p);
                    float2 dir = p / max(r, 1e-4);
                    float slow = _Time.y * 0.035;
                    if (_Corona > 0.0)
                    {
                        // Light that spreads evenly: bright at the star's edge, then a long soft fall. The streamers in it are only
                        // hinted and drift so slowly that they never flicker; strong ones read as a drawn star, not as a glow.
                        float ray = 0.6 * BbtsNoise(dir * 2.1 + slow) + 0.4 * BbtsNoise(dir * 5.3 - slow * 1.7);
                        float edge = saturate(1.0 - r);
                        float glow = (1.3 * exp(-30.0 * r * r) + 0.80 * exp(-4.6 * r)) * edge * edge * (0.88 + 0.24 * ray);
                        col = _Color.rgb * (glow * _Color.a);
                    }

                    if (_Disc > 0.0)
                    {
                        // A ball, not a spot: white-hot in the middle and in the star's own colour toward its edge, with a slow
                        // grain. The colour of the glow round it says which star it is.
                        float x = r / 0.44;
                        float mu = sqrt(saturate(1.0 - x * x));
                        float grain = 0.82 + 0.36 * BbtsNoise(p * 13.0 + slow * 2.0) * BbtsNoise(p * 29.0 - slow);
                        float disc = smoothstep(1.0, 0.90, x);
                        float hot = mu * mu * mu * mu * mu;
                        col = _Color.rgb * (disc * (0.7 + 0.9 * mu) * grain) + lerp(_Color.rgb, float3(1.0, 1.0, 1.0), 0.8) * (disc * hot * 1.9);
                        col += _Color.rgb * pow(saturate(1.0 - r), 3.2) * 0.4;
                    }
                }

                return half4(col, 1);
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP (original, unchanged) ----------------
    SubShader
    {
        // Drawn before opaque geometry (Background) and never depth-tested, so it always shows on the
        // sky; opaque terrain drawn afterwards naturally occludes it where there are hills. This avoids
        // depth-test edge cases (reversed-Z) that made the disc invisible at the far horizon.
        Tags { "Queue" = "Background+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                fixed3 col = _Color.rgb * t.rgb * (t.a * _Color.a);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
