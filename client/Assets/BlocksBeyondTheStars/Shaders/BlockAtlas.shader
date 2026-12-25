// Lit + reflective opaque shader for the block atlas (M27 renderer). Samples the atlas, shades each
// face by the real sun direction (normal . sun) in the per-system sun colour, and adds per-block
// specular highlights + a cheap grazing-angle environment reflection. Three globals, set by Sky:
//   _Sc_Light  = system sun colour x day brightness x weather dim (a>0.5 marks it as set)
//   _Sc_SunDir = world-space direction TO the sun
//   _Sc_Sky    = current sky colour (sampled for environment reflections)
// Per-block material comes from the vertex colour: r=gloss, g=metal, b=per-face AO.
//
// DUAL-PIPELINE (URP migration): SubShader 1 is the URP port (HLSL, UniversalForward), SubShader 2 is the
// original Built-in RP pass (CG, unchanged). The active pipeline picks the matching SubShader, so the project
// renders identically in Built-in today and gains URP when the pipeline asset is assigned. The fragment maths
// is identical in both — both bypass the engine's light passes and read the same _Sc_* globals.
Shader "BlocksBeyondTheStars/BlockAtlas"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _NormalTex ("Normal", 2D) = "bump" {}
        _HeightTex ("Height", 2D) = "white" {}
        _LeafCutoff ("Leaf alpha cutoff", Range(0,1)) = 0.5
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Back
        ZWrite On

        // Staged crowns: how the closed far cube gives way to the near cluster, the same in the forward and the depth passes.
        // `look4` = _Sc_Look4 (x = the clusters' range, y = the cross-fade's width), `dist` = metres from the eye. A cluster has
        // gaps, so if both changed over in the same metres, a crown there was a raster of dots with the land shining through.
        // While the cluster dithers in, the cube stays whole behind it, as its dark core; it goes one cross-fade further in.
        HLSLINCLUDE
            // 0 = the cube is whole … 1 = gone.
            float BbtsCrownCoreGone(float4 look4, float dist)
            {
                return saturate((look4.x - look4.y - dist) / max(look4.y, 0.01));
            }

            // How many metres deeper the cube stands in the depth buffer (not on the screen): 0 beyond the clusters' range.
            float BbtsCrownCoreDepth(float4 look4, float dist)
            {
                return saturate(2.0 * (look4.x - dist) + 1.0) * (0.6 + 0.8 * BbtsCrownCoreGone(look4, dist));
            }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            // Alpha-to-coverage smooths the hard foliage cutout edges against MSAA (opaque tiles have a=1 →
            // full coverage, unaffected); kills the shimmering on leaf/grass silhouettes for free.
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // (No multi_compile_fog: the haze is the explicit AtmosphereCommon blend; Unity's fog variants were
            // stripped from every player build anyway and would only double the haze in the Editor.)
            // Receive the sun's real-time shadow map (URP main light).
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            // #4361: Unity's real-time indirect light, resolved per screen pixel (desktop High; IndirectLight.hlsl).
            // Every build without the technique strips this variant.
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            // Staged crowns: the instanced variant draws the near micro-block clusters (CrownClusters.cs).
            // Everything it adds sits behind the two instancing variants (arrays, or #4046's buffer on the graphics
            // card) — the chunk meshes' variant is unchanged.
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:BbtsCrownInstance
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "IndirectLight.hlsl" // #4361: the traced indirect light in place of the flat fills
            #include "FxCommon.hlsl" // VFX overhaul (#2152): FX lights + scan wave globals
            #include "AtmosphereCommon.hlsl" // atmosphere package (#2408): haze + height fog, cloud shadows, torch flicker
            #include "FloraAccent.hlsl" // #2834: the flora re-tint with the accent colours of blossoms and berries
            #include "Headlamp.hlsl"    // #3229: the suit headlamps (own + other players'), with the High occupancy shadows
            #include "LookSurface.hlsl" // the mirrored sky, the lava's crust and which tiles stay as painted
            #include "FailingLamp.hlsl" // #4444: the stutter of a wreck's failing lamp (tint mode 8)

            TEXTURE2D(_MainTex);   SAMPLER(sampler_MainTex);
            #include "PlantFar.hlsl" // The plants' far pictures baked from their bodies
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            TEXTURE2D(_HeightTex); SAMPLER(sampler_HeightTex); // #3055: per-texel height (1 = surface), High only

            // Globals fed by Sky/player via Shader.SetGlobal* — kept outside any per-material cbuffer.
            #include "DesktopSwitch.hlsl"
            BBTS_DESKTOP_SWITCH(float, _Sc_Relief);     // #3055: 1 = High-preset parallax on (desktop), else 0
            // #3057: the room the camera stands in (RoomReflections.cs) — its cube, box and blend weight (w = 0: none).
            TEXTURECUBE(_Sc_RoomCube); SAMPLER(sampler_Sc_RoomCube);
            BBTS_DESKTOP_SWITCH(float4, _Sc_RoomProbe);  // xyz = probe position (world), w = weight 0..1
            float4 _Sc_RoomMin;    // xyz = room box min (world)
            float4 _Sc_RoomMax;    // xyz = room box max (world), w = the cube's last mip
            float4 _Sc_Light;
            float4 _Sc_SunDir;
            float  _Sc_SpaceCalm; // how far a hull's texture fades to its mean colour in the flight view (StarLight.CalmHulls), 0 elsewhere
            float4 _Sc_Sky;
            float  _Sc_Indoor;
            float4 _Sc_FloraTint;
            // Cabin light (LookCabinLight.cs): the brightest a white texel of a strong emitter under cover may get
            // (linear, before tone mapping); 0 = no limit.
            float  _Sc_LookCabin;
            BBTS_DESKTOP_SWITCH(float, _Sc_ScreenFx); // 1 on Medium and High: the finer lava, ice and frost; 0 on Low, Potato and in the browser

            // A ceiling of lamps burnt out to one white area — a lamp face reached ~4.5 (emission 3 ×
            // albedo + its own block light + the fill) and the bloom spread the excess over its dark rim and the panels
            // between. Under cover (skylight at or below the shade floor) a strong emitter's face is scaled as a whole by
            // a soft knee on its brightest possible texel (emission + block light + fill on white), so the face keeps its
            // own contrast (lens and rim) and the bloom only gets a glow. Faces under open sky, weak emitters (ores,
            // crystals below 0.45) and every non-emitting face are untouched; a torch keeps its flicker (the knee reads
            // the steady emission).
            float3 BbtsLookCabinLimit(float3 col, float emission, float3 blockLight, float sky, float cabin)
            {
                float cap = _Sc_LookCabin * (1.0 + cabin); // against a ship cabin's dark steel a round lamp may glow
                if (cap <= 0.0 || emission <= 0.45)
                {
                    return col;
                }

                float weight = smoothstep(0.45, 0.7, emission) * saturate((1.0 - sky) / (1.0 - BBTS_SHADE_FLOOR));
                float peak = 3.0 * emission + 2.0 * max(blockLight.r, max(blockLight.g, blockLight.b)) + 0.5;
                float knee = 0.6 * cap;
                if (weight <= 0.0 || peak <= knee)
                {
                    return col;
                }

                float over = peak - knee;
                float limited = knee + over / (1.0 + over / (cap - knee));
                return col * lerp(1.0, limited / peak, weight);
            }

            // SRP Batcher (#573): the per-MATERIAL properties (the Properties block above) live here and
            // nowhere else, with the same layout in every pass — the ShadowCaster below repeats it. The _Sc_*
            // globals above stay outside on purpose: they are per-frame values (Shader.SetGlobal*), and the
            // batcher would otherwise serve each material's own stale copy of them.
            CBUFFER_START(UnityPerMaterial)
                float _LeafCutoff;
            CBUFFER_END

            // Staged crowns: what a chunk-mesh vertex carries per crown CELL comes per instance here.
            #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
            UNITY_INSTANCING_BUFFER_START(BbtsCrownProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _CcTile)     // xy = the leaf tile's centre (atlas UV), z = emission, w = metal
                UNITY_DEFINE_INSTANCED_PROP(float4, _CcTint)     // rgb = species tint or dye (black = the world's flora hue), a = tint mode
                UNITY_DEFINE_INSTANCED_PROP(float4, _CcLight)    // rgb = placed block light, a = skylight
                UNITY_DEFINE_INSTANCED_PROP(float4, _CcLightDir) // xyz = the block light's dominant direction
            UNITY_INSTANCING_BUFFER_END(BbtsCrownProps)
            #endif

            #include "GpuInstances.hlsl" // #4046: on a buffer draw the instance comes from the graphics card
            void BbtsCrownInstance()
            {
                #if defined(BBTS_GPU_INSTANCES)
                    BBTS_GPU_INSTANCE(inst)
                    _CcTile = inst.a;
                    _CcTint = inst.b;
                    _CcLight = inst.c;
                    _CcLightDir = inst.d;
                #endif
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 normal : NORMAL;  // xyz = face normal, w = parallax relief 0..1 (#3055; 0 on meshes without it)
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 sky : TEXCOORD1;  // x = skylight, y = tint mode (1 flora, 2 hull paint, 3 player dye, 4 bark)
                float4 leaf : TEXCOORD2; // x = cutout code (0 none, 1 crown face, 2 rigid prop, 3 cross plant, 4 aquatic plant — #2519), yzw = flora/hull/dye/bark tint (black = use global flora hue)
                float3 bl : TEXCOORD3;   // propagated coloured block-light (placed lights illuminate)
                float3 blDir : TEXCOORD4; // dominant block-light direction (toward source); 0 = none
                float4 color : COLOR;    // r=gloss, g=metal, b=face AO, a=emission
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                float3 cube : TEXCOORD5; // The middle of the small cube this vertex belongs to (cluster-local)
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float3 wp : TEXCOORD2;
                float4 wt : TEXCOORD3;
                float3 skyl : TEXCOORD4; // x = skylight, y = tint mode, z = parallax relief (#3055)
                float4 leaf : TEXCOORD5;
                float4 mat : TEXCOORD6;
                float3 bl : TEXCOORD7;
                float3 blDir : TEXCOORD8;
                float3 form : TEXCOORD9; // xy = the place along the tile's two axes in the mesh's own metres, z = 1 on a chamfer strip
            };

            // #1957 animated tiles. TEXCOORD1.y = tint mode (low 4 bits) + 16*frames + 256*speedIndex + 1024*stripStart
            // (BlockTextureAtlas.AnimationCode) — every term is exact in a float. The mesh UV stays on the block's
            // OWN atlas cell; an animated face is moved onto the strip cell of the current frame here, in the vertex
            // stage, so it costs the fragment stage nothing. 32 = atlas cells per side (AtlasBands.Cols/Rows).
            float2 BbtsAnimatedUv(float2 uv, float code, out float mode)
            {
                mode = fmod(code, 16.0);
                float frames = fmod(floor(code / 16.0), 16.0);
                if (frames < 1.5)
                {
                    return uv;
                }

                float speedIndex = fmod(floor(code / 256.0), 4.0);
                float fps = speedIndex < 0.5 ? 2.0 : speedIndex < 1.5 ? 4.0 : speedIndex < 2.5 ? 8.0 : 12.0;
                float slot = floor(code / 1024.0) + fmod(floor(_Time.y * fps), frames);
                float2 cell = floor(uv * 32.0);
                return (float2(fmod(slot, 32.0), floor(slot / 32.0)) + (uv * 32.0 - cell)) / 32.0;
            }

            // What the fragment stage needs to know a block's rounded edges (BbtsBlockForm). The mesher pulls a face in by 6 cm
            // along every edge that stands free and closes the cut with a slanted strip (ChunkMesher.BevelAmount), while the tile
            // still runs across the whole face: where the tile's place and the place in the cell differ, the edge is a free one.
            // A strip is known by its slant and by a corner 6 cm away from the cell's border, which a ramp does not have.
            float3 BbtsFormCoord(float3 pos, float3 normal, float4 tangent)
            {
                float3 bitangent = cross(normal, tangent.xyz) * tangent.w;
                float3 a = abs(normal);
                float3 f = frac(pos);
                float3 inset = abs(min(f, 1.0 - f) - 0.06);
                float strip = max(a.x, max(a.y, a.z)) < 0.9 && min(inset.x, min(inset.y, inset.z)) < 0.004 ? 1.0 : 0.0;
                return float3(dot(pos, tangent.xyz), dot(pos, bitangent), strip);
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    // Staged crowns: a near cluster. The cell's tile, tint, light and material come from the
                    // instance, the cube's tone and class from the shared mesh; a cube right at the eye shrinks away.
                    float4 ccTile = UNITY_ACCESS_INSTANCED_PROP(BbtsCrownProps, _CcTile);
                    float4 ccTint = UNITY_ACCESS_INSTANCED_PROP(BbtsCrownProps, _CcTint);
                    float4 ccLight = UNITY_ACCESS_INSTANCED_PROP(BbtsCrownProps, _CcLight);
                    float4 ccLightDir = UNITY_ACCESS_INSTANCED_PROP(BbtsCrownProps, _CcLightDir);
                    v.uv = ccTile.xy;
                    // Leaf picture: the leaf tile runs across the cubes of the cell — every face shows the part
                    // of the tile that lies where the face lies in its cell, seen along the face's normal. In world axes,
                    // so the picture does not turn with the cluster and runs on from cell to cell; from the mesh position
                    // before the shrink below, so it does not swim on a cube that shrinks away.
                    if (_Sc_LookLeaf.x > 0.0)
                    {
                        float3 inCell = mul((float3x3)GetObjectToWorldMatrix(), v.positionOS.xyz) + 0.5;
                        float3 faceAxis = abs(TransformObjectToWorldNormal(v.normal.xyz));
                        float2 inTile = faceAxis.y > 0.5 ? inCell.xz : faceAxis.x > 0.5 ? inCell.zy : inCell.xy;
                        v.uv = (floor(ccTile.xy * 32.0) + clamp(inTile, 0.01, 0.99)) / 32.0;
                    }

                    v.sky = float2(ccLight.a, ccTint.a);
                    v.leaf.yzw *= ccTint.rgb;
                    v.bl = ccLight.rgb;
                    v.blDir = ccLightDir.xyz;
                    v.color.g = ccTile.w;
                    v.color.a = ccTile.z;
                    float ccScale = BbtsCrownCubeScale(TransformObjectToWorld(v.cube), _WorldSpaceCameraPos);
                    v.positionOS.xyz = lerp(v.cube, v.positionOS.xyz, ccScale);
                #endif
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float tintMode;
                o.uv = BbtsAnimatedUv(v.uv, v.sky.y, tintMode);
                // #2397: leaves and plants sway in the wind (the tile's v = 0 root … 1 tip for a plant quad).
                // #2519: torches and lanterns stand rigid, sheltered plants stand still (BbtsBlockSway).
                wp += BbtsBlockSway(wp, v.leaf.x, tintMode, v.sky.x, frac(v.uv.y * 32.0));
                // The small cubes of a micro-block crown rock in the wind — not the closed far cubes of staged crowns.
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    wp += BbtsCrownFlutter(wp, v.leaf.x, v.color.r);
                #else
                    if (_Sc_Look2.y < 2.5)
                    {
                        wp += BbtsCrownFlutter(wp, v.leaf.x, v.color.r);
                    }
                #endif
                o.positionCS = TransformWorldToHClip(wp);
                #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    float ccCore = BbtsCrownCoreDepth(_Sc_Look4, distance(wp, _WorldSpaceCameraPos));
                    if (_Sc_Look2.y > 2.5 && v.leaf.x > 0.5 && v.leaf.x < 1.5 && ccCore > 0.0 && o.positionCS.w > 1.0)
                    {
                        float4 deep = TransformWorldToHClip(wp + normalize(wp - _WorldSpaceCameraPos) * ccCore);
                        o.positionCS.z = deep.z / deep.w * o.positionCS.w;
                    }
                #endif
                o.wn = TransformObjectToWorldNormal(v.normal.xyz);
                o.wt = float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w);
                o.wp = wp;
                // The fragment stage sees the plain tint mode. Relief is packed at 114/127 of its value (ChunkMeshData.
                // ReliefScale): a mesh built with 3-component normals reads w = 1 here and must stay flat.
                o.skyl = float3(v.sky.x, tintMode, v.normal.w > 0.95 ? 0.0 : v.normal.w * (127.0 / 114.0));
                o.leaf = v.leaf;
                o.mat = v.color;
                o.bl = v.bl;
                o.blDir = v.blDir;
                #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    o.form = BbtsFormCoord(v.positionOS.xyz, v.normal.xyz, v.tangent);
                #endif
                return o;
            }

            // #3055: parallax occlusion mapping (High preset, desktop). Marches the height atlas in the face's tangent
            // space — 12 fixed layers plus one secant step — and returns the UV where the view ray meets the relief.
            // One block face is one atlas cell (1/32 of the UV range) and 1 m, so a shift of s metres is s/32 in UV; the
            // result stays inside the cell (no neighbouring tile bleeds in). Explicit-gradient samples only: WebGPU
            // allows no implicit derivatives inside a loop. Fades out between 12 and 24 m, where it would only alias.
            float2 BbtsReliefUv(float2 uv, float2 dUx, float2 dUy, float3 wn, float4 wt, float3 wp, float relief)
            {
                float scale = 0.04 * relief * (1.0 - smoothstep(12.0, 24.0, distance(_WorldSpaceCameraPos, wp)));
                if (scale < 0.0005)
                {
                    return uv;
                }

                float3 gN = normalize(wn);
                float3 T = normalize(wt.xyz);
                float3 B = normalize(cross(gN, T) * wt.w);
                float3 V = normalize(_WorldSpaceCameraPos - wp);
                float3 vT = float3(dot(V, T), dot(V, B), dot(V, gN));
                float2 shiftMax = -vT.xy / max(vT.z, 0.2) * (scale / 32.0);
                float2 cell = floor(uv * 32.0);
                float2 lo = (cell + 0.02) / 32.0; // ~1.3 texels inside the cell, so the bilinear height never reads the next tile
                float2 hi = (cell + 0.98) / 32.0;

                float prevLayer = 0.0;
                float prevDepth = 0.0;
                float hitLayer = 1.0;
                bool found = false;
                [unroll]
                for (int s = 0; s <= 12; s++)
                {
                    float layer = s / 12.0;
                    float2 p = clamp(uv + shiftMax * layer, lo, hi);
                    float depth = 1.0 - SAMPLE_TEXTURE2D_GRAD(_HeightTex, sampler_HeightTex, p, dUx, dUy).r;
                    if (!found && layer >= depth)
                    {
                        float a = prevDepth - prevLayer; // the ray was above the relief at the previous layer …
                        float b = layer - depth;         // … and is at or below it now: the crossing lies between
                        hitLayer = s == 0 ? 0.0 : lerp(prevLayer, layer, a / max(a + b, 1e-4));
                        found = true;
                    }

                    prevLayer = layer;
                    prevDepth = depth;
                }

                return clamp(uv + shiftMax * hitLayer, lo, hi);
            }

            // #3057: how much the room cube replaces the sky reflection at wp — the probe's weight inside the room box,
            // fading out within 0.6 m beyond it (walls, floor and ceiling lie on the box faces).
            float BbtsRoomWeight(float3 wp)
            {
                float3 d = max(_Sc_RoomMin.xyz - wp, wp - _Sc_RoomMax.xyz);
                return _Sc_RoomProbe.w * saturate(1.0 - max(max(d.x, d.y), d.z) / 0.6);
            }

            // #3057: the room's reflection along R, box-projected (parallax-corrected) onto the room box and blurred by
            // roughness through the cube's mips.
            float3 BbtsRoomReflection(float3 wp, float3 R, float rough)
            {
                float3 Rs = R + 1e-5 * (step(0.0, R) * 2.0 - 1.0); // never 0: a face on the box would divide 0 by 0
                float3 toMax = (_Sc_RoomMax.xyz - wp) / Rs;
                float3 toMin = (_Sc_RoomMin.xyz - wp) / Rs;
                float3 far3 = max(toMax, toMin);
                float t = min(min(far3.x, far3.y), far3.z);
                float3 dir = wp + R * max(t, 0.0) - _Sc_RoomProbe.xyz;
                return SAMPLE_TEXTURECUBE_LOD(_Sc_RoomCube, sampler_Sc_RoomCube, dir, rough * _Sc_RoomMax.w).rgb;
            }

            // A closed crown face drawn as rows of small round puffs — every puff a shade of its own (a hash of
            // the puff and its block), every other row shifted by half a puff, dark between them, and a dome-like tilt
            // of the normal so the light models each one. A stand-in for real small bodies: it shows how a closed,
            // chunky crown reads next to the airy leaf cutout. Returns x = the shade, yz = the tangent-space tilt.
            float3 BbtsCrownPuffs(float2 uv, float3 wp, float3 wn)
            {
                float3 block = floor(wp - normalize(wn) * 0.5);
                float2 g = frac(uv * 32.0) * 3.0;
                g.x += 0.5 * step(0.5, frac(floor(g.y) * 0.5 + BbtsHash3(block)));
                float2 cell = floor(g);
                float2 f = g - cell - 0.5;
                float h = BbtsHash3(float3(cell, 1.0) + block * 3.7);
                float r2 = dot(f, f) * 4.0; // 0 at the puff's centre, 1 at its cell's edge, 2 in the corner
                float shade = lerp(0.84, 1.12, h) * lerp(1.0, 0.60, smoothstep(0.55, 1.25, r2));
                return float3(shade, f * (1.5 * saturate(1.0 - r2 * 0.35)));
            }

            // Staged crowns: the far picture of a crown cell — the closed cube face painted as 4 × 4 small
            // cubes (25 cm, between the real ones' 12.5 and 37.5 cm) in the micro blocks' range of tones, about one in
            // seven a dark gap. A stand-in for the real cluster beyond its range, where a cube is a few pixels wide: each
            // cube leans its own way, is lighter at its upper edge and darker below, and where a cube is smaller than a
            // pixel the tones settle to their mean. Low, Potato and the browser paint the plain tones only. Returns x = the
            // shade, yz = the tangent-space tilt.
            float3 BbtsCrownFar(float2 uv, float3 wp, float3 wn)
            {
                float3 n = normalize(wn);
                float3 block = floor(wp - n * 0.5);
                float2 cell = floor(frac(uv * 32.0) * 4.0);
                float h = BbtsHash3(float3(cell, dot(abs(n), float3(1.0, 2.0, 3.0))) + block * 3.7);
                float h2 = frac(h * 7.31);
                if (_Sc_ScreenFx < 0.5)
                {
                    return float3(h < 0.14 ? 0.5 : lerp(0.74, 1.1, h2), 0.0, 0.0);
                }

                float shade = h < 0.14 ? 0.60 : lerp(0.78, 1.1, h2);
                shade *= lerp(1.0, lerp(0.84, 1.14, frac(wp.y * 4.0)), 1.0 - abs(n.y));
                float detail = 1.0 - smoothstep(60.0, 130.0, distance(_WorldSpaceCameraPos, wp));
                return float3(lerp(0.90, shade, detail), (float2(h2, frac(h * 23.7)) - 0.5) * (1.1 * detail));
            }

            // Soft blocks — every block reads as a solid, softly rounded body. A free edge (BbtsFormCoord) rounds off: the normal
            // tilts outward across the outer `_Sc_Look3.x` of the tile and meets the mesh's own slanted strip, and the edge
            // catches the light. An edge toward a neighbour in the same plane gets a soft crease instead. Each crease has its own
            // strength from a hash of the two cells it lies between — both faces that share the edge get the same value, and
            // about a third of them all but vanish, so flat ground reads as slabs of several sizes instead of a grid. Trunks and
            // cacti have no strips on every tier, so their upright edges count as free. Both bands are never narrower than
            // a pixel and get weaker instead, so far blocks do not shimmer. `px` = a pixel's width in tiles.
            struct BbtsForm
            {
                float2 tilt;  // the tangent-space tilt of the normal
                float crease; // 0..1 toward the joint with a neighbour in the same plane
                float edge;   // 0..1 toward a free, rounded edge
                float cap;    // on an upright face: 1 at its free upper edge … 0 a third of a block below
                float whole;  // 1 where the face runs on into its neighbours on every side: the inside of a plain
            };

            // `ground` = 1 on flat natural ground: there the joints hardly tilt the light, or a beach reads as a tiled floor.
            BbtsForm BbtsBlockForm(float2 uv, float3 form, float3 wp, float3 gN, float3 T, float3 B, float px, float mode, float ground)
            {
                BbtsForm o;
                float2 t = saturate((frac(uv * 32.0) - 0.032) / 0.936); // the atlas keeps 3.2 % of a tile clear at its border
                float2 side = step(0.5, t) * 2.0 - 1.0; // the nearer edge on each axis: -1 the low one, +1 the high one
                float2 d = min(t, 1.0 - t);
                float2 shift = form.xy - t;
                shift -= round(shift);
                float2 open = smoothstep(0.012, 0.034, -side * shift) * step(abs(shift), 0.1);
                if (mode > 3.5 && mode < 4.5)
                {
                    open = max(open, float2(0.8, abs(gN.y) < 0.5 ? 0.0 : 0.8));
                }

                float3 cell = floor(wp - gN * 0.5);
                float hu = BbtsHash3(cell * 2.0 + round(T) * side.x);
                float hv = BbtsHash3(cell * 2.0 + round(B) * side.y);
                float2 joint = float2(hu < 0.3 ? 0.12 : lerp(0.55, 1.0, hu), hv < 0.3 ? 0.12 : lerp(0.55, 1.0, hv));
                float width = max(_Sc_Look3.x, 0.01);
                float wide = max(width, px * 1.5);
                float fit = width / wide;
                float2 k = saturate(1.0 - d / wide);
                float2 fine = saturate(1.0 - d / max(width * 0.6, px * 1.5)) * saturate(width * 0.6 / max(px * 1.5, 1e-4));
                o.tilt = side * k * k * lerp(0.35 * joint * (1.0 - 0.70 * ground), 0.95, open) * fit;
                float2 crease = fine * fine * (3.0 - 2.0 * fine) * joint * (1.0 - open);
                o.crease = max(crease.x, crease.y);
                float2 lit = k * k * open;
                o.edge = max(lit.x, lit.y) * fit;
                o.cap = abs(gN.y) < 0.5 && side.y > 0.0 ? open.y * saturate(1.0 - d.y * 3.0) : 0.0;
                // A free edge pulls the face's rim in by 6 cm and the tile's place with it, so `shift` tells of it all over the face.
                o.whole = 1.0 - smoothstep(0.0012, 0.0048, max(abs(shift.x), abs(shift.y)));
                if (form.z > 0.5)
                {
                    o.tilt = float2(0.0, 0.0); // the strip IS the rounding
                    o.crease = 0.0;
                    o.edge = 1.0;
                    o.cap = gN.y > 0.3 ? 1.0 : 0.0;
                    o.whole = 0.0;
                }

                return o;
            }

            // The mesher's own shade of a face by its direction (ChunkMesher.FaceShade): what is left of the vertex value is how
            // far the corner is closed in by its neighbours.
            float BbtsFaceShade(float3 n)
            {
                float3 a = abs(n);
                if (a.y > max(a.x, a.z))
                {
                    return n.y > 0.0 ? 1.0 : 0.5;
                }

                return a.x > a.z ? (n.x > 0.0 ? 0.82 : 0.72) : (n.z > 0.0 ? 0.66 : 0.76);
            }

            // Ice on land is snow-covered, clouded and pale: `tile` keeps its hue and most of its brightness, not its strength — as
            // it comes, whole hills of it glare like coloured glass. What faces up lies under frost and drifted snow, which hangs a
            // hand's breadth over the upper rim; the sides are muted and bluer, deeper toward the foot (`closed`, 0..1) and in
            // the soft clouds inside. `rime` 0..1 = the uneven line of the frost, `cap` as in BbtsForm. Returns the frost in `frost`.
            float3 BbtsIceHill(float3 tile, float3 wp, float3 V, float up, float cap, float edge, float rime, float closed, float inside, out float frost)
            {
                float lum = max(dot(tile, float3(0.2126, 0.7152, 0.0722)), 1e-3);
                float cloud = 0.5;
                if (inside > 0.0)
                {
                    float3 at = wp - V * 0.45;
                    cloud = lerp(0.5, BbtsNoise2(at.xz * 1.1 + at.y * float2(0.9, -1.1)).x, inside);
                }

                float3 clear = tile * tile / lum;                                   // the tile's hue where one looks deep into it
                float3 side = lerp(lum.xxx, lerp(tile, clear, 0.55), 0.46) * float3(0.82, 0.93, 1.12);
                side *= lerp(0.62, 0.32, saturate(0.60 * cloud + 0.75 * closed));
                float3 pale = lerp(lum.xxx, tile, 0.22) * 0.55 + float3(0.45, 0.46, 0.475);
                frost = saturate(max(up * lerp(0.66, 1.0, rime), smoothstep(0.25, 1.05, cap + 0.7 * (rime - 0.5)) * 0.45) + 0.06 * edge);
                return min(lerp(side, pale, frost), 0.95);
            }

            // The ice of a lake: a calm, clean sheet, dark and blue-green like the water below it, with the sky lying in it — the
            // flatter the look, the more. Frost only along the bank (`bank` 0..1), and a few hairline cracks right before the eye.
            float3 BbtsIceLake(float3 tile, float3 wp, float3 V, float dist, float bank, float inside, float open, out float frost)
            {
                float lum = max(dot(tile, float3(0.2126, 0.7152, 0.0722)), 1e-3);
                float3 deep = tile * tile * tile / (lum * lum) * float3(0.10, 0.14, 0.14);
                float tone = lerp(0.85, 1.15, BbtsNoise2(wp.xz / 31.0).x); // whole reaches lie a shade darker or lighter
                tone = lerp(tone, 1.0, smoothstep(140.0, 340.0, dist)); // far out one even tone instead of flicker
                float cloud = inside > 0.0 ? lerp(0.5, BbtsNoise2(wp.xz * 0.9 - V.xz * 0.5).x, inside) : 0.5;
                float split = 0.0;
                if (dist < 13.0)
                {
                    float gap = BbtsCellGap(wp.xz * 0.11 + BbtsNoise2(wp.xz * 0.09 + 9.0).yz * 0.9);
                    split = (1.0 - smoothstep(0.0, 0.003 + 0.0006 * dist, gap)) * (1.0 - smoothstep(5.0, 13.0, dist)) * 0.30;
                }

                frost = saturate(0.45 * bank * bank + split);
                float3 top = lerp(deep * (tone * lerp(0.85, 1.20, cloud)), lerp(lum.xxx, tile, 0.35) * 1.15, frost);
                // The mirrored sky as a share of the light that falls on the ice: the caller lights this colour like any surface.
                float3 d = normalize(reflect(-V, float3(0.0, 1.0, 0.0)) + float3(0.0, 0.12, 0.0));
                float3 sky = BbtsMirrorClouds(BbtsMirrorSky(d, _Sc_FogSky.rgb), _Sc_FogSky.rgb, d);
                // The far ice (FarTerrainView) carries one plain colour: the mirror fades before it begins.
                float mirror = lerp(0.06, 0.62, pow(1.0 - saturate(V.y), 3.0)) * (1.0 - 0.8 * frost) * lerp(0.25, 1.0, BbtsNearWater(dist));
                return lerp(top, min(sky * float3(0.60, 0.95, 1.03) / max(_Sc_LookSunHue.a, 0.05), 1.0), mirror * open * saturate(_Sc_FogSky.a * 2.0)); // no sky under a roof or in a cave
            }

            // The surface of a lava lake at `p` (metres): bright melt under a thin skin that has torn into small plates, the seams
            // between them glowing hottest, and here and there a thin, dark island of cold crust. x = how much the glow shows (crust
            // ~0.03, skin ~0.3, open seam ~0.9), y = the crust's share 0..1. A slow map of heat brightens and cools whole reaches of the
            // lake, so no even net of lines covers it. Each detail ends where it would be smaller than a pixel. Medium and High.
            float2 BbtsLavaFloes(float2 p, float t, float dist)
            {
                float slow = BbtsNoise2(p * 0.075 + float2(-t * 0.014, t * 0.010)).x;
                float far = smoothstep(80.0, 240.0, dist);
                float farGlow = 0.30 + 0.30 * slow;
                if (far >= 1.0)
                {
                    return float2(farGlow, 0.06);
                }

                float3 bend = BbtsNoise2(float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y) * 0.55 + float2(t * 0.03, 0.0));
                float fine = BbtsNoise2(float2(0.6 * p.x + 0.8 * p.y, -0.8 * p.x + 0.6 * p.y) * 2.3 + float2(-t * 0.05, t * 0.03)).x;
                float nearby = 1.0 - smoothstep(22.0, 60.0, dist);
                fine = lerp(0.5, fine, nearby);
                float gap = BbtsCellGap(p * 1.05 + bend.yz * 0.42 + float2(t * 0.032, t * 0.019));
                float seam = lerp(0.30, exp(-gap * lerp(13.0, 5.5, slow)), 1.0 - smoothstep(35.0, 110.0, dist));
                float skin = 0.06 + 0.15 * slow + 0.16 * (fine - 0.5) + 0.12 * (bend.x - 0.5);
                float melt = skin + seam * (0.07 + 0.28 * slow + 0.30 * bend.x) * lerp(0.55, 1.3, fine);
                // The islands: long, frayed floes, only where the lake is cool.
                float isle = BbtsNoise2(float2(0.92 * p.x + 0.39 * p.y, -0.39 * p.x + 0.92 * p.y) * float2(0.16, 0.34) + float2(t * 0.012, 5.0)).x;
                float crust = smoothstep(0.0, 0.08, isle - 0.72 - 0.10 * slow - 0.16 * (fine - 0.5) - 0.14 * seam);
                float cold = 0.02 + 0.03 * fine + 0.22 * seam;
                return lerp(float2(lerp(melt, cold, crust), crust * (1.0 - 0.6 * seam)), float2(farGlow, 0.06), far);
            }

            // How far a face is one of the natural ones whose blocks part by a full joint. Worked material — planks, bricks and
            // tiles (gloss 0.09), concrete (0.20), cut stone (0.26), known by the gloss only they have (ChunkMesher.BlockMaterialSlow)
            // — is laid tight, like everything painted, dyed or of metal.
            float BbtsJointShare(float mode, float4 mat)
            {
                float3 off = abs(mat.r - float3(0.09, 0.20, 0.26));
                bool worked = min(off.x, min(off.y, off.z)) < 0.008 && mat.g < 0.05;
                return worked ? 0.0 : BbtsLookNatural(mode, mat);
            }

            // True on a face that shows a design from the paint tool: those come from an atlas of their own, whose material is the
            // only one with a flat normal map of a few texels (PaintDesignAtlas.FlatNormal).
            bool BbtsPaintDesign()
            {
                uint w, h;
                _NormalTex.GetDimensions(w, h);
                return w < 16;
            }

            // The colour of a worn, rounded edge: the block's own, a little paler by `worn` (0 on what a player painted or dyed). A dark
            // stone wears lighter; one that is pale already has nothing left to lose.
            float3 EdgePale(float3 albedo, float worn)
            {
                float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                return lerp(albedo, (lum + 0.07 * saturate(1.0 - 2.0 * lum)).xxx, 0.25 * worn);
            }

            // The light `add` on a rounded edge, held to a share of the light `face` its face gives back: an edge shows because it is a
            // little lighter than its face, and one that outshines it draws a wire frame around every block. Dark stone may show
            // its edges clearly; on snow, ice and pale plaster next to nothing is left. The hue stays.
            float3 BbtsEdgeLight(float3 add, float3 face, float3 albedo, float more)
            {
                const float3 w = float3(0.2126, 0.7152, 0.0722);
                float room = dot(max(face, 0.0), w) * (0.03 + 0.06 / (dot(albedo, w) + 0.06)) * more + 0.003;
                return add * (room / (room + max(dot(add, w), 0.0) + 1e-5));
            }

            // How much of a baked light comes from melt or fire: 1 at a deep orange or red, 0 at everything whiter, greener or bluer.
            float BbtsMolten(float3 light)
            {
                return saturate((light.r - 2.2 * max(light.g, light.b)) * 2.5 / max(light.r, 1e-4));
            }

            // What the glow of a lava lake or a crystal field around the player (Sky.GlowHaze.cs) adds to a surface: it comes
            // from below, so it reaches walls and undersides up to about 22 m over the lights and leaves the tops alone. Over melt
            // it grows toward the foot of a wall and turns from red to orange there, and the heights stay dark.
            float3 GlowFromBelow(float3 wp, float3 N)
            {
                float over = (wp.y - _Sc_LookGlowHaze2.x) * _Sc_LookGlowHaze2.y;
                float low = saturate(1.0 - max(over, 0.0)) * (1.0 - smoothstep(0.25, 0.75, -over)); // nor far under them: rock lies between
                float hot = BbtsMolten(_Sc_LookGlowHaze.rgb);
                float foot = 1.0 - smoothstep(-0.25, 0.25, over);
                float3 glow = _Sc_LookGlowHaze.rgb;
                glow.g += 0.12 * glow.r * hot * foot;
                return glow * (saturate(_Sc_LookGlowHaze.a) * low * low * saturate(0.5 - 0.6 * N.y) * 0.55 * lerp(1.0, lerp(0.60, 1.90, foot), hot));
            }

            // Black rock and coal give back so little that by night or beside a lava lake a cliff or a path is one flat hole. The
            // darker a texel, the more it is lifted, never to one level, so the stone keeps its pattern. In the dark only bare
            // stone gets the full lift: crowns and bark keep the depth of their colour. `murk` = how black the texel was (0..1).
            float3 BbtsRockLift(float3 albedo, float mode, float share, out float murk)
            {
                float day = _Sc_LookDay.x;
                float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                murk = exp(-lum * lum * 400.0) * share * lerp(_Sc_LookDay.y, 1.0, day);
                murk *= mode > 0.5 ? lerp(0.4, 1.0, day) : 1.0;
                float3 own = min(albedo / max(lum, 0.002), 2.0);
                float3 hue = lerp(float3(0.80, 1.00, 1.40), own, 0.35);
                return albedo + lerp(hue, float3(0.88, 1.00, 1.24), day) * (murk * 0.036);
            }

            // The last light of the sky on black stone, before `murk` and the shade. In a lava world every other light on it is red or
            // orange, and the stone, which gives back next to nothing, stood as a black hole with a trace of brown: there, by day as by
            // night, bare stone takes a stronger blue-grey one by its own pattern, tops a little more than walls, and is charcoal.
            // The melt's light comes on top of it.
            float3 BbtsBlackStoneSky(float3 albedo, float up, float mode, float byDay)
            {
                float coal = _Sc_LookMelt2.z * _Sc_LookDay.y * (mode < 0.5 ? 1.0 : 0.0); // none in a station and in the flight view
                float3 own = BbtsCharcoal(dot(albedo, float3(0.2126, 0.7152, 0.0722)), up);
                return lerp(float3(0.0040, 0.0052, 0.0075) * (1.0 - byDay), own, coal);
            }

            // The light of melt on dark rock (`share` 0..1). Every channel of the baked light keeps the brightest lamp, so where the melt's
            // glow meets that of fire plants and crystals the mix ran through olive and magenta, and its last cells ended in a hard
            // outline. Warm light takes the melt's own hue there, and on tops, which see a lake at their feet only from the side,
            // it falls off from the shore and runs out softly. `raw` = the brightest channel of the baked light.
            float3 BbtsMeltOnRock(float3 bl, float raw, float up, float share)
            {
                float3 hue = _Sc_LookGlowHaze.rgb / max(max(_Sc_LookGlowHaze.r, max(_Sc_LookGlowHaze.g, _Sc_LookGlowHaze.b)), 1e-4);
                float warm = saturate(1.8 * (bl.r - bl.b) / max(bl.r, 1e-4)) * share;
                bl = lerp(bl, max(bl.r, max(bl.g, bl.b)) * hue, 0.75 * warm);
                return bl * lerp(1.0, lerp(0.22, 1.0, smoothstep(0.08, 0.60, raw)), up * warm);
            }

            // White furniture under the lamps of a room: the light on it is held back as a whole by a soft knee, like a lamp's own
            // face (BbtsLookCabinLimit), so its shading and its joints keep their contrast instead of melting into one white
            // sheet. `light` = the brightest channel of all light on the face, `inside` 0..1. Dark steel is untouched.
            float BbtsPaleIndoors(float3 albedo, float light, float inside)
            {
                float top = max(albedo.r, max(albedo.g, albedo.b));
                float weight = inside * smoothstep(0.22, 0.50, top) * (_Sc_LookCabin > 0.0 ? _Sc_Look.x : 0.0);
                float over = top * light - 0.50;
                if (weight <= 0.0 || over <= 0.0)
                {
                    return 1.0;
                }

                return lerp(1.0, (0.50 + over / (1.0 + over / 0.40)) / (0.50 + over), weight);
            }

            // The lens of a round ceiling lamp, at the screen's resolution: the tile's circle is 64 texels wide and stood in large
            // steps right over the head. From the middle outward: hot glass that dims toward its edge, a dark groove, a metal
            // ring with a bright and a dark side, the plate it sits on. The glass takes its colours from the tile; a = 1 on the glass, 0 on the metal.
            float4 BbtsLampLens(float2 uv, float2 dUx, float2 dUy, float aboard)
            {
                float2 cell = floor(uv * 32.0);
                float2 p = (uv * 32.0 - cell) * 2.0 - 1.0;
                float r = length(p);
                float px = max(max(length(dUx), length(dUy)) * 48.0, 1e-4); // about a pixel, in units of r
                float3 core = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, (cell + 0.5) / 32.0, 0).rgb;
                float3 glass = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, (cell + float2(0.87, 0.5)) / 32.0, 0).rgb;
                float3 lens = lerp(core, glass * 0.62, smoothstep(0.30, 0.86, r));
                // A ship's lamps burn warm: cream in the middle and amber toward the ring.
                lens *= lerp(float3(1.0, 1.0, 1.0), lerp(float3(1.0, 0.90, 0.72), float3(0.92, 0.56, 0.27), smoothstep(0.15, 0.84, r)), aboard);
                // The ring is a round bar of polished steel: its inner flank catches the glass, its outer one the room, and a
                // thin highlight runs along the side toward the light. Four screws hold the plate.
                float across = clamp((r - 0.905) / 0.08, -1.0, 1.0);
                float2 outward = p / max(r, 0.1);
                float toLight = dot(outward, float2(-0.5, 0.86)) * across + 0.45 * sqrt(1.0 - across * across);
                float ring = 0.07 + 0.17 * saturate(toLight) + 0.13 * saturate(-across) + 0.30 * smoothstep(0.80, 1.0, toLight);
                float screw = length(abs(p) - 0.90);
                float plate = 0.055 + 0.035 * (1.0 - smoothstep(0.028 - px, 0.028 + px, screw));
                float3 col = lerp(lens, float3(0.02, 0.02, 0.022), smoothstep(0.80 - px, 0.80 + px, r));
                col = lerp(col, ring * float3(0.95, 1.0, 1.05), smoothstep(0.825 - px, 0.825 + px, r));
                col = lerp(col, plate * float3(0.95, 1.0, 1.05), smoothstep(0.985 - px, 0.985 + px, r));
                return float4(col, 1.0 - smoothstep(0.80 - px, 0.80 + px, r));
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Explicit gradients from the mesh UV: the parallax offset below must not change the mip selection.
                float2 dUx = ddx(i.uv);
                float2 dUy = ddy(i.uv);
                float2 uv = i.uv;
                // #3461: inside the distance haze (worlds with air only) the texture detail softens — 0 nearby and on
                // airless worlds. The relief and the normal map calm down by the same share.
                float soft = BbtsDistSoftTexture(i.wp);
                // In open space a hull stands a dozen metres away and its point-filtered texture breaks up into stripes: there it
                // fades toward its blocks' mean colour. What glows and what a player painted keeps its picture.
                if (_Sc_SpaceCalm > 0.0 && !BbtsPaintDesign())
                {
                    soft = max(soft, _Sc_SpaceCalm * smoothstep(6.0, 16.0, distance(i.wp, _WorldSpaceCameraPos)) * (1.0 - saturate(i.mat.a * 8.0)));
                }

                float relief = i.skyl.z * (1.0 - soft);
                if (_Sc_Relief > 0.5 && relief > 0.004)
                {
                    uv = BbtsReliefUv(i.uv, dUx, dUy, i.wn, i.wt, i.wp, relief);
                }

                float4 texel = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, dUx, dUy);
                // Plant far pictures: a crossed picture whose plant has a body shows the body's baked outline.
                float2 farUv, farCell;
                bool farPicture = BbtsPlantFarUv(uv, i.leaf.x, farUv, farCell);
                if (farPicture)
                {
                    texel = SAMPLE_TEXTURE2D_GRAD(_Sc_LookPlantFar, sampler_MainTex, farUv, BbtsPlantFarGrad(dUx), BbtsPlantFarGrad(dUy));
                }

                // The faces the look draws in its own way, known by the gloss only they have (ChunkMesher.BlockMaterialSlow): the round
                // lamps' lens, ice as a clear body under a frosted top, and molten lava (all three Medium, High), besides every
                // natural face. What a player painted — a tile or a design — keeps its pattern and its colours: `held` is 0 there.
                float natural = BbtsLookNatural(i.skyl.y, i.mat) * _Sc_Look.x;
                bool lampLens = _Sc_ScreenFx > 0.5 && i.mat.a > 0.95 && abs(i.mat.r - 0.07) < 0.006;
                bool snow = abs(i.mat.r - 0.24) < 0.008 && i.mat.g < 0.01;
                bool ice = _Sc_ScreenFx > 0.5 && abs(i.mat.r - 0.87) < 0.008 && i.mat.g < 0.01 && i.skyl.y < 0.5 && _Sc_Look.x > 0.0;
                bool fineLava = _Sc_ScreenFx > 0.5 && i.skyl.y > 4.5 && i.skyl.y < 6.5;
                bool crystal = _Sc_ScreenFx > 0.5 && abs(i.mat.r - 0.95) < 0.008 && abs(i.mat.g - 0.15) < 0.012 && i.mat.a > 0.3 && i.skyl.y < 0.5;
                // Built metal — the plates of houses, towers and stations, bare or dyed, but no painted hull and no ship's cabin: every plate
                // tile draws seams, rivets and frames of its own, and over a whole wall they stand as a wire mesh. They sink
                // into the plate (Medium, High); right in front of it more of them stay. No tile with a picture on it is that much of a
                // metal (0.75 and up), so the fronts of machines stay sharp.
                float built = _Sc_ScreenFx > 0.5 && i.mat.g > 0.74 && i.mat.a < 0.01 && i.leaf.x < 0.5 && (i.skyl.y < 0.5 || (i.skyl.y > 2.5 && i.skyl.y < 3.5))
                    ? _Sc_Look.x * (1.0 - BbtsCabin(i.wp)) * lerp(0.55, 1.0, smoothstep(3.0, 12.0, distance(i.wp, _WorldSpaceCameraPos))) : 0.0;
                float tileMask = 1.0;
                if (natural > 0.001 || built > 0.0 || lampLens || ice || fineLava || crystal)
                {
                    tileMask = BbtsPaintDesign() ? 0.0 : BbtsTileMask(uv);
                }

                float held = BbtsTileHeld(tileMask);
                built *= held;
                lampLens = lampLens && held > 0.5;
                ice = ice && held > 0.5;
                fineLava = fineLava && held > 0.5;
                crystal = crystal && held > 0.5;
                float shines = 1.0; // how much of the block's own light this point gives: a round lamp's glass all of it, its plate a trace
                if (lampLens)
                {
                    float4 lens = BbtsLampLens(i.uv, dUx, dUy, BbtsCabin(i.wp));
                    lens = lerp(lens, float4(0.05, 0.052, 0.055, 0.0), step(0.5, i.form.z)); // the slanted edge is plate, not a squeezed ring
                    texel.rgb = lens.rgb;
                    shines = lerp(lerp(1.0, 0.16, BbtsCabin(i.wp)), 1.0, lens.a);
                }

                // A closed tree crown keeps its faces whole (no leaf holes) and wears small cubes instead.
                bool closedCrown = _Sc_Look2.y > 0.5 && i.leaf.x > 0.5 && i.leaf.x < 1.5;
                if (i.leaf.x > 0.5 && !closedCrown)
                {
                    clip(texel.a - _LeafCutoff);
                }

                // Staged crowns: the screen-door cross-fade at the end of the near range — the near cluster dithers in over the
                // far cube, and the cube dithers out behind it (BbtsCrownNearShare / BbtsIgn in AtmosphereCommon, BbtsCrownCoreGone).
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    clip(BbtsCrownNearShare(i.wp, _WorldSpaceCameraPos) - BbtsIgn(i.positionCS.xy) - 0.0001);
                #else
                    bool farCrown = closedCrown && _Sc_Look2.y > 2.5;
                    if (farCrown)
                    {
                        clip(BbtsIgn(i.positionCS.xy) - BbtsCrownCoreGone(_Sc_Look4, distance(i.wp, _WorldSpaceCameraPos)));
                    }

                    // Plant bodies: a plant with a body shows its crossed picture beyond the bodies' range only.
                    if (BbtsStagedPlant(i.leaf.x))
                    {
                        float3 asksAt = BbtsPlantAsksAt(i.wp, i.leaf.x, normalize(i.wn), i.wt, i.uv.x);
                        clip(BbtsIgn(i.positionCS.xy) - BbtsPlantNearShare(asksAt, _WorldSpaceCameraPos));
                    }
                #endif

                // Calm surfaces — the #3461 fade toward the tile's average colour, here on every natural face at
                // any distance (BbtsLookCalm). The relief and the normal map keep their detail: the light draws the grain.
                // A calm tile is left alone by the look's calm (its slot's mask texel is next to 0); the haze's own softening
                // (`soft`) still reaches it. `hold` = how firmly the look holds the strongest colours back further below.
                float labCalm = BbtsLookCalm(i.skyl.y, i.leaf.x, i.mat) * step(0.5, tileMask);
                float hold = _Sc_LookStyle.x * natural * held;
                // Bark and cactus (mode 4) are ribbed from top to bottom, and dark ribs next to light ones hide which side the sun is
                // on: half of the pattern goes. The slanted strip along an edge shows its tile squeezed, so it takes the mean.
                float ribs = i.skyl.y > 3.5 && i.skyl.y < 4.5 && _Sc_ScreenFx > 0.5 ? natural * held : 0.0;
                labCalm = max(labCalm, max(0.5 * ribs, i.form.z * natural * held * _Sc_ScreenFx));
                labCalm = max(labCalm, 0.68 * built);
                float colourSoft = closedCrown ? 1.0 : max(soft, labCalm);
                // Leaf picture: the small cubes of a near cluster show the leaf tile at a share of its strength
                // (_Sc_LookLeaf.x) instead of the tile's mean alone. A cube stays whole: where the tile has a hole — the
                // gap between two leaves — the mean colour stands, a little darker. The picture fades out with distance,
                // where a leaf is smaller than a pixel and its pattern would only shimmer.
                float leafGap = 1.0;
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    if (_Sc_LookLeaf.x > 0.0)
                    {
                        float leafShare = _Sc_LookLeaf.x * (1.0 - smoothstep(_Sc_LookLeaf.y, _Sc_LookLeaf.z, distance(_WorldSpaceCameraPos, i.wp)));
                        float leafSolid = step(_LeafCutoff, texel.a);
                        colourSoft = max(soft, 1.0 - leafShare * leafSolid);
                        leafGap = 1.0 - _Sc_LookLeaf.w * leafShare * (1.0 - leafSolid);
                    }
                #endif
                if (colourSoft > 0.001)
                {
                    // #3461: fade toward the tile's average colour instead of a coarser mip: the point-filtered mips would
                    // only move their hard bands closer, and the cutout leaves would lose coverage. The atlas holds 32 × 32
                    // tiles of 64 px, so one mip (6, or 5 under Potato's halving mip limit — Sky sends it in
                    // _Sc_DistSoft.w) has exactly one texel per tile: its average, nothing of the neighbour bled in. A
                    // cutout tile's holes are black (the alpha bake cuts a dark ground), so its mean is divided by its
                    // alpha to get the leaves' own colour. The alpha stays untouched — distant trees keep their leaves.
                    float2 cellUv = (floor(uv * 32.0) + 0.5) / 32.0;
                    float4 mean = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, cellUv, max(_Sc_DistSoft.w, _Sc_Look2.x));
                    if (farPicture) // The far picture's own mean (its atlas ignores the presets' mip limit)
                    {
                        mean = SAMPLE_TEXTURE2D_LOD(_Sc_LookPlantFar, sampler_MainTex, (farCell + 0.5) / max(_Sc_LookPlantFarInfo.xy, float2(1.0, 1.0)), _Sc_LookPlantFarInfo.w);
                    }

                    float3 meanRgb = i.leaf.x > 0.5 ? saturate(mean.rgb / max(mean.a, 0.25)) : mean.rgb;
                    texel.rgb = lerp(texel.rgb, meanRgb, colourSoft);
                }

                texel.rgb *= leafGap;
                float3 puff = float3(1.0, 0.0, 0.0);
                if (closedCrown && _Sc_Look2.y < 1.5)
                {
                    // Crown mode B: painted puffs. Mode C (micro blocks) has real small cubes — the mesher gave each its
                    // own shade and tint, the face itself stays flat.
                    puff = BbtsCrownPuffs(i.uv, i.wp, i.wn);
                    texel.rgb *= puff.x;
                }

                #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    if (farCrown)
                    {
                        puff = BbtsCrownFar(i.uv, i.wp, i.wn); // staged crowns: the far picture's painted cubes
                        texel.rgb *= puff.x;
                    }
                #endif

                #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    // A solid plant (a cap, a cactus, a crystal) stands here as its plain form beyond the range of the bodies. Its
                    // tile shows the plant on a black ground, and wrapped round the form that made a black lump with a few
                    // coloured dots. So the form wears what the body wears: the tile's own hue at the brightness of its leaves
                    // (PlantBodies.LeafColour, fitted over the tiles of the solid species).
                    if (_Sc_ScreenFx > 0.5 && i.leaf.x < 0.5 && BbtsStagedPlant(i.leaf.x))
                    {
                        float3 plant = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, (floor(uv * 32.0) + 0.5) / 32.0, max(_Sc_DistSoft.w, _Sc_Look2.x)).rgb;
                        float plantLum = dot(plant, float3(0.299, 0.587, 0.114));
                        float pattern = clamp(dot(texel.rgb, float3(0.299, 0.587, 0.114)) / max(plantLum, 0.01), 0.45, 1.6);
                        texel.rgb = plant * (min(0.22 + 0.8 * plantLum, 0.55) / max(plantLum, 0.01)) * lerp(1.0, pattern, 0.7);
                    }
                #endif

                float3 albedo = texel.rgb;
                if (i.skyl.y > 4.5)
                {
                    // Molten lava surface (mode 5): keep the lava tile untinted — the animated crust is applied
                    // at the emissive step below, so it modulates the GLOW rather than the base colour.
                }
                else if (i.skyl.y > 3.5)
                {
                    // Bark (mode 4): the tree trunk's per-world DARK bark hue (TEXCOORD2.yzw). Forced dark at
                    // the source so it always reads clearly darker than the bright leaf tint. A gentler blend
                    // than leaves keeps the bark grain. Black (no resolver / ship mesh) → keep natural bark.
                    if (dot(i.leaf.yzw, float3(1, 1, 1)) > 0.01)
                    {
                        float lum = dot(albedo, float3(0.299, 0.587, 0.114));
                        albedo = lerp(albedo, lum * i.leaf.yzw * 1.4, 0.72);
                    }
                }
                else if (i.skyl.y > 2.5 && BbtsAccentPick(i.leaf.x) > 3.5)
                {
                    albedo = BbtsDyedBlossom(albedo, i.leaf.yzw); // #4012: a dyed flower — the dye on the blossom only
                }
                else if (i.skyl.y > 2.5)
                {
                    // Player dye (mode 3): a luminance-based recolour applied everywhere (independent of the
                    // flora-tint global), so dyed building blocks read vividly on any world and in caves.
                    float lum = dot(albedo, float3(0.299, 0.587, 0.114));
                    albedo = lerp(albedo, lum * i.leaf.yzw * 1.6, 0.85);
                }
                else if (i.skyl.y > 1.5)
                {
                    // Hull paint (item 32): multiply the per-ship tint (TEXCOORD2.yzw) into the albedo —
                    // the same look as the old tinted-silhouette hull (_Color * tex), independent of the
                    // flora globals so painted ships read identically on planets and in space.
                    albedo *= i.leaf.yzw;
                }
                else if (i.skyl.y > 0.5 && _Sc_FloraTint.a > 0.5)
                {
                    // Per-SPECIES tint from the mesh (TEXCOORD2.yzw) when present; meshes built without a
                    // tint resolver carry black there and keep the planet's uniform global hue.
                    float3 tint = dot(i.leaf.yzw, float3(1, 1, 1)) > 0.01 ? i.leaf.yzw : _Sc_FloraTint.rgb;
                    albedo = BbtsFloraTint(albedo, tint, i.leaf.x); // #2834: blossoms and berries in their own colours
                }

                // The strongest colours of natural faces are held back a little (the look slider; none at candy). A painted hull
                // (mode 2), a dyed block or flower (mode 3) and a painted tile keep the colour their player gave them, a glowing
                // one its light (`hold` is 0 there).
                if (i.mat.a > 0.8 && !lampLens && i.skyl.y < 4.5)
                {
                    // A ship's light strips keep their colour: at full glow the pale cyan of their tile was white.
                    float3 deep = albedo * albedo / max(max(albedo.r, max(albedo.g, albedo.b)), 0.02);
                    albedo = lerp(albedo, deep, BbtsCabin(i.wp));
                }

                if (hold > 0.001)
                {
                    albedo = BbtsHoldChroma(albedo, hold);
                }

                albedo = BbtsPaleGround(albedo, natural * held);
                float3 light = (_Sc_Light.a < 0.5) ? float3(1, 1, 1) : _Sc_Light.rgb;

                float3 gN = normalize(i.wn);
                float eyeDist = distance(_WorldSpaceCameraPos, i.wp);
                #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    // A crystal plant beyond the range of the bodies (known by its glow, ChunkMesher.BlockEmissionSlow): deep in colour,
                    // with light and dark sides and a pale foot, like the cut stone it is near by (PlantBody.shader).
                    if (_Sc_ScreenFx > 0.5 && _Sc_LookGem > 0.5 && abs(i.mat.a - 0.70) < 0.01 && i.leaf.x < 0.5 && BbtsStagedPlant(i.leaf.x))
                    {
                        float top = max(max(albedo.r, max(albedo.g, albedo.b)), 0.02);
                        float3 stone = albedo / top;
                        stone.r += saturate(stone.b - stone.g) * saturate(stone.b - stone.r) * max(0.55 - stone.r, 0.0);
                        float side = floor(atan2(gN.z, gN.x + 1e-4) * 0.9549);
                        float cut = frac(sin(side * 91.7 + dot(floor(i.wp.xz), float2(7.3, 3.1))) * 43758.5453);
                        float foot = saturate(1.0 - frac(i.wp.y) * 2.2);
                        albedo = stone * stone * (top * (0.35 + 0.95 * cut)) + (stone * 0.45 + 0.55) * (0.55 * foot * foot);
                    }
                #endif
                // Black rock keeps a trace of colour to catch the light with, by day and by night; without it a cliff is one flat hole.
                // (Coal has a trace of metal and counts as natural by half only: the doubled share takes it in full.)
                float murk = 0.0;
                if (natural * held > 0.0)
                {
                    albedo = BbtsRockLift(albedo, i.skyl.y, saturate(2.0 * natural) * held, murk);
                }

                float3 T = normalize(i.wt.xyz);
                float3 B = normalize(cross(gN, T) * i.wt.w);
                // The block's own form at this point: every opaque face but a crown, a cutout and lava.
                BbtsForm form = (BbtsForm)0;
                bool formed = !closedCrown && _Sc_Look3.x > 0.0 && i.leaf.x < 0.5 && (i.skyl.y < 4.5 || i.skyl.y > 6.5);
                if (formed)
                {
                    float ground = max(0.8 * built, smoothstep(0.7, 0.9, gN.y) * (ice ? 1.0 : natural * held * BbtsJointShare(i.skyl.y, i.mat)));
                    form = BbtsBlockForm(i.uv, i.form, i.wp, gN, T, B, max(length(dUx), length(dUy)) * 32.0, i.skyl.y, ground);
                }

                // Upright faces differ a little from block to block, so a wall of one material is a pile of stones, not one sheet.
                // (Tops do not: on flat ground a step of a few percent reads as a chequerboard.)
                float upright = 1.0 - saturate(abs(gN.y) * 1.5);
                if (formed)
                {
                    #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                        float3 ownCell = floor(TransformWorldToObject(i.wp - gN * 0.5) + 0.001); // the mesh's own cell: it travels with a wagon
                    #else
                        float3 ownCell = floor(i.wp - gN * 0.5);
                    #endif
                    albedo *= 1.0 + (ice ? 0.17 : 0.10 * natural * held) * (BbtsHash3(ownCell + 3.7) - 0.35) * upright;
                }

                float frost = 0.0; // how frosted this point of an ice block is
                float lake = 0.0;  // 1 on the ice of a frozen lake
                if (ice)
                {
                    float3 toEye = normalize(_WorldSpaceCameraPos - i.wp);
                    float inside = 1.0 - smoothstep(14.0, 28.0, eyeDist);
                    float closed = saturate((1.0 - i.mat.b / BbtsFaceShade(gN)) / 0.45) * (1.0 - i.form.z);
                    float rime = lerp(0.5, BbtsNoise2(i.wp.xz * 2.6 + i.wp.y * float2(1.7, -2.1)).x, 1.0 - smoothstep(30.0, 60.0, eyeDist));
                    // The frozen sea and its bays lie at the sea's height. A plain of ice higher up is snowed over like the slopes;
                    // only where no snow lies does the wind keep patches of it clear.
                    float up = smoothstep(0.5, 0.9, gN.y);
                    float bare = smoothstep(0.42, 0.62, BbtsNoise2(i.wp.xz * 0.045 + 31.0).x);
                    float snowed = _Sc_Surface.z > 0.5 ? smoothstep(0.15, 0.45, _Sc_Surface.y) : 0.0;
                    lake = up * max(1.0 - smoothstep(0.2, 0.5, abs(i.wp.y - _Sc_SeaLevel)), 0.6 * bare * form.whole * (1.0 - closed) * (1.0 - snowed));
                    float hillFrost, lakeFrost = 0.0;
                    float3 hill = BbtsIceHill(albedo, i.wp - gN * 0.01, toEye, up, form.cap, form.edge, rime, closed, inside, hillFrost);
                    if (lake > 0.001)
                    {
                        hill = lerp(hill, BbtsIceLake(albedo, i.wp, toEye, eyeDist, closed, inside, smoothstep(BBTS_SHADE_FLOOR, 0.90, i.skyl.x), lakeFrost), lake);
                    }

                    albedo = hill;
                    frost = lerp(hillFrost, lakeFrost, lake);
                }

                // Far out a tile's relief is smaller than a pixel: the read is saved there (explicit gradients, so it may sit in a branch).
                float4 nrm = float4(0.5, 0.5, 1.0, 0.94);
                float reliefFar = smoothstep(30.0, 45.0, eyeDist);
                UNITY_BRANCH
                if (reliefFar < 1.0)
                {
                    nrm = lerp(SAMPLE_TEXTURE2D_GRAD(_NormalTex, sampler_NormalTex, uv, dUx, dUy), nrm, reliefFar);
                }

                if (farPicture || lampLens)
                {
                    nrm = float4(0.5, 0.5, 1.0, 1.0); // The old tile's relief does not belong to the baked outline or the drawn lens
                }

                float3 tn = nrm.xyz * 2.0 - 1.0;
                tn.xy *= (1.0 - soft) * (1.0 + _Sc_LookStyle.y); // #3461: the relief light calms with the texture detail inside the haze
                // With the ribs' colour calmed, their relief at full strength would stand as black and white bars, so it calms along.
                // The seams and rivets of a built wall go the same way.
                float ribCalm = (i.skyl.y > 3.5 && i.skyl.y < 4.5) ? max(0.65 * labCalm, 0.45 * ribs) : 0.70 * built;
                tn.xy *= 1.0 - ribCalm;
                nrm.a = lerp(nrm.a, 1.0, ribCalm);
                // A closed crown takes its puffs' tilt instead of the leaf tile's relief; every other opaque
                // face gets the block's rounded border and its joints (BbtsBlockForm) on top of its own relief.
                float jointShade = 1.0;
                float edgeLift = form.edge; // how far the point lies on a block's rounded border
                if (closedCrown)
                {
                    tn.xy = puff.yz;
                }
                else if (formed)
                {
                    tn.xy = tn.xy * (1.0 - 0.6 * form.edge) + form.tilt;
                    // A built face (metal, glass, a framed tile) keeps its rounded border but hardly a joint: its tile draws its own
                    // frame, and both together read as a wire grid. Ice has none. On a wall the joint is a full
                    // crease; on flat ground, where a whole field of them lies in view, a trace of one, or sand and earth read as
                    // paving stones; snow lies over its joints.
                    float share = ice || crystal ? 0.0 : lerp(lerp(0.3, 0.22, built), 1.0, BbtsJointShare(i.skyl.y, i.mat));
                    float dark = _Sc_Look3.y;
                    jointShade = 1.0 - saturate(dark * form.crease * share * lerp(snow ? 0.10 : 0.22, 0.95, upright));
                    // Contact: where a block meets the ground or the next block's side, the shade gathers in the last third of the face.
                    // It comes on top of the mesher's wide, weak ramp and stays out of open ground.
                    float closed = saturate((1.0 - i.mat.b / BbtsFaceShade(gN)) / 0.45) * (1.0 - i.form.z);
                    jointShade *= 1.0 - saturate(0.56 * closed * closed);
                }

                float3 N = normalize(tn.x * T + tn.y * B + tn.z * gN);
                // Fine grain on natural faces (the tile gives the colour, the grain the surface).
                if (_Sc_Look3.z > 0.0)
                {
                    albedo *= BbtsLookGrain(i.wp - gN * 0.01, 1.6 * _Sc_Look3.z * BbtsLookNatural(i.skyl.y, i.mat), distance(_WorldSpaceCameraPos, i.wp));
                }

                float3 L = normalize(_Sc_SunDir.xyz);
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float ndl = saturate(dot(N, L));
                float sky = saturate(i.skyl.x);

                // #2398: wet ground after rain, snow caps after snowfall — upward, skylit faces only (not the lava
                // surface, whose glow is the point). Adjusts the albedo and the material gloss in place.
                float glossIn = i.mat.r;
                float snowCap = 0.0;
                if (i.skyl.y < 4.5)
                {
                    float3 bare = albedo;
                    snowCap = BbtsWeatherSurface(albedo, glossIn, i.wp, gN, sky);
                    if (ice)
                    {
                        // Snow stays on the slopes; the wind keeps a frozen lake swept, so it reads as ice.
                        float stays = lerp(1.0, 0.12, lake);
                        albedo = lerp(bare, albedo, stays);
                        snowCap *= stays;
                    }
                }

                // Sun shadow map (URP main light): 1 where lit, →0 in shadow. Only the direct-sun terms are
                // shadowed (ambient/sky fill + emissive stay), so shadowed faces dim but never go black.
                // #1518: the lookup only feeds terms multiplied by ndl*sky, so a face turned away from the sun
                // or without skylight (caves, interiors — about half of all voxel faces) skips the soft-shadow
                // tent filter entirely; the branch is per-face coherent and the result is identical.
                // #1612: blended toward "lit" by the URP shadow-distance fade, so the shadow map's edge dissolves
                // instead of marching across the terrain as a hard line at the preset distance (40/70/110 m).
                float shadow = (ndl * sky > 0.0)
                    ? lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp)), 1.0, GetMainLightShadowFade(i.wp))
                      * BbtsCloudShade(i.wp) // #2394: drifting cloud shadows ride the same direct-sun term
                    : 0.0;

                // Per-vertex AO (mesher, in .b) widened to a visible contact-shadow range, then multiplied by
                // the texture-scale cavity AO (normal map alpha). Diffuse-only — spec/reflection stay crisp.
                float faceAo = lerp(0.62, 1.0, i.mat.b) * lerp(1.0, closedCrown ? 1.0 : nrm.a, 0.6) * jointShade;
                // #1457 (open sky 0.70 → 0.78), #1611 (sealed end 0.26 → 0.32), #3265: the sky ambient ramp of AtmosphereCommon —
                // unchanged from the shade floor up, almost nothing in a sealed cave or tunnel (0.02), where the flat dark
                // floor below, the lamps and the torches are what is left. Dark, never pitch black.
                float amb = BbtsSkyAmbient(sky);
                // #1608: the shadow map owns "is the sun blocked". The mesher skylight gates the direct sun (and the
                // specular below) at half weight only — saturate(sky*2) — so partially covered ground keeps the sun
                // spots the foliage alpha-clip punches through a canopy (dappled light), instead of the skylight
                // zeroing them before the shadow map ever gets a say.
                float sunOpen = saturate(sky * 2.0);
                // #2814: indoors the fill — and the small flat floor with it — takes the home's colour (warm white by
                // day, amber in the evening; white on a station and wherever nothing set it).
                float3 indoorCol = BbtsIndoorColor();
                float indoorShare = _Sc_Indoor * (1.0 - sky);
                // In a parked ship the lamps do the lighting. The flat fills — the sky's light under a roof and the interior
                // fill — together were as bright as the lamps and left no light and no dark; they keep what it takes to see
                // every device. Deck and hull under the open sky are not the cabin.
                float cabin = BbtsCabin(i.wp + gN * 0.25) * saturate((0.95 - sky) * 3.0);
                amb *= 1.0 - 0.74 * cabin;
                indoorShare *= 1.0 - 0.62 * cabin;
                // BbtsWorldLight is the plain light * (amb + 0.5 * ndl * sunOpen * shadow) at an amount of 0.
                // #4361, indirect light (desktop High): Unity's traced light — the sky through openings, the sun's bounce,
                // the glow of blocks — takes the place of most of the two flat fills, the sky ambient and the indoor fill. The
                // night's cool fill below stays. Without the keyword (every other tier, every camera without the light)
                // the share is 0, and a product with 1 and a sum with 0 are exact: the classic picture to the bit.
                // #4371, the shade under the traced light: the two flat fills keep a share (_Sc_IndirectLight.z) — the
                // traced sky alone left a forest floor at about a quarter of its old light, a wall in open shade at half —
                // and the traced light is spared part of the mesher's edge shade (.w): it is already weaker in a corner,
                // and the full edge shade on top darkened corners twice. The numbers: IndirectLightRules (Client.Core).
                float giShare = 0.0;
                float giBlockLight = 1.0;
                float giKeep = 1.0;
                float3 giLight = float3(0.0, 0.0, 0.0);
                #if defined(_SCREEN_SPACE_IRRADIANCE)
                    // The rays do not know a parked ship's hull: they would light its cabin like open ground, so there is none of it there.
                    giShare = saturate(_Sc_IndirectLight.x) * (1.0 - cabin);
                    giBlockLight = lerp(1.0, _Sc_IndirectLight.y, giShare);
                    giKeep = lerp(1.0, saturate(_Sc_IndirectLight.z), giShare);
                    // Everything below is multiplied by faceAo; the traced light gets lerp(faceAo, 1, spare) instead.
                    giLight = SampleScreenSpaceGI(i.positionCS.xy, GetInvPreExposureMultiplier())
                        * (giShare * lerp(faceAo, 1.0, saturate(_Sc_IndirectLight.w)) / max(faceAo, 0.05));
                #endif
                // By day the sides of a block part: in the shade the ones toward the sun's half of the sky get more of its light and
                // the ones turned away less, whatever the sun does not reach lies a tenth deeper in it, and an upright face in the sun
                // takes more of it than the ground. The relief and the rounded edges follow, so form shows without a shadow as
                // well, and the shade keeps enough of its light for a wall to show its pattern.
                float byDay = _Sc_LookDay.x * _Sc_Look.x;
                float flatSun = length(L.xz);
                float toward = dot(N.xz, L.xz) / max(flatSun, 1e-3) * saturate(flatSun * 4.0);
                float skyForm = 1.0 + byDay * ((toward > 0.0 ? 0.24 : 0.12) * toward - 0.10 * sunOpen * (1.0 - shadow));
                float sunForm = 1.0 + byDay * 0.24 * upright;
                float3 col = albedo * (BbtsWorldLight(light, amb * giKeep * skyForm, BbtsSunFacing(ndl) * sunOpen * shadow * sunForm, gN) + giLight + BbtsDarkFloor() * lerp(float3(1, 1, 1), indoorCol, saturate(indoorShare))) * faceAo;
                col += albedo * indoorCol * (indoorShare * 0.5 * giKeep) * faceAo;

                // Night/atmosphere ambient floor: a faint cool fill on open-sky faces, strongest when the sun
                // light is weak (night/storm) and fading out toward day, so worlds read as dim atmospheric blue
                // at night instead of crushing to pure black. Independent of the (near-black) night sky colour
                // and the sun tint; gated by skylight so caves/interiors stay dark and still need a lamp.
                float3 nightFill = BbtsNightFill(light, N, sky);
                col += albedo * nightFill * faceAo;
                col += BbtsBlackStoneSky(albedo, N.y, i.skyl.y, byDay) * (murk * sky * faceAo);

                // perceptual smoothness (0 = matte .. 1 = mirror), wet/snow-adjusted (#2398); candy polishes what already shines
                float gloss = saturate(glossIn + _Sc_LookStyle.z * smoothstep(0.15, 0.5, glossIn));
                float metal = i.mat.g;            // metallic (0 = dielectric .. 1 = metal)
                float rough = clamp(1.0 - gloss, 0.045, 1.0);

                // Specular: Unity's stable GGX form (no NaN at low roughness), tinted by the metallic F0
                // (0.04 dielectric → albedo for metals). Tight, bright glints on smooth/metal faces feed the bloom.
                float3 H = normalize(L + V);
                float nh = saturate(dot(N, H));
                float lh = saturate(dot(L, H));
                float r2 = rough * rough;
                float dterm = nh * nh * (r2 - 1.0) + 1.00001;
                float specTerm = r2 / ((dterm * dterm) * max(0.1, lh * lh) * (rough * 4.0 + 2.0));
                float3 F0 = lerp(float3(0.04, 0.04, 0.04), albedo, metal);
                col += light * F0 * (specTerm * ndl * sunOpen * shadow);
                // Brushed metal and ice also spread the sun in a wide, soft sheen around that glint.
                if (_Sc_ScreenFx > 0.5 && (metal > 0.3 || ice))
                {
                    float sheen = nh * nh;
                    sheen *= sheen;
                    sheen *= sheen;
                    col += light * (ice ? (0.04 + 0.03 * lake).xxx : F0 * 0.55) * (sheen * saturate(ndl * 2.0) * sunOpen * shadow);
                }

                // #2401: caustics on the sea floor while the camera is under water.
                col += albedo * light * (BbtsCaustics(i.wp, gN, sky) * 0.7);

                // #2403: thin, translucent things let the sun through — leaves and plants glow when the sun is behind
                // them (a wrap-lit back-light term, strongest looking into a low sun), so a canopy reads as foliage,
                // not as painted cubes. Skylit faces only; the shadow map keeps a shaded crown dark.
                // #2519: a torch or lantern (cutout code 2) is a cutout, not a leaf — no sun glowing through it.
                bool rigidProp = i.leaf.x > 1.5 && i.leaf.x < 2.5;
                bool translucent = !rigidProp && !closedCrown && (i.leaf.x > 0.5 || (i.skyl.y > 0.5 && i.skyl.y < 1.5));
                if (translucent)
                {
                    float back = pow(saturate(dot(-V, L)), 3.0);
                    float wrap = saturate(dot(N, L) * 0.5 + 0.5);
                    col += albedo * light * (back * 0.45 + wrap * 0.12) * sunOpen * shadow * sky;
                }

                // Light goes some way into ice: a low sun behind a block of it makes it glow from within, and its frost and the
                // snow (its own gloss, ChunkMesher) glint here and there in the sun.
                if (ice)
                {
                    float through = pow(saturate(dot(-V, L)), 2.0) * 0.5 + saturate(0.35 - 0.5 * dot(N, L)) * 0.35;
                    col += albedo * light * (through * sunOpen * lerp(0.4, 1.0, shadow) * (1.0 - 0.6 * frost));
                }

                if (_Sc_ScreenFx > 0.5 && eyeDist < 25.0 && ndl * shadow > 0.0
                    && (snowCap > 0.3 || ((ice || snow) && gN.y > 0.5)))
                {
                    col += light * (BbtsFrostGlint(i.wp - gN * 0.01, V, eyeDist) * 0.9 * ndl * shadow * sunOpen);
                }

                // Rim light — a closed crown's puffs catch a warm edge where they turn away from the eye,
                // strongest looking toward the sun.
                if (closedCrown && _Sc_Look3.w > 0.0)
                {
                    float rim = pow(1.0 - saturate(dot(N, V)), 3.0) * (0.35 + 0.65 * saturate(dot(-V, L) * 0.5 + 0.5));
                    col += albedo * light * (_Sc_Look3.w * rim) * sunOpen * sky;
                }

                // A rounded edge catches the light: the sun where it is turned to it — warm and strongest looking into a low sun — and
                // the open sky everywhere else, so a block keeps its outline in the shade too.
                float3 edgeCol = EdgePale(albedo, natural * held);
                if (edgeLift > 0.0)
                {
                    const float3 lumW = float3(0.2126, 0.7152, 0.0722);
                    float into = saturate(dot(-V, L));
                    float3 glowHue = _Sc_FogSun.rgb / max(dot(_Sc_FogSun.rgb, lumW), 1e-3) * dot(light, lumW);
                    float3 edgeSun = lerp(light, glowHue, 0.5 * into * into * saturate(_Sc_FogSun.a * 2.0));
                    float gain = _Sc_Look3.w * edgeLift;
                    float3 add = edgeCol * edgeSun * (gain * 1.5 * (1.0 + 0.9 * into * into)
                        * smoothstep(0.05, 0.60, BbtsSunFacing(ndl)) * shadow * sunOpen);
                    add += edgeCol * _Sc_AmbSky.rgb * (gain * 1.2 * sky * lerp(0.35, 1.0, byDay) * saturate(0.65 + 0.35 * N.y));
                    col += BbtsEdgeLight(add, col, albedo, (ice ? 0.5 : 1.0));
                }

                // Environment reflection of the sky colour, roughness-aware: metals reflect strongly (tinted by
                // F0) even head-on, dielectrics mostly at grazing angles (Fresnel). Additive, faded by skylight.
                // #3057: inside a ship or base room (High, desktop) the room itself is reflected instead — no skylight
                // gate there, a polished floor shows the lamps and walls around it.
                // On Medium and High the mirrored sky has a horizon, a zenith and the lit ground below, so metal and wet rock show
                // a bright and a dark side instead of one flat colour; a matt face mirrors too little for it to show.
                float3 mirrorDir = reflect(-V, normalize(lerp(N, gN, 0.75 * cabin * saturate(metal * 1.4))));
                float3 envCol = (_Sc_Sky.a < 0.5) ? light : _Sc_Sky.rgb;
                if (_Sc_ScreenFx > 0.5 && gloss > 0.10 && _Sc_Sky.a >= 0.5)
                {
                    envCol = BbtsMirrorWorld(mirrorDir, _Sc_Sky.rgb, _Sc_AmbGround.rgb * 0.45, rough);
                }

                float envShare = sky;
                float envGain = lerp(0.5, 0.8, metal);
                if (_Sc_RoomProbe.w > 0.001)
                {
                    float roomW = BbtsRoomWeight(i.wp);
                    if (roomW > 0.0)
                    {
                        envCol = lerp(envCol, BbtsRoomReflection(i.wp, mirrorDir, rough), roomW);
                        envShare = lerp(sky, 1.0, roomW);
                        envGain = lerp(envGain, 1.0, roomW); // a polished floor carries the lamps and light strips above it
                    }
                }

                float nv = saturate(dot(N, V));
                float fres = pow(1.0 - nv, 5.0);
                float gr = 1.0 - rough;
                float3 Fr = F0 + (max(float3(gr, gr, gr), F0) - F0) * fres;
                Fr += ice ? 0.05 + 0.25 * pow(1.0 - nv, 3.0) : 0.0; // wet-looking even where one looks straight at it
                if (cabin > 0.001)
                {
                    // Polished steel mirrors far more than its dark tile says. Where there is no picture of the room it mirrors
                    // the lamps' light from above and the dark from below, never the sky outside.
                    float known = _Sc_RoomProbe.w > 0.001 ? _Sc_RoomProbe.w : 0.0;
                    float3 lampsAbove = i.bl * (0.10 + 0.55 * smoothstep(-0.2, 0.9, mirrorDir.y));
                    envCol = lerp(envCol, lampsAbove, cabin * (1.0 - known));
                    envShare = lerp(envShare, 1.0, cabin);
                    Fr += 0.16 * cabin * saturate(metal * 1.4) * float3(0.96, 0.98, 1.0);
                }

                col += envCol * Fr * (saturate(gloss) * envShare * envGain);

                // Lava surface (mode 5) flows: a slow procedural crust redistributes the glow — dark cooled
                // slabs drift over bright cracks (viscous, ~1/3 water speed; average brightness ≈ unchanged so
                // bloom stays balanced). Procedural on world XZ + time because atlas UVs can't scroll.
                float lavaGlow = 1.0;
                float2 crust = float2(1.0, 0.0);
                if (i.skyl.y > 7.5)
                {
                    // #4444 FAILING LAMP (mode 8): a wreck's dying lamp glows dimly and now and then blinks bright —
                    // at most three brightness changes a second, steady under "Reduce flashes" (FailingLamp.hlsl).
                    // The cell (a hair inside the face) gives every face of one lamp the same clock.
                    lavaGlow = BbtsFailingLampGlow(floor(i.wp - gN * 0.01), _Time.y, _Sc_FlickerScale);
                }
                else if (i.skyl.y > 6.5)
                {
                    // TORCH FLAME (mode 7): an open flame never burns steady. Two detuned sine bands plus a
                    // sharper occasional gust give an irregular flicker, and the phase is offset by the torch's
                    // own world position so a row of them along a wall flickers out of step instead of pulsing
                    // in unison. Averages slightly above 1.0 so a torch-lit room does not read dimmer than one
                    // lit by a steady lamp.
                    float seed = i.wp.x * 12.9898 + i.wp.z * 78.233 + i.wp.y * 37.719;
                    float ft = _Time.y;
                    float flick = 0.62 * sin(ft * 11.0 + seed)
                                + 0.28 * sin(ft * 19.7 + seed * 1.7)
                                + 0.34 * smoothstep(0.72, 1.0, sin(ft * 5.3 + seed * 0.7)); // the occasional gust
                    lavaGlow = clamp(1.0 + 0.34 * flick, 0.55, 1.7);
                }
                else if (i.skyl.y > 5.5)
                {
                    // Falling-lava flank (mode 6): a hot bright streak racing straight DOWN the face (faster than
                    // the creeping surface crust — molten rock in free fall).
                    lavaGlow = BbtsLavaFall(i.wp, _Time.y, fineLava);
                }
                else if (i.skyl.y > 4.5)
                {
                    UNITY_BRANCH // ?: would work out both: the lower tiers must not pay for the floes
                    if (fineLava)
                    {
                        crust = BbtsLavaFloes(i.wp.xz, _Time.y, eyeDist);
                    }
                    else
                    {
                        crust = BbtsLavaCrust(i.wp.xz, _Time.y);
                    }

                    lavaGlow = crust.x;
                }
                else if (i.mat.a > 0.01 && ((i.skyl.y > 0.5 && i.skyl.y < 1.5) || (i.leaf.x > 2.5 && i.leaf.x < 4.5)))
                {
                    // #2822: a glowing plant or mushroom (flora tint, or a cross plant) breathes slowly. Crystals, ores,
                    // machines and dyed glow blocks are not flora and stay steady.
                    // #2858: and it fades to about a quarter in daylight — full at dusk, at night and out of the sky's
                    // reach (FloraAccent.hlsl). L.y is the sun's height; the haze re-add below reuses lavaGlow, so it fades too.
                    // In the dark it shines half as strong again, like the plant's body (PlantBody.shader).
                    float awake = BbtsPlantGlowDaylight(L.y, sky); // 0.25 in full daylight ... 1 in the dark
                    lavaGlow = BbtsGlowBreath(i.wp) * awake * (1.0 + 0.55 * saturate(awake * 1.3333 - 0.3333));
                }
                float3 glowCol = albedo;
                if (fineLava)
                {
                    // The melt glows in the lava's own hue, taken from its tile's mean: orange under its skin, red only where it cools
                    // beside the crust, toward yellow in the seams. The crust is dark rock, lit like rock.
                    float3 w = float3(0.2126, 0.7152, 0.0722);
                    float3 mean = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, (floor(uv * 32.0) + 0.5) / 32.0, max(_Sc_DistSoft.w, _Sc_Look2.x)).rgb;
                    float3 hue = saturate(mean / max(max(mean.r, max(mean.g, mean.b)), 0.02));
                    float3 ember = hue * hue;
                    float3 melt = saturate(hue * lerp(hue, float3(1.0, 1.0, 1.0), 0.75) + float3(0.0, 0.06, -0.06));
                    float3 seam = saturate(melt + float3(0.0, 0.26, 0.04));
                    float shore = saturate((1.0 - i.mat.b) * 2.2);
                    lavaGlow *= 1.0 + 1.3 * shore * shore * (1.0 - crust.y); // the melt works hottest against its shore
                    glowCol = lerp(ember, melt, smoothstep(0.02, 0.26, lavaGlow));
                    glowCol = lerp(glowCol, seam, smoothstep(0.35, 1.25, lavaGlow));
                    float level = dot(col, w) / max(dot(albedo, w), 0.02);
                    albedo = lerp(glowCol * 0.35, float3(0.040, 0.034, 0.036) * lerp(0.7, 1.4, saturate(nrm.a)), crust.y);
                    col = albedo * level;
                }
                else if (crystal)
                {
                    // A crystal block shines from inside: its upright faces are lighter toward their middle, and its free edges only a
                    // step lighter than the face — a white rim would frame every block. Its top keeps the plain glow: on a crystal
                    // world the whole ground is crystal.
                    float2 off = abs(frac(i.uv * 32.0) - 0.5) * 2.0;
                    float heart = upright * (1.0 - smoothstep(0.1, 1.0, max(off.x, off.y)));
                    glowCol = lerp(albedo, saturate(albedo * 1.3 + 0.22), max(0.55 * edgeLift, 0.20 * heart));
                    lavaGlow = 1.0 + 0.2 * upright + 0.15 * heart + 0.35 * edgeLift;
                }

                #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    if (_Sc_ScreenFx > 0.5 && i.leaf.x < 0.5 && BbtsStagedPlant(i.leaf.x))
                    {
                        // A glowing plant far off keeps its form: it shines from its middle and its top, like the body near by.
                        float turned = saturate(dot(gN, V));
                        lavaGlow *= lerp(0.30, 1.0, turned * turned) * lerp(0.6, 1.1, frac(i.wp.y));
                    }
                #endif

                col += glowCol * i.mat.a * (3.0 * lavaGlow * shines); // HDR overdrive: push emitters past white so ACES + bloom give a real glow

                // Placed coloured lights (flood-filled per-vertex, TEXCOORD3): illuminate this surface in
                // their colour, regardless of sun/skylight, so lamps light caves + night builds. The baked
                // dominant direction (TEXCOORD4) lets us shade them like the sun — N·L diffuse shaping + a
                // GGX glint + normal-map relief — so lamps sculpt the surface instead of flat-washing
                // it. A fill floor keeps faces the light wrapped around lit; bright enough to feed the bloom.
                // #2820: the cosiness slider lifts the light islands a little at its warm end.
                // (#4361: giBlockLight is the share of this baked light that stays while the traced light carries the
                // glow of lamps and lava itself — 1 without it.)
                // Planks, bricks and cut stone are no wild ground (`natural` counts them in): a room keeps its lamp light up to the window.
                float wildGround = natural * held * BbtsJointShare(i.skyl.y, i.mat) * (1.0 - cabin);
                float3 bl = BbtsLampLight(i.bl, i.wp, BbtsLampSky(i.bl, sky, wildGround)) * giBlockLight;
                bl = lerp(bl, BbtsCabinLamp(bl, i.bl), cabin);
                // Dark natural rock in a lava field: how far this point is one (0 anywhere else).
                float flatTop = smoothstep(0.5, 0.9, gN.y);
                float meltRock = natural * held * saturate(_Sc_LookGlowHaze.a * 1.5) * BbtsMolten(_Sc_LookGlowHaze.rgb)
                    * (1.0 - smoothstep(0.08, 0.26, dot(albedo, float3(0.2126, 0.7152, 0.0722))));
                float molten = BbtsMolten(bl); // asked before the hue is evened out: a fire plant's light is no lake of melt
                meltRock *= 1.0 - BbtsLampHue(i.bl).a; // a torch or a lantern keeps its own gold and its reach
                bl = BbtsMeltOnRock(bl, max(i.bl.r, max(i.bl.g, i.bl.b)), flatTop, meltRock);
                // Under the open sky the day outshines a lamp, a crystal and a glowing plant: they leave a hint of their colour at their
                // foot and no more, or a few mushrooms dye a whole hill. Melt stays strong at any hour. At night the light of all
                // natural things carries farther; rooms, caves and everything under cover keep theirs.
                float openDay = BbtsLampDay() * _Sc_Look.x * smoothstep(0.40, 0.95, sky);
                float openNight = (1.0 - BbtsLampDay()) * _Sc_LookDay.y * _Sc_Look.x * smoothstep(0.40, 0.95, sky);
                float blPeak = max(bl.r, max(bl.g, bl.b));
                bl *= lerp(1.0, lerp(0.32, 1.0, molten), openDay);
                // Pale sand beside melt and fire plants already gives the day back: the full glow on top would burn into a yellow hole.
                float paleDay = openDay * smoothstep(0.06, 0.30, dot(albedo, float3(0.2126, 0.7152, 0.0722)));
                bl *= lerp(float3(1.0, 1.0, 1.0), float3(1.0, 0.55, 0.60) / (1.0 + 7.0 * blPeak), paleDay * saturate(bl.r / max(blPeak, 1e-4)));
                // The pool of a golden lamp has its own fall-off (BbtsLampLight) and is not lifted at its rim.
                float golden = max(BbtsLampHue(i.bl).a, BbtsLampRim(i.bl) * openNight);
                // The traced light knows no pool either: a small lamp is too weak in it to stand out against the night.
                bl *= lerp(1.0, max(giBlockLight, 0.80) / max(giBlockLight, 1e-3), openNight * golden);
                bl *= 1.0 + openNight * 1.3 * saturate(1.15 - 1.6 * blPeak) * (1.0 - golden)
                    + lerp(0.45 * saturate(_Sc_LookGlowHaze.a * 1.5), lerp(1.10, 0.25, flatTop), meltRock) * molten; // rock beside a lake takes it on its walls
                // The joints and the relief shade lamp light as they shade the sky's, and in a cabin the closed-in corners do.
                bl *= jointShade * lerp(1.0, closedCrown ? 1.0 : nrm.a, 0.35) * lerp(1.0, lerp(0.62, 1.0, i.mat.b), cabin);
                bl.g += 0.12 * bl.r * saturate(bl.r * 1.6) * molten; // close to the melt its light turns from red to orange
                // Black rock shows the colour of such light on its rough, dusty skin although it gives back hardly any light of its own.
                float3 blAlbedo = albedo;
                if (natural * held > 0.0 && i.skyl.y < 4.5)
                {
                    float wild = natural * held * lerp(1.0, molten, openDay);
                    float around = saturate(_Sc_LookGlowHaze.a * 1.5);
                    blAlbedo += max(0.15 - dot(albedo, float3(0.2126, 0.7152, 0.0722)), 0.0) * wild * around;
                    blAlbedo *= 1.0 + 0.8 * wild * sky * byDay * saturate(1.0 - paleDay);
                }

                // The eye takes a golden lamp for white light as soon as a surface has a colour of its own: an orange wall and brown
                // earth keep theirs in it instead of turning red. Grey stone and steel take the gold.
                if (golden > 0.0)
                {
                    float vivid = 1.0 - min(albedo.r, min(albedo.g, albedo.b)) / max(max(albedo.r, max(albedo.g, albedo.b)), 0.02);
                    bl = lerp(bl, dot(bl, float3(0.2126, 0.7152, 0.0722)).xxx * float3(1.16, 1.00, 0.70), 0.75 * golden * vivid * vivid * (1.0 - cabin));
                }

                float blLen = length(i.blDir);
                if (blLen > 0.01)
                {
                    float3 blL = i.blDir / blLen;
                    float blNdl = saturate(dot(N, blL));
                    // Near the lamp its direction shapes the room; far from it the light has bounced about and fills evenly.
                    float blFill = lerp(0.72, 0.60, _Sc_Look.x * saturate(max(bl.r, max(bl.g, bl.b))));
                    // The direction is one per face. In the dark, where a weak light is all there is, that would draw a pool as tiles.
                    blFill = lerp(blFill, 0.80, openNight * saturate(1.3 - 2.0 * blPeak));
                    // Around a golden lamp at night the sides that face it stand out and those that turn away fall into the dark. Every
                    // side that sees the lamp at all takes it in full, so the ground shows one pool; the relief still catches it.
                    float facing = dot(gN, blL);
                    float turned = smoothstep(-0.55, 0.40, facing) + dot(N, blL) - facing;
                    blNdl = lerp(blNdl, saturate(turned), openNight * golden);
                    blFill = lerp(blFill, 0.50, openNight * golden);
                    col += blAlbedo * bl * (blFill + (1.0 - blFill) * blNdl) * 2.0;
                    // The rounded edge catches a lamp, a lava lake or a crystal as it catches the sun.
                    float3 blEdge = bl * (edgeCol + (blAlbedo - albedo) * 0.5) * (_Sc_Look3.w * 1.5 * edgeLift * smoothstep(0.05, 0.60, blNdl));
                    col += BbtsEdgeLight(blEdge, col, albedo, lerp(1.0, 5.0, molten));

                    float3 blH = normalize(blL + V);
                    float blNh = saturate(dot(N, blH));
                    float blLh = saturate(dot(blL, blH));
                    float blDterm = blNh * blNh * (r2 - 1.0) + 1.00001;
                    float blSpec = r2 / ((blDterm * blDterm) * max(0.1, blLh * blLh) * (rough * 4.0 + 2.0));
                    col += bl * F0 * (blSpec * blNdl);
                }
                else
                {
                    col += blAlbedo * bl * 2.0; // no direction baked (uniform/none) → flat fallback
                }

                if (_Sc_LookGlowHaze.a > 0.001 && i.skyl.y < 4.5)
                {
                    float hot = BbtsMolten(_Sc_LookGlowHaze.rgb);
                    float reach = lerp(1.0, lerp(0.20, 1.0, hot), openDay) * (1.0 + 0.8 * hot) * (1.0 - cabin); // a parked ship's hull keeps it out
                    col += blAlbedo * GlowFromBelow(i.wp, N) * (faceAo * reach * (1.0 - 0.45 * hot));
                    // The edges take it from any side: the rims of a cliff over a lava lake stand out in its colour.
                    col += lerp(edgeCol, blAlbedo, 0.6) * GlowFromBelow(i.wp, float3(0.0, 0.0, 0.0)) * (edgeLift * hot * 1.8 * (1.0 - cabin));
                }

                // #3229: the suit headlamps — an LED beam with inverse-square falloff and the surface's own glint.
                col += BbtsHeadlamps(i.wp, N, V, albedo, F0, rough);

                // VFX overhaul (#2152): muzzle flashes, plasma bolts and explosions light the terrain (8 FX lights).
                col += BbtsFxLights(i.wp, N, albedo);

                // #4348: snow never glares — the light on a snowed face is limited; what the block itself emits is not.
                if (snowCap > 0.0)
                {
                    float3 ownGlow = glowCol * i.mat.a * (3.0 * lavaGlow * shines);
                    col = BbtsSnowLight(col - ownGlow, albedo, snowCap) + ownGlow;
                }

                // Cabin light: white furniture under the lamps keeps its shading and its joints …
                if (i.mat.a < 0.3)
                {
                    float onFace = 2.0 * max(bl.r, max(bl.g, bl.b)) + max(light.r, max(light.g, light.b)) * _Sc_Look.w * ndl * sunOpen * shadow;
                    col *= BbtsPaleIndoors(albedo, onFace, max(cabin, _Sc_Indoor * (1.0 - sky)));
                }

                // … and a strong emitter's face under cover its tile, instead of burning out.
                col = BbtsLookCabinLimit(col, i.mat.a, bl, sky, lampLens ? cabin : 0.0);

                // The shared haze (AtmosphereCommon, #2393/#2406): distance veil + height fog toward the sky colour,
                // warmed toward the sun. Blends in shader space so it only tints distant terrain — it never darkens
                // the frame like a full-screen pass. The mesher skylight keeps caves clear of the height fog.
                if (_Sc_Fog.w > 0.5)
                {
                    float4 hz = BbtsHaze(i.wp, sky, 1.0); // #3271/#3272: amount + colour (mist, cloud band) in one pass
                    float haze = hz.a;
                    col = lerp(col, hz.rgb, haze);

                    // #1748: a beacon must outlast the haze. The emission above went into `col` BEFORE this
                    // lerp, so a warning light on a far tower faded exactly like the rock beside it. Half the
                    // glow comes back in proportion to the haze: rock still dissolves into the sky, a light
                    // still reads as a light at the edge of the view.
                    col += glowCol * i.mat.a * (3.0 * lavaGlow) * haze * 0.5;
                }

                // #2153: the scanner's wave rolls over the terrain after the haze, so it reads at any distance.
                col += BbtsScanWave(i.wp);

                col = BbtsAtmoDebug(col, i.wp, gN, sky); // capture diagnostics only (0 in play)
                if (_Sc_AtmoDebug > 4.5 && _Sc_AtmoDebug < 5.5)
                {
                    col = i.bl; // capture diagnostics: the baked block light as the mesher wrote it
                }

                return half4(col, 1);
            }
            ENDHLSL
        }

        // Cast the sun's shadows into the main-light shadow map (URP). Foliage punches holes via alpha-clip.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_instancing // Staged crowns: the near clusters cast the near shadows
            #pragma instancing_options procedural:BbtsCrownInstance
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "AtmosphereCommon.hlsl" // #2397: the shadow follows the swaying leaves

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            // Must match the forward pass's UnityPerMaterial layout exactly (SRP Batcher requirement).
            CBUFFER_START(UnityPerMaterial)
                float _LeafCutoff;
            CBUFFER_END

            float3 _LightDirection; // set by URP while rendering the shadow map (a global, not a material property)

            #include "GpuInstances.hlsl" // #4046: on a buffer draw the instance comes from the graphics card
            void BbtsCrownInstance()
            {
                #if defined(BBTS_GPU_INSTANCES)
                    BBTS_GPU_INSTANCE(inst)
                #endif
            }

            struct SAttr { float4 positionOS : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 sky : TEXCOORD1; float4 leaf : TEXCOORD2; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct SVary { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float cut : TEXCOORD1; float3 wp : TEXCOORD2; }; // cut = the cutout code, wp = the world position

            SVary shadowVert(SAttr v)
            {
                SVary o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float tintMode = fmod(v.sky.y, 16.0);
                wp += BbtsBlockSway(wp, v.leaf.x, tintMode, v.sky.x, frac(v.uv.y * 32.0)); // #2519: same sway as the forward pass
                // … and the same flutter (the near clusters of staged crowns only, as in the forward pass)
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    wp += BbtsCrownFlutter(wp, v.leaf.x, v.color.r);
                #else
                    if (_Sc_Look2.y < 2.5)
                    {
                        wp += BbtsCrownFlutter(wp, v.leaf.x, v.color.r);
                    }
                #endif
                o.wp = wp;
                float3 wn = TransformObjectToWorldNormal(v.normal);
                float3 caster = wp;
                #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    // Staged crowns: between the end of the clusters' own shadows and the end of their range the far cube casts while the
                    // cluster inside it is what one sees, so whole crowns stood in their own shadow there. The cube casts
                    // from a block deeper along the light: the cluster lies in the sun, the shadow on the land stays.
                    if (_Sc_Look2.y > 2.5 && v.leaf.x > 0.5 && v.leaf.x < 1.5)
                    {
                        caster -= _LightDirection * (1.1 * saturate(2.0 * (_Sc_Look4.x - distance(wp, _Sc_LookEye.xyz)) + 1.0));
                    }
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(caster, wn, _LightDirection));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                o.uv = v.uv;
                o.cut = v.leaf.x;
                return o;
            }

            #include "PlantFar.hlsl" // A far picture casts the baked outline's shadow

            half4 shadowFrag(SVary i) : SV_Target
            {
                float a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                // Plant far pictures: explicit gradients taken outside the branch (WebGPU allows no implicit
                // derivatives in non-uniform control flow).
                float2 farDx = BbtsPlantFarGrad(ddx(i.uv)), farDy = BbtsPlantFarGrad(ddy(i.uv));
                float2 farUv, farCell;
                if (BbtsPlantFarUv(i.uv, i.cut, farUv, farCell))
                {
                    a = SAMPLE_TEXTURE2D_GRAD(_Sc_LookPlantFar, sampler_MainTex, farUv, farDx, farDy).a;
                }

                if (i.cut > 0.5 && !(_Sc_Look2.y > 0.5 && i.cut < 1.5)) // Only a cutout has holes, as in the forward pass: // A closed crown casts a whole shadow
                {
                    clip(a - _LeafCutoff); // opaque tiles (a=1) always pass; foliage holes clip
                }

                // Staged crowns: one of the two pictures casts — the near cluster up to the clusters' shadow
                // range (_Sc_LookEye.w, at most the middle of the cross-fade), the far cube beyond it. No dither
                // here: this pass renders from the sun's view.
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    clip(_Sc_LookEye.w - distance(i.wp, _Sc_LookEye.xyz));
                #else
                    if (_Sc_Look2.y > 2.5 && i.cut > 0.5 && i.cut < 1.5)
                    {
                        clip(distance(i.wp, _Sc_LookEye.xyz) - _Sc_LookEye.w);
                    }

                    // Plant bodies: near the eye the body casts the plant's shadow, beyond it the picture.
                    if (BbtsStagedPlant(i.cut))
                    {
                        clip(distance(i.wp, _Sc_LookEye.xyz) - _Sc_LookPlant.z);
                    }
                #endif

                return 0;
            }
            ENDHLSL
        }

        // #1518: depth prepass. URP renders one whenever it cannot copy the depth buffer — on WebGL (GLES3)
        // with MSAA on, and whenever depth priming is enabled — and it only draws shaders that HAVE this pass.
        // Without it the terrain was missing from _CameraDepthTexture in browsers at Medium/High, so SSAO,
        // the water depth and the heat-haze fade all read the far plane. Same leaf clip as the shadow caster.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing // Staged crowns: the near clusters are in the depth prepass too
            #pragma instancing_options procedural:BbtsCrownInstance
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AtmosphereCommon.hlsl" // #2397: the depth prepass follows the swaying leaves too

            #include "GpuInstances.hlsl" // #4046: on a buffer draw the instance comes from the graphics card
            void BbtsCrownInstance()
            {
                #if defined(BBTS_GPU_INSTANCES)
                    BBTS_GPU_INSTANCE(inst)
                #endif
            }

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            // Must match the forward pass's UnityPerMaterial layout exactly (SRP Batcher requirement).
            CBUFFER_START(UnityPerMaterial)
                float _LeafCutoff;
            CBUFFER_END

            struct DAttr
            {
                float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 sky : TEXCOORD1; float4 leaf : TEXCOORD2; float4 color : COLOR;
                float3 normal : NORMAL; float4 tangent : TANGENT;
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                float3 cube : TEXCOORD5; // The middle of the small cube this vertex belongs to (cluster-local)
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct DVary { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float cut : TEXCOORD1; float3 wp : TEXCOORD2; }; // cut = the cutout code, wp = the world position (of a plant's far picture: BbtsPlantAsksAt)

            DVary depthVert(DAttr v)
            {
                DVary o;
                UNITY_SETUP_INSTANCE_ID(v);
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    // Staged crowns: the same shrink right at the eye as in the forward pass.
                    float ccScale = BbtsCrownCubeScale(TransformObjectToWorld(v.cube), _WorldSpaceCameraPos);
                    v.positionOS.xyz = lerp(v.cube, v.positionOS.xyz, ccScale);
                #endif
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float tintMode = fmod(v.sky.y, 16.0);
                wp += BbtsBlockSway(wp, v.leaf.x, tintMode, v.sky.x, frac(v.uv.y * 32.0)); // #2519: same sway as the forward pass
                // … and the same flutter (the near clusters of staged crowns only, as in the forward pass)
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    wp += BbtsCrownFlutter(wp, v.leaf.x, v.color.r);
                #else
                    if (_Sc_Look2.y < 2.5)
                    {
                        wp += BbtsCrownFlutter(wp, v.leaf.x, v.color.r);
                    }
                #endif
                o.wp = wp;
                o.positionCS = TransformWorldToHClip(wp);
                #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    float ccCore = BbtsCrownCoreDepth(_Sc_Look4, distance(wp, _WorldSpaceCameraPos)); // as in the forward pass
                    if (_Sc_Look2.y > 2.5 && v.leaf.x > 0.5 && v.leaf.x < 1.5 && ccCore > 0.0 && o.positionCS.w > 1.0)
                    {
                        float4 deep = TransformWorldToHClip(wp + normalize(wp - _WorldSpaceCameraPos) * ccCore);
                        o.positionCS.z = deep.z / deep.w * o.positionCS.w;
                    }

                    if (BbtsStagedPlant(v.leaf.x))
                    {
                        o.wp = BbtsPlantAsksAt(wp, v.leaf.x, TransformObjectToWorldNormal(v.normal), float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w), v.uv.x);
                    }
                #endif
                o.uv = v.uv;
                o.cut = v.leaf.x;
                return o;
            }

            #include "PlantFar.hlsl" // The depth prepass must cut the same outline as the forward pass

            half4 depthFrag(DVary i) : SV_Target
            {
                float a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                // Plant far pictures: explicit gradients taken outside the branch (WebGPU allows no implicit
                // derivatives in non-uniform control flow).
                float2 farDx = BbtsPlantFarGrad(ddx(i.uv)), farDy = BbtsPlantFarGrad(ddy(i.uv));
                float2 farUv, farCell;
                if (BbtsPlantFarUv(i.uv, i.cut, farUv, farCell))
                {
                    a = SAMPLE_TEXTURE2D_GRAD(_Sc_LookPlantFar, sampler_MainTex, farUv, farDx, farDy).a;
                }

                if (i.cut > 0.5 && !(_Sc_Look2.y > 0.5 && i.cut < 1.5)) // Only a cutout has holes, as in the forward pass: // A closed crown has no holes in the depth either
                {
                    clip(a - _LeafCutoff); // foliage holes stay holes in the depth buffer too
                }

                // Staged crowns: the same screen-door cross-fade as the forward pass, pixel for pixel.
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    clip(BbtsCrownNearShare(i.wp, _WorldSpaceCameraPos) - BbtsIgn(i.positionCS.xy) - 0.0001);
                #else
                    if (_Sc_Look2.y > 2.5 && i.cut > 0.5 && i.cut < 1.5)
                    {
                        clip(BbtsIgn(i.positionCS.xy) - BbtsCrownCoreGone(_Sc_Look4, distance(i.wp, _WorldSpaceCameraPos)));
                    }

                    // Plant bodies: the forward pass's decision, one for the whole plant (BbtsPlantNearShare).
                    if (BbtsStagedPlant(i.cut))
                    {
                        clip(BbtsIgn(i.positionCS.xy) - BbtsPlantNearShare(i.wp, _WorldSpaceCameraPos));
                    }
                #endif

                return 0;
            }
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
            #pragma multi_compile_instancing // Staged crowns: the near clusters are in the depth prepass too
            #pragma instancing_options procedural:BbtsCrownInstance
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AtmosphereCommon.hlsl" // #2397: the depth prepass follows the swaying leaves too

            #include "GpuInstances.hlsl" // #4046: on a buffer draw the instance comes from the graphics card
            void BbtsCrownInstance()
            {
                #if defined(BBTS_GPU_INSTANCES)
                    BBTS_GPU_INSTANCE(inst)
                #endif
            }

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            // Must match the forward pass's UnityPerMaterial layout exactly (SRP Batcher requirement).
            CBUFFER_START(UnityPerMaterial)
                float _LeafCutoff;
            CBUFFER_END

            struct DAttr
            {
                float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 sky : TEXCOORD1; float4 leaf : TEXCOORD2; float4 color : COLOR;
                float3 normal : NORMAL; float4 tangent : TANGENT;
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                float3 cube : TEXCOORD5; // The middle of the small cube this vertex belongs to (cluster-local)
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct DVary { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float cut : TEXCOORD1; float3 wp : TEXCOORD2; }; // cut = the cutout code, wp = the world position (of a plant's far picture: BbtsPlantAsksAt)

            DVary depthVert(DAttr v)
            {
                DVary o;
                UNITY_SETUP_INSTANCE_ID(v);
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    // Staged crowns: the same shrink right at the eye as in the forward pass.
                    float ccScale = BbtsCrownCubeScale(TransformObjectToWorld(v.cube), _WorldSpaceCameraPos);
                    v.positionOS.xyz = lerp(v.cube, v.positionOS.xyz, ccScale);
                #endif
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float tintMode = fmod(v.sky.y, 16.0);
                wp += BbtsBlockSway(wp, v.leaf.x, tintMode, v.sky.x, frac(v.uv.y * 32.0)); // #2519: same sway as the forward pass
                // … and the same flutter (the near clusters of staged crowns only, as in the forward pass)
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    wp += BbtsCrownFlutter(wp, v.leaf.x, v.color.r);
                #else
                    if (_Sc_Look2.y < 2.5)
                    {
                        wp += BbtsCrownFlutter(wp, v.leaf.x, v.color.r);
                    }
                #endif
                o.wp = wp;
                o.positionCS = TransformWorldToHClip(wp);
                #if !defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    float ccCore = BbtsCrownCoreDepth(_Sc_Look4, distance(wp, _WorldSpaceCameraPos)); // as in the forward pass
                    if (_Sc_Look2.y > 2.5 && v.leaf.x > 0.5 && v.leaf.x < 1.5 && ccCore > 0.0 && o.positionCS.w > 1.0)
                    {
                        float4 deep = TransformWorldToHClip(wp + normalize(wp - _WorldSpaceCameraPos) * ccCore);
                        o.positionCS.z = deep.z / deep.w * o.positionCS.w;
                    }

                    if (BbtsStagedPlant(v.leaf.x))
                    {
                        o.wp = BbtsPlantAsksAt(wp, v.leaf.x, TransformObjectToWorldNormal(v.normal), float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w), v.uv.x);
                    }
                #endif
                o.uv = v.uv;
                o.cut = v.leaf.x;
                return o;
            }

            #include "PlantFar.hlsl" // The depth prepass must cut the same outline as the forward pass

            #include "IndirectLight.hlsl" // #4361: the face normal for the depth + normals prepass
            half4 depthFrag(DVary i) : SV_Target
            {
                float a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                // Plant far pictures: explicit gradients taken outside the branch (WebGPU allows no implicit
                // derivatives in non-uniform control flow).
                float2 farDx = BbtsPlantFarGrad(ddx(i.uv)), farDy = BbtsPlantFarGrad(ddy(i.uv));
                float2 farUv, farCell;
                if (BbtsPlantFarUv(i.uv, i.cut, farUv, farCell))
                {
                    a = SAMPLE_TEXTURE2D_GRAD(_Sc_LookPlantFar, sampler_MainTex, farUv, farDx, farDy).a;
                }

                if (i.cut > 0.5 && !(_Sc_Look2.y > 0.5 && i.cut < 1.5)) // Only a cutout has holes, as in the forward pass: // A closed crown has no holes in the depth either
                {
                    clip(a - _LeafCutoff); // foliage holes stay holes in the depth buffer too
                }

                // Staged crowns: the same screen-door cross-fade as the forward pass, pixel for pixel.
                #if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED)
                    clip(BbtsCrownNearShare(i.wp, _WorldSpaceCameraPos) - BbtsIgn(i.positionCS.xy) - 0.0001);
                #else
                    if (_Sc_Look2.y > 2.5 && i.cut > 0.5 && i.cut < 1.5)
                    {
                        clip(BbtsIgn(i.positionCS.xy) - BbtsCrownCoreGone(_Sc_Look4, distance(i.wp, _WorldSpaceCameraPos)));
                    }

                    // Plant bodies: the forward pass's decision, one for the whole plant (BbtsPlantNearShare).
                    if (BbtsStagedPlant(i.cut))
                    {
                        clip(BbtsIgn(i.positionCS.xy) - BbtsPlantNearShare(i.wp, _WorldSpaceCameraPos));
                    }
                #endif

                return BbtsFlatNormal(i.positionCS);
            }
            ENDHLSL
        }

        // #4361, indirect light (desktop High): what a block face is to Unity's light rays — its colour and what it
        // emits. Unity draws a 0..1 UV square through this pass once per material (256 x 256 texels, again whenever
        // the material changes) and reads the result at a ray hit by the mesh's UV0, which is the atlas UV. A material
        // without a pass of this name is invisible to the rays (glass, water). Vertex data does not exist here, so
        // the colour a world gives its plants and bark comes from a table per atlas tile instead (#4363); a dye or a
        // hull paint is per block and stays out — a dyed wall bounces its tile's colour.
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off ZWrite Off ZTest Always

            HLSLPROGRAM
            #pragma vertex metaVert
            #pragma fragment metaFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/MetaPass.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            // One texel per atlas tile (IndirectLight.RayScene.cs; read with the atlas' sampler at the texel's centre):
            // how strongly the tile glows, and the colour the world gives it — rgb = that colour times the gain of the
            // forward pass's tint, a = the share of the recolour (0 = the tile as painted).
            TEXTURE2D(_Sc_IndirectTileGlow);
            TEXTURE2D(_Sc_IndirectTileTint);

            // Must match the forward pass's UnityPerMaterial layout exactly (SRP Batcher requirement).
            CBUFFER_START(UnityPerMaterial)
                float _LeafCutoff;
            CBUFFER_END

            struct MAttr { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct MVary { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            MVary metaVert(MAttr v)
            {
                MVary o;
                // The square comes in clip-like coordinates with an orthographic view-projection set by the caller.
                o.positionCS = TransformWorldToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 metaFrag(MVary i) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float2 tile = (floor(i.uv * 32.0) + 0.5) / 32.0;
                float glow = SAMPLE_TEXTURE2D_LOD(_Sc_IndirectTileGlow, sampler_MainTex, tile, 0).r;
                float4 tint = SAMPLE_TEXTURE2D_LOD(_Sc_IndirectTileTint, sampler_MainTex, tile, 0);
                // The forward pass's recolour of flora and bark: luminance x the world's colour, blended in.
                float3 albedo = lerp(tex.rgb, dot(tex.rgb, float3(0.299, 0.587, 0.114)) * tint.rgb, saturate(tint.a));
                UnityMetaInput m;
                ZERO_INITIALIZE(UnityMetaInput, m);
                m.Albedo = albedo;
                // The forward pass shows an emitter as albedo x emission x 3.
                m.Emission = albedo * (glow * 3.0);
                return UnityMetaFragment(m);
            }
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
            AlphaToMask On // smooth foliage cutout edges against MSAA (opaque a=1 unaffected) — Built-in RP path
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "FloraAccent.hlsl" // #2834: the flora re-tint with the accent colours of blossoms and berries
            #include "Headlamp.hlsl"    // #3229: the suit headlamps (unshadowed here — no SRP texture macros)
            #include "FailingLamp.hlsl" // #4444: the stutter of a wreck's failing lamp (tint mode 8)

            sampler2D _MainTex;
            sampler2D _NormalTex; // tangent-space normal map (Sobel-derived from the atlas)
            fixed4 _Sc_Light;   // system sun colour x day brightness x weather (a>0.5 = set)
            float4 _Sc_SunDir;  // world-space direction TO the sun
            fixed4 _Sc_Sky;     // sky colour for environment reflections
            float _Sc_Indoor;     // ship-interior fill (0..1): lights skylight-occluded cabin faces
            fixed4 _Sc_IndoorColor; // #2814: the fill's colour (a > 0.5 = set)
            float _Sc_DarkFloor;  // #3265: the flat dark floor (0 = unset → 0.045), see AtmosphereCommon's BbtsDarkFloor
            fixed4 _Sc_FloraTint; // planet flora base hue (rgb); flora faces are desaturated + re-tinted to it
            float _LeafCutoff;    // alpha-test threshold for cutout foliage (leaf tiles carry a baked alpha mask)
            float _Sc_FlickerScale; // #4444: 0 = steady lights (Reduce flashes) … 1 = full; AtmosphereCommon's in the URP pass

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 sky : TEXCOORD1;  // x = skylight (1 sees sky, 0 underground/indoors); y = tint mode (1 flora, 2 hull paint, 3 player dye)
                float4 leaf : TEXCOORD2; // x = cutout code (1 crown, 2 torch/lantern, 3 cross plant, 4 aquatic plant → alpha-cutout); yzw = flora/hull/dye tint
                float3 bl : TEXCOORD3;   // propagated coloured block-light (placed lights illuminate)
                float3 blDir : TEXCOORD4; // dominant block-light direction (toward source); 0 = none
                fixed4 color : COLOR;   // r=gloss, g=metal, b=face AO
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float3 wp : TEXCOORD2;
                float4 wt : TEXCOORD4; // world tangent xyz + bitangent handedness w
                float2 skyl : TEXCOORD5; // x = skylight, y = tint mode
                float4 leaf : TEXCOORD6; // x = foliage flag, yzw = per-species/hull/dye tint
                float3 bl : TEXCOORD7; // propagated coloured block-light
                float3 blDir : TEXCOORD8; // dominant block-light direction
                fixed4 mat : COLOR;
                UNITY_FOG_COORDS(3)
            };

            // #1957 animated tiles. TEXCOORD1.y = tint mode (low 4 bits) + 16*frames + 256*speedIndex + 1024*stripStart
            // (BlockTextureAtlas.AnimationCode) — every term is exact in a float. The mesh UV stays on the block's
            // OWN atlas cell; an animated face is moved onto the strip cell of the current frame here, in the vertex
            // stage, so it costs the fragment stage nothing. 32 = atlas cells per side (AtlasBands.Cols/Rows).
            float2 BbtsAnimatedUv(float2 uv, float code, out float mode)
            {
                mode = fmod(code, 16.0);
                float frames = fmod(floor(code / 16.0), 16.0);
                if (frames < 1.5)
                {
                    return uv;
                }

                float speedIndex = fmod(floor(code / 256.0), 4.0);
                float fps = speedIndex < 0.5 ? 2.0 : speedIndex < 1.5 ? 4.0 : speedIndex < 2.5 ? 8.0 : 12.0;
                float slot = floor(code / 1024.0) + fmod(floor(_Time.y * fps), frames);
                float2 cell = floor(uv * 32.0);
                return (float2(fmod(slot, 32.0), floor(slot / 32.0)) + (uv * 32.0 - cell)) / 32.0;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float tintMode;
                o.uv = BbtsAnimatedUv(v.uv, v.sky.y, tintMode);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wt = float4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.skyl = float2(v.sky.x, tintMode);
                o.leaf = v.leaf;
                o.bl = v.bl;
                o.blDir = v.blDir;
                o.mat = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 texel = tex2D(_MainTex, i.uv);
                // Cutout foliage: the leaf tile's baked alpha mask punches the gaps between leaves, so tree
                // crowns + leafy plants are see-through instead of solid cubes. Only leaf-flagged faces clip
                // (every other tile is fully opaque and unaffected).
                if (i.leaf.x > 0.5)
                {
                    clip(texel.a - _LeafCutoff);
                }

                fixed3 albedo = texel.rgb;

                if (i.skyl.y > 4.5)
                {
                    // Molten lava surface (mode 5): untinted; the animated crust modulates the glow below.
                }
                // Bark (mode 4): mirrors the URP pass (#428) — without this branch a wood_log face fell
                // through to the player-dye recolour. Per-world dark bark hue in TEXCOORD2.yzw; black = natural.
                else if (i.skyl.y > 3.5)
                {
                    if (dot(i.leaf.yzw, float3(1, 1, 1)) > 0.01)
                    {
                        float lum = dot(albedo, float3(0.299, 0.587, 0.114));
                        albedo = lerp(albedo, lum * i.leaf.yzw * 1.4, 0.72);
                    }
                }
                // #4012: a dyed flower (pick 4) — the dye on the blossom only, stem and leaves in the tile's colours.
                else if (i.skyl.y > 2.5 && BbtsAccentPick(i.leaf.x) > 3.5)
                {
                    albedo = BbtsDyedBlossom(albedo, i.leaf.yzw);
                }
                // Player dye (mode 3): a luminance-based recolour applied everywhere (independent of the
                // flora-tint global), so dyed building blocks read vividly on any world and in caves.
                else if (i.skyl.y > 2.5)
                {
                    float lum = dot(albedo, float3(0.299, 0.587, 0.114));
                    albedo = lerp(albedo, lum * i.leaf.yzw * 1.6, 0.85);
                }
                // Hull paint (item 32): multiply the per-ship tint (TEXCOORD2.yzw) into the albedo — the
                // same look as the old tinted-silhouette hull (_Color * tex), independent of flora globals.
                else if (i.skyl.y > 1.5)
                {
                    albedo *= i.leaf.yzw;
                }
                // Flora re-tint: where the flora flag is set, drop the tile to its luminance and re-colour
                // it. The mesh carries a per-SPECIES x per-world tint (TEXCOORD2.yzw); meshes built without
                // a tint resolver carry black there and fall back to the planet's uniform global hue.
                else if (i.skyl.y > 0.5 && _Sc_FloraTint.a > 0.5)
                {
                    float3 tint = dot(i.leaf.yzw, float3(1, 1, 1)) > 0.01 ? i.leaf.yzw : _Sc_FloraTint.rgb;
                    albedo = BbtsFloraTint(albedo, tint, i.leaf.x); // #2834: blossoms and berries in their own colours
                }

                fixed3 light = (_Sc_Light.a < 0.5) ? fixed3(1, 1, 1) : _Sc_Light.rgb;

                // Per-pixel normal from the Sobel-derived map, lifted into world space (tangent basis),
                // so flat faces show micro-relief under the sun + lamp.
                float3 gN = normalize(i.wn);
                float3 T = normalize(i.wt.xyz);
                float3 B = normalize(cross(gN, T) * i.wt.w);
                float4 nrm = tex2D(_NormalTex, i.uv);
                float3 tn = nrm.xyz * 2.0 - 1.0;
                float3 N = normalize(tn.x * T + tn.y * B + tn.z * gN);

                float3 L = normalize(_Sc_SunDir.xyz);
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float ndl = saturate(dot(N, L));

                // Skylight: 1 in the open, ~0 underground / indoors. The sun, sky-ambient, specular and
                // environment reflection are all gated by it, so caves + interiors are dark and rely on
                // the headlamp + emissive light blocks (added below, unaffected by skylight).
                float sky = saturate(i.skyl.x);

                // Diffuse: a tiny cave-ambient floor + (sky-ambient + directional) scaled by skylight,
                // coloured by the system sun. A subtle per-face AO keeps cube edges readable.
                // Per-vertex AO (mesher, in .b) widened to a visible contact-shadow range, then multiplied by
                // the texture-scale cavity AO (normal map alpha). Diffuse-only — spec/reflection stay crisp.
                float faceAo = lerp(0.62, 1.0, i.mat.b) * lerp(1.0, nrm.a, 0.6);
                // Ambient fill: a brighter floor so shadowed faces / overcast aren't crushed to black
                // (outdoors ~0.70, a readable cave floor of 0.24). The directional adds the sunny side on top.
                // A small flat term (sun/sky-independent) guarantees a minimum readable level, so blocks in a
                // dark hole or deep cave are dim but never pure black.
                // #1457 (0.70 → 0.78); #1611 (0.26 → 0.32); #3265: BbtsSkyAmbient of AtmosphereCommon, repeated here (CG cannot
                // include it) — unchanged from the shade floor 0.55 up, 0.02 in a sealed cave — plus the flat dark floor global.
                float amb = lerp(0.32, 0.78, sky) - 0.30 * saturate(1.0 - sky / 0.55);
                fixed3 col = albedo * (light * (amb + 0.5 * ndl * sky) + (_Sc_DarkFloor > 0.0 ? _Sc_DarkFloor : 0.045)) * faceAo;

                // Ship interior fill: a neutral, day/night-independent fill on skylight-occluded faces only
                // (so the cabin is lit but the sunlit outdoors seen through windows is untouched).
                col += albedo * (_Sc_IndoorColor.a > 0.5 ? _Sc_IndoorColor.rgb : fixed3(1, 1, 1)) * (_Sc_Indoor * 0.5 * (1.0 - sky)) * faceAo;

                // Night/atmosphere ambient floor (mirrors the URP path): a faint cool fill on open-sky faces,
                // strongest when the sun light is weak (night/storm) and fading out toward day, so worlds read as
                // dim atmospheric blue at night instead of crushing to pure black. Gated by skylight (caves stay dark).
                float nightFloor = saturate(0.6 - dot(light, fixed3(0.299, 0.587, 0.114)));
                col += albedo * fixed3(0.10, 0.13, 0.20) * (sky * nightFloor) * faceAo;

                float gloss = i.mat.r;            // perceptual smoothness
                float metal = i.mat.g;            // metallic
                float rough = clamp(1.0 - gloss, 0.045, 1.0);

                // Specular sun highlight: Unity's stable GGX form, tinted by the metallic F0 (0.04 dielectric →
                // albedo for metals). Tight, bright glints on smooth/metal faces; gated by ndl + skylight.
                float3 H = normalize(L + V);
                float nh = saturate(dot(N, H));
                float lh = saturate(dot(L, H));
                float r2 = rough * rough;
                float dterm = nh * nh * (r2 - 1.0) + 1.00001;
                float specTerm = r2 / ((dterm * dterm) * max(0.1, lh * lh) * (rough * 4.0 + 2.0));
                fixed3 F0 = lerp(fixed3(0.04, 0.04, 0.04), albedo, metal);
                col += light * F0 * (specTerm * ndl * sky);

                // Roughness-aware environment reflection of the sky colour: metals reflect strongly (tinted by
                // F0) even head-on, dielectrics mostly at grazing angles (Fresnel). Additive, faded by skylight.
                fixed3 envCol = (_Sc_Sky.a < 0.5) ? light : _Sc_Sky.rgb;
                float nv = saturate(dot(N, V));
                float fres = pow(1.0 - nv, 5.0);
                float gr = 1.0 - rough;
                fixed3 Fr = F0 + (max(float3(gr, gr, gr), F0) - F0) * fres;
                col += envCol * Fr * (saturate(gloss) * sky * 0.5);

                // Emissive blocks glow independently of sun + fog (lights/lava/crystals/ores), so they
                // shine at night and the bloom pass picks them up. Alpha carries the emission strength.
                // Lava surface (mode 5) flows: a slow procedural crust redistributes the glow — dark cooled
                // slabs drift over bright cracks (viscous, ~1/3 water speed; average brightness ≈ unchanged so
                // bloom stays balanced). Procedural on world XZ + time because atlas UVs can't scroll.
                float lavaGlow = 1.0;
                if (i.skyl.y > 7.5)
                {
                    // #4444 FAILING LAMP (mode 8): a wreck's dying lamp glows dimly and now and then blinks bright —
                    // at most three brightness changes a second, steady under "Reduce flashes" (FailingLamp.hlsl).
                    // The cell (a hair inside the face) gives every face of one lamp the same clock.
                    lavaGlow = BbtsFailingLampGlow(floor(i.wp - gN * 0.01), _Time.y, _Sc_FlickerScale);
                }
                else if (i.skyl.y > 6.5)
                {
                    // TORCH FLAME (mode 7): an open flame never burns steady. Two detuned sine bands plus a
                    // sharper occasional gust give an irregular flicker, and the phase is offset by the torch's
                    // own world position so a row of them along a wall flickers out of step instead of pulsing
                    // in unison. Averages slightly above 1.0 so a torch-lit room does not read dimmer than one
                    // lit by a steady lamp.
                    float seed = i.wp.x * 12.9898 + i.wp.z * 78.233 + i.wp.y * 37.719;
                    float ft = _Time.y;
                    float flick = 0.62 * sin(ft * 11.0 + seed)
                                + 0.28 * sin(ft * 19.7 + seed * 1.7)
                                + 0.34 * smoothstep(0.72, 1.0, sin(ft * 5.3 + seed * 0.7)); // the occasional gust
                    lavaGlow = clamp(1.0 + 0.34 * flick, 0.55, 1.7);
                }
                else if (i.skyl.y > 5.5)
                {
                    // Falling-lava flank (mode 6): a hot bright streak racing straight DOWN the face (faster than
                    // the creeping surface crust — molten rock in free fall).
                    float ph = i.wp.y * 2.5 + _Time.y * 5.0;
                    float streak = 0.6 + 0.6 * sin(ph) + 0.5 * smoothstep(0.7, 1.0, sin(ph * 1.7 + (i.wp.x + i.wp.z) * 2.0));
                    lavaGlow = clamp(streak, 0.4, 2.4);
                }
                else if (i.skyl.y > 4.5)
                {
                    float2 lw = i.wp.xz;
                    float lt = _Time.y * 0.25;
                    float slab = sin(lw.x * 0.16 + lt) * sin(lw.y * 0.19 - lt * 0.7);
                    float veins = smoothstep(0.5, 1.0, 0.5 + 0.5 * sin((lw.x + lw.y) * 0.55 + lt * 1.1) + slab * 0.3);
                    lavaGlow = clamp(1.0 + 0.7 * slab + 0.9 * veins, 0.2, 2.2);
                }
                else if (i.mat.a > 0.01 && ((i.skyl.y > 0.5 && i.skyl.y < 1.5) || (i.leaf.x > 2.5 && i.leaf.x < 4.5)))
                {
                    // #2858 (mirrors the URP pass, without its #2822 breathing): a glowing plant fades to about a quarter
                    // in daylight — full at dusk, at night and out of the sky's reach. Lamps, lava, ores, crystals stay.
                    lavaGlow = BbtsPlantGlowDaylight(L.y, sky);
                }
                col += albedo * i.mat.a * (3.0 * lavaGlow); // HDR overdrive: push emitters past white so ACES + bloom give a real glow

                // Placed coloured lights (flood-filled per-vertex, TEXCOORD3): illuminate this surface in
                // their colour, regardless of sun/skylight, so lamps light caves + night builds. The baked
                // dominant direction (TEXCOORD4) shades them like the sun — N·L diffuse + a GGX glint
                // + normal-map relief — so lamps sculpt the surface; a fill floor keeps wrapped-around faces lit.
                float blLen = length(i.blDir);
                if (blLen > 0.01)
                {
                    float3 blL = i.blDir / blLen;
                    float blNdl = saturate(dot(N, blL));
                    col += albedo * i.bl * (0.5 + 0.5 * blNdl) * 2.0;
                    float3 blH = normalize(blL + V);
                    float blNh = saturate(dot(N, blH));
                    float blLh = saturate(dot(blL, blH));
                    float blDterm = blNh * blNh * (r2 - 1.0) + 1.00001;
                    float blSpec = r2 / ((blDterm * blDterm) * max(0.1, blLh * blLh) * (rough * 4.0 + 2.0));
                    col += i.bl * F0 * (blSpec * blNdl);
                }
                else
                {
                    col += albedo * i.bl * 2.0; // no direction baked (uniform/none) → flat fallback
                }

                // Headlamps — custom spotlights (this shader bypasses Unity's light passes, so the lamps are fed in
                // as globals by the player instead of real Lights; Headlamp.hlsl, #3229).
                col += BbtsHeadlamps(i.wp, N, V, albedo, F0, rough);

                fixed4 outc = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, outc); // fade into the sky-coloured distance fog
                return outc;
            }
            ENDCG
        }
    }

    Fallback "BlocksBeyondTheStars/VertexColorOpaque"
}
