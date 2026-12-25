// Night-aurora curtain (AuroraView): a soft, additive, vertically-hanging light curtain with waving vertical
// ray-streaks and a top/bottom fade, instead of the old hard-edged flat cloud quads. Additive (Blend One One)
// so it only glows; ZTest LEqual so terrain occludes it; ZWrite Off. Colour + overall brightness come from
// _Color (AuroraView shifts the hue green→teal→violet and fades it with night). From Medium on (_Sc_ScreenFx) the curtain
// gains two finer layers of rays, a sharp bright lower hem and a long fade upward that shifts in hue; below it stays the
// simple curtain. Dual-pipeline (URP + Built-in).
Shader "BlocksBeyondTheStars/Aurora"
{
    Properties
    {
        _Color ("Color", Color) = (0.25, 1, 0.55, 1)
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend One One // additive glow

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // SRP Batcher (#573): per-MATERIAL properties in UnityPerMaterial.
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END

            #include "DesktopSwitch.hlsl"
            BBTS_DESKTOP_SWITCH(float, _Sc_ScreenFx); // 1 from Medium on

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            // One layer of rays: `count` / 2 pi rays over the curtain's width, their brightness wandering along it, so neither the
            // spacing nor the strength of the rays repeats.
            float Rays(float x, float count, float speed, float sharp, float t)
            {
                float bend = sin(x * 5.0 + t * 0.31) * 2.4 + sin(x * 11.0 - t * 0.23) * 1.1;
                float ray = saturate(0.5 + 0.5 * sin(x * count + bend * count * 0.03 + t * speed));
                float strength = 0.55 + 0.45 * sin(x * count * 0.13 + t * speed * 0.4);
                return pow(ray, sharp) * strength;
            }

            // The rich curtain: a folded lower hem, sharp and bright, and rays that rise from it and lose themselves far above,
            // the tall ones further than the short ones. The hue drifts from the hem's own green through blue to violet.
            float3 Curtain(float2 uv, float t)
            {
                float hem = 0.10 + sin(uv.x * 6.0 + t * 0.7) * 0.035 + sin(uv.x * 17.0 - t * 0.5) * 0.014;
                float up = (uv.y - hem) / (1.0 - hem); // 0 at the hem … 1 at the top
                float fine = Rays(uv.x, 250.0, 1.1, 2.0, t);
                float finest = Rays(uv.x + 0.37, 700.0, -1.7, 3.0, t);
                float broad = 0.55 + 0.45 * sin(uv.x * 42.0 + sin(uv.x * 8.0 + t * 0.5) * 2.2 + t * 0.6);
                float rays = 0.30 + 0.70 * broad * broad + 0.55 * fine + 0.35 * finest;

                float above = smoothstep(0.0, 0.018, up);
                float reach = lerp(5.5, 2.6, saturate(broad * 0.6 + fine * 0.4));
                float height = saturate(up);
                float body = above * exp(-reach * height) * (1.0 - smoothstep(0.70, 1.0, height));
                float edge = above * exp(-26.0 * height);

                float3 high = float3(_Color.b * 0.55 + _Color.g * 0.35, _Color.g * 0.25, _Color.g * 0.95);
                float3 hue = lerp(_Color.rgb, high, smoothstep(0.08, 0.75, height));
                return hue * (body * rays * 0.95) + lerp(_Color.rgb, float3(1.0, 1.0, 1.0), 0.25) * (edge * (0.55 + 0.45 * fine));
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Sc_ScreenFx > 0.5)
                {
                    float side = smoothstep(0.0, 0.16, i.uv.x) * (1.0 - smoothstep(0.84, 1.0, i.uv.x));
                    return half4(max(Curtain(i.uv, _Time.y), 0.0) * (side * _Color.a), 1.0);
                }

                float t = _Time.y;
                float2 uv = i.uv;

                // Gentle horizontal undulation of the whole curtain.
                float yy = uv.y + sin(uv.x * 6.0 + t * 0.7) * 0.04 + sin(uv.x * 13.0 - t * 0.4) * 0.02;

                // Hangs from the top: bright through the upper-middle, soft-faded at the very top + trailing off
                // toward the bottom — no hard edges.
                float vGrad = smoothstep(0.0, 0.35, yy) * (1.0 - smoothstep(0.55, 1.0, yy));

                // Vertical ray streaks that wave sideways over time (the classic curtain "folds").
                float rayPhase = uv.x * 42.0 + sin(uv.x * 8.0 + t * 0.5) * 2.2 + t * 0.6;
                float rays = pow(saturate(0.55 + 0.45 * sin(rayPhase)), 1.6);

                // Soft side fade so the curtain ends don't cut off hard.
                float sideFade = smoothstep(0.0, 0.12, uv.x) * (1.0 - smoothstep(0.88, 1.0, uv.x));

                float a = saturate(vGrad) * rays * sideFade * _Color.a;
                return half4(_Color.rgb * a, 1.0);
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
        ZTest LEqual
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv;
                float yy = uv.y + sin(uv.x * 6.0 + t * 0.7) * 0.04 + sin(uv.x * 13.0 - t * 0.4) * 0.02;
                float vGrad = smoothstep(0.0, 0.35, yy) * (1.0 - smoothstep(0.55, 1.0, yy));
                float rayPhase = uv.x * 42.0 + sin(uv.x * 8.0 + t * 0.5) * 2.2 + t * 0.6;
                float rays = pow(saturate(0.55 + 0.45 * sin(rayPhase)), 1.6);
                float sideFade = smoothstep(0.0, 0.12, uv.x) * (1.0 - smoothstep(0.88, 1.0, uv.x));
                float a = saturate(vGrad) * rays * sideFade * _Color.a;
                return fixed4(_Color.rgb * a, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
