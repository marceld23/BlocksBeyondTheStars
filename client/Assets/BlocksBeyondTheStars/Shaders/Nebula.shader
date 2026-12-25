// Procedural nebula backdrop for deep space — wispy coloured gas clouds + faint distant galaxies drawn on a
// dome behind the starfield, so the void reads with depth and colour instead of flat black. Additive, ZWrite Off,
// at the END of the opaque queue range (Geometry+499, #1513): drawn after the terrain/ships/planets, so the depth
// test rejects every covered pixel instead of shading the whole sky first and overpainting it — it only shows in
// open sky, and additive-over-opaque is order-independent, so the picture is unchanged. The vertex shader pushes
// the dome to the far plane (#1582), so covered pixels are rejected at ANY distance, not only inside the dome's
// radius. _Brightness fades the whole field in (full in space / airless / station, off on lived-in planet skies).
// Two skies: the plain clouds take their hue from the per-vertex COLOR; with _Detail the whole sky - layered gas, dust
// and the galaxy's disc - comes out of a cube map that the "NebulaBake" pass draws once per star system (NebulaField.cs),
// so the rich sky costs one texture read per pixel. Dual-pipeline (URP + Built-in RP) to match
// the rest of the project's shaders; only the active pipeline's SubShader compiles.
Shader "BlocksBeyondTheStars/Nebula"
{
    Properties
    {
        _Brightness ("Brightness", Float) = 1
        _Detail ("The drawn sky of the cube map, and how much of deep space's blue (0 = the plain clouds)", Range(0, 1)) = 0
        _Depth ("Thin gas sinks back, dense gas stands out (deep space only)", Range(0, 1)) = 0
        [NoScaleOffset] _NebulaTex ("The system's sky, drawn by the NebulaBake pass", Cube) = "black" {}
    }

    // ---------------- URP ----------------
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Geometry+499" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend One One // additive — clouds glow over the dark sky

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // SRP Batcher (#573): per-MATERIAL properties in UnityPerMaterial.
            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
                float _Detail;
                float _Depth;
            CBUFFER_END

            TEXTURECUBE(_NebulaTex); SAMPLER(sampler_NebulaTex);

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; float4 color : COLOR; };

            // Cheap value noise (no textures) → a few octaves of fbm for the cloud structure.
            float h13(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float vnoise(float3 x)
            {
                float3 i = floor(x); float3 f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(h13(i + float3(0,0,0)), h13(i + float3(1,0,0)), f.x),
                                 lerp(h13(i + float3(0,1,0)), h13(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h13(i + float3(0,0,1)), h13(i + float3(1,0,1)), f.x),
                                 lerp(h13(i + float3(0,1,1)), h13(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm(float3 p)
            {
                float s = 0.0, a = 0.5;
                [unroll] for (int k = 0; k < 5; k++) { s += a * vnoise(p); p *= 2.02; a *= 0.5; }
                return s;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                // #1582: the dome draws at the END of the opaque queue with ZWrite Off (#1513), so its depth test must
                // reject exactly the pixels an opaque draw already covers — at ANY distance, not only nearer than the
                // dome's 0.45 × far radius (a moon beyond it got stars painted across it). Push the vertex to the far
                // plane (a hair inside it, so no driver clips it): the dome is at infinity, its radius stops mattering.
                #if UNITY_REVERSED_Z
                    o.positionCS.z = o.positionCS.w * 1.0e-6;         // reversed-Z: far plane = 0
                #else
                    o.positionCS.z = o.positionCS.w * (1.0 - 1.0e-6); // far plane = w
                #endif
                o.dir = normalize(v.positionOS.xyz);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                if (_Detail > 0.0)
                {
                    float3 glow = SAMPLE_TEXTURECUBE_LOD(_NebulaTex, sampler_NebulaTex, d, 0).rgb;
                    // Out in space the gas is a quiet backdrop for ships and planets: about half as bright, its brightest swirls held
                    // back the most. Over a planet (_Detail 0.2) the night sky keeps it as it is.
                    float peak = max(glow.r, max(glow.g, glow.b));
                    float held = 0.52 / (1.0 + 1.6 * peak);
                    // One even veil has no near and far: the thin gas sinks back into the dark and the dense banks stand out before it.
                    held = lerp(held, 0.68 * smoothstep(-0.08, 0.34, peak) / (1.0 + 1.5 * peak), _Depth);
                    glow *= lerp(1.0, held, saturate(_Detail * 1.25 - 0.25));
                    // _Detail is how much of deep space's own blue shows: the void is never black, but over a planet the night sky has
                    // its own colour already.
                    glow += float3(0.022, 0.034, 0.056) * _Detail;
                    float grain = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                    glow *= 1.0 + 0.08 * grain; // dark and slowly changing light shows as steps in 8 bits; a grain of one step hides them
                    return half4(glow * _Brightness, 1.0);
                }

                float n = saturate(fbm(d * 3.0 + 13.7) * 1.7 - 0.62); // sparse large clouds
                float detail = fbm(d * 8.0 + 71.3);
                float cloud = n * (0.55 + 0.45 * detail);
                cloud = cloud * cloud; // square → soft wispy falloff
                float3 col = i.color.rgb * cloud;
                return half4(col * _Brightness, 1.0);
            }
            ENDHLSL
        }

        // Draws one face of the system's sky into the cube map. NebulaField runs it once per star system on the desktop presets
        // from Medium up; no other tier ever does.
        Pass
        {
            Name "NebulaBake"
            Tags { "LightMode" = "NebulaBake" }
            ZTest Always
            Blend One Zero

            HLSLPROGRAM
            #pragma vertex vertBake
            #pragma fragment fragBake
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
                float _Detail;
                float _Depth;
            CBUFFER_END

            float4 _GasAt[6];   // xyz = where the cloud lies, w = how tight it is
            float4 _GasDeep[6]; // rgb = hue of its wide, thin gas, w = how much of it there is
            float4 _GasWarm[6]; // rgb = hue of its dense gas
            float4 _GasSeed;    // xyz = the system's place in the noise
            float4 _GasFace;    // x = cube face, y = 1 / size of the face in pixels

            float3 GasHash(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Gradient noise, about -0.6 .. 0.6.
            float GasNoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = x - i;
                float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float n000 = dot(GasHash(i) * 2.0 - 1.0, f);
                float n100 = dot(GasHash(i + float3(1, 0, 0)) * 2.0 - 1.0, f - float3(1, 0, 0));
                float n010 = dot(GasHash(i + float3(0, 1, 0)) * 2.0 - 1.0, f - float3(0, 1, 0));
                float n110 = dot(GasHash(i + float3(1, 1, 0)) * 2.0 - 1.0, f - float3(1, 1, 0));
                float n001 = dot(GasHash(i + float3(0, 0, 1)) * 2.0 - 1.0, f - float3(0, 0, 1));
                float n101 = dot(GasHash(i + float3(1, 0, 1)) * 2.0 - 1.0, f - float3(1, 0, 1));
                float n011 = dot(GasHash(i + float3(0, 1, 1)) * 2.0 - 1.0, f - float3(0, 1, 1));
                float n111 = dot(GasHash(i + float3(1, 1, 1)) * 2.0 - 1.0, f - float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y), lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
            }

            float GasFbm(float3 p, int octaves)
            {
                float s = 0.0;
                float a = 1.0;
                for (int k = 0; k < octaves; k++)
                {
                    s += a * GasNoise(p);
                    p = p.yzx * 2.03 + 11.7;
                    a *= 0.5;
                }

                return s;
            }

            float3 GasSky(float3 d)
            {
                // The large shape: six clouds round the sky, their outline bent by slow noise so that no edge is a circle.
                float3 bend = float3(GasFbm(d * 1.4 + _GasSeed.xyz, 4), GasFbm(d * 1.4 + _GasSeed.xyz + 17.3, 4), GasFbm(d * 1.4 + _GasSeed.xyz + 41.9, 4));
                float3 place = normalize(d + 0.60 * bend);
                float cover = 0.0;
                float sum = 1e-4;
                float3 deep = float3(0.0, 0.0, 0.0);
                float3 warm = float3(0.0, 0.0, 0.0);
                for (int k = 0; k < 6; k++)
                {
                    float w = exp((dot(place, _GasAt[k].xyz) - 1.0) * _GasAt[k].w);
                    cover += w * _GasDeep[k].w;
                    deep += _GasDeep[k].rgb * w;
                    warm += _GasWarm[k].rgb * w;
                    sum += w;
                }

                deep /= sum;
                warm /= sum;
                cover = saturate(cover);

                // Three layers of gas at different scales. Bent only a little: strongly bent noise looks like marble, not like gas.
                float3 q = d * 1.5 + _GasSeed.xyz + bend * 0.35;
                float broad = GasFbm(q + 5.0, 5);
                float mid = GasFbm(q * 2.1 + 31.0 + bend * 0.25, 7);
                float fine = GasFbm(q * 5.0 + 50.0 + bend * 0.6, 7);

                float veil = smoothstep(-0.50, 0.75, broad + 0.95 * cover - 0.45);
                float body = smoothstep(-0.30, 1.00, 0.60 * broad + 0.62 * mid + 0.09 * fine + 0.90 * cover - 0.50);
                float core = smoothstep(0.40, 1.00, body * (0.45 + 0.75 * cover) + 0.18 * mid);

                // Cold dust before the glow, in soft banks and lanes. It takes the blue light first, so that its edges turn warm.
                float lane = GasFbm(q * 1.25 + 90.0 + bend * 0.5, 7) + 0.16 * fine;
                float dust = smoothstep(0.02, 0.62, lane) * 1.7 + (1.0 - smoothstep(0.0, 0.22, abs(lane + 0.22))) * 0.75;
                float3 through = exp(-dust * float3(0.85, 1.00, 1.06));

                float hue = smoothstep(-0.30, 0.34, GasFbm(q * 0.9 + 110.0, 5) + 0.25 * mid);
                float3 cloud = lerp(deep, warm, hue);
                float lum = dot(cloud, float3(0.30, 0.55, 0.15));

                float3 glow = deep * (veil * 0.42) + cloud * (body * (0.24 + 0.46 * body)) * (1.0 + 0.30 * fine);
                glow += lerp(cloud, float3(1.0, 0.92, 0.95) * lum * 1.5, 0.30) * (core * 0.36);
                glow *= through;

                // The empty sky takes a little of the hue of the gas nearby. The disc of the galaxy lies across it.
                float lat = dot(d, normalize(float3(0.35, 0.80, 0.48))) + 0.10 * bend.x;
                float band = exp(-lat * lat * 12.0) * (0.75 + 0.9 * mid) * lerp(0.35, 1.0, through.g);
                glow += deep * 0.05;
                glow += float3(0.050, 0.046, 0.058) * max(band, 0.0);
                return max(glow, 0.0);
            }

            float4 vertBake(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }

            half4 fragBake(float4 pos : SV_POSITION) : SV_Target
            {
                // The pixel's own place in the face, not an interpolated uv: it is right on every graphics API, whichever way up
                // that API draws into a texture.
                float2 c = pos.xy * _GasFace.y * 2.0 - 1.0;
                float3 d = float3(1.0, -c.y, -c.x);
                if (_GasFace.x > 0.5) d = float3(-1.0, -c.y, c.x);
                if (_GasFace.x > 1.5) d = float3(c.x, 1.0, c.y);
                if (_GasFace.x > 2.5) d = float3(c.x, -1.0, -c.y);
                if (_GasFace.x > 3.5) d = float3(c.x, -c.y, 1.0);
                if (_GasFace.x > 4.5) d = float3(-c.x, -c.y, -1.0);
                return half4(GasSky(normalize(d)), 1.0);
            }
            ENDHLSL
        }
    }

    // ---------------- Built-in RP (fallback; the game ships on URP) ----------------
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Geometry+499" }
        Cull Off
        ZWrite Off
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Brightness;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; fixed4 color : COLOR; };

            float h13(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float vnoise(float3 x)
            {
                float3 i = floor(x); float3 f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(h13(i + float3(0,0,0)), h13(i + float3(1,0,0)), f.x),
                                 lerp(h13(i + float3(0,1,0)), h13(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h13(i + float3(0,0,1)), h13(i + float3(1,0,1)), f.x),
                                 lerp(h13(i + float3(0,1,1)), h13(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm(float3 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 5; k++) { s += a * vnoise(p); p *= 2.02; a *= 0.5; }
                return s;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                #if UNITY_REVERSED_Z
                    o.pos.z = o.pos.w * 1.0e-6;         // #1582: dome at the far plane (reversed-Z: far = 0)
                #else
                    o.pos.z = o.pos.w * (1.0 - 1.0e-6); // #1582: dome at the far plane (far = w)
                #endif
                o.dir = normalize(v.vertex.xyz);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float n = saturate(fbm(d * 3.0 + 13.7) * 1.7 - 0.62);
                float detail = fbm(d * 8.0 + 71.3);
                float cloud = n * (0.55 + 0.45 * detail);
                cloud = cloud * cloud;
                fixed3 col = i.color.rgb * cloud;
                return fixed4(col * _Brightness, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
