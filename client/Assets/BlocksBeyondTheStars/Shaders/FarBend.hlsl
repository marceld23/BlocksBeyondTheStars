// How everything far away sinks behind the horizon when seen from a flying ship (#4792). FarBend.cs in Client.Core works the numbers
// out and has the same rule for whatever the CPU places; FarSightView.cs sends them. Every graphics level and the browser bend
// alike. Only the place on the screen is bent: haze, textures, shadows and cut-outs go on asking the flat world position.
// Needs _WorldSpaceCameraPos, which is the eye in the depth passes too.
#ifndef BBTS_FAR_BEND_INCLUDED
#define BBTS_FAR_BEND_INCLUDED

float4 _Sc_FarBend; // x = where the land begins to sink (blocks from the eye), y = curve, z = sine of the horizon's dip, w = largest drop; all 0 = flat

// How far what stands at this column sinks (blocks).
float BbtsFarDrop(float2 xz)
{
    float beyond = max(0.0, distance(xz, _WorldSpaceCameraPos.xz) - _Sc_FarBend.x);
    return min(_Sc_FarBend.y * beyond * beyond, _Sc_FarBend.w);
}

// Where the player sees the point `wp`.
float3 BbtsBend(float3 wp)
{
    wp.y -= BbtsFarDrop(wp.xz);
    return wp;
}

// The direction in which the sky over flat land shows what the direction `d` (unit length) shows over bent land: the horizon has sunk,
// and what the sky has at its foot goes down with it. The point overhead stays.
float3 BbtsSkyDip(float3 d)
{
    float3 low = float3(d.x, (d.y + _Sc_FarBend.z) / (1.0 + _Sc_FarBend.z), d.z);
    return _Sc_FarBend.z > 0.0 ? normalize(low) : d;
}

#endif
