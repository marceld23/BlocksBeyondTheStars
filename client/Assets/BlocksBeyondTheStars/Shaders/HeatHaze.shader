// Heat-haze shimmer (HeatShimmer): a full-screen, camera-parented quad that lays the opaque scene with a faint animated
// UV warp over the frame — the air boiling over hot worlds. It is laid OVER the frame and never replaces it: the opaque
// copy has half the frame's resolution, and drawn in full it made every hot world look out of focus. Distortion fades IN with distance (sampled from the
// depth texture) so only the far field shimmers, never the player's hands/feet. Amount is driven by the global
// _HeatAmp (HeatShimmer.cs sets it from the air temperature) and the quad is disabled when there is no heat, so
// this writes nothing on normal worlds. URP only (samples _CameraOpaqueTexture/_CameraDepthTexture, both of which
// the project's URP asset provides); the Built-in fallback is a no-op so the shader never breaks that path.
Shader "BlocksBeyondTheStars/HeatHaze"
{
    Properties { }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, Zero One // only the trembling patches: the frame itself stays sharp

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _HeatAmp;  // 0 = none .. 1 = full (global, set by HeatShimmer.cs)
            float4 _Sc_Fog;  // shared distance-haze global (x = fog start, y = fog end) — set by Sky.cs
            #include "DesktopSwitch.hlsl"
            BBTS_DESKTOP_SWITCH(float, _Sc_ScreenFx); // 1 when the depth + opaque textures exist (Medium+), 0 on Potato/Low (#2391)

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // #2391: without the opaque + depth copies (Potato/Low) there is nothing to re-draw the frame from —
                // discard keeps the frame as rendered instead of replacing it with an unbound texture.
                if (_Sc_ScreenFx < 0.5)
                {
                    discard;
                }

                float2 uv = i.screenPos.xy / i.screenPos.w;

                // Distance fade from scene depth — near surfaces stay rock-steady, the far field boils. Tied to
                // the world's actual fog distance (not a fixed metre count) so the shimmer always peaks where the
                // terrain is still visible, at any render-distance setting — beyond the fog wall there's nothing
                // to shimmer. Falls back to a sane range if the fog global isn't set.
                float raw = SampleSceneDepth(uv);
                float eye = LinearEyeDepth(raw, _ZBufferParams);
                float rampEnd = max(60.0, _Sc_Fog.x); // fog start ≈ where haze begins to swallow the scene
                float distFade = smoothstep(10.0, rampEnd, eye);

                float amount = _HeatAmp * distFade;
                if (amount <= 0.01)
                {
                    discard; // untouched
                }

                // Fine ripples that rise, in drifting patches. They are sized in pixels of a 1080-line picture and stay under
                // three of them: a warp of the frame's own size (it was 23 pixels once, in waves of 170) bends towers and
                // the horizon like rubber instead of letting the air over them tremble.
                float t = _Time.y;
                float patchy = 0.55 + 0.45 * sin(uv.x * 17.0 + 2.0 * sin(uv.y * 9.0 - t * 0.8) + t * 0.6);
                float2 off;
                off.x = sin(uv.y * 190.0 - t * 7.0) * 0.6
                      + sin(uv.y * 310.0 - t * 9.0 + uv.x * 40.0) * 0.4;
                off.y = sin(uv.x * 160.0 + t * 2.6) * 0.35
                      + sin(uv.y * 240.0 - t * 8.0) * 0.35;

                float2 uvd = uv + off * (amount * patchy * 2.6 * (_ScreenParams.y / 1080.0)) / _ScreenParams.xy;
                // Something near must not smear into the trembling distance beside it.
                if (LinearEyeDepth(SampleSceneDepth(uvd), _ZBufferParams) < eye * 0.7)
                {
                    discard;
                }

                return half4(SampleSceneColor(uvd), 0.75 * saturate(amount * patchy * 1.4));
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP (no-op fallback; the OnRenderImage PostFx path owns Built-in) ----------------
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend Zero One // keep the framebuffer as-is

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; };

            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); return o; }
            fixed4 frag(v2f i) : SV_Target { return fixed4(0, 0, 0, 0); }
            ENDCG
        }
    }

    Fallback Off
}
