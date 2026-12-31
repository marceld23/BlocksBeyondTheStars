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
        // How polished and how metallic the material is (ModelGloss.cs). Default 0 = matt, every other user unchanged.
        _Gloss ("Gloss", Range(0, 1)) = 0
        _Metal ("Metal", Range(0, 1)) = 0
        // 1 = a creature's body (CreatureBuilder): it gets a lighter back, a darker belly side and a clearer outline.
        _Beast ("Creature light", Range(0, 1)) = 0
        // The surface of an animal's hide (CreatureBuilder.Materials.cs, desktop from Medium up): _HideMap holds the slope of its scales,
        // plates or folds (rg) and their height (b). Default x = 0 = never read.
        [NoScaleOffset] _HideMap ("Hide relief", 2D) = "black" {}
        _Hide ("Hide: relief, shade, tiles per metre, glitter", Vector) = (0, 0, 1, 0)
        _Wet ("A wet film over the hide", Range(0, 1)) = 0
        // 1 = an animal's eye: clear in every light, with a point of light on the side of the light. Default 0 = never.
        _Eye ("Eye", Range(0, 1)) = 0
        // 1 = the coat of a part that felt grows on (CreaturePartMarks.cs): a little darker between the hairs. Default 0 = never.
        _Furred ("Felt grows on it", Range(0, 1)) = 0
        // 1 = furniture that stands in a room (StationDecorView): on High the picture of the room lights it. Default 0 = never.
        _Room ("Light of the room", Range(0, 1)) = 0
        // The housing of that furniture on High: rgb = its tile's mean colour (linear), a = 1: plates, joints and rivets are drawn
        // by the shader. Default a = 0 = the tile's picture.
        _PlateTone ("Drawn plates (a = on)", Vector) = (1, 1, 1, 0)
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
            // The traced light (desktop High); every build without the technique strips this variant.
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            // Low and Potato take the short version, as the blocks do (DesktopSwitch.hlsl).
            #pragma multi_compile_fragment _ BBTS_PLAIN_BLOCKS BBTS_MIDDLE_BLOCKS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "IndirectLight.hlsl" // _Sc_IndirectLight
            #include "FxCommon.hlsl" // VFX overhaul (#2152): FX lights + scan wave globals
            #include "AtmosphereCommon.hlsl" // atmosphere package (#2408): models haze like the terrain (#2393), cloud shadows
            #include "FigureLight.hlsl" // lamps, lava and the sky by the place the model stands in
            #include "CreatureLight.hlsl" // what only animals take: the whole body's shade, the sun on a coat, the eyes
            #include "CabinLamps.hlsl" // the lamps of a ship's cabin

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_HideMap); SAMPLER(sampler_HideMap);

            #include "LookSurface.hlsl" // the sky and the ground a polished part mirrors

            // #2154: a hit flashes the model white. NOT a material property (creature materials are shared) — set
            // per renderer through a MaterialPropertyBlock while the flash lasts, 0 everywhere else.
            float _HitFlash;

            // #3265: the world's light on the fixed studio light (Sky.Dark.cs, per camera: 1 for previews and the menu;
            // 0 = unset, read as 1). A global, outside UnityPerMaterial (SRP Batcher, #573).
            float _Sc_ModelLight;
            float _Sc_Indoor;     // the interior fill 0..1 (aboard, on a station, at home): polished parts mirror a room there
            #include "DesktopSwitch.hlsl"
            BBTS_FINE_SWITCH(float, _Sc_ModelGloss); // ModelGloss.cs: 1 on the desktop from Medium up; 0 (or unset) skips the gloss
            float4 _Sc_CoatSky;    // CreatureShade.cs: the plain light on an animal from above (luminance 1), a = 1 in the world
            float4 _Sc_CoatGround; // ... and from below

            // #3057: the picture of the room the camera stands in (RoomReflections.cs, High on the desktop) and the one before it,
            // which the new one replaces over a second. Read by furniture only (_Room).
            TEXTURECUBE(_Sc_RoomCube); SAMPLER(sampler_Sc_RoomCube);
            TEXTURECUBE(_Sc_RoomCubeLast);
            BBTS_HIGH_SWITCH(float4, _Sc_RoomProbe); // xyz = where it was taken, w = its weight 0..1 (0 = no room)
            float4 _Sc_RoomMin;   // xyz = the room's box
            float4 _Sc_RoomMax;   // ... w = the cube's last mip
            float _Sc_RoomFresh;  // the new picture's share 0..1
            BBTS_HIGH_SWITCH(float, _Sc_Relief);     // 1 = High on the desktop with its relief on: the drawn plates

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
                float _Gloss;
                float _Metal;
                float _Beast;
                float4 _Hide;
                float _Wet;
                float _Eye;
                float _Furred;
                float _Room;
                float4 _PlateTone;
            CBUFFER_END

            #include "Headlamp.hlsl" // #3229: the suit headlamps (own + other players'), with the High occupancy shadows

            struct Attributes { float4 positionOS : POSITION; float3 normal : NORMAL; float4 uv : TEXCOORD0; }; // zw = the size of a drawn housing's face
            struct Varyings { float4 positionCS : SV_POSITION; float3 wn : TEXCOORD0; float4 uv : TEXCOORD1; float3 wp : TEXCOORD2; float back : TEXCOORD3;
                              float3 local : TEXCOORD4; nointerpolation float3 size : TEXCOORD5; }; // the point in its part's own axes and the part's size, in metres (_Beast)

            // Where a point sits between the lower (-1) and the upper end (1) of its body part, a unit cube the transform
            // scales. Upright, thin parts (legs, necks) fade to 0, so their joints show no steps.
            float PartHeight(float3 wp)
            {
                float4x4 m = UNITY_MATRIX_M;
                float3 reach = 0.5 * float3(dot(abs(m._m00_m01_m02), float3(1, 1, 1)), dot(abs(m._m10_m11_m12), float3(1, 1, 1)),
                                            dot(abs(m._m20_m21_m22), float3(1, 1, 1)));
                float broad = saturate(min(reach.x, reach.z) / max(reach.y, 1e-3) * 1.6 - 0.5);
                return clamp((wp.y - m._m13) / max(reach.y, 1e-3), -1.0, 1.0) * broad;
            }

            // How much more of the light from the sky and the ground a model takes. The hue of the shade can
            // swallow the colour of a coat or a suit (a fox in a blue shade): what the coat gives back under the plain light of the same
            // sky (CreatureShade.cs) is the least it gives back here.
            float CoatShade(float3 coat, float3 ambHue, float up)
            {
                const float3 eye = float3(0.2126, 0.7152, 0.0722);
                float plain = dot(coat * lerp(_Sc_CoatGround.rgb, _Sc_CoatSky.rgb, up), eye);
                return lerp(1.0, clamp(plain / max(dot(coat * ambHue, eye), 1e-4), 1.0, 3.0), saturate(_Sc_CoatSky.a));
            }

            // The studio a polished part mirrors in the player's hand, in the previews and indoors: a bright ceiling, a dark floor,
            // a cool window on the left and a warm lamp on the right. It hangs on the camera (`r` = the mirrored direction in
            // view space, z toward the viewer), so a tool shines the same whichever way the player looks.
            float3 Studio(float3 r, float rough)
            {
                float3 room = lerp(float3(0.05, 0.055, 0.07), float3(1.05, 1.12, 1.25), smoothstep(-0.25 - rough * 0.5, 0.60 + rough * 0.5, r.y));
                float edge = 0.55 - 0.35 * rough;
                room += float3(0.55, 0.80, 1.10) * smoothstep(edge, 0.98, dot(r, float3(-0.656, 0.151, -0.739)));
                room += float3(1.15, 0.86, 0.58) * smoothstep(edge, 0.98, dot(r, float3(0.662, 0.407, -0.629)));
                return room;
            }

            // The housing's plates at the screen's resolution: at arm's length its 64 px tile showed rivets and joints in steps a
            // finger wide. A bevelled joint between two plates, a round rivet in every corner. `place` = the spot on the box's face and
            // the face's size in metres (StationDecorView.FormMesh.cs), so they sit evenly and none is cut off; size 0 = a plain
            // face. What is finer than a pixel fades to its mean. Returns the colour; `N` leans with the bevels.
            float3 DrawPlates(float4 place, float3 wp, inout float3 N)
            {
                float2 p = place.xy;
                float2 pdx = ddx(p), pdy = ddy(p);
                float2 px = max(sqrt(pdx * pdx + pdy * pdy), 1e-5); // about a pixel, in metres
                float dotPx = max(px.x, px.y);

                float2 count = max(floor(place.zw / 0.36 + 0.5), 1.0);
                float2 plate = max(place.zw / count, 0.01);
                float2 cell = clamp(floor(p / plate), 0.0, count - 1.0);
                float2 joint = floor(p / plate + 0.5);
                float2 toJoint = joint * plate - p;
                float2 away = abs(toJoint) + 1.0 - step(0.5, joint) * step(joint, count - 0.5); // the rim of the face is no joint
                float2 crack = saturate((0.0026 - away) / px + 0.5) * min(0.0052 / px, 1.0);
                float2 bevel = (1.0 - smoothstep(0.0020, 0.0110, away)) * saturate(1.6 - px / 0.0075);

                float2 inset = lerp(0.042, plate * 0.5, step(plate, 0.16)); // a narrow plate has one row in its middle
                float2 q = p - cell * plate;
                float2 off = q - lerp(inset, plate - inset, step(plate * 0.5, q));
                float r = length(off);
                float shown = step(0.07, min(plate.x, plate.y)) * saturate(1.5 - dotPx / 0.007);
                float rivet = saturate((0.0095 - r) / dotPx + 0.5) * shown;
                float gap = saturate((0.0125 - r) / dotPx + 0.5) * shown - rivet;

                float firm = 1.0 + 0.5 * _Sc_LookStyle.y; // the look slider: stronger in a photograph, softer in candy
                float2 lean = (sign(toJoint) * bevel * 0.75 + off * (rivet * 0.9 / 0.0095)) * firm;
                float3 a = cross(ddy(wp), N), b = cross(N, ddx(wp));
                float area = dot(ddx(wp), a);
                float unit = abs(area) > 1e-16 ? 1.0 / area : 0.0;
                N = normalize(N + ((a * pdx.x + b * pdy.x) * lean.x + (a * pdx.y + b * pdy.y) * lean.y) * unit);

                // Every plate a hair lighter or darker. The size in whole 1/64 m: the last digit of an interpolated number would sparkle.
                float shade = 1.02 + 0.08 * (BbtsHash3(float3(cell, dot(floor(place.zw * 64.0 + 0.5), float2(1.0, 3.0)))) - 0.5);
                shade *= (1.0 - 0.68 * max(crack.x, crack.y)) * (1.0 - 0.10 * max(bevel.x, bevel.y)) * (1.0 - 0.45 * gap + 0.05 * rivet);
                return _PlateTone.rgb * shade;
            }

            // The scales, plates or folds of an animal's hide, laid over the part in metres along its own axes: a toe and a giant show the
            // same grain, as fine as the blocks', and it stays on the part when the part moves. `shift` keeps two parts of one size from
            // showing the same picture. Leans `N` with the relief; returns the height there (0 a gap, 1 the top of a scale).
            float HideGrain(float3 local, float2 shift, inout float3 N)
            {
                float4x4 m = UNITY_MATRIX_M;
                float3 ax = normalize(m._m00_m10_m20), ay = normalize(m._m01_m11_m21), az = normalize(m._m02_m12_m22);
                float3 face = abs(float3(dot(N, ax), dot(N, ay), dot(N, az)));
                float3 dx = ddx(local), dy = ddy(local);
                float2 uv = local.xy, du = dx.xy, dv = dy.xy;
                float3 across = ax, along = ay;
                if (face.y >= face.x && face.y >= face.z)
                {
                    uv = local.xz; du = dx.xz; dv = dy.xz;
                    along = az;
                }
                else if (face.x >= face.z)
                {
                    uv = local.zy; du = dx.zy; dv = dy.zy;
                    across = az;
                }

                float3 grain = SAMPLE_TEXTURE2D_GRAD(_HideMap, sampler_HideMap, uv * _Hide.z + shift, du * _Hide.z, dv * _Hide.z).rgb;
                float2 slope = (grain.rg * 2.0 - 256.0 / 255.0) * (_Hide.x * (1.0 + 0.5 * _Sc_LookStyle.y)); // 128 of 255 is level
                float3 uphill = across * slope.x + along * slope.y;
                N = normalize(N - (uphill - N * dot(N, uphill)));
                return grain.b;
            }

            // What the room shows from `wp` along `dir`: its picture laid onto the walls of its box, as on the blocks
            // (BbtsRoomReflection in BlockAtlas.shader).
            float3 RoomSeen(float3 wp, float3 dir, float lod)
            {
                float3 d = dir + 1e-5 * (step(0.0, dir) * 2.0 - 1.0);
                float3 wall = max((_Sc_RoomMax.xyz - wp) / d, (_Sc_RoomMin.xyz - wp) / d);
                float3 at = wp + dir * max(min(min(wall.x, wall.y), wall.z), 0.0) - _Sc_RoomProbe.xyz;
                float3 seen = SAMPLE_TEXTURECUBE_LOD(_Sc_RoomCube, sampler_Sc_RoomCube, at, lod).rgb;
                UNITY_BRANCH
                if (_Sc_RoomFresh < 1.0)
                {
                    seen = lerp(SAMPLE_TEXTURECUBE_LOD(_Sc_RoomCubeLast, sampler_Sc_RoomCube, at, lod).rgb, seen, _Sc_RoomFresh);
                }

                return min(seen, 3.0);
            }

            // Furniture in the light of its room instead of the studio that hangs on the camera. A face is lit as much as the side it
            // looks at is brighter than the one behind it, so a top under the lamps stands out from the sides in a dim room as in a
            // bright one, and polished parts mirror the lamps. `plain` and `sun` = the light without the room, `now` = the whole colour
            // without it: the furniture never sinks below four fifths of that. A side of the room that is bluer than the plain light
            // dims a face but hardly dyes it, or cream paint turns mauve. `bend` = how far the normal turns from pixel to pixel: a
            // rounded corner would show every lamp as a dot of its own, so it takes the blurred room.
            float3 InRoom(float3 wp, float3 N, float3 R, float3 base, float3 F, float rough, float bend, float3 plain, float3 sun, float3 now)
            {
                const float3 eye = float3(0.2126, 0.7152, 0.0722);
                float blur = _Sc_RoomMax.w - 1.5;
                float3 seen = RoomSeen(wp, N, blur);
                float facing = dot(seen, eye);
                float mean = 0.5 * (facing + dot(RoomSeen(wp, -N, blur), eye));
                float level = clamp(1.05 * facing / (mean + 0.01) - 0.20, 0.45, 1.4) * lerp(0.85, 1.2, mean / (mean + 0.2));
                float3 hue = seen * (dot(plain, eye) / max(facing, 0.02));
                float bluer = saturate(4.0 * (seen.b * plain.r / max(seen.r * plain.b, 1e-4) - 1.0));
                float3 col = base * (lerp(plain, hue, lerp(0.60, 0.15, bluer) * saturate(facing * 25.0)) * level + sun);

                float3 env = RoomSeen(wp, R, lerp(rough * _Sc_RoomMax.w, blur, saturate(bend * 12.0)));
                col = col * (1.0 - 0.62 * _Metal * saturate(dot(env, eye) * 1.5)) + F * env * 0.65;
                float was = dot(now, eye), lum = dot(col, eye);
                return lerp(col, now, saturate((0.80 * was - lum) / max(was - lum, 1e-4)));
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.wn = TransformObjectToWorldNormal(v.normal);
                o.uv = float4(TRANSFORM_TEX(v.uv, _MainTex), v.uv.zw);
                o.wp = wp;
                o.back = 0.0;
                o.local = float3(0.0, 0.0, 0.0);
                o.size = float3(1.0, 1.0, 1.0);
                if (_Beast > 0.0)
                {
                    BbtsPart part = BbtsPartOf(unity_RendererUserValue);
                    o.back = part.known > 0.0 ? BbtsBodyHeight(part, wp.y) : PartHeight(wp) * _Beast;
                    o.size = BbtsPartSize();
                    o.local = v.positionOS.xyz * o.size;
                }

                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.wn);
                float4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy);
                UNITY_BRANCH
                if (_PlateTone.a * _Sc_Relief > 0.5)
                {
                    texel.rgb = DrawPlates(i.uv, i.wp, N);
                }

                // An animal: where this part sits on it, the relief of its hide, the skin between its hairs.
                BbtsPart part = BbtsPartOf(_Beast > 0.0 ? unity_RendererUserValue : 0u);
                float3 smoothN = N;
                float hide = 0.5;
                UNITY_BRANCH
                if (_Hide.x > 0.0)
                {
                    hide = HideGrain(i.local, frac(part.height * float2(7.3, 3.1)), N);
                    texel.rgb *= 1.0 + _Hide.y * (hide * 2.0 - 1.0);
                }

                float3 shine = texel.rgb; // the glow pattern knows no shade
                if (part.furred * _Furred > 0.0)
                {
                    texel.rgb *= BbtsSkinUnderFur(_Color.rgb * texel.rgb, distance(_WorldSpaceCameraPos, i.wp), BbtsFeltOn(i.local, i.size, smoothN));
                }

                float room = 0.0; // how much of the room's light furniture takes: all of it inside, none from 0.6 m outside the box on
                if (_Room * _Sc_LookModel * _Sc_RoomProbe.w > 0.001)
                {
                    float3 past = max(_Sc_RoomMin.xyz - i.wp, i.wp - _Sc_RoomMax.xyz);
                    room = _Room * _Sc_RoomProbe.w * saturate(1.0 - max(max(past.x, past.y), past.z) / 0.6);
                }

                float3 L = normalize(float3(0.4, 0.7, -0.55)); // fixed key light (sun-independent, like the preview)
                float atEye = 0.0; // 1 = what the player holds right at the eye (the first-person hand and tool, within about a metre)
                if (_Sc_LookModel > 0.0)
                {
                    // In the hand the key light hangs on the camera, upper right: a tool looks the same facing north or south.
                    atEye = (1.0 - smoothstep(1.0, 1.6, distance(_WorldSpaceCameraPos, i.wp))) * (1.0 - room); // furniture is not held
                    L = normalize(lerp(L, mul(float3(0.413, 0.722, 0.557), (float3x3)UNITY_MATRIX_V), atEye) + float3(0.0, 1e-4, 0.0));
                }

                // The light of its own place. What is in the hand takes the player's (a tool may reach into a wall), a face asks a little
                // in front of itself (a door fills its cell), a preview takes none. An animal is never held: up close too its skin takes
                // what the fur on it takes.
                float held = atEye * (1.0 - _Beast);
                BbtsFigure here = BbtsFigureAt(lerp(i.wp + N * 0.2, _WorldSpaceCameraPos, held), saturate(_Sc_CoatSky.a));

                float ndl = saturate(dot(N, L));
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp)) * BbtsCloudShade(i.wp); // #2394
                float fill = saturate(dot(N, normalize(float3(-0.55, 0.25, 0.5)))) * _Fill; // opposite flank, unshadowed
                float3 tex = texel.rgb;
                // #3265: creatures, avatars, doors and held items lit the same day and night, in the sun and in a cave — in the
                // world the key light, floor and fill follow the world's light (moonless night ~0.12, a cave ~0.15; Sky.Dark.cs).
                // The glow pattern, the headlamps and the FX lights below stay on top, so a hostile in the dark stays visible.
                float modelLight = _Sc_ModelLight > 0.0 ? _Sc_ModelLight : 1.0;
                modelLight *= here.model; // by the skylight where the model stands, not where the camera is
                modelLight *= 1.0 + 0.6 * atEye * saturate(1.0 - modelLight); // the hand and its tool sink less deep than the world around
                float beastDay = _Beast > 0.0 ? BbtsBeastDay(modelLight) : 0.0; // how far an animal takes the day's light of the ground
                float3 lit = float3(1.0, 1.0, 1.0) * (_Floor + (1.1 - _Floor) * ndl * shadow + fill); // peak stays 1.1 at _Floor==0.35, _Fill==0
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float3 sheen = float3(0.0, 0.0, 0.0); // light on the outline of a coat, whatever its colour
                float3 plain = float3(0.0, 0.0, 0.0), sun = float3(0.0, 0.0, 0.0); // the world's light on a model: from all around, from the sun
                float studio = 1.0; // the share of the neutral studio light (1 in the previews, the menu and the player's own hand)
                if (_Sc_LookModel > 0.0)
                {
                    // In the world a model stands in the real sun — the key light comes from the sun's direction
                    // in the sun's hue, the floor takes the sky's hue from above and the ground's from below. The floor
                    // itself stays, so a creature in the shade is as readable as before.
                    // Candy: the light wraps around the body, so its shaded side starts later and softer (0 = as ever).
                    float wrap = 0.35 * _Sc_LookStyle.w;
                    float sunNdl = saturate((dot(N, normalize(_Sc_LookSunDir.xyz + float3(0.0, 1e-4, 0.0))) + wrap) / (1.0 + wrap));
                    float fromAbove = saturate(N.y * 0.5 + 0.5);
                    float3 ambHue = lerp(_Sc_AmbGround.rgb, _Sc_AmbSky.rgb, fromAbove) / max(_Sc_LookSunHue.a, 1e-3);
                    ambHue *= CoatShade(_Color.rgb * tex, ambHue, fromAbove);

                    // A creature's back is lighter; its flanks darken toward the belly, but only in the sun: in the shade it
                    // keeps its light. A face that looks straight down keeps it too, so a flier seen from below stays readable.
                    float back = 0.20 * i.back * (1.0 - saturate(-N.y));
                    float3 sunDir = normalize(_Sc_LookSunDir.xyz + float3(0.0, 1e-4, 0.0));
                    float3 body = float3(back, 1.0, 1.0);
                    float pale = 1.0, open = 1.0;
                    if (_Beast > 0.0)
                    {
                        open = BbtsBeastOpen(here, i.wp);
                        pale = BbtsPaleCoat(_Color.rgb * tex, beastDay);
                        if (part.known > 0.0)
                        {
                            // Known where the part sits: one shade over the whole animal, and a soft one where two parts meet.
                            body = BbtsWholeBody(i.back, BbtsContact(part, i.local, i.size), smoothN, beastDay);
                            back = body.x;
                        }
                    }

                    plain = ambHue * ((_Floor + 0.5 * _Fill) * body.y);
                    sun = _Sc_LookSunHue.rgb * (BbtsBeastSun(1.1 - _Floor, beastDay, open) * BbtsSunFacing(sunNdl) * shadow * (1.0 + min(back, 0.0)));
                    sun *= body.z * pale;
                    float3 labLit = plain + sun;
                    // Rim light: a warm edge where the surface turns away from the eye, strongest looking toward the
                    // sun — the soft outline a furry body gets against a low sun.
                    float3 toEye = normalize(_WorldSpaceCameraPos - i.wp);
                    float rim = pow(1.0 - saturate(dot(N, toEye)), 3.0)
                              * (0.35 + 0.65 * saturate(dot(-toEye, normalize(_Sc_LookSunDir.xyz + float3(0.0, 1e-4, 0.0))) * 0.5 + 0.5));
                    // A creature gets more of it, and the sky's hue on the side away from the sun: its outline parts from
                    // ground of the same colour.
                    float outline = pow(1.0 - saturate(dot(N, toEye)), 2.5);
                    float rimShare = BbtsBeastRim(0.4 + 0.6 * shadow, smoothN, sunDir, shadow, beastDay) * pale;
                    labLit += _Sc_LookSunHue.rgb * (_Sc_Look3.w * (1.0 + 0.9 * _Beast) * rim * rimShare);
                    float3 edge = _Beast > 0.0 ? BbtsOutlineLight(ambHue, _Color.rgb * tex) : ambHue;
                    labLit += edge * (_Beast * 0.45 * _Sc_Look3.w * outline * saturate(0.6 - sunNdl));
                    labLit *= 1.0 + max(back, 0.0);
                    sheen = ambHue * (_Beast * 0.10 * _Sc_Look3.w * outline);
                    if (_Beast > 0.0)
                    {
                        sheen = BbtsOwnSheen(sheen, _Color.rgb * tex, _Gloss * _Sc_ModelGloss);
                    }

                    UNITY_BRANCH
                    if (part.thin * _Sc_BeastLook.z * beastDay > 0.0)
                    {
                        // Asked for on the far side, or the part would stand in its own shadow.
                        float reached = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp + sunDir * (0.10 + 1.5 * min(i.size.x, min(i.size.y, i.size.z)))));
                        sheen += BbtsShineThrough(_Color.rgb * tex, smoothN, sunDir, reached * BbtsCloudShade(i.wp), beastDay);
                    }

                    // Cloth in the hand catches light on its fuzz, so a dark glove still shows its form; tools shine by their gloss.
                    sheen += (0.006 + 0.03 * outline) * atEye * (1.0 - _Beast) * (_Gloss > 0.0 ? 0.0 : 1.0);
                    // What the player holds right at the eye keeps most of its neutral studio light: in the world's hue a drill
                    // went dark red in front of red leaves and could not be seen (a player report of 2026-11-21). _Sc_Look2.w is the
                    // share of the world light it still takes.
                    float worldShare = saturate(_Sc_LookModel) * lerp(1.0, saturate(_Sc_Look2.w), atEye);
                    lit = lerp(lit, labLit, worldShare);
                    studio = 1.0 - worldShare;
                }

                float3 col = (_Color.rgb * tex * lit + sheen) * modelLight;
                // The hand keeps its neutral light, so the lamp gets less of it; furniture has the lamps in the picture of its room.
                float3 lamp = here.lamp * ((1.0 - 0.4 * held) * (1.0 - room));
                if (_Gloss * _Sc_ModelGloss > 0.001)
                {
                    // Polished parts: the sun's highlight and a mirrored surrounding, in the metal's own colour; paint, plastic
                    // and glass keep their diffuse light under a colourless shine.
                    float gloss = saturate(_Gloss + 0.5 * _Sc_LookStyle.z);
                    float bend = length(fwidth(N));
                    float3 bodyN = N;
                    if (_Hide.x > 0.0)
                    {
                        // The tops of scales and plates are polished, the gaps between them dull; a wet film lies smooth over both. Where the
                        // relief gets finer than a pixel the shine grows wider instead of flickering.
                        gloss *= lerp(lerp(0.45, 1.10, hide), 1.0, _Wet);
                        gloss = saturate(gloss - min(0.35 * bend, 0.30) * (1.0 - 0.5 * _Wet));
                        N = normalize(lerp(N, smoothN, 0.75 * _Wet));
                    }

                    float rough = 1.0 - gloss;
                    float3 base = _Color.rgb * tex;
                    float3 F0 = lerp(float3(0.04, 0.04, 0.04), max(saturate(base * 1.35 + 0.08), 0.35), _Metal); // even dark metal mirrors
                    float3 F = F0 + (max(float3(gloss, gloss, gloss), F0) - F0) * pow(1.0 - saturate(dot(N, V)), 5.0);
                    float3 R = reflect(-V, N);

                    // Outside: the world's own sky and ground, relative to its light like everything here — `modelLight`
                    // brings the brightness of the hour. Indoors and in the hand: the studio.
                    float inside = max(studio, saturate(_Sc_Indoor));
                    float3 env = float3(0.0, 0.0, 0.0);
                    if (inside > 0.001)
                    {
                        env = Studio(mul((float3x3)UNITY_MATRIX_V, R), rough) * inside;
                    }

                    if (inside < 0.999)
                    {
                        float3 outside = BbtsMirrorWorld(R, _Sc_FogSky.rgb, _Sc_AmbGround.rgb * 0.45, rough) / max(_Sc_LookSunHue.a, 0.02);
                        env += min(outside, 1.6) * (1.0 - inside);
                    }

                    // The highlight of the sun (or of the studio's key light): GGX with a cheap visibility term. A sun under the
                    // horizon has none, and in the hand it stays small, for the lamps are already in the studio.
                    float3 keyDir = normalize(lerp(normalize(_Sc_LookSunDir.xyz + float3(0.0, 1e-4, 0.0)), L, studio));
                    float3 H = normalize(keyDir + V);
                    float a2 = max(rough * rough * rough * rough, 0.0025);
                    float ndh = saturate(dot(N, H));
                    float d = ndh * ndh * (a2 - 1.0) + 1.0;
                    float up = lerp(smoothstep(-0.05, 0.10, _Sc_LookSunDir.y), 1.0, studio);
                    float highlight = min(a2 / (d * d) * 0.25, lerp(6.0, 1.2, studio)) * saturate(dot(N, keyDir) * 4.0) * shadow * up;
                    float3 keyCol = lerp(_Sc_LookSunHue.rgb, float3(1.0, 1.0, 1.0), studio);

                    // Metal gives up its diffuse light only as far as its surroundings give light back: under a black sky it would
                    // turn into a hole.
                    float returned = saturate(dot(env, float3(0.2126, 0.7152, 0.0722)) * 1.5);
                    float3 matt = col;
                    col *= 1.0 - 0.62 * _Metal * returned;
                    col += F * (env * (0.85 * gloss) + keyCol * highlight) * modelLight;
                    // The lamp shines on polish too: a soft patch on the side toward it, for a lamp is wider than the sun.
                    float lampNdh = saturate(dot(N, normalize(here.aim.xyz + V + float3(0.0, 1e-4, 0.0))));
                    float la2 = max(a2, 0.03);
                    float ld = lampNdh * lampNdh * (la2 - 1.0) + 1.0;
                    col += F * lamp * (min(la2 / (ld * ld) * 0.25, 2.0) * saturate(dot(N, here.aim.xyz) * 4.0) * here.aim.w);
                    col = lerp(col, max(col, matt), _Beast); // the shine never takes light from an animal
                    UNITY_BRANCH
                    if (_Hide.w > 0.0)
                    {
                        // Crystal: grains of two texels that flash up one after the other as the animal or the player moves.
                        float3 toEyeHere = float3(dot(V, normalize(UNITY_MATRIX_M._m00_m10_m20)), dot(V, normalize(UNITY_MATRIX_M._m01_m11_m21)),
                                                  dot(V, normalize(UNITY_MATRIX_M._m02_m12_m22)));
                        float glint = BbtsFrostGlint((i.local + part.height * 5.0) * (32.0 / 18.0), toEyeHere, distance(_WorldSpaceCameraPos, i.wp) * 1.6);
                        col += keyCol * (_Hide.w * glint * (0.25 + 0.75 * shadow) * saturate(0.3 + dot(smoothN, keyDir)) * modelLight);
                    }

                    N = bodyN;
                    UNITY_BRANCH
                    if (room > 0.0)
                    {
                        float3 glint = F * keyCol * (highlight * modelLight);
                        col = lerp(col, InRoom(i.wp, N, R, base, F, rough, bend, plain * modelLight, sun * modelLight, col) + glint, room);
                    }
                }

                UNITY_BRANCH
                if (_Eye > 0.0)
                {
                    float3 sunDir = _Sc_LookModel > 0.0 ? normalize(_Sc_LookSunDir.xyz + float3(0.0, 1e-4, 0.0)) : L;
                    float3 had = lit * modelLight + BbtsFigureLamp(lamp, here.aim, N, lit * modelLight);
                    float risen = _Sc_LookModel > 0.0 ? smoothstep(-0.05, 0.10, sunDir.y) : 1.0;
                    col = BbtsEye(_Color.rgb * tex, had, N, V, BbtsEyeLight(sunDir, (0.25 + 0.75 * shadow) * risen * modelLight, here));
                }
                else
                {
                    col += _Color.rgb * tex * BbtsFigureLamp(lamp, here.aim, N, lit * modelLight);
                    #if defined(_SCREEN_SPACE_IRRADIANCE)
                        col += _Color.rgb * tex * BbtsFigureTraced(i.positionCS.xy, plain * modelLight, here.traced * ((1.0 - held) * (1.0 - room)));
                    #endif
                }

                #if defined(BBTS_CABIN_LAMPS)
                    // The field of FigureLight.hlsl knows no parked ship: aboard one the lamps are asked themselves. Whether the hand is aboard
                    // goes by the eye, for a tool may reach into the hull. Furniture with a picture of its room has them in there.
                    UNITY_BRANCH
                    if (_Sc_CabinLamps.x * _Sc_LookModel > 0.5)
                    {
                        float aboard = BbtsCabin(lerp(i.wp, _WorldSpaceCameraPos, held)) * (1.0 - room) * (1.0 - 0.4 * held);
                        UNITY_BRANCH
                        if (aboard > 0.001)
                        {
                            BbtsCabinLit lamps = BbtsCabinLamps(i.wp, normalize(N + float3(0.0, 0.25, 0.0)), i.wp, 1.0);
                            float3 base = _Color.rgb * tex;
                            // Beside the cabin's plain fill a lamp adds less, and least on pale things right under it: they keep their shading.
                            float had = max(dot(lit * modelLight, float3(0.2126, 0.7152, 0.0722)), 0.0);
                            float3 own = base * lamps.direct;
                            float3 light = lamps.direct * (aboard * BbtsCozyLightGain() / (1.0 + 1.2 * had + 0.9 * max(own.r, max(own.g, own.b))));
                            // On polish a soft patch on the side toward them, as from the lamps of the world.
                            float polish = saturate(_Gloss) * _Sc_ModelGloss;
                            float wide = max(pow(1.0 - polish, 4.0), 0.03);
                            float turned = saturate(dot(N, normalize(normalize(lamps.way + float3(0.0, 1e-3, 0.0)) + V)));
                            float spread = turned * turned * (wide - 1.0) + 1.0;
                            float3 mirror = lerp(float3(0.04, 0.04, 0.04), max(saturate(base * 1.35 + 0.08), 0.35), _Metal);
                            col += light * (base + mirror * (polish > 0.001 ? min(wide / (spread * spread) * 0.25, 2.0) : 0.0));
                        }
                    }
                #endif

                // #3229: the headlamps; models carry no gloss channel — a soft dielectric sheen (F0 0.04).
                col += BbtsHeadlamps(i.wp, N, normalize(_WorldSpaceCameraPos - i.wp), _Color.rgb * tex, float3(0.04, 0.04, 0.04), 0.7);

                col += BbtsFxLights(i.wp, N, _Color.rgb * tex);
                col += _Color.rgb * shine * (_Glow * (1.0 - texel.a)); // #2862: a creature's glow pattern, unlit
                col = BbtsApplyHaze(col, i.wp, 1.0); // #2393: a far creature or ship sinks into the haze like the rock behind it
                col += BbtsScanWave(i.wp);
                col = lerp(col, float3(1.6, 1.6, 1.7), saturate(_HitFlash));
                return half4(BbtsValidColour(col), 1);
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
                float _Gloss;
                float _Metal;
                float _Beast;
                float4 _Hide;
                float _Wet;
                float _Eye;
                float _Furred;
                float _Room;
                float4 _PlateTone;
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
                float _Gloss;
                float _Metal;
                float _Beast;
                float4 _Hide;
                float _Wet;
                float _Eye;
                float _Furred;
                float _Room;
                float4 _PlateTone;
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
                float _Gloss;
                float _Metal;
                float _Beast;
                float4 _Hide;
                float _Wet;
                float _Eye;
                float _Furred;
                float _Room;
                float4 _PlateTone;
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
