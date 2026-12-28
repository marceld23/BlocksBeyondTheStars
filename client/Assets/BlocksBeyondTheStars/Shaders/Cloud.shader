// Soft alpha-blended cloud billboard / shell (weather). Used for the surface cloud layer (drifting
// puffs in the sky) and the cloud shell seen over a planet from space. Unlit, tinted by _Color (the
// per-planet cloud colour, darkened in storms), depth-tested so terrain/the planet front occludes it
// but it never writes depth (clouds blend among themselves). Always-included.
//
// Optional directional sun shading (no extra render passes, stays depth-texture-free):
//   _SunShade  0 = flat (legacy: rgb = _Color*tex), 1 = shade by the sun direction.
//   _Bulge     1 = fake a volume normal from the billboard UV (surface puffs); 0 = use the real
//              geometric normal (the orbit cloud shell sphere → a day/night terminator).
//   _CloudSunDir  world-space direction TOWARD the sun (the lit side).
//   _ShadeColor   the colour of the side turned away from the sun (lit side stays _Color); a billow heap's a = how much of
//                 its body has grown (0 = nothing … 1 = all of it), while _Color.a alone makes it see-through.
//   _RimColor     the light that comes through the thin outline of a billow heap (black = none).
// Callers that set none of these (e.g. the atmosphere haze) keep the original flat look.
// DUAL-PIPELINE: URP HLSL SubShader first (SRP-batcher friendly), original Built-in CG below.
Shader "BlocksBeyondTheStars/Cloud"
{
    Properties
    {
        _MainTex ("Cloud", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Color", Color) = (0, 0, 0, 1)
        _RimColor ("Rim Color (billow heap)", Color) = (0, 0, 0, 1)
        _CloudSunDir ("Sun Dir", Vector) = (0, 1, 0, 0)
        _SunShade ("Sun Shade", Float) = 0
        _Bulge ("UV Bulge Normal (billow heap: the height of its flat base)", Float) = 0
        _Billow ("Billow texture", Float) = 0
        _Jelly ("Jelly bell", Float) = 0
        _SkyDepth ("Sky depth (0 = where it stands, 2 = behind all land)", Float) = 0
        [HideInInspector] _Cull ("Cull (0 = both sides, 2 = a planet's cloud shell: the near side only)", Float) = 0
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull [_Cull]
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // Low and Potato take the short version, as the blocks do (DesktopSwitch.hlsl).
            #pragma multi_compile_fragment _ BBTS_PLAIN_BLOCKS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AtmosphereCommon.hlsl" // atmosphere package (#2408): fog weather hides the sky too (#2393)
            #include "LookSurface.hlsl"      // the smooth noise at a cloud's outline
            #include "SkyDepth.hlsl"

            #include "DesktopSwitch.hlsl"
            BBTS_FINE_SWITCH(float, _Sc_ScreenFx);   // 1 on Medium and High: a cloud shades itself and its outline frays
            BBTS_FINE_SWITCH(float4, _Sc_CloudLook); // x = 1 on a desktop client there (AirLook.cs): a calm base, a brighter rim, more air before the far ones; y = 1 on High: small round heads on the broad ones
            float _Sc_ModelLight; // the world's light on models (Sky.Dark.cs; 0 = unset, read as 1)

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _ShadeColor;
                half4 _RimColor;
                float4 _CloudSunDir;
                float _SunShade;
                float _Bulge;
                float _Billow; // from 1 = the texture holds a billow heap (Clouds.Heap.cs: rg = normal, b = how far it stands out, a = the distance to its outline); the rest is the cloud's own seed
                float _Jelly;  // 1 = the see-through bell of a medusa
                float _SkyDepth; // 2 = the deck over a landscape: behind every hill the far view shows (SkyDepth.hlsl)
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wN : TEXCOORD1;
                float3 wR : TEXCOORD2;
                float3 wU : TEXCOORD3;
                float3 wp : TEXCOORD4;
                float3 os : TEXCOORD5;
                float shape : TEXCOORD6; // the card's height over its width
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = BbtsSkyDepth(TransformObjectToHClip(v.positionOS.xyz), o.wp, _WorldSpaceCameraPos, _SkyDepth);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wN = TransformObjectToWorldNormal(v.normalOS);
                o.wR = normalize(mul((float3x3)UNITY_MATRIX_M, float3(1, 0, 0)));
                o.wU = normalize(mul((float3x3)UNITY_MATRIX_M, float3(0, 1, 0)));
                o.os = v.positionOS.xyz;
                o.shape = length(mul((float3x3)UNITY_MATRIX_M, float3(0, 1, 0))) / max(length(mul((float3x3)UNITY_MATRIX_M, float3(1, 0, 0))), 1e-3);
                return o;
            }

            #define HEAP_DEEP 0.8  // the texture's b from 0 to 1, in card heights (Clouds.Heap.cs)
            #define HEAP_EDGE 0.08 // its a: the distance to the outline at 0 and at 1

            // How much sun reaches a point of a billow heap: a short march over the heap's own surface toward the sun, so one
            // head throws a soft shadow on the next and the far side of the cloud sinks into shade.
            float HeapSun(float2 uv, float height, float3 sunCard)
            {
                float blocked = 0.0;
                [unroll] for (int k = 1; k <= 4; k++)
                {
                    float r = 0.028 * k * sqrt((float)k);
                    float over = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv + sunCard.xy * r, 1.5).b;
                    blocked += saturate((over - height - sunCard.z * r / HEAP_DEEP) * 6.0) * (1.0 - 0.18 * k);
                }

                return exp(-0.8 * blocked);
            }

            // Small round heads on the broad ones: irregular cells of `q` (card heights), every one a cap that turns away from its own middle.
            // Returns the lean of the surface there; its length is 0 in the middle of a head and largest in the crease between two.
            float2 HeapHeads(float2 q)
            {
                const float2x2 turned = float2x2(0.86, -0.51, 0.51, 0.86); // no row of cells lies level
                float2 p = mul(turned, q) * 8.0;
                float2 c = floor(p);
                float3 sum = float3(0.0, 0.0, 1e-4);
                [unroll] for (int y = -1; y <= 1; y++)
                {
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 at = c + float2(x, y);
                        float h = BbtsHash2(at + float2(3.7, 9.2));
                        float2 off = p - at - 0.02 - 0.96 * float2(h, frac(h * 57.31));
                        float w = exp(-8.0 * dot(off, off));
                        sum += float3(off * w, w);
                    }
                }

                return mul(sum.xy / sum.z, turned);
            }

            // A billow cloud: a solid heap of heads. Its core hides the sky, only the outline is soft. Light falls on it in two sizes:
            // the cloud as a whole turns one side to the sun, and every head on it a little of its own, so it reads as one big soft
            // body and not as a pile of balls. The side toward the sun takes _Color, the far side and the flat base _ShadeColor;
            // where the outline is thin the light comes through it (_RimColor): by day in a soft band along the whole sunward edge,
            // wherever the sun stands, and all around when it stands behind the cloud.
            half4 BillowCloud(Varyings i, half4 t)
            {
                float grown = saturate(_ShadeColor.a);
                float3 toEye = normalize(_WorldSpaceCameraPos - i.wp);
                float3 L = normalize(_CloudSunDir.xyz);
                float3 sunCard = float3(dot(L, i.wR), dot(L, i.wU), dot(L, toEye));
                float up = saturate((i.uv.y - _Bulge) / (0.78 - 1.5 * _Bulge)); // 0 at the base, 1 at the crown: the banks lie higher in their card and stay lower
                float2 tn = t.rg * 2.0 - 1.0;
                float2 whole = float2((i.uv.x - 0.5) * 1.5, (up - 0.35) * 1.1);
                float inside = (t.a * 2.0 - 1.0) * HEAP_EDGE - (1.0 - grown) * 0.05; // to the outline, in card heights
                float sun = 1.0, open = 1.0, ruffle = 0.0;
                float fine = _Sc_ScreenFx > 0.5 ? _Sc_CloudLook.x : 0.0;
                float calm = lerp(1.0, smoothstep(0.02, 0.24, up), fine); // 0 at the flat base: there the small forms ran down into vertical streaks
                if (_Sc_ScreenFx > 0.5)
                {
                    // Vapour: slow noise in three sizes moves the outline in and out and ruffles the light on the heads.
                    float2 q = float2(i.uv.x / max(i.shape, 0.05), i.uv.y) + (_Billow - 1.0) * float2(7.3, 4.1);
                    float drift = _Time.y * 0.008;
                    float n1 = BbtsNoise2(q * 9.0 + drift).x - 0.5;
                    float n2 = BbtsNoise2(q * 24.0 - drift * 2.0).x - 0.5;
                    float n3 = BbtsNoise2(q * 60.0 + drift * 3.0).x - 0.5;
                    inside += n1 * lerp(0.034, 0.014, calm) + (n2 * 0.012 + n3 * 0.007) * lerp(0.60, 1.0, calm); // the base is flat, but no knife cut it
                    ruffle = (n1 * 0.10 + n2 * 0.12) * calm;

                    // The mean of the heap around this point (a coarse mip): its slope is the cloud's own shape, and what lies
                    // below it is a fold that little sky reaches.
                    float4 around = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv, 4.5);
                    whole = lerp(whole, around.rg * 2.0 - 1.0, 0.5);
                    open = smoothstep(-0.13, 0.05, t.b - around.b);
                    sun = HeapSun(i.uv, t.b, float3(sunCard.x * i.shape, sunCard.yz));
                    if (fine > 0.0 && _Sc_CloudLook.y > 0.0)
                    {
                        // The balls a heap is built of are as wide as a hill, and one smooth ball in full light is a flat pale patch:
                        // smaller heads swell on it, more in some places than in others. They turn the light only; the outline stays.
                        float2 lump = HeapHeads(q) * (calm * lerp(0.35, 1.0, smoothstep(-0.20, 0.25, n1)));
                        tn += lump;
                        tn /= max(1.0, length(tn));
                        float crease = smoothstep(0.10, 0.42, dot(lump, lump));
                        open *= 1.0 - 0.55 * crease;
                        sun *= 1.0 - 0.16 * crease;
                    }

                    // The flat base lies in one even shade: a shadow marched along it, and folds seen edge-on, only drew it into streaks.
                    open = lerp(1.0, open, calm);
                    sun = lerp(0.72, sun, calm);
                }

                float byDay = saturate(_Sc_LookDay.x);
                float deep = max(inside, 0.0);
                float thin = saturate(1.0 - deep / HEAP_EDGE); // 1 at the outline, 0 where the distance ends

                float2 lean = lerp(whole, tn, lerp(0.25 * calm, 0.62, smoothstep(0.0, 0.5, up)));
                float facing = dot(float3(lean, sqrt(saturate(1.0 - dot(lean, lean)))), sunCard) + ruffle;
                float light = smoothstep(-0.30, 0.95 + 0.28 * fine, facing) * (0.30 + 0.70 * sun) * (0.12 + 0.88 * smoothstep(0.0, 0.85, up));
                light *= 1.0 - 0.16 * byDay * (1.0 - thin * thin * (3.0 - 2.0 * thin)); // the body lies a little deeper than its edges

                // Light that goes deeper into a cloud loses its blue first and its red last: between the lit side and the shade
                // lies a warm band in the light's own hue. A straight mix of a yellow light and a blue shade would pass through green.
                float3 hue = _Color.rgb / max(max(_Color.r, max(_Color.g, _Color.b)), 1e-3);
                float3 lit = exp(log(max(light, 1e-3)) * (1.05 + 0.9 * (1.0 - hue)));
                float3 body = _ShadeColor.rgb * ((0.74 + 0.34 * up + 0.24 * tn.y * calm) * (1.0 - 0.30 * (1.0 - open) * smoothstep(0.0, 0.3, up)));
                // Ground, sea and the low sky throw light back at the underside, by day more than at dusk: it is the paler part of the shade and
                // no dark lid.
                float under = fine * (1.0 - smoothstep(0.0, 0.50, up)) * lerp(0.35, 1.0, byDay);
                body *= 1.0 + 0.55 * under;
                float3 rgb = lerp(body, _Color.rgb, lit);

                // The silver lining, and the glow of a cloud that stands before the sun. By day a band two to three times as wide
                // carries most of the lining and fades softly into the body; a head in full sun is bright already and takes little of it,
                // or the whole edge would burn out to one flat patch.
                float toward = saturate(0.5 + 0.6 * dot(lerp(whole, tn, 0.7 * calm), sunCard.xy));
                float through = saturate(-sunCard.z);
                through *= through;
                float rim = exp(-deep / 0.018) * toward * toward * lerp(0.95 + 2.6 * through, 0.45 + 1.7 * through, byDay)
                    + 0.60 * through * exp(-deep / 0.07) * toward;
                rim += byDay * thin * sqrt(thin) * smoothstep(0.45, 0.98, toward) * (1.15 + 0.8 * through) * (1.0 - 0.7 * light);
                rim *= lerp(1.0, 1.35 * max(calm, 0.5 * through), fine); // the lining follows the heads; the base has one only before the sun
                rgb += _RimColor.rgb * (rim);

                if (_Sc_Fog.w > 0.5)
                {
                    // Air lies between the eye and a cloud too, more of it the lower it stands: a far bank leans to the sky's colour
                    // behind it instead of standing in front of it as a dark shape.
                    float low = 1.0 - smoothstep(0.02, 0.38, -toEye.y);
                    // The night sky's own faint veil lies before it too, or a cloud would stand there as a hole in the sky.
                    float3 veil = BbtsNightGlow(-toEye);
                    float3 air = (_Sc_ScreenFx > 0.5
                        ? BbtsMirrorSky(-toEye, _Sc_FogSky.rgb) + BbtsHorizonBand(-toEye, _Sc_FogSky.rgb, _Sc_LookSunHue.rgb * _Sc_LookSunHue.a)
                        : _Sc_FogSky.rgb) + veil;
                    float away = saturate((distance(i.wp, _WorldSpaceCameraPos) - 170.0) / 130.0) * fine; // a bank behind another one is paler than it
                    rgb = lerp(rgb + veil * 0.55, air, saturate(0.05 + 0.30 * low * low + 0.16 * away * (0.4 + 0.6 * low) + 0.16 * under));
                }

                float soft = 0.005 + lerp(0.020, 0.030, fine) * (1.0 - smoothstep(0.0, 0.25, up)); // the base dissolves further than the crown
                float cover = smoothstep(-soft, soft, inside) * smoothstep(0.0, 0.3, grown);
                cover *= _SkyDepth > 1.5 ? smoothstep(-0.004, 0.075, -toEye.y) : 1.0; // no base ends in a cut at the horizon
                return half4(rgb, cover * smoothstep(0.0, 0.85, _Color.a) * (1.0 - BbtsSkyObjectHaze()));
            }

            // A medusa's bell: nearly clear where one looks straight through it, dense and glowing where it curves away,
            // with ribs running down from its crown. The sun behind it lights it up; in the dark it shines faintly.
            half4 JellyBell(Varyings i)
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float edge = 1.0 - abs(dot(normalize(i.wN), V));
                float ribs = pow(abs(cos(atan2(i.os.z, i.os.x) * 6.0)), 10.0) * smoothstep(0.5, 0.1, i.os.y) * smoothstep(-0.5, -0.1, i.os.y);
                float skirt = smoothstep(0.1, -0.45, i.os.y);
                float day = max(_Sc_ModelLight > 0.0 ? _Sc_ModelLight : 1.0, 0.3);
                float through = pow(saturate(dot(-V, normalize(_Sc_LookSunDir.xyz + float3(0.0, 1e-4, 0.0)))), 3.0);
                float3 hue = _Color.rgb;
                float3 rgb = hue * (day * (0.55 + 0.8 * through));
                rgb += hue * (1.5 * edge * edge * edge + 0.55 * ribs + 0.5 * skirt * edge) * (0.55 + 0.45 * day);
                float3 N = normalize(i.wN);
                N = dot(N, V) < 0.0 ? -N : N;
                float shine = pow(saturate(dot(N, normalize(normalize(_Sc_LookSunDir.xyz + float3(0.0, 1e-4, 0.0)) + V))), 60.0) * day; // the sun on its wet skin
                rgb += lerp(hue, float3(1.0, 1.0, 1.0), 0.5) * (0.9 * shine);
                float a = saturate(0.13 + 0.72 * edge * edge + 0.22 * ribs + 0.16 * skirt + 0.6 * shine);
                return half4(BbtsApplyHaze(rgb, i.wp, 1.0), a);
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Jelly > 0.5)
                {
                    return JellyBell(i);
                }

                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                if (_Billow > 0.5)
                {
                    return BillowCloud(i, t);
                }

                half3 rgb = _Color.rgb;
                if (_SunShade > 0.5)
                {
                    float3 nrm;
                    if (_Bulge > 0.5)
                    {
                        // Fake a rounded volume so each puff has a lit and a shadowed side.
                        float2 p = i.uv * 2.0 - 1.0;
                        float bulge = saturate(1.0 - length(p));
                        nrm = normalize(i.wR * p.x + i.wU * p.y + normalize(i.wN) * max(bulge, 0.15));
                    }
                    else
                    {
                        nrm = normalize(i.wN);
                    }

                    // A puff is lit all through; a planet's cloud shell has a day and a night side, and seen edge-on it is no wall.
                    float facing = dot(nrm, normalize(_CloudSunDir.xyz));
                    half ndl = _Bulge > 0.5 ? saturate(facing * 0.5 + 0.5) : smoothstep(-0.25, 0.75, facing);
                    rgb = lerp(_ShadeColor.rgb, _Color.rgb, ndl);
                    t.a *= _Bulge > 0.5 ? 1.0 : smoothstep(0.05, 0.30, abs(dot(nrm, normalize(_WorldSpaceCameraPos - i.wp))));
                }

                // A pea-souper or a sandstorm hides the clouds with the rest of the sky (the far distance term alone
                // would swallow them on every clear day — they sit well beyond the chunk ring).
                return half4(rgb * t.rgb, t.a * _Color.a * (1.0 - BbtsSkyObjectHaze()));
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP (original, unchanged blend; sun shading added) ----------------
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull [_Cull]
        ZWrite Off
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _ShadeColor;
            float4 _CloudSunDir;
            float _SunShade;
            float _Bulge;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wN : TEXCOORD1;
                float3 wR : TEXCOORD2;
                float3 wU : TEXCOORD3;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wN = UnityObjectToWorldNormal(v.normal);
                o.wR = normalize(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                o.wU = normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 1, 0)));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                fixed3 rgb = _Color.rgb;
                if (_SunShade > 0.5)
                {
                    float3 nrm;
                    if (_Bulge > 0.5)
                    {
                        float2 p = i.uv * 2.0 - 1.0;
                        float bulge = saturate(1.0 - length(p));
                        nrm = normalize(i.wR * p.x + i.wU * p.y + normalize(i.wN) * max(bulge, 0.15));
                    }
                    else
                    {
                        nrm = normalize(i.wN);
                    }

                    fixed ndl = saturate(dot(nrm, normalize(_CloudSunDir.xyz)) * 0.5 + 0.5);
                    rgb = lerp(_ShadeColor.rgb, _Color.rgb, ndl);
                }

                return fixed4(rgb * t.rgb, t.a * _Color.a);
            }
            ENDCG
        }
    }
}
