// Blocks Beyond the Stars — the atmosphere every world-space shader shares (atmosphere package #2408):
// the one haze (#2393, #2406), the cloud shadows (#2394) and the breathing torch light (#2396).
//
// Unity's fog never engages on the project's custom unlit voxel shaders, so the haze is an explicit blend toward
// the sky colour, driven by per-frame GLOBALS that Sky.cs sets (Shader.SetGlobal*; outside every UnityPerMaterial
// cbuffer — the SRP Batcher rule of #573). Before this file the blend lived in BlockAtlas and FarTerrain only, so
// creatures, ships, particles and clouds stood razor-sharp in front of a hazed landscape. Three terms:
//   * distance haze — linear from _Sc_Fog.x to _Sc_Fog.y metres, the chunk-ring veil the game always had;
//   * height fog    — mist that lies in the low places: density exp(-k·(y − floor)) above a floor height, integrated
//                     along the view ray (3-point Simpson, cheap and good enough), masked by the fragment's skylight
//                     (caves stay clear) and by the camera's own exposure (underground nothing mists up). #3271 tears
//                     it into wisps: the density at the Simpson points is modulated by the wind-drifted noise sheet;
//   * cloud band    — #3272: the clouds at altitude between the world's band base and top, integrated analytically
//                     along the ray, with holes from the cloud-shadow sheet; the nearest metres always stay readable.
// The haze colour is the sky colour warmed toward the sun when looking at it (in-scatter), so a low sun reads
// golden through the mist and the opposite side stays cool; the mist and the band blend in their own lit colours
// (BbtsHaze returns amount and colour from one evaluation — prefer it over BbtsHazeAmount + BbtsHazeColor).
//
// Globals:
//   _Sc_Fog         x = start, y = end (metres), z = max haze (0 indoors / switched off), w = on
//   _Sc_FogHeight   x = floor height (world Y the mist is densest at), y = 1/falloff per metre above it,
//                   z = strength 0..1 (0 = no height fog), w = camera exposure 0..1 (1 open sky, 0 underground)
//   _Sc_FogSun      rgb = sun in-scatter colour, a = strength 0..1
//   _Sc_FogSky      rgb = sky colour (the same value as _Sc_Sky; declared here so a shader that does not read _Sc_Sky
//                   itself needs no extra declaration), a > 0.5 = set
//   _Sc_FogSunDir   xyz = world direction TO the sun (the same value as _Sc_SunDir)
//   _Sc_CloudShadow x = cover 0..1, y,z = scroll offset (world blocks, follows the wind), w = strength 0..1 (0 = off)
//   _Sc_CloudNoise  a small tiling noise texture (Sky.cs bakes it once)
//   _Sc_FlickerScale 0 = steady light (Reduce flashes / switched off) … 1 = full breathing
// Cozy package (#2802):
//   _Sc_IndoorColor rgb = the colour of the interior fill (warm white at home, amber in the evening), a > 0.5 = set
//   _Sc_CozyLight    the block-light gain of the cosiness slider (1 … 1.3; 0 = unset, read as 1)
//   _Sc_GlowPulse    1 = glowing plants breathe, 0 = steady (Reduce flashes)
// Dark package (#3265):
//   _Sc_DarkFloor    the flat floor every lit surface keeps (0.045 … 0.15 with "Visibility in the dark"; 0 = unset → 0.045)
// Fog package (#3270–#3272; Sky.Mist.cs sets them, MistLook in Client.Core holds the rules). Every one reads as "off"
// while unset (all zero), so the menu and the previews keep the plain haze:
//   _Sc_MistWisp      x = wisp strength 0..1 (0 = the smooth blanket of #2406, exactly), y = wisp noise frequency (1/metres),
//                     zw = the wind drift of the wisp sheet (texture units, wrapped)
//   _Sc_MistCam       values at the camera, from the CPU: x = the wisp factor there (saves the third sample), y = the morph
//                     between the noise sheets' green and blue 0..1, z = the morph's contrast, w = the cloud band's camera
//                     gate 0..1 (0 underground, aboard, under water)
//   _Sc_MistColor     rgb = the lit mist colour (linear), a = 1 the height fog takes it, 0 = it takes the haze colour (a
//                     world without a mist colour of its own: the look before #3271)
//   _Sc_CloudBand     x = band base Y, y = band top Y, z = cover 0..1 (0 = no band), w = soft edge thickness (metres)
//   _Sc_CloudBandColor rgb = the lit cloud colour (linear), a unused
//   _Sc_CloudNoise    RGBA since #3271: r = the cloud-shadow sheet (unchanged), g and b = two independent, rank-equalised
//                     sheets (uniform 0..1: a threshold t leaves the share t below it) for the wisps and the band's holes
// Distance softness (#3461/#3462; Sky.Mist.cs sets it, DistanceSoftLook in Client.Core holds the rules). All zero = off —
// on every airless world (the crystal world too), indoors, under water, in the flight view and with the haze switched off:
//   _Sc_DistSoft      x = the texture softening's strength (BlockAtlas: the texels fade toward their tile's average colour
//                     along the distance veil), y = the soft-distance blur's largest blend (DistanceSoft.shader, Medium+
//                     desktop), z = where the blur band begins (metres; never inside the streamed chunks, #3481), w = the
//                     block atlas's mip with one texel per tile (6 for the 64-px tiles, less under a global mip limit)
//   _Sc_DistSoftRange #3481: the world's CLEAR-WEATHER haze range the softness runs on (weather no longer pulls it in):
//                     x = the texture ramp's start, y = its end (metres), z = the blur band's end (full there), w unused
#ifndef BBTS_ATMOSPHERE_COMMON_INCLUDED
#define BBTS_ATMOSPHERE_COMMON_INCLUDED

float4 _Sc_Fog;
float4 _Sc_FogHeight;
float4 _Sc_FogSun;
float4 _Sc_FogSky;
float4 _Sc_FogSunDir;
float4 _Sc_CloudShadow;
float  _Sc_FlickerScale;
float4 _Sc_Wind; // xz = wind direction × strength 0..1, y = world time (pauses with the world), w = sway on (0/1)
float4 _Sc_Surface; // x = wet 0..1 (after rain), y = snow 0..1 (after snowfall), z = on (0/1), w unused (#2398)
float4 _Sc_Underwater; // x = camera under water (0/1), y = the water surface's world Y there, z = time, w unused (#2401)
float  _Sc_Caustics;   // the player's switch × preset (0/1)
float  _Sc_SeaLevel;   // the sea surface's world Y (#2414): faces below it lie under the sea; -1e9 when the world has none
float  _Sc_AtmoDebug;  // capture diagnostics (-atmoDebug N): 1 = show _Sc_Surface, 2 = skylight / up / cloud shade, 3 = haze amount
float4 _Sc_IndoorColor; // #2814: the interior fill's colour (a > 0.5 = set)
float  _Sc_CozyLight;   // #2820: block-light gain of the cosiness slider (0 = unset)
float  _Sc_GlowPulse;   // #2822: glowing plants breathe (1) or stay steady (0)
float  _Sc_DarkFloor;   // #3265: the flat dark floor (see BbtsDarkFloor)
float4 _Sc_MistWisp;       // #3271: see the header
float4 _Sc_MistCam;        // #3271/#3272: see the header
float4 _Sc_MistColor;      // #3271: see the header
float4 _Sc_CloudBand;      // #3272: see the header
float4 _Sc_CloudBandColor; // #3272: see the header
float4 _Sc_DistSoft;       // #3461/#3462: see the header
float4 _Sc_DistSoftRange;  // #3481: see the header
// The look's globals (Sky.Look.cs):
//   _Sc_Look        x = amount (0 … 1), y = texture calm 0..1, z = ambient share, w = direct-sun share
//   _Sc_Look2       x = the block atlas's mip with one texel per tile, y = the crown mode (0 leaf cutout, 1 closed
//                   with painted puffs, 2 micro blocks in the chunk mesh, 3 staged: micro blocks near, a closed cube
//                   with a painted cube pattern far), z = the micro blocks' wind flutter, w = the share of the
//                   world's light a model right at the eye takes (the first-person hand; LitColor)
//   _Sc_Look4       staged crowns: x = the range of the real micro blocks (m, 0 = none), y = the cross-fade's width
//                   (m), z = the distance from the eye at which a cube starts to shrink away (0 = never), w = where it
//                   is gone
//   _Sc_LookEye     xyz = the main camera's world position (for the shadow pass, which renders from the sun's view),
//                   w = how far the near clusters of staged crowns cast their own shadows (m)
//   _Sc_AmbSky      rgb = the ambient light from above (linear: the sun light's luminance in the sky's hue)
//   _Sc_AmbGround   rgb = the ambient light from below (the ground's bounce)
//   _Sc_LookSunHue  rgb = the sun light's hue (luminance 1), a = its luminance
//   _Sc_LookSunDir  xyz = world-space direction TO the sun (for shaders that do not declare _Sc_SunDir)
//   _Sc_LookModel   the amount for models (LitColor): 1 in the world, 0 in the menu, previews and the space view
//   _Sc_Look3       x = soft blocks: the rounded edge's width in tile units (0 = off), y = the joint's darkness,
//                   z = fine grain 0..1, w = rim light 0..1
float4 _Sc_Look;
float4 _Sc_Look2;
float4 _Sc_Look3;
float4 _Sc_Look4;
float4 _Sc_LookEye;
float4 _Sc_LookLeaf;  // the leaf picture on the small cubes of a staged crown (BlockAtlas.shader, the instanced variant): x = its share (0 = one colour per cube), y = where it starts to fade (m from the eye), z = where it is gone, w = how much darker the gaps between the leaves are drawn
float4 _Sc_LookGrass; // grass clumps (GrassClump.shader): x = their range (m, 0 = none), y = the width over which they grow out of the ground, z = height factor, w = how much the carpet under them is calmed
float  _Sc_LookGrassShadow; // > 0: grass takes the softened sun shadow of the ground beneath it (MeadowLight.hlsl)
float4 _Sc_LookPlant; // plant bodies (PlantBody.shader): x = their range (m, 0 = none), y = the cross-fade's width, z = how far the bodies cast their own shadows, w unused
float _Sc_LookGem;        // 1 = a crystal's facets are lit as a cut stone (PlantBody.shader); 0 = like any plant part
float4 _Sc_LookWater;     // clear shallows (BlockAtlasTransparent.shader): x = on 0..1, y = the caustics on the bed, z = the sun's glitter
float4 _Sc_LookGlowHaze;  // glowing haze (Sky.GlowHaze.cs): rgb = the colour of the natural lights around the player, a = how much of the haze takes it (0 = none)
float4 _Sc_LookGlowHaze2; // x = the mean height of those lights, y = 1 / the band above them over which the glow fades
float4 _Sc_AmbSky;
float4 _Sc_AmbGround;
float4 _Sc_LookSunHue;
float4 _Sc_LookSunDir;
float  _Sc_LookModel;
TEXTURE2D(_Sc_CloudNoise); SAMPLER(sampler_Sc_CloudNoise);

// #2814: the colour the interior fill lights the cabin in — white where nothing set it (a station, the menu, a preview).
float3 BbtsIndoorColor()
{
    return _Sc_IndoorColor.a > 0.5 ? _Sc_IndoorColor.rgb : float3(1.0, 1.0, 1.0);
}

// #2820: placed lights a touch stronger at the warm end of the cosiness slider; never below the plain light.
float BbtsCozyLightGain()
{
    return max(_Sc_CozyLight, 1.0);
}

// #2822: glowing plants and mushrooms breathe — one slow breath every ~6 s (≈ 0.17 Hz, far below the 3-per-second flash
// limit) with a second, slower sine so it never reads mechanical. The phase runs smoothly through space, so a glowing
// forest breathes as a slow wave instead of in unison, and a swaying plant never crosses a phase seam. Averages 1.0, so
// the bloom stays balanced; Reduce flashes holds it at 1.
float BbtsGlowBreath(float3 wp)
{
    if (_Sc_GlowPulse < 0.5)
    {
        return 1.0;
    }

    float phase = dot(wp, float3(0.21, 0.13, 0.17));
    float t = _Time.y;
    float s = 0.7 * sin(t * 1.047 + phase) + 0.3 * sin(t * 0.739 + phase * 1.7);
    return 1.0 + 0.28 * s;
}


// Caustics (#2401): while the camera is under water, sunlight dances on every lit, upward face below the surface — two
// drifting copies of the noise sheet multiplied and sharpened. Returns 0..1 to add as light; 0 above water.
float BbtsCaustics(float3 wp, float3 N, float skylight)
{
    if (_Sc_Underwater.x < 0.5 || _Sc_Caustics < 0.5 || wp.y > _Sc_Underwater.y)
    {
        return 0.0;
    }

    float t = _Sc_Underwater.z;
    float2 uv = wp.xz * 0.09;
    float a = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, uv + float2(t * 0.03, t * 0.021), 0).r;
    float b = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, uv * 1.7 - float2(t * 0.027, -t * 0.019), 0).r;
    float web = saturate(a * b * 4.0 - 0.55);
    web = web * web;
    float depthFade = saturate(1.0 - (_Sc_Underwater.y - wp.y) / 14.0); // fades out in the deep
    return web * saturate(N.y) * saturate(skylight) * depthFade;
}

// Weather leaves a trace (#2398): rain wets the open ground (darker, glossier), snowfall caps the upward faces with a
// white layer whose edge follows the cloud noise so it never reads as a flat sheet. Skylit, upward faces only, so
// roofs, caves and interiors stay dry. Modifies the albedo and the gloss in place; returns the snow cover 0..1.
//
// #3164 (Lyxette: "frost weather in a closed room?"): the mesher's skylight never drops below its shade floor for a cell
// up to six blocks under cover (#1608 — a roofed room or a tree's shade must not light like a cave), so `skylight` alone
// put 55 % of the snow cap and the wet gloss on every roofed floor. The exposure is measured past that floor: the open
// sky stays 1, a roof's shade becomes 0, a cave mouth or the edge under an overhang keeps a little.
// Must match ChunkMesher's ShadeFloor (Reports20261103WiringTests pins the pair).
#define BBTS_SHADE_FLOOR 0.55

// #4348: the snow cap glared and hid the block under it — one flat, nearly white colour over every material, lit by a
// bright star far past white. Now the cap covers at most BBTS_SNOW_COVER of a face, the block's own light and dark shades
// the snow on it (BBTS_SNOW_SHADE on black, 1 on white), and BbtsSnowLight below limits the light on it. The numbers live
// in Client.Core's SnowCapLook (SnowCapLookTests pins the pairs).
#define BBTS_SNOW_COVER 0.7
#define BBTS_SNOW_SHADE 0.55
#define BBTS_SNOW_PALE 0.5
#define BBTS_SNOW_LIGHT_KNEE 0.9
#define BBTS_SNOW_LIGHT_MAX 1.8
float BbtsWeatherSurface(inout float3 albedo, inout float gloss, float3 wp, float3 N, float skylight)
{
    if (_Sc_Surface.z < 0.5)
    {
        return 0.0;
    }

    // #2414: nothing under the sea gets wet or snowed on. The seabed under shallow water still carries some mesher
    // skylight (water counts as cover, so the shade floor of #1608 applies), and without this the shallows turned
    // patchily white after snowfall. Lakes above sea level keep the traces (rare, accepted).
    if (wp.y < _Sc_SeaLevel - 0.5)
    {
        return 0.0;
    }

    float exposed = saturate(N.y) * saturate((skylight - BBTS_SHADE_FLOOR) / (1.0 - BBTS_SHADE_FLOOR));
    float wet = _Sc_Surface.x * exposed;
    albedo *= 1.0 - 0.35 * wet;
    gloss = max(gloss, wet * 0.7);

    float snowAmt = _Sc_Surface.y * exposed;
    float cap = 0.0;
    if (snowAmt > 0.001)
    {
        float sn = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, wp.xz * 0.11, 0).r;
        cap = smoothstep(0.2, 0.7, snowAmt * 1.25 - (1.0 - sn) * 0.45);
        float shade = lerp(BBTS_SNOW_SHADE, 1.0, sqrt(saturate(dot(albedo, float3(0.299, 0.587, 0.114)))));
        albedo = lerp(albedo, float3(0.90, 0.93, 0.98) * shade, cap * BBTS_SNOW_COVER);
        gloss = lerp(gloss, 0.25, cap);
    }

    return cap;
}

// #4348: the light on a snowed face. `col` is its finished colour before the haze, `albedo` what BbtsWeatherSurface left
// and `cap` the snow cover that returned. The LIGHT is limited, not the colour: limiting the colour would make every
// material equally bright again. It loses half its hue (snow under an orange star reads as snow, not as yellow paint),
// stays as it is up to the knee and flattens out below the maximum — sun, sky, torches and the headlamp alike.
float3 BbtsSnowLight(float3 col, float3 albedo, float cap)
{
    if (cap <= 0.0)
    {
        return col;
    }

    float3 surface = max(albedo, 0.02);
    float3 light = max(col, 0.0) / surface;
    float top = max(light.r, max(light.g, light.b));
    float over = max(0.0, top - BBTS_SNOW_LIGHT_KNEE);
    float limited = min(top, BBTS_SNOW_LIGHT_KNEE) + over / (1.0 + over / (BBTS_SNOW_LIGHT_MAX - BBTS_SNOW_LIGHT_KNEE));
    light = lerp(light, top.xxx, BBTS_SNOW_PALE) * (limited / max(top, 1e-4));
    return lerp(col, surface * light, cap);
}

// #3265 (caves, dug tunnels and nights far too bright): the sky ambient of an opaque world surface by its skylight.
// Unchanged from the shade floor up (open sky 0.78, a roof's or a crown's shade 0.573); below it — a tunnel or cave the
// mesher found sealed off from the sky — it falls to 0.02 instead of the old cave level of 0.32, so a cave is dark by day
// as by night and a lamp or a torch is what lights it. The Built-in passes of BlockAtlas and ScatterLit repeat the formula
// with the number (CG cannot include this file); Reports20261103WiringTests pins all four places.
float BbtsSkyAmbient(float sky)
{
    return lerp(0.32, 0.78, sky) - 0.30 * saturate(1.0 - sky / BBTS_SHADE_FLOOR);
}

// #3265: the flat floor every lit surface keeps — dark, never pitch black; "Visibility in the dark" raises it (Sky.Dark.cs
// sets the global). Unset (0: a preview or the menu before any world) reads as the default.
float BbtsDarkFloor()
{
    return _Sc_DarkFloor > 0.0 ? _Sc_DarkFloor : 0.045;
}

// #3265: how strongly a see-through surface (water, glass) takes the sky and sun light at its skylight — the same ramp,
// normalised to the open sky: 1 in the open, 0.73 in a roof's shade, ~0.03 in a sealed cave.
float BbtsSkyLightScale(float sky)
{
    return BbtsSkyAmbient(saturate(sky)) / 0.78;
}

// The sun and sky light on a world surface. `amb` is BbtsSkyAmbient of its skylight, `direct` the sun's share
// (N·L × shadow × how open the sky is) and N its normal. The ambient takes the sky's hue from above and the ground's bounce from below, and the sun gets a larger share —
// lit and shaded sides part in brightness and in colour. (`classic` is the plain term light × (amb + 0.5 direct) that
// an amount of 0 gives.)
float3 BbtsWorldLight(float3 light, float amb, float direct, float3 N)
{
    float3 classic = light * (amb + 0.5 * direct);
    if (_Sc_Look.x <= 0.0)
    {
        return classic;
    }

    float3 ambCol = lerp(_Sc_AmbGround.rgb, _Sc_AmbSky.rgb, saturate(N.y * 0.5 + 0.5));
    float3 lab = ambCol * (amb * _Sc_Look.z) + light * (_Sc_Look.w * direct);
    return lerp(classic, lab, _Sc_Look.x);
}

// How far a block face's texels fade toward their tile's average colour (0 = untouched). Natural, unpainted
// faces only — plain (tint mode 0), flora (1) and bark (4) — and never a glowing, metal or glossy one; plants keep half,
// their blossoms and berries carry the accents. `mat` = the face's material (r gloss, g metal, a emission).
float BbtsLookNatural(float mode, float4 mat)
{
    float natural = (mode < 1.5 || (mode > 3.5 && mode < 4.5)) ? 1.0 : 0.0;
    return natural * saturate(1.0 - mat.g * 5.0) * saturate(1.0 - (mat.r - 0.35) * 4.0) * (mat.a > 0.01 ? 0.0 : 1.0);
}

float BbtsLookCalm(float mode, float cut, float4 mat)
{
    if (_Sc_Look.y <= 0.0)
    {
        return 0.0;
    }

    float plant = (cut > 1.5 || (mode > 0.5 && mode < 1.5)) ? 0.5 : 1.0;
    return _Sc_Look.y * BbtsLookNatural(mode, mat) * plant;
}

// A cheap hash and value noise of a world position (no texture: it must not add assets).
float BbtsHash3(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float BbtsValueNoise(float3 p)
{
    float3 c = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float x00 = lerp(BbtsHash3(c), BbtsHash3(c + float3(1.0, 0.0, 0.0)), f.x);
    float x10 = lerp(BbtsHash3(c + float3(0.0, 1.0, 0.0)), BbtsHash3(c + float3(1.0, 1.0, 0.0)), f.x);
    float x01 = lerp(BbtsHash3(c + float3(0.0, 0.0, 1.0)), BbtsHash3(c + float3(1.0, 0.0, 1.0)), f.x);
    float x11 = lerp(BbtsHash3(c + float3(0.0, 1.0, 1.0)), BbtsHash3(c + float3(1.0, 1.0, 1.0)), f.x);
    return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
}

// Fine grain — the tile gives the colour, this gives the surface: soft patches (~20 cm), a fine grain (~3 cm)
// and sparse dark pores, all in world space, so no pattern repeats per block and none is tied to the tile's 64 px.
// Returns a factor around 1 for the albedo. `p` = the world position, taken a hair inside the block (a point exactly on
// a cell plane would flip between two noise cells). Fades out with distance, where it would only shimmer.
float BbtsLookGrain(float3 p, float amount, float camDist)
{
    amount *= 1.0 - smoothstep(10.0, 28.0, camDist);
    if (amount <= 0.001)
    {
        return 1.0;
    }

    float mottle = BbtsValueNoise(p * 5.0) - 0.5;
    float fine = BbtsValueNoise(p * 37.0) - 0.5;
    float pore = step(0.86, BbtsHash3(floor(p * 23.0)));
    return 1.0 + amount * (0.16 * mottle + 0.11 * fine - 0.10 * pore);
}

// Vertex sway for leaves, grass and flora (#2397). `foliage` = a tree crown / cutout leaf (TEXCOORD2.x > 0.5), `flora` =
// a plant (tint mode 1); `tip` = 0 at the root … 1 at the tip (a plant bends at the top and stays rooted; crowns pass a
// constant). World-position phases keep chunk borders seamless and let neighbours drift apart; two slow waves plus a
// swell, so a calm day breathes and a storm whips. Returns the world-space offset to add before projection.
float3 BbtsWindSway(float3 wp, bool foliage, bool flora, float tip)
{
    if (_Sc_Wind.w < 0.5 || !(foliage || flora))
    {
        return float3(0.0, 0.0, 0.0);
    }

    float strength = length(_Sc_Wind.xz);
    float2 dir = strength > 1e-4 ? _Sc_Wind.xz / strength : float2(0.7, 0.7);
    float t = _Sc_Wind.y;
    float phase = dot(wp.xz, dir) * 0.35 + wp.y * 0.15;
    float wave = sin(t * 1.3 + phase) * 0.6 + sin(t * 2.9 + phase * 1.7 + wp.x * 0.5) * 0.4;
    float swell = 0.5 + 0.5 * sin(t * 0.37 + phase * 0.2);
    float amp = (0.03 + 0.22 * strength) * (0.6 + 0.4 * swell); // metres at the tip
    float reach = flora ? saturate(tip) : 0.7;
    float3 offset = float3(dir.x, 0.0, dir.y) * (wave * amp * reach);
    offset.y = -abs(wave) * amp * reach * 0.15; // a bent stalk also dips a little
    return offset;
}

// #2519: how much wind reaches a plant, from its skylight (0 cave … 1 open sky). The mesher gives every cell up to six
// blocks under cover — a roof, an overhang, a shallow cave, a thick canopy — at least 0.55 (its shade floor), so the
// ramp starts there: plants indoors and in caves stand still, plants in the open keep the full sway (the small calm-day
// breathing included), and the edge of a canopy or a cave mouth fades between the two.
float BbtsSwayShelter(float skylight)
{
    return smoothstep(0.55, 0.9, skylight);
}

// #2819: where the wind does not reach (a cabin, a hut, a cave), a plant still is not frozen: a faint draught moves its tip
// about a centimetre, slow and independent of the weather outside, so a potted plant aboard breathes instead of standing
// like a prop. Off with the wind-sway switch (and in airless skies, which switch the sway off as a whole).
float3 BbtsDraught(float3 wp, float tip)
{
    if (_Sc_Wind.w < 0.5)
    {
        return float3(0.0, 0.0, 0.0);
    }

    float t = _Sc_Wind.y;
    float phase = wp.x * 0.35 + wp.z * 0.27 + wp.y * 0.15;
    float wave = sin(t * 0.9 + phase) * 0.6 + sin(t * 2.1 + phase * 1.7) * 0.4;
    return float3(0.7, 0.0, 0.7) * (wave * 0.012 * saturate(tip));
}

// #2519: the wind sway of one block-atlas vertex — the forward, shadow and depth passes all call this, so the shadow
// follows the leaf. `leafCode` is TEXCOORD2.x, the cutout code the chunk mesher writes:
//   1 = a tree-crown shell face: sways as ONE rigid piece (constant reach). Every crown face at a shared corner gets the
//       same offset (it depends on the world position only), so the leaf cubes of a crown never tear apart.
//   2 = a rigid cutout prop (torch, lantern): clipped like foliage, never sways.
//   3 = a cross-billboard plant: bends from its root (`tip` = the tile's 0 root … 1 tip).
//   4 = a cross-billboard plant the water surrounds (kelp, seagrass): bends like 3, never sheltered (see below).
// Solid flora (no cutout, tint mode 1) bends like a plant. Plants and solid flora are scaled by BbtsSwayShelter: each of
// them carries ONE skylight value on all its vertices (the open sky above the plant), so the scale cannot split a plant.
// For solid flora that holds because the mesher always draws it as one shaped form (AddShapedBlock, a single skylight
// for the whole block) — never through the cube-face path, where the skylight is per face; the only cube faces in tint
// mode 1 are crown faces, which carry code 1. ChunkMesherCutoutCodeEditModeTests pins this. Leaving solid flora
// unscaled instead would set the cave caps, mushrooms and spore pods swaying underground again.
// Crown faces are NOT scaled: they carry a skylight per FACE (the air each face looks into — a crown's underside sits
// in the shade floor, its top in the open), and scaling by it would move the top of a leaf cube but not its underside,
// opening cracks along the edges. Crowns grow under the open sky anyway, and the "wind in leaves" switch stops them.
// Aquatic plants are NOT scaled either: the skylight counts the water above them as cover, but under water the sway
// reads as current, so kelp and seagrass keep it.
float3 BbtsBlockSway(float3 wp, float leafCode, float tintMode, float skylight, float tip)
{
    bool crown = leafCode > 0.5 && leafCode < 1.5;
    bool plant = leafCode > 2.5 && leafCode < 3.5;
    bool aquatic = leafCode > 3.5 && leafCode < 4.5;
    bool solidFlora = abs(leafCode) < 0.5 && tintMode > 0.5 && tintMode < 1.5;
    if (!(crown || plant || aquatic || solidFlora))
    {
        return float3(0.0, 0.0, 0.0);
    }

    float3 offset = BbtsWindSway(wp, true, !crown, tip);
    if (crown || aquatic)
    {
        return offset;
    }

    // #2819: sheltered plants fade from the wind into the indoor draught (one skylight per plant, so it cannot split).
    return lerp(BbtsDraught(wp, tip), offset, BbtsSwayShelter(skylight));
}

// Micro-block crowns (_Sc_Look2.y = 2) — on top of the crown's rigid sway every small cube rocks a little on
// its own, so the leaves move in the wind. `phaseCode` is the vertex colour's gloss channel: the mesher writes the
// cube's class there as k/255, the same on all of a cube's vertices, so a cube moves as one piece (the world term below
// changes by a fraction of a millimetre across 25 cm). Slow (under half a wave per second), about 2 cm at _Sc_Look2.z = 1,
// stronger with the wind; off with the wind-sway switch. The forward, shadow and depth passes all call it.
float3 BbtsCrownFlutter(float3 wp, float leafCode, float phaseCode)
{
    if (_Sc_Look2.y < 1.5 || _Sc_Wind.w < 0.5 || leafCode < 0.5 || leafCode > 1.5)
    {
        return float3(0.0, 0.0, 0.0);
    }

    float phase = round(phaseCode * 255.0) * 0.9 + dot(wp, float3(0.31, 0.17, 0.23));
    float t = _Sc_Wind.y;
    float wave = sin(t * 1.7 + phase) * 0.6 + sin(t * 2.9 + phase * 1.3) * 0.4;
    float wind = length(_Sc_Wind.xz);
    float2 dir = wind > 0.01 ? _Sc_Wind.xz / wind : float2(0.7071, 0.7071);
    return float3(dir.x, 0.25, dir.y) * (wave * 0.022 * (0.4 + 0.6 * saturate(wind)) * _Sc_Look2.z);
}

// Staged crowns (_Sc_Look2.y = 3). Near the eye a crown cell is its real micro-block cluster (GPU instances,
// CrownClusters.cs), beyond the range the closed cube of the chunk mesh with a painted cube pattern. Over the last
// metres of the range the two are cross-faded by a screen-door dither: every pixel shows exactly one of them — the
// cluster where the noise is below the near share, the cube where it is not — so nothing pops and nothing is blended.

// Interleaved gradient noise of a pixel position (0..1), stable per pixel.
float BbtsIgn(float2 px)
{
    return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715))));
}

// The share of the near picture at a world position: 1 inside the range, falling to 0 over the cross-fade at its end.
float BbtsCrownNearShare(float3 wp, float3 eye)
{
    return saturate((_Sc_Look4.x - distance(wp, eye)) / max(_Sc_Look4.y, 0.01));
}

// The size of one small cube of a near cluster (1 = whole, 0 = collapsed onto its middle): it shrinks away right in
// front of the eye, so foliage the player walks through opens up instead of filling the screen with boxes, and it is
// collapsed beyond the range, where the far picture has taken over (no pixels to shade there).
float BbtsCrownCubeScale(float3 cubeWs, float3 eye)
{
    float d = distance(cubeWs, eye);
    if (d > _Sc_Look4.x + 1.5)
    {
        return 0.0;
    }

    return _Sc_Look4.z > 0.0 ? smoothstep(_Sc_Look4.w, _Sc_Look4.z, d) : 1.0;
}

// Plant bodies. A small plant that has a body (PlantBodies.cs) keeps its crossed picture in the chunk mesh as
// the far picture; the mesher marks it by adding 0.04 to its cutout code (TEXCOORD2.x: 3 plant + 0.1/0.2/0.3 accent
// pick). The mark sits in the hundredths, so the code's ±0.5 windows and the accent pick in the tenths stay as they are.
bool BbtsStagedPlant(float leafCode)
{
    float tenths = (leafCode - round(leafCode)) * 10.0;
    // A crossed picture (3), one in water (4) — or the plain form of a solid plant (0: cactus, cap, crystal …).
    bool kind = (leafCode > 2.5 && leafCode < 4.5) || (leafCode > -0.01 && leafCode < 0.45);
    return kind && (tenths - round(tenths)) > 0.2;
}

// The share of the body at a world position: 1 inside the range, falling to 0 over the cross-fade at its end (the same
// screen-door as the staged crowns: the body where the pixel's noise is below the share, the picture where it is not).
float BbtsPlantNearShare(float3 wp, float3 eye)
{
    return saturate((_Sc_LookPlant.x - distance(wp, eye)) / max(_Sc_LookPlant.y, 0.01));
}

// Mist density at height y: 1 at and below the floor, falling off exponentially above it.
float BbtsMistDensity(float y)
{
    return exp(-_Sc_FogHeight.y * max(y - _Sc_FogHeight.x, 0.0));
}

// The constants MistLook (Client.Core) shares with the shader — MistLookTests pins each pair (#3271/#3272).
#define BBTS_WISP_LOW 0.3
#define BBTS_WISP_HIGH 0.7
#define BBTS_WISP_SHEAR float2(0.35, -0.2)
#define BBTS_BAND_CLEAR 6.0
#define BBTS_BAND_K0 0.04
#define BBTS_BAND_K1 0.03
#define BBTS_BAND_HOLE_TILE 96.0

// Vertex stages (particles and decals take their haze per vertex) read the smooth averages — no texture fetch in a vertex
// shader (the project's shaders compile at the default target); every fragment stage reads the wisps and the holes.
#if defined(SHADER_STAGE_VERTEX)
#define BBTS_HAZE_NOISE false
#else
#define BBTS_HAZE_NOISE true
#endif

// #3271: the mist's wisps at `p` — 0..2 times the smooth density (0 in a gap, 2 in a bank, about 1 on average). The noise
// sheet drifts with the wind (_Sc_MistWisp.zw), shears a little with height so a bank's top is not its foot, and its two
// even, independent channels (green, blue) morph into each other (_Sc_MistCam.y, contrast restored by .z), so the banks
// slowly change shape. Strength 0 returns exactly 1. One LOD-0 sample (legal inside any branch on every API).
float BbtsWispAt(float3 p)
{
    float2 uv = (p.xz + p.y * BBTS_WISP_SHEAR) * _Sc_MistWisp.y + _Sc_MistWisp.zw;
    float2 gb = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, uv, 0).gb;
    float n = 0.5 + (lerp(gb.x, gb.y, _Sc_MistCam.y) - 0.5) * _Sc_MistCam.z;
    float bank = smoothstep(BBTS_WISP_LOW, BBTS_WISP_HIGH, n) * 2.0;
    return lerp(1.0, bank, _Sc_MistWisp.x);
}

// #3272: the cloud band's density at height y — a trapezoid: 0 at the base, rising to 1 over the soft edge, 1 through the
// middle, back to 0 over the edge below the top (Sky.Mist.cs keeps the edge at a quarter of the band).
float BbtsBandDensity(float y)
{
    float e = max(_Sc_CloudBand.w, 0.5);
    return saturate((y - _Sc_CloudBand.x) / e) * saturate((_Sc_CloudBand.y - y) / e);
}

// The trapezoid integrated from below the band up to y — the metres of full cloud a vertical ray passes: four clamped
// squares, one per corner of the profile (above the top it is the band's area, thickness − edge).
float BbtsBandIntegral(float y)
{
    float e = max(_Sc_CloudBand.w, 0.5);
    float a = max(y - _Sc_CloudBand.x, 0.0);
    float b = max(y - _Sc_CloudBand.x - e, 0.0);
    float c = max(y - _Sc_CloudBand.y + e, 0.0);
    float d = max(y - _Sc_CloudBand.y, 0.0);
    return (a * a - b * b - c * c + d * d) / (2.0 * e);
}

// #3272: 0..1 how much of the cloud band lies between the camera and `wp`. The band's density is integrated exactly along
// the ray (a nearly level ray takes the density at its middle height). With `noise` one hole sample comes off the even
// green sheet near where the ray is inside the band (about `cover` of the area is filled; it drifts with the cloud
// shadows), else the average fill. The first BBTS_BAND_CLEAR metres never count, so inside a full cloud ~15 m stay
// readable and ~40 m fade into the cloud. The camera gate (_Sc_MistCam.w) keeps it out of caves, cabins and the water.
float BbtsBandAmount(float3 wp, float3 cam, float camDist, bool noise)
{
    float cover = _Sc_CloudBand.z;
    float lo = min(cam.y, wp.y);
    float hi = max(cam.y, wp.y);
    if (cover < 0.001 || _Sc_MistCam.w < 0.001 || hi <= _Sc_CloudBand.x || lo >= _Sc_CloudBand.y)
    {
        return 0.0;
    }

    float dy = wp.y - cam.y;
    bool steep = abs(dy) > 1.0;
    float sdy = steep ? dy : 1.0;
    float avg = steep ? (BbtsBandIntegral(wp.y) - BbtsBandIntegral(cam.y)) / sdy : BbtsBandDensity((cam.y + wp.y) * 0.5);

    float fill = cover;
    if (noise)
    {
        // Where to read the holes: the middle of the ray's stretch inside the band, at most ~24 m past where it enters it
        // (inside a cloud, the patch right ahead decides what you see).
        float yIn = clamp(cam.y, _Sc_CloudBand.x, _Sc_CloudBand.y);
        float yOut = clamp(wp.y, _Sc_CloudBand.x, _Sc_CloudBand.y);
        float sIn = steep ? saturate((yIn - cam.y) / sdy) : 0.0;
        float sMid = steep ? saturate(((yIn + yOut) * 0.5 - cam.y) / sdy) : 0.5;
        float3 p = lerp(cam, wp, min(sMid, sIn + 24.0 / max(camDist, 1.0)));
        float2 uv = (p.xz + _Sc_CloudShadow.yz) * (1.0 / BBTS_BAND_HOLE_TILE);
        float n = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, uv, 0).g;
        float t = 1.1 - 1.2 * cover;
        fill = smoothstep(t - 0.08, t + 0.08, n);
    }

    float depth = max(camDist - BBTS_BAND_CLEAR, 0.0) * avg * fill;
    return (1.0 - exp(-depth * (BBTS_BAND_K0 + BBTS_BAND_K1 * cover))) * _Sc_MistCam.w;
}

// The three haze terms at `wp`, each 0..1: x = the distance veil, y = the height fog (masked by the fragment's skylight,
// the camera's exposure and `heightScale`), z = the cloud band. `noise` = with the wisps and the band's holes (the real
// haze); without them the smooth averages, ALU only (BbtsHazeColor's estimate). Wisps off = the #2406 formula exactly.
float3 BbtsHazeTerms(float3 wp, float skylight, float heightScale, bool noise)
{
    float3 cam = _WorldSpaceCameraPos;
    float camDist = distance(wp, cam);
    float dist = saturate((camDist - _Sc_Fog.x) / max(1.0, _Sc_Fog.y - _Sc_Fog.x));

    float height = 0.0;
    if (_Sc_FogHeight.z > 0.001)
    {
        float3 mid = (cam + wp) * 0.5;
        float dc = BbtsMistDensity(cam.y);
        float dm = BbtsMistDensity(mid.y);
        float dw = BbtsMistDensity(wp.y);
        // #3271: the wisps, sampled only where the mist has any density; the camera's own factor comes from the CPU.
        if (noise && _Sc_MistWisp.x > 0.001)
        {
            dc *= _Sc_MistCam.x;
            if (dm > 0.002)
            {
                dm *= BbtsWispAt(mid);
            }

            if (dw > 0.002)
            {
                dw *= BbtsWispAt(wp);
            }
        }

        float depth = camDist * (dc + 4.0 * dm + dw) / 6.0;
        // 0.035 per metre at full strength: ~40 m through dense mist leaves a quarter of the scene.
        height = 1.0 - exp(-depth * 0.035 * _Sc_FogHeight.z);
        height *= saturate(skylight) * _Sc_FogHeight.w * heightScale;
    }

    return float3(dist, height, BbtsBandAmount(wp, cam, camDist, noise));
}

// The terms combined into the 0..1 haze amount. #3265: with the camera under cover there is no sky to blend toward — a
// long tunnel's far end sank into a bright sky haze. Underground (camera exposure 0) a surface keeps the haze by its own
// skylight only (open ground seen from a cave mouth keeps it); under water the murk is the water, not the sky, and stays.
float BbtsHazeCombine(float3 terms, float skylight)
{
    float covered = _Sc_Underwater.x > 0.5 ? 1.0 : lerp(saturate(skylight * 2.0), 1.0, saturate(_Sc_FogHeight.w));
    float veil = (1.0 - (1.0 - terms.x) * (1.0 - terms.y)) * _Sc_Fog.z * covered;
    // #3272: the cloud band fills a slot canyon as much as an open slope, so the skylight does not mask it (the capture of a
    // ridge in rain stood in the cloud with nothing to see); its own camera gate (_Sc_MistCam.w: 0 underground, aboard and
    // under water, inside BbtsBandAmount) keeps it out of caves. With the camera in the open both forms are identical.
    return 1.0 - (1.0 - veil) * (1.0 - terms.z * _Sc_Fog.z);
}

// 0..1 haze at world position `wp`. `skylight` is the fragment's own sky exposure (0 cave … 1 open); surfaces that
// carry none pass 1 and rely on the camera-exposure term. `heightScale` scales the height-fog term only: a water
// surface passes 0.5 (#2412) — the mist floor lies ON the water (the probe's lowest column tops are the water itself),
// and at full strength the surface dissolved into the sky from dusk on. The distance veil is never scaled.
float BbtsHazeAmountScaled(float3 wp, float skylight, float heightScale)
{
    if (_Sc_Fog.w < 0.5)
    {
        return 0.0;
    }

    return BbtsHazeCombine(BbtsHazeTerms(wp, skylight, heightScale, BBTS_HAZE_NOISE), skylight);
}

float BbtsHazeAmount(float3 wp, float skylight)
{
    return BbtsHazeAmountScaled(wp, skylight, 1.0);
}

// #3461: 0..1 how far a surface's texture detail fades toward its average colour at `wp` — the texture softening's strength
// along the world's clear-weather haze range (#3481: linear start → end of _Sc_DistSoftRange, so a storm no longer drags
// it close; not the height fog or the cloud band, which hide the surface anyway). 0 wherever _Sc_DistSoft.x is: airless
// worlds, indoors, under water, the haze or the "Soft distance" switch off (#3480).
float BbtsDistSoftTexture(float3 wp)
{
    if (_Sc_DistSoft.x <= 0.0 || _Sc_Fog.w < 0.5)
    {
        return 0.0;
    }

    float camDist = distance(wp, _WorldSpaceCameraPos);
    return _Sc_DistSoft.x * saturate((camDist - _Sc_DistSoftRange.x) / max(1.0, _Sc_DistSoftRange.y - _Sc_DistSoftRange.x));
}

// The haze colour for the terms: the distance veil takes the sky warmed toward the sun when looking at it (in-scatter),
// the mist its own lit colour (#3271; the veil's while _Sc_MistColor.a is 0), the band the lit cloud colour (#3272) — both
// catch some of the sun's warmth too — mixed by the terms' weights.
// The haze near lava and crystals takes their light's colour — fully at and below the lights' height, a
// quarter of it high above them. Zero globals (no lights around): the colour passes through.
float3 BbtsGlowHaze(float3 colour, float3 wp)
{
    if (_Sc_LookGlowHaze.a <= 0.001)
    {
        return colour;
    }

    float low = saturate(1.0 - (wp.y - _Sc_LookGlowHaze2.x) * _Sc_LookGlowHaze2.y);
    return lerp(colour, _Sc_LookGlowHaze.rgb, saturate(_Sc_LookGlowHaze.a) * (0.25 + 0.75 * low));
}

float3 BbtsHazeMix(float3 wp, float3 terms)
{
    float3 sky = (_Sc_FogSky.a < 0.5) ? float3(1.0, 1.0, 1.0) : _Sc_FogSky.rgb;
    float3 V = normalize(wp - _WorldSpaceCameraPos);
    float toSun = pow(saturate(dot(V, normalize(_Sc_FogSunDir.xyz))), 8.0) * _Sc_FogSun.a;
    float3 veil = lerp(sky, _Sc_FogSun.rgb, toSun);
    if (_Sc_MistColor.a < 0.001 && _Sc_CloudBand.z < 0.001)
    {
        return BbtsGlowHaze(veil, wp); // no mist colour of its own and no band: the look before #3271, exactly
    }

    float3 mist = lerp(veil, lerp(_Sc_MistColor.rgb, _Sc_FogSun.rgb, toSun * 0.6), saturate(_Sc_MistColor.a));
    float3 cloud = lerp(_Sc_CloudBandColor.rgb, _Sc_FogSun.rgb, toSun * 0.3);
    float w = terms.x + terms.y + terms.z;
    return BbtsGlowHaze(w > 1e-4 ? (veil * terms.x + mist * terms.y + cloud * terms.z) / max(w, 1e-4) : veil, wp);
}

// The colour the haze blends toward at `wp`, for shaders that ask for amount and colour separately: the terms are
// estimated without the noise (ALU only). BbtsHaze is cheaper and exact — prefer it.
float3 BbtsHazeColor(float3 wp)
{
    if (_Sc_MistColor.a < 0.001 && _Sc_CloudBand.z < 0.001)
    {
        return BbtsHazeMix(wp, float3(1.0, 0.0, 0.0));
    }

    return BbtsHazeMix(wp, BbtsHazeTerms(wp, 1.0, 1.0, false));
}

// #3271/#3272: the haze at `wp` from ONE evaluation of the terms: rgb = the colour to blend toward, a = the 0..1 amount
// (BbtsHazeAmountScaled's). `heightScale` as there (1 for every surface but water).
float4 BbtsHaze(float3 wp, float skylight, float heightScale)
{
    if (_Sc_Fog.w < 0.5)
    {
        return float4(1.0, 1.0, 1.0, 0.0);
    }

    float3 terms = BbtsHazeTerms(wp, skylight, heightScale, BBTS_HAZE_NOISE);
    return float4(BbtsHazeMix(wp, terms), BbtsHazeCombine(terms, skylight));
}

// Opaque surfaces: blend the lit colour toward the haze.
float3 BbtsApplyHaze(float3 col, float3 wp, float skylight)
{
    float4 haze = BbtsHaze(wp, skylight, 1.0);
    return lerp(col, haze.rgb, haze.a);
}

// Sky objects (the cloud billboards sit far beyond the chunk ring, so the distance term would always swallow them):
// only a view-killing weather — fog, a sandstorm — hides them, by how short the visible range has become.
float BbtsSkyObjectHaze()
{
    if (_Sc_Fog.w < 0.5)
    {
        return 0.0;
    }

    return saturate(1.0 - _Sc_Fog.y / 90.0) * _Sc_Fog.z;
}

// Cloud shadow factor 0..1 for the direct-sun term at `wp` (1 = in the sun). A wind-scrolled, two-octave noise sheet
// in world XZ; the cover sets how much of the ground sits under cloud, the strength how dark it gets (capped by
// Sky.cs so no scene turns gloomy). LOD-0 sample: legal inside any branch on every API (no derivatives).
float BbtsCloudShade(float3 wp)
{
    if (_Sc_CloudShadow.w < 0.001)
    {
        return 1.0;
    }

    float2 uv = (wp.xz + _Sc_CloudShadow.yz) * (1.0 / 96.0); // one noise tile per 96 blocks
    float n = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, uv, 0).r;
    float n2 = SAMPLE_TEXTURE2D_LOD(_Sc_CloudNoise, sampler_Sc_CloudNoise, uv * 2.7 + 0.37, 0).r;
    float v = n * 0.65 + n2 * 0.35;
    float edge0 = 1.0 - _Sc_CloudShadow.x;
    float cloud = smoothstep(edge0, edge0 + 0.3, v);
    return 1.0 - cloud * _Sc_CloudShadow.w;
}

// Warm block light (torches, campfires, lanterns) breathes: two slow sines — 0.37 Hz and 0.81 Hz, far below the
// 3-per-second flash limit — phased by position in 6-block cells so neighbouring torches drift apart. Cold lamps
// and crystals (blue share ≥ red) stay steady; Reduce flashes zeroes the scale.
float3 BbtsBlockLightFlicker(float3 bl, float3 wp)
{
    // #2816: only FLAME-coloured light breathes. Since the light colours went linear (#2804) a torch, lantern or campfire
    // keeps a blue share of ≤ ~10 % of its red, while a warm-white electric lamp (the ship's living-room lamps, the
    // palette's warm white) keeps ~40 % — it must glow steadily, not flicker like fire.
    float flame = saturate((0.25 - bl.b / max(bl.r, 1e-4)) / 0.15);
    float warmth = flame * saturate((bl.r - bl.b) * 2.5) * saturate(dot(bl, float3(1.0, 1.0, 1.0)) * 2.0);
    if (warmth <= 0.001 || _Sc_FlickerScale <= 0.001)
    {
        return bl;
    }

    float seed = dot(floor(wp / 6.0), float3(12.9898, 37.719, 78.233));
    float t = _Time.y;
    float f = 0.6 * sin(t * 2.3 + seed) + 0.4 * sin(t * 5.1 + seed * 1.7);
    return bl * (1.0 + 0.12 * f * warmth * _Sc_FlickerScale);
}

// Capture diagnostics (#2405): replaces the lit colour with the atmosphere inputs a surface sees, so a look-check
// frame says whether a global reached the shader at all. Off (0) in play; the clip recorder sets it.
float3 BbtsAtmoDebug(float3 col, float3 wp, float3 N, float skylight)
{
    if (_Sc_AtmoDebug < 0.5)
    {
        return col;
    }

    if (_Sc_AtmoDebug < 1.5)
    {
        return _Sc_Surface.xyz; // r = wet, g = snow, b = on
    }

    if (_Sc_AtmoDebug < 2.5)
    {
        return float3(saturate(skylight), saturate(N.y), BbtsCloudShade(wp));
    }

    float h = BbtsHazeAmount(wp, skylight);
    return float3(h, _Sc_FogHeight.z, _Sc_FogHeight.w);
}

#endif
