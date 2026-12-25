// Real-time indirect light on the desktop High tier (#4361, ADR 0023; IndirectLight.cs). Shared by:
//   - every opaque world shader's "DepthNormals" pass: Unity's traced light asks URP for a normals texture, and URP then
//     replaces the depth prepass with a depth + normals prepass that only draws shaders HAVING that pass. A shader
//     without it would vanish from the depth texture (water depth, haze, soft particles, depth of field).
//   - the block shader's forward pass, which reads the traced light, and its "Meta" pass, which tells the rays what
//     colour a block face has and what it emits.
#ifndef BBTS_INDIRECT_LIGHT_INCLUDED
#define BBTS_INDIRECT_LIGHT_INCLUDED

// x = 1 while the indirect light is on (0 = the classic picture), y = the share of the baked block light that stays
// while it is on: glowing blocks light their surroundings through the traced light then, so the baked glow steps back.
// #4371: z = the share of the flat fills (sky ambient, indoor fill) that stays under the traced light, w = how much of
// the mesher's edge shade the traced light is spared (0 = shaded in full, 1 = not at all).
#include "DesktopSwitch.hlsl"
BBTS_DESKTOP_SWITCH(float4, _Sc_IndirectLight);

// The face normal of the pixel, rebuilt from its own depth: no pass needs another vertex input, and a block face is flat
// anyway. `positionCS` is the fragment's SV_POSITION (pixel centre + device depth). The raw pixel position is turned back
// into clip space the way the rasteriser made it (y down on targets whose UV starts at the top), then through the
// inverse of the view-projection in use, so it holds for a flipped target as well.
half4 BbtsFlatNormal(float4 positionCS)
{
    float2 uv = positionCS.xy / GetScaledScreenParams().xy;
    float3 wp = ComputeWorldSpacePosition(uv, positionCS.z, UNITY_MATRIX_I_VP);
    float3 n = cross(ddy(wp), ddx(wp));
    float len = length(n);
    n = len > 1e-12 ? n / len : float3(0.0, 1.0, 0.0);
    // Toward the eye: the sign of the cross product depends on the target's y direction. (The view matrix's third row
    // is the camera's backward axis in world space.)
    float3 toEye = unity_OrthoParams.w > 0.5 ? UNITY_MATRIX_V[2].xyz : (_WorldSpaceCameraPos - wp);
    if (dot(n, toEye) < 0.0)
    {
        n = -n;
    }

    return half4(n, 0.0);
}

#endif
