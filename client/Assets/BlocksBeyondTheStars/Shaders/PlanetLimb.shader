// The lit atmosphere limb of a planet seen from orbit (#2400): a thin translucent shell whose glow concentrates in a fine
// bright line right above the ground and on the sun-facing side, with a warm band along the terminator — the "sci-fi book
// cover" look. On the night side a faint blue line is left, so that a world against the light still has an edge. Replaces the uniform translucent Cloud-shader sphere the flight view used. Additive, so it
// only brightens and reads on LDR presets too; depth-tested, never writes depth. Properties:
//   _Color    the world's sky colour (rgb) and the shell's overall strength (a)
//   _SunDir   world-space direction TO the system's star
//   _Warm     the terminator's warm tint
//   _Sunlit   the light runs along the rim: strongest where the star stands on it (0 = the same all along the day side)
//   _Round    the globe's radius, to draw it round at the side of a wide picture (OrbitBody.hlsl; 0 = off)
// With _Clouds the same shell carries the world's clouds (the desktop presets from Medium up; the others keep Cloud.shader): the
// cover comes from the small weather map, its shape from noise. The rim adds light (alpha 0), clouds also cover (alpha).
// DUAL-PIPELINE: URP SubShader first, Built-in fallback below.
Shader "BlocksBeyondTheStars/PlanetLimb"
{
    Properties
    {
        _Color ("Sky colour / strength", Color) = (0.55, 0.75, 0.95, 0.5)
        _SunDir ("Sun direction", Vector) = (0, 0, 1, 0)
        _Warm ("Terminator tint", Color) = (1, 0.6, 0.3, 1)
        _Edge ("N.V where the planet's own edge lies", Range(0.05, 0.9)) = 0.356
        _Sunlit ("The light's course along the rim", Range(0, 1)) = 0
        _Round ("Globe radius, drawn round at the picture's side (0 = off)", Float) = 0
        _Clouds ("The shell is the world's clouds", Range(0, 1)) = 0
        _MainTex ("Clouds: hue, cover in the alpha", 2D) = "white" {}
        _ShadeColor ("Clouds in the shade", Color) = (0.2, 0.2, 0.25, 1)
        _Octaves ("Sizes of noise in the clouds' shape", Range(0, 4)) = 3
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "Queue" = "Transparent-1" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        Cull Back
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OrbitBody.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _SunDir;
                half4 _Warm;
                float _Edge;
                float _Sunlit;
                float _Round;
                float _Clouds;
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
                half4 _ShadeColor;
                float _Octaves;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; float3 on : TEXCOORD2; float2 uv : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = BbtsRoundBody(TransformWorldToHClip(wp), TransformObjectToWorld(float3(0.0, 0.0, 0.0)), _Round);
                o.wn = TransformObjectToWorldNormal(v.normalOS);
                o.wp = wp;
                o.on = v.normalOS;
                o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                return o;
            }

            // The clouds of a world. The weather map says where they are and in which colour, but it has 128 cells round the globe:
            // drawn as it is, every cloud is a blurred square. Noise bends the lookup and eats into the thin parts, so a bank ends in
            // wisps and a thick one stays whole. Day turns to night over a wide band, as it does on something that stands high.
            half4 Clouds(Varyings i, float3 N, float3 V, float3 L)
            {
                float3 on = normalize(i.on);
                float2 dx = ddx(i.uv);
                float2 dy = ddy(i.uv);
                float3 along = on * float3(1.0, 1.9, 1.0) * (_MainTex_TexelSize.z * 0.075); // wind draws clouds out along the latitudes
                float3 w = OrbitFbm(along, max(length(ddx(along)), length(ddy(along))), _Octaves);
                half4 c = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, i.uv + w.xy * _MainTex_TexelSize.xy * 2.6, dx, dy);
                float cover = smoothstep(0.10, 0.95, c.a * 1.30 + w.z * 0.95 * smoothstep(0.0, 0.25, c.a) - 0.10);

                float3 bent = normalize(N + (w - dot(w, N) * N) * 0.55); // the tops catch the light, one side more than the other
                float high = dot(N, L);
                float day = smoothstep(-0.20, 0.55, dot(bent, L));
                float dusk = saturate(1.0 - abs(high - 0.06) * 4.0) * day;
                float3 lit = lerp(_Color.rgb, _Warm.rgb, 0.55 * dusk) * (0.80 + 0.24 * cover + 0.55 * w.z);
                float3 col = c.rgb * lerp(_ShadeColor.rgb, lit, day);

                // Seen flat along the ground the thin shell would end in a hard line: it melts into the air there.
                float a = cover * _Color.a * smoothstep(0.03, 0.30, dot(N, V)) * lerp(0.55, 1.0, smoothstep(-0.25, 0.15, high));
                return half4(col * a, a);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.wn);
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float3 L = normalize(_SunDir.xyz);
                if (_Clouds > 0.5)
                {
                    return Clouds(i, N, V, L);
                }

                // How high the line of sight passes over the ground, in planet radii: below 0 it ends on the disc. Measured from
                // the planet's centre and not from the shell's normal, whose few corners would make a fine line wobble.
                // _Edge = N.V on the shell at the planet's edge, so the planet is sqrt(1 - _Edge^2) of the shell.
                float share = sqrt(max(1.0 - _Edge * _Edge, 0.01));
                float shell = 0.5 * length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float3 rel = i.wp - TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float alt = length(cross(rel, V)) / max(shell * share, 1e-4) - 1.0;
                float top = 1.0 / share - 1.0;
                // The air is densest at the ground: outside the planet it thins out fast into a last faint haze, over the disc it
                // melts into the veil the globe itself wears (SkyBodyPhase _Atmo).
                float thin = saturate(1.0 - alt / top);
                float rim = alt > 0.0 ? exp(-abs(alt) / 0.012) + 0.10 * thin * thin : 0.22 * exp(alt / 0.10) + 0.78 * exp(alt / 0.022);
                // The hot line at the ground. A small planet's line would be finer than a pixel and flicker: there it is as
                // wide as a pixel and as much fainter.
                float line0 = 0.0042;
                float width = max(line0, fwidth(alt) * 0.9);
                float rise = alt / width;
                float skin = exp(-rise * rise) * (line0 / width);
                float ndl = dot(N, L);
                float lit = smoothstep(-0.28, 0.45, ndl);                 // day side; the light reaches a little past the edge of night
                float dusk = saturate(1.0 - abs(ndl - 0.10) * 4.2);       // a warm band where day meets night, on the lit side of it
                float3 cold = float3(0.075, 0.255, 0.75) + _Color.rgb * 0.25; // what the air scatters round from the day side
                cold *= lerp(0.30, 1.0, saturate(line0 / width));         // on a small, far globe it would outshine the lit side
                // Where the star stands on the rim, light goes through the most air; along the rim it falls off until the day ends,
                // but a world with air keeps its bright edge all along the day side.
                float course = lerp(1.0, 0.55 + 0.95 * smoothstep(0.0, 0.85, ndl), _Sunlit);
                lit *= course;
                dusk *= lerp(1.0, 0.8, _Sunlit);
                float towardSun = pow(saturate(dot(-V, L)), 4.0);         // looking into the star the air lights up
                // The line runs toward white, the air around it keeps the sky's own colour.
                float3 hot = lerp(_Color.rgb, dot(_Color.rgb, float3(0.2126, 0.7152, 0.0722)).xxx, 0.55);
                // The even veil thins out with the height, or the shell's own few-cornered outline shows as a second edge in the sky.
                float3 col = _Color.rgb * (rim * 0.62 + 0.03 * thin) * lit + _Warm.rgb * (dusk * rim * 0.55);
                col += (hot * lit + _Warm.rgb * (dusk * 0.5)) * (skin * 2.2);
                col += cold * ((1.0 - lit) * (rim * 0.30 + skin * 0.9));
                col += lerp(_Color.rgb, _Warm.rgb, 0.4) * towardSun * rim * 0.8;
                return half4(col * _Color.a, 0.0);
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP ----------------
    SubShader
    {
        Tags { "Queue" = "Transparent-1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        Cull Back
        ZWrite Off
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float4 _SunDir;
            fixed4 _Warm;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.wn);
                float3 V = normalize(_WorldSpaceCameraPos - i.wp);
                float3 L = normalize(_SunDir.xyz);
                float rim = pow(1.0 - saturate(dot(N, V)), 3.0);
                float lit = saturate(dot(N, L) * 1.2 + 0.25);
                float terminator = saturate(1.0 - abs(dot(N, L)) * 2.2);
                float3 col = _Color.rgb * (rim * 0.9 + 0.08) * lit;
                col += _Warm.rgb * terminator * rim * 0.6 * saturate(lit * 2.0);
                return fixed4(col * _Color.a, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
