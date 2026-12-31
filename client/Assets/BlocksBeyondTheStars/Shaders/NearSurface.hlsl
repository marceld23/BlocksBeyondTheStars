// The material of the blocks close to the player: the form of natural faces, the calmer joints and the soft patches of
// open ground, and the wear of metal. Included by BlockAtlas only, after LookSurface.hlsl (it needs its noise with a slope and
// the tile card's texture). Everything here is switched by _Sc_LookNear: at 0 (Low, Potato, the browser, phones and with the
// measurement switch) only the tile card is read, as it was before, and the picture is the plain one to the bit.
#ifndef BBTS_NEAR_SURFACE_INCLUDED
#define BBTS_NEAR_SURFACE_INCLUDED

// The browser, Low and Potato never draw any of it, so there the compiler gets to know the zeros and leaves the code out.
#include "DesktopSwitch.hlsl"
BBTS_FINE_SWITCH(float4, _Sc_LookNear);    // GameLook.Near.cs: x = the relief's strength, y = how calm the joints of flat ground are, z = the ground patches' share right before the eye, w = the wear of metal
BBTS_FINE_SWITCH(float, _Sc_LookNearFine); // 1 on High: the forms reach farther, metal has scratches and a brushed mirror; 0 = Medium

// What the atlas knows of the tile at `uv` (BlockTextureAtlas.Surfaces.cs): r = who drew it (BbtsTileMask), g = its material,
// b = how much lighter or darker the tile is than its block's own (the ground variants).
float4 BbtsTileCard(float2 uv)
{
    return LOAD_TEXTURE2D_LOD(_Sc_LookTileMask, (int2)(uv * 32.0), 0);
}

// The materials of the card, as NearSurface in Client.Core counts them. A tile with a picture on it has no relief.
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
#define BBTS_NEAR_ICE 11.0
#define BBTS_NEAR_CRYSTAL 12.0
#define BBTS_NEAR_LAYERED_ROCK 13.0
#define BBTS_NEAR_COARSE_ROCK 14.0

float BbtsNearKind(float4 card)
{
    float kind = floor(card.g * 255.0 + 0.5);
    return abs(kind - BBTS_NEAR_PICTURE) < 0.5 || kind > BBTS_NEAR_COARSE_ROCK ? 0.0 : kind;
}

// 1 on loose or grown ground and on the tops of layered rock, whose tile shows no more than its grain: there the printed picture may
// fade with distance.
float BbtsNearLoose(float kind)
{
    return (kind > 0.5 && kind < 2.5) || abs(kind - BBTS_NEAR_SNOW) < 0.5 || abs(kind - BBTS_NEAR_TURF) < 0.5 || abs(kind - BBTS_NEAR_LAYERED_ROCK) < 0.5 ? 1.0 : 0.0;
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
    UNITY_BRANCH if (amount <= 0.001)
    {
        return 1.0;
    }

    // Real branches: on flat ground a pixel is too wide for the two small octaves from some seven metres on.
    float mottle = 0.0;
    float fine = 0.0;
    float pore = 0.14; // its mean, so the ground stays as bright
    UNITY_BRANCH if (BbtsNearFit(0.2, px) > 0.0)
    {
        mottle = (BbtsValueNoise(p * 5.0) - 0.5) * BbtsNearFit(0.2, px);
        UNITY_BRANCH if (BbtsNearFit(0.0435, px) > 0.0)
        {
            pore = lerp(pore, step(0.86, BbtsHash3(floor(p * 23.0))), BbtsNearFit(0.0435, px));
            UNITY_BRANCH if (BbtsNearFit(0.027, px) > 0.0)
            {
                fine = (BbtsValueNoise(p * 37.0) - 0.5) * BbtsNearFit(0.027, px);
            }
        }
    }

    return 1.0 + amount * (0.16 * mottle + 0.11 * fine - 0.10 * pore);
}

// Where the forms of the materials end: 1 before the eye … 0. The far mips of the pictures have lost their small forms long before,
// so grain and crumbs run out by the size of a pixel, the plates of rock and a cliff's layers by this.
float BbtsNearShare(float eyeDist)
{
    return _Sc_LookNearFine > 0.5 ? 1.0 - smoothstep(12.0, 30.0, eyeDist) : 1.0 - smoothstep(8.0, 14.0, eyeDist);
}

// The forms of ten materials, one picture of 2 x 2 m a layer (SurfaceForms.cs, SurfaceFormMaps in Client.Core): rg = how it rises along
// its two axes as a share of the layer's steepest slope, b = its height about the mean, a = how rough it is as a whole. In the mips
// the slopes level out and a stays, so a far wall is calm and the difference tells how much roughness is no longer drawn.
TEXTURE2D_ARRAY(_Sc_SurfaceForms);
SAMPLER(sampler_trilinear_repeat_aniso4); // an inline one, so nobody has to set it; it is one of the 16 a shader may have

// By material: x = its layer, y = its steepest slope (the height of the relief in metres x SurfaceFormMaps.Steepest), z = how much
// lighter its highest point is than its lowest, w = what is left of all of it on a wall. The wind lays sand and snow on the ground
// alone. The ore's own grains are its picture, and grass covers most of its earth.
#define BBTS_FORM_KINDS 15
static const float4 BbtsFormOf[BBTS_FORM_KINDS] =
{
    float4(0.0, 0.00, 0.00, 0.0), // none
    float4(0.0, 1.30, 0.20, 0.2), // sand
    float4(1.0, 1.05, 0.28, 0.8), // soil
    float4(2.0, 2.20, 0.42, 0.8), // rock
    float4(5.0, 1.10, 0.08, 0.25), // snow
    float4(8.0, 1.45, 0.45, 1.0), // bark
    float4(8.0, 0.45, 0.12, 1.0), // smooth bark
    float4(9.0, 0.50, 0.22, 1.0), // plank
    float4(4.0, 0.75, 0.12, 0.8), // ore
    float4(1.0, 0.55, 0.10, 0.8), // turf
    float4(0.0, 0.00, 0.00, 0.0), // picture
    float4(6.0, 0.65, 0.12, 0.7), // ice
    float4(7.0, 0.42, 0.18, 0.8), // crystal: calm, or its facets are scales and the blocks cannot be counted
    float4(3.0, 1.75, 0.34, 1.0), // layered rock: this is its wall, its top is the row of rock
    float4(4.0, 2.00, 0.38, 0.9)  // coarse rock
};

// By material: how far the painted tile's own light and dark step back where the form stands, or two patterns lie on each other.
// Another colour in it stays (BbtsFormTile). An ore, grass and the boards of a floor are known by their picture; for a single tile the
// card says it (a).
static const float BbtsFormStep[BBTS_FORM_KINDS] = { 0.0, 0.85, 0.80, 0.85, 0.85, 0.70, 0.15, 0.30, 0.0, 0.0, 0.0, 0.75, 0.75, 0.85, 0.80 };

// How far the form of the material stands at this point: 0 on what has none, beyond its reach and on what a player painted. Ore with
// its sheen, ice and crystal count as no natural faces elsewhere.
float BbtsFormShown(float kind, float natural, float held, float mode, float soft, float eyeDist)
{
    bool own = abs(kind - BBTS_NEAR_ORE) < 0.5 || abs(kind - BBTS_NEAR_ICE) < 0.5 || abs(kind - BBTS_NEAR_CRYSTAL) < 0.5;
    return _Sc_LookNear.x > 0.0 && kind > 0.5 ? held * (own && mode < 0.5 ? 1.0 : natural) * (1.0 - soft) * BbtsNearShare(eyeDist) : 0.0;
}

// The tile without its own light and dark, by `share`: every texel comes to the brightness of the tile as a whole. One of nearly the tile's
// own hue is its grain and goes to the mean, one of another hue stays, so moss, a boulder's speckles and tainted earth can still be told.
float3 BbtsFormTile(float3 texel, float3 tileMean, float share)
{
    const float3 w = float3(0.2126, 0.7152, 0.0722);
    float level = dot(tileMean, w);
    float3 even = texel * clamp(level / max(dot(texel, w), 1e-4), 0.4, 2.5);
    even = lerp(tileMean, even, smoothstep(0.15, 0.55, distance(even, tileMean) / max(level, 1e-3)));
    return lerp(texel, even, share);
}

float4 BbtsFormRead(float2 p, float layer, float2 dx, float2 dy)
{
    return SAMPLE_TEXTURE2D_ARRAY_GRAD(_Sc_SurfaceForms, sampler_trilinear_repeat_aniso4, p * 0.5, layer, dx * 0.5, dy * 0.5);
}

// The same without a repeat one could see: areas of several metres each show the picture from another place, and where two of them meet
// the higher stone lies on top. `slow` 0..1 parts the areas; most pixels lie in one of them and need no second read. `free` = the axes
// the picture may be moved along: a cliff's layers keep their height.
float4 BbtsFormFree(float2 p, float layer, float2 dx, float2 dy, float2 free, float slow)
{
    float at = slow * 4.0;
    float area = floor(at);
    float f = at - area;
    float d = 0.5 - abs(f - 0.5); // 0 on the border of two areas
    const float2 step = float2(1.51, 1.14);
    float4 here = BbtsFormRead(p + frac(area * 0.5 * step) * 2.0 * free, layer, dx, dy);
    UNITY_BRANCH
    if (d < 0.12)
    {
        float4 next = BbtsFormRead(p + frac((area + (f > 0.5 ? 1.0 : -1.0)) * 0.5 * step) * 2.0 * free, layer, dx, dy);
        here = lerp(next, here, smoothstep(-0.06, 0.06, d + 0.05 * (here.b - next.b)));
    }

    return here;
}

struct BbtsNear
{
    float2 slope;  // how the surface rises along the pattern's two axes
    float high;    // -0.6..0.6 = how high the point lies over the mean, times what of it is left on a wall
    float tone;    // what the colour gains or loses
    float polish;  // what the gloss gains or loses
    float lost;    // the roughness that is smaller than a pixel, as the mean square of its slope
};

// The form of a natural face at the place `p` (metres along its two axes; dx, dy = how it changes from pixel to pixel).
BbtsNear BbtsNearRelief(float kind, float2 p, float2 dx, float2 dy, bool top)
{
    bool layered = abs(kind - BBTS_NEAR_LAYERED_ROCK) < 0.5;
    float4 of = BbtsFormOf[(int)(layered && top ? BBTS_NEAR_ROCK : kind)];
    float share = top ? 1.0 : of.w;
    float2 slow = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, p / 32.0, 0).gb; // two even maps (CloudNoiseSheet)
    float4 f = BbtsFormFree(p, of.x, dx, dy, float2(1.0, layered && !top ? 0.0 : 1.0), slow.x);
    // The wind's ripples stand in fields: everywhere alike they read as corduroy.
    share *= kind < 1.5 || abs(kind - BBTS_NEAR_SNOW) < 0.5 ? lerp(0.70, 1.10, smoothstep(0.20, 0.60, slow.y)) : 1.0;

    BbtsNear o;
    f.xyz = (f.xyz - 128.0 / 255.0) * float3(255.0 / 127.0, 255.0 / 127.0, 1.0 / 0.75);
    float steep = of.y * share;
    o.slope = f.xy * steep;
    o.high = f.z * share;
    o.tone = o.high * of.z;
    o.polish = kind > 10.5 && kind < 12.5 ? 0.0 : 0.25 * o.tone; // what stands out is rubbed smoother
    o.lost = max(f.w * f.w - dot(f.xy, f.xy), 0.0) * (steep * steep);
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
// the next, in areas of several metres. As a field of glowing tiles it was a flat, glaring floor; with areas that ran on over the
// blocks it was a sheet under clouds. So each block is clear or frosted as a whole: `block` = its middle (x, z), and `near` 1..0 lets
// a single one stand out from its area where one can still tell the blocks apart. Returns the colour, w = how frosted the block is.
float4 BbtsCrystalPlain(float3 albedo, float2 block, float near)
{
    float wide = BbtsNoise2(block * 0.13 + 17.0).x;
    float small = BbtsNoise2(block * 0.47 + 1.5 * wide).x;
    float rime = smoothstep(0.22, 0.74, 0.62 * wide + 0.38 * small + 0.24 * near * (BbtsHash2(block) - 0.5));
    albedo = lerp(albedo, dot(albedo, float3(0.2126, 0.7152, 0.0722)).xxx, 0.17); // a whole world of one pure hue glares
    float most = max(max(albedo.r, max(albedo.g, albedo.b)), 0.02);
    // The two lie close together, or the plain is a chequerboard.
    float3 clear = lerp(albedo, albedo * albedo / most, 0.24) * 0.96;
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
