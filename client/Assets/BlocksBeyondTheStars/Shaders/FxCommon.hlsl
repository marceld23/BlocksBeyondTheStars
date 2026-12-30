// Blocks Beyond the Stars — shared effect globals for the URP passes (VFX overhaul #2152).
//
// Three families of per-frame GLOBALS (Shader.SetGlobal*, set by FxLights / FxScanWave / HullSkinLight on the client). They are
// deliberately NOT material properties: they live outside every UnityPerMaterial cbuffer (SRP Batcher rule —
// a global inside the per-material buffer would be served stale per material, see #573).
//
// 1. FX lights (_Sc_FxLight*). URP additional lights are off by design (ADR 0003 — the voxels use custom lighting),
//    so a muzzle flash, a plasma bolt or an explosion cannot spawn a Unity Light. Instead up to 8 short-lived point
//    lights are uploaded as arrays and the block / model shaders add them like the headlamp (_Sc_Lamp*): a wrapped
//    N·L with a squared falloff. Count 0 costs one uniform compare.
// 2. Scan wave (_Sc_ScanWave*). An expanding shell around a scanner (No Man's Sky / Broxxar "NoMansScanner" look):
//    a sharp bright lead edge, a soft trailing gradient and faint horizontal lines, drawn by every surface that
//    includes this file from its own world position — no full-screen pass and no depth texture needed, so it also
//    runs on Potato/Low and in the browser.
// 3. The big hull (_Sc_HullLight). In the flight view the station or giant wreck beside the ship takes more light from around, by its
//    direction, so that its shaded sides read as a body. Desktop from Medium up; the browser does not compile it.
#ifndef BBTS_FX_COMMON_INCLUDED
#define BBTS_FX_COMMON_INCLUDED

#define BBTS_FX_LIGHTS 8

float4 _Sc_FxLightPos[BBTS_FX_LIGHTS]; // xyz world position, w radius (blocks)
float4 _Sc_FxLightCol[BBTS_FX_LIGHTS]; // rgb linear colour × intensity, a unused
float  _Sc_FxLightCount;               // number of live slots (0..8)

float4 _Sc_ScanWave;       // xyz origin (world), w current radius
float4 _Sc_ScanWaveCol;    // rgb linear colour, a strength (0 = no wave running)
float4 _Sc_ScanWaveParams; // x band width, y max radius, z line density (lines per block), w unused

// Light from the live FX lights onto a surface with albedo `albedo` and normal `N` at world position `wp`.
float3 BbtsFxLights(float3 wp, float3 N, float3 albedo)
{
    float3 acc = float3(0, 0, 0);
    int count = (int)_Sc_FxLightCount;
    [loop]
    for (int k = 0; k < BBTS_FX_LIGHTS; k++)
    {
        if (k >= count)
        {
            break;
        }

        float3 d = _Sc_FxLightPos[k].xyz - wp;
        float dist = length(d);
        float att = saturate(1.0 - dist / max(0.01, _Sc_FxLightPos[k].w));
        att *= att;
        // Wrapped N·L: faces turned away still catch a little, so a flash reads as light in the room, not a spotlight.
        float ndl = saturate(dot(N, d / max(dist, 1e-4)) * 0.7 + 0.3);
        acc += _Sc_FxLightCol[k].rgb * (att * ndl);
    }

    return albedo * acc;
}

#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU) && !defined(BBTS_PLAIN_BLOCKS) // Medium and High (HullSkinLight.cs)
#define BBTS_HULL_LIGHT 1

// 0: xyz the hull's middle (world), w how much of the light it has (0 = no hull)   1: xyz 1 / its half size, w how round it is lit
// 2: xyz the way to the star, w 1 / the hull's reach along it   3: xyz the way to the gas clouds   4: xyz the way to the world
// 5: the haze on the star's side   6: the gas   7: the world   8: the rest   9: its end away from the star   10: its end toward it
float4 _Sc_HullLight[11];

// The light from around on the big hull at world position `wp` with normal `N`; it ends softly outside the hull's box. The hull's
// far skin has the same sum in its colours (HullLight.Around in Client.Core): change both, or the hull jumps where they swap.
float3 BbtsHullLight(float3 wp, float3 N)
{
    float3 off = wp - _Sc_HullLight[0].xyz;
    float3 at = off * _Sc_HullLight[1].xyz;
    float3 out3 = abs(at);
    float inside = _Sc_HullLight[0].w * saturate((1.15 - max(out3.x, max(out3.y, out3.z))) / 0.15);
    float rounded = _Sc_HullLight[1].w;
    float3 way = normalize(N * (1.0 - rounded) + at * (rounded / max(length(at), 1e-3)));
    float gas = 0.5 + 0.5 * dot(way, _Sc_HullLight[3].xyz);
    float world = 0.5 + 0.5 * dot(way, _Sc_HullLight[4].xyz);
    float3 light = _Sc_HullLight[5].rgb * saturate(dot(way, _Sc_HullLight[2].xyz)) + _Sc_HullLight[6].rgb * (gas * gas)
        + _Sc_HullLight[7].rgb * (world * world) + _Sc_HullLight[8].rgb;
    float along = saturate(0.5 + 0.9 * dot(off, _Sc_HullLight[2].xyz) * _Sc_HullLight[2].w);
    return light * lerp(_Sc_HullLight[9].rgb, _Sc_HullLight[10].rgb, along) * inside;
}
#endif

// The scan-wave band at world position `wp` (additive colour; 0 outside the band or when no wave runs).
float3 BbtsScanWave(float3 wp)
{
    if (_Sc_ScanWaveCol.a <= 0.001)
    {
        return float3(0, 0, 0);
    }

    float d = distance(wp, _Sc_ScanWave.xyz);
    float radius = _Sc_ScanWave.w;
    float width = max(0.1, _Sc_ScanWaveParams.x);
    float behind = radius - d; // > 0 inside the shell, 0 at the lead edge
    if (behind < 0.0 || behind > width)
    {
        return float3(0, 0, 0);
    }

    float t = 1.0 - behind / width;                 // 1 at the lead edge → 0 at the tail
    float lead = pow(saturate(t), 10.0);            // the razor-thin bright front (saturate: keeps the compiler's pow warning away)
    float trail = t * t * 0.45;                     // the soft glow it drags behind it
    float lines = pow(abs(sin(wp.y * 3.14159 * _Sc_ScanWaveParams.z)), 24.0) * t * 0.35; // faint horizontal bars
    float fade = 1.0 - saturate(radius / max(1.0, _Sc_ScanWaveParams.y)); // dies out toward the max radius
    return _Sc_ScanWaveCol.rgb * (lead * 2.2 + trail + lines) * (_Sc_ScanWaveCol.a * (0.35 + 0.65 * fade));
}

// #4846: what a surface may hand to the frame. One invalid pixel (NaN, infinity) became a screen-wide white disc in the bloom, so it
// turns black here; every other colour passes unchanged. The bits are asked, not isnan(): the compiler may drop that, and what max()
// makes of NaN differs between graphics interfaces. The browser draws into an 8-bit picture that cannot hold such a value.
float3 BbtsValidColour(float3 col)
{
#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU)
    col = any((asuint(col) & 0x7F800000) == 0x7F800000) ? float3(0, 0, 0) : max(col, 0.0);
#endif
    return col;
}

// Cheap value noise (no texture) for the procedural FX shaders.
float BbtsHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float BbtsNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = BbtsHash21(i);
    float b = BbtsHash21(i + float2(1, 0));
    float c = BbtsHash21(i + float2(0, 1));
    float e = BbtsHash21(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, e, u.x), u.y);
}

#endif
