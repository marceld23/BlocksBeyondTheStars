// Alpha-blended, textured, vertex-coloured particle shader for code-driven ParticleSystems that need opaque-ish
// bits rather than additive glow: mining debris/dust, weather rain/snow/ash, smoke. Sibling of
// BlocksBeyondTheStars/Particle (which is additive). SrcAlpha/OneMinusSrcAlpha, ZWrite Off, Cull Off, Transparent
// queue. Dual-pipeline (URP + Built-in RP); the default ParticleSystem vertex streams feed it directly.
// With _Glow on, a card is not a picture but a ball of lit air around a light source (GlowHalos.cs): 1 = laid over the picture,
// 2 = added to it, with the blend that goes with that (its colour is multiplied by its cover already).
Shader "BlocksBeyondTheStars/ParticleAlpha"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Glow ("Lit air around a light source", Float) = 0
        [HideInInspector] _KeepSharp ("Stencil bits written", Float) = 64
        [HideInInspector] _SrcBlend ("Source blend", Float) = 5
        [HideInInspector] _DstBlend ("Destination blend", Float) = 10
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend [_SrcBlend] [_DstBlend] // SrcAlpha OneMinusSrcAlpha; the glows that are added: One OneMinusSrcAlpha

        Pass
        {
            // #3462: stencil bit 64 = "keep sharp" — the soft distance's composite (DistanceSoft.shader) reads its depth from
            // the opaque scene, so a particle or label in front of far hills would be blurred with them; marked, it is not.
            // A material that draws no shape of its own (the glows) sets the mask to 0: its whole square would be marked.
            Stencil
            {
                Ref 64
                WriteMask [_KeepSharp]
                Comp Always
                Pass Replace
            }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl" // #2403 soft particles
            #include "AtmosphereCommon.hlsl" // atmosphere package (#2408): far dust and smoke sink into the haze (#2393)

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            #include "DesktopSwitch.hlsl"
            BBTS_DESKTOP_SWITCH(float, _Sc_ScreenFx);   // 1 when the depth texture exists (Medium+): soft particles (#2403)
            BBTS_DESKTOP_SWITCH(float, _Sc_SoftParticles); // the player's switch (0/1)

            // SRP Batcher (#573): per-MATERIAL properties in UnityPerMaterial (texture handles stay outside).
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Glow;
            CBUFFER_END

            // A glow's card: all four corners lie in the middle of the ball, uv.xy says which corner it is, uv.z = the ball's
            // radius in metres, uv.w = how strong the point of light in its middle is (0..1).
            struct Attributes { float4 positionOS : POSITION; float4 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float4 haze : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float4 away : TEXCOORD3;  // glow: from the eye to the card (m), a = the point of light in the middle
                float4 ball : TEXCOORD4;  // glow: from the eye to the middle of the ball (m), a = 1 / its radius
            };

            // Where a corner of a glow's card stands: a square across the view of whichever camera draws, just wide enough for the
            // ball. It stands before the ball and not in its middle, or the ground there would hide the lower half of it.
            float3 BbtsGlowCorner(float3 middle, float2 corner, float radius)
            {
                float3 toBall = middle - _WorldSpaceCameraPos;
                float dist = max(length(toBall), 1e-3);
                float3 dir = toBall / dist;
                float3 side = UNITY_MATRIX_V[0].xyz;
                side = normalize(side - dir * dot(side, dir) + float3(1e-5, 0.0, 0.0));
                float3 up = cross(dir, side);
                float before = dist - min(radius, dist * 0.5);
                float size = before * radius / sqrt(max(dist * dist - radius * radius, 0.2 * dist * dist));
                return _WorldSpaceCameraPos + dir * before + (side * (corner.x * 2.0 - 1.0) + up * (corner.y * 2.0 - 1.0)) * size;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 middle = TransformObjectToWorld(v.positionOS.xyz);
                float3 wp = _Glow > 0.5 ? BbtsGlowCorner(middle, v.uv.xy, v.uv.z) : middle;
                o.positionCS = TransformWorldToHClip(wp);
                o.uv = TRANSFORM_TEX(v.uv.xy, _MainTex);
                o.color = v.color;
                o.haze = BbtsHaze(middle, 1.0, 1.0); // per vertex: tiny particle, flat haze (#3271: amount + colour in one pass)
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.away = float4(wp - _WorldSpaceCameraPos, v.uv.w);
                o.ball = float4(middle - _WorldSpaceCameraPos, 1.0 / max(v.uv.z, 1e-3));
                return o;
            }

            // The light a ball of air sends to the eye, summed up along the look from where it enters the ball to where it leaves
            // it or meets something solid. That is why a glow lies around a stem, stops at a trunk before it and runs out over
            // the ground, where a flat card would be cut off in a line. Everything is measured in radii of the ball.
            // `sceneEye` = the depth of the solid scene at this pixel.
            half4 BbtsGlowBall(Varyings i, float sceneEye)
            {
                float3 ray = normalize(i.away.xyz);
                float inv = i.ball.w;
                float along = dot(i.ball.xyz, ray);
                float3 off = i.ball.xyz - ray * along;
                float h2 = dot(off, off) * inv * inv;          // how far the look passes the middle
                float edge = saturate(1.0 - h2);
                float through = sqrt(edge);                    // half the way through the ball
                float seen = sceneEye / max(dot(ray, -UNITY_MATRIX_V[2].xyz), 0.05);
                float behind = (seen - along) * inv;           // the solid scene, counted from the middle

                // Light falls off with the square of the way; along a straight look that sums up to an arc. Close by the plant itself
                // is what shines, and the air before it must not hide its form: there the glow is even and thin. From far away
                // the plant is a few pixels, and the glow gathers to a point.
                float distant = saturate((length(i.ball.xyz) - 10.0) / 50.0);
                float soft = lerp(0.30, 0.10, distant);
                float core = rsqrt(h2 + soft * soft);
                float front = atan(through * core);
                float back = atan(clamp(behind, -through, through) * core);
                // The plant itself stands in the middle and would cut its own glow in two: what lies just before it lets light by.
                back = lerp(back, front, 0.35 * smoothstep(-1.0, 0.0, behind));
                float lit = (front + back) * core * edge;
                float strength = i.color.a * (1.0 - i.haze.a * i.haze.a);
                float cover;
                bool added = _Glow > 1.5;
                if (added)
                {
                    // Lit air alone, and gone well before the rim. The light on the ground and the rock around is the block shader's:
                    // a pool of colour here lay over their own colours like milk, in the outline of every block it met.
                    cover = 1.0 - exp(-strength * lerp(0.016, 0.024, distant) * lit * edge);
                }
                else
                {
                    // The pool of light on whatever lies in the ball: the ground, a wall, the leaves beside it.
                    float3 there = ray * seen - i.ball.xyz;
                    float pool = saturate(1.0 - sqrt(dot(there, there)) * inv);
                    cover = 1.0 - exp(-strength * (lerp(0.012, 0.024, distant) * lit + 0.28 * pool * pool));
                }

                // Deep in colour in the wide, paler only close around the source, and nearly white in it.
                float top = max(i.color.r, max(i.color.g, i.color.b));
                float pale = saturate(lit * 0.06);
                float3 air = lerp(i.color.rgb, i.color.rgb * 0.45 + top * 0.55, 0.6 * pale * pale);
                float heart = i.away.w * exp(-h2 * 278.0) * smoothstep(-0.35, -0.20, behind) * (1.0 - i.haze.a * i.haze.a);
                float3 source = (i.color.rgb / max(top, 1e-3) * 0.40 + 0.60) * 1.9;
                if (added)
                {
                    // What lies behind stays, and the light comes on top of it. Only a trace is taken away, or many glows behind each other
                    // would add up to white; in its hue the light still shows on snow, which has room left above it before the tone curve.
                    return half4(air * cover + source * heart, saturate(0.15 * cover + 0.6 * heart));
                }

                float alpha = 1.0 - (1.0 - cover) * (1.0 - heart);
                float3 col = (air * (cover * (1.0 - heart)) + source * heart) / max(alpha, 1e-4);
                return half4(col, alpha);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float3 col = lerp(i.color.rgb * t.rgb, i.haze.rgb, i.haze.a); // alpha-blended: tints toward the haze like a surface
                float alpha = i.color.a * t.a;
                // #2403: soft particles — fade out within half a metre of the surface behind, so dust, mist and smoke never
                // cut a hard line into the ground. Needs the depth texture (Medium+); a no-op on Potato/Low.
                if (_Sc_ScreenFx > 0.5 && _Sc_SoftParticles > 0.5)
                {
                    float2 suv = i.screenPos.xy / i.screenPos.w;
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    if (_Glow > 0.5)
                    {
                        return BbtsGlowBall(i, sceneEye);
                    }

                    float fragEye = i.screenPos.w;
                    alpha *= saturate((sceneEye - fragEye) / 0.5);
                }
                else if (_Glow > 0.5)
                {
                    return half4(0.0, 0.0, 0.0, 0.0); // no depth to end the glow at: better none than a square
                }

                if (_Sc_AtmoDebug > 3.5 && _Sc_AtmoDebug < 4.5)
                {
                    return half4(1, 0, 1, 1); // capture diagnostics: every alpha particle solid magenta
                }

                return half4(col, alpha);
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

            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                return fixed4(i.color.rgb * t.rgb, i.color.a * t.a);
            }
            ENDCG
        }
    }

    Fallback Off
}
