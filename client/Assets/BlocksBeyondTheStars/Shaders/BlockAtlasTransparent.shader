// Alpha-blended sibling of BlocksBeyondTheStars/BlockAtlas for see-through blocks (glass viewports + station
// force-field/energy barriers + water + the gas giant's gas sea, #2128, + milky Ressaw, #3335). Same atlas + sun globals, but drawn in the
// Transparent queue so the world behind shows through. Vertex colour: r=gloss, g=metal, b=face shade, a=emission (glow).
//   _Sc_Light  = system sun colour x day brightness x weather dim (a>0.5 = set)
//   _Sc_SunDir = world-space direction TO the sun
//
// DUAL-PIPELINE (URP migration): SubShader 1 is the URP port (HLSL, UniversalForward — also receives the sun's
// shadow on the directional term so water/glass dims under shadow); SubShader 2 is the original Built-in RP
// pass (CG, unchanged). Transparent surfaces cast no shadows (no ShadowCaster) by design.
Shader "BlocksBeyondTheStars/BlockAtlasTransparent"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _BaseAlpha ("Base Alpha", Range(0,1)) = 0.4
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Cull Off          // a single-layer pane/field reads from both sides
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            // Low and Potato take the short version, as the blocks do (DesktopSwitch.hlsl).
            #pragma multi_compile_fragment _ BBTS_PLAIN_BLOCKS BBTS_MIDDLE_BLOCKS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // Scene depth (enabled by the URP asset's depth texture, Phase 0) — lets water read its own column
            // depth against the bed/objects behind it for a shallow→deep colour gradient + intersection foam.
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            // Opaque scene colour (Phase 0 opaque texture) — the bed behind the water, sampled wave-distorted for
            // refraction (the surface bends what's beneath it; plain alpha-blending can't do that).
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "FxCommon.hlsl" // a flash or a bolt lights the water and the panes too
            #include "AtmosphereCommon.hlsl" // atmosphere package (#2408): water and glass haze like the terrain (#2393)
            float _Sc_WindowGlow; // how much lit windows show, 0 in full sun … 1 at night (Sky.Windows.cs)
            #include "Headlamp.hlsl"         // #3229: the headlamps light the panes and the water, and shine in its mirror
            #include "LookSurface.hlsl"      // the ripples and the mirrored sky
            #include "WaterShallows.hlsl"    // the clear shallows of Medium and High
            #define BBTS_SEA_BANKS 1
            #include "WaterSurface.hlsl"     // the open surface of Medium and High

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _Sc_Light;
            float4 _Sc_SunDir;
            float4 _Sc_Sky;   // sky colour (set by Sky.cs) — water SSR sky fallback
            float _Sc_Indoor; // #3265: the interior fill (aboard, on a station, the home base) — lights sky-occluded panes
            #include "DesktopSwitch.hlsl"
            BBTS_FINE_SWITCH(float, _Sc_ScreenFx); // 1 when the depth+opaque textures exist (Medium+); 0 on Low → water uses the simple look
            float4 _Sc_WaterTint; // #1758: per-world water colour (Sky.cs); read in mode 1
            float _Sc_WaterMode;  // #1758: 0 = the classic blue, 1 = tint, 2 = static rainbow bands by position
            // #2128: the gas tile's darkest / average / brightest tone (BlockTextureAtlas.PublishGasPalette; a>0.5 = set).
            float4 _Sc_GasLo;
            float4 _Sc_GasMid;
            float4 _Sc_GasHi;

            // SRP Batcher (#573): per-MATERIAL properties only. The _Sc_* globals above stay outside — they are
            // set once per frame via Shader.SetGlobal*, not per material.
            CBUFFER_START(UnityPerMaterial)
                float _BaseAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 sky : TEXCOORD1; // y carries the animation code of the tile (#1957); the rest is the opaque shader's
                // Water top faces: x=mode (1 lake, 2 open, 3 river), y=foam (corner-smoothed),
                // z=wave amplitude factor (corner-smoothed), w=flow axis (0=X, 1=Z).
                float4 water : TEXCOORD2;
                float3 bl : TEXCOORD3; // water: the lamp light in the cell the face looks into; a pane: only the lamp light behind it (ChunkMesher, LampBehindPane)
                float4 color : COLOR; // r=gloss, g=metal, b=face shade, a=emission
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                // Centroid: with multisampling a pixel whose middle lies just outside its face took its tile position from there, in the
                // neighbour tile. That one is not see-through, so the far sea had rows of dashes drawn as glass on the cells' edges.
                centroid float2 uv : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float3 wp : TEXCOORD2;
                float4 mat : TEXCOORD3;
                float4 water : TEXCOORD4;
                float sky : TEXCOORD5; // #3265: the mesher's skylight (TEXCOORD1.x) — cave water and glass are lit like the cave
                float3 bl : TEXCOORD6;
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

            // #2128: value noise for the gas haze. The hash is sin-free (stable at large world coordinates); three
            // octaves on a rotated lattice so no axis — and never the block grid — shows through.
            float BbtsGasHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float BbtsGasNoise(float2 p)
            {
                float2 c = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(BbtsGasHash(c), BbtsGasHash(c + float2(1.0, 0.0)), u.x),
                            lerp(BbtsGasHash(c + float2(0.0, 1.0)), BbtsGasHash(c + float2(1.0, 1.0)), u.x), u.y);
            }

            float BbtsGasFbm(float2 p)
            {
                float s = 0.5 * BbtsGasNoise(p);
                p = float2(1.6 * p.x + 1.2 * p.y, -1.2 * p.x + 1.6 * p.y);
                s += 0.25 * BbtsGasNoise(p);
                p = float2(1.6 * p.x + 1.2 * p.y, -1.2 * p.x + 1.6 * p.y);
                s += 0.125 * BbtsGasNoise(p);
                return s / 0.875;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);

                // Water bobs on three crossed sine waves — displaced DOWN only (the rest surface is the
                // block top). The amplitude factor is corner-smoothed by the mesher (open water 1, lake
                // 0.25, river/bank 0) and further flattened into the foam band, so shared block corners
                // displace identically — no cracks — and the shoreline stays flush with the terrain.
                // Only REAL water waves (#1374): TEXCOORD2.x carries the water-body mode (1..4) on water
                // faces, but on every other block those same channels carry the flora/hull/dye tint — so a
                // dyed pane's blue channel used to be read as a wave amplitude and the glass physically bobbed.
                // Water always writes a positive mode, so this gate can never exclude water.
                // #1749: the amplitude comes from the corner-smoothed weights — open water bobs fully, a calm
                // basin a quarter, a brook not at all — and never a falling flank (mode 4).
                float openW = saturate(v.water.x - 1.0);
                float brookW = saturate(v.water.z + v.water.w);
                float ampFactor = openW + (1.0 - openW) * (1.0 - brookW) * 0.25;
                float amp = (v.water.x > 0.5 && v.water.x < 3.5) ? 0.12 * ampFactor * (1.0 - saturate(v.water.y)) : 0.0;
                if (amp > 0.0005)
                {
                    float t = _Time.y;
                    float w = sin(wp.x * 0.50 + t * 1.10) + sin(wp.z * 0.41 + t * 1.43)
                            + sin((wp.x + wp.z) * 0.27 + t * 0.70);
                    wp.y -= amp * (0.5 + w / 6.0);
                }

                o.positionCS = TransformWorldToHClip(wp);
                float unusedMode;
                o.uv = BbtsAnimatedUv(v.uv, v.sky.y, unusedMode);
                o.wn = TransformObjectToWorldNormal(v.normal);
                o.wp = wp;
                o.mat = v.color;
                o.water = v.water;
                o.sky = saturate(v.sky.x);
                o.bl = v.bl;
                return o;
            }

            // The room the eye is in (RoomReflections.cs, High only): see BlockAtlas.shader.
            TEXTURECUBE(_Sc_RoomCube); SAMPLER(sampler_Sc_RoomCube);
            BBTS_HIGH_SWITCH(float4, _Sc_RoomProbe);
            float4 _Sc_RoomMin;
            float4 _Sc_RoomMax;

            // What a ship's window mirrors of its cabin: the picture of the room where there is one (High), else as good as nothing:
            // `bl` is only the lamp light behind the pane, and the face toward the cabin carries none (ChunkMesher, LampBehindPane).
            float3 BbtsPaneMirror(float3 wp, float3 R, float3 bl)
            {
                float3 hint = bl * (0.15 + 0.5 * smoothstep(-0.1, 0.8, R.y));
                if (_Sc_RoomProbe.w < 0.001)
                {
                    return hint;
                }

                float3 Rs = R + 1e-5 * (step(0.0, R) * 2.0 - 1.0);
                float3 far3 = max((_Sc_RoomMax.xyz - wp) / Rs, (_Sc_RoomMin.xyz - wp) / Rs);
                float3 dir = wp + R * max(min(min(far3.x, far3.y), far3.z), 0.0) - _Sc_RoomProbe.xyz;
                return lerp(hint, SAMPLE_TEXTURECUBE_LOD(_Sc_RoomCube, sampler_Sc_RoomCube, dir, 0.12 * _Sc_RoomMax.w).rgb, _Sc_RoomProbe.w);
            }

            // A ship's window seen from inside its cabin: clear glass with a faint mirror image, and, unless it is the clear
            // front pane, a steel frame with rounded corners at the face toward the eye. `uv` = the atlas coordinate, `px` = a
            // pixel in tile units, `lit` = the light on the frame. rgb = the pane's colour, a = how much it covers.
            float4 BbtsCabinPane(float2 uv, float px, float3 wp, float3 N, float3 lit, float3 bl, float framed)
            {
                float3 V = normalize(_WorldSpaceCameraPos - wp);
                float facing = dot(N, V);
                float graze = 1.0 - saturate(abs(facing));
                float mirror = 0.05 + 0.60 * graze * graze * graze * graze;
                float3 seen = BbtsPaneMirror(wp, reflect(-V, facing > 0.0 ? N : -N), bl);
                float cover = 0.035; // clean glass, with just enough of it to be glass
                float3 glass = float3(0.55, 0.72, 0.78) * lit * 0.6;
                float inner = facing > 0.0 ? 1.0 : 0.0; // the far face of the block adds no second frame and no second image
                float shine = saturate(mirror * inner);
                float a = 1.0 - (1.0 - cover) * (1.0 - shine);
                float4 pane = float4((glass * cover * (1.0 - shine) + seen * shine) / max(a, 1e-3), a);
                if (framed * inner < 0.5)
                {
                    return pane;
                }

                // The frame: a flat steel band and a round lip of rubber and light toward the glass.
                float2 p = frac(uv * 32.0) * 2.0 - 1.0;
                float2 q = abs(p) - 0.80 + 0.26;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - 0.26; // below 0 inside the opening
                float2 slope = p * smoothstep(0.35, 0.8, abs(p));
                float lip = saturate(1.0 - abs(d - 0.035) / 0.035);
                float side = 0.5 + 0.5 * clamp(slope.y, -1.0, 1.0);
                float rim = saturate(1.0 - abs(max(abs(p.x), abs(p.y)) - 0.93) / 0.035); // its rolled outer edge
                float bright = 0.70 + 0.30 * side + 0.80 * lip * (1.0 - side) + 0.45 * rim * side - 0.25 * rim * (1.0 - side);
                // Painted steel with the walls' fine grain. Darker steel that gave back a third of the room's picture (High) was mostly
                // that picture: right beside the eye the post was a blur of brown and blue streaks.
                float grain = 1.0 + 0.12 * (BbtsHash21(floor(uv * 2048.0)) - 0.5) * (1.0 - smoothstep(0.010, 0.031, px)); // 64 to a block, gone before it flickers
                float3 steel = float3(0.220, 0.228, 0.242) * lit * (bright * grain) + seen * (0.05 + 0.12 * lip);
                steel *= lerp(0.55, 1.0, smoothstep(0.0, 0.05, 1.0 - max(abs(p.x), abs(p.y)))); // the joint to the next block
                float seal = saturate(1.0 - abs(d + 0.012) / 0.016);
                float inFrame = smoothstep(-px, px, d);
                pane = lerp(pane, float4(0.01, 0.011, 0.012, 1.0), 0.85 * seal);
                return lerp(pane, float4(steel, 1.0), inFrame);
            }

            // The opaque scene's colour at `uv`, with an explicit mip so it may be read inside a branch.
            float3 SceneColorAt(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, UnityStereoTransformScreenSpaceTex(saturate(uv)), 0).rgb;
            }

            // The four taps around `uv` that blur the bed below 4 m of water and sharpen it in the first metre.
            float3 BedAround(float2 uv, float2 px)
            {
                return SceneColorAt(uv + float2(px.x, px.y * 0.4)) + SceneColorAt(uv - float2(px.x, px.y * 0.4))
                     + SceneColorAt(uv + float2(-px.x * 0.4, px.y)) + SceneColorAt(uv - float2(-px.x * 0.4, px.y));
            }

            // The glint of the plain water, 0..1, a fifth in the mean: two crossing waves, bent by two longer ones that also let their
            // crests swell and die away. One sine alone drew even brown stripes over a whole lake. It goes over into its mean before a
            // wave is six pixels long along the view.
            float BbtsPlainGlint(float2 p, float t, float dist, float down)
            {
                float row = dist * 0.0012 / max(down, 0.02);
                p *= 1.4;
                float2 bend = sin(p.x * float2(-0.53, 0.91) + p.y * float2(0.97, 0.34) + t * float2(0.5, -0.4));
                float2 crest = 0.5 + 0.5 * sin(p.x * float2(1.7, -1.1) + p.y * float2(1.3, 2.4) + bend * float2(1.7, -1.4) + t * float2(1.9, 1.5));
                crest *= crest;
                return lerp(dot(crest * crest, 0.5 + 0.5 * bend.yx) * 0.7, 0.2, smoothstep(0.09, 0.30, row));
            }

            // The scene's copy is half as fine as the screen, so a bed close to the eye lay blurred beside its crisp shore: what
            // the copy lost at the finest scale is given back, at most a third of the bed's own light. It ends at the 4 m of water
            // where the blur begins, or the step between the two lay around the player as a ring.
            float3 SharpBed(float3 bed, float2 uv, float eyeDist, float way)
            {
                float amount = 0.9 * (1.0 - smoothstep(10.0, 24.0, eyeDist)) * (1.0 - smoothstep(1.5, 4.0, way));
                if (amount <= 0.0)
                {
                    return bed;
                }

                float3 most = 0.35 * bed;
                return bed + clamp((bed - 0.25 * BedAround(uv, 0.8 * _CameraOpaqueTexture_TexelSize.xy)) * amount, -most, most);
            }

            // A side of standing water below its top layer is there twice (#4728, ChunkMesher.PlaceLowerSides): 0.25 is drawn before the
            // rest of the water and shows where the view goes down, 0.375 after it, where the view goes up.
            void BbtsLowerSide(float mark, float height)
            {
                bool side = mark > 0.125 && mark < 0.5;
                clip(side && (mark > 0.3125) != (height > _WorldSpaceCameraPos.y) ? -1.0 : 1.0);
            }

            // The world's water colour at `wp` (#1758); mode 2 lays static rainbow bands across the world. White for the classic water.
            float3 WaterTintAt(float3 wp)
            {
                if (_Sc_WaterMode <= 1.5)
                {
                    return _Sc_WaterMode > 0.5 ? _Sc_WaterTint.rgb : float3(1.0, 1.0, 1.0);
                }

                float hue = frac((wp.x + wp.z) / 96.0);
                return lerp(float3(0.5, 0.5, 0.5), saturate(abs(frac(hue + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0), 0.85);
            }

            half4 frag(Varyings i) : SV_Target
            {
                BbtsLowerSide(i.water.x, i.wp.y);
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float panePx = clamp(max(length(ddx(i.uv)), length(ddy(i.uv))) * 64.0, 1e-4, 0.5); // a pixel in tile units
                float3 albedo = tex.rgb;
                bool falls = i.water.x > 3.5 && i.water.x < 4.5;
                // The open side of standing water carries no mode (#4722): it is what the water branch below takes for water without one.
                bool flank = tex.a < 0.95 && abs(i.water.x) < 0.5 && i.mat.a < 0.125;
                bool still = flank || (i.water.x > 0.5 && i.water.x < 3.5 && (_Sc_ScreenFx > 0.5 || _Sc_Underwater.x < 0.5)); // the lower tiers draw the surface over a diver by its picture alone
                if ((still || falls) && _Sc_Look2.x > 0.0 && _Sc_LookSea.y < 0.5)
                {
                    // Water takes its tile's average colour, on every tier: the tile's picture repeated once per block drew a grid, its
                    // level bands drew lines across a waterfall (#4715), and the headlamp brought it back on every open side (#4722).
                    // A water tile a player painted keeps its picture.
                    float2 waterCell = (floor(i.uv * 32.0) + 0.5) / 32.0;
                    albedo = lerp(albedo, SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, waterCell, _Sc_Look2.x).rgb, falls || flank ? 1.0 : 0.85);
                }

                float3 sunLight = (_Sc_Light.a < 0.5) ? float3(1, 1, 1) : _Sc_Light.rgb;
                // #3265: water and glass took the full sun and sky light wherever they were, so a cave pool or a window deep
                // in a dug base glowed like noon. The light every term below uses is the sky's, scaled by the surface's own
                // skylight (1 in the open — unchanged —, 0.73 in a roof's shade, ~0.03 in a sealed cave), plus the cabin's
                // interior fill where the sky does not reach.
                float3 light = sunLight * BbtsSkyLightScale(i.sky)
                    + BbtsIndoorColor() * (_Sc_Indoor * 0.5 * (1.0 - i.sky));

                float3 N = normalize(i.wn);
                float3 L = normalize(_Sc_SunDir.xyz);
                float ndl = saturate(dot(N, L));
                float shade = lerp(0.7, 1.0, i.mat.b); // per-face shading baked by the mesher
                float emission = i.mat.a;              // glow (energy fields shine; plain glass = 0)

                // Sun shadow on the directional half only — shadowed water/glass dims, never blacks out.
                // #1518: only multiplied by ndl, so faces turned away from the sun skip the lookup (identical result).
                float shadow = 0.0;
                UNITY_BRANCH
                if (ndl > 0.0)
                {
                    float4 shadowAt = TransformWorldToShadowCoord(i.wp);
                    shadow = 1.0;
                    UNITY_BRANCH
                    if (shadowAt.z > 0.0 && shadowAt.z < 1.0) // behind the last cascade the map holds nothing, and the lookup gives this 1 too
                    {
                        shadow = MainLightRealtimeShadow(shadowAt);
                    }
                }

                float3 col = albedo * light * (0.55 + 0.45 * ndl * shadow) * shade;
                col += albedo * emission * 2.0;        // emissive energy-field glow (bloom catches it)
                // #3265: the opaque surfaces' flat dark floor where the sky does not reach (nothing changes in the open).
                col += albedo * BbtsDarkFloor() * (1.0 - i.sky) * shade;

                // Match the opaque night ambient floor so water/glass don't read darker than the terrain at
                // night: a faint cool fill, strongest when the sun light is weak (night/storm), fading out by day.
                // #3265: gated by the skylight like the opaque one, so a cave pool stays dark at night too.
                float3 nightFill = BbtsNightFill(sunLight, float3(0.0, 1.0, 0.0), i.sky);
                col += albedo * nightFill * shade;

                // #3229: the headlamps on the pane or the water body, with the face's own gloss (a lake and polished glass
                // glint where they face the lamp). The gas branches below replace `col` — a haze takes no glint.
                // An open side of water sends a lamp's light back in the water's own colour and without the broad sheen of a wet wall
                // (#4722): it stands square to the beam, and on the tile's colour, five times as bright, it was a painted white slab.
                float3 wtint = WaterTintAt(i.wp);
                float3 waterHue = _Sc_WaterMode > 0.5 ? BbtsWaterHue(wtint) : BBTS_WATER_CLASSIC;
                bool plainFlank = flank && _Sc_LookSea.y < 0.5; // a painted tile keeps its own
                float3 lampSkin = plainFlank ? BbtsWaterDeep(waterHue) * (_Sc_ScreenFx > 0.5 ? 1.0 : BBTS_WATER_PLAIN) : albedo;
                float lampSheen = plainFlank ? (_Sc_ScreenFx > 0.5 ? 0.0 : 0.01) : 0.04; // the richer tiers mirror the lamp itself below
                float3 lamps = BbtsHeadlamps(i.wp, N, normalize(_WorldSpaceCameraPos - i.wp), lampSkin, lampSheen.xxx,
                    clamp(1.0 - i.mat.r, 0.08, 1.0));

                if (_Sc_ScreenFx > 0.5)
                {
                    lamps += BbtsFxLights(i.wp, N, lampSkin);
                }

                col += lamps;

                // What makes a face WATER is a see-through tile — but that alone is not enough, and trusting
                // it alone was the bug behind #1372/#1373: clear glass shipped with a fully transparent tile
                // (the image model read "perfectly clear glass" as an alpha channel) and fire carries a real
                // flame cutout, so both fell into the water branch and were rendered as a pond — animated
                // refraction, SSR and a forced opaque composite. Pick them out explicitly, before the branch.
                float isClear = saturate(-i.water.x);     // 1 for glass_clear (the mesher writes -1, #1274)
                float isField = saturate(emission * 4.0); // ~1 for fire + energy fields, 0 for water and glass
                // The mesher's mark alone makes a face water where the open surface is drawn: far out the tile's mip mixes in its
                // solid neighbours, and there a lake (mark 1 exactly) fell back into the glass.
                #ifdef BBTS_SEA_SURFACE
                bool marked = i.water.x > (_Sc_LookWater.x > 1.5 && _Sc_ScreenFx > 0.5 ? 0.5 : 1.01);
                #else
                bool marked = i.water.x > 1.01; // only the sea's own mark goes past 1
                #endif

                float alpha;
                float hazeHeightScale = 1.0; // #2412: 0.5 on a water surface (the mist floor is the water)
                float hazeDone = 0.0;        // #2411: 1 once the screen-space water has hazed itself
                float3 windowGlow = 0.0;     // what a lit window adds to its pane
                if (i.water.x > 6.5)
                {
                    // #3335: Ressaw (mode 7, ChunkMesher.Ressaw.cs) — the milky, glowing still liquid of the buried G.D.S.
                    // ruins. Its own white (the tile), never the world's water colour, and no waves, foam, refraction or
                    // reflection: it stands still. It glows by itself (the emission term above already lifts it past 1, the
                    // bloom catches it; the surface a little more than the sides) under a slow, faint shimmer, and it is MILKY:
                    // half see-through where the view crosses a thin layer, nearly opaque where it runs deep through the liquid
                    // (the depth texture, Medium+) — you make out shapes through it, not detail.
                    float t = _Time.y;
                    float shimmer = 0.5 + 0.5 * sin(i.wp.x * 0.83 + t * 0.47) * sin(i.wp.z * 0.71 - t * 0.39);
                    col += albedo * (0.10 + 0.22 * saturate(N.y)) * (0.6 + 0.4 * shimmer) * shade;
                    alpha = 0.58 + 0.10 * shimmer;
                    if (_Sc_ScreenFx > 0.5)
                    {
                        float2 milkUV = GetNormalizedScreenSpaceUV(i.positionCS);
                        float milkScene = LinearEyeDepth(SampleSceneDepth(milkUV), _ZBufferParams);
                        float milkFrag = -TransformWorldToView(i.wp).z;
                        alpha = lerp(alpha * 0.75, 0.92, saturate(max(0.0, milkScene - milkFrag) / 6.0));
                    }

                    alpha = saturate(alpha);
                    hazeHeightScale = 0.5; // like water: the mist floor lies on the surface (#2412)
                }
                else if (i.water.x > 5.5)
                {
                    // #2134: the dense gas under the gas sea — the floor you see from the islands and sink into, where the bare
                    // heightfield rock used to show. The gas tile's own tones, darkened and pulled towards violet; the warp
                    // itself moves, so the body wells up and folds in place instead of sliding past like the gas above it. Nearly
                    // opaque: nothing under it is meant to be seen. Three noise fields — cheaper than the gas sea's haze.
                    float t = _Time.y;
                    bool palette = _Sc_GasMid.a > 0.5;
                    float3 dLo = (palette ? _Sc_GasLo.rgb : albedo * 0.72) * float3(0.16, 0.12, 0.19);
                    float3 dMid = (palette ? _Sc_GasMid.rgb : albedo) * float3(0.30, 0.23, 0.31);
                    float3 dHi = (palette ? _Sc_GasHi.rgb : albedo * 1.15) * float3(0.52, 0.41, 0.50);

                    float2 layerBase = i.wp.xz + float2(0.7, -0.4) * i.wp.y;
                    float2 p = layerBase / 20.0;
                    float2 warp = float2(BbtsGasFbm(p * 0.7 + float2(t * 0.050, 3.1)), BbtsGasFbm(p * 0.7 + float2(-5.7, t * 0.041)));
                    float field = BbtsGasFbm(p + (warp - 0.5) * 3.0 + float2(t * 0.011, -t * 0.008));

                    float3 dense = lerp(dLo, dMid, smoothstep(0.26, 0.55, field));
                    dense = lerp(dense, dHi, smoothstep(0.62, 0.86, field) * 0.75); // slow pale billows welling up
                    dense *= 0.88 + 0.12 * sin(t * 0.6 + field * 6.2832);             // a slow breathing of the whole body

                    col = dense * light * (0.60 + 0.40 * ndl * lerp(0.7, 1.0, shadow)) * shade;
                    col += dense * nightFill * shade;

                    alpha = saturate(0.90 + 0.08 * (field - 0.5));
                    if (_Sc_ScreenFx > 0.5)
                    {
                        // A sinking body breaks the surface softly, like the gas above.
                        float2 denseUV = GetNormalizedScreenSpaceUV(i.positionCS);
                        float denseScene = LinearEyeDepth(SampleSceneDepth(denseUV), _ZBufferParams);
                        float denseFrag = -TransformWorldToView(i.wp).z;
                        alpha *= lerp(0.45, 1.0, saturate(max(0.0, denseScene - denseFrag) / 1.5));
                    }
                }
                else if (i.water.x > 4.5)
                {
                    // #2128: the gas sea is a drifting haze, not a sheet of tiles. Its tile repeated once per block drew
                    // a grid of stripes; here the colour is a world-space, domain-warped noise field in the tile's own
                    // tones (lo = the troughs, mid = the body, hi = the lit tops), dragged along by the storm, with
                    // wisps sampled UNDER the surface along the view ray so the haze has depth. No waves, foam, glint,
                    // refraction or reflection — it is gas, not water.
                    float t = _Time.y;
                    float3 Vw = normalize(i.wp - _WorldSpaceCameraPos);
                    bool palette = _Sc_GasMid.a > 0.5;
                    float3 gLo = palette ? _Sc_GasLo.rgb : albedo * 0.72;
                    float3 gMid = palette ? _Sc_GasMid.rgb : albedo;
                    float3 gHi = palette ? _Sc_GasHi.rgb : albedo * 1.15;

                    float2 drift = float2(0.55, 0.18) * t; // blocks per second — the gale drags the haze along
                    // The body: a large, slow colour field tens of blocks across. Height enters as an offset, so a side
                    // face does not smear one column of the pattern down its whole height.
                    float2 layerBase = i.wp.xz + float2(0.7, -0.4) * i.wp.y;
                    float2 p = (layerBase + drift) / 34.0;
                    float2 warp = float2(BbtsGasFbm(p * 0.6 + 7.3), BbtsGasFbm(p * 0.6 - 3.9));
                    float field = BbtsGasFbm(p + (warp - 0.5) * 2.2 + float2(0.0, t * 0.006));

                    // Wisps: thin streaks stretched along the wind, sampled 1.5 / 4 / 7 blocks under the surface along the
                    // view ray (1 / |V.y| lengthens the offset at a grazing view). Each layer drifts at its own pace, so
                    // looking across the sea they slide over each other like haze at different depths. The Low and
                    // Potato presets (no screen effects) keep the top layer only.
                    float slant = 1.0 / max(abs(Vw.y), 0.2);
                    float2 q = (layerBase + Vw.xz * (1.5 * slant) + drift * 1.4) * float2(1.0 / 26.0, 1.0 / 9.0);
                    float wisp = smoothstep(0.48, 0.78, BbtsGasFbm(q + warp * 0.8)) * 0.75;
                    if (_Sc_ScreenFx > 0.5)
                    {
                        q = (layerBase + Vw.xz * (4.0 * slant) + drift * 1.1) * float2(1.0 / 30.0, 1.0 / 11.0);
                        wisp += smoothstep(0.48, 0.78, BbtsGasFbm(q + 17.0)) * 0.50;
                        q = (layerBase + Vw.xz * (7.0 * slant) + drift * 0.8) * float2(1.0 / 36.0, 1.0 / 13.0);
                        wisp += smoothstep(0.48, 0.78, BbtsGasFbm(q - 29.0)) * 0.35;
                    }

                    wisp = saturate(wisp);
                    float graze = 1.0 - abs(Vw.y);

                    float3 gas = lerp(gLo, gMid, smoothstep(0.30, 0.52, field));
                    gas = lerp(gas, gHi, smoothstep(0.55, 0.78, field) * 0.85);
                    gas = lerp(gas, gHi * 1.12, wisp * 0.80);             // the wisps are the lightest, thickest haze
                    gas = lerp(gas, gHi, graze * graze * graze * 0.45); // and it pales towards the horizon, like any haze

                    // A haze scatters light through its body, so an island's shadow only dims it a little — a crisp,
                    // block-stepped shadow on a fog bank reads as a solid floor.
                    float fogShadow = lerp(0.6, 1.0, shadow);
                    col = gas * light * (0.62 + 0.38 * ndl * fogShadow) * shade;
                    col += gas * nightFill * shade;
                    col += gas * light * pow(saturate(dot(Vw, L)), 6.0) * 0.30; // forward scatter: towards the sun the haze glows

                    // Opacity: a thick haze you see only a little way into — thinner in the troughs, thicker in the
                    // wisps, closing to a solid wall towards the horizon.
                    alpha = 0.72 + 0.14 * (field - 0.5) + 0.18 * wisp;
                    alpha = lerp(alpha, 1.0, graze * graze * 0.85);

                    if (_Sc_ScreenFx > 0.5)
                    {
                        // Where something breaks the surface (a pylon, a deck leg, a sinking player) the haze thins out
                        // softly instead of drawing water's white foam line.
                        float2 gasUV = GetNormalizedScreenSpaceUV(i.positionCS);
                        float gasScene = LinearEyeDepth(SampleSceneDepth(gasUV), _ZBufferParams);
                        float gasFrag = -TransformWorldToView(i.wp).z;
                        alpha *= lerp(0.35, 1.0, saturate(max(0.0, gasScene - gasFrag) / 1.5));
                    }

                    alpha = saturate(alpha);
                }
                else if ((tex.a < 0.95 || marked) && isClear < 0.5 && isField < 0.5)
                {
                    // Water: a clear blue body (no milky frost), alpha straight from the tile, so you see into
                    // and through it while swimming.
                    alpha = tex.a;
                    hazeHeightScale = 0.5; // #2412: half the height fog on a water surface (see BbtsHazeAmountScaled)
                    if (_Sc_WaterMode <= 0.5)
                    {
                        col = BbtsWaterBody(col, albedo); // the classic water; a world's own water colour is laid on below
                    }

                    // #1758 (school club wave 3): the world's water colour. A luminance recolour keeps the wave
                    // shading (WaterTintAt, further up). The screen-space block below composites the BED through the water
                    // and tints the depths, and both follow `wtint` too, or a sandy shallow sea reads
                    // as sand with a faint hue and a deep one as the classic blue (seen in a playtest, 2026-09-11).
                    if (_Sc_WaterMode > 0.5)
                    {
                        float wlum = dot(col, float3(0.299, 0.587, 0.114));
                        col = lerp(col, wlum * wtint * 2.2, 0.85);
                    }

                    float mode = i.water.x;
                    float t = _Time.y;
                    float foamKeep = 0.0; // How much of the surface is white foam or a brook's streaks
                    float3 Vw = normalize(i.wp - _WorldSpaceCameraPos);
                    float eyeDist = distance(i.wp, _WorldSpaceCameraPos);
                    float flatDist = distance(i.wp.xz, _WorldSpaceCameraPos.xz);
                    bool dive = _Sc_Underwater.x > 0.5; // from below the surface has a look of its own (#4718): a window overhead, the water itself around it
                    bool painted = _Sc_LookSea.y > 0.5; // a water tile a player painted keeps its picture as the water's colour
                    // The open surface of Medium and High (WaterSurface.hlsl), seen from above; the sides of a body of water, a painted
                    // tile and whatever carries no water mode keep the plain one.
                    #ifdef BBTS_SEA_SURFACE
                    bool sea = _Sc_LookWater.x > 1.5 && mode > 0.5 && abs(N.y) > 0.5 && !dive && !painted;
                    #endif
                    float cloudSun = 1.0; // the clouds' shadow on this spot, for the body, the web of light and the glitter
                    if (mode < 3.5 && !dive && !painted)
                    {
                        // Water is not a tinted pane: its body has a colour of its own, deep and the same from every distance (the
                        // far sea takes it from the same functions), whatever the tile's picture is.
                        cloudSun = _Sc_ScreenFx > 0.5 ? BbtsCloudShade(i.wp) : 1.0;
                        col = BbtsWaterDeep(waterHue) * (_Sc_ScreenFx > 0.5 ? 1.0 : BBTS_WATER_PLAIN)
                            * (BbtsWaterLit(light, sunLight, BbtsSunFacing(ndl) * shadow * cloudSun, i.sky) + BbtsDarkFloor() * (1.0 - i.sky)) * shade
                            + lamps;
                    }

                    // The open side of a body of water belongs to its surface (#4722): lighter just below the edge, where the light comes
                    // in, and a little darker further down. `under` = how far below the face's own upper edge, by the tile's coordinate
                    // (its inset is 0.001 of the atlas): under a ceiling a side is a whole block high, elsewhere it ends at the surface.
                    // The layers below the top one (#4728, the mesher's marks 0.25 and 0.375) have no edge and go on in its lower tone.
                    bool brink = plainFlank && abs(N.y) < 0.5 && !dive;
                    float under = brink && i.water.x < 0.125 ? 1.0 - saturate((frac(i.uv.y * 32.0) - 0.032) / 0.936) : 1.0;
                    col *= brink ? lerp(1.25, 0.90, smoothstep(0.0, 1.0, under)) : 1.0;

                    float3 ownBody = col; // the body alone: what lies on it is added once the depth is known
                    float3 laidOn = float3(0.0, 0.0, 0.0); // a brook's bright ripples
                    if (mode > 3.5)
                    {
                        // Waterfall flank: a bright sheet of strands racing straight DOWN the face, procedural on the world
                        // position (atlas UVs can't scroll).
                        float2 fall = BbtsWaterFall(i.wp, N, Vw, eyeDist, t, _Sc_ScreenFx > 0.5);
                        float3 spray = lerp(dot(light, float3(0.2126, 0.7152, 0.0722)).xxx, light, 0.3); // thin white in a warm sun's full colour is brown on dark water
                        spray += 3.0 * dot(lamps, float3(0.2126, 0.7152, 0.0722)); // a lamp on the fall whitens its strands too, or they lay dark in the beam
                        col += spray * 0.12 * fall.y;
                        col = lerp(col, spray * float3(0.95, 0.98, 1.0), fall.x * 0.45);
                        alpha = saturate(alpha + fall.x * 0.30 + fall.y * 0.06);
                    }
                    else
                    {
                        // #1749: below the waterfall there is no branch. Open water, brook (along X and/or Z)
                        // and calm basin are WEIGHTS the mesher averages over block corners, so a body of
                        // varying width — or one full of reeds — blends from one look to the next instead of
                        // switching per cell and drawing a mosaic of ripple directions and brightness tiles.
                        float open = saturate(mode - 1.0);
                        float wX = saturate(i.water.z);
                        float wZ = saturate(i.water.w);
                        float calm = saturate(1.0 - open - wX - wZ);

                        // Brook: bright ripple bands + thin white streaks racing along the flow axis, one set
                        // per axis, each weighted. Procedural on world position — atlas UVs cannot scroll.
                        float ripSum = 0.0, streakSum = 0.0;
                        UNITY_BRANCH
                        if (wX > 0.001)
                        {
                            float ph = i.wp.x * 1.9 - t * 5.5;
                            float rip = 0.5 + 0.5 * sin(ph + sin(i.wp.z * 2.7) * 1.2);
                            float streak = smoothstep(0.86, 1.0, sin(ph * 1.31 + i.wp.z * 3.1));
                            ripSum += wX * rip;
                            streakSum += wX * streak;
                        }
                        UNITY_BRANCH
                        if (wZ > 0.001)
                        {
                            float ph = i.wp.z * 1.9 - t * 5.5;
                            float rip = 0.5 + 0.5 * sin(ph + sin(-i.wp.x * 2.7) * 1.2);
                            float streak = smoothstep(0.86, 1.0, sin(ph * 1.31 - i.wp.x * 3.1));
                            ripSum += wZ * rip;
                            streakSum += wZ * streak;
                        }
                        laidOn = light * (0.10 * ripSum);
                        col += laidOn;
                        col = lerp(col, light * float3(0.95, 0.97, 1.0), streakSum * 0.35);
                        alpha = saturate(alpha + streakSum * 0.20 + ripSum * 0.04);
                        foamKeep = saturate(streakSum * 0.35);

                        // Open water: a soft moving sun glint, plus an animated rippled foam band where the
                        // surface meets the shore (i.water.y fades over the last three blocks).
                        // On Medium and High the ripples themselves carry the light (BbtsWaterSlope); the lower tiers and a painted
                        // tile take the plain glint, for the light and for the shimmer below.
                        bool simple = _Sc_ScreenFx <= 0.5 || dive || painted;
                        float3 glint = float3(0.0, 0.0, 0.0);
                        UNITY_BRANCH
                        if (simple)
                        {
                            // Mostly in the water's cool hue: a thin veil of a warm sun's gold on blue water is brown.
                            glint = lerp(light, dot(light, float3(0.2126, 0.7152, 0.0722)) * float3(0.68, 1.05, 1.25), 0.7) * BbtsPlainGlint(i.wp.xz, t, eyeDist, abs(Vw.y));
                            col += 0.06 * ndl * glint * open;
                        }

                        float foam = i.water.y * open;
                        #ifdef BBTS_SEA_SURFACE
                        foam = sea ? 0.0 : foam; // a thin veil of white in a warm sun's colour is brown mud on dark water; the open surface has its line at the bank
                        #endif
                        if (foam > 0.01)
                        {
                            float cell = _Sc_ScreenFx > 0.5
                                ? BbtsNoise2(i.wp.xz * 1.9 + float2(t * 0.12, -t * 0.09)).x
                                : frac(sin(dot(floor(i.wp.xz * 3.0), float2(12.9898, 78.233))) * 43758.5453);
                            float surge = 0.55 + 0.45 * sin(t * 1.6 + (i.wp.x + i.wp.z) * 0.9 + cell * 6.2832);
                            float f = saturate(foam * surge * (0.6 + 0.6 * cell));
                            col = lerp(col, light * float3(0.97, 0.99, 1.0), f * 0.85);
                            alpha = saturate(alpha + f * 0.45);
                            foamKeep = max(foamKeep, f * (_Sc_ScreenFx > 0.5 ? 0.25 : 0.50));
                        }

                        if (brink)
                        {
                            // The edge itself: a thin line of light that wavers a little, gone before it is thinner than a pixel.
                            float ebb = _Sc_ScreenFx > 0.5 ? BbtsNoise2(float2((i.wp.x + i.wp.z) * 1.3 + t * 0.25, t * 0.3)).x : 0.5;
                            float brim = (1.0 - smoothstep(0.015, 0.045 + 0.05 * ebb, under)) * (1.0 - smoothstep(18.0, 40.0, eyeDist));
                            col = lerp(col, light * float3(0.95, 0.98, 1.0), brim * 0.30);
                            foamKeep = max(foamKeep, brim * (0.20 + 0.20 * ebb));
                        }

                        // Calm basin: a barely-there slow shimmer for whatever weight is left.
                        if (simple)
                        {
                            col += 0.05 * calm * glint;
                        }
                    }

                    // Screen-space water (depth colour, refraction, SSR) needs the depth + opaque textures, which
                    // Potato/Low switch off — gate the whole block so on those presets the water keeps a simple look (the
                    // branch below it; no sampling of unbound textures → never black/garbage). Falling water
                    // (mode 4) is a VERTICAL sheet: the depth/refraction/SSR assume a flat surface and would
                    // blue it out opaque + reflect wrong, so skip it and keep the simple streaky cascade look.
                    if (_Sc_ScreenFx > 0.5 && mode < 3.5)
                    {
                    // How much water sits between the surface and the bed or object behind this pixel.
                    float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    float fragEye = -TransformWorldToView(i.wp).z;
                    float column = max(0.0, sceneEye - fragEye); // metres of water column ALONG THE VIEW RAY
                    // The VERTICAL water depth: at a shallow viewing angle the ray travels far through even knee-deep water
                    // (1/cos blow-up). Scaling by |V.y| recovers ~true depth.
                    float vertical = column * max(abs(Vw.y), 0.08); // floor keeps near-horizontal rays finite
                    float depth01 = saturate(vertical / 16.0);
                    // What the clear-water terms scale with. Seen from above only: under water this branch draws the surface
                    // from below, where the "bed" is the world above it.
                    float lab = dive ? 0.0 : saturate(_Sc_LookWater.x);
                    float shallow = 1.0 - saturate(vertical / 3.5); // 1 at the waterline … 0 from 3.5 m of water

                    // The ripples; the sides of a body of water have none.
                    bool top = abs(N.y) > 0.5;
                    float nearWater = BbtsNearWater(flatDist); // what the far sea does not know ends before it begins
                    // On the open sea, away from any shore, only the tips of water plants come up to the surface. Some way off they
                    // are thinner than a pixel, and their outlines and mirror images flickered there as rows of dashes.
                    float weeds = top ? saturate(i.water.x - 1.0) * (1.0 - saturate(i.water.y * 4.0)) * smoothstep(12.0, 30.0, eyeDist) : 0.0;
                    float3 wave = float3(0.0, 0.0, 0.0);
                    if (top)
                    {
                        #ifdef BBTS_SEA_SURFACE
                        [branch] if (sea) { wave = BbtsSeaSlope(i.wp.xz, t, eyeDist, abs(Vw.y)); } else
                        #endif
                        { wave = BbtsWaterSlope(i.wp.xz, t, eyeDist, abs(Vw.y)); }
                        wave *= lerp(1.0, lerp(0.75, 1.0, saturate(i.water.x - 1.0)), nearWater); // a lake lies calmer than the sea
                    }

                    // Refraction: composite the bed ourselves from the opaque texture, sampled at a wave-distorted
                    // screen position, so the surface BENDS what's beneath it (plain alpha-blending can't), and output
                    // opaque. The bend is a fixed size in the world, so it shrinks on screen with distance. Where the bent look
                    // would land on something in front of the water, the straight one is taken.
                    float2 bedUV = screenUV + wave.xy * (0.60 * (1.0 - depth01) / max(eyeDist * 0.35, 1.0));
                    float3 bend = float3(0.0, 0.0, 0.0);
                    #ifdef BBTS_SEA_SURFACE
                    if (sea)
                    {
                        float sunk = column * eyeDist / max(fragEye, 1e-3);
                        bend = BbtsSeaBend(wave.xy, sunk * abs(Vw.y));
                        bedUV = BbtsSeaScreen(i.wp + Vw * sunk + bend, screenUV);
                    }
                    #endif
                    // From below the world above is bent by the ripples alone: before the open sky there is no depth to go by.
                    bedUV = dive ? screenUV + wave.xy * (0.25 / max(eyeDist * 0.35, 1.0)) : bedUV;
                    int2 depthSize = (int2)_CameraDepthTexture_TexelSize.zw;
                    int2 bentAt = clamp((int2)(bedUV * depthSize), int2(0, 0), depthSize - 1);
                    bedUV = LinearEyeDepth(LoadSceneDepth((uint2)bentAt), _ZBufferParams) < fragEye ? screenUV : bedUV;
                    float3 bed = SceneColorAt(bedUV);

                    // #2411: haze the water's OWN colour here, before the composite. The bed arrives through the opaque
                    // copy already hazed by the opaque pass, and so does every SSR hit below, so the old pass over the
                    // finished composite veiled shallow water twice — the sea was the haziest surface in the frame.
                    // #2412: the height fog at half strength (hazeHeightScale), see BbtsHazeAmountScaled.
                    float4 hz = BbtsHaze(i.wp, i.sky, hazeHeightScale); // #3265: the real skylight; #3271: colour in one pass
                    float haze = hz.a;
                    if (dive)
                    {
                        // From below (#4718): steeply one looks out at the world above; flatter than Snell's window the surface mirrors
                        // only the water, which is the murk. No sky and nothing from the screen is mirrored: whether a ripple's ray
                        // met something was a red or a blue speck at sunset.
                        float2 lull = wave.xy * 0.5;
                        float2 below = top ? BbtsWaterBelow(Vw, lull) : float2(1.0, 1.0); // a side is a thin sheet
                        float3 own = _Sc_FogSky.rgb * (below.y * saturate(BbtsSkyLightScale(i.sky) + _Sc_Indoor * 0.5 * (1.0 - i.sky))); // the murk knows no cave
                        float edge = 1.0 - saturate(column / 0.55); // a faint line where something breaks the surface
                        float froth = BbtsNoise2(i.wp.xz * 2.6 + float2(t * 0.5, -t * 0.4)).x;
                        float ef = saturate(edge * edge * smoothstep(0.25, 0.75, froth + edge * 0.35) * lerp(0.45, 1.0, saturate(i.water.x - 1.0)));
                        own = lerp(own, dot(light, float3(0.2126, 0.7152, 0.0722)).xxx, ef * 0.25);
                        if (top)
                        {
                            own += BbtsHeadlampMirror(i.wp, reflect(Vw, normalize(float3(-lull.x, 1.0, -lull.y)))) * (1.0 - below.x);
                        }

                        own = painted ? lerp(own, col, alpha) : own;
                        own = lerp(own, hz.rgb, haze);
                        float3 outside = lerp(bed, own, painted ? alpha : 0.35); // the opaque copy carries the murk already
                        if (_Sc_WaterMode > 0.5)
                        {
                            float clum = dot(outside, float3(0.299, 0.587, 0.114));
                            outside = lerp(outside, clum * wtint * 1.7, 0.25 * (1.0 - haze)); // #1758: seen through coloured water
                        }

                        col = lerp(own, outside, below.x);
                    }
                    else
                    {
                        // The way the light goes through the water: the depth, and almost half of the longer way a flat view takes.
                        // The first hand of water counts for more, so a river one block deep is a river and not a glazed bed.
                        // Clear shallows (WaterShallows.hlsl) show the bed well in the first metre; the sides of a body of water, a
                        // painted tile and whatever carries no water mode keep the plain rule.
                        #ifdef BBTS_CLEAR_SHALLOWS
                        bool clear = _Sc_LookWater.w > 0.5 && top && !painted && i.water.x > 0.5;
                        #else
                        const bool clear = false;
                        #endif
                        // `column` is measured along the view axis, so toward the screen's edge it is little more than half of the water
                        // there. The clear shallows run through several hues on the way down and take the eye's ray itself, or the same
                        // spot changed its colour as the player turned. The plain rule keeps its measure and with it its picture.
                        float ray = column * eyeDist / max(fragEye, 1e-3);
                        float deep = ray * max(abs(Vw.y), 0.08);
                        float way = max(clear ? BbtsShallowShore(BbtsShallowWay(deep, ray), saturate(i.water.y)) : 0.60 + vertical + 0.45 * max(column - vertical, 0.0), 6.0 * weeds);
                        way += clear ? 0.9 * BbtsWaterNight() : 0.0; // by night the water closes sooner: dark teal, not a lit bed
                        float bedBlur = smoothstep(4.0, 10.0, way);
                        if (bedBlur > 0.0)
                        {
                            // Down to 4 m of water the bed is sharp; below that its finest detail goes. Rows of water plants, each only
                            // a pixel wide, drew a regular comb over a deep lake.
                            bed = 0.2 * (bed + BedAround(bedUV, _CameraOpaqueTexture_TexelSize.xy * lerp(clear ? 0.0 : 0.5, 3.0, bedBlur)));
                        }
                        else if (clear)
                        {
                            bed = SharpBed(bed, bedUV, eyeDist, way);
                        }

                        float3 bedWp = i.wp + Vw * ray;
                        float3 shallowHue = BbtsShallowHue(waterHue, way);
                        bed = painted ? bed : clear ? BbtsShallowBed(bed, shallowHue, way) : BbtsWaterBed(bed, waterHue, vertical);
                        float webShare = clear ? BbtsLightWebShare(deep, way, eyeDist, abs(Vw.y)) * _Sc_LookWater.y * lab * saturate(i.sky * 2.0) : 0.0;
                        // A low sun writes it too. The moon writes a tenth: at more, a dark pond had a floor of pale green marble.
                        webShare *= max(smoothstep(0.0, 0.20, ndl) * shadow * cloudSun, 0.1 * BbtsMoonUp());
                        if (webShare > 0.004)
                        {
                            webShare *= BbtsFlatBed(bedWp, eyeDist, float2(-1.25, -0.25)); // whole up to the block's border, or the web had a grid
                            bed = BbtsWebOnBed(bed, bedWp + bend, deep, t, webShare, sunLight); // it sways with the bed it lies on
                        }

                        float webNear = 1.0 - smoothstep(20.0, 55.0, eyeDist); // farther out its threads are thinner than a pixel
                        float3 webLight = sunLight * (saturate(ndl * 1.5) * shadow)
                            + BbtsNightFill(sunLight, float3(0.0, 1.0, 0.0), i.sky) * (2.0 * BbtsMoonUp());
                        if (!clear && lab > 0.0 && shallow > 0.0 && webNear > 0.0 && dot(webLight, float3(1.0, 1.0, 1.0)) > 0.0)
                        {
                            // The sun's dancing web of light on the bed while the water is shallow and sunlit: bright threads where
                            // two drifting noises are equal, so the light closes into a net instead of lying there in spots.
                            float ground = BbtsFlatBed(bedWp, eyeDist, float2(-1.0, 1.0));
                            float2 cuv = bedWp.xz * 0.22;
                            float ca = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, cuv + float2(t * 0.02, t * 0.014), 0).r;
                            float cb = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, cuv.yx * 1.3 - float2(t * 0.018, -t * 0.013), 0).r;
                            float web = saturate(1.0 - abs(ca - cb) * 5.5);
                            web = web * web * web * sqrt(shallow) * ground * webNear * saturate(i.sky * 2.0);
                            // Half in the bed's colour, half in the plain light: pale threads, not the sand once more in orange.
                            float3 thread = 0.5 * bed + 0.5 * dot(bed, float3(0.2126, 0.7152, 0.0722));
                            bed += thread * webLight * (web * 1.6 * _Sc_LookWater.y * lab);
                        }

                        // The water swallows the bed's light with every metre and sends back its own colour instead: the shallows show
                        // a dimmed, tinted bed, the deep nothing but water. Where nothing was drawn below the surface (the bed's chunk
                        // is not there yet) the copy holds the bright sky — there the water keeps its own colour. A painted
                        // tile covers at least half of the bed, or its pattern would be lost.
                        float3 through = (clear ? BbtsShallowClear(waterHue, way) : BbtsWaterClear(waterHue, way)) * nearWater;
                        through = painted ? min(through, 0.5) : through;
                        through = sceneEye > _ProjectionParams.z * 0.95 ? float3(0.0, 0.0, 0.0) : through;
                        // The bed throws light back into the shallows.
                        float3 body = clear ? BbtsShallowBody(ownBody, shallowHue, exp(-0.45 * deep) * nearWater) : ownBody * (1.0 + 1.3 * exp(-0.55 * vertical) * nearWater);
                        #ifdef BBTS_SEA_SURFACE
                        [branch] if (sea) { body = BbtsSeaBody(body, waterHue, lerp(20.0, way, nearWater)) * BbtsSeaFacet(wave.xy, normalize(_Sc_SunDir.xyz), abs(Vw.y), eyeDist); } else
                        #endif
                        { body *= BbtsWaterFacet(wave.xy, normalize(_Sc_SunDir.xyz)); }
                        float3 surface = lerp(body + laidOn, hz.rgb, haze);
                        col = bed * through + surface * (1.0 - through);

                        // White on top: the foam and the streaks from above, and a thin bright line where the water meets the shore or
                        // anything that breaks its surface — it keeps about a pixel and a half with distance, so a lake has an outline.
                        // Close to it the line breaks up into froth, more on the open sea than on a lake.
                        float behind = clear ? ray : column;
                        float reachOut = 0.20 + 0.004 * eyeDist;
                        float shoreLine = top ? (1.0 - smoothstep(0.35 * reachOut, reachOut, behind)) * (1.0 - weeds) : 0.0;
                        float edge = top ? (1.0 - saturate(behind / 0.70)) * (1.0 - weeds) : 0.0;
                        float openSea = saturate(i.water.x - 1.0);
                        if (edge > 0.01)
                        {
                            float froth = BbtsNoise2(i.wp.xz * 2.6 + float2(t * 0.5, -t * 0.4)).x;
                            // Before clear shallows only a thin line is white: patches of froth would lie over the bed they are to show.
                            foamKeep = max(foamKeep, edge * smoothstep(0.30, 0.75, froth + edge * 0.35) * lerp(0.35, 0.75, openSea) * (clear ? 0.5 : 1.0));
                            shoreLine = clear ? BbtsLapLine(i.wp.xz, t, behind, eyeDist, froth) * (1.0 - weeds)
                                : shoreLine * lerp(0.75 + 0.5 * froth, 1.0, saturate(eyeDist / 40.0));
                        }

                        #ifdef BBTS_SEA_SURFACE
                        // The bank the eye looks over hides its own wall from the depth texture: there the same line is drawn from the
                        // land beyond the block's border.
                        [branch] if (sea && eyeDist < 60.0)
                        {
                            shoreLine = max(shoreLine, BbtsSeaBankLine(i.wp, Vw, t, screenUV, eyeDist) * (1.0 - weeds));
                        }
                        #endif

                        float white = saturate(max(foamKeep, shoreLine * lerp(0.45, 0.65, openSea) * (clear ? 0.9 : 1.0)));
                        float3 foamLit = light * float3(0.92, 0.97, 1.0) * lerp(0.62, 1.0, saturate(ndl * 1.5) * shadow);
                        col = lerp(col, lerp(foamLit, hz.rgb, haze), white);
                    }

                    // Screen-space reflection on the surface: mirror the view ray about the (wave-rippled) normal
                    // and march it through the depth buffer; on a hit reflect the opaque colour there, else fall
                    // back to the sky. Blended by Fresnel (grazing angles reflect most) + a tight sun glint. This
                    // is SSR localised to WATER — no full-screen pass, so no darkening risk, and it only reflects
                    // the surface that should (the sea), never matte walls.
                    // Stronger wave perturbation on the reflection ray breaks the mirror into a soft, watery
                    // reflection instead of a hard pixel-perfect one. (Vw declared above for the depth measure.)
                    // The shore is mirrored by a ray that takes a part of the ripples' tilt, so it stays one image that wavers; the
                    // sky by the whole tilt, so every wavelet shows a light or a dark side.
                    float3 rn = normalize(N - float3(wave.x, 0.0, wave.y));
                    float3 Rw = reflect(Vw, normalize(N - float3(wave.x, 0.0, wave.y) * 0.60));
                    Rw.y = N.y > 0.5 ? max(Rw.y, 0.02) : Rw.y; // a ripple never mirrors what lies under the surface
                    // Looking down one sees INTO the water (#2413), at a flat view it is a mirror: BbtsWaterMirror, the far
                    // sea's too. From below nothing is mirrored here (#4718).
                    float facing = BbtsWaterFacing(Vw, rn, wave.z);
                    float mirror = dive ? 0.0
                        : BbtsWaterMirror(facing, shallow * lab, flatDist, saturate(i.sky * 2.0)) * (1.0 - haze); // the veil lies before the mirror as well
                    #ifdef BBTS_SEA_SURFACE
                    mirror = sea ? BbtsSeaMirror(facing, shallow, flatDist, saturate(i.sky * 2.0)) : mirror; // its veil comes off below, after what a cloud adds, as on the far sea
                    float bareMirror = mirror * (1.0 - haze);
                    #endif
                    // Most of a water reflection is the sky (#3265: none in a cave).
                    float3 skyRay = N.y > 0.5 && !dive ? BbtsWaterSkyRay(Vw, rn, wave.z) : Rw;
                    float3 skyCol = BbtsMirrorSky(skyRay, _Sc_Sky.rgb);
                    #ifdef BBTS_SEA_SURFACE
                    [branch] if (sea)
                    {
                        float4 seen = BbtsSeaSky(skyCol, _Sc_Sky.rgb, BbtsSeaCloudRay(Rw, skyRay, BbtsSeaPush(wave.xy, Vw)), BbtsSeaSoft(wave.z));
                        skyCol = seen.rgb;
                        mirror = lerp(mirror, BbtsSeaBright(mirror, seen.a, facing), saturate(i.sky * 2.0)) * (1.0 - haze);
                    }
                    else
                    #endif
                    if (!dive)
                    {
                        skyCol = BbtsMirrorClouds(skyCol, _Sc_Sky.rgb, normalize(lerp(Rw, skyRay, 0.35)));
                    }

                    skyCol *= BbtsSkyLightScale(i.sky);
                    float3 reflCol = skyCol;
                    // Far out only the sky: single hits shimmered in lines, and the far sea mirrors nothing else.
                    float skyFrom = _Sc_LookSea.z > 0.0 ? clamp(_Sc_LookSea.z, 48.0, 160.0) : 160.0;
                    float shoreSeen = 1.0 - smoothstep(0.45 * skyFrom, skyFrom, eyeDist);
                    int steps = 14;
                    #ifdef BBTS_SEA_SURFACE
                    // Looked at steeply the water shows its bed: a dim image of the bank lay on it there as a grey strip with a hard end, and
                    // that of an orange bank on blue water as a violet one. Where the image counts for nothing none is searched for.
                    steps = sea ? 0 : 14;
                    shoreSeen *= sea ? 1.0 - smoothstep(0.42, 0.70, facing) : 1.0;
                    [branch] if (sea && shoreSeen * mirror > 0.004)
                    {
                        float4 shore = BbtsSeaShore(skyCol, i.wp, normalize(Rw + BbtsSeaPush(wave.xy, Vw) * 0.5), shoreSeen, weeds); // its sides broken like a cloud's
                        reflCol = shore.rgb;
                        mirror = lerp(mirror, bareMirror, shore.a); // a cloud hidden behind the bank adds nothing, or its outline shows in the bank's image
                    }
                    #endif
                    steps = dive ? 0 : steps;
                    #ifdef BBTS_MIDDLE_BLOCKS
                    steps = shoreSeen * mirror > 0.004 ? steps : 0; // on a lake too no image is searched for where it counts for nothing
                    #endif
                    float3 sp = i.wp;
                    float3 spBefore = i.wp;
                    float stepLen = 0.5;
                    // Texel LOADS, not samples, inside the march: a sample needs screen derivatives, which a loop
                    // with a data-dependent exit cannot provide — GLES3 only warned ("gradient instruction in a
                    // loop"), WebGPU's WGSL rejects it (#2390). UV × the texture's own size is the texel: the opaque
                    // copy is half-size (the URP asset downsamples it 2× bilinear, #1520) and its _TexelSize says so.
                    int2 colorSize = (int2)_CameraOpaqueTexture_TexelSize.zw;
                    [loop] for (int k = 0; k < steps; k++)
                    {
                        spBefore = sp;
                        sp += Rw * stepLen;
                        float thick = max(4.0, stepLen * 1.2); // a long step may land well behind the thing it hit
                        stepLen *= 1.35;
                        float4 cp = TransformWorldToHClip(sp);
                        if (cp.w <= 0.0) { break; }
                        float2 ruv = cp.xy / cp.w * 0.5 + 0.5;
                        if (_ProjectionParams.x < 0.0) { ruv.y = 1.0 - ruv.y; }
                        if (ruv.x < 0.0 || ruv.x > 1.0 || ruv.y < 0.0 || ruv.y > 1.0) { break; }
                        int2 dp = clamp((int2)(ruv * depthSize), int2(0, 0), depthSize - 1);
                        float hitEye = LinearEyeDepth(LoadSceneDepth((uint2)dp), _ZBufferParams);
                        float rayEye = -TransformWorldToView(sp).z;
                        if (rayEye > hitEye + 0.1 && rayEye < hitEye + thick)
                        {
                            // Close in on the hit between the last two steps, so a far shore's reflection has a clean edge.
                            float3 nearP = spBefore, farP = sp;
                            [unroll] for (int b = 0; b < 4; b++)
                            {
                                float3 midP = (nearP + farP) * 0.5;
                                float4 mcp = TransformWorldToHClip(midP);
                                float2 muv = mcp.xy / max(mcp.w, 1e-4) * 0.5 + 0.5;
                                if (_ProjectionParams.x < 0.0) { muv.y = 1.0 - muv.y; }
                                int2 mdp = clamp((int2)(muv * depthSize), int2(0, 0), depthSize - 1);
                                bool behind = -TransformWorldToView(midP).z > LinearEyeDepth(LoadSceneDepth((uint2)mdp), _ZBufferParams) + 0.05;
                                if (behind) { farP = midP; ruv = muv; } else { nearP = midP; }
                            }

                            // The mirror image is soft everywhere and drawn out up and down, the more the farther the mirrored
                            // thing stands from the water: small ripples smear a reflection along the view more than sideways.
                            int2 rp = (int2)(ruv * colorSize);
                            float reach = distance(i.wp, farP);
                            float spread = colorSize.y * lerp(0.004, 0.015, saturate(reach / 40.0));
                            int side = max(1, (int)(colorSize.x * 0.002));
                            int2 lo = int2(0, 0), hi = colorSize - 1;
                            float3 sum = LoadSceneColor((uint2)clamp(rp, lo, hi)) * 0.22;
                            [unroll] for (int s = 1; s <= 3; s++)
                            {
                                int dy = (int)max(s, spread * s);
                                int dx = (s & 1) == 0 ? -side : side;
                                float w = s == 1 ? 0.18 : s == 2 ? 0.13 : 0.08;
                                sum += (LoadSceneColor((uint2)clamp(rp + int2(dx, dy), lo, hi))
                                      + LoadSceneColor((uint2)clamp(rp - int2(dx, dy), lo, hi))) * w;
                            }

                            // Toward the frame's border the image gives way to the sky, so nothing pops when it leaves the screen.
                            float2 rim2 = smoothstep(0.0, 0.08, ruv) * smoothstep(0.0, 0.08, 1.0 - ruv);
                            float tips = weeds * (1.0 - smoothstep(0.2, 0.6, farP.y - i.wp.y)); // no mirror image of a plant's tip
                            reflCol = lerp(skyCol, sum, rim2.x * rim2.y * (1.0 - tips) * shoreSeen);
                            break;
                        }
                    }
                    if (!dive && !painted)
                    {
                        #ifdef BBTS_SEA_SURFACE
                        if (sea) { reflCol = BbtsSeaTinted(reflCol, waterHue, facing); } else
                        #endif
                        { reflCol = BbtsWaterTinted(reflCol, waterHue, facing); }
                    }

                    // Glint capped well below the old x4 blow-out: it should sparkle, not white out the bed below.
                    float sunSpec = min(pow(saturate(dot(Rw, normalize(_Sc_SunDir.xyz))), 220.0) * 1.5, 1.5);
                    reflCol += sunLight * BbtsSkyLightScale(i.sky) * sunSpec * (1.0 - haze); // the glint fades with the veil (#3265: and in a cave)
                    reflCol += BbtsHeadlampMirror(i.wp, Rw) * (1.0 - haze); // #3229: a lamp shining across the lake mirrors in it
                    col = lerp(col, reflCol, mirror); // #2413
                    // The sun's path lies on top: the soft mirror does not dim it.
                    float pathLight = max(shadow, BbtsMoonUp()); // the shadow map knows the sun only, not the moon
                    if (lab > 0.0 && pathLight > 0.0)
                    {
                        float path;
                        #ifdef BBTS_SEA_SURFACE
                        [branch] if (sea) { path = BbtsSeaGlitter(normalize(_Sc_SunDir.xyz), Vw, wave, facing, i.wp.xz, t, eyeDist, cloudSun); } else
                        #endif
                        { path = BbtsSunPath(normalize(_Sc_SunDir.xyz), Vw, wave, facing, i.wp.xz, t, eyeDist); }
                        col += sunLight * BbtsSkyLightScale(i.sky) * (path * pathLight * _Sc_LookWater.z * lab * (1.0 - haze));
                    }

                    alpha = 1.0; // bed + reflection composited here → opaque output, no hardware double-blend
                    hazeDone = 1.0; // #2411: hazed above, the final pass must not run again
                    } // _Sc_ScreenFx (depth/opaque available)
                    else if (mode < 3.5 && !dive && !painted)
                    {
                        // The lower tiers know no depth, so the angle stands in for it: straight down the bed shows through a
                        // quarter of the water, at a flat view the water closes and takes the sky's sheen by the richer tiers' rule.
                        float steep = saturate(abs(dot(Vw, N)));
                        float cover = saturate(lerp(0.74, 0.94, (1.0 - steep) * (1.0 - steep)) + alpha - tex.a);
                        float sheen = BbtsWaterMirror(steep + 0.07, 0.0, flatDist, saturate(i.sky * 2.0));
                        float3 skyTone = lerp(_Sc_Sky.rgb, _Sc_SkyZenith.rgb, 0.5 * _Sc_SkyZenith.a) * BbtsSkyLightScale(i.sky);
                        skyTone = BbtsWaterTinted(skyTone, waterHue, steep);
                        alpha = 1.0 - (1.0 - cover) * (1.0 - sheen);
                        col = (col * (cover * (1.0 - sheen)) + skyTone * sheen) / max(alpha, 1e-3);
                    }
                }
                else
                {
                    // Plain glass (no emission) reads as a frosted, milky pane — clearly glass, not an open hole
                    // — while emissive energy fields stay an airy, see-through curtain. Clear glass (#1274,
                    // the canopy/dome exception) arrives with TEXCOORD2.x = -1 from the mesher — the only
                    // negative value on that channel — and skips the frost for a faint, look-through pane.
                    // #4041: a little more see-through than it was (alpha 0.72, frost 0.16), still clearly glass and far from clear.
                    // By day a window seen from outside is teal and a little dark, for there is a room behind it: the glass keeps more of its
                    // own colour than of the white frost. What a player painted or dyed is coloured already and stays.
                    float dyed = saturate(dot(i.water.yzw, float3(1.0, 1.0, 1.0)) * 4.0);
                    // For this tint the lower tiers read no mask: there a strong colour other than the glass's own cool one counts as
                    // painted. (The clear cabin window further down reads the mask on every tier.)
                    float painted = _Sc_ScreenFx > 0.5
                        ? 1.0 - BbtsTileHeld(BbtsTileMask(i.uv))
                        : smoothstep(0.55, 0.80, 1.0 - min(albedo.g, albedo.b) / max(max(albedo.r, max(albedo.g, albedo.b)), 0.02));
                    float outside = dot(N, _WorldSpaceCameraPos - i.wp) > 0.0 ? 1.0 : 0.0;
                    float teal = outside * smoothstep(0.55, 0.90, i.sky) * _Sc_LookDay.x * _Sc_Look.x * (1.0 - painted) * (1.0 - dyed) * (1.0 - isField) * (1.0 - isClear);
                    float grey = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                    col *= lerp(float3(1.0, 1.0, 1.0), max(lerp(grey.xxx, albedo, 1.6), 0.0) / max(albedo, 0.02) * 0.85, teal);
                    col = lerp(col + light * (0.10 * (1.0 - isClear) * (1.0 - 0.6 * teal)), col, isField); // the white frost on frosted glass only
                    alpha = lerp(lerp(0.58, 0.22, isClear), _BaseAlpha, isField);   // milky / clear pane vs. see-through field
                    alpha = saturate(alpha + emission * 0.15);
                    // A field whose tile carries a CUTOUT keeps its own silhouette (#1373): fire is a flame
                    // shape, not a square curtain. The energy fields' tiles are fully opaque, so this is a
                    // no-op for them, and glass ignores tile alpha entirely — a bad glass tile can no longer
                    // change how the pane reads, it only ever routes through here.
                    alpha = lerp(alpha, min(alpha, tex.a), isField);

                    // Dyed glass (#1126): only non-water faces reach this branch, and for those the mesher
                    // writes the cell's dye into TEXCOORD2.yzw (zero when undyed — fields/water never dye).
                    // The opaque shader's luminance recolour (mode 3), slightly gentler so the frost survives.
                    float3 dyeT = i.water.yzw;
                    if (dot(dyeT, float3(1.0, 1.0, 1.0)) > 0.01)
                    {
                        float glum = dot(col, float3(0.299, 0.587, 0.114));
                        col = lerp(col, glum * dyeT * 1.6, 0.75);
                    }

                    // A window with a lamp behind it: from outside it glows in the lamp's colour, the more the darker it is
                    // outside; blinds and furniture leave it uneven. Fields and flames shine by themselves. Only the side
                    // that faces the viewer glows: panes are drawn from both sides.
                    float lamp = outside * max(i.bl.r, max(i.bl.g, i.bl.b));
                    if (lamp > 0.01 && isField < 0.5 && _Sc_WindowGlow > 0.0)
                    {
                        float uneven = 0.80; // the lower tiers: every pane alike, at the mean of what follows
                        if (_Sc_ScreenFx > 0.5)
                        {
                            float3 cell = floor(i.wp - N * 0.5);
                            // Rooms differ more than the panes of one window do.
                            float3 house = floor(cell / 4.0);
                            float room = 0.7 * BbtsHash21(house.xz + house.y * 3.7) + 0.3 * BbtsHash21(cell.xz + cell.y * 3.7);
                            float sill = lerp(1.0, 0.66 + 0.34 * smoothstep(0.0, 0.7, frac(i.wp.y)), 1.0 - abs(N.y));
                            uneven = (0.55 + 0.75 * room) * sill;
                        }

                        // A lit room shines out of its window evenly, however far the lamp hangs from the pane, and in the lamp's
                        // own colour. The glass gives its pattern to that light but not its cool tint; a dye or a painted picture it does give.
                        float lit = 1.30 * lamp / (lamp + 0.18);
                        float glow = lit * _Sc_WindowGlow * uneven * (1.0 - 0.45 * isClear);
                        // Deep in a room nothing but the red of a golden lamp is left (see BbtsLampRim); a weak red light is taken for one.
                        float4 own = BbtsLampHue(i.bl);
                        float3 hue = lerp(own.rgb / max(lamp, 1e-3), float3(1.0, 0.45, 0.10), BbtsLampRim(i.bl));
                        hue *= lerp(float3(1.0, 1.0, 1.0), saturate(hue), 0.55 * own.a); // seen through its room a golden lamp is deeper still
                        hue *= lerp(float3(1.0, 1.0, 1.0), dyeT / max(max(dyeT.r, max(dyeT.g, dyeT.b)), 0.05), 0.85 * dyed);
                        hue *= lerp(float3(1.0, 1.0, 1.0), albedo / max(max(albedo.r, max(albedo.g, albedo.b)), 0.02), painted * (1.0 - dyed));
                        float pattern = 0.55 + 0.75 * grey;
                        windowGlow = hue * (pattern * glow * lerp(0.55, 1.7, _Sc_LookDay.y)); // calm between the halls of a station
                        alpha = saturate(alpha + saturate(glow) * 0.34 * (1.0 - isClear));
                        col = lerp(col, col * 0.20, saturate(glow) * (1.0 - isClear)) + windowGlow;
                    }

                    // From inside a ship its windows are clear, or the world outside is a coloured fog behind them. From outside
                    // they stay milky; dyed glass and a pane a player painted keep their own look.
                    float fromCabin = _Sc_CabinMax.w * BbtsCabin(i.wp - N * 0.5) * (1.0 - isField);
                    if (fromCabin > 0.001 && dot(dyeT, float3(1.0, 1.0, 1.0)) <= 0.01 && BbtsTileHeld(BbtsTileMask(i.uv)) > 0.5)
                    {
                        float3 lampHere = BbtsCabinLamp(BbtsLampLight(i.bl, i.wp, i.sky), i.bl);
                        float3 lit = light * 0.25 + lampHere * 1.3;
                        float4 pane = BbtsCabinPane(i.uv, panePx, i.wp, N, lit, i.bl, _Sc_ScreenFx > 0.5 ? 1.0 - isClear : 0.0);
                        col = lerp(col, pane.rgb + lamps * 0.3, fromCabin);
                        alpha = lerp(alpha, pane.a, fromCabin);
                    }
                }

                half4 outc = half4(col, alpha);
                if (hazeDone < 0.5)
                {
                    // The shared haze (#2393) for glass, fields, waterfalls and the simple water path (Potato/Low: a
                    // hardware blend over an already hazed background), once, on the pane's own colour. The
                    // screen-space water hazed itself above (#2411). Cave water is kept clear by the camera's exposure.
                    float4 paneHaze = BbtsHaze(i.wp, i.sky, hazeHeightScale); // #3265: the real skylight; #3271: one pass
                    outc.rgb = lerp(outc.rgb, paneHaze.rgb, paneHaze.a);
                    outc.rgb += windowGlow * (paneHaze.a * 0.5); // a lit window outlasts the haze like every other light
                }

                return half4(BbtsValidColour(outc.rgb), outc.a);
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP (original, unchanged) ----------------
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off          // a single-layer pane/field reads from both sides
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Sc_Light;   // system sun colour x day brightness x weather (a>0.5 = set)
            float4 _Sc_SunDir;  // world-space direction TO the sun
            float _BaseAlpha;
            float4 _Sc_WaterTint; // #1758: per-world water colour (Sky.cs); read in mode 1
            float _Sc_WaterMode;  // #1758: 0 = the classic blue, 1 = tint, 2 = static rainbow bands by position

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 sky : TEXCOORD1; // y carries the animation code of the tile (#1957); the rest is the opaque shader's
                // Water top faces: x=mode (1 lake, 2 open, 3 river), y=foam (corner-smoothed),
                // z=wave amplitude factor (corner-smoothed), w=flow axis (0=X, 1=Z).
                float4 water : TEXCOORD2;
                fixed4 color : COLOR; // r=gloss, g=metal, b=face shade, a=emission
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float3 wp : TEXCOORD3;
                float4 water : TEXCOORD4;
                fixed4 mat : COLOR;
                UNITY_FOG_COORDS(2)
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
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;

                // Same water motion as the URP pass: down-only crossed sines scaled by the corner-
                // smoothed amplitude factor (open 1, lake 0.25, river/bank 0) and flattened into the
                // foam band — shared corners displace identically, the shoreline stays flush.
                // Gated on the water mode like the URP pass (#1374) — on a dyed pane those channels carry the
                // dye, not a wave, and the glass used to bob. Water always writes a positive mode.
                // #1749: the amplitude comes from the corner-smoothed weights — open water bobs fully, a calm
                // basin a quarter, a brook not at all — and never a falling flank (mode 4).
                float openW = saturate(v.water.x - 1.0);
                float brookW = saturate(v.water.z + v.water.w);
                float ampFactor = openW + (1.0 - openW) * (1.0 - brookW) * 0.25;
                float amp = (v.water.x > 0.5 && v.water.x < 3.5) ? 0.12 * ampFactor * (1.0 - saturate(v.water.y)) : 0.0;
                if (amp > 0.0005)
                {
                    float t = _Time.y;
                    float w = sin(wp.x * 0.50 + t * 1.10) + sin(wp.z * 0.41 + t * 1.43)
                            + sin((wp.x + wp.z) * 0.27 + t * 0.70);
                    wp.y -= amp * (0.5 + w / 6.0);
                }

                o.pos = UnityWorldToClipPos(wp);
                float unusedMode;
                o.uv = BbtsAnimatedUv(v.uv, v.sky.y, unusedMode);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = wp;
                o.water = v.water;
                o.mat = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // A side of standing water below its top layer is there twice (#4728, ChunkMesher.PlaceLowerSides): 0.25 is drawn before the
            // rest of the water and shows where the view goes down, 0.375 after it, where the view goes up.
            void BbtsLowerSide(float mark, float height)
            {
                bool side = mark > 0.125 && mark < 0.5;
                clip(side && (mark > 0.3125) != (height > _WorldSpaceCameraPos.y) ? -1.0 : 1.0);
            }

            float FallHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // The value noise of LookSurface.hlsl (BbtsNoise2) without its slope.
            float FallNoise(float2 p)
            {
                float2 c = floor(p);
                float2 f = p - c;
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                return lerp(lerp(FallHash(c), FallHash(c + float2(1.0, 0.0)), u.x),
                    lerp(FallHash(c + float2(0.0, 1.0)), FallHash(c + float2(1.0, 1.0)), u.x), u.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                BbtsLowerSide(i.water.x, i.wp.y);
                fixed4 tex = tex2D(_MainTex, i.uv);
                fixed3 albedo = tex.rgb;
                fixed3 light = (_Sc_Light.a < 0.5) ? fixed3(1, 1, 1) : _Sc_Light.rgb;

                float3 N = normalize(i.wn);
                float3 L = normalize(_Sc_SunDir.xyz);
                float ndl = saturate(dot(N, L));
                float shade = lerp(0.7, 1.0, i.mat.b); // per-face shading baked by the mesher
                float emission = i.mat.a;              // glow (energy fields shine; plain glass = 0)

                fixed3 col = albedo * light * (0.55 + 0.45 * ndl) * shade;
                col += albedo * emission * 2.0;        // emissive energy-field glow (bloom catches it)

                // Match the opaque night ambient floor so water/glass don't read darker than the terrain at night.
                float nightFloor = saturate(0.6 - dot(light, fixed3(0.299, 0.587, 0.114)));
                col += albedo * fixed3(0.10, 0.13, 0.20) * nightFloor * shade;

                // Same water test as the URP pass (#1372/#1373): a see-through tile alone does not make a face
                // water — clear glass and the fire cutout have one too and must not take this branch.
                float isClear = saturate(-i.water.x);     // 1 for glass_clear (mesher writes -1, #1274)
                float isField = saturate(emission * 4.0); // ~1 for fire + energy fields, 0 for water and glass

                float alpha;
                if (i.water.x > 6.5)
                {
                    // #3335: Ressaw (mode 7) — mirrors the URP pass without the depth term: milky, glowing, still.
                    float t = _Time.y;
                    float shimmer = 0.5 + 0.5 * sin(i.wp.x * 0.83 + t * 0.47) * sin(i.wp.z * 0.71 - t * 0.39);
                    col += albedo * (0.10 + 0.22 * saturate(N.y)) * (0.6 + 0.4 * shimmer) * shade;
                    alpha = saturate(0.58 + 0.10 * shimmer);
                }
                else if (i.water.x > 5.5)
                {
                    // #2134: the dense gas under the gas sea — its darkened, near-opaque tile, calm in this fallback pass
                    // (none of the open-water glint and foam below).
                    alpha = tex.a;
                }
                else if (tex.a < 0.95 && isClear < 0.5 && isField < 0.5)
                {
                    // Water: a clear blue body (no milky frost), alpha straight from the tile, so you see into
                    // and through it while swimming.
                    alpha = tex.a;

                    // #1758: the world's water colour — mirrors the URP pass (luminance recolour; mode 2 = static rainbow).
                    if (_Sc_WaterMode > 0.5)
                    {
                        float wlum = dot(col, fixed3(0.299, 0.587, 0.114));
                        float3 wtint = _Sc_WaterTint.rgb;
                        if (_Sc_WaterMode > 1.5)
                        {
                            float hue = frac((i.wp.x + i.wp.z) / 96.0);
                            wtint = saturate(abs(frac(hue + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
                            wtint = lerp(float3(0.5, 0.5, 0.5), wtint, 0.85);
                        }
                        col = lerp(col, wlum * wtint * 2.2, 0.85);
                    }

                    float mode = i.water.x;
                    float t = _Time.y;
                    if (mode > 3.5 && mode < 4.5) // #2128: mode 5 (the gas sea) is no waterfall — this fallback pass keeps it calm
                    {
                        // Waterfall flank: bright strands racing straight DOWN the face (#4715) — mirrors the URP pass's plain
                        // layer (BbtsWaterFall, LookSurface.hlsl, which this pass cannot include).
                        float across = i.wp.x + i.wp.z;
                        float strand = FallNoise(float2(across * 3.7, i.wp.y * 0.40 + across * 1.3 + t * 1.8));
                        float rip = smoothstep(0.15, 0.85, strand);
                        float3 spray = lerp(dot(light, fixed3(0.2126, 0.7152, 0.0722)).xxx, light, 0.3);
                        col += spray * 0.12 * rip;
                        float streak = smoothstep(0.686, 0.886, strand);
                        col = lerp(col, spray * fixed3(0.95, 0.98, 1.0), streak * 0.45);
                        alpha = saturate(alpha + streak * 0.30 + rip * 0.06);
                    }
                    else
                    {
                        // #1749: below the waterfall there is no branch. Open water, brook (along X and/or Z)
                        // and calm basin are WEIGHTS the mesher averages over block corners, so a body of
                        // varying width — or one full of reeds — blends from one look to the next instead of
                        // switching per cell and drawing a mosaic of ripple directions and brightness tiles.
                        float open = saturate(mode - 1.0);
                        float wX = saturate(i.water.z);
                        float wZ = saturate(i.water.w);
                        float calm = saturate(1.0 - open - wX - wZ);

                        // Brook: bright ripple bands + thin white streaks racing along the flow axis, one set
                        // per axis, each weighted. Procedural on world position — atlas UVs cannot scroll.
                        float ripSum = 0.0, streakSum = 0.0;
                        if (wX > 0.001)
                        {
                            float ph = i.wp.x * 1.9 - t * 5.5;
                            float rip = 0.5 + 0.5 * sin(ph + sin(i.wp.z * 2.7) * 1.2);
                            float streak = smoothstep(0.86, 1.0, sin(ph * 1.31 + i.wp.z * 3.1));
                            ripSum += wX * rip;
                            streakSum += wX * streak;
                        }
                        if (wZ > 0.001)
                        {
                            float ph = i.wp.z * 1.9 - t * 5.5;
                            float rip = 0.5 + 0.5 * sin(ph + sin(-i.wp.x * 2.7) * 1.2);
                            float streak = smoothstep(0.86, 1.0, sin(ph * 1.31 - i.wp.x * 3.1));
                            ripSum += wZ * rip;
                            streakSum += wZ * streak;
                        }
                        col += light * 0.10 * ripSum;
                        col = lerp(col, light * fixed3(0.95, 0.97, 1.0), streakSum * 0.35);
                        alpha = saturate(alpha + streakSum * 0.20 + ripSum * 0.04);

                        // Open water: a soft moving sun glint, plus an animated rippled foam band where the
                        // surface meets the shore (i.water.y fades over the last three blocks).
                        float glint = pow(0.5 + 0.5 * sin(i.wp.x * 1.7 + i.wp.z * 1.3 + t * 1.9), 6.0);
                        col += light * 0.06 * ndl * glint * open;
                        float foam = i.water.y * open;
                        if (foam > 0.01)
                        {
                            float cell = frac(sin(dot(floor(i.wp.xz * 3.0), float2(12.9898, 78.233))) * 43758.5453);
                            float surge = 0.55 + 0.45 * sin(t * 1.6 + (i.wp.x + i.wp.z) * 0.9 + cell * 6.2832);
                            float f = saturate(foam * surge * (0.6 + 0.6 * cell));
                            col = lerp(col, light * fixed3(0.97, 0.99, 1.0), f * 0.85);
                            alpha = saturate(alpha + f * 0.45);
                        }

                        // Calm basin: a barely-there slow shimmer for whatever weight is left.
                        col += light * 0.03 * calm * (0.5 + 0.5 * sin(t * 0.6 + i.wp.x * 0.8 + i.wp.z * 1.1));
                    }
                }
                else
                {
                    // Plain glass (no emission) reads as a frosted, milky pane — clearly glass, not an open hole
                    // — while emissive energy fields stay an airy, see-through curtain. Clear glass (#1274,
                    // the canopy/dome exception) arrives with TEXCOORD2.x = -1 from the mesher — the only
                    // negative value on that channel — and skips the frost for a faint, look-through pane.
                    // #4041: a little more see-through than it was (alpha 0.72, frost 0.16), still clearly glass and far from clear.
                    col = lerp(col + light * 0.10 * (1.0 - isClear), col, isField); // the white frost on frosted glass only
                    alpha = lerp(lerp(0.58, 0.22, isClear), _BaseAlpha, isField);   // milky / clear pane vs. see-through field
                    alpha = saturate(alpha + emission * 0.15);
                    // A field with a CUTOUT tile keeps its silhouette (#1373 — fire is flame-shaped); the energy
                    // fields' tiles are opaque, so this is a no-op for them.
                    alpha = lerp(alpha, min(alpha, tex.a), isField);

                    // Dyed glass (#1126): mirrors the URP pass — dye from TEXCOORD2.yzw, gentle luminance
                    // recolour so the frosted look survives (zero for undyed glass, fields and water).
                    fixed3 dyeT = i.water.yzw;
                    if (dot(dyeT, fixed3(1.0, 1.0, 1.0)) > 0.01)
                    {
                        float glum = dot(col, fixed3(0.299, 0.587, 0.114));
                        col = lerp(col, glum * dyeT * 1.6, 0.75);
                    }
                }

                fixed4 outc = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, outc);
                return outc;
            }
            ENDCG
        }
    }

    Fallback Off
}
