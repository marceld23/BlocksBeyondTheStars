// What the far ranges (Atmosphere.shader) and the last land before them (FarTerrain.shader) have in common: where land stands
// behind the far view, the mist both of them end in, and the cloud behind them. One set of functions, so no bright strip and no
// edge lies between the land and the ranges' feet. FarRanges.cs and AirLook.cs hand the values over. Needs AtmosphereCommon.hlsl
// before it; LookSurface.hlsl, where a shader has it, comes before it too.
#ifndef BBTS_FAR_AIR_INCLUDED
#define BBTS_FAR_AIR_INCLUDED

float4 _Sc_RangeLook;     // x = how much of the ranges shows (0 while there are none), y = their height, z = this world's own turn 0..1, w = 0 flat-topped .. 1 peaks
float4 _Sc_RangeLand[16]; // 64 directions around the player: how high the land behind the far view stands there (0 = open sea)
float4 _Sc_RangeEdge[16]; // the same directions: how far the last land the far view shows lies over the level line, or below it (a slope)
#include "DesktopSwitch.hlsl"
BBTS_FINE_SWITCH(float4, _Sc_RangeStyle); // AirLook.cs: x = the number of closed rows (0 = the former three ranges)

// The rows of Medium and High. The browser never draws them and need not compile them: its shaders are built as the game starts.
#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU)
#define BBTS_RANGE_ROWS 1
#endif

// The direction `d` as a turn 0..1 around the player, as FarRanges.cs counts it.
float BbtsRangeTurn(float2 d)
{
    return atan2(d.x, d.y) * 0.15915494 + 0.5;
}

// In the direction `turn`: x = how high the land stands behind the far view, y = the edge of the land before it.
float2 BbtsRangeLand(float turn)
{
    float at = frac(turn) * 64.0;
    int a = min((int)at, 63);
    int b = a == 63 ? 0 : a + 1;
    float4 pa = float4((a & 3) == 0, (a & 3) == 1, (a & 3) == 2, (a & 3) == 3);
    float4 pb = float4((b & 3) == 0, (b & 3) == 1, (b & 3) == 2, (b & 3) == 3);
    return lerp(float2(dot(_Sc_RangeLand[a >> 2], pa), dot(_Sc_RangeEdge[a >> 2], pa)),
                float2(dot(_Sc_RangeLand[b >> 2], pb), dot(_Sc_RangeEdge[b >> 2], pb)), smoothstep(0.0, 1.0, frac(at)));
}

#ifdef BBTS_RANGE_ROWS
// How firmly the ranges stand on land of this height: toward open sea they run out into the plain air, foot and all.
float BbtsRangeStands(float land)
{
    return smoothstep(0.02, 0.60, land);
}

// The colour `sky` turned by `share` toward the sky's cool hue, at its own brightness.
float3 BbtsRangeCool(float3 sky, float share)
{
    return lerp(sky, _Sc_AirCool.rgb * dot(sky, float3(0.2126, 0.7152, 0.0722)), share * saturate(_Sc_AirCool.a * 2.0));
}

// The mist at the foot of the first row and at the end of the land before it: a little darker and cooler than the sky over it, so
// it is a part of the land and no gap in it.
#define BBTS_RANGE_MIST 0.86
float3 BbtsRangeMist(float3 sky, float share)
{
    return BbtsRangeCool(sky, 0.24 * share) * lerp(1.0, BBTS_RANGE_MIST, share);
}

#ifndef BBTS_LOOK_SURFACE_INCLUDED // the largest clouds (Clouds.cs), as the water's mirror gets them; the layouts stand there
#define BBTS_MIRROR_CLOUDS 8
float4 _Sc_CloudCard[BBTS_MIRROR_CLOUDS];
float4 _Sc_CloudCardSize[BBTS_MIRROR_CLOUDS];
float4 _Sc_CloudLit;
float4 _Sc_CloudShade;
#endif

// How bright what stands behind far land is, as a share of the sky's brightness `lum`: 1 = plain sky, less before the dark side of a
// cloud. Far land may never be paler than that, or it looks pasted on. A soft round spot for every large cloud, no outline.
float BbtsCloudBehind(float3 d, float lum)
{
    float3 w = float3(0.2126, 0.7152, 0.0722);
    float body = dot(lerp(_Sc_CloudShade.rgb, _Sc_CloudLit.rgb, 0.25), w);
    float dark = min(lerp(body, lum, 0.25) / max(lum, 1e-4), 1.0); // some air lies before the cloud as well
    float free = 1.0;
    if (dark < 1.0)
    {
        [unroll] for (int k = 0; k < BBTS_MIRROR_CLOUDS; k++)
        {
            float4 card = _Sc_CloudCard[k];
            float along = dot(d, card.xyz);
            float3 right = normalize(float3(card.z, 1e-5, -card.x));
            float2 q = float2(dot(d, right), dot(d, cross(card.xyz, right))) * _Sc_CloudCardSize[k].xy / max(along, 0.05);
            free *= 1.0 - card.w * step(0.05, along) * (1.0 - smoothstep(0.35, 1.30, dot(q, q)));
        }
    }

    return lerp(dark, 1.0, free);
}
#endif
#endif
