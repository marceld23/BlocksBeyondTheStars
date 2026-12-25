// Flames (#4518, #4520-#4522): the flame cards FlameView.cs writes into one dynamic mesh — the fire of a burning cell, a
// campfire, a torch and a lantern. A fire cell used to be a cube wearing one still flame picture on all six faces; here a
// flame is a card that turns to the eye, and its picture is drawn per pixel, so it moves:
//   * shape  - a teardrop on the card (wide low, a point at the top, a rounded foot), BbtsFlameHeat. A tileable noise
//              (MistNoiseTexture: R coarse, G fine) scrolls UP through it at two speeds; it counts for little at the foot
//              and for much at the tip, which tears the tip into tongues that rise and break off. A third, slow read sways
//              the tip sideways. The same formulas stand in plain code in Client.Core (FlameShape.cs), where the headless
//              suite checks the shape - change both together;
//   * colour - by the heat: a pale yellow core, orange, a dark red fringe, nothing. On an HDR preset the core goes well
//              above white, so tone mapping and bloom make it glow; on an LDR preset (Potato, the browser's Low) the same
//              colours stay inside 0..1 and the core is simply the brightest thing on screen. A dyed torch or lantern burns
//              in its dye: the ramp runs from the dark dye through the dye to a pale core;
//   * card   - built in the vertex stage from the flame's foot: upright, turned about the vertical to the eye, leaning
//              back toward it when seen from above or below (a flame looked down on is not a line). It can be pushed a
//              little toward the eye, so it stands in front of the charred block or crown that burns. Each flame breathes
//              in height on its own phase, grows in when it appears and shrinks out when its cell stops burning (the two
//              times ride in the vertex, so the mesh is written only when the set of flames changes). A lick is a small
//              card that rises, shrinks and fades over its cycle and starts again;
//   * fades  - nothing within a hand's breadth of the eye (a body standing in a fire is not blinded by a card), a soft
//              edge where a card meets the ground behind it from Medium (soft particles), and the shared haze.
// BBTS_FLAME_LITE (Potato and the browser, FlameRules.Lite) reads the noise once instead of three times: the fine octave
// is left out and the sway is a plain sine.
// Streams: POSITION = the flame's foot (world), uv0 = (corner x -1/+1, corner y 0/1, width, height), uv1 = (seed, born,
// dies or -1, push), uv2 = (lick rise, lick cycle, dyed 0/1, -), colour = the dye (linear). Blended with premultiplied
// colour, no depth write, both sides. URP only (the shipping pipeline); always-included (built in code via Shader.Find).
Shader "BlocksBeyondTheStars/BlockFlame"
{
    Properties
    {
        _MainTex ("Noise (R coarse, G fine; tileable)", 2D) = "gray" {}
        _FlameClock ("x = flame clock (s), y = wrapped pulse clock (rad), z = HDR 0/1", Vector) = (0, 0, 1, 0)
        _FlameScroll ("x = coarse scroll, y = fine scroll, z = sway scroll (tiles, wrapped)", Vector) = (0, 0, 0, 0)
        _FlameFade ("x = near fade start, y = near fade length, z = soft-particle depth, w = grow s", Vector) = (0.25, 0.6, 0.2, 0.35)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend One OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ BBTS_FLAME_LITE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl" // soft particles
            #include "AtmosphereCommon.hlsl" // the shared haze (#2408)

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            // _Sc_* globals stay outside UnityPerMaterial (#573): one value per frame for every material.
            #include "DesktopSwitch.hlsl"
            BBTS_DESKTOP_SWITCH(float, _Sc_ScreenFx);      // 1 when the depth texture exists (Medium+)
            BBTS_DESKTOP_SWITCH(float, _Sc_SoftParticles); // the player's switch (0/1)

            // SRP Batcher (#573): per-material properties in UnityPerMaterial (the texture handle stays outside).
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _FlameClock;
                float4 _FlameScroll;
                float4 _FlameFade;
            CBUFFER_END

            // How long a flame takes to shrink out once its cell stopped burning (FlameRules.DieSeconds).
            #define BBTS_FLAME_DIE 0.3

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 card : TEXCOORD0;
                float4 life : TEXCOORD1;
                float4 lick : TEXCOORD2;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;        // xy = the card's frame (x -1..1, y 0..1), z = seed, w = height / width
                float4 tint : TEXCOORD1;      // rgb = the dye (linear), a = dyed 0/1
                float4 haze : TEXCOORD2;      // rgb = haze colour, a = haze amount
                float4 screenPos : TEXCOORD3;
                float fade : TEXCOORD4;       // the card's own alpha (a lick fading out)
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 foot = TransformObjectToWorld(v.positionOS.xyz);
                float seed = v.life.x;
                float now = _FlameClock.x;

                // Grows in from the moment it was born, shrinks out toward the moment it dies.
                float grow = saturate((now - v.life.y) / max(_FlameFade.w, 0.01));
                grow = grow * grow * (3.0 - 2.0 * grow);
                float alive = v.life.z < 0.0 ? 1.0 : saturate((v.life.z - now) / BBTS_FLAME_DIE);
                float size = grow * alive;

                // A lick tears off: over its cycle it rises, shrinks and fades, then starts again.
                float isLick = step(0.001, v.lick.x);
                float phase = frac(now / max(v.lick.y, 0.1) + seed * 7.31);
                foot.y += isLick * v.lick.x * phase;
                size *= lerp(1.0, 1.0 - 0.65 * phase, isLick);
                o.fade = lerp(1.0, smoothstep(0.0, 0.12, phase) * (1.0 - phase), isLick) * saturate(size * 3.0);

                // Every flame breathes in height on its own phase (integer rates: the pulse clock wraps at 2 pi).
                float t = _FlameClock.y;
                float pulse = 1.0 + 0.07 * sin(t * 9.0 + seed * 41.0) + 0.05 * sin(t * 14.0 + seed * 17.0);

                // The card: upright, turned about the vertical to the eye, leaning back toward it from above and below.
                float3 toEye = _WorldSpaceCameraPos - foot;
                float dist = max(length(toEye), 1e-4);
                float3 view = toEye / dist;
                float flatLen = length(view.xz);
                float3 fwd = flatLen > 1e-4 ? float3(view.x, 0.0, view.z) / flatLen : float3(0.0, 0.0, 1.0);
                float3 right = float3(fwd.z, 0.0, -fwd.x);
                float3 faceUp = cross(view, right); // the up of a card facing the eye squarely (its y is never below 0)
                float lean = smoothstep(0.5, 0.95, abs(view.y)) * 0.8;
                float3 up = normalize(lerp(float3(0.0, 1.0, 0.0), faceUp, lean));

                foot += fwd * min(v.life.w, dist * 0.5); // in front of the thing that burns, never behind the eye
                float width = v.card.z * size;
                float height = v.card.w * size * pulse;
                float3 wp = foot + right * (v.card.x * 0.5 * width) + up * (v.card.y * height);

                o.positionCS = TransformWorldToHClip(wp);
                o.uv = float4(v.card.xy, seed, v.card.w / max(v.card.z, 1e-3));
                o.tint = float4(v.color.rgb, v.lick.z);
                o.haze = BbtsHaze(wp, 1.0, 1.0); // per vertex: a small card, a flat haze
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            // FlameShape.HalfWidth / FlameShape.Heat (Client.Core) - the same formulas, checked there.
            float BbtsFlameHeat(float x, float y, float n, float sway)
            {
                float xs = x + sway * 0.22 * y * y;
                float halfWidth = 0.86 * pow(saturate(1.0 - y), 0.62) * (0.72 + 0.28 * smoothstep(0.0, 0.18, y));
                float body = 1.0 - abs(xs) / max(halfWidth, 0.001);
                float heat = body * (1.15 - 0.55 * y) + (n - 0.5) * (0.45 + 1.5 * y) - 0.1 * y;
                return heat * smoothstep(0.0, 0.07, y);
            }

            // The fire's own colours by heat 0..1 (linear RGB): dark red, orange, yellow, a pale core.
            float3 BbtsFlameRamp(float h)
            {
                float3 fringe = float3(0.35, 0.0063, 0.0005);
                float3 orange = float3(1.0, 0.148, 0.002);
                float3 yellow = float3(1.0, 0.515, 0.036);
                float3 core = float3(1.0, 0.893, 0.485);
                float3 c = lerp(fringe, orange, saturate(h / 0.3));
                c = lerp(c, yellow, saturate((h - 0.3) / 0.3));
                return lerp(c, core, saturate((h - 0.6) / 0.3));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float y = saturate(i.uv.y);
                float seed = i.uv.z;
                float aspect = i.uv.w;

                // The noise first (implicit gradients, outside every branch). Flame-local coordinates: about two of the
                // coarse noise's cells across the card, its features drawn out upward; every flame reads its own patch.
                float2 q = float2(i.uv.x * 0.28, y * aspect * 0.34) + float2(seed * 7.13, seed * 3.71);
                float n = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, q - float2(0.0, _FlameScroll.x)).r;
            #if defined(BBTS_FLAME_LITE)
                float sway = sin(_FlameClock.y * 5.0 + seed * 23.0 + y * 3.0) * 0.6;
            #else
                float fine = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, q * 2.0 + float2(0.37, -_FlameScroll.y)).g;
                n = n * 0.62 + fine * 0.38;
                float sway = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(seed * 5.3, y * aspect * 0.12 - _FlameScroll.z)).r * 2.0 - 1.0;
            #endif

                float heat = BbtsFlameHeat(i.uv.x, y, n, sway);
                float alpha = smoothstep(0.06, 0.34, heat) * i.fade; // FlameShape.AlphaFrom / AlphaFull

                // Nothing right at the eye: a body standing in the fire sees through the card it stands in.
                float fragEye = i.screenPos.w;
                alpha *= saturate((fragEye - _FlameFade.x) / max(_FlameFade.y, 0.01));

                // Soft particles (#2403): melt into the surface behind instead of cutting a hard line (Medium+).
                if (_Sc_ScreenFx > 0.5 && _Sc_SoftParticles > 0.5)
                {
                    float2 suv = i.screenPos.xy / i.screenPos.w;
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    alpha *= saturate((sceneEye - fragEye) / max(_FlameFade.z, 0.01));
                }

                if (_Sc_AtmoDebug > 3.5 && _Sc_AtmoDebug < 4.5)
                {
                    return half4(1, 0, 1, 1); // capture diagnostics: every alpha particle (and card) solid magenta
                }

                float h = saturate(heat);
                float3 col = BbtsFlameRamp(h);
                // A dyed torch or lantern burns in its dye: dark dye, the dye, a pale core.
                float3 dye = i.tint.rgb;
                float3 dyed = lerp(dye * 0.3, dye, saturate(h / 0.45));
                dyed = lerp(dyed, lerp(dye, float3(1.0, 1.0, 1.0), 0.7), saturate((h - 0.45) / 0.45));
                col = lerp(col, dyed, saturate(i.tint.a));

                // HDR presets push the fire past white so tone mapping and bloom make it glow; LDR keeps it in range.
                col *= lerp(1.0, 1.2 + 2.2 * h, saturate(_FlameClock.z));

                // The haze takes a far flame: it dims and takes a little of the haze's colour, it never turns into a grey card.
                col = lerp(col, i.haze.rgb, i.haze.a * 0.5);
                alpha *= 1.0 - i.haze.a * 0.6;

                // Premultiplied, a little more light than cover: flames in front of each other add up instead of
                // hiding one another, and a flame still reads against a bright sky.
                alpha = saturate(alpha);
                return half4(col * alpha, alpha * 0.85);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
