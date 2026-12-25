// Fog banks in the air (#3273): the soft mist cards MistCards.cs writes into one dynamic mesh (world-space vertices, far to
// near). Each card is a camera-facing quad; its shape is drawn here, not baked: a soft ellipse whose rim the tileable noise
// (MistNoiseTexture: R coarse, G fine) bites into, so every card has its own ragged outline and slowly evolving billows
// (the C# side drifts each card's two noise offsets — wrapped at one tile, seamless because the noise repeats and the fine
// octave is sampled at an integer multiple). Per pixel the card fades out within a few metres of the camera
// (MistCardRules.PixelNearFade), never "in your face"; from Medium it fades softly into the ground behind it (soft
// particles, _Sc_ScreenFx × _Sc_SoftParticles like ParticleAlpha); it sinks into the shared haze like every world shader.
// The colour is the height fog's own lit mist colour from the shared include (BbtsHazeMix: _Sc_MistColor, or the haze
// colour on a world without one), so a card is exactly the mist the surfaces behind it sink into.
// Streams: uv0 = (corner u, corner v, noise tiles across the card, -), uv1 = (octave 1 offset xy, octave 2 offset xy),
// colour = (a tint multiplier, white by default; the card's alpha). Unlit, alpha-blended, no depth write, both sides. URP
// only (the shipping pipeline); always-included (built in code via Shader.Find).
Shader "BlocksBeyondTheStars/MistCard"
{
    Properties
    {
        _MainTex ("Noise (R coarse, G fine; tileable)", 2D) = "gray" {}
        _Params ("x = near fade start (m), y = near fade length (m), z = soft-particle depth (m), w = rim bite", Vector) = (2, 8, 2, 0.9)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl" // soft particles
            #include "AtmosphereCommon.hlsl" // the shared haze (#2408): far banks sink into the distance like the land

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            #include "DesktopSwitch.hlsl"
            BBTS_DESKTOP_SWITCH(float, _Sc_ScreenFx);      // 1 when the depth texture exists (Medium+)
            BBTS_DESKTOP_SWITCH(float, _Sc_SoftParticles); // the player's switch (0/1)
            float _Sc_MistFloor;     // the world Y of the low ground and the water the banks stand on (Sky.Mist.cs)

            // SRP Batcher (#573): per-material properties in UnityPerMaterial (the texture handle stays outside).
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Params;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
                float4 offsets : TEXCOORD1;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 offsets : TEXCOORD1;
                float4 color : COLOR;
                float4 haze : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float3 wp : TEXCOORD4;
                float4 mist : TEXCOORD5; // the card's own colour; a = how much of it stays toward the sun
            };

            // The height fog's own mist (#3271, _Sc_MistColor; the haze colour on a world without one). Toward a low sun it warms
            // like the haze, but by hardly more than a tenth: a full in-scatter share made a bank over water an orange blob, and the
            // light that comes through it thins it as well.
            float4 CardMist(float3 wp)
            {
                float3 col = BbtsHazeMix(wp, float3(0.0, 1.0, 0.0));
                float3 sunDir = normalize(_Sc_FogSunDir.xyz + float3(0.0, 1e-4, 0.0));
                float sunward = pow(saturate(dot(normalize(wp - _WorldSpaceCameraPos), sunDir)), 8.0) * saturate(_Sc_FogSun.a);
                float own = saturate(_Sc_MistColor.a);
                float share = sunward * lerp(1.0, 0.6, own); // the sun's share in BbtsHazeMix
                float3 plain = BbtsGlowHaze(lerp((_Sc_FogSky.a < 0.5) ? float3(1.0, 1.0, 1.0) : _Sc_FogSky.rgb, _Sc_MistColor.rgb, own), wp);
                col = lerp(col, plain, 1.0 - min(share, 0.12) / max(share, 0.12));
                // Far out the air itself is the mist: a single bank there is a smudge on the horizon.
                float out01 = saturate(_Sc_AirFar.w * 2.0) * smoothstep(0.05, 0.14, distance(wp, _WorldSpaceCameraPos) / max(_Sc_AirFar.x, 1.0));
                return float4(col, (1.0 - 0.6 * sunward) * (1.0 - out01));
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.uv = v.uv;
                o.offsets = v.offsets;
                o.color = v.color;
                o.haze = BbtsHaze(wp, 1.0, 1.0); // per vertex: a soft card, a flat haze (amount + colour in one evaluation)
                o.mist = CardMist(wp);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.wp = wp;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // The noise first (implicit gradients, outside every branch).
                float2 nuv = i.uv.xy * i.uv.z;
                float n1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, nuv + i.offsets.xy).r;
                float n2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, nuv * 2.0 + i.offsets.zw).g;
                float n = n1 * 0.65 + n2 * 0.35;

                // A soft ellipse (1 at the centre, 0 at the rim); the noise lifts the billows and bites into the rim.
                float2 p = i.uv.xy * 2.0 - 1.0;
                float body = saturate(1.0 - dot(p, p));
                float dens = saturate(body * (0.6 + 0.9 * n) - _Params.w * (1.0 - n) * 0.35);
                dens = dens * dens * (3.0 - 2.0 * dens);
                float alpha = dens * i.color.a * i.mist.a;

                // It thins out over the last metre above the low ground instead of standing on the water with a hard foot.
                alpha *= saturate(i.wp.y - _Sc_MistFloor);

                // Never in your face: nothing within _Params.x metres, fully there _Params.y metres further out.
                float camDist = distance(i.wp, _WorldSpaceCameraPos);
                alpha *= saturate((camDist - _Params.x) / max(_Params.y, 0.01));

                // Soft particles (#2403): melt into the ground behind instead of cutting a hard line (Medium+).
                if (_Sc_ScreenFx > 0.5 && _Sc_SoftParticles > 0.5)
                {
                    float2 suv = i.screenPos.xy / i.screenPos.w;
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    alpha *= saturate((sceneEye - i.screenPos.w) / max(_Params.z, 0.01));
                }

                if (_Sc_AtmoDebug > 3.5 && _Sc_AtmoDebug < 4.5)
                {
                    return half4(1, 0, 1, 1); // capture diagnostics: every alpha particle (and card) solid magenta
                }

                float3 col = i.mist.rgb * i.color.rgb * (0.9 + 0.2 * n); // the thicker billows a touch brighter
                col = lerp(col, i.haze.rgb, i.haze.a);
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
