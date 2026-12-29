// The bank of clouds a ship flies through between space and a planet (#4793, EntryCloudBank.cs): one static mesh round the eye.
// Its soft cards stand in a box that repeats, so the drift alone moves them; behind them a sphere closes the view and turns to
// wisps as the bank thins. Before the ship the cards are only thin wisps, so it sinks into the bank and is never lost in it.
// Everything that changes comes as a global. Positions: a card's place in the box (0..1), or the
// sphere's direction. uv0 = (corner x, corner y, radius in blocks, 1 = sphere), uv1 = (cos and sin of the card's own turn, its
// place in the noise). Unlit, alpha-blended, no depth write, both sides. URP only, no keywords, no depth texture: one small
// program for WebGL 2. Always included (built in code via Shader.Find).
Shader "BlocksBeyondTheStars/EntryCloud"
{
    Properties
    {
        _MainTex ("Noise (R coarse, G fine; tileable)", 2D) = "gray" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+400" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _Sc_EntryCloud;  // x = density 0..1, y = radius of the sphere (blocks), z = 0 clouds, 1 dust, 2 haze, w = slow phase 0..1
            float4 _Sc_EntryDrift;  // xyz = how far the bank has moved, in boxes (0..1), w = how deep under the eye the sphere ends (blocks)
            float4 _Sc_EntryShip;   // xyz = from the eye to the middle of the ship, w = from there to its farthest corner (blocks)
            float4 _Sc_EntryBright; // the lit side (linear)
            float4 _Sc_EntryShade;  // the side away from the sun (linear)
            float4 _Sc_SunDir;      // toward the sun

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
            CBUFFER_END

            static const float3 Box = float3(90.0, 60.0, 90.0); // blocks

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
                float4 turn : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 noise : TEXCOORD0;  // both octaves
                float4 card : TEXCOORD1;   // corner -1..1, fade, 1 = sphere
                float3 dir : TEXCOORD2;    // from the eye
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float sphere = step(0.5, v.uv.w);
                float3 dir;
                float2 noiseUv;
                float fade = 1.0;
                if (sphere > 0.5)
                {
                    dir = v.positionOS.xyz * _Sc_EntryCloud.y;
                    dir *= min(1.0, _Sc_EntryDrift.w / max(-dir.y, 0.01)); // flat below, before the ground
                    noiseUv = v.positionOS.xz / (1.0 + abs(v.positionOS.y)) * 1.5; // both halves meet at the horizon
                }
                else
                {
                    float3 cell = frac(v.positionOS.xyz + _Sc_EntryDrift.xyz) - 0.5;
                    float3 centre = cell * Box;
                    float away = max(length(centre), 0.01);
                    float3 to = centre / away;
                    float3 right = cross(float3(0.0, 1.0, 0.0), to) + float3(1e-3, 0.0, 0.0);
                    right = normalize(right);
                    float3 up = cross(to, right);
                    float2 corner = float2(v.uv.x * v.turn.x - v.uv.y * v.turn.y, v.uv.x * v.turn.y + v.uv.y * v.turn.x) * v.uv.z;
                    dir = centre + right * corner.x + up * corner.y;

                    // A card comes and goes at the walls of the box, and never stands right before the eye.
                    float3 rim = abs(cell) * 2.0;
                    fade = saturate((1.0 - max(rim.x, max(rim.y, rim.z))) / 0.3) * smoothstep(1.0, 6.0, away);
                    noiseUv = v.uv.xy * 0.35 + v.turn.zw;
                }

                o.positionCS = TransformWorldToHClip(_WorldSpaceCameraPos + dir);
                o.noise = float4(noiseUv + _Sc_EntryCloud.ww, noiseUv.yx * 2.0 - _Sc_EntryCloud.ww); // whole steps of the phase: no jump at its end
                o.card = float4(v.uv.xy, fade, sphere);
                o.dir = dir;
                return o;
            }

            // How much of a cloud at this place is left: before the ship, and in it, a quarter; past its outline and behind it all.
            float ShownBeforeShip(float3 dir)
            {
                float hull = max(_Sc_EntryShip.w, 0.01);
                float away = length(dir);
                float3 ray = dir / max(away, 0.01);
                float along = dot(ray, _Sc_EntryShip.xyz);
                float beside = length(_Sc_EntryShip.xyz - ray * max(along, 0.0));
                float before = 1.0 - smoothstep(0.0, hull, away - length(_Sc_EntryShip.xyz));
                return 1.0 - 0.75 * before * (1.0 - smoothstep(0.7, 1.4, beside / hull));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float n = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.noise.xy).r * 0.65
                    + SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.noise.zw).g * 0.35;
                float density = saturate(_Sc_EntryCloud.x);
                float flat01 = saturate(_Sc_EntryCloud.z); // dust and haze have softer rims than a cloud

                float body = saturate(1.0 - dot(i.card.xy, i.card.xy));
                float card = saturate(body * (0.6 + 0.9 * n) - (1.0 - n) * lerp(0.35, 0.15, flat01));
                card = card * card * (3.0 - 2.0 * card) * i.card.z * density * lerp(0.85, 0.5, saturate(_Sc_EntryCloud.z - 1.0)) * ShownBeforeShip(i.dir);

                // Closed at 1, gone at 0; between them the thin places of the noise open first.
                float veil = saturate(density * 1.5 - (1.0 - n) * (1.0 - density));

                float3 dir = normalize(i.dir);
                float3 sun = normalize(_Sc_SunDir.xyz + float3(0.0, 1e-4, 0.0));
                float light = saturate(0.35 + 0.2 * dot(dir, sun) + 0.2 * dir.y + (n - 0.5) * lerp(0.9, 0.5, flat01));
                float3 col = lerp(_Sc_EntryShade.rgb, _Sc_EntryBright.rgb, light);
                return half4(col, i.card.w > 0.5 ? veil : card);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
