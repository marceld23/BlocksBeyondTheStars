// The clear shallows of the near water on Medium and High (BlockAtlasTransparent.shader): the bed is well visible in the first
// metre, turns through green and turquoise on the way down and ends in the water's own deep colour, and the sun writes a web
// of light on it. Needs AtmosphereCommon.hlsl and LookSurface.hlsl before it. On while _Sc_LookWater.w > 0.5. The browser never
// takes it and does not even compile it: BBTS_CLEAR_SHALLOWS stays undefined there, for its shaders are built as the game starts.
#ifndef BBTS_WATER_SHALLOWS_INCLUDED
#define BBTS_WATER_SHALLOWS_INCLUDED

#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU)
#define BBTS_CLEAR_SHALLOWS 1
#endif

#define BBTS_LUM float3(0.2126, 0.7152, 0.0722)

// How much water the light passes, in metres: the depth, and a third of the longer way a flat view takes, so a river seen from
// a hill is a coloured band while a step to its bank lets one look in. `ray` = the metres of water along the eye's ray, `deep`
// = the depth under it, here and below: both true lengths, not the depth buffer's along the view axis.
float BbtsShallowWay(float deep, float ray)
{
    return deep + 0.35 * max(ray - deep, 0.0);
}

// The same way, longer or shorter by how far from the bank it lies: `shore` = 1 at the waterline, 0 three blocks out, smooth over the
// blocks' corners (the mesher's water.y). The bed goes down in whole blocks, and pale sand met deep blue there in one hard cut. So the
// sand turns turquoise on its way out before the step, and behind it, or under a steep bank, the deep begins lighter. What lies
// just below the surface keeps its colour, and so does the deep farther out.
float BbtsShallowShore(float way, float shore)
{
    return way + 0.35 * clamp(lerp(4.5, 1.0, shore) - way, -4.0 * shore, 2.0 * min(way, 1.0));
}

// How much of the bed's light comes through `way` metres, per channel. The first metre takes little (of blue water's bed a third
// of the red and a sixth of the blue); from the second on every metre takes its full share, so the bed is gone at about the same depth as in BbtsWaterClear. That one takes its
// first share at once, and the bed lay under a coloured glaze from the waterline on. The colours far from the water's own go
// sooner, so a sandbank two metres down lies in blue water as a turquoise spot and not as a grey one.
float3 BbtsShallowClear(float3 hue, float way)
{
    float3 reach = sqrt(saturate(hue / max(max(hue.r, max(hue.g, hue.b)), 1e-3)));
    float3 swallow = lerp(float3(1.10, 1.10, 1.10), float3(0.40, 0.40, 0.40), reach);
    swallow += (1.0 - reach) * (1.0 - reach) * (2.4 * smoothstep(0.7, 2.2, way));
    return 0.97 * exp(-swallow * (way * way / (way + 1.4)));
}

// 1 where the water is blue enough that its shallows turn turquoise, 0 for green, violet or red water and for a colour the
// planet's data names: those stay in their own hue at every depth.
float BbtsShallowLift(float3 hue)
{
    float most = max(max(hue.r, max(hue.g, hue.b)), 1e-3);
    return smoothstep(0.0, 0.35, (hue.g - hue.r) / most) * smoothstep(0.7, 1.0, hue.b / max(hue.g, 1e-3)) * (1.0 - saturate(_Sc_LookSea.x));
}

// The hue the shallows send back `way` metres down. Blue water runs from green over turquoise into its own blue: yellow sand
// mixed with blue at once is grey.
float3 BbtsShallowHue(float3 hue, float way)
{
    float lift = BbtsShallowLift(hue);
    return float3(hue.r, max(hue.g, lift * hue.b), hue.b * (1.0 - 0.55 * lift * (1.0 - saturate(way / 3.0))));
}

// The bed seen through `way` metres: at its own brightness it runs into the shallows' hue. A block's depth still shows sand
// as sand; the hue never outshines the bed's brightest channel by much, or a pure one would glow.
float3 BbtsShallowBed(float3 bed, float3 shallowHue, float way)
{
    float same = dot(bed, BBTS_LUM) / max(dot(shallowHue, BBTS_LUM), 1e-3);
    float most = 1.25 * max(bed.r, max(bed.g, bed.b)) / max(max(shallowHue.r, max(shallowHue.g, shallowHue.b)), 1e-3);
    return lerp(bed, shallowHue * min(same, most), lerp(0.74, 0.92, smoothstep(0.7, 2.2, way)) * (1.0 - exp(-pow(0.56 * max(way, 0.0), 1.5))));
}

// The water's own light in the shallows: what the bed throws back brightens it, in the shallows' hue.
float3 BbtsShallowBody(float3 body, float3 shallowHue, float near)
{
    float3 turned = shallowHue * (dot(body, BBTS_LUM) / max(dot(shallowHue, BBTS_LUM), 1e-3));
    return lerp(body, turned, 0.6 * near) * (1.0 + 1.1 * near);
}

// 1 on flat ground, 0 on a block's side. Blocks stand on whole numbers, so the bed's own position tells the two apart: ground
// is nearer to a whole height than to a block's side. Laid on the walls from above, the web of light ran down them in streaks.
// On a block's border the two are equally near: `turn` = where it goes from 0 to 1 there, in tolerances. (-1, 1) halves flat
// ground along every border, a grid of thin lines under a dense web; below zero the ground is whole and only a thin strip of a
// wall at its joints counts as ground.
float BbtsFlatBed(float3 bedWp, float eyeDist, float2 turn)
{
    float3 off = abs(bedWp - round(bedWp));
    return smoothstep(turn.x, turn.y, (min(off.x, off.z) - off.y) / (0.012 + 0.0015 * eyeDist));
}

// Where the sun's light gathers under moving water: 1 = as bright as without water, more on the threads, less in the meshes
// between them (the mean stays near 1, about a tenth more from 1.5 m on, so the bed is not lit up as a whole). Each wavelet is a lens. Six of them, 0.6 to 1.35 m
// long, bend the light sideways; one step back along that bend finds the spot of the surface the light at `p` came through,
// and how tightly the light is squeezed there is its brightness. That gives closed meshes with bright knots, as on the floor
// of a pool, which a sum of two noises does not. `focus` = how far the light has been bent: little in a hand of water. No
// texture, no loop.
float BbtsLightWeb(float2 p, float t, float focus)
{
    // The meshes are bent a little, so the six directions never line up into a lattice.
    float2 q = p + 0.35 * sin(p.yx * float2(0.63, 0.71) + t * float2(0.13, -0.11))
                 + 0.20 * sin(p.yx * float2(1.7, 1.5) + p * float2(0.4, -0.5));
    const float3 kxA = float3(4.553, 1.649, -3.435), kzA = float3(0.968, 5.752, 3.952);
    const float3 kxB = float3(6.685, -2.317, -7.239), kzB = float3(5.609, 10.036, 2.213);
    float3 runA = t * float3(0.947, 1.073, 1.004) + float3(0.0, 1.7, 3.4);
    float3 runB = t * float3(1.296, 1.408, 1.207) + float3(5.1, 6.8, 8.5);

    float3 sA = sin(q.x * kxA + q.y * kzA + runA);
    float3 sB = sin(q.x * kxB + q.y * kzB + runB);
    q -= focus * float2(dot(sA, float3(0.210, 0.041, -0.113)) + dot(sB, float3(0.048, -0.011, -0.076)),
                        dot(sA, float3(0.045, 0.145, 0.130)) + dot(sB, float3(0.041, 0.047, 0.023)));

    float3 cA = cos(q.x * kxA + q.y * kzA + runA);
    float3 cB = cos(q.x * kxB + q.y * kzB + runB);
    float xx = 1.0 + focus * (dot(cA, float3(0.957, 0.068, 0.387)) + dot(cB, float3(0.323, 0.025, 0.549)));
    float zz = 1.0 + focus * (dot(cA, float3(0.043, 0.832, 0.513)) + dot(cB, float3(0.227, 0.475, 0.051)));
    float xz = focus * (dot(cA, float3(0.203, 0.238, -0.446)) + dot(cB, float3(0.271, -0.110, -0.168)));
    return 1.0 / max(abs(xx * zz - xz * xz), 0.12);
}

// How strongly the web lies on the bed at this pixel, 0 = not at all: from a hand of water on, dying away down to 7 m, on flat
// ground, and only while its threads are wider than a pixel — farther out they shimmered. `down` = the eye's way down.
float BbtsLightWebShare(float deep, float way, float eyeDist, float down)
{
    float pixel = eyeDist * 2.0 / (max(abs(UNITY_MATRIX_P._m11), 0.1) * max(_ScaledScreenParams.y, 1.0)) / max(down, 0.05);
    return smoothstep(0.02, 0.35, deep) * exp(-0.22 * deep) * (1.0 - smoothstep(3.5, 7.0, way))
        * (1.0 - smoothstep(0.10, 0.35, pixel));
}

// Lays the web on the bed: the threads half in the bed's colour and half in plain light, in the sun's hue, so on sand they are
// pale gold and not the sand once more in orange; the meshes between them a little darker than the bed.
float3 BbtsWebOnBed(float3 bed, float3 bedWp, float deep, float t, float share, float3 sunLight)
{
    float web = BbtsLightWeb(bedWp.xz, t, 0.42 * (0.55 + 0.45 * smoothstep(0.0, 1.5, deep)));
    float turn = clamp(web - 1.0, -0.45, 2.4) * share;
    float3 sunHue = lerp(float3(1.0, 1.0, 1.0), sunLight / max(max(sunLight.r, max(sunLight.g, sunLight.b)), 1e-3), 0.8);
    float3 pale = 0.6 * bed + 0.4 * dot(bed, BBTS_LUM);
    return bed * (1.0 + min(turn, 0.0)) + pale * sunHue * max(turn, 0.0);
}

// The thin line where water meets a wall or anything that breaks its surface, 0..1: it laps, now wider and now narrower along
// the shore, and stays about a pixel and a half wide with distance. `behind` = the metres of water behind the surface.
float BbtsLapLine(float2 p, float t, float behind, float eyeDist, float froth)
{
    float lap = BbtsNoise2(p * 0.7 + float2(-0.10 * t, 0.13 * t)).x;
    float wide = 0.10 + 0.30 * lap + 0.004 * eyeDist;
    return (1.0 - smoothstep(0.15 * wide, wide, behind)) * lerp(0.55 + 0.6 * froth, 1.0, saturate(eyeDist / 40.0));
}

#endif
