// Far terrain (#1820): the low-resolution horizon beyond the streamed chunks. Vertex-coloured, lit by the same Sky
// globals as the block atlas (_Sc_Light, _Sc_SunDir, _Sc_Sky) and hazed by the same _Sc_Fog, so the far view blends
// into the real terrain. Two discards keep it out of the way:
//   * the column mask (_Sc_FarMask, one texel per chunk column around the player): a column where a real chunk holding
//     the surface is drawn never shows far terrain on top of it;
//   * the level's inner radius (TEXCOORD0.x, blocks from _Sc_FarCenter): the coarse level stays out of the near disc.
// #3497: the same shader draws a landmark's far silhouette (TEXCOORD0.x < 0). A tower stands far above the chunk that
// holds the surface, so the column mask would hide all of it; instead it is cut away in a sphere around the player
// (_Sc_LandmarkClip), where the landmark's real blocks are streamed and drawn.
// No Properties block (only globals), so the SRP Batcher needs no UnityPerMaterial cbuffer here.
Shader "BlocksBeyondTheStars/FarTerrain"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_Sc_FarMask); SAMPLER(sampler_Sc_FarMask);
        float4 _Sc_FarMaskParams; // xy = mask origin (scene blocks), z = 1 / mask size in blocks, w = on
        float4 _Sc_FarCenter;     // xyz = player, w = far-view range
        float4 _Sc_LandmarkClip;  // #3497: xyz = player, w = the radius inside which a landmark's real blocks are drawn

        // Discards far-terrain fragments that real chunks or the finer level cover.
        void FarClip(float3 wp, float inner)
        {
            if (inner < 0.0)
            {
                float3 away = wp - _Sc_LandmarkClip.xyz; // #3497: a landmark's silhouette — a sphere, never the mask
                clip(dot(away, away) - _Sc_LandmarkClip.w * _Sc_LandmarkClip.w);
                return;
            }

            if (_Sc_FarMaskParams.w > 0.5)
            {
                float2 uv = (wp.xz - _Sc_FarMaskParams.xy) * _Sc_FarMaskParams.z;
                if (uv.x > 0.0 && uv.x < 1.0 && uv.y > 0.0 && uv.y < 1.0)
                {
                    float covered = SAMPLE_TEXTURE2D_LOD(_Sc_FarMask, sampler_Sc_FarMask, uv, 0).r;
                    clip(0.5 - covered);
                }
            }

            if (inner > 0.0)
            {
                float2 d = wp.xz - _Sc_FarCenter.xz;
                clip(dot(d, d) - inner * inner);
            }
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "AtmosphereCommon.hlsl" // atmosphere package (#2408): the shared haze + cloud shadows

            float4 _Sc_Light;
            float4 _Sc_SunDir;
            float4 _Sc_Sky;
            float4 _Sc_WaterTint; // #1758/#2415: the world's water colour (Sky.cs), read in mode 1
            float _Sc_WaterMode;  // 0 = the classic blue, 1 = tint, 2 = static rainbow bands by position
            float _Sc_FarSeaWater; // #2415: 1 when this world's sea is water (FarTerrainView), 0 for a lava or gas sea

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;     // rgb = albedo, a = 1 lava (emissive), 0.5 the sea (#2415), 0 land
                float2 uv : TEXCOORD0;    // x = inner discard radius, y = level
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float4 color : TEXCOORD2;
                float inner : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.wp);
                o.wn = TransformObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.inner = v.uv.x;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                FarClip(i.wp, i.inner);

                float3 albedo = i.color.rgb;
                // The vertex alpha interpolates across a shore triangle (sea vertex 0.5 → land vertex 0), so the water
                // weight ramps in over the last fifth of the slope only — a hard threshold at 0.25 painted rainbow
                // skirts halfway up every far hillside. The world kind comes from a global, not from the alpha: on a
                // lava world the alpha is the old continuous glow (lava vertex 1 → shore 0) and stays untouched.
                float seaWater = _Sc_FarSeaWater;
                float water = saturate((i.color.a - 0.35) * 8.0) * seaWater;
                float lava = i.color.a * (1.0 - seaWater);
                // #2415: the far sea follows the world's water colour (#1758) exactly like the near water
                // (BlockAtlasTransparent): mode 1 recolours by luminance, mode 2 lays the same static rainbow bands by
                // position — so a tinted or rainbow sea no longer ends in classic blue at the chunk ring.
                if (water > 0.001 && _Sc_WaterMode > 0.5)
                {
                    float wlum = dot(albedo, float3(0.299, 0.587, 0.114));
                    float3 wtint = _Sc_WaterTint.rgb;
                    if (_Sc_WaterMode > 1.5)
                    {
                        float hue = frac((i.wp.x + i.wp.z) / 96.0);
                        wtint = saturate(abs(frac(hue + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
                        wtint = lerp(float3(0.5, 0.5, 0.5), wtint, 0.85);
                    }
                    albedo = lerp(albedo, wlum * wtint * 2.2, 0.85 * water);
                }

                float3 light = (_Sc_Light.a < 0.5) ? float3(1, 1, 1) : _Sc_Light.rgb;
                float3 N = normalize(i.wn);
                float ndl = saturate(dot(N, normalize(_Sc_SunDir.xyz))) * BbtsCloudShade(i.wp); // #2394: cloud shadows reach the horizon
                // Open sky everywhere out there: the block shader's sky-lit ambient + half-weight direct sun.
                float3 col = albedo * (BbtsWorldLight(light, 0.78, ndl, N) + 0.05); // Classic = light * (0.78 + 0.5 * ndl)
                float nightFloor = saturate(0.6 - dot(light, float3(0.299, 0.587, 0.114)));
                col += albedo * float3(0.10, 0.13, 0.20) * nightFloor;
                col += albedo * lava * 2.0; // lava seas glow

                if (_Sc_Fog.w > 0.5)
                {
                    // The shared haze (#2393/#2406); open sky out there. The sea counts the height fog half, like the near
                    // water (#2412), so the two meet at the chunk ring instead of stepping.
                    float4 hz = BbtsHaze(i.wp, 1.0, lerp(1.0, 0.5, water)); // #3271/#3272: amount + colour in one pass
                    float haze = hz.a;
                    col = lerp(col, hz.rgb, haze);
                    col += albedo * lava * haze; // a lava glow still reads at the edge of the view
                }

                return half4(col, 1);
            }
            ENDHLSL
        }

        // Depth prepass (URP schedules one on WebGL with MSAA, and for depth priming): the same discards, so the depth
        // texture never holds far terrain where real chunks stand.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag

            struct DAttr { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct DVary { float4 positionCS : SV_POSITION; float3 wp : TEXCOORD0; float inner : TEXCOORD1; };

            DVary depthVert(DAttr v)
            {
                DVary o;
                o.wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.wp);
                o.inner = v.uv.x;
                return o;
            }

            half4 depthFrag(DVary i) : SV_Target
            {
                FarClip(i.wp, i.inner);
                return 0;
            }
            ENDHLSL
        }

        // #4361: the same pass once more as URP's depth + normals prepass, which the indirect light needs (IndirectLight.hlsl).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On ColorMask RGBA

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag

            struct DAttr { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct DVary { float4 positionCS : SV_POSITION; float3 wp : TEXCOORD0; float inner : TEXCOORD1; };

            DVary depthVert(DAttr v)
            {
                DVary o;
                o.wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.wp);
                o.inner = v.uv.x;
                return o;
            }

            #include "IndirectLight.hlsl" // #4361: the face normal for the depth + normals prepass
            half4 depthFrag(DVary i) : SV_Target
            {
                FarClip(i.wp, i.inner);
                return BbtsFlatNormal(i.positionCS);
            }
            ENDHLSL
        }
    }
}
