// The glow around the star's ball and the arcs of gas that stand on its edge (#4725; StarBall.cs). Additive and drawn before every
// body, like the picture in the sky it takes over from: a planet in front of the star is never glowed over. One behind it is not
// veiled either. Its width grows far less than the ball does, so the picture never fills with light.
Shader "BlocksBeyondTheStars/StarCorona"
{
    // ---------------- URP ----------------
    SubShader
    {
        Tags { "Queue" = "Background+11" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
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
            #pragma multi_compile_local_fragment _ BBTS_STAR_FINE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(SHADER_API_GLES3)
            #undef BBTS_STAR_FINE
            #endif
            #include "FxCommon.hlsl"
            #include "OrbitBody.hlsl"

            #define BBTS_STAR_ARCS 5

            float4 _Sc_StarBall;
            float4 _Sc_StarHue;
            float4 _Sc_StarSeen;
            float4 _Sc_StarForm;
            float4 _Sc_StarGlow;                     // x the glow's edge in outline radii, y its strength, z a slow breath, w its drift
            float4 _Sc_StarArc[BBTS_STAR_ARCS * 2];  // each: xy its foot, zw and xy the way back to its own frame; z strength, w seed

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.p = (v.uv * 2.0 - 1.0) * _Sc_StarGlow.x; // the outline's radius is 1
                o.positionCS = BbtsRoundBody(TransformObjectToHClip(v.positionOS.xyz), _Sc_StarBall.xyz, _Sc_StarForm.y);
                return o;
            }

            #if defined(BBTS_STAR_FINE)
            // Loops of gas over the edge: a thin bright bow with threads running along it and a faint veil under it.
            float StarArcs(float2 p)
            {
                float sum = 0.0;
                [loop]
                for (int k = 0; k < BBTS_STAR_ARCS; k++)
                {
                    float4 a = _Sc_StarArc[k * 2];
                    float4 b = _Sc_StarArc[k * 2 + 1];
                    float2 off = p - a.xy;
                    float2 u = float2(dot(off, a.zw), dot(off, b.xy)); // x up, y along the surface; the bow is the circle of radius 1
                    float r = length(u);
                    if (b.z <= 0.0 || r > 1.5 || u.x < -0.4)
                    {
                        continue;
                    }

                    float threads = BbtsNoise(float2(u.y * 2.6 + b.w, r * 9.0 - _Sc_StarGlow.w * 5.0));
                    float wide = 0.13 + 0.10 * threads;
                    float line_ = (r - 0.92 - 0.10 * threads) / wide;
                    float bow = exp(-line_ * line_) * (0.7 + 0.9 * threads) + 0.20 * saturate(1.0 - r) * threads + 0.16 * exp(-9.0 * (r - 0.92) * (r - 0.92));
                    sum += bow * b.z * smoothstep(-0.4, 0.0, u.x);
                }

                return sum;
            }
            #endif

            half4 frag(Varyings i) : SV_Target
            {
                float rho = length(i.p);
                if (rho < 0.97 && _Sc_StarSeen.x >= 1.0)
                {
                    return half4(0.0, 0.0, 0.0, 1.0); // the ball covers it
                }

                // The course of the picture's glow, laid from the edge of the ball to the edge of the glow; far away it is the same.
                float r = rho < 1.0 ? rho * 0.0917 : 0.0917 + 0.9083 * saturate((rho - 1.0) / max(_Sc_StarGlow.x - 1.0, 0.01));
                float edge = saturate(1.0 - r);
                float glow = (1.3 * exp(-30.0 * r * r) + 0.80 * exp(-4.6 * r)) * edge * edge;
                float3 hue = exp2(_Sc_StarHue.xyz);
                float3 col;
                #if defined(BBTS_STAR_FINE)
                    // Streamers: bright and dark rays that drift slowly round and outward.
                    float2 dir = i.p / max(rho, 1e-4);
                    float slow = _Sc_StarGlow.w;
                    float ray = 0.6 * BbtsNoise(dir * 2.1 + slow) + 0.4 * BbtsNoise(dir * (5.3 + 3.0 * _Sc_StarSeen.y) - slow * 1.7 - r * 2.0 * _Sc_StarSeen.y);
                    glow *= 0.88 + 0.24 * ray + (ray - 0.5) * 1.1 * _Sc_StarSeen.y * smoothstep(0.09, 0.30, r);
                    col = hue * (glow * _Sc_StarGlow.y * _Sc_StarGlow.z);
                    col += exp2(_Sc_StarHue.xyz * 0.75) * (StarArcs(i.p) * 1.1);
                #else
                    col = hue * (glow * _Sc_StarGlow.y * _Sc_StarGlow.z);
                #endif
                return half4(max(col, 0.0) * _Sc_StarSeen.x, 1.0);
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP: the plain glow ----------------
    SubShader
    {
        Tags { "Queue" = "Background+11" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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

            float4 _Sc_StarHue;
            float4 _Sc_StarSeen;
            float4 _Sc_StarGlow;

            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = (v.texcoord.xy * 2.0 - 1.0) * _Sc_StarGlow.x;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float r = 0.0917 + 0.9083 * saturate((length(i.p) - 1.0) / max(_Sc_StarGlow.x - 1.0, 0.01));
                float edge = saturate(1.0 - r);
                float glow = (1.3 * exp(-30.0 * r * r) + 0.80 * exp(-4.6 * r)) * edge * edge;
                return fixed4(exp2(_Sc_StarHue.xyz) * (glow * _Sc_StarGlow.y * _Sc_StarSeen.x), 1);
            }
            ENDCG
        }
    }
}
