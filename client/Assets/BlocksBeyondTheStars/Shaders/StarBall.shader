// The star of the flight view as a ball (#4725; SpaceStar.cs, StarBall.cs): a quad that stands in the plane of the ball's outline and
// finds the ball's surface from the eye's ray. Whatever touches that ray before the ball is nearer than the outline's plane and
// whatever comes after it is farther, so the quad's own depth sorts planets and ships right without writing one per pixel.
// It blends only for a smooth edge and for the hand-over from the picture in the sky; it writes depth and its corners are cut away.
// BBTS_STAR_FINE: Medium and High on a desktop. A WebGL 2 tab compiles the short surface under both names.
Shader "BlocksBeyondTheStars/StarBall"
{
    // ---------------- URP ----------------
    SubShader
    {
        // After the glow (SunGlow, StarCorona) and before every body, so that it hides the glow behind it and bodies are sorted by depth.
        Tags { "Queue" = "Background+12" "RenderType" = "Opaque" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite On
        ZTest LEqual

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Stencil // like the planets: the soft distance leaves it sharp
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Replace
            }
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
            #include "StarSurface.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 wp : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = BbtsRoundBody(TransformWorldToHClip(o.wp), _Sc_StarBall.xyz, _Sc_StarForm.y);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos - _Sc_StarBall.xyz;
                float3 ray = normalize(i.wp - _WorldSpaceCameraPos);
                float3 beside = eye - ray * dot(eye, ray);               // the ray's nearest point to the middle
                float x = length(beside) / _Sc_StarBall.w;               // 0 in the middle, 1 at the outline
                float soft = fwidth(x);
                float alpha = saturate((1.0 - x) / max(soft, 1e-5) + 0.5) * _Sc_StarSeen.x;
                clip(alpha - 0.004);
                float mu = sqrt(saturate(1.0 - x * x));
                float3 n = beside / _Sc_StarBall.w - ray * mu;
                return half4(StarLightAt(n, mu), alpha);
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP: a plain disc in the star's colour ----------------
    SubShader
    {
        Tags { "Queue" = "Background+12" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Sc_StarBall;
            float4 _Sc_StarHue;

            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.wp = mul(unity_ObjectToWorld, vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos - _Sc_StarBall.xyz;
                float3 ray = normalize(i.wp - _WorldSpaceCameraPos);
                float x = length(eye - ray * dot(eye, ray)) / _Sc_StarBall.w;
                clip(1.0 - x);
                return fixed4(exp2(_Sc_StarHue.xyz) * (0.45 + 0.55 * sqrt(saturate(1.0 - x * x))), 1);
            }
            ENDCG
        }
    }
}
