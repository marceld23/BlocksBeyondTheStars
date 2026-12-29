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
        #include "FarBend.hlsl" // seen from a ship the land sinks behind the horizon; what is asked of wp stays the flat place

        TEXTURE2D(_Sc_FarMask); SAMPLER(sampler_Sc_FarMask);
        float4 _Sc_FarMaskParams; // xy = mask origin (scene blocks), z = 1 / mask size in blocks, w = on
        float4 _Sc_FarCenter;     // xz = player, y = where the streamed chunks end (m from the player), w = where the last of it ends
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

        // Where what is drawn here ends (m from the player): the land at the far view's range, a landmark not before 512 m, for it is
        // drawn that far without a far view too (LandmarkSilhouetteView.RangeWithoutFarView).
        float FarEnd(float inner)
        {
            return max(_Sc_FarCenter.w, inner < 0.0 ? 512.0 : 1.0);
        }

        // How far a point stands up into the sky: such land has clouds and mountains behind it, not haze.
        float FarHigh(float3 wp)
        {
            float3 to = wp - _WorldSpaceCameraPos;
            return smoothstep(0.012, 0.045, to.y / max(length(to), 1.0));
        }

        // Low land melts into the haze at the end of the view. What stands up against the sky would melt into a pale hole in
        // the clouds there, so it comes in grain by grain instead. A shape that stands free, on a stem or in the air, comes in as a whole
        // and later than the land: its foot, melting into the haze, would cut a pale notch into the mountains behind it. Such a shape
        // has half a block on its `inner` (FarTerrainView.ToMesh).
        void FarEdge(float3 wp, float inner, float2 pixel)
        {
            float reach = distance(wp.xz, _WorldSpaceCameraPos.xz) / FarEnd(inner);
            bool free = abs(frac(inner) - 0.5) < 0.25;
            float last = free ? smoothstep(0.84, 0.93, reach) : smoothstep(0.86, 0.99, reach);
            if (last > 0.0)
            {
                clip(1.0 - last * (free ? 1.0 : FarHigh(wp)) - frac(52.9829189 * frac(dot(floor(pixel), float2(0.06711056, 0.00583715)))) * 0.999);
            }
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // Low and Potato take the short version, as the blocks do (DesktopSwitch.hlsl).
            #pragma multi_compile_fragment _ BBTS_PLAIN_BLOCKS

            #include "AtmosphereCommon.hlsl" // atmosphere package (#2408): the shared haze + cloud shadows

            float4 _Sc_Light;
            float4 _Sc_SunDir;
            float4 _Sc_Sky;
            float4 _Sc_WaterTint; // #1758/#2415: the world's water colour (Sky.cs), read in mode 1
            float _Sc_WaterMode;  // 0 = the classic blue, 1 = tint, 2 = static rainbow bands by position
            #include "DesktopSwitch.hlsl"
            BBTS_FINE_SWITCH(float, _Sc_ScreenFx);   // 1 on Medium and High
            #include "LookSurface.hlsl" // the smooth 2D noise, the water's mirror and the sun's path on it
            #include "WaterSurface.hlsl" // the open surface of Medium and High, the same one the near water has
            #include "FloraAccent.hlsl" // the season's turn of the leaves
            #include "FarAir.hlsl" // the mist the last land shares with the ranges behind it
            float _Sc_FarSeaWater; // #2415: 1 when this world's sea is water (FarTerrainView), 0 for a lava or gas sea
            float _Sc_FarAir;      // how much air lies over the land out there (FarHaze.EdgeAir): 1 = ordinary air, 0 = thin or none

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;     // rgb = albedo, a = 1 lava (emissive), 0.5 the sea (#2415), 0 land
                float2 uv : TEXCOORD0;    // x = inner discard radius (+ 0.5 on what stands free, see FarEdge), y = 1 on trees
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float4 color : TEXCOORD2;
                float inner : TEXCOORD3;
                float leaves : TEXCOORD4;
                float2 air : TEXCOORD5;   // x = FarAir, y = FarFoot at the vertex: they change slowly, so the pixel need not work them out
            };

            // The vertex colours are the tiles' averages as authored (sRGB); the light is linear like everywhere else.
            float3 FarLinear(float3 c)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                    return c;
                #else
                    return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);
                #endif
            }

            // How much of the air's colour lies over the land between the end of the chunks and the end of the view, 0..1: it
            // starts at nothing, so the seam to the chunks does not show, grows steadily with the distance and is thicker over
            // low ground. How much of it there is follows the world's air: under a thin sky the land stays clear and only
            // its very last stretch melts into the horizon, so no coast ends in a cut. (An airless world has only that
            // last stretch, in the thin glow of its horizon, on Medium and High; elsewhere no haze at all.)
            float FarAir(float3 wp, float inner)
            {
                float range = FarEnd(inner);
                float dist = distance(wp.xz, _WorldSpaceCameraPos.xz);
                float beyond = saturate((dist - _Sc_FarCenter.y) / max(range - _Sc_FarCenter.y, 1.0));
                float thick = lerp(2.0, 0.9, saturate(_Sc_Fog.x / max(_Sc_Fog.y, 1.0)));
                float low = saturate(1.0 - (wp.y - _Sc_FogHeight.x) / 70.0);
                float air = (1.0 - exp(-beyond * thick * lerp(0.8, 1.25, low))) * _Sc_FarAir;
                return max(air, 0.95 * smoothstep(lerp(0.93, 0.80, _Sc_FarAir), 1.0, dist / range));
            }

            // How far the last land has run into the mist at the foot of the ranges behind it, 0..1; nothing where open sea lies behind it.
            // A landmark's silhouette takes it with the ground it stands on, or its foot is a pale block before that ground.
            float FarFoot(float3 wp, float inner)
            {
                float foot = 0.0;
                #ifdef BBTS_RANGE_ROWS
                    if (_Sc_RangeLook.x > 0.0 && _Sc_RangeStyle.x > 0.5)
                    {
                        float2 to = wp.xz - _WorldSpaceCameraPos.xz;
                        foot = smoothstep(0.60, 0.96, length(to) / FarEnd(inner)) * _Sc_RangeLook.x
                            * BbtsRangeStands(BbtsRangeLand(BbtsRangeTurn(to)).x * _Sc_RangeLook.y);
                    }
                #endif

                return foot;
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(BbtsBend(o.wp));
                o.wn = TransformObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.inner = v.uv.x;
                o.leaves = v.uv.y;
                o.air = float2(FarAir(o.wp, o.inner), FarFoot(o.wp, o.inner));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                FarClip(i.wp, i.inner);
                FarEdge(i.wp, i.inner, i.positionCS.xy);

                float3 albedo = i.color.rgb;
                float3 N = normalize(i.wn);
                // The vertex alpha interpolates across a shore triangle (sea vertex 0.5 → land vertex 0), so the water
                // weight ramps in over the last fifth of the slope only — a hard threshold at 0.25 painted rainbow
                // skirts halfway up every far hillside. The world kind comes from a global, not from the alpha: on a
                // lava world the alpha is the old continuous glow (lava vertex 1 → shore 0) and stays untouched.
                float seaWater = _Sc_FarSeaWater;
                float water = saturate((i.color.a - 0.35) * 8.0) * seaWater;
                float lava = i.color.a * (1.0 - seaWater);
                // #2415: the far sea follows the world's water colour (#1758) exactly like the near water
                // (BlockAtlasTransparent): mode 1 takes the tint, mode 2 lays the same static rainbow bands by
                // position — so a tinted or rainbow sea no longer ends in classic blue at the chunk ring.
                float3 waterHue = BBTS_WATER_CLASSIC;
                if (water > 0.001 && _Sc_WaterMode > 0.5)
                {
                    waterHue = _Sc_WaterTint.rgb;
                    if (_Sc_WaterMode > 1.5)
                    {
                        float hue = frac((i.wp.x + i.wp.z) / 96.0);
                        waterHue = saturate(abs(frac(hue + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
                        waterHue = lerp(float3(0.5, 0.5, 0.5), waterHue, 0.85);
                    }

                    waterHue = BbtsWaterHue(waterHue);
                }

                float3 light = (_Sc_Light.a < 0.5) ? float3(1, 1, 1) : _Sc_Light.rgb;
                float3 sunDir = normalize(_Sc_SunDir.xyz);
                float open = saturate(1.0 - water - lava);
                #ifdef BBTS_RANGE_ROWS
                // A crystal hill's steps draw dark lines on pale ground, and without air nothing pales them: far out, where a step is a
                // pixel or two high, they stood like pencil strokes. With the distance they take the light and the tone of the ground on them.
                float even = saturate(-_Sc_LookSea.w) * open * saturate(_Sc_ScreenFx) * (1.0 - abs(N.y));
                [branch] if (even > 0.0)
                {
                    even *= smoothstep(160.0, 600.0, distance(i.wp, _WorldSpaceCameraPos));
                    albedo /= lerp(1.0, 0.74, 0.85 * even); // FarPatchBuilder.RiserShade
                    N = normalize(lerp(N, float3(0.0, 1.0, 0.0), 0.75 * even));
                }
                #endif

                if (open > 0.0)
                {
                    float3 land = FarLinear(albedo) * 0.92; // the joints and hollows the blocks near the eye have
                    if (i.inner >= 0.0)
                    {
                        land = i.leaves > 0.5 ? BbtsSeasonTint(land) : land;
                        land = BbtsHoldChroma(land, _Sc_LookStyle.x * (1.0 - saturate(_Sc_LookSea.w))); // like the blocks
                        land = BbtsPaleGround(land, 1.0);
                    }

                    if (_Sc_ScreenFx > 0.5 && i.inner >= 0.0)
                    {
                        // Meadows, bare patches and darker hollows: slow changes of tone a vertex colour cannot carry.
                        float patchy = BbtsNoise2(i.wp.xz / 37.0).x * 0.6 + BbtsNoise2(i.wp.zx / 11.0 + 4.7).x * 0.4;
                        land *= lerp(1.0, 0.78 + 0.44 * patchy, 1.0 - 0.6 * smoothstep(300.0, 1200.0, distance(i.wp, _WorldSpaceCameraPos)));
                    }

                    albedo = lerp(albedo, land, open);
                }

                float cloudSun = BbtsCloudShade(i.wp); // #2394: cloud shadows reach the horizon
                float ndl = BbtsSunFacing(saturate(dot(N, sunDir))) * cloudSun;
                // Open sky everywhere out there: the block shader's sky-lit ambient + half-weight direct sun.
                float3 col = albedo * (BbtsWorldLight(light, 0.78, ndl, N) + 0.05); // Classic = light * (0.78 + 0.5 * ndl)
                if (_Sc_LookGround.x > 0.0 && i.inner >= 0.0)
                {
                    // Pale land in the sun is held below white like the blocks before it, or it would lie whiter behind them. (Crystal ground is not.)
                    col *= BbtsPaleKnee(albedo, light * (_Sc_Look.w * ndl) + _Sc_AmbSky.rgb * (0.78 * _Sc_Look.z), open * (1.0 - saturate(-_Sc_LookSea.w)));
                }
                col += BbtsNightBody(albedo) * BbtsNightFill(light, N, 1.0);
                float coal = _Sc_LookMelt2.z * _Sc_LookDay.y * open;
                if (coal > 0.001 && i.inner >= 0.0 && i.leaves < 0.5)
                {
                    // Black stone in a lava world is charcoal here as on the blocks (BbtsBlackStoneSky, with the lift of BbtsRockLift).
                    float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                    float murk = exp(-lum * lum * 400.0);
                    col += BbtsCharcoal(lum + 0.036 * murk, N.y) * (murk * coal);
                }

                // Pale land throws the sun back at the sides of its own steps; without it they stand as black lines in snow and crystal.
                col += albedo * albedo * light * (0.55 * saturate(sunDir.y) * (1.0 - abs(N.y)) * cloudSun * open * _Sc_Look.x);
                // A world whose ground is crystal shines from inside, its steps most of all, out there as near by.
                col += albedo * (saturate(-_Sc_LookSea.w) * open * lerp(1.05, 0.22, saturate(N.y)) * _Sc_Look.x);
                col += albedo * lava * (_Sc_ScreenFx > 0.5 ? 1.0 : 2.0); // lava seas glow, about as bright as the far end of the near one

                // The sea is the near water's body by the near water's own functions, so no ring shows where the chunks end.
                float3 Vw = normalize(i.wp - _WorldSpaceCameraPos);
                float eyeDist = distance(i.wp, _WorldSpaceCameraPos);
                bool mirrors = _Sc_ScreenFx > 0.5 && _Sc_Underwater.x < 0.5;
                #ifdef BBTS_SEA_SURFACE
                bool openSea = mirrors && _Sc_LookWater.x > 1.5; // has to match the near water's switch, or a ring shows where the chunks end
                #endif
                float3 wave = float3(0.0, 0.0, 0.0);
                if (water > 0.001)
                {
                    float3 sea = BbtsWaterDeep(waterHue) * (_Sc_ScreenFx > 0.5 ? 1.0 : BBTS_WATER_PLAIN)
                        * BbtsWaterLit(light, light, BbtsSunFacing(saturate(sunDir.y)) * cloudSun, 1.0);
                    if (mirrors)
                    {
                        #ifdef BBTS_SEA_SURFACE
                        [branch] if (openSea) { wave = BbtsSeaSlope(i.wp.xz, _Time.y, eyeDist, abs(Vw.y)); sea = BbtsSeaBody(sea, waterHue, 20.0) * BbtsSeaFacet(wave.xy, sunDir, abs(Vw.y), eyeDist); } else
                        #endif
                        { wave = BbtsWaterSlope(i.wp.xz, _Time.y, eyeDist, abs(Vw.y)); sea *= BbtsWaterFacet(wave.xy, sunDir); }
                    }

                    col = lerp(col, sea, water);
                }

                float haze = 0.0;
                if (_Sc_Fog.w > 0.5)
                {
                    // The shared haze (#2393/#2406); open sky out there. The sea counts the height fog half, like the near
                    // water (#2412), so the two meet at the chunk ring instead of stepping.
                    float4 hz = BbtsHaze(i.wp, 1.0, lerp(1.0, 0.5, water)); // #3271/#3272: amount + colour in one pass
                    // The land grows paler toward the horizon whatever the weather, and its last stretch melts into the air: no
                    // coast stands as a bright line there.
                    haze = max(hz.a, i.air.x);
                    float high = FarHigh(i.wp) * (1.0 - water) * _Sc_AirFar.w // keeps its own light and shade before the clouds
                        * smoothstep(_Sc_FarCenter.y, max(0.8 * _Sc_FarCenter.w, _Sc_FarCenter.y + 1.0), eyeDist); // nothing where the chunks end: the blocks do not know it
                    #ifdef BBTS_RANGE_ROWS
                    [branch] if (_Sc_RangeStyle.x > 0.5)
                    {
                        // It ends in the mist the first row of the ranges stands in. A mountain before a dark cloud is no paler than that
                        // cloud, and one that has ranges behind it no paler than they are: pale slabs looked pasted on. An island has none
                        // behind it and grows paler.
                        float3 far = BbtsRangeMist(hz.rgb, i.air.y);
                        float dim = 1.0;
                        [branch] if (high > 0.0)
                        {
                            dim = lerp(0.90, 0.80, i.air.y) * BbtsCloudBehind(Vw, dot(hz.rgb, float3(0.2126, 0.7152, 0.0722)));
                        }

                        haze = min(haze, lerp(1.0, lerp(0.78, 0.70, i.air.y), high));
                        hz.rgb = lerp(far, hz.rgb * dim, high);
                    }
                    else
                    #endif
                    {
                        haze = min(haze, lerp(1.0, 0.70, high));
                        hz.rgb *= lerp(1.0, 0.86, high);
                    }

                    col = lerp(col, hz.rgb, haze);
                    col += albedo * lava * haze; // a lava glow still reads at the edge of the view
                }
                else if (_Sc_FarBend.y > 0.0)
                {
                    // Without any haze the finished land would end in a line before the ship: from the air its last stretch melts all the same.
                    float last = 0.95 * smoothstep(0.80, 1.0, distance(i.wp.xz, _WorldSpaceCameraPos.xz) / FarEnd(i.inner));
                    [branch] if (last > 0.0) { col = lerp(col, BbtsHorizon(Vw, _Sc_FogSky.rgb), last); }
                }

                if (water > 0.001 && _Sc_Underwater.x < 0.5)
                {
                    float share = water * (1.0 - haze);
                    #ifdef BBTS_SEA_SURFACE
                    [branch] if (openSea) { col = BbtsSeaFar(col, _Sc_Sky.rgb, Vw, wave, waterHue, light, sunDir, i.wp, _Time.y, eyeDist, share, cloudSun); } else
                    #endif
                    if (mirrors)
                    {
                        // Medium and High: the far sea mirrors the sky and the clouds and carries the sun's path.
                        float3 rn = normalize(float3(-wave.x, 1.0, -wave.y));
                        float3 Rw = reflect(Vw, normalize(float3(-wave.x * 0.60, 1.0, -wave.y * 0.60)));
                        Rw.y = max(Rw.y, 0.02);
                        float facing = BbtsWaterFacing(Vw, rn, wave.z);
                        float3 skyRay = BbtsWaterSkyRay(Vw, rn, wave.z);
                        float3 mirrored = BbtsMirrorClouds(BbtsMirrorSky(skyRay, _Sc_Sky.rgb), _Sc_Sky.rgb, normalize(lerp(Rw, skyRay, 0.35)));
                        mirrored = BbtsWaterTinted(mirrored, waterHue, facing);
                        mirrored += light * (min(pow(saturate(dot(Rw, sunDir)), 220.0) * 1.5, 1.5) * (1.0 - haze));
                        col = lerp(col, mirrored, BbtsWaterMirror(facing, 0.0, eyeDist, 1.0) * share);
                        col += light * (BbtsSunPath(sunDir, Vw, wave, facing, i.wp.xz, _Time.y, eyeDist) * _Sc_LookWater.z * saturate(_Sc_LookWater.x) * share);
                    }
                    else
                    {
                        // The lower tiers: one tone of the sky by the same rule, like their near water.
                        float3 skyTone = lerp(_Sc_Sky.rgb, _Sc_SkyZenith.rgb, 0.5 * _Sc_SkyZenith.a);
                        skyTone = BbtsWaterTinted(skyTone, waterHue, saturate(-Vw.y));
                        col = lerp(col, skyTone, BbtsWaterMirror(saturate(-Vw.y) + 0.07, 0.0, eyeDist, 1.0) * share);
                    }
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
                o.positionCS = TransformWorldToHClip(BbtsBend(o.wp));
                o.inner = v.uv.x;
                return o;
            }

            half4 depthFrag(DVary i) : SV_Target
            {
                FarClip(i.wp, i.inner);
                FarEdge(i.wp, i.inner, i.positionCS.xy);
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
                o.positionCS = TransformWorldToHClip(BbtsBend(o.wp));
                o.inner = v.uv.x;
                return o;
            }

            #include "IndirectLight.hlsl" // #4361: the face normal for the depth + normals prepass
            half4 depthFrag(DVary i) : SV_Target
            {
                FarClip(i.wp, i.inner);
                FarEdge(i.wp, i.inner, i.positionCS.xy);
                return BbtsFlatNormal(i.positionCS);
            }
            ENDHLSL
        }
    }
}
