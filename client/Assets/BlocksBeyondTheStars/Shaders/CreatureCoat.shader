// A creature's fur and feathers as geometry (CoatForms / CreatureBuilder.Coat3d). A coat mesh hangs under a
// body part; this shader gives every blade the colour of the animal's own coat under its root (the part's texture and
// colour, so patterns, the mood tint and the glow reach the fur), lights it like the body (LitColor's light, copied),
// lets the blades trail the movement and flutter in the wind, shrinks the short felt away at the end of its range and
// folds a wing's flight feathers along the arm.
//
// Drawn right after the opaques (queue 2501) with no depth-only pass: the coat stays out of the depth the ambient
// occlusion reads (fine blades flicker there, as the grass carpet did) and takes the occlusion of the body beneath.
// It casts no shadow — the body does.
Shader "BlocksBeyondTheStars/CreatureCoat"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Texture", 2D) = "white" {}
        _Floor ("Ambient floor", Range(0, 1)) = 0.62
        _Fill ("Fill light", Range(0, 1)) = 0.3
        _Glow ("Glow (alpha 0 texels)", Range(0, 4)) = 0
        _CoatAccent ("Accent colour (feather tips)", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest+51" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "IndirectLight.hlsl"
            #include "FxCommon.hlsl"
            #include "AtmosphereCommon.hlsl"
            #include "FigureLight.hlsl"
            #include "CreatureLight.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            // Per renderer (MaterialPropertyBlock, CoatMotion): outside UnityPerMaterial like LitColor's _HitFlash.
            float _HitFlash;
            float4 _CoatUv;     // xy = the animal's coat placement shift, z = 1 mirrors u, w = 1: fur on a body box (its mesh fills the part's unit cube)
            float4 _CoatMotion; // xyz = how far a blade's tip leans (in blade lengths, world space), w = the wing's fold 0..1

            float _Sc_ModelLight;
            float4 _Sc_CoatSky;    // CreatureShade.cs: the plain light on an animal from above (luminance 1), a = 1 in the world
            float4 _Sc_CoatGround; // ... and from below

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Floor;
                float _Fill;
                float _Glow;
                float4 _CoatAccent;
            CBUFFER_END

            #include "Headlamp.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;     // r = brightness / 1.25, g = accent weight, b = dark weight, a = bend (0 root … tip)
                float4 coat : TEXCOORD0;  // xy = the coat's texture coordinate under the root, z = phase, w over 0.5: felt (fades with range); w * bend = the height on it
                float4 root : TEXCOORD1;  // xyz = the blade's root (object space), w = a feather's fold angle
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 wn : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 wp : TEXCOORD2;
                float4 tone : TEXCOORD3;
                float3 shadowAt : TEXCOORD4; // the root, a little off the skin: the whole blade takes one shadow value
                float back : TEXCOORD5; // where the root sits on its body part: -1 the lower, 1 the upper end
                float4 lamp : TEXCOORD6; // the light of its place, asked at the root: rgb = lamps, a = share of the models' light
                float4 aim : TEXCOORD7;  // xyz = the way to the lamps, w = how much there is one
                float traced : TEXCOORD8; // how much of the traced light it may take
                float4 place : TEXCOORD9; // at the root: x = the shade of a joint (BbtsContact), y = how open the sky is here (BbtsBeastOpen), z = 1: known where on the animal, 2: ... and its fur has depth; w = the height on the hair
            };

            // LitColor's PartHeight: where a point sits between the lower (-1) and the upper end (1) of the unit cube its
            // transform scales; upright, thin parts fade to 0.
            float PartHeight(float3 wp)
            {
                float4x4 m = UNITY_MATRIX_M;
                float3 reach = 0.5 * float3(dot(abs(m._m00_m01_m02), float3(1, 1, 1)), dot(abs(m._m10_m11_m12), float3(1, 1, 1)),
                                            dot(abs(m._m20_m21_m22), float3(1, 1, 1)));
                float broad = saturate(min(reach.x, reach.z) / max(reach.y, 1e-3) * 1.6 - 0.5);
                return clamp((wp.y - m._m13) / max(reach.y, 1e-3), -1.0, 1.0) * broad;
            }

            // LitColor's CoatShade: how much more of the light around it an animal takes. The hue of the shade can
            // swallow the colour of its coat (a fox in a blue shade): what the coat gives back under the plain light of the same
            // sky (CreatureShade.cs) is the least it gives back here.
            float CoatShade(float3 coat, float3 ambHue, float up)
            {
                const float3 eye = float3(0.2126, 0.7152, 0.0722);
                float plain = dot(coat * lerp(_Sc_CoatGround.rgb, _Sc_CoatSky.rgb, up), eye);
                return lerp(1.0, clamp(plain / max(dot(coat * ambHue, eye), 1e-4), 1.0, 3.0), saturate(_Sc_CoatSky.a));
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 rel = v.positionOS.xyz - v.root.xyz;
                float3 n = v.normal;
                float fold = v.root.w * _CoatMotion.w;
                if (abs(fold) > 1e-4)
                {
                    // Unity's turn about Y: a flight feather lays itself along the arm as the wing folds.
                    float s, c;
                    sincos(fold, s, c);
                    rel = float3(rel.x * c + rel.z * s, rel.y, -rel.x * s + rel.z * c);
                    n = float3(n.x * c + n.z * s, n.y, -n.x * s + n.z * c);
                }

                float3 rootW = TransformObjectToWorld(v.root.xyz);
                float3 relW = mul((float3x3)UNITY_MATRIX_M, rel);
                if (v.coat.w > 0.5)
                {
                    float d = distance(rootW, _WorldSpaceCameraPos);
                    relW *= saturate((_Sc_LookCoat.x - d) / max(_Sc_LookCoat.y, 0.1));
                }

                // The tip trails the part's movement and trembles in the wind; the root stays on the skin.
                float3 lean = _CoatMotion.xyz;
                if (_Sc_Wind.w > 0.5)
                {
                    float wind = length(_Sc_Wind.xz);
                    float2 dir = wind > 0.01 ? _Sc_Wind.xz / wind : float2(0.7071, 0.7071);
                    float phase = v.coat.z * 6.2832 + rootW.x * 1.7 + rootW.z * 2.3;
                    float t = _Sc_Wind.y;
                    float wave = sin(t * 2.3 + phase) * 0.6 + sin(t * 3.7 + phase * 1.3) * 0.4;
                    lean += float3(dir.x, 0.15, dir.y) * (wave * 0.14 * (0.35 + 0.65 * saturate(wind)));
                }

                float3 wp = rootW + relW + lean * (v.color.a * length(relW));
                float3 wn = TransformObjectToWorldNormal(n);
                o.positionCS = TransformWorldToHClip(wp);
                o.wn = wn;
                float2 uv = v.coat.xy;
                uv.x = lerp(uv.x, -uv.x, saturate(_CoatUv.z));
                o.uv = TRANSFORM_TEX(uv + _CoatUv.xy, _MainTex);
                o.wp = wp;
                o.tone = v.color;
                o.shadowAt = rootW + wn * 0.03;
                BbtsPart part = BbtsPartOf(unity_RendererUserValue); // the part's own, handed on to what grows on it
                float3 size = BbtsPartSize();
                o.back = part.known > 0.0 ? BbtsBodyHeight(part, rootW.y) : _CoatUv.w > 0.5 ? PartHeight(rootW) : 0.0;
                BbtsFigure here = BbtsFigureAt(rootW + wn * 0.2, saturate(_Sc_CoatSky.a)); // where LitColor asks for the skin below
                o.lamp = float4(here.lamp, here.model);
                o.aim = here.aim;
                o.traced = here.traced;
                o.place = float4(BbtsContact(part, v.root.xyz * size, size), BbtsBeastOpen(here, rootW), part.known + part.furred, saturate(v.color.a * max(v.coat.w, 1.0)));
                return o;
            }

            #if defined(_SCREEN_SPACE_IRRADIANCE)
            // The screen pixel of the blade's root. The traced light is computed for the skin (the coat has no depth), and a blade
            // that stands out over the outline would otherwise take the light of the ground behind the animal.
            float2 RootPixel(float3 root)
            {
                float4 at = TransformWorldToHClip(root);
                float2 size = _ScaledScreenParams.xy;
                #if UNITY_UV_STARTS_AT_TOP
                    at.y = -at.y;
                #endif
                return clamp((at.xy / max(at.w, 1e-3) * 0.5 + 0.5) * size, 0.5, size - 0.5);
            }
            #endif

            half4 frag(Varyings i) : SV_Target
            {
                float3 toEye = normalize(_WorldSpaceCameraPos - i.wp);
                float3 N = normalize(i.wn);
                if (dot(N, toEye) < 0.0)
                {
                    N = -N; // a feather seen from below, a blade peeking over the body's edge
                }

                // LitColor's light, term by term, so the coat is lit like the part it grows on.
                float3 L = normalize(float3(0.4, 0.7, -0.55));
                float ndl = saturate(dot(N, L));
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.shadowAt)) * BbtsCloudShade(i.wp);
                float fill = saturate(dot(N, normalize(float3(-0.55, 0.25, 0.5)))) * _Fill;
                // The coat three mip levels down: a blade takes the coat's colour and pattern, not the hide tile's fine grain
                // (drawn strands on a tile turn into a salt-and-pepper noise when every blade picks one texel of them).
                float4 texel = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv, 3.0);

                // The slots: the coat under the root, the accent (a feather's tip or band), the dark keel.
                float3 albedo = _Color.rgb * texel.rgb;
                float grain = dot(texel.rgb, float3(0.299, 0.587, 0.114));
                albedo = lerp(albedo, _CoatAccent.rgb * (0.55 + 0.45 * grain), saturate(i.tone.g));
                float3 depth = BbtsFurDepth(albedo, i.place.w, saturate(i.place.z - 1.0)); // dark and rich between the hairs, light at the tips
                albedo *= (1.0 - 0.45 * saturate(i.tone.b)) * (i.tone.r * 1.25);
                float3 shine = albedo; // the glow pattern comes from the hair itself and knows no shade
                albedo *= depth;

                float modelLight = (_Sc_ModelLight > 0.0 ? _Sc_ModelLight : 1.0) * i.lamp.a;
                float beastDay = BbtsBeastDay(modelLight);
                float3 lit = float3(1.0, 1.0, 1.0) * (_Floor + (1.1 - _Floor) * ndl * shadow + fill);
                float3 sheen = float3(0.0, 0.0, 0.0);
                float3 plain = float3(0.0, 0.0, 0.0); // the light from all around
                if (_Sc_LookModel > 0.0)
                {
                    float3 sunDir = normalize(_Sc_LookSunDir.xyz + float3(0.0, 1e-4, 0.0));
                    float wrap = 0.35 * _Sc_LookStyle.w;
                    float sunNdl = saturate((dot(N, sunDir) + wrap) / (1.0 + wrap));
                    float fromAbove = saturate(N.y * 0.5 + 0.5);
                    float3 ambHue = lerp(_Sc_AmbGround.rgb, _Sc_AmbSky.rgb, fromAbove) / max(_Sc_LookSunHue.a, 1e-3);
                    ambHue *= CoatShade(albedo, ambHue, fromAbove);
                    float back = 0.20 * i.back * (1.0 - saturate(-N.y));
                    float3 body = float3(back, 1.0, 1.0);
                    if (i.place.z > 0.5)
                    {
                        body = BbtsWholeBody(i.back, i.place.x, N, beastDay);
                        back = body.x;
                    }

                    float pale = BbtsPaleCoat(albedo, beastDay);
                    plain = ambHue * ((_Floor + 0.5 * _Fill) * body.y);
                    float3 sun = _Sc_LookSunHue.rgb * (BbtsBeastSun(1.1 - _Floor, beastDay, i.place.y) * BbtsSunFacing(sunNdl) * shadow * (1.0 + min(back, 0.0)));
                    float3 labLit = plain + sun * (body.z * pale);
                    float towardSun = saturate(dot(-toEye, sunDir));
                    float rim = pow(1.0 - saturate(dot(N, toEye)), 3.0) * (0.35 + 0.65 * (towardSun * 0.5 + 0.5));
                    float outline = pow(1.0 - saturate(dot(N, toEye)), 2.5);
                    labLit += _Sc_LookSunHue.rgb * (_Sc_Look3.w * 1.9 * rim * BbtsBeastRim(0.4 + 0.6 * shadow, N, sunDir, shadow, beastDay) * pale);
                    labLit += BbtsOutlineLight(ambHue, albedo) * (0.45 * _Sc_Look3.w * outline * saturate(0.6 - sunNdl));
                    labLit *= 1.0 + max(back, 0.0);
                    sheen = BbtsOwnSheen(ambHue * (0.10 * _Sc_Look3.w * outline * i.tone.a), albedo, 0.0);
                    // Thin tips let the low sun through: the bright fringe of a coat seen against the light.
                    labLit += _Sc_LookSunHue.rgb * (pow(towardSun, 3.0) * 0.5 * i.tone.a * shadow);
                    if (_CoatUv.w < 0.5)
                    {
                        sheen += BbtsShineThrough(albedo, N, sunDir, shadow, beastDay); // a wing's and a tail's feathers against the sun
                    }

                    lit = lerp(lit, labLit, saturate(_Sc_LookModel));
                }

                float3 col = (albedo * lit + sheen) * modelLight;
                float4 aim = float4(i.aim.xyz / max(length(i.aim.xyz), 1e-4), i.aim.w);
                col += albedo * BbtsFigureLamp(i.lamp.rgb, aim, N, lit * modelLight);
                #if defined(_SCREEN_SPACE_IRRADIANCE)
                    col += albedo * BbtsFigureTraced(RootPixel(i.shadowAt), plain * modelLight, i.traced);
                #endif
                col += BbtsHeadlamps(i.wp, N, toEye, albedo, float3(0.04, 0.04, 0.04), 0.7);
                col += BbtsFxLights(i.wp, N, albedo);
                col += shine * (_Glow * (1.0 - texel.a));
                col = BbtsApplyHaze(col, i.wp, 1.0);
                col += BbtsScanWave(i.wp);
                col = lerp(col, float3(1.6, 1.6, 1.7), saturate(_HitFlash));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
