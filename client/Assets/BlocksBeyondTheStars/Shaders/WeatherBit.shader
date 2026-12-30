// The weather's small particles near the eye (WeatherBits.cs; desktop, Medium and High): snowflakes, hail grains, crumbs of ash,
// spores, rain, sleet, acid and meteor streaks, blown grit and the splashes of drops. Below Medium and in the browser the same
// particles stay the soft dots and bars of ParticleAlpha.
//
// The particle system sends one card per particle (a splash: two) and says only where it is; the corners are placed here:
//   0 flake   a card with one cell of the sheet of forms (WeatherForms, Client.Core), turning and rocking. A few pixels wide it is
//             a soft dot: a form that small would only flicker.
//   1 streak  a line from the drop back along its way, never wider than a small angle right before the eye and never thinner than a
//             few pixels far away: thinner ones get softer, and below one pixel fainter
//   2 blown   grains (cells of the sheet), fine lines and a few wide faint wisps, by the slot
//   3 splash  a crown of droplets and a ring on the ground
// The pool slot comes in the particle's age (WeatherBitRules.SlotAge); every difference between two particles is worked out from it.
//
// Lit once per corner like the smallest creatures: the world's light, the lamps, lava and crystals of the place (FigureLight.hlsl),
// the headlamps and the flashes. What always shone by itself (ash, spores, meteor grit) keeps doing so (_Light.x).
//
// Vertex streams (WeatherBits.Streams): POSITION, COLOR, TEXCOORD0 = (corner uv, age, size), TEXCOORD1 = (centre, velocity.x),
// TEXCOORD2 = velocity.yz. The corner's own position is not used. A splash stands still: its velocity carries, in thousandths, a
// number 0..1 of its own (x) and whether it lies on water (y).
Shader "BlocksBeyondTheStars/WeatherBit"
{
    Properties
    {
        _MainTex ("Forms (4x4 cells: RG slope, B pattern, A cover)", 2D) = "white" {}
        _Form ("0 flake, 1 streak, 2 blown, 3 splash", Float) = 0
        _Cells ("First cell, number of cells, grey char, least light", Vector) = (0, 4, 0, 0.05)
        _Length ("Streak: shortest, longest, head (m), widest as a share of the distance", Vector) = (0.8, 1.4, 0.1, 0.018)
        _Move ("Turn (rad/s), rock (rad), curl, glint", Vector) = (1.5, 0.8, 0.25, 0.5)
        _Light ("Own light, thin, opacity, soft fade (m)", Vector) = (0, 1, 1, 0.25)
        _Near ("Nothing closer than, full from (m), gain of the daylight", Vector) = (0.6, 1.8, 1.7, 0)
        _Blown ("Slots per cycle, grains, first wisp", Vector) = (20, 7, 15, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            // "Keep sharp" for the soft distance, as in ParticleAlpha.
            Stencil
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Replace
            }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "FxCommon.hlsl"
            #include "AtmosphereCommon.hlsl"
            #include "Headlamp.hlsl"
            #include "FigureLight.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            #include "DesktopSwitch.hlsl"
            BBTS_DESKTOP_SWITCH(float, _Sc_ScreenFx);      // 1 when the depth texture exists (Medium+)
            BBTS_DESKTOP_SWITCH(float, _Sc_SoftParticles); // the player's switch (0/1)
            float4 _Sc_Light;  // the world's light (a > 0.5 = set)
            float4 _Sc_SunDir; // the way to the sun

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Cells;
                float4 _Length;
                float4 _Move;
                float4 _Light;
                float4 _Near;
                float4 _Blown;
                float _Form;
            CBUFFER_END

            #define BIT_SLOTS 512.0   // WeatherBitRules.SlotSteps
            #define BIT_THIN 2.6      // pixels: no line's card is narrower, or its edges would break into steps
            #define BIT_GRAIN 5.0     // pixels: no grain of blown grit is smaller, or a gale would end a few metres away
            #define BIT_ON_LAND 0.35  // how strongly the ring of a splash shows where there is no water
            #define BIT_LAMP 1.05     // how much of a lamp's light a particle takes, seen from any side

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float4 uvAgeSize : TEXCOORD0;
                float4 centre : TEXCOORD1;
                float2 velocityYZ : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;       // rgb = lit, a = with the near fade and what a widened line gives up
                float4 at : TEXCOORD0;      // xy = place on the form 0..1, z = what is drawn (0 form, 1 line, 2 crown, 3 ring), w = form 1 .. dot 0
                float4 shape : TEXCOORD1;   // form: xy = its cell, z = the grey of a flake of char; line: x = length (m), y = width (m), z = how sharp; splash: x = age, y = chance, z = on water
                float4 haze : TEXCOORD2;
                float4 away : TEXCOORD3;    // xyz = from the eye, w = eye depth
                float4 axisX : TEXCOORD4;   // the card's own axes, for the slope of its form; w = the sun's strength for the glint
                float3 axisY : TEXCOORD5;
                float4 screenPos : TEXCOORD6;
            };

            // Four numbers 0..1 that belong to a slot.
            float4 BitRandom(float slot)
            {
                float4 p = frac(slot * float4(0.1031, 0.1030, 0.0973, 0.1099) + float4(0.11, 0.37, 0.61, 0.83));
                p += dot(p, p.wzxy + 33.33);
                return frac((p.xxyz + p.yzzw) * p.zywx);
            }

            // How large a pixel is at this distance (m).
            float BitPixel(float dist)
            {
                return dist * 2.0 / max(abs(UNITY_MATRIX_P[1][1]) * _ScaledScreenParams.y, 1.0);
            }

            // The light on a particle at `c`; `V` = the way to the eye.
            float3 BitLight(float3 c, float3 V, out float sun)
            {
                float3 day = _Sc_Light.a < 0.5 ? float3(1.0, 1.0, 1.0) : _Sc_Light.rgb;
                sun = saturate(dot(day, float3(0.3, 0.59, 0.11)) * 1.4);
                // Bad weather dims the light by almost half, and flakes and drops are lit from all around: the gain keeps a day's
                // snow as white as it was. In the dark water and snow keep a part of their light (_Cells.w), or a night's rain is gone.
                float3 lit = min(day * _Near.z, 1.0);
                lit += max(_Cells.w - dot(lit, float3(0.2126, 0.7152, 0.0722)), 0.0);
                lit = lerp(lit, float3(1.0, 1.0, 1.0), _Light.x);
                BbtsFigure here = BbtsFigureAt(c, 1.0);
                float had = dot(lit, float3(0.2126, 0.7152, 0.0722));
                float3 lamps = here.lamp * (BIT_LAMP / (1.0 + 1.2 * had));
                lamps += BbtsHeadlampsAt(c) + BbtsFxLights(c, V, float3(1.0, 1.0, 1.0));
                return min(lit + lamps, 2.0);
            }

            void BitFlake(float3 c, float3 V, float size, float2 k, float4 r, float turn, out float3 wp, out float3 X, out float3 Y)
            {
                X = normalize(cross(float3(0.0, 1.0, 0.0), V) + float3(1e-4, 0.0, 0.0));
                float3 up = cross(V, X);
                float s, co;
                sincos(r.x * 6.2832 + _Time.y * turn * (r.y * 2.0 - 1.0), s, co);
                float3 across = X * co + up * s;
                up = up * co - X * s;
                float ts, tc;
                sincos(_Move.y * sin(_Time.y * (1.3 + 1.9 * r.z) + r.w * 6.2832), ts, tc);
                X = across;
                Y = up * tc + V * ts;
                float3 N = V * tc - up * ts;
                // Two opposite corners up, two down: the scrap is curled.
                wp = c + (X * k.x + Y * k.y + N * (_Move.z * 0.35 * k.x * k.y)) * (size * 0.5);
            }

            // One end of a line at the particle, the other back along the way it came: it never reaches into the ground or a roof ahead.
            void BitLine(float3 c, float3 V, float3 vel, float len, float width, float2 uv, out float3 wp, out float3 X, out float3 Y)
            {
                float speed = length(vel);
                Y = speed > 0.01 ? vel / speed : float3(0.0, -1.0, 0.0);
                float3 side = cross(Y, V);
                X = normalize(side + float3(1e-4, 0.0, 0.0));
                wp = c + X * ((uv.x - 0.5) * width) - Y * (len * (1.0 - uv.y));
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float3 c = TransformObjectToWorld(v.centre.xyz);
                float3 toEye = _WorldSpaceCameraPos - c;
                float dist = max(length(toEye), 1e-3);
                float3 V = toEye / dist;
                float pixel = BitPixel(dist);
                float size = v.uvAgeSize.w;
                float2 uv = v.uvAgeSize.xy;
                float slot = floor(v.uvAgeSize.z * BIT_SLOTS);
                float4 r = BitRandom(slot);
                float3 wp, X, Y;
                float alpha = _Near.y > 0.0 ? saturate((dist - _Near.x) / (_Near.y - _Near.x)) : 1.0;

                float inCycle = slot - _Blown.x * floor(slot / _Blown.x);
                bool grain = _Form < 0.5 || (_Form > 1.5 && inCycle < _Blown.y);
                if (_Form > 2.5)
                {
                    float ring = uv.x > 1.5 ? 1.0 : 0.0;
                    uv.x -= ring * 2.0;
                    X = normalize(cross(float3(0.0, 1.0, 0.0), V) + float3(1e-4, 0.0, 0.0));
                    Y = float3(0.0, 1.0, 0.0);
                    alpha *= ring > 0.5 && v.velocityYZ.x < 0.0005 ? BIT_ON_LAND : 1.0;
                    wp = ring > 0.5
                        ? c + float3((uv.x - 0.5) * 2.0, 0.0, (uv.y - 0.5) * 2.0) * size + float3(0.0, v.velocityYZ.x > 0.0005 ? 0.03 : 0.012, 0.0)
                        : c + (X * (uv.x - 0.5) * 1.7 + Y * uv.y) * size;
                    o.at = float4(uv, 2.0 + ring, 1.0);
                    o.shape = float4(v.uvAgeSize.z, saturate(v.centre.w * 1000.0), v.velocityYZ.x > 0.0005 ? 1.0 : 0.0, 0.0);
                }
                else if (grain)
                {
                    size = _Form > 1.5 ? max(size * 1.5, BIT_GRAIN * pixel) : size;
                    BitFlake(c, V, size, uv * 2.0 - 1.0, r, _Move.x, wp, X, Y);
                    float cell = _Cells.x + floor(min(r.z * 0.999, 0.999) * _Cells.y);
                    o.at = float4(uv, 0.0, saturate((size / pixel - 5.0) / 9.0));
                    o.shape = float4(cell - 4.0 * floor(cell * 0.25), floor(cell * 0.25), lerp(0.025, 0.29, smoothstep(0.22, 0.68, r.y)), r.w < 0.4 ? 1.0 : 0.0);
                }
                else
                {
                    bool wisp = _Form > 1.5 && inCycle >= _Blown.z;
                    float len = lerp(_Length.x, _Length.y, r.x) * (wisp ? 2.2 : 1.0);
                    float width = wisp ? size * 4.0 : min(size, _Length.w * dist);
                    float drawn = max(width, BIT_THIN * pixel);
                    // The head may be long past while the tail still hangs right before the eye: the line's nearest point counts.
                    float3 vel = float3(v.centre.w, v.velocityYZ);
                    float3 back = -vel / max(length(vel), 0.01);
                    float nearest = length(toEye - back * clamp(dot(toEye, back), 0.0, len));
                    alpha = _Form < 1.5 ? saturate((nearest - _Near.x) / (_Near.y - _Near.x)) : alpha;
                    alpha *= saturate(2.6 * width / drawn); // a thin line is all soft edge, so it needs more
                    alpha *= wisp ? 0.6 * saturate((dist - 1.0) / 4.0) : 1.0; // a wisp right before the eye would be a grey bar
                    BitLine(c, V, vel, len, drawn, uv, wp, X, Y);
                    o.at = float4(uv, 1.0, 1.0);
                    o.shape = float4(len, drawn, wisp ? 0.0 : max(0.001, (0.15 + 0.45 * r.y) * saturate(width / pixel * 0.3 - 0.6)), 0.0);
                }

                o.positionCS = TransformWorldToHClip(wp);
                float sun;
                o.color = float4(v.color.rgb * BitLight(c, V, sun), v.color.a * alpha * _Light.z);
                o.haze = BbtsHaze(c, 1.0, 1.0);
                o.away = float4(wp - _WorldSpaceCameraPos, o.positionCS.w);
                o.axisX = float4(X, sun * _Move.w);
                o.axisY = Y;
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            // A cell of the sheet with the sun on its slopes. Farther away it goes over into a soft dot of the same weight.
            half4 BitForm(Varyings i, float4 t)
            {
                float2 k = i.at.xy * 2.0 - 1.0;
                float3 N = cross(i.axisX.xyz, i.axisY);
                float2 slope = t.rg * 2.0 - 1.0 + _Move.z * 0.5 * k.yx * float2(-1.0, -1.0);
                N = normalize(N * sqrt(saturate(1.0 - dot(slope, slope))) + i.axisX.xyz * slope.x + i.axisY * slope.y);
                float3 V = -normalize(i.away.xyz);
                float3 L = dot(_Sc_SunDir.xyz, _Sc_SunDir.xyz) > 0.01 ? normalize(_Sc_SunDir.xyz) : float3(0.38, 0.76, -0.43);
                float facing = dot(N, L);
                float thin = 0.80 + 0.28 * abs(facing);
                float solid = 0.58 + 0.62 * saturate(facing * 0.75 + 0.25);
                float shade = lerp(solid, thin, _Light.y);
                float3 col = i.color.rgb * (0.35 + 1.30 * t.b) * shade;
                float glint = pow(saturate(dot(N, normalize(L + V))), 28.0) * i.axisX.w;
                col += glint * 0.9;
                // Ash is dull grey char, some flakes nearly black, some pale. Right before the eye a thin rim still glows, and far
                // away two crumbs in five keep the warm dot the weather always had.
                float3 grey = i.shape.z * float3(1.0, 0.97, 0.94);
                float ember = saturate(1.7 * t.b - 0.65) * i.at.w * i.at.w;
                float3 burnt = lerp(grey * (0.55 + 2.2 * min(t.b, 0.3)) * shade, i.color.rgb, ember);
                col = lerp(col, burnt, _Cells.z);

                float r2 = dot(k, k);
                float dotCover = saturate(1.0 - r2);
                col = lerp(lerp(i.color.rgb, grey, _Cells.z * (1.0 - i.shape.w)), col, i.at.w);
                return half4(col, lerp(dotCover * sqrt(dotCover), t.a, i.at.w));
            }

            // A line: its head bright and round, its tail thinner and fainter.
            half4 BitStreak(Varyings i)
            {
                float v = max(i.at.y, 0.0); // #4846: at a multisampled edge it can fall just below 0, and its root would be NaN
                float fromHead = (1.0 - v) * i.shape.x;
                float across = (i.at.x * 2.0 - 1.0) / lerp(0.40, 1.0, sqrt(v));
                float round = saturate(1.0 - fromHead / (i.shape.y * 0.9));
                float off = across * across + round * round;
                float cover = 1.0 - smoothstep(i.shape.z, 1.0, sqrt(off));
                float head = exp(-fromHead / max(_Length.z, 0.01));
                bool wisp = i.shape.z <= 0.0;
                float alpha = cover * (wisp ? sin(v * 3.14159) : v * (2.0 - v));
                // Water and burning grit are a little brighter than their colour, the head most; blown sand keeps the colour of its ground.
                float bright = _Form > 1.5 ? 1.0 + 0.25 * head : 1.02 + 0.45 * head + 0.40 * saturate(1.0 - off); // round, no flat band
                return half4(i.color.rgb * bright, alpha);
            }

            // Five droplets thrown up, and on the ground the drop's wet spot, from which a ring runs outward.
            half4 BitSplash(Varyings i)
            {
                float age = i.shape.x;
                float cover = 0.0;
                if (i.at.z < 2.5)
                {
                    float2 p = float2((i.at.x * 2.0 - 1.0) * 0.85, i.at.y);
                    [unroll]
                    for (int k = 0; k < 5; k++)
                    {
                        float h = frac(i.shape.y * 3.7 + k * 0.381);
                        float2 at = float2((k - 2.0) * (0.09 + 0.24 * age) + (h - 0.5) * 0.10, (0.40 + 0.37 * h) * 4.0 * age * (1.0 - age * 0.95) + 0.09);
                        float rad = (0.070 + 0.035 * h) * (1.0 - 0.55 * age);
                        cover = max(cover, 1.0 - smoothstep(rad * 0.45, rad, length(p - at)));
                    }

                    cover *= saturate((1.0 - age) * 3.0);
                }
                else
                {
                    float2 p = i.at.xy * 2.0 - 1.0;
                    float r = length(p);
                    float run = 0.14 + 0.78 * sqrt(age);
                    float band = 0.045 + 0.05 * (1.0 - age);
                    float still = (1.0 - age) * (1.0 - age);
                    cover = (1.0 - smoothstep(0.0, band, abs(r - run))) * 0.75 * still;
                    cover += (1.0 - smoothstep(0.0, band, abs(r - run * 0.55))) * 0.35 * still * saturate(age * 5.0 - 0.6);
                    cover += (1.0 - smoothstep(0.0, run, r)) * 0.6 * saturate(1.0 - age * 3.0);
                }

                return half4(i.color.rgb * 1.15, saturate(cover));
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Outside every branch: WebGPU allows no implicit derivatives in one.
                float2 inCell = clamp(i.at.xy, 0.02, 0.98);
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, (i.shape.xy + inCell) * 0.25);
                half4 bit = _Form > 2.5 ? BitSplash(i) : i.at.z > 0.5 ? BitStreak(i) : BitForm(i, t);
                float alpha = bit.a * i.color.a;
                if (_Sc_ScreenFx > 0.5)
                {
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(i.screenPos.xy / i.screenPos.w), _ZBufferParams);
                    float behind = sceneEye - i.away.w;
                    if (i.at.z > 2.5)
                    {
                        // The ring lies on something or it is not there: under a step or a slab the ground is lower than the drop thought.
                        float below = behind * abs(i.away.y) / max(i.away.w, 1e-3);
                        alpha *= max(i.shape.z, saturate((0.09 - below) / 0.04)); // on water it always lies
                    }
                    else if (_Sc_SoftParticles > 0.5)
                    {
                        alpha *= saturate(behind / _Light.w);
                    }
                }

                return half4(lerp(bit.rgb, i.haze.rgb, i.haze.a), alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
