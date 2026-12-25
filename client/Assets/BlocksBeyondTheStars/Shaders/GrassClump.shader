// Grass clumps (GrassClumps.cs): grass as dense clumps of slim, pointed blades on every open grass top near
// the camera — real small bodies instead of the sparse tufts, GPU-instanced per chunk.
//
// FORM WITHOUT COLOUR: the clump mesh carries no colour at all. Every vertex has a brightness
// (grey value) and the weights of two colour slots; the colours come from a palette the world gives:
//   main   = the ground under the clump — the average colour of the block's own top tile (the shared block atlas at its
//            one-texel-per-tile mip), so a clump matches its block on every world and with every texture pack;
//   second = the world's grass-tuft colour (_Sc_GrassTint, turned by the season like the plants), at the ground's
//            brightness — the dry tips and the odd blade of another shade;
//   accent = one of the world's flower colours (per instance) — the seed heads of a clump in bloom.
// The small growth in groups (GrassClumps.Growth.cs: tufts, reeds, stones, shells, moss …) comes through the same passes with
// a code in _GcAccent.a; there the accent is the colour of the thing itself (a mushroom's cap, a crystal's shard). None of
// these things throws a shadow, so on High each stands on a dark foot, the last pass, which a material of its own draws.
// Each slot is a small ramp, not grey times one colour: the dark end is cooler, the light end warmer.
// A clump grows out of the ground at the end of its range and under snow (nothing pops), its blades get wider with
// distance so one never falls far below a pixel, and they bend from the root in the wind. Lit like the meadow
// (MeadowLight.hlsl: the block shader's light for an upward face). Never casts shadows. URP only.
Shader "BlocksBeyondTheStars/GrassClump"
{
    Properties
    {
        _MainTex ("Atlas", 2D) = "white" {}
        _BbtsFoot ("Draws the dark foot only", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "AtmosphereCommon.hlsl" // wind, weather traces, haze and the look's globals
        #include "LookSurface.hlsl"      // which tiles a player painted
        #include "GroundPush.hlsl"       // who the blades give way to

        // Per instance (MaterialPropertyBlock arrays):
        //   _GcTile   xy = the centre of the ground block's top tile (atlas UV), z = skylight of the air above,
        //             w = 1 when the clump is in bloom (its seed heads wear the accent colour); the growth in groups adds up:
        //             1 = wears its own colour, 2 = ends early (not the heart of its group), 4 = as bright as the ground
        //   _GcLight  rgb = placed block light at the cell, a = its own glow: 0 none, up to 1 like a glowing plant (rests by
        //             day), 1 to 2 like an ember (always)
        //   _GcAccent rgb = the accent colour (one of the world's flower colours, linear), a = 0 for the grass clumps and the
        //             older ground cover; the growth in groups: 1 + s for blades, 2 + s for small bodies, s = its share of
        //             the second colour (the world's grass hue)
        UNITY_INSTANCING_BUFFER_START(BbtsGrassClumpProps)
            UNITY_DEFINE_INSTANCED_PROP(float4, _GcTile)
            UNITY_DEFINE_INSTANCED_PROP(float4, _GcLight)
            UNITY_DEFINE_INSTANCED_PROP(float4, _GcAccent)
        UNITY_INSTANCING_BUFFER_END(BbtsGrassClumpProps)

        #include "GpuInstances.hlsl" // #4046: on a buffer draw the instance comes from the graphics card
        void BbtsGrassClumpInstance()
        {
            #if defined(BBTS_GPU_INSTANCES)
                BBTS_GPU_INSTANCE(inst)
                _GcTile = inst.a;
                _GcLight = inst.b;
                _GcAccent = inst.c;
            #endif
        }

        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

        float4 _Sc_LookGrowth; // the growth in groups: x = how far the leaders of a group are drawn, y = the rest of it, z = the
                               // share of that over which it fades, w = how far it stands on its dark foot
        CBUFFER_START(UnityPerMaterial)
            float _BbtsFoot;   // 1 = this material draws the feet, 0 = the things
        CBUFFER_END

        struct ClumpAttributes
        {
            float4 positionOS : POSITION;
            float4 color : COLOR;     // r = brightness, g = second-colour weight, b = accent weight, a = bend (0 root … tip)
            float2 uv : TEXCOORD0;    // x = the blade's own wind phase 0..1
            float2 axis : TEXCOORD1;  // the blade's middle line at this vertex (object xz): the blade widens about it
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct ClumpVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 wp : TEXCOORD0;
            float4 tone : TEXCOORD1;   // the vertex colour as above
            float4 main : TEXCOORD2;   // rgb = the ground's colour, a = skylight
            float4 accent : TEXCOORD3; // rgb = the accent colour, a = in bloom
            float3 bl : TEXCOORD4;     // placed block light
            float3 ground : TEXCOORD5; // the point on the ground under this vertex at rest (the shadow is looked up there)
            float4 hold : TEXCOORD6;   // x = how firmly the strongest colours are held back: 0 over a ground tile a player painted;
                                       // the growth in groups: y = 1, z = 1 for a small body, w = its own glow
        };

        ClumpVaryings BbtsClumpVert(ClumpAttributes v)
        {
            ClumpVaryings o = (ClumpVaryings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            float4 tile = UNITY_ACCESS_INSTANCED_PROP(BbtsGrassClumpProps, _GcTile);
            float4 light = UNITY_ACCESS_INSTANCED_PROP(BbtsGrassClumpProps, _GcLight);
            float4 accent = UNITY_ACCESS_INSTANCED_PROP(BbtsGrassClumpProps, _GcAccent);

            float growth = step(0.5, accent.a), body = step(1.5, accent.a); // both 0 for the grass clumps
            float plain = step(3.5, tile.w), early = step(1.5, tile.w - 4.0 * plain); // so are these two

            // The whole clump shares its growth (per instance): it rises out of the ground as one piece.
            float3 root = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
            float dist = distance(root, _WorldSpaceCameraPos);
            float snow = _Sc_Surface.z > 0.5 ? saturate(_Sc_Surface.y) : 0.0;
            float reach = lerp(_Sc_LookGrass.x, lerp(_Sc_LookGrowth.x, _Sc_LookGrowth.y, early), growth);
            float band = lerp(_Sc_LookGrass.y, reach * _Sc_LookGrowth.z, growth);
            float grow = saturate((reach - dist) / max(band, 0.01)) * (1.0 - 0.8 * snow * (1.0 - 0.5 * body));
            if (grow < 0.03 || _BbtsFoot > 0.5)
            {
                o.positionCS = float4(2.0, 2.0, 2.0, 1.0); // collapsed to one point outside the view: no fragments
                return o;
            }

            // Calm at a distance (against flicker): `far` runs 0 near … 1 at the far end. Blades get wider with distance so
            // one never falls far below a pixel; the wind's wave is halved and the small flutter stops where it would
            // only be a pixel twitching; the tones draw together and the seed heads blend into the grass, so a far
            // clump is one calm shade instead of sparkling pixels.
            float far = smoothstep(6.0, 18.0, dist);
            float3 p = v.positionOS.xyz;
            // The mesh ends in a blunt tip a third as wide as the root: a real point is thinner than a pixel and flickers in
            // the wind. Up close that tip is a sawn-off plank, so there it draws together to a point — never below
            // about a pixel and a half, so it stays as calm as the blunt one. (Only a blade's tip is this light
            // and no seed head: GrassClumps.AddBlade.)
            float wide = 1.0 + dist * 0.16;
            float tip = step(0.935, v.color.r) * (1.0 - v.color.b);
            float metre = _ScreenParams.y * 0.5 * abs(UNITY_MATRIX_P._m11) / max(dist, 0.2); // pixels to a metre at this distance
            // A tuft of the groups widens only until a blade is two pixels: ten blades at the meadow's rate are one grey bush.
            float size = length(mul((float3x3)UNITY_MATRIX_M, float3(0.0, 1.0, 0.0)));
            wide = lerp(wide, clamp(2.0 / max(0.041 * size * metre, 0.01), 1.0, wide), growth);
            float blunt = length(p.xz - v.axis) * 1.414 * wide * metre; // the blunt tip's width in pixels
            wide *= lerp(1.0, clamp(1.5 / max(blunt, 0.01), 0.12, 1.0), tip);
            p.xz = v.axis + (p.xz - v.axis) * wide;
            p.y *= grow * _Sc_LookGrass.z;
            float3 wp = TransformObjectToWorld(p);

            // The wind: the plants' slow wave bends every blade from its root, plus a small flutter of its own.
            float bend = v.color.a * grow;
            wp += BbtsWindSway(wp, false, true, bend) * (0.55 * BbtsSwayShelter(tile.z) * lerp(1.0, 0.5, far));
            float flutter = 1.0 - smoothstep(3.0, 9.0, dist);
            if (_Sc_Wind.w > 0.5 && flutter > 0.0)
            {
                float strength = length(_Sc_Wind.xz);
                float2 dir = strength > 1e-4 ? _Sc_Wind.xz / strength : float2(0.7, 0.7);
                wp.xz += dir * (sin(_Sc_Wind.y * 3.3 + v.uv.x * 6.2832 + root.x * 1.7 + root.z * 2.3)
                    * 0.012 * bend * flutter * BbtsSwayShelter(tile.z));
            }

            // It parts for whoever walks through it. Read at the blade's middle line, so a blade bends and never turns thin.
            float3 middle = TransformObjectToWorld(float3(v.axis.x, p.y, v.axis.y));
            wp += BbtsGroundPush(middle, root.y, bend, 0.20, 0.5);

            o.positionCS = TransformWorldToHClip(wp);
            o.wp = wp;
            float3 rest = TransformObjectToWorld(float3(v.positionOS.x, 0.0, v.positionOS.z));
            o.ground = float3(rest.x, root.y + 0.03, rest.z);
            // A small body keeps its tones and its own colour as far as it is drawn: it is what makes a shell a shell. So does a
            // tuft of the groups its hue, and most of its tones: it stands alone, there is no meadow to be calm with.
            far *= 1.0 - body;
            float blend = far * (1.0 - growth);
            o.tone = float4(lerp(v.color.r, 0.74, far * lerp(0.7, 0.3, growth)), v.color.g * (1.0 - 0.6 * blend) * lerp(1.0, frac(accent.a), growth),
                v.color.b * (1.0 - blend), v.color.a);
            // The ground's colour: the tile's average — the atlas mip with one texel per tile (_Sc_Look2.x). The things of the groups
            // keep back the same share of a high sun as pale ground does (the block shader's rule): a tuft that gave all of it back
            // was as bright as the snow around it. The meadow's clumps stay as they were.
            float held = BbtsTileHeld(BbtsTileMask(tile.xy));
            float3 ground = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, tile.xy, _Sc_Look2.x).rgb;
            ground = lerp(ground, BbtsPaleGround(ground, held), growth);
            // Growth in the ground's own colour and brightness is not seen at all (sand, snow and bare rock swallowed it): a thing in a
            // pale tile is darker than that tile, one in a dark tile lighter. Most wear the tile they stand on; a stone wears the rock
            // wall beside it or the grey stone on grass (GrassClumps.RockOf), a splinter its crystal. Not a lump of snow on snow.
            float apart = lerp(1.5, 0.52, smoothstep(0.05, 0.34, dot(ground, float3(0.299, 0.587, 0.114))));
            o.main = float4(ground * lerp(1.0, apart, growth * (1.0 - plain)), tile.z);
            o.accent = float4(accent.rgb, tile.w - 4.0 * plain - 2.0 * early);
            o.bl = light.rgb;
            o.hold = float4(_Sc_LookStyle.x * held, growth, body, light.a);
            return o;
        }

        struct FootVaryings
        {
            float4 positionCS : SV_POSITION;
            float dark : TEXCOORD0; // 1 in the middle of the foot … 0 at its rim
        };

        // The foot of one thing of the groups: a disc flat on the ground, as big as the thing has grown (BbtsClumpVert).
        FootVaryings BbtsFootVert(ClumpAttributes v)
        {
            FootVaryings o = (FootVaryings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            float4 tile = UNITY_ACCESS_INSTANCED_PROP(BbtsGrassClumpProps, _GcTile);
            float early = step(1.5, tile.w - 4.0 * step(3.5, tile.w));
            float3 root = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
            float dist = distance(root, _WorldSpaceCameraPos);
            float snow = _Sc_Surface.z > 0.5 ? saturate(_Sc_Surface.y) : 0.0;
            float reach = lerp(_Sc_LookGrowth.x, _Sc_LookGrowth.y, early);
            float grow = saturate((reach - dist) / max(reach * _Sc_LookGrowth.z, 0.01)) * saturate((_Sc_LookGrowth.w - dist) / 6.0) * (1.0 - 0.8 * snow);
            if (grow < 0.03 || _BbtsFoot < 0.5)
            {
                o.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                return o;
            }

            float3 wp = TransformObjectToWorld(float3(v.positionOS.x * grow, 0.0, v.positionOS.z * grow));
            wp.y += 0.006 + dist * 0.0005; // clear of the ground it lies on
            o.positionCS = TransformWorldToHClip(wp);
            o.dark = v.color.r * grow * (1.0 - BbtsHaze(wp, tile.z, 1.0).a);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "GrassClumpForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex BbtsClumpVert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:BbtsGrassClumpInstance
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FloraAccent.hlsl" // BbtsSeasonTint: the second colour turns with the plants
            #include "MeadowLight.hlsl"

            float4 _Sc_GrassTint; // the world's grass-tuft colour (a > 0.5 = set); GameBootstrap.RebuildFloraTints

            half4 frag(ClumpVaryings i) : SV_Target
            {
                const float3 lumW = float3(0.299, 0.587, 0.114);
                float3 main = i.main.rgb;

                // The face this pixel lies on (the mesh has no normals), turned toward the eye like every face one sees.
                float3 face = cross(ddy(i.wp), ddx(i.wp));
                face /= max(length(face), 1e-8);
                face *= dot(face, _WorldSpaceCameraPos - i.wp) < 0.0 ? -1.0 : 1.0;

                // The second colour: the world's tuft hue at the ground's brightness (a little lighter).
                float3 tuft = _Sc_GrassTint.a > 0.5 ? BbtsSeasonTint(_Sc_GrassTint.rgb) : main;
                float3 second = tuft * (dot(main, lumW) * 1.2 / max(dot(tuft, lumW), 1e-3));

                // The palette: main → second → accent by the vertex's slot weights (a clump not in bloom keeps its
                // seed heads in the second colour). In the growth a thing without a colour of its own stays in the main one: a
                // splinter of a crystal block has the crystal's colour, not the grass's.
                float3 albedo = lerp(main, second, saturate(i.tone.g + i.tone.b * (1.0 - i.accent.a) * (1.0 - i.hold.y)));
                albedo = lerp(albedo, i.accent.rgb * 0.8, i.tone.b * i.accent.a);

                // The slot's ramp: the dark end cooler, the light end warmer — not grey times one colour.
                albedo *= lerp(float3(0.50, 0.57, 0.68), float3(1.12, 1.06, 0.93), saturate(i.tone.r));
                albedo = BbtsHoldChroma(albedo, i.hold.x); // like the ground they stand on
                // The growth in groups is a little duller than the plants one can collect: those are what the eye should find.
                albedo = lerp(albedo, dot(albedo, lumW).xxx, 0.10 * i.hold.y);
                // The tips stand in the light, the roots in each other's shade; a stone or a shell by the way its faces look. The
                // top of a body is about as bright as the ground beside it: a lump that outshines the snow is a white hole.
                float up = lerp(i.tone.a, 0.12 + 0.62 * saturate(face.y), i.hold.z);
                albedo *= lerp(0.70, lerp(1.34, 1.05, i.hold.z), smoothstep(0.0, 0.9, saturate(up)));
                // By day a blade is a body: the side toward the sun is bright, the other one in its own shade. Lit like the flat
                // ground alone, a clump up close is a set of paper strips. Further off a face is a pixel or two and the two
                // sides would only sparkle, so there both draw together.
                float3 toSun = normalize(_Sc_SunDir.xyz);
                float side = dot(face.xz, toSun.xz) / max(length(toSun.xz), 1e-3) * saturate(length(toSun.xz) * 4.0);
                // The things of the groups are bigger than a blade and keep it longer: it is what makes a stone round.
                float2 calm = lerp(float2(8.0, 16.0), float2(14.0, 30.0), i.hold.y);
                side *= _Sc_LookDay.x * _Sc_Look.x * (1.0 - smoothstep(calm.x, calm.y, distance(i.wp, _WorldSpaceCameraPos)));
                albedo *= 1.0 + (side > 0.0 ? 0.45 : 0.30) * side;

                float gloss = 0.0;
                float snowCap = BbtsWeatherSurface(albedo, gloss, i.wp, float3(0.0, 1.0, 0.0), i.main.a); // wet darkens, snow whitens
                // The sun shadow of the ground beneath, softened (MeadowLight.hlsl): a blade does not flip between sun
                // and shade when the edge of a swaying crown's shadow passes over it.
                float3 col = BbtsMeadowShadeAt(albedo, i.wp, i.ground, _Sc_LookGrassShadow, i.main.a, i.bl, saturate(i.tone.a), snowCap);
                // A glowing dot shines like the plant it grew beside: by night and in the shade; an ember always.
                float glow = i.hold.w * i.tone.b;
                if (glow > 0.0)
                {
                    float ember = step(1.0, i.hold.w);
                    float rest = lerp(BbtsPlantGlowDaylight(toSun.y, i.main.a), 0.75, ember);
                    rest *= 1.0 - BbtsHaze(i.wp, i.main.a, 1.0).a; // `col` is hazed already, and fog and murky water dim a glow too
                    col += i.accent.rgb * (i.tone.b * (i.hold.w - ember) * rest);
                }

                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex BbtsClumpVert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:BbtsGrassClumpInstance

            half4 depthFrag(ClumpVaryings i) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // #4361: the same pass once more as URP's depth + normals prepass, which the indirect light needs (IndirectLight.hlsl).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            ColorMask RGBA

            HLSLPROGRAM
            #pragma vertex BbtsClumpVert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:BbtsGrassClumpInstance

            #include "IndirectLight.hlsl" // #4361: the face normal for the depth + normals prepass
            half4 depthFrag(ClumpVaryings i) : SV_Target
            {
                return BbtsFlatNormal(i.positionCS);
            }
            ENDHLSL
        }

        // The dark foot of the growth in groups: the ground under a tuft or a stone gets less light from all around. Drawn by a
        // material of its own (_BbtsFoot = 1) after the ground and the things: it only darkens what is already there.
        Pass
        {
            Name "SRPDefaultUnlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend DstColor Zero, Zero One
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex BbtsFootVert
            #pragma fragment footFrag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:BbtsGrassClumpInstance

            half4 footFrag(FootVaryings i) : SV_Target
            {
                return half4(1.0 - 0.5 * i.dark * float3(1.0, 0.96, 0.86), 1.0); // the shade keeps a little warmth
            }
            ENDHLSL
        }
    }

    Fallback Off
}
