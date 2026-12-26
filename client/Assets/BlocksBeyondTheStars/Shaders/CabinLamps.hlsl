// Blocks Beyond the Stars — the lamps of a parked ship's cabin as lamps (CabinLamps.cs; desktop, Medium and High).
//
// The baked light runs evenly through a room that small: it goes from cell to cell and keeps only the strongest lamp. Here the up
// to eight lamps nearest to the eye light by their distance and from their side, so there is a pool under each and it gets darker
// toward the corners. A lamp behind a wall is known by the baked light, without a ray: a point the lamp can reach has at least
// the level the lamp alone would leave there. The baked light itself stays as a rest, the light the walls throw back.
// Low, Potato and both kinds of browser tab have none of this.
#ifndef BBTS_CABIN_LAMPS_INCLUDED
#define BBTS_CABIN_LAMPS_INCLUDED

#include "DesktopSwitch.hlsl"

// x = how many lamps (0 = the former light), y = the share of the baked light that stays beside them, z = how strong the light
// line at the foot of the walls is, w = the height of the deck in the world.
BBTS_FINE_SWITCH(float4, _Sc_CabinLamps);

#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU) && !defined(BBTS_PLAIN_BLOCKS)
#define BBTS_CABIN_LAMPS 1
// A real branch around what only a cabin needs, so that the world outside does not pay for it. The short version stays as it is.
#define BBTS_CABIN_BRANCH UNITY_BRANCH

float4 _Sc_CabinLampPos[8]; // xyz = the middle of the glowing underside (world), w = the baked level the lamp alone has there
float4 _Sc_CabinLampCol[8]; // rgb = the light it gives (linear, with its strength), w = the radius of its lens

struct BbtsCabinLit
{
    float3 direct; // what the albedo is multiplied with
    float3 way;    // the ways to the lamps, each as long as its light is strong
    float best;    // the baked level the strongest of these lamps alone would leave here
};

// The baked light's own level, 0..1 (ChunkMesher.DisplayLight turned its hue to linear and lifted it up to 1.5 times).
float BbtsBakedLevel(float3 bl)
{
    const float3 w = float3(0.2126, 0.7152, 0.0722);
    float top = max(bl.r, max(bl.g, bl.b));
    float3 hue = bl / max(top, 1e-4);
    return saturate(top / clamp(dot(sqrt(hue), w) / max(dot(hue, w), 1e-4), 1.0, 1.5));
}

// What lamp `at` alone would leave of the baked light at `q`: a ninth less for every cell on the way. Under and beside the lamp the
// value at a corner is the mean of its cells, so half a cell always counts.
float BbtsLampLevel(float4 at, float3 q)
{
    float3 off = abs(at.xyz - q);
    return at.w - (max(off.x, 0.5) + max(off.z, 0.5) + max(at.y - q.y, 0.0)) / 9.0;
}

// How surely the lamp sees the place: `level` is the baked light that is really there.
float BbtsLampSeen(float level, float expected)
{
    return saturate((level - expected) * 7.0 + 1.4) * saturate(level * 6.0); // no baked light at all: a wall, however dim the lamp is
}

// The lamps at `p` on a surface with the normal `n`. `q` = half a block in front of it, `level` = the baked level there (1 = no wall
// is asked for: a model has no baked light).
BbtsCabinLit BbtsCabinLamps(float3 p, float3 n, float3 q, float level)
{
    BbtsCabinLit lit;
    lit.direct = float3(0.0, 0.0, 0.0);
    lit.way = float3(0.0, 0.0, 0.0);
    lit.best = 0.0;
    int count = (int)min(_Sc_CabinLamps.x, 8.0);
    [loop]
    for (int k = 0; k < 8; k++)
    {
        if (k >= count)
        {
            break;
        }

        float3 d = _Sc_CabinLampPos[k].xyz - p;
        float r2 = max(dot(d, d), 1e-3);
        d *= rsqrt(r2);
        float ends = saturate(1.0 - r2 * r2 / 625.0); // softly dark at five metres
        float light = saturate(dot(n, d)) * (0.25 + 0.75 * saturate(d.y)) * ends * ends / (r2 + 1.0); // it shines down more than aside
        float expected = BbtsLampLevel(_Sc_CabinLampPos[k], q);
        light *= BbtsLampSeen(level, expected);
        lit.direct += _Sc_CabinLampCol[k].rgb * light;
        lit.way += d * (light * _Sc_CabinLampCol[k].g);
        lit.best = max(lit.best, expected);
    }

    return lit;
}

// The lamps in a polished floor, for the tier without a picture of the room: round spots where the mirrored ray `R` meets the height of
// the lens, wider and weaker the rougher the plate is and the farther the ray goes.
float3 BbtsCabinMirror(float3 p, float3 R, float3 q, float level, float rough)
{
    float3 seen = float3(0.0, 0.0, 0.0);
    int count = (int)min(_Sc_CabinLamps.x, 8.0);
    [loop]
    for (int k = 0; k < 8; k++)
    {
        if (k >= count)
        {
            break;
        }

        float far = max(_Sc_CabinLampPos[k].y - p.y, 0.0) / max(R.y, 0.05);
        float2 off = p.xz + R.xz * far - _Sc_CabinLampPos[k].xz;
        float lens = _Sc_CabinLampCol[k].w;
        float soft = 0.10 + 0.35 * rough * far;
        float spot = (1.0 - smoothstep(lens, lens + soft, length(off))) * lens / (lens + 0.5 * soft);
        seen += _Sc_CabinLampCol[k].rgb * (spot * BbtsLampSeen(level, BbtsLampLevel(_Sc_CabinLampPos[k], q)));
    }

    return seen;
}

// How much a face is a polished plate one walks on (`mat` = gloss, metal, shade, glow): the pads of the stations count as much as bare
// steel, the cargo floor not at all.
float BbtsCabinPlate(float4 mat, float3 gN)
{
    return mat.a < 0.1 ? smoothstep(0.20, 0.35, mat.g) * smoothstep(0.5, 0.9, gN.y) : 0.0;
}

// The thin light line at the foot of a wall: how much of a pixel of the height `px` it covers at `high` above the deck. Far off, where
// it is thinner than a pixel, it grows weaker instead of flickering.
float BbtsCabinLine(float high, float px)
{
    return saturate((min(high + 0.5 * px, 0.10) - max(high - 0.5 * px, 0.05)) / px);
}
#else
#define BBTS_CABIN_BRANCH
#define BbtsCabinPlate(mat, gN) 0.0
#endif

#endif
