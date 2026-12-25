// The material of the blocks close to the player: the fine relief of natural faces, the calmer joints and the soft patches of
// open ground, and the wear of metal. Included by BlockAtlas only, after LookSurface.hlsl (it needs its noise with a slope and
// the tile card's texture). Everything here is switched by _Sc_LookNear: at 0 (Low, Potato, the browser, phones and with the
// measurement switch) only the tile card is read, as it was before, and the picture is the plain one to the bit.
#ifndef BBTS_NEAR_SURFACE_INCLUDED
#define BBTS_NEAR_SURFACE_INCLUDED

#if defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU) || defined(BBTS_PLAIN_BLOCKS)
// The browser, Low and Potato never draw any of it, so there the compiler gets to know the zeros and leaves the code out.
static const float4 _Sc_LookNear = float4(0.0, 0.0, 0.0, 0.0);
static const float _Sc_LookNearFine = 0.0;
#else
float4 _Sc_LookNear;     // GameLook.Near.cs: x = the relief's strength, y = how calm the joints of flat ground are, z = the ground patches' share right before the eye, w = the wear of metal
float  _Sc_LookNearFine; // 1 on High: every octave, the scratches and the brushed mirror; 0 = the short version (Medium)
#endif

// What the atlas knows of the tile at `uv` (BlockTextureAtlas.Surfaces.cs): r = who drew it (BbtsTileMask), g = its material,
// b = how much lighter or darker the tile is than its block's own (the ground variants).
float4 BbtsTileCard(float2 uv)
{
    return LOAD_TEXTURE2D_LOD(_Sc_LookTileMask, (int2)(uv * 32.0), 0);
}

// The materials of the card, as NearSurface in Client.Core counts them. What lies above the grown ground has no relief: a tile with a
// picture on it, or no card at all.
#define BBTS_NEAR_SAND 1.0
#define BBTS_NEAR_SOIL 2.0
#define BBTS_NEAR_ROCK 3.0
#define BBTS_NEAR_SNOW 4.0
#define BBTS_NEAR_BARK 5.0
#define BBTS_NEAR_SMOOTH_BARK 6.0
#define BBTS_NEAR_PLANK 7.0
#define BBTS_NEAR_ORE 8.0
#define BBTS_NEAR_TURF 9.0
#define BBTS_NEAR_PICTURE 10.0

float BbtsNearKind(float4 card)
{
    float kind = floor(card.g * 255.0 + 0.5);
    return kind > BBTS_NEAR_TURF ? 0.0 : kind;
}

// 1 on loose or grown ground, whose tile shows no more than its grain: there the printed picture may fade with distance.
float BbtsNearLoose(float kind)
{
    return (kind > 0.5 && kind < 2.5) || abs(kind - BBTS_NEAR_SNOW) < 0.5 || abs(kind - BBTS_NEAR_TURF) < 0.5 ? 1.0 : 0.0;
}

// The brightness of the tile against its block's own tile (1 = the same).
float BbtsTileTone(float4 card)
{
    return 1.0 + (floor(card.b * 255.0 + 0.5) - 128.0) / 512.0;
}

// How far a pattern of `size` metres can be drawn where a pixel is `px` metres wide: whole at six pixels, gone before it is two
// small. So nothing crawls when one walks, and flat ground runs out of its grain slowly instead of in a ring.
float BbtsNearFit(float size, float px)
{
    return saturate((size / max(px, 1e-5) - 1.8) * 0.25);
}

// The grain of a natural face (BbtsLookGrain in AtmosphereCommon) where the relief is drawn: the same three octaves, but each ends where a
// pixel is too wide for it. Fading with the distance alone, the grain came back in full behind the relief, and a ring of speckle walked
// along with the player.
float BbtsNearGrain(float3 p, float amount, float eyeDist, float px)
{
    amount *= 1.0 - smoothstep(10.0, 28.0, eyeDist);
    if (amount <= 0.001)
    {
        return 1.0;
    }

    float mottle = (BbtsValueNoise(p * 5.0) - 0.5) * BbtsNearFit(0.2, px);
    float fine = (BbtsValueNoise(p * 37.0) - 0.5) * BbtsNearFit(0.027, px);
    float pore = lerp(0.14, step(0.86, BbtsHash3(floor(p * 23.0))), BbtsNearFit(0.0435, px)); // toward its mean, so the ground stays as bright
    return 1.0 + amount * (0.16 * mottle + 0.11 * fine - 0.10 * pore);
}

struct BbtsNear
{
    float2 slope;  // how the surface rises along the pattern's two axes
    float tone;    // what the colour gains or loses
    float pit;     // 0..1 = how deep the point lies in a hollow
    float polish;  // what the gloss gains or loses
};

// Where the relief ends. Grain, crumbs and ripples belong to the first steps; the humps and a cliff's layers run out farther off, or the
// player would stand on an island of detail. x = what is left of the small forms at `eyeDist` metres, y = of the big ones.
float2 BbtsNearShare(float eyeDist)
{
    return _Sc_LookNearFine > 0.5
        ? 1.0 - smoothstep(float2(6.0, 12.0), float2(14.0, 30.0), eyeDist.xx)
        : 1.0 - smoothstep(float2(5.0, 8.0), float2(10.0, 14.0), eyeDist.xx);
}

// Adds one octave of bumps: `n` = BbtsNoise2, `steep` = its slope, `shade` = its tone, `w` = how much of it can be seen.
void BbtsNearAdd(inout BbtsNear o, float3 n, float steep, float shade, float w)
{
    o.slope += n.yz * (steep * w);
    o.tone += (n.x - 0.5) * (shade * w);
}

// Sand: flat dents, grain, and here and there the wind's ripples. The ripples come in fields a few metres wide with smooth sand between
// them, turn slowly from place to place, stand closer here and wider there, and a crest breaks off after a hand or two: even
// lines side by side read as corduroy, not as wind.
void BbtsNearSand(inout BbtsNear o, float2 p, float px, float2 share, float up, bool fine)
{
    float3 dent = BbtsNoise2(p * 2.0);
    BbtsNearAdd(o, dent, 0.11, 0.08, share.y * BbtsNearFit(0.5, px));
    UNITY_BRANCH if (share.x > 0.0)
    {
        float3 grain = BbtsNoise2(p * 32.0);
        float w = share.x * BbtsNearFit(0.03125, px);
        BbtsNearAdd(o, grain, 0.14, 0.10, w);
        o.pit += 0.35 * (1.0 - smoothstep(0.08, 0.30, grain.x)) * w; // in the shade the hollows alone show the grain
        UNITY_BRANCH if (fine)
        {
            const float2 wind = float2(0.88, 0.47);
            float field = BbtsNoise2(p * 0.13 + float2(3.1, 7.7)).x;
            float bend = BbtsNoise2(p * 0.41 + float2(11.3, 1.9)).x;
            float crest = BbtsNoise2(float2(1.9 * p.x + 0.7 * p.y, 1.6 * p.y - 0.6 * p.x)).x;
            float blown = smoothstep(0.50, 0.78, 0.62 * field + 0.38 * bend + 0.10) * lerp(0.35, 1.15, crest) * up * share.x * BbtsNearFit(0.125, px);
            float phase = dot(p, wind) * 44.0 + 46.0 * field + 17.0 * bend + 3.0 * (dent.x - 0.5);
            o.slope += wind * (0.060 * cos(phase) * blown);
            o.tone += 0.022 * sin(phase) * blown;
            BbtsNearAdd(o, BbtsNoise2(p * 64.0 + 9.0), 0.08, 0.08, share.x * BbtsNearFit(0.015625, px));
        }
    }
}

// Earth: soft humps, on them crumbs of a hand's breadth with dark gaps between them, and grain.
void BbtsNearSoil(inout BbtsNear o, float2 p, float px, float2 share, bool fine)
{
    float3 hump = BbtsNoise2(p * 2.0 + float2(5.0, 0.0));
    BbtsNearAdd(o, hump, 0.10, 0.08, share.y * BbtsNearFit(0.5, px));
    UNITY_BRANCH if (share.x > 0.0)
    {
        float3 crumb = BbtsNoise2(p * 8.0 + hump.x * float2(0.5, -0.5));
        float w = share.x * BbtsNearFit(0.125, px);
        BbtsNearAdd(o, crumb, 0.11, 0.08, w);
        o.pit += 0.4 * (1.0 - smoothstep(0.12, 0.42, crumb.x)) * w;
        UNITY_BRANCH if (fine)
        {
            float3 grain = BbtsNoise2(p * 32.0);
            w = share.x * BbtsNearFit(0.03125, px);
            BbtsNearAdd(o, grain, 0.10, 0.08, w);
            o.pit += 0.4 * (1.0 - smoothstep(0.05, 0.22, grain.x)) * w;
        }
    }
}

// Rock's walls: the layers it was laid down in. They follow the height in the world, so one layer runs through a whole cliff and
// round its corners; each is a little lighter or darker than the next, bulges a little, and is parted from it by a groove that
// comes and goes.
void BbtsNearLayers(inout BbtsNear o, float2 p, float w, bool fine)
{
    float at = p.y * 4.0 + 1.5 * BbtsNoise2(p * float2(0.5, 1.0) + float2(1.7, 0.0)).x;
    float layer = floor(at);
    float own = BbtsHash2(float2(layer, 3.0));
    float inside = at - layer;
    float gap = inside < 0.5 ? inside : inside - 1.0;
    float t = saturate(abs(gap) / 0.17);
    float groove = 1.0 - t * t * (3.0 - 2.0 * t);
    float open = 0.45 + 0.55 * own;
    if (fine)
    {
        open *= smoothstep(0.32, 0.62, BbtsNoise2(float2(p.x * 2.0 + own * 31.0, layer * 1.7)).x);
    }

    o.slope.y += (1.26 * t * (1.0 - t) * (gap < 0.0 ? -1.0 : 1.0) * open - 0.16 * (inside - 0.5)) * w;
    o.pit += 0.8 * groove * open * w;
    o.tone += (0.13 * (own - 0.5) - 0.05 * groove * open) * w;
}

// Rock: rough humps, chips on its tops, layers on its walls (`wall` 1), and grain. Single grains are polished and flash as one walks by.
void BbtsNearRock(inout BbtsNear o, float2 p, float px, float2 share, float wall, bool fine)
{
    UNITY_BRANCH if (wall > 0.5)
    {
        BbtsNearLayers(o, p, share.y * BbtsNearFit(0.125, px), fine);
    }

    float3 hump = BbtsNoise2(p * 4.0 + float2(3.0, 7.0));
    float w = share.y * BbtsNearFit(0.25, px);
    BbtsNearAdd(o, hump, 0.13, 0.10, w);
    o.polish += 0.10 * (hump.x - 0.5) * w;
    UNITY_BRANCH if (fine && share.x > 0.0)
    {
        if (wall < 0.5)
        {
            float3 chip = BbtsNoise2(p * 8.0 + float2(3.0, 7.0));
            w = share.x * BbtsNearFit(0.125, px);
            BbtsNearAdd(o, chip, 0.09, 0.0, w);
            o.pit += 0.35 * (1.0 - smoothstep(0.10, 0.40, chip.x)) * w;
        }

        float3 grain = BbtsNoise2(p * 24.0);
        w = share.x * BbtsNearFit(0.041667, px);
        BbtsNearAdd(o, grain, 0.13, 0.10, w);
        o.polish += 0.26 * smoothstep(0.72, 0.90, grain.x) * w;
    }
}

// Snow: drifts and soft hollows, hardly any grain.
void BbtsNearSnow(inout BbtsNear o, float2 p, float px, float2 share, bool fine)
{
    BbtsNearAdd(o, BbtsNoise2(p * 2.0), 0.14, 0.03, share.y * BbtsNearFit(0.5, px));
    UNITY_BRANCH if (share.x > 0.0)
    {
        BbtsNearAdd(o, BbtsNoise2(p * 8.0), 0.08, 0.02, share.x * BbtsNearFit(0.125, px));
        UNITY_BRANCH if (fine)
        {
            BbtsNearAdd(o, BbtsNoise2(p * 32.0), 0.05, 0.02, share.x * BbtsNearFit(0.03125, px));
        }
    }
}

// Bark: ridges along the trunk with deep furrows between them.
void BbtsNearBark(inout BbtsNear o, float2 p, float px, float2 share, bool fine)
{
    float3 ridge = BbtsNoise2(p * float2(16.0, 1.6));
    float w = share.y * BbtsNearFit(0.0625, px);
    o.slope += ridge.yz * float2(0.26, 0.03) * w;
    o.tone += 0.06 * (ridge.x - 0.5) * w;
    o.pit += 0.55 * (1.0 - smoothstep(0.15, 0.45, ridge.x)) * w;
    UNITY_BRANCH if (fine && share.x > 0.0)
    {
        float3 fibre = BbtsNoise2(p * float2(40.0, 6.0) + float2(3.0, 0.0));
        w = share.x * BbtsNearFit(0.025, px);
        o.slope += fibre.yz * float2(0.16, 0.03) * w;
        o.tone += 0.12 * (fibre.x - 0.5) * w;
    }
}

// Planks: fibres along the board, two widths of them. Sawn wood is nearly flat.
void BbtsNearPlank(inout BbtsNear o, float2 p, float px, float2 share, bool fine)
{
    float3 band = BbtsNoise2(p * float2(1.3, 9.0) + float2(4.0, 0.0));
    float w = share.y * BbtsNearFit(0.111, px);
    o.slope.y += 0.05 * band.z * w;
    o.tone += 0.08 * (band.x - 0.5) * w;
    UNITY_BRANCH if (fine && share.x > 0.0)
    {
        float3 fibre = BbtsNoise2(p * float2(2.0, 32.0));
        w = share.x * BbtsNearFit(0.03125, px);
        o.slope.y += 0.06 * fibre.z * w;
        o.tone += 0.10 * (fibre.x - 0.5) * w;
    }
}

// The fine relief of a natural face at the place `p` (metres along its two axes). `share` = BbtsNearShare, `up` = 1 on a top, 0 on a wall.
BbtsNear BbtsNearRelief(float kind, float2 p, float px, float2 share, float up)
{
    BbtsNear o = (BbtsNear)0;
    bool fine = _Sc_LookNearFine > 0.5;
    // Real branches: a face pays for its own material alone.
    UNITY_BRANCH if (kind < 1.5)
    {
        BbtsNearSand(o, p, px, share, up, fine);
    }
    else UNITY_BRANCH if (kind < 2.5)
    {
        BbtsNearSoil(o, p, px, share, fine);
    }
    else UNITY_BRANCH if (kind < 3.5)
    {
        BbtsNearRock(o, p, px, share, 1.0 - up, fine);
    }
    else UNITY_BRANCH if (kind < 4.5)
    {
        BbtsNearSnow(o, p, px, share, fine);
    }
    else UNITY_BRANCH if (kind < 6.5)
    {
        BbtsNearBark(o, p, px, share, fine);
    }
    else UNITY_BRANCH if (kind < 7.5)
    {
        BbtsNearPlank(o, p, px, share, fine);
    }
    else UNITY_BRANCH if (kind < 8.5)
    {
        BbtsNearRock(o, p, px, share, 0.0, fine); // no layers: the ore's own grains are the picture
    }
    else
    {
        BbtsNearSoil(o, p, px, share, false); // grown ground: its blades cover the grain
    }

    // The smooth bark of a pale trunk, the ore and the grown ground take a part of it.
    float part = kind > 8.5 ? 0.6 : kind > 7.5 ? 0.55 : abs(kind - BBTS_NEAR_SMOOTH_BARK) < 0.5 ? 0.35 : 1.0;
    o.slope *= part;
    o.tone *= part;
    o.pit *= part;
    o.polish *= part;
    return o;
}

// True for a mesh that lies on the world's grid of chunks, as the ground's does: its pattern may follow the place in the world. A wagon, a
// ship and a lift take the place in their own mesh instead, or the pattern would slide over them as they move.
bool BbtsNearRests()
{
    float3 at = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23) / 16.0;
    return all(abs(frac(at + 0.5) - 0.5) < 0.0001) && UNITY_MATRIX_M._m00 > 0.9999 && UNITY_MATRIX_M._m11 > 0.9999;
}

// What is left of the joint between two natural blocks in one plane. `ground` = 1 on flat ground: whole before one's feet and almost nine
// tenths of it from eight metres on, so the blocks can be counted wherever one can reach them and the land stays a land of blocks:
// at seven tenths a savanna's sand was smooth plastic.
// Far out, where the joints lie close together, a field of them would read as a tiled floor: there half is left, and beyond that
// a joint is thinner than a pixel and fades by itself. A wall keeps a little more near by. Free edges and steps are not touched
// (BbtsBlockForm).
float BbtsNearJoint(float ground, float eyeDist)
{
    float level = 1.0 - 0.13 * smoothstep(2.5, 8.0, eyeDist) - 0.37 * smoothstep(25.0, 70.0, eyeDist);
    float wall = 0.85 - 0.30 * smoothstep(8.0, 40.0, eyeDist);
    return lerp(1.0, lerp(wall, level, ground), saturate(_Sc_LookNear.y));
}

// A plain of crystal seen from above is one body of stone with light in it: clear and deep in one place, frosted and a little paler in
// the next, in areas of several metres that run on over the blocks. As a field of glowing tiles it was a flat, glaring floor.
// Returns the colour, w = how frosted the place is.
float4 BbtsCrystalPlain(float3 albedo, float2 p)
{
    float wide = BbtsNoise2(p * 0.13 + 17.0).x;
    float small = BbtsNoise2(p * 0.47 + 1.5 * wide).x;
    float rime = smoothstep(0.22, 0.74, 0.62 * wide + 0.38 * small);
    albedo = lerp(albedo, dot(albedo, float3(0.2126, 0.7152, 0.0722)).xxx, 0.17); // a whole world of one pure hue glares
    float most = max(max(albedo.r, max(albedo.g, albedo.b)), 0.02);
    // The two lie close together: far apart they were clouds of blue on the ground, without any tie to its blocks.
    float3 clear = lerp(albedo, albedo * albedo / most, 0.24) * 0.98;
    float3 frosted = lerp(albedo, dot(albedo, float3(0.2126, 0.7152, 0.0722)).xxx, 0.06) * 1.04;
    return float4(lerp(clear, frosted, rime), rime);
}

// Large, soft patches of lighter and darker ground, the same ones the far land draws (FarTerrain.shader), so that near and far meet
// without a seam: `near` = 1 around the player … 0 where the streamed blocks end (BbtsNearWater). Around the player they are weaker
// and lean from warm to cool with the smaller ones. The place in the noise follows the block alone, never the camera, or the
// patches would slide over the land as one walks: a top has the far land's own place, and a wall (`up` = the normal's y) shifts with the
// height, or a cliff would wear upright stripes.
float3 BbtsGroundPatches(float3 wp, float up, float near)
{
    float2 at = wp.xz + (abs(up) > 0.6 ? 0.0 : wp.y) * float2(0.8, 0.6);
    float wide = BbtsNoise2(at / 37.0).x;
    float small = BbtsNoise2(at.yx / 11.0 + 4.7).x;
    float tone = 0.44 * (wide * 0.6 + small * 0.4 - 0.5) * lerp(1.0, _Sc_LookNear.z, near);
    float warm = 0.10 * (small - 0.5) * _Sc_LookNear.z * near;
    return 1.0 + tone + float3(warm, 0.0, -warm);
}

// One set of fine scratches running along x of `q`: a few cells of a narrow lattice hold one each, thin at both ends.
float BbtsScratch(float2 q, float px)
{
    q *= float2(1.7, 22.0);
    float2 cell = floor(q);
    float h = BbtsHash2(cell);
    float2 f = q - cell;
    float stroke = 1.0 - smoothstep(0.02, 0.07, abs(f.y - 0.2 - 0.6 * frac(h * 57.31)));
    float reach = smoothstep(0.0, 0.25, f.x) * (1.0 - smoothstep(0.55, 1.0, f.x));
    return step(0.93, h) * stroke * reach * BbtsNearFit(0.006, px);
}

// The wear of a metal face at `p` (metres along the tile's axes, the brush runs along x): x = what the gloss gains or loses, y = what the
// colour does. Rows of the brush, broad dull patches as on a plate people touch and walk on, seams that hold dirt (`hollow` 0..1), rounded
// edges rubbed bright (`edge` 0..1) and close to the eye a few scratches. A plate's mean gloss stays its block's own: the rest between the
// dull patches (0.058 is what they take on average) shines a little more, or every wall and deck would mirror less than before.
float2 BbtsMetalWear(float2 p, float px, float edge, float hollow, float eyeDist)
{
    float dull = (0.058 - 0.17 * smoothstep(0.42, 0.80, BbtsNoise2(p * 1.3 + 9.0).x)) * BbtsNearFit(0.77, px);
    float rows = (BbtsNoise2(p * float2(0.7, 14.0) + float2(5.0, 0.0)).x - 0.5) * BbtsNearFit(0.0714, px);
    float2 wear = float2(dull + 0.13 * rows, 0.04 * rows);
    UNITY_BRANCH if (_Sc_LookNearFine > 0.5)
    {
        float brush = (BbtsNoise2(p * float2(1.5, 64.0)).x - 0.5) * BbtsNearFit(0.015625, px);
        wear += brush * float2(0.24, 0.07);
        UNITY_BRANCH if (eyeDist < 5.0)
        {
            float cut = max(BbtsScratch(float2(0.94 * p.x + 0.34 * p.y, 0.94 * p.y - 0.34 * p.x), px),
                            BbtsScratch(float2(0.80 * p.x - 0.60 * p.y, 0.80 * p.y + 0.60 * p.x) + 7.0, px));
            wear += cut * float2(0.10, 0.12); // seen by its tone: a hairline with much gloss would flash as one walks by
        }
    }

    wear.x += 0.16 * edge - 0.12 * hollow;
    wear.y += 0.10 * edge - 0.05 * hollow;
    return wear * _Sc_LookNear.w;
}

// The gloss of a face with its wear or its polished grains. It stays within what still reads as that material: never matt, and no more
// than 0.80, for from there on the sun's glint grows many times over (18 at 0.80, 137 at 0.92) and thin bright spots would blink.
float BbtsNearGloss(float gloss, float change)
{
    return clamp(gloss + change, min(gloss, 0.18), max(gloss, 0.80));
}

#endif
