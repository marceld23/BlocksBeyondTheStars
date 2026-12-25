// Blocks Beyond the Stars — grass and plants give way to whoever walks through them (Medium and High on the desktop).
//
// GroundPush.cs publishes up to eight walkers once a frame: the player and the animals nearest to the eye. Everything that
// bends in the wind asks the one function below beside BbtsWindSway, in its colour, shadow and depth passes alike, so the
// shadow and the depth of a blade stay on the blade. Nobody near, a preset without it or the switch: the area is empty and the
// first comparison ends it. The browser, which draws none of these plants, does not even compile the search.
// Plain float HLSL without includes.
#ifndef BBTS_GROUND_PUSH_INCLUDED
#define BBTS_GROUND_PUSH_INCLUDED

#if defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU)

float3 BbtsGroundPush(float3 at, float foot, float bend, float give, float dip)
{
    return float3(0.0, 0.0, 0.0);
}

#else

#define BBTS_PUSHERS 8

float4 _Sc_Pushers[BBTS_PUSHERS]; // xyz = where its feet stand, w = how far around them the grass gives way (m)
float4 _Sc_PushArea;              // xyz = the middle of the ground on which walkers count, w = its radius (0 = nobody)
float _Sc_PushCount;

// How far a point of a plant is pushed aside (metres). `at` = the point that gives way (the middle line of a blade, the pivot of
// a plant's part), `foot` = the height of its root, `bend` = 0 at the root … 1 at the tip, `give` = how far a tip goes at
// most, `dip` = the share of its height it loses under a foot. Stones, crystals and every root have no bend and stay.
float3 BbtsGroundPush(float3 at, float foot, float bend, float give, float dip)
{
    float2 inside = at.xz - _Sc_PushArea.xz;
    if (bend <= 0.0 || dot(inside, inside) >= _Sc_PushArea.w * _Sc_PushArea.w)
    {
        return float3(0.0, 0.0, 0.0);
    }

    float2 aside = float2(0.0, 0.0);
    float pressed = 0.0;
    int count = min((int)_Sc_PushCount, BBTS_PUSHERS);
    [loop]
    for (int k = 0; k < count; k++)
    {
        float4 who = _Sc_Pushers[k];
        float2 away = at.xz - who.xz;
        float apart = length(away);
        float touch = saturate(1.0 - apart / max(who.w, 0.01));
        touch *= touch * (3.0 - 2.0 * touch);
        touch *= saturate(1.7 - 1.4 * abs(foot - who.y)); // on a ledge above, in the air, on a roof: it does not reach here
        aside += (apart > 0.02 ? away / apart : float2(0.7071, 0.7071)) * touch;
        pressed = max(pressed, touch);
    }

    bend = saturate(bend);
    aside *= give * bend / max(1.0, length(aside));
    return float3(aside.x, -pressed * dip * saturate(bend * 3.0) * max(at.y - foot, 0.0), aside.y);
}

#endif

#endif
