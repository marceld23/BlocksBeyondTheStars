// The light of the place a figure stands in (FigureLight.cs; Medium and High on the desktop): what is no block carries no
// light of its own in its mesh, so animals, avatars, robots, tools and furniture look it up here. Shared by LitColor,
// CreatureCoat, CritterBody and PlantBody.
//
// Two small 3D textures hold the world cells around the player, one texel per cell, filled by the same flood that lights the
// blocks (FigureLightField.cs), so a wall stops the light for a figure where it stops it for the floor:
//   _Sc_FigureLight  rgb = square root of the lamps' light / BBTS_FIGURE_PEAK, a = 1 in a cell light can lie in, 0 in rock
//   _Sc_FigureAim    rgb = the way to the light (0.5 = none; its length says how much the light has one direction), a = skylight
// Both are zero in rock, and dividing by the light's alpha takes the rock out of the mean between eight cells: a figure at a
// wall gets neither the wall's dark nor the light behind it.
//   _Sc_FigureBox    xyz = the box's lowest cell, w = strength 0..1 (0 = off: every function below gives "nothing known")
//   _Sc_FigureShade  x, y = the models' light in a cave and under the open sky as multiples of _Sc_ModelLight, z = the lamps'
//                    share, w = 1 while the traced light (IndirectLight.cs) may reach figures
//
// The browser does not even hold the lookup: BBTS_FIGURE_LIGHT stays undefined there and the surfaces look as before.
// Needs Core.hlsl and AtmosphereCommon.hlsl before it.
#ifndef BBTS_FIGURE_LIGHT_INCLUDED
#define BBTS_FIGURE_LIGHT_INCLUDED

#if defined(TEXTURE3D) && (defined(SHADER_API_D3D11) || defined(SHADER_API_VULKAN) || defined(SHADER_API_GLCORE) || defined(SHADER_API_METAL))
#define BBTS_FIGURE_LIGHT 1
#endif

#define BBTS_FIGURE_PEAK 1.5                      // FigureLightField.Peak
#define BBTS_FIGURE_BOX float3(64.0, 48.0, 64.0)  // FigureLightField.SizeX, SizeY, SizeZ
#define BBTS_FIGURE_RIM 6.0                       // the last cells of the box, over which it fades out
#define BBTS_FIGURE_LAMP 1.7                      // how much of a lamp the side that faces it takes; a block takes up to 2

float4 _Sc_FigureBox;
float4 _Sc_FigureShade;

struct BbtsFigure
{
    float3 lamp; // the light of lamps, lava and crystals here
    float4 aim;  // xyz = the way to it, w = how much it has one direction (0 = from all around)
    float model; // multiplies _Sc_ModelLight: the figure's own place instead of the camera's
    float sky;   // the skylight here (1 = open sky)
    float known; // how surely all this is known (0 = off, outside the box, in the middle of rock)
    float traced; // how much of the traced light may reach it: its rays do not know a parked ship's hull
};

#ifdef BBTS_FIGURE_LIGHT
TEXTURE3D(_Sc_FigureLight);
TEXTURE3D(_Sc_FigureAim);
SAMPLER(sampler_Sc_FigureLight);

// 1 inside the box, fading to 0 over its last cells.
float BbtsFigureInBox(float3 at)
{
    float3 rim = min(at, BBTS_FIGURE_BOX - at);
    return _Sc_FigureBox.w * saturate((min(rim.x, min(rim.y, rim.z)) - 0.5) / BBTS_FIGURE_RIM);
}

// The way to the light: xyz = its direction, w = how much there is one. `open` = 1 / the light's alpha.
float4 BbtsFigureWay(float3 stored, float open)
{
    float3 way = (stored * 2.0 - 256.0 / 255.0) * open; // 128 of 255 is "none"
    float len = length(way);
    return float4(way / max(len, 1e-4), saturate(len));
}
#endif

// The light at the world position `p`. `share` = 0 leaves the figure as it is (a preview).
// Works in the vertex stage too: small things ask once per vertex.
BbtsFigure BbtsFigureAt(float3 p, float share)
{
    BbtsFigure f;
    f.lamp = float3(0.0, 0.0, 0.0);
    f.aim = float4(0.0, 1.0, 0.0, 0.0);
    f.model = 1.0;
    f.sky = 1.0;
    f.known = 0.0;
    f.traced = 0.0;
#ifdef BBTS_FIGURE_LIGHT
    float3 at = p - _Sc_FigureBox.xyz;
    float inBox = BbtsFigureInBox(at) * share;
    UNITY_BRANCH
    if (inBox > 0.0)
    {
        float3 uvw = at / BBTS_FIGURE_BOX;
        float4 light = SAMPLE_TEXTURE3D_LOD(_Sc_FigureLight, sampler_Sc_FigureLight, uvw, 0);
        float4 aim = SAMPLE_TEXTURE3D_LOD(_Sc_FigureAim, sampler_Sc_FigureLight, uvw, 0);
        float open = 1.0 / max(light.a, 1e-3);
        f.known = inBox * saturate(light.a * 8.0);
        f.sky = saturate(aim.a * open);
        f.traced = f.known * (1.0 - BbtsCabin(p)); // the cabin is lit by its own bright fill
        f.aim = BbtsFigureWay(aim.rgb, open);

        // The lamp as the ground under the figure gets it: its hue, its flicker, its shoulder, the day that outshines it.
        float3 bl = light.rgb * open;
        bl *= bl * BBTS_FIGURE_PEAK;
        float3 lamp = BbtsLampLight(bl, p, BbtsLampSky(bl, f.sky, 1.0));
        f.lamp = lamp * (BbtsOpenDayGlow(lamp, f.sky) * _Sc_FigureShade.z * f.traced);

        // The world's light follows the skylight of this cell. A roof's edge or a crown (BBTS_SHADE_FLOOR) keeps most of it, so
        // by day a figure hardly changes; in a hole it goes down to the light of a cave, and in a closed room it stays a little above that.
        float day = 0.86 * smoothstep(0.0, 1.0, saturate(f.sky / BBTS_SHADE_FLOOR)) + 0.14 * smoothstep(BBTS_SHADE_FLOOR, 0.95, f.sky);
        f.model = lerp(1.0, lerp(_Sc_FigureShade.x, _Sc_FigureShade.y, day), f.known);
    }
#endif
    return f;
}

// Only the way to the light, for what has the light of its cell already (a plant): xyz = direction, w = how much there is one.
float4 BbtsFigureAim(float3 p)
{
#ifdef BBTS_FIGURE_LIGHT
    float3 at = p - _Sc_FigureBox.xyz;
    float inBox = BbtsFigureInBox(at);
    UNITY_BRANCH
    if (inBox > 0.0)
    {
        float3 uvw = at / BBTS_FIGURE_BOX;
        float open = SAMPLE_TEXTURE3D_LOD(_Sc_FigureLight, sampler_Sc_FigureLight, uvw, 0).a;
        float4 way = BbtsFigureWay(SAMPLE_TEXTURE3D_LOD(_Sc_FigureAim, sampler_Sc_FigureLight, uvw, 0).rgb, 1.0 / max(open, 1e-3));
        way.w *= inBox * saturate(open * 8.0);
        return way;
    }
#endif
    return float4(0.0, 1.0, 0.0, 0.0);
}

// What a surface with the normal `N` takes of the lamps (times its colour). The side toward the light takes it in full, the far
// side what the room throws back; without a direction every side takes the same. `there` = the light already on the
// surface: beside daylight or a station's fill a lamp adds little, in the dark it is all there is.
float3 BbtsFigureLamp(float3 lamp, float4 aim, float3 N, float3 there)
{
    float facing = lerp(0.22, 1.0, saturate((dot(N, aim.xyz) + 0.25) / 1.25));
    float had = dot(there, float3(0.2126, 0.7152, 0.0722));
    return lamp * (BBTS_FIGURE_LAMP * lerp(0.62, facing, aim.w) / (1.0 + 1.2 * max(had, 0.0)));
}

#if defined(_SCREEN_SPACE_IRRADIANCE)
// The traced light on a figure (High): the glow of lava, the sun a wall or a meadow throws back. It lies ready for this
// pixel, for the figure is part of the depth + normals prepass it is computed from. `amb` = the light from all around the figure has.
// Where the traced light is stronger, the figure takes much of the difference; where it is weaker only a little of
// it: the floor that keeps an animal readable in the shade stays.
float3 BbtsFigureTraced(float2 pixel, float3 amb, float share)
{
    const float3 eye = float3(0.2126, 0.7152, 0.0722);
    float3 traced = min(SampleScreenSpaceGI(pixel, GetInvPreExposureMultiplier()), 1.5);
    float had = dot(amb, eye);
    float pull = lerp(0.20 * saturate(3.0 * had), 0.60, smoothstep(0.7, 1.5, dot(traced, eye) / max(had, 0.02)));
    return (traced - amb) * (pull * share * saturate(_Sc_IndirectLight.x) * _Sc_FigureShade.w);
}
#endif

#endif
