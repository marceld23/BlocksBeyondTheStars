// The micro-fauna on desktop Medium and High (CritterFineBodies.cs): rounded bodies with walking legs, drawn wings and small
// lamps. Low, Potato and the browser keep CritterBody.shader. No texture: every pattern is a rule, in light and dark of the
// colour the vertex brings, so a kind keeps the hue its world gives it.
//
// Vertex streams:
//   COLOR      rgb = the part's colour (linear), a = its own glow
//   TEXCOORD0  x = how the part moves (BBTS_MOVE_*; a wing: its side, -1 or +1), y = weight 0..1, zw = its hinge
//   TEXCOORD1  x = phase (radians; a leg: its place in the gait 0..1), y = radians per second, zw = how far
//   TEXCOORD2  xy = place on the part, z = the pattern (BBTS_SKIN_*), w = shine 0..1 (a clear wing: how dense it is)
// What changes from frame to frame comes as the renderer's user value (CritterGait.Pack), so every critter shares one material:
//   bits 0-9 the step it is in, 10-15 how far its legs swing, 16-23 wings held still / legs stretched, 24-31 its light (127 = 1)
Shader "BlocksBeyondTheStars/CritterFine"
{
    Properties
    {
        _Ambient ("Ambient floor", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        #define BBTS_MOVE_WAG 2.0   // a wave down the body (z), sideways
        #define BBTS_MOVE_LEG 3.0   // swings about the hip, up on the way forward
        #define BBTS_MOVE_KICK 4.0  // a jumping leg: folded on the ground, stretched in the air
        #define BBTS_MOVE_BELL 5.0  // a bell draws together
        #define BBTS_MOVE_HANG 6.0  // a thread that hangs
        #define BBTS_MOVE_ORBIT 7.0 // turns about the middle on a tilted ring
        #define BBTS_MOVE_CREEP 8.0 // a hump that runs down a caterpillar as it goes
        #define BBTS_MOVE_SIDLE 9.0 // a crab's leg: out and in along the way it walks

        #define BBTS_SKIN_VEINS 1.0
        #define BBTS_SKIN_EYES 2.0
        #define BBTS_SKIN_BANDS 3.0
        #define BBTS_SKIN_SPECKS 4.0
        #define BBTS_SKIN_CLEAR 5.0
        #define BBTS_SKIN_FIN 6.0
        #define BBTS_SKIN_SHELL 8.0
        #define BBTS_SKIN_DOTS 9.0
        #define BBTS_SKIN_SCALES 10.0
        #define BBTS_SKIN_CRACKS 11.0
        #define BBTS_SKIN_EYE 12.0
        #define BBTS_SKIN_CORE 13.0
        #define BBTS_SKIN_FUZZ 14.0
        #define BBTS_SKIN_FACET 15.0
        #define BBTS_SKIN_BELL 16.0
        #define BBTS_SKIN_SPOTS 17.0

        void BbtsTurn(inout float2 p, inout float2 n, float2 hinge, float angle)
        {
            float s = sin(angle);
            float c = cos(angle);
            float2 rel = p - hinge;
            p = hinge + float2(rel.x * c - rel.y * s, rel.x * s + rel.y * c);
            n = float2(n.x * c - n.y * s, n.x * s + n.y * c);
        }

        // One stride: the foot goes back on the ground for the first half and forward through the air for the second.
        // x = where it is (+1 fore .. -1 aft), y = how high.
        float2 BbtsStride(float at)
        {
            float c = frac(at);
            return c < 0.5 ? float2(1.0 - 4.0 * c, 0.0) : float2(4.0 * c - 3.0, sin((c - 0.5) * TWO_PI));
        }

        void BbtsFineMove(inout float3 p, inout float3 n, float4 part, float4 beat)
        {
            uint user = unity_RendererUserValue;
            float step01 = (user & 1023u) / 1024.0;
            float stride = ((user >> 10) & 63u) / 63.0;
            float held = ((user >> 16) & 255u) / 255.0;
            float kind = abs(part.x);
            float t = _Time.y * beat.y + beat.x;
            if (kind < 0.5)
            {
                return;
            }

            if (kind < 1.5)
            {
                // The tip follows the root a little later, so the wing bends; in a glide it stands still, half open.
                float swing = sin(t - part.y * 0.8) * 0.5 + 0.5;
                float angle = lerp(lerp(beat.w, beat.z, swing), lerp(beat.w, beat.z, 0.42), held) * part.x;
                BbtsTurn(p.xy, n.xy, part.zw, angle);
            }
            else if (kind < BBTS_MOVE_WAG + 0.5)
            {
                float reach = part.y * beat.z;
                p.x += sin(t + p.z * beat.w) * reach;
                n.z -= n.x * cos(t + p.z * beat.w) * reach * beat.w;
            }
            else if (kind < BBTS_MOVE_LEG + 0.5)
            {
                float2 at = BbtsStride(step01 + beat.x) * stride;
                float side = p.x >= 0.0 ? 1.0 : -1.0;
                BbtsTurn(p.xz, n.xz, part.zw, at.x * beat.y * side);
                p.y += at.y * beat.z * part.y;
            }
            else if (kind < BBTS_MOVE_KICK + 0.5)
            {
                // First about its own joint, then with the thigh about the hip (beat.xy).
                BbtsTurn(p.yz, n.yz, part.zw, held * beat.z);
                BbtsTurn(p.yz, n.yz, beat.xy, held * beat.w);
            }
            else if (kind < BBTS_MOVE_BELL + 0.5)
            {
                float draw = sin(t) * 0.5 + 0.5;
                p.xz *= 1.0 - beat.z * part.y * draw;
                p.y -= beat.w * part.y * draw;
            }
            else if (kind < BBTS_MOVE_HANG + 0.5)
            {
                float reach = part.y * part.y * beat.z;
                p.xz += float2(sin(t + p.y * beat.w), cos(t * 0.83 + p.y * beat.w)) * reach;
            }
            else if (kind < BBTS_MOVE_ORBIT + 0.5)
            {
                BbtsTurn(p.xz, n.xz, float2(0.0, 0.0), t);
                BbtsTurn(p.yz, n.yz, float2(0.0, 0.0), part.z);
                BbtsTurn(p.xy, n.xy, float2(0.0, 0.0), part.w);
            }
            else if (kind < BBTS_MOVE_CREEP + 0.5)
            {
                // The head rides on the last ring in one piece. Both waves come round with the stride, or the body would jump.
                float at = min(p.z, 0.36) * beat.w;
                p.y += max(sin(step01 * TWO_PI + at), 0.0) * beat.z * part.y * stride;
                p.x += sin(step01 * TWO_PI + at * 0.5) * beat.y * part.y;
            }
            else
            {
                float2 at = BbtsStride(step01 + beat.x) * stride * part.y;
                p.z += at.x * beat.y;
                p.y += at.y * beat.z;
            }
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "FxCommon.hlsl"
            #include "AtmosphereCommon.hlsl"
            #include "FigureLight.hlsl" // lamps, lava and the sky by the place the critter is in

            CBUFFER_START(UnityPerMaterial)
                float _Ambient;
            CBUFFER_END

            float4 _Sc_Light;     // global day/night × sun colour (a > 0.5 = set)
            float4 _Sc_SunDir;    // global world-space direction to the sun
            float _Sc_ModelLight; // the models' light where the camera is (Sky.Dark.cs)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float4 part : TEXCOORD0;
                float4 beat : TEXCOORD1;
                float4 skin : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 wn : TEXCOORD0;
                float3 wp : TEXCOORD1;
                float4 color : COLOR;
                float4 skin : TEXCOORD4;
            #ifdef BBTS_FIGURE_LIGHT
                float4 lamp : TEXCOORD2; // the light of its place: rgb = lamps, a = share of the world's light
                float4 aim : TEXCOORD3;  // xyz = the way to the lamps, w = how much there is one
            #endif
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                float3 n = v.normal;
                BbtsFineMove(p, n, v.part, v.beat);
                float3 wp = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(wp);
                o.wn = TransformObjectToWorldNormal(n);
                o.wp = wp;
                o.color = float4(v.color.rgb, v.color.a * (((unity_RendererUserValue >> 24) & 255u) / 127.0));
                o.skin = v.skin;
            #ifdef BBTS_FIGURE_LIGHT
                BbtsFigure here = BbtsFigureAt(wp, 1.0);
                o.lamp = float4(here.lamp, lerp(1.0, max(BbtsSkyLightScale(here.sky), 0.15), here.known));
                o.aim = here.aim;
            #endif
                return o;
            }

            // How much of a pixel a mark covers whose edge lies at `edge` of the field `d`: soft over one pixel.
            float BbtsMark(float d, float edge)
            {
                return saturate(0.5 - (d - edge) / max(fwidth(d), 1e-4));
            }

            // A wing as light and dark over its colour. at.x = 0 at the root .. 1 at the rim, at.y = 0..1 from the front edge to the back.
            // Returns the factor on the colour (0 = ink) and how pale the place is.
            float2 BbtsWingMarks(float2 at, float kind)
            {
                const float rays = 6.0;
                float ray = at.y * rays;
                float cell = frac(ray) - 0.5;
                float near = saturate(1.4 - 14.0 * fwidth(at.x)); // a wing of a few pixels keeps its plain colour and its rim
                float vein = BbtsMark((0.5 - abs(cell)) * max(at.x, 0.15), 0.035) * smoothstep(0.05, 0.2, at.x);
                float rim = 1.0 - BbtsMark(at.x, 0.80 + 0.05 * cos(ray * TWO_PI));
                float2 dot0 = float2(cell / rays * 1.1, at.x - 0.90);
                float ink = max(vein * 0.55 * near, rim);
                float pale = BbtsMark(length(dot0), 0.030) * near;
                if (kind > BBTS_SKIN_EYES - 0.5 && kind < BBTS_SKIN_EYES + 0.5)
                {
                    float2 to = float2((at.y - 0.36) * at.x * 1.15, at.x - 0.55);
                    float2 to2 = float2((at.y - 0.76) * at.x * 1.15, at.x - 0.55);
                    float d = min(length(to), length(to2) * 1.35);
                    ink = max(ink * step(0.17, d), BbtsMark(abs(d - 0.12), 0.030));
                    pale = max(pale, BbtsMark(abs(d - 0.062), 0.028));
                    ink = max(ink, BbtsMark(d, 0.034));
                }
                else if (kind > BBTS_SKIN_BANDS - 0.5 && kind < BBTS_SKIN_BANDS + 0.5)
                {
                    float wave = at.x + 0.05 * sin(at.y * 9.0);
                    ink = max(ink, BbtsMark(abs(wave - 0.34), 0.045) * 0.9);
                    pale = max(pale, BbtsMark(abs(wave - 0.56), 0.075) * 0.85);
                }
                else if (kind > BBTS_SKIN_SPECKS - 0.5)
                {
                    float2 cellAt = float2(at.y * 5.0, at.x * 6.0);
                    cellAt.x += 0.5 * fmod(floor(cellAt.y), 2.0);
                    float d = length((frac(cellAt) - 0.5) * float2(at.x * 1.2, 1.0));
                    float inside = step(0.30, at.x) * step(at.x, 0.80);
                    ink = max(ink, BbtsMark(d, 0.17) * inside * near);
                }

                return float2(1.0 - 0.93 * ink * (1.0 - pale), pale);
            }

            // Which pixels of a see-through wing are drawn: its veins, and the skin between them on a fine fixed raster (which the
            // edge smoothing turns into a real half tone). No blending: a wing stays part of the one opaque body.
            float BbtsWingClear(float2 at, float dense, float2 pixel)
            {
                float ray = at.y * 5.0;
                float vein = BbtsMark((0.5 - abs(frac(ray) - 0.5)) * max(at.x, 0.2), 0.05);
                float across = BbtsMark(abs(frac(at.x * 3.0 + 0.5 * fmod(floor(ray), 2.0)) - 0.5), 0.06) * step(0.3, at.x);
                float rim = 1.0 - BbtsMark(at.x, 0.93);
                float cover = saturate(max(0.36, 0.95 * max(max(vein, across), rim)) * dense);
                uint2 q = (uint2)pixel & 3u;
                uint order = ((q.x ^ q.y) & 1u) * 8u + (q.y & 1u) * 4u + (((q.x ^ q.y) >> 1) & 1u) * 2u + ((q.y >> 1) & 1u);
                return cover - (order + 0.5) / 16.0;
            }

            // Scales, lying over each other like tiles: light at the free edge, dark where the next one covers it.
            float BbtsScaleMarks(float2 at)
            {
                float2 c = float2(at.x * 14.0, at.y * 13.0);
                c.x += 0.5 * fmod(floor(c.y), 2.0);
                float2 f = float2(frac(c.x) - 0.5, frac(c.y));
                float d = length(float2(f.x, f.y * 0.8));
                float fade = saturate(1.6 - 1.3 * max(fwidth(c.x), fwidth(c.y)));
                return lerp(1.0, 0.72 + 0.55 * smoothstep(0.1, 0.62, d) - 0.45 * BbtsMark(abs(d - 0.62), 0.06), fade);
            }

            struct Skin
            {
                float3 albedo;
                float glow;
                float gloss;
                float thin;  // the sun shines through it
                float sheen; // the light a rounded edge catches
            };

            Skin BbtsSkin(Varyings i, inout float3 N, float3 V)
            {
                Skin s;
                s.albedo = i.color.rgb;
                s.glow = i.color.a;
                s.gloss = i.skin.w;
                s.thin = 0.0;
                s.sheen = 0.0;
                float kind = i.skin.z;
                float2 at = i.skin.xy;
                float3 white = dot(s.albedo, float3(0.33, 0.33, 0.33)).xxx * 0.5 + 0.55;
                if (kind < 0.5)
                {
                    return s;
                }

                if (kind < BBTS_SKIN_FIN + 0.5)
                {
                    s.thin = 1.0;
                    N = dot(N, V) < 0.0 ? -N : N;
                    if (kind < BBTS_SKIN_SPECKS + 0.5)
                    {
                        float2 marks = BbtsWingMarks(at, kind);
                        s.albedo = lerp(s.albedo * marks.x, white, marks.y * 0.85);
                        s.glow *= marks.x;
                        s.gloss = 0.25;
                    }
                    else if (kind < BBTS_SKIN_CLEAR + 0.5)
                    {
                        // Light runs over the skin of the wing as it turns.
                        float run = 0.5 + 0.5 * sin(dot(N, V) * 9.0 + at.x * 5.0 + at.y * 3.0);
                        s.albedo *= 0.62 + 0.75 * run * run;
                        s.gloss = 0.7;
                    }
                    else
                    {
                        float ray = abs(frac(at.x * 7.0) - 0.5);
                        s.albedo *= lerp(1.0, 0.55 + 0.9 * smoothstep(0.05, 0.4, ray), saturate(1.5 - 9.0 * fwidth(at.x))) * lerp(1.05, 0.62, at.y);
                    }
                }
                else if (kind < BBTS_SKIN_SHELL + 0.5)
                {
                    // Two wing cases: the seam opens a little toward the tail, fine grooves run beside it.
                    float seam = BbtsMark(abs(at.x), 0.006 + 0.010 * saturate(at.y));
                    float groove = abs(frac(at.x * 17.0) - 0.5);
                    s.albedo *= lerp(1.0, 0.80 + 0.35 * groove, saturate(1.5 - 20.0 * fwidth(at.x)));
                    s.albedo *= 1.0 - 0.8 * seam;
                    s.gloss *= 1.0 - 0.7 * seam;
                }
                else if (kind < BBTS_SKIN_DOTS + 0.5)
                {
                    // A ladybird: the seam between its wing cases, and round spots in three rows beside it.
                    float2 c = float2(abs(at.x) * 6.2 - 0.42, at.y * 3.7 - 0.40);
                    c.x += 0.5 * fmod(floor(c.y), 2.0) - 0.25;
                    float d = length((frac(c) - 0.5) * float2(1.7, 1.0));
                    float inside = step(0.0, c.x) * step(c.x, 2.0) * step(0.0, c.y) * step(c.y, 3.0);
                    float mark = max(BbtsMark(d, 0.34) * inside, BbtsMark(abs(at.x), 0.007));
                    s.albedo *= 1.0 - 0.92 * mark;
                }
                else if (kind < BBTS_SKIN_SCALES + 0.5)
                {
                    s.albedo *= BbtsScaleMarks(at);
                }
                else if (kind < BBTS_SKIN_CRACKS + 0.5)
                {
                    // A dark crust, and the glow where it has burst.
                    float3 at3 = float3(at.x * 9.0, at.y * 7.0, 1.7);
                    float n1 = BbtsValueNoise(at3 * 2.3 + 5.3) - 0.5;
                    float a0 = abs(BbtsValueNoise(at3) - 0.5 + 0.30 * n1);
                    float a1 = abs(BbtsValueNoise(at3 + 31.0) - 0.5 - 0.30 * n1);
                    float near = min(a0, a1);
                    float line0 = BbtsMark(near, 0.050);
                    s.glow *= line0 + 0.22 * exp(-near * 14.0);
                    s.albedo = lerp(s.albedo * 0.12, s.albedo, line0);
                }
                else if (kind < BBTS_SKIN_EYE + 0.5)
                {
                    // A dark bead with a point of light on it, wherever the eye looks from: that is what makes it alive.
                    float3 toLight = normalize(V + float3(0.0, 0.62, 0.0) + UNITY_MATRIX_V[0].xyz * 0.34);
                    float point0 = saturate((dot(N, toLight) - 0.93) / 0.035);
                    s.albedo = lerp(s.albedo * (0.5 + 0.9 * (1.0 - saturate(dot(N, V)))), float3(1.0, 1.0, 1.0), point0);
                    s.glow = 0.16 * point0;
                    s.gloss = 0.8;
                }
                else if (kind < BBTS_SKIN_CORE + 0.5)
                {
                    // A lamp: deep in its hue at the rim, nearly white only in the middle.
                    float facing = saturate(dot(N, V));
                    float heart = facing * facing;
                    s.albedo = lerp(s.albedo, float3(1.0, 1.0, 1.0), 0.72 * heart * heart * heart * saturate(s.glow));
                    s.glow *= 0.45 + 0.55 * facing;
                }
                else if (kind < BBTS_SKIN_FUZZ + 0.5)
                {
                    float hair = BbtsValueNoise(float3(at.x * 46.0, at.y * 24.0, 3.1));
                    s.albedo *= lerp(1.0, 0.79 + 0.42 * hair, saturate(1.7 - 26.0 * fwidth(at.x)));
                    s.sheen = 0.55;
                }
                else if (kind < BBTS_SKIN_FACET + 0.5)
                {
                    // Cut like a stone: each face flat, each with its own tone.
                    float3 flat0 = normalize(cross(ddy(i.wp), ddx(i.wp)));
                    N = dot(flat0, V) < 0.0 ? -flat0 : flat0;
                    float cut = 0.5 + 0.5 * sin(dot(N, float3(7.3, 4.7, 9.1)) + 1.3);
                    s.albedo *= 0.55 + 0.85 * cut * cut;
                    s.glow *= 0.35 + 0.9 * cut * cut;
                }
                else if (kind > BBTS_SKIN_SPOTS - 0.5)
                {
                    // Blots of every size over the back; none on the belly.
                    float2 c = float2(at.x * 10.0 + 20.0, at.y * 6.5);
                    float2 cell = floor(c);
                    float3 roll = frac(sin(float3(dot(cell, float2(12.9, 78.2)), dot(cell, float2(39.3, 11.1)), dot(cell, float2(73.1, 52.2)))) * 437.5);
                    float d = length(frac(c) - 0.5 - (roll.xy - 0.5) * 0.45);
                    float mark = BbtsMark(d, 0.10 + 0.20 * roll.z) * step(0.22, roll.z) * step(abs(at.x), 0.31);
                    s.albedo *= 1.0 - 0.72 * mark;
                }
                else
                {
                    // A bell of jelly: pale lines from the crown to the rim, and the light gathers at its edge.
                    float line0 = BbtsMark(0.5 - abs(frac(at.x * 8.0) - 0.5), 0.05) * smoothstep(0.1, 0.4, at.y);
                    float edge = 1.0 - saturate(dot(N, V));
                    s.albedo = lerp(s.albedo * (0.62 + 0.9 * edge * edge), white, 0.5 * line0);
                    s.glow *= 0.35 + 0.9 * edge * edge + 0.4 * line0;
                    s.sheen = 0.5;
                }

                return s;
            }

            half4 frag(Varyings i) : SV_Target
            {
            #if defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU)
                return half4(0.5, 0.5, 0.5, 1.0); // never drawn in a browser: there the branches below would not compile (WebGPU), and nothing is downloaded for it
            #else
                if (abs(i.skin.z - BBTS_SKIN_CLEAR) < 0.5)
                {
                    clip(BbtsWingClear(i.skin.xy, i.skin.w, i.positionCS.xy));
                }

                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float3 N = normalize(i.wn);
                Skin s = BbtsSkin(i, N, V);

                float3 light = (_Sc_Light.a < 0.5) ? float3(1, 1, 1) : _Sc_Light.rgb;
                float3 L = (dot(_Sc_SunDir.xyz, _Sc_SunDir.xyz) > 0.01) ? normalize(_Sc_SunDir.xyz) : normalize(float3(0.4, 0.8, -0.45));
                float cloud = BbtsCloudShade(i.wp);
                float turned = dot(N, L);
                float sun = saturate(turned * 0.85 + 0.15) + s.thin * 0.55 * saturate(-turned); // a wing lets the sun through
                float round0 = 0.70 + 0.42 * saturate(N.y * 0.5 + 0.5); // darker below: a small body reads as round
                float3 there = light * (_Ambient * round0 + (1.05 - _Ambient) * sun * cloud);
                float place = 1.0;
            #ifdef BBTS_FIGURE_LIGHT
                // Out of the sky's reach it keeps the light a creature keeps in a cave, at any hour (CritterBody.shader has the same).
                place = i.lamp.a;
                there = max(there * place, _Ambient * round0 * (1.0 - place) * _Sc_FigureShade.x * _Sc_ModelLight);
                there += BbtsFigureLamp(i.lamp.rgb, i.aim, N, there);
            #endif
                float3 col = s.albedo * there;

                // The shine: the sun on it, and above a flat look the sky.
                float edge = 1.0 - saturate(dot(N, V));
                float3 R = reflect(-V, N);
                float3 sky = max(_Sc_AmbSky.rgb, light * 0.25);
                float spot = pow(saturate(dot(R, L)), lerp(9.0, 70.0, s.gloss)) * s.gloss * cloud;
                col += light * (place * spot * 0.85) * lerp(s.albedo, float3(1.0, 1.0, 1.0), 0.6);
                col += sky * (place * s.gloss * (0.05 + 0.50 * edge * edge * edge) * saturate(R.y * 0.7 + 0.5));
                col += s.albedo * there * (s.sheen * edge * edge);

                col += BbtsFxLights(i.wp, N, s.albedo);
                // By day a small light is calm; at night it stays under the white the bloom begins at, but for its very middle.
                col += s.albedo * (s.glow * lerp(1.08, 0.75, saturate(_Sc_LookDay.x)));
                col = BbtsApplyHaze(col, i.wp, 1.0);
                return half4(col, 1.0);
            #endif
            }
            ENDHLSL
        }

        // #4361: the same body once more as URP's depth + normals prepass, which the indirect light needs
        // (IndirectLight.hlsl) — without it a critter is missing from the depth texture while that light is on.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            ColorMask RGBA

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag

            // Same UnityPerMaterial layout as the forward pass (SRP Batcher).
            CBUFFER_START(UnityPerMaterial)
                float _Ambient;
            CBUFFER_END

            struct DAttr
            {
                float4 positionOS : POSITION;
                float4 part : TEXCOORD0;
                float4 beat : TEXCOORD1;
                float4 skin : TEXCOORD2;
            };

            struct DVary
            {
                float4 positionCS : SV_POSITION;
            };

            DVary depthVert(DAttr v)
            {
                DVary o;
                float3 p = v.positionOS.xyz;
                float3 n = float3(0.0, 1.0, 0.0);
                BbtsFineMove(p, n, v.part, v.beat);
                o.positionCS = TransformObjectToHClip(p);
                // A see-through wing is no surface the light could bounce off: off the picture with it.
                o.positionCS = abs(v.skin.z - BBTS_SKIN_CLEAR) < 0.5 ? float4(2.0, 2.0, 2.0, 1.0) : o.positionCS;
                return o;
            }

            #include "IndirectLight.hlsl" // the face normal for the depth + normals prepass
            half4 depthFrag(DVary i) : SV_Target { return BbtsFlatNormal(i.positionCS); }
            ENDHLSL
        }
    }

    Fallback "BlocksBeyondTheStars/VertexColorOpaque"
}
