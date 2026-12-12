// Simple lit, optionally-textured opaque shader (M27). Used by the menu backdrop, avatars, held items, ship
// preview, doors, station + structure models so they're shaded in 3D (instead of flat Unlit/Color) and can
// carry a texture. Uses a fixed key-light direction (no scene Light needed) plus an ambient floor, so it is
// robust in stripped builds. #3265: in the world the key light and floor are scaled by _Sc_ModelLight (the world's light;
// unset = 1, so the menu and the previews keep the plain studio look).
//
// DUAL-PIPELINE (URP migration): SubShader 1 is the URP port (HLSL, UniversalForward + a ShadowCaster so these
// models CAST the sun's shadows, and they RECEIVE it on the directional term); SubShader 2 is the original
// Built-in RP pass (CG, unchanged). The active pipeline picks the matching SubShader.
Shader "BlocksBeyondTheStars/LitColor"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Texture", 2D) = "white" {}
        // Per-material ambient floor (the unlit/backlit brightness). Default 0.35 keeps every existing user
        // (avatars, doors, ships, stations…) byte-identical; creatures raise it (CreatureBuilder) because their
        // dark, textured, camera-away belly/back faces otherwise sink to a black silhouette against the sky.
        _Floor ("Ambient floor", Range(0, 1)) = 0.35
        // Per-material fill light from the side opposite the fixed key. Default 0 = single key light (every
        // existing user unchanged); creatures raise it so the flank facing away from the key no longer stays
        // at the floor and reads dark. Unshadowed, so it only lifts — never darkens.
        _Fill ("Fill light", Range(0, 1)) = 0
        // #2862: per-material glow. Default 0 = no glow (every existing user unchanged). Creatures with a glow pattern
        // raise it: the texels of their coat whose ALPHA is 0 add their colour on top of the lighting, so the pattern
        // shines at night and in caves. The shader stays opaque; only the alpha's meaning is new, and only here.
        _Glow ("Glow (alpha 0 texels)", Range(0, 4)) = 0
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
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FxCommon.hlsl" // VFX overhaul (#2152): FX lights + scan wave globals
            #include "AtmosphereCommon.hlsl" // atmosphere package (#2408): models haze like the terrain (#2393), cloud shadows

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            // #2154: a hit flashes the model white. NOT a material property (creature materials are shared) — set
            // per renderer through a MaterialPropertyBlock while the flash lasts, 0 everywhere else.
            float _HitFlash;

            // #3265: the world's light on the fixed studio light (Sky.Dark.cs, per camera: 1 for previews and the menu;
            // 0 = unset, read as 1). A global, outside UnityPerMaterial (SRP Batcher, #573).
            float _Sc_ModelLight;

            // SRP Batcher (#573): every per-MATERIAL property (i.e. everything in the Properties block above)
            // must sit in this one cbuffer, and its layout must be IDENTICAL in every pass of this SubShader —
            // the ShadowCaster below repeats it verbatim. Texture/sampler handles stay outside, and so do the
            // _Sc_* globals: those are one value for the whole frame (Shader.SetGlobal*), not per material, and
            // moving them in here would make the batcher feed each material's stale copy instead.
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Floor;
                float _Fill;
                float _Glow;
            CBUFFER_END

            #include "Headlamp.hlsl" // #3229: the suit headlamps (own + other players'), with the High occupancy shadows

            struct Attributes { float4 positionOS : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 wn : TEXCOORD0; float2 uv : TEXCOORD1; float3 wp : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.wn = TransformObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wp = wp;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.wn);
                float3 L = normalize(float3(0.4, 0.7, -0.55)); // fixed key light (sun-independent, like the preview)
                float ndl = saturate(dot(N, L));
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp)) * BbtsCloudShade(i.wp); // #2394
                float fill = saturate(dot(N, normalize(float3(-0.55, 0.25, 0.5)))) * _Fill; // opposite flank, unshadowed
                float4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float3 tex = texel.rgb;
                // #3265: creatures, avatars, doors and held items lit the same day and night, in the sun and in a cave — in the
                // world the key light, floor and fill follow the world's light (moonless night ~0.12, a cave ~0.15; Sky.Dark.cs).
                // The glow pattern, the headlamps and the FX lights below stay on top, so a hostile in the dark stays visible.
                float modelLight = _Sc_ModelLight > 0.0 ? _Sc_ModelLight : 1.0;
                float3 lit = float3(1.0, 1.0, 1.0) * (_Floor + (1.1 - _Floor) * ndl * shadow + fill); // peak stays 1.1 at _Floor==0.35, _Fill==0
                if (_Sc_LookModel > 0.0)
                {
                    // In the world a model stands in the real sun — the key light comes from the sun's direction
                    // in the sun's hue, the floor takes the sky's hue from above and the ground's from below. The floor
                    // itself stays, so a creature in the shade is as readable as before.
                    float sunNdl = saturate(dot(N, normalize(_Sc_LookSunDir.xyz)));
                    float3 ambHue = lerp(_Sc_AmbGround.rgb, _Sc_AmbSky.rgb, saturate(N.y * 0.5 + 0.5)) / max(_Sc_LookSunHue.a, 1e-3);
                    float3 labLit = ambHue * (_Floor + 0.5 * _Fill) + _Sc_LookSunHue.rgb * ((1.1 - _Floor) * sunNdl * shadow);
                    // Rim light: a warm edge where the surface turns away from the eye, strongest looking toward the
                    // sun — the soft outline a furry body gets against a low sun.
                    float3 toEye = normalize(_WorldSpaceCameraPos - i.wp);
                    float rim = pow(1.0 - saturate(dot(N, toEye)), 3.0)
                              * (0.35 + 0.65 * saturate(dot(-toEye, normalize(_Sc_LookSunDir.xyz)) * 0.5 + 0.5));
                    labLit += _Sc_LookSunHue.rgb * (_Sc_Look3.w * rim * (0.4 + 0.6 * shadow));
                    // What the player holds right at the eye (the first-person hand and tool, within about a metre)
                    // keeps most of its neutral studio light: in the world's hue a drill went dark red in front of red
                    // leaves and could not be seen ("es ist keine Hand zu sehen", a player report of 2026-11-21). _Sc_Look2.w is
                    // the share of the world light it still takes.
                    float atEye = 1.0 - smoothstep(1.0, 1.6, distance(_WorldSpaceCameraPos, i.wp));
                    lit = lerp(lit, labLit, saturate(_Sc_LookModel) * lerp(1.0, saturate(_Sc_Look2.w), atEye));
                }

                float3 col = _Color.rgb * tex * (lit * modelLight);

                // #3229: the headlamps; models carry no gloss channel — a soft dielectric sheen (F0 0.04).
                col += BbtsHeadlamps(i.wp, N, normalize(_WorldSpaceCameraPos - i.wp), _Color.rgb * tex, float3(0.04, 0.04, 0.04), 0.7);

                col += BbtsFxLights(i.wp, N, _Color.rgb * tex);
                col += _Color.rgb * tex * (_Glow * (1.0 - texel.a)); // #2862: a creature's glow pattern, unlit
                col = BbtsApplyHaze(col, i.wp, 1.0); // #2393: a far creature or ship sinks into the haze like the rock behind it
                col += BbtsScanWave(i.wp);
                col = lerp(col, float3(1.6, 1.6, 1.7), saturate(_HitFlash));
                return half4(col, 1);
            }
            ENDHLSL
        }

        // Cast the sun's shadows (URP main light shadow map).
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // Same UnityPerMaterial layout as the forward pass — the SRP Batcher only accepts a shader whose
            // passes agree on it, so this repeats the block even though the shadow pass reads none of it.
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Floor;
                float _Fill;
                float _Glow;
            CBUFFER_END

            float3 _LightDirection; // set by URP while rendering the shadow map (a global, not a material property)

            struct SAttr { float4 positionOS : POSITION; float3 normal : NORMAL; };
            struct SVary { float4 positionCS : SV_POSITION; };

            SVary shadowVert(SAttr v)
            {
                SVary o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float3 wn = TransformObjectToWorldNormal(v.normal);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(wp, wn, _LightDirection));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }

            half4 shadowFrag(SVary i) : SV_Target { return 0; }
            ENDHLSL
        }

        // #1518: depth prepass (see BlockAtlas) — models must land in _CameraDepthTexture where URP draws a
        // prepass instead of copying depth (WebGL + MSAA, depth priming).
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Same UnityPerMaterial layout as the forward pass (SRP Batcher).
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Floor;
                float _Fill;
                float _Glow;
            CBUFFER_END

            struct DAttr { float4 positionOS : POSITION; };
            struct DVary { float4 positionCS : SV_POSITION; };

            DVary depthVert(DAttr v)
            {
                DVary o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 depthFrag(DVary i) : SV_Target { return 0; }
            ENDHLSL
        }

        // #4361: the same pass once more as URP's depth + normals prepass, which the indirect light needs (IndirectLight.hlsl).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On ColorMask RGBA Cull Back

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Same UnityPerMaterial layout as the forward pass (SRP Batcher).
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Floor;
                float _Fill;
                float _Glow;
            CBUFFER_END

            struct DAttr { float4 positionOS : POSITION; };
            struct DVary { float4 positionCS : SV_POSITION; };

            DVary depthVert(DAttr v)
            {
                DVary o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            #include "IndirectLight.hlsl" // #4361: the face normal for the depth + normals prepass
            half4 depthFrag(DVary i) : SV_Target { return BbtsFlatNormal(i.positionCS); }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP (original, unchanged) ----------------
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

            fixed4 _Color;
            float _Floor;
            float _Fill;
            float _Glow;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Sc_ModelLight; // #3265: the world's light on the studio light (see the URP pass; 0 = unset → 1)
            #include "Headlamp.hlsl" // #3229: the suit headlamps (unshadowed here — no SRP texture macros)

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wn : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 wp : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Fixed key light from the upper-right, toward the camera so front + top faces catch it.
                float3 N = normalize(i.wn);
                float3 L = normalize(float3(0.4, 0.7, -0.55));
                float ndl = saturate(dot(N, L));
                float fill = saturate(dot(N, normalize(float3(-0.55, 0.25, 0.5)))) * _Fill; // opposite flank, unshadowed
                fixed4 texel = tex2D(_MainTex, i.uv);
                fixed3 tex = texel.rgb;
                float modelLight = _Sc_ModelLight > 0.0 ? _Sc_ModelLight : 1.0; // #3265
                fixed3 col = _Color.rgb * tex * ((_Floor + (1.1 - _Floor) * ndl + fill) * modelLight); // peak stays 1.1 at _Floor==0.35, _Fill==0
                col += _Color.rgb * tex * (_Glow * (1.0 - texel.a)); // #2862: a creature's glow pattern, unlit

                // Headlamps (shared globals with the block shader, Headlamp.hlsl).
                col += BbtsHeadlamps(i.wp, N, normalize(_WorldSpaceCameraPos - i.wp), _Color.rgb * tex, float3(0.04, 0.04, 0.04), 0.7);

                return fixed4(col, 1);
            }
            ENDCG
        }
    }

    Fallback "Unlit/Color"
}
