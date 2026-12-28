// Blocks Beyond the Stars — the atmosphere every world-space shader shares (atmosphere package #2408):
// the one haze (#2393, #2406), the cloud shadows (#2394) and the breathing torch light (#2396).
//
// Unity's fog never engages on the project's custom unlit voxel shaders, so the haze is an explicit blend toward
// the sky colour, driven by per-frame GLOBALS that Sky.cs sets (Shader.SetGlobal*; outside every UnityPerMaterial
// cbuffer — the SRP Batcher rule of #573). Before this file the blend lived in BlockAtlas and FarTerrain only, so
// creatures, ships, particles and clouds stood razor-sharp in front of a hazed landscape. Three terms:
//   * distance haze — linear from _Sc_Fog.x to _Sc_Fog.y metres, the chunk-ring veil the game always had. With far land behind
//                     the chunks and clear air it is a veil that thickens slowly over the whole far view instead
//                     (_Sc_AirFar), so ridge stands behind ridge up to the horizon;
//   * height fog    — mist that lies in the low places: density exp(-k·(y − floor)) above a floor height, integrated
//                     along the view ray (3-point Simpson, cheap and good enough), masked by the fragment's skylight
//                     (caves stay clear) and by the camera's own exposure (underground nothing mists up). #3271 tears
//                     it into wisps: the density at the Simpson points is modulated by the wind-drifted noise sheet;
//   * cloud band    — #3272: the clouds at altitude between the world's band base and top, integrated analytically
//                     along the ray, with holes from the cloud-shadow sheet; the nearest metres always stay readable.
// The haze colour is the sky colour warmed toward the sun when looking at it (in-scatter), so a low sun reads
// golden through the mist and the opposite side stays cool, and far out it ends in what the sky dome shows there (BbtsHorizon);
// the mist and the band blend in their own lit colours (BbtsHaze returns amount and colour from one evaluation — prefer it over
// BbtsHazeAmount + BbtsHazeColor).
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
// Clear air (Sky.Mist.cs, PublishAir). All zero = off: the linear haze alone, in the sky's plain colour (the menu, the previews):
//   _Sc_AirFar        x = how far the far land reaches (metres), y = the metres in front of the eye the veil leaves free, z = its
//                     thickness over the whole reach, w = how much of the linear haze it replaces 0..1 (0 = no far land, bad
//                     weather, thick mist, the murk under water)
//   _Sc_AirSky        x = how far the haze ends in the light the sky dome shows over the horizon (1 above the water, 0 in the
//                     murk), y = how clear the air is 0..1, z = the most the ground mist hides in clear air, w = how much the
//                     star's side of the sky gains (0 = none: a sky painted in the data, the menu)
//   _Sc_AirCool       rgb = the sky's second, cooler hue (linear, luminance 1), a = its share across from the sun
// Clean air and the night (AirLook.cs; a desktop client on Medium and High). All zero = off, the plain rules:
//   _Sc_AirLook       x = how clean the air is 0..1 (1 under a high sun in calm weather: clear near and middle ground, a cooler and
//                     later haze), y = how far the veil thickens in steps, z = the height (a direction's y) at which the zenith's
//                     colour is all there (0 = 0.40), w unused
//   _Sc_NightLook     x = the moon's light on the sides turned to it 0..1 (little of it behind a storm's clouds), y unused, z = how much of the night's light black things
//                     give back 0..1, w unused
//   _Sc_NightAir      rgb = the thin night air between the eye and what stands in the dark (linear), a = the most it covers
//   _Sc_ThinGlow      rgb = the light along the horizon of a world without air (linear), a = 1 while there is one. The haze is on
//                     there for the far ground only, which ends in this colour instead of the black of _Sc_FogSky; it is no
//                     air (BbtsHazeIsAir)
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
#include "DesktopSwitch.hlsl"
BBTS_FINE_SWITCH(float, _Sc_Caustics);   // the player's switch × preset (0/1)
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
//   _Sc_LookSunDir  xyz = world-space direction TO the sun (for shaders that do not declare _Sc_SunDir), w = how far the
//                   ground's light is evened out under this star: 1 white to yellow, 0 orange, red, blue and low suns
//   _Sc_LookDay     x = how far the day's look has taken over (0 at night, in a station and in the flight view), y = 1
//                   where a low sun is an evening's (0 in a station and in the flight view, whose sun has no horizon),
//                   z = the metres around the eye in which the ground mist does not count (0 = all of them do), w = the
//                   largest share of the soft veil that parts the ridges behind them into layers (0 = none)
//   _Sc_LookModel   the amount for models (LitColor): 1 in the world and the flight view, 0 in the menu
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
float4 _Sc_LookPlant; // plant bodies (PlantBody.shader): x = their range (m, 0 = none), y = the metres at the end of the range over which the cells change over one by one, z = how far the bodies cast their own shadows, w unused
float _Sc_LookGem;        // 1 = a crystal's facets are lit as a cut stone (PlantBody.shader); 0 = like any plant part
float4 _Sc_LookWater;     // the water (BlockAtlasTransparent.shader, FarTerrain.shader): x = 0 off, 1 = the plain surface, 2 = the open surface of Medium and High (WaterSurface.hlsl), y = the caustics on the bed, z = the sun's glitter (less in heavy weather with the open surface), w = clear shallows
float4 _Sc_LookGlowHaze;  // glowing haze (Sky.GlowHaze.cs): rgb = the colour of the natural lights around the player, a = how much of the haze takes it (0 = none)
float4 _Sc_LookGlowHaze2; // x = the mean height of those lights, y = 1 / the band above them over which the glow fades, z = how far from the eye the haze still takes it (m), w = the share it takes there (a few crystals little, a lava field all)
float4 _Sc_LookMelt;      // the hot mist over a lava lake (Sky.GlowHaze.cs, MeltAir): rgb = its colour, a = its amount (0 = no lava around)
float4 _Sc_LookMelt2;     // x = the lake's height, y = 1 / the band above it over which the mist ends, z = how far black stone shows its charcoal (BlockAtlas.shader), w = how fast the mist closes in per metre (0 = ground mist off)
float4 _Sc_AirFar;        // clear air: see the header
float4 _Sc_AirSky;        // clear air: see the header
float4 _Sc_AirCool;       // clear air: see the header
BBTS_FINE_SWITCH(float4, _Sc_AirLook);   // clean air: see the header
BBTS_FINE_SWITCH(float4, _Sc_NightLook); // the night: see the header
BBTS_FINE_SWITCH(float4, _Sc_NightAir);  // the night: see the header
BBTS_FINE_SWITCH(float4, _Sc_ThinGlow);  // a world without air: see the header
BBTS_FINE_SWITCH(float4, _Sc_LookIce);   // ice up close (WaterLook.cs): x = the sheet of a frozen lake, 0 = the plain one, 1 = drifts and cracks, 2 = High's second lattice of cracks as well; y = 1: frost sparkles in points instead of squares
float4 _Sc_AmbSky;
float4 _Sc_AmbGround;
float4 _Sc_LookSunHue;
float4 _Sc_LookSunDir;
float4 _Sc_LookDay;
float  _Sc_LookModel;
float4 _Sc_LookStyle;     // the player's look slider (GameLook.Style.cs), all 0 = neutral: x = how firmly the strongest colours are held back, y = the change of the tiles' relief, z = of the gloss, w = how far light wraps around a body
// The cabin of the nearest parked ship (RoomReflections.cs), its box in the world: min.w = how much it counts (0 = no ship
// near), max.w = 1 while the eye is inside it.
float4 _Sc_CabinMin;
float4 _Sc_CabinMax;
// Medium and High (GameLook.Light.cs; 0 = as on every other tier). x = 1: an edge's light by where it comes from, y = the
// glowing seam where dark rock meets melt and the light of a lake of it on its canyon's walls, z = crystal as a clear body, the
// wide pools of lamps at night and the sheen of a lamp on metal and wet ground, w = a crown as one body with a cool top at night.
BBTS_FINE_SWITCH(float4, _Sc_LookEdge);
// The tufts on the leaf faces behind the near clusters (GameLook.CrownMid.cs, CrownTufts.cs), in metres from the eye: x = where they
// start to grow, y = where they are whole, z = where the last one is gone (0 = none), w = the band before that over which they shrink.
BBTS_FINE_SWITCH(float4, _Sc_LookCrownMid);
TEXTURE2D(_Sc_CloudNoise); SAMPLER(sampler_Sc_CloudNoise);

// 1 inside a parked ship's cabin, 0 outside, over half a metre across its hull. A surface asks a little in front of its
// face, so the inner side of a wall belongs to the cabin and the outer side of the same wall to the world.
float BbtsCabin(float3 p)
{
    float3 d = max(_Sc_CabinMin.xyz - p, p - _Sc_CabinMax.xyz);
    return _Sc_CabinMin.w * saturate(0.5 - 2.0 * max(max(d.x, d.y), d.z));
}

// The light of a cabin's lamps, `bl` the light on the face and `raw` the baked light it comes from. A cabin is so small that
// the baked light is nearly even in it; here it falls off as from a real lamp, so there are pools under the lamps and dark
// corners between them, and it is a touch warm.
float3 BbtsCabinLamp(float3 bl, float3 raw)
{
    float near = saturate((max(raw.r, max(raw.g, raw.b)) - 0.35) / 0.65);
    return bl * float3(1.06, 0.98, 0.86) * (0.36 + 1.42 * near * near);
}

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
    UNITY_BRANCH
    if (_Sc_Surface.z < 0.5 || max(_Sc_Surface.x, _Sc_Surface.y) <= 0.0) // dry, and no snow lies: most of the time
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

// How much sun a surface catches at N·L = `ndl`. Under a low sun the flat ground gets next to nothing by the plain cosine and
// the long shadows of an evening drown in the ambient light; the eye adapts to that light, so the curve lifts it. A high
// sun keeps the plain cosine — the tops stay the brightest faces — and so do a sun under the horizon and the star out in space.
float BbtsSunFacing(float ndl)
{
    float low = _Sc_Look.x * _Sc_LookDay.y * (1.0 - smoothstep(0.30, 0.75, _Sc_LookSunDir.y)) * saturate(_Sc_LookSunDir.y * 12.0);
    return lerp(ndl, ndl * 1.28 / (ndl + 0.28), low);
}

// Water under a white to yellow star keeps its own colour: the light gives it brightness and only a part of its hue. Under an
// orange, red or blue star and in the evening it takes the light's full colour, like the ground (_Sc_LookSunDir.w). `own`
// is the water's own colour, `lit` the plain product. For the classic water (_Sc_WaterMode <= 0.5).
float3 BbtsWaterBody(float3 lit, float3 own)
{
    float3 w = float3(0.2126, 0.7152, 0.0722);
    return lerp(lit, own * (dot(lit, w) / max(dot(own, w), 1e-3)), 0.78 * _Sc_Look.x * saturate(_Sc_LookSunDir.w));
}

// How far a block face's texels fade toward their tile's average colour (0 = untouched). Natural, unpainted
// faces only — plain (tint mode 0), flora (1) and bark (4) — and never a glowing, metal or glossy one; plants keep half,
// their blossoms and berries carry the accents. `mat` = the face's material (r gloss, g metal, a emission). A plant (mode 1) with
// the soft glow (BBTS_SOFT_GLOW in FloraAccent.hlsl, the 0.25 here) counts as one without: by day it must look the same.
float BbtsLookNatural(float mode, float4 mat)
{
    float natural = (mode < 1.5 || (mode > 3.5 && mode < 4.5)) ? 1.0 : 0.0;
    float glows = mode > 0.5 && mode < 1.5 ? 0.25 : 0.01;
    return natural * saturate(1.0 - mat.g * 5.0) * saturate(1.0 - (mat.r - 0.35) * 4.0) * (mat.a > glows ? 0.0 : 1.0);
}

// Holds back only the strongest colours: a surface may stay vivid, but a whole plain at full saturation leaves nothing
// for an accent to stand out from. The hue and the brightness stay, so every world keeps its own colour.
float3 BbtsHoldChroma(float3 albedo, float amount)
{
    float hi = max(albedo.r, max(albedo.g, albedo.b));
    float lo = min(albedo.r, min(albedo.g, albedo.b));
    float sat = (hi - lo) / max(hi, 1e-4);
    float held = sat - max(sat - 0.55, 0.0) * amount;
    float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
    return max(lerp(lum.xxx, albedo, held / max(sat, 1e-4)), 0.0);
}

// Pale ground by day: white sand, yellow sand and snow give back so much of the sun that the picture runs out of brightness and
// their colour, the sun's gold and every small step in them go white. They keep a little of it to themselves; dark ground is
// untouched. The near blocks and the far land ask the same function.
float3 BbtsPaleGround(float3 albedo, float amount)
{
    float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
    // Under a high sun only: in the evening the light is weaker, and pale sand should glow in it.
    float high = lerp(0.35, 1.0, smoothstep(0.15, 0.55, _Sc_LookSunDir.y));
    return albedo * (1.0 - 0.30 * saturate(amount) * high * _Sc_LookDay.x * _Sc_Look.x * smoothstep(0.28, 0.72, lum));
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
//       1.2 = a crown body (petals, blossoms: ChunkMesher.CrownBodies.cs) sways the same, 1.3 = a stiff one stands still.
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
    bool crown = leafCode > 0.5 && leafCode < 1.25; // 1.3 = a stiff crown body (ChunkMesher.LeafCodeCrownBodyStill)
    bool plant = leafCode > 2.95 && leafCode < 3.5; // 2.9 = a stone's crossed picture (ChunkMesher.LeafCodeStone): it stands still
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

// Whether a vertex or a pixel belongs to a tuft of the middle distance (ChunkMesher.LeafCodeCrownTuft = 0.8).
bool BbtsCrownTuft(float leafCode)
{
    return _Sc_LookCrownMid.z > 0.0 && leafCode > 0.7 && leafCode < 0.9;
}

// Micro-block crowns (_Sc_Look2.y = 2) — on top of the crown's rigid sway every small cube rocks a little on
// its own, so the leaves move in the wind. `phaseCode` is the vertex colour's gloss channel: the mesher writes the
// cube's class there as k/255, the same on all of a cube's vertices, so a cube moves as one piece (the world term below
// changes by a fraction of a millimetre across 25 cm). Slow (under half a wave per second), about 2 cm at _Sc_Look2.z = 1,
// stronger with the wind; off with the wind-sway switch. The forward, shadow and depth passes all call it.
float3 BbtsCrownFlutter(float3 wp, float leafCode, float phaseCode)
{
    if (_Sc_Look2.y < 1.5 || _Sc_Wind.w < 0.5 || leafCode < 0.5 || leafCode > 1.25 || BbtsCrownTuft(leafCode)) // a tuft stays on its face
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

// The size of one small cube of an instanced crown, the same in the forward and the depth passes. A tuft's cube grows out of its leaf
// face (`cubeWs` = the middle of its foot there) before the cluster in front of it thins out, and sinks back at the end of its range.
float BbtsCrownPartScale(float3 cubeWs, float3 eye, float leafCode)
{
    if (!BbtsCrownTuft(leafCode))
    {
        return BbtsCrownCubeScale(cubeWs, eye);
    }

    float d = distance(cubeWs, eye);
    return smoothstep(_Sc_LookCrownMid.x, _Sc_LookCrownMid.y, d) * (1.0 - smoothstep(_Sc_LookCrownMid.z - _Sc_LookCrownMid.w, _Sc_LookCrownMid.z, d));
}

// What the screen-door cross-fade leaves of an instanced crown's pixel, below 0 = nothing (for clip). A tuft is whole at any size.
float BbtsCrownPartShown(float3 wp, float3 eye, float2 px, float leafCode)
{
    return BbtsCrownTuft(leafCode) ? 1.0 : BbtsCrownNearShare(wp, eye) - BbtsIgn(px) - 0.0001;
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

// Whether a plant shows its body (1) or its far picture (0): asked for the cell it stands in, so a plant changes as a
// whole. Dissolving one into the other pixel by pixel left a coarse raster of dots over every field of plants at that
// distance, since nothing smooths the noise over time. Each cell has its own distance within the last
// _Sc_LookPlant.y metres of the range, so a field does not change along one ring around the player.
float BbtsPlantNearShare(float3 wp, float3 eye)
{
    float3 cell = floor(wp) + 0.5;
    return step(distance(cell, eye), _Sc_LookPlant.x - _Sc_LookPlant.y * BbtsIgn(cell.xz));
}

// The point a plant's far picture asks from, for a point `wp` on it. A picture that leans or sways over the border of its cell must
// not take the decision of the cell beyond, or a strip of it stands beside the body: it asks from near its middle line. `u` = the
// place along the tile; the two sides of a plane run along it the opposite way round, and the normal tells them apart. The plain
// forms of the solid plants are round, so inward along the normal is toward the middle.
float3 BbtsPlantAsksAt(float3 wp, float leafCode, float3 N, float4 T, float u)
{
    if (leafCode < 0.5)
    {
        return wp - float3(N.x, 0.0, N.z) * 0.3;
    }

    float side = (frac(u * 32.0) * 2.0 - 1.0) * (cross(N, T.xyz).y * T.w > 0.0 ? 1.0 : -1.0);
    return wp - T.xyz * (0.36 * side);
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

// How far `wp` lies in the air a lava lake heats: 1 at the lake's height, 0 from the rims of its canyon up and far out, where
// the land has the sky's haze.
float BbtsMeltLow(float3 wp, float camDist)
{
    return smoothstep(0.0, 1.0, 1.0 - (wp.y - _Sc_LookMelt2.x) * _Sc_LookMelt2.y) * (1.0 - smoothstep(110.0, 260.0, camDist));
}

// The hot mist over a lava lake, 0..1. It is no part of the ground mist: neither the clear air around the eye nor a clear day
// thins it, and it lies on the lava instead of the lowest ground. Only what stands in it is veiled — looking over it from
// one plateau to the next, the air stays clear. It never closes altogether, so the far wall of a canyon shows from inside it.
// `banks` = the wisps halfway and at `wp`.
float BbtsMeltMist(float3 wp, float3 cam, float camDist, float2 banks)
{
    float low = BbtsMeltLow(wp, camDist);
    if (low <= 0.0)
    {
        return 0.0;
    }

    float3 dense = exp(-0.07 * max(float3(cam.y, (cam.y + wp.y) * 0.5, wp.y) - _Sc_LookMelt2.x, 0.0));
    float depth = max(camDist - 8.0, 0.0) * (dense.x + 4.0 * dense.y * banks.x + dense.z * banks.y) / 6.0;
    return min(0.65 * _Sc_LookMelt.a, 0.8) * low * (1.0 - exp(-depth * _Sc_LookMelt2.w));
}

// Whether the haze is air, in which light can be seen (the sunbeams and their colour). Over a world without air it is on as well,
// but stands only for the glow the far ground ends in.
bool BbtsHazeIsAir()
{
    return _Sc_Fog.w > 0.5 && _Sc_ThinGlow.a <= 0.0;
}

// The three haze terms at `wp`, each 0..1: x = the distance veil, y = the height fog (masked by the fragment's skylight,
// the camera's exposure and `heightScale`), z = the cloud band. `noise` = with the wisps and the band's holes (the real
// haze); without them the smooth averages, ALU only (BbtsHazeColor's estimate). Wisps off = the #2406 formula exactly.
float3 BbtsHazeTerms(float3 wp, float skylight, float heightScale, bool noise)
{
    float3 cam = _WorldSpaceCameraPos;
    float camDist = distance(wp, cam);
    float dist = saturate((camDist - _Sc_Fog.x) / max(1.0, _Sc_Fog.y - _Sc_Fog.x));

    // The air itself: a thin veil that sets in behind the clear metres, so one ridge stands out from the next long before the
    // linear haze begins.
    float clean = _Sc_AirLook.x;
    float veilFrom = _Sc_LookDay.z * lerp(0.4, 0.75, clean);
    dist = max(dist, _Sc_LookDay.w * (1.0 - exp(-2.4 * max(camDist - veilFrom, 0.0) / max(_Sc_Fog.y, 1.0))));

    // Far land in clear air: a linear haze is full halfway out, and every ridge behind that is one flat tone. The veil grows by
    // the same share of what is left with every metre, so each ridge keeps a step to the one behind it; it lies thicker over
    // low ground, and only the last stretch of the land melts into the sky, so its cut edge never shows.
    if (_Sc_AirFar.w > 0.0)
    {
        float low = saturate(1.0 - (wp.y - _Sc_FogHeight.x) / 60.0);
        float path = max(camDist - _Sc_AirFar.y, 0.0) / max(_Sc_AirFar.x - _Sc_AirFar.y, 1.0);
        if (clean > 0.0)
        {
            // Clean air is thin close by and thickens toward the horizon, in four soft steps: the ground between two of them keeps
            // its colours, and the land falls into layers instead of one even film. From the middle distance on it is as thick as on any
            // other day: a forest recedes, and the last land is pale enough to run into the mist of the ranges behind it.
            path -= _Sc_AirLook.y * sin(path * 25.1327) / 25.1327;
            path *= lerp(1.0, 0.40 + 0.60 * smoothstep(0.0, 0.65, path), clean);
        }

        float veil = 1.0 - exp(-_Sc_AirFar.z * path * lerp(0.62, 1.2, low));
        dist = lerp(dist, max(veil, smoothstep(lerp(0.92, 0.86, clean), 1.0, camDist / max(_Sc_AirFar.x, 1.0))), _Sc_AirFar.w);
    }

    float height = 0.0;
    float2 banks = float2(1.0, 1.0);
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
                banks.x = BbtsWispAt(mid);
                dm *= banks.x;
            }

            if (dw > 0.002)
            {
                banks.y = BbtsWispAt(wp);
                dw *= banks.y;
            }
        }

        float depth = camDist * (dc + 4.0 * dm + dw) / 6.0;
        depth *= _Sc_LookDay.z > 0.0 ? smoothstep(_Sc_LookDay.z * lerp(0.2, 0.75, clean), _Sc_LookDay.z * lerp(1.0, 2.4, clean), camDist) : 1.0; // what stands close stays clear
        depth *= 1.0 - clean * saturate(_Sc_LookDay.z * 0.75 / max(camDist, 1.0)); // … and the clear metres do not count behind them
        // 0.035 per metre at full strength: ~40 m through dense mist leaves a quarter of the scene.
        height = 1.0 - exp(-depth * 0.035 * _Sc_FogHeight.z);
        height *= saturate(skylight) * _Sc_FogHeight.w * heightScale;
        height *= lerp(1.0, _Sc_AirSky.z, _Sc_AirSky.y); // on a clear day the mist lies in the valleys, it does not bury them
    }

    UNITY_BRANCH
    if (_Sc_LookMelt.a > 0.001 && _Sc_LookMelt2.w > 0.0)
    {
        float hot = BbtsMeltMist(wp, cam, camDist, banks) * saturate(skylight) * _Sc_FogHeight.w * heightScale;
        height = 1.0 - (1.0 - height) * (1.0 - hot);
    }

    float band = 0.0;
    UNITY_BRANCH
    if (_Sc_CloudBand.z >= 0.001 && _Sc_MistCam.w >= 0.001)
    {
        band = BbtsBandAmount(wp, cam, camDist, noise);
    }

    return float3(dist, height, band);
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

// The haze near lava and crystals takes their light's colour — fully at and below the lights' height, a
// quarter of it high above them, and only as far out as the light carries: the far land's haze is the sky's (a few crystals beside
// the player must not dye the horizon). Zero globals (no lights around): the colour passes through. Low over a lava lake
// nearly all of the haze is the hot mist's colour, however many crystals stand on the plateaus around it.
float3 BbtsGlowHaze(float3 colour, float3 wp)
{
    UNITY_BRANCH
    if (_Sc_LookGlowHaze.a <= 0.001)
    {
        return colour;
    }

    float low = saturate(1.0 - (wp.y - _Sc_LookGlowHaze2.x) * _Sc_LookGlowHaze2.y);
    float camDist = distance(wp, _WorldSpaceCameraPos);
    float carries = 1.0 - smoothstep(40.0, max(_Sc_LookGlowHaze2.z, 60.0), camDist);
    colour = lerp(colour, _Sc_LookGlowHaze.rgb, saturate(_Sc_LookGlowHaze.a) * (0.25 + 0.75 * low) * carries * _Sc_LookGlowHaze2.w);
    if (_Sc_LookMelt.a > 0.001)
    {
        colour = lerp(colour, _Sc_LookMelt.rgb, 0.85 * saturate(_Sc_LookMelt.a) * BbtsMeltLow(wp, camDist));
    }

    return colour;
}

// The parts of the sky low over the horizon. The sky dome, the end of the haze and the mirrored sky are built from the same
// functions, so far land, water and sky meet without a seam. `d` = a direction (unit length), `sky` = the sky's own colour.

// How much of the zenith's colour the sky has at the height `up` of a direction (0 at the horizon). In clean air it comes lower down:
// the sky is deep above a pale rim. The dome and the mirrored sky ask the same function.
float BbtsZenithRise(float up)
{
    return smoothstep(0.0, _Sc_AirLook.z > 0.0 ? _Sc_AirLook.z : 0.40, saturate(up));
}

// How far `d` lies on the sun's side of the sky: 1 toward it, -1 across from it, 0 overhead (and everywhere under a sun that
// stands overhead itself, which has no side).
float BbtsSunAzimuth(float3 d)
{
    float2 sun = _Sc_FogSunDir.xz / max(length(_Sc_FogSunDir.xz), 0.33);
    return clamp(dot(d.xz, sun), -1.0, 1.0);
}

// The star's side of the sky: brighter and warmer, widest low over the horizon, fading upward and around it — the glow zone
// every other direction is cooler than. What the sky gains there. Nothing at night, under water, in heavy weather or without
// air (_Sc_FogSun.a), and nothing in a sky painted in the data (_Sc_AirSky.w). Under a high sun a second band joins it, narrow
// and low over the horizon where the sky is pale: higher up a warm light added to a blue sky only greys it. The band is a deeper
// shade of the star's own hue. A sky that is bright already takes less of it, and one yellower than its warm star keeps its yellow.
float3 BbtsSkyWarm(float3 d, float3 sky)
{
    float much = saturate(_Sc_FogSun.a * 2.0) * _Sc_AirSky.w;
    UNITY_BRANCH
    if (much <= 0.0)
    {
        return float3(0.0, 0.0, 0.0);
    }

    float3 w = float3(0.2126, 0.7152, 0.0722);
    float up = max(d.y, 0.0);
    float skyLum = dot(sky, w);
    float toward = max(0.5 + 0.5 * BbtsSunAzimuth(d), 1e-4);
    float noon = lerp(1.0, 0.62, saturate(_Sc_FogSunDir.y));
    float side = pow(toward, 2.6) * exp(-3.4 * up) * noon;
    float direct = saturate(dot(d, normalize(_Sc_FogSunDir.xyz + float3(0.0, 1e-4, 0.0))));
    // The lower the sun, the more green and blue its light has lost on the way: amber to orange, never a pale cream.
    float low = saturate(1.0 - 1.6 * abs(_Sc_FogSunDir.y));
    low *= smoothstep(1.3, 2.5, _Sc_FogSun.r / max(_Sc_FogSun.b, 1e-3)); // a blue star's evening stays cool
    float3 warm = _Sc_FogSun.rgb * lerp(float3(1.0, 1.0, 1.0), float3(1.0, 0.64, 0.33), low);
    warm /= max(dot(warm, w), 1e-3);
    float gain = (0.95 + 0.45 * low) * side + 0.8 * direct * direct * exp(-3.0 * up);
    float3 glow = lerp(sky, warm * skyLum, lerp(0.62, 0.85, low)) * gain;

    float3 deep = warm * sqrt(max(warm, 0.0));
    deep.b = lerp(deep.b, min(deep.b, sky.b / max(skyLum, 1e-3)), saturate(2.0 * (deep.r - deep.b)));
    float band = smoothstep(0.28, 0.55, _Sc_FogSunDir.y) * toward * toward * toward * toward * exp(-13.0 * up) * noon;
    glow += deep * (1.3 * band * skyLum / (max(dot(deep, w), 1e-3) * (1.0 + 0.5 * max(skyLum - 0.45, 0.0))));
    return glow * much;
}

// Across from the sun the sky turns toward its second, cooler hue: rgb = that colour, a = how much of the sky it covers.
float4 BbtsSkyCool(float3 d, float3 sky)
{
    float share = pow(max(0.5 - 0.5 * BbtsSunAzimuth(d), 1e-4), 1.2) * exp(-1.2 * max(d.y, 0.0));
    float window = saturate(dot(d, normalize(_Sc_FogSunDir.xyz + float3(0.0, 1e-4, 0.0)))); // nothing lies over the sun itself
    share *= (1.0 - pow(window, 12.0)) * saturate(_Sc_FogSun.a * 2.0) * _Sc_AirCool.a;
    return float4(_Sc_AirCool.rgb * (dot(sky, float3(0.2126, 0.7152, 0.0722)) * 1.12), saturate(share));
}

// The colour the light takes on its long way through the air at a low sun.
float3 BbtsLowSunTint(float sunY)
{
    return lerp(float3(1.0, 1.0, 1.0), float3(1.0, 0.55, 0.25), saturate(1.0 - abs(sunY) * 2.0));
}

// The bright band along the horizon and, at a low sun, its glow on the sun's side. `light` = the sun's light.
float3 BbtsHorizonBand(float3 d, float3 sky, float3 light)
{
    float fall = 1.0 - saturate(d.y);
    fall *= fall * fall;
    float toward = saturate(BbtsSunAzimuth(d));
    float low = saturate(1.0 - abs(_Sc_FogSunDir.y) * 2.0);
    float3 band = sky * (fall * lerp(0.5, 0.28, saturate(_Sc_FogSun.a * 2.0) * _Sc_Look.x));
    // Over a whole field of lava the horizon burns in its light; a few crystals (Sky.GlowHaze.cs, FewLightsShare) do not reach it.
    float field = saturate((_Sc_LookGlowHaze2.w - 0.35) / 0.65) * saturate(_Sc_LookGlowHaze.a);
    band += _Sc_LookGlowHaze.rgb * float3(1.0, 3.2, 1.0) * (0.85 * field * exp(-9.0 * max(d.y, 0.0))); // amber where it is brightest
    return band + light * BbtsLowSunTint(_Sc_FogSunDir.y) * (fall * toward * toward * toward * low * lerp(1.1, 0.7, saturate(_Sc_AirSky.w * 4.0))); // a switch: any warm side at all has its own glow there
}

// The night sky's own faint light in the direction `d`: a veil over the horizon, almost nothing overhead, so ridges, trees and
// roofs stand as dark shapes before it. It is added to sky and far haze only — the ground gets no brighter — and laid over
// nothing: the stars keep their sky.
float3 BbtsNightGlow(float3 d)
{
    float3 w = float3(0.2126, 0.7152, 0.0722);
    float3 own = _Sc_FogSky.rgb / max(dot(_Sc_FogSky.rgb, w), 1e-4);
    float night = 1.0 - smoothstep(0.12, 0.35, _Sc_LookSunHue.a);
    return lerp(float3(0.62, 0.98, 1.75), own, 0.12) * (night * _Sc_Look.x * (0.006 + 0.068 * exp(-4.5 * max(d.y, 0.0))));
}

// What the sky dome shows where the view `V` leaves the land: the colour the haze ends in.
float3 BbtsHorizon(float3 V, float3 sky)
{
    if (_Sc_AirSky.x <= 0.0)
    {
        return sky;
    }

    float3 d = normalize(float3(V.x, max(V.y, 0.0), V.z) + float3(1e-4, 0.0, 1e-4));
    float3 light = _Sc_LookSunHue.rgb * _Sc_LookSunHue.a;
    float halo = saturate(dot(d, normalize(_Sc_FogSunDir.xyz + float3(0.0, 1e-4, 0.0))));
    halo *= halo;
    halo *= halo;
    float3 seen = sky + BbtsHorizonBand(d, sky, light) + BbtsSkyWarm(d, sky) + light * BbtsLowSunTint(_Sc_FogSunDir.y) * (halo * halo * 0.5);
    UNITY_BRANCH
    if (_Sc_LookSunHue.a < 0.35)
    {
        seen += BbtsNightGlow(d);
    }

    float4 cool = BbtsSkyCool(d, sky);
    return lerp(sky, lerp(seen, cool.rgb, cool.a), _Sc_AirSky.x);
}

// The haze colour for the terms: the distance veil, the mist in its own lit colour (#3271; the veil's while _Sc_MistColor.a is 0)
// and the band in the lit cloud colour (#3272) — each catches some of the sun's warmth — mixed by the terms' weights.
float3 BbtsHazeMix(float3 wp, float3 terms)
{
    float3 sky = (_Sc_FogSky.a < 0.5) ? float3(1.0, 1.0, 1.0) : _Sc_FogSky.rgb;
    sky = _Sc_ThinGlow.a > 0.0 ? _Sc_ThinGlow.rgb : sky; // without air the far ground ends in the glow, not in the black sky
    float camDist = distance(wp, _WorldSpaceCameraPos);
    float3 V = (wp - _WorldSpaceCameraPos) / max(camDist, 1e-4);
    float sunward = dot(V, normalize(_Sc_FogSunDir.xyz + float3(0.0, 1e-4, 0.0)));

    // The air in front of a hill is darker than the sky behind it and leans to the sky's cool hue, the more the nearer the hill:
    // so every ridge stands out, paler than the one before it and still a step from the sky; toward the sun it keeps more of the
    // glow. Only at the very end of the view the haze is exactly the sky's colour there. At night the air is darker than the
    // sky as well, never a pale band.
    float along = camDist / max(lerp(_Sc_Fog.y, _Sc_AirFar.x, _Sc_AirFar.w), 1.0);
    // In clean air the cool hue reaches further out and the air is lighter: a veil of light before the far land, never a brown one.
    float clean = _Sc_AirLook.x;
    float4 air4 = lerp(float4(0.62, 0.18, 0.60, 0.90), float4(0.70, 0.42, 0.72, 0.97), clean); // the cool share near and far, the depth near and far
    float ending = smoothstep(lerp(0.92, 0.86, clean), 1.0, along);
    float farther = smoothstep(0.15, 0.92, along);
    float day = saturate(_Sc_FogSun.a * 2.0);
    float3 horizon = BbtsHorizon(V, sky);
    float share = saturate(_Sc_AirCool.a * 2.0) * day * (lerp(air4.x, air4.y, farther)) * saturate(0.85 - 0.35 * sunward) * saturate(camDist / 80.0);
    float depth = lerp(lerp(0.85, air4.z, day), lerp(0.97, air4.w, day), farther);
    float3 cool = _Sc_AirCool.rgb * dot(horizon, float3(0.2126, 0.7152, 0.0722));
    float3 air = lerp(horizon, cool, saturate(share) * _Sc_AirSky.y) * lerp(1.0, depth, _Sc_AirSky.y);
    air = lerp(air, horizon, ending);

    float toSun = pow(saturate(sunward), 8.0) * _Sc_FogSun.a * (1.0 - ending * _Sc_AirSky.x) * (1.0 - 0.65 * clean); // warm toward a low sun only
    float3 veil = lerp(air, _Sc_FogSun.rgb, toSun);
    if (_Sc_MistColor.a < 0.001 && _Sc_CloudBand.z < 0.001)
    {
        return BbtsGlowHaze(veil, wp); // no mist colour of its own and no band: one colour for all of it
    }

    // The mist's own colour belongs to the valley it lies in; far out it is one more veil of the air.
    float3 own = lerp(_Sc_MistColor.rgb, _Sc_FogSun.rgb, toSun * 0.6);
    float3 valley = lerp(max(own, air), air * 1.1, lerp(0.35, 0.80, clean)); // on a clean day the valley's mist is lit by the sky
    own = lerp(own, lerp(valley, horizon, smoothstep(0.4, 0.92, along)), _Sc_AirSky.y);
    float3 mist = lerp(veil, own, saturate(_Sc_MistColor.a));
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

// The thin air of a night, laid behind the haze `haze` (rgb, amount): from a few metres on it lifts whatever stands there by the
// same small cool step, so a trunk or a tower is a dark blue shape and no black hole. Too thin to hide anything, and none while the eye
// is in a cave or a room. The first metres go by the skylight of what stands there, so a dark doorway close by stays dark; farther
// off it is the air outdoors that lies before a thing, however little sky the thing itself has: under the crown of a giant tree no
// skylight is left and no night fill, and its trunk stood as a black hole in the land.
// Where there is none the haze goes back as it came: in a ship's cabin in the evening _Sc_Fog.z and with it the haze lie a
// little below 0 (the cabin's fill rises over 1), and the division would turn the dark land outside the windows into glaring light.
float4 BbtsNightAir(float4 haze, float camDist, float skylight)
{
    float open = max(saturate(skylight * 2.0), 0.7 * smoothstep(15.0, 45.0, camDist));
    float thin = _Sc_NightAir.a * (1.0 - exp(-max(camDist - 6.0, 0.0) / 45.0)) * open * saturate(_Sc_FogHeight.w) * saturate(_Sc_Fog.z);
    if (thin <= 0.0)
    {
        return haze;
    }

    float all = 1.0 - (1.0 - haze.a) * (1.0 - thin);
    return float4((haze.rgb * haze.a + _Sc_NightAir.rgb * (thin * (1.0 - haze.a))) / max(all, 1e-4), all);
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
    float amount = BbtsHazeCombine(terms, skylight);
    float camDist = distance(wp, _WorldSpaceCameraPos);
    float4 haze = float4(_Sc_FogSky.rgb, amount); // clear air right in front of the eye: no colour to work out for most of the picture
    if (amount >= 0.002 || camDist >= 60.0 + 22.0 * _Sc_AirLook.x)
    {
        haze.rgb = BbtsHazeMix(wp, terms);
    }

    UNITY_BRANCH
    if (_Sc_NightAir.a > 0.0)
    {
        haze = BbtsNightAir(haze, camDist, skylight);
    }

    return haze;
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

// The colour a warm lamp was made with, at any distance from it. The flood that carries block light through the world takes the
// same step off red, green and blue in every cell, so a golden lamp loses its blue first, then its green, and ends in a deep red
// that leaves an orange wall without any colour but red. The distance between red and green does not change on the way, and it
// names the lamp: the light gets back the green it set out with, and the little blue that belongs to it. Only a golden lamp is
// named so (a torch, a lantern, a warm strip); a red lamp, embers and melt have little green from the start and stay as they
// are, white, yellow and cold lamps too. A light that already has its lamp's colour comes out as it went in.
// rgb = the light, a = how surely it is a golden lamp's.
float4 BbtsLampHue(float3 bl)
{
    const float3 w = float3(0.2126, 0.7152, 0.0722);
    float top = max(bl.r, max(bl.g, bl.b));
    if (top < 0.002)
    {
        return float4(bl, 0.0); // most of the world lies in no lamp's light
    }

    float3 hue = saturate(bl / top);
    float3 shown = pow(hue + 1e-5, 1.0 / 2.2);                                      // as the flood counts: display values
    float level = saturate(top / clamp(dot(shown, w) / dot(hue + 1e-5, w), 1.0, 1.5)); // what is left of the brightest channel
    float green = 1.0 - level * (1.0 - shown.g);
    float blue = min(1.0 - level * (1.0 - shown.b), max(2.35 * (green - 0.60), 0.0)); // gone long before the green: taken from the golden lamps' own row
    float golden = smoothstep(0.90, 1.0, hue.r) * smoothstep(0.0005, 0.01, hue.g) * saturate(3.0 * (hue.g - hue.b) / max(hue.g, 1e-3))
                 * smoothstep(0.58, 0.70, green) * (1.0 - smoothstep(0.95, 1.0, green));
    // A shade deeper than at the lamp itself: the rim of a pool of lamp light is orange, never red.
    float3 own = top * float3(1.0, max(0.78 * pow(green, 2.2), hue.g), max(0.60 * pow(blue + 1e-5, 2.2), hue.b));
    return float4(lerp(bl, own, golden), golden);
}

// How far the day outshines the lamps outdoors: in full until the sun has set, however low it stands, and gone with the last of the
// dusk. Nothing in a station.
float BbtsLampDay()
{
    return max(_Sc_LookDay.x, smoothstep(-0.22, 0.02, _Sc_LookSunDir.y)) * _Sc_LookDay.y;
}

// How surely a light is the outermost rim of a golden lamp's pool: its last cells hold nothing but a weak red and cannot be told
// from a red lamp's. Around a lava field that same red is the melt's own light and stays, and beside a field of fire plants too.
// Crystals and glowing plants of any other colour have no red to give: at night a lamp among them ends as softly as elsewhere.
float BbtsLampRim(float3 bl)
{
    float top = max(bl.r, max(bl.g, bl.b));
    float3 glow = _Sc_LookGlowHaze.rgb;
    float red = max(_Sc_LookMelt2.z, saturate((glow.r - 2.2 * max(glow.g, glow.b)) * 2.5 / max(glow.r, 1e-4)));
    float melt = _Sc_LookGlowHaze.a * lerp(1.0, saturate(red), _Sc_LookDay.y * (1.0 - BbtsLampDay()));
    return saturate(1.0 - 12.0 * max(bl.g, bl.b) / max(top, 1e-4)) * (1.0 - smoothstep(0.24, 0.40, top)) * saturate(1.0 - 2.0 * melt);
}

// The skylight a lamp's light on wild ground goes by. Under an awning, a roof's edge or a crown the ground has only the shade's
// share of the sky, but it lies outdoors all the same: at night the rim of a golden lamp's pool runs out there as it does beside it
// and leaves no red square. `wild` = how surely this is natural ground (0 for all that is built: rooms keep their light).
float BbtsLampSky(float3 bl, float skylight, float wild)
{
    float outdoors = smoothstep(0.30, 0.54, skylight) * _Sc_LookDay.y * (1.0 - BbtsLampDay());
    return lerp(skylight, 1.0, saturate(wild) * outdoors * BbtsLampRim(bl));
}

// The light of placed lamps as every surface gets it — blocks, meadow and plants alike, so nothing outshines the ground it
// stands on: a golden lamp keeps its colour to the end of its reach, flames breathe, the cosiness slider lifts it, and right
// beside a lamp it runs into a shoulder, where a wall keeps its colour and its pattern instead of burning out. The weaker rest
// of the light stays as it is. Under the open sky (`skylight` 1) the shoulder is half as strong: a lamp in the night may
// dazzle, and its pool runs out softly instead of ending with its last cell.
// On a desktop on Medium and High (_Sc_LookEdge.z) the middle of the pool is wider: the fall-off below leaves less than half of the
// light from the middle of the way on, and walls and paving stood there as black as the night. The last two cells keep it.
float3 BbtsLampLight(float3 bl, float3 wp, float skylight)
{
    float4 own = BbtsLampHue(bl);
    float top = max(bl.r, max(bl.g, bl.b));
    float open = _Sc_Look.x * smoothstep(0.40, 0.95, skylight);
    float rim = BbtsLampRim(bl) * open; // the rim turns orange and fades out
    own.g += 0.30 * top * rim;
    own.rgb *= lerp(1.0, smoothstep(0.08, 0.36, top), rim);
    // At night the pool is bright under its lamp and falls off toward its rim, where the plain light would lie evenly to its end.
    float night = max(open * own.a, rim) * _Sc_LookDay.y * (1.0 - BbtsLampDay());
    float close = smoothstep(0.15, 1.0, top);
    own.rgb *= lerp(float3(1.0, 1.0, 1.0), lerp(0.40, 3.00, close * close) * float3(1.0, 0.77, 0.66), night);

    float3 lamp = BbtsBlockLightFlicker(own.rgb, wp) * BbtsCozyLightGain(); // #2396: warm fixtures breathe, cold ones stay steady
    float over = max(max(lamp.r, max(lamp.g, lamp.b)) - 0.3, 0.0);
    float wide = 1.0 + 0.9 * _Sc_LookEdge.z * night * smoothstep(0.12, 0.40, top) * (1.0 - close * close);
    return lamp * wide / (1.0 + _Sc_Look.x * lerp(0.7, 0.35, saturate(skylight)) * over);
}

// Under the open sky the day outshines a lamp, a crystal and a glowing plant; melt stays strong at any hour (the block shader's
// rule, for the meadow and the plants beside the blocks).
float BbtsOpenDayGlow(float3 lamp, float skylight)
{
    float molten = saturate((lamp.r - 2.2 * max(lamp.g, lamp.b)) * 2.5 / max(lamp.r, 1e-4));
    return lerp(1.0, lerp(0.32, 1.0, molten), BbtsLampDay() * _Sc_Look.x * smoothstep(0.40, 0.95, skylight));
}

// The night's faint cool fill on open-sky surfaces: strongest while the world light is weak, gone by day. A top takes up to
// 55 % more of it than a wall, and in a moonlit night (_Sc_NightLook.x) every face takes the moon's own light by the angle it stands
// at to it: tops and the sides turned to it are clearly lit, about twice as bright as the others, which keep the plain fill. `N` must
// be the surface's own world normal, normalised.
float3 BbtsNightFill(float3 light, float3 N, float skylight)
{
    float weak = saturate(0.6 - dot(light, float3(0.299, 0.587, 0.114)));
    // Moonlight from above: roofs, snow and crowns lie in it, walls keep the plain fill, so the land has form in the dark.
    float form = 1.0 + 0.55 * saturate(N.y) * _Sc_Look.x;
    form += _Sc_NightLook.x * 2.20 * saturate(dot(N, -_Sc_LookSunDir.xyz)); // the moon stands across from the sun
    return lerp(float3(0.10, 0.13, 0.20), float3(0.225, 0.290, 0.440), _Sc_Look.x) * (saturate(skylight) * weak * form);
}

// What a surface gives back of BbtsNightFill, in place of its plain colour. Black bark, basalt and dark roofs give back next to
// nothing of a faint light and stood in the night as holes; they give back a little of its blue instead, as a dark thing with a skin
// does. So does the deep violet or green of a crown, a little, by how dark it is. Everything lighter is its own colour, and by day
// the fill is gone, so nothing changes there.
float3 BbtsNightBody(float3 albedo)
{
    float black = saturate(1.0 - dot(albedo, float3(0.2126, 0.7152, 0.0722)) / 0.14);
    return albedo + float3(0.030, 0.036, 0.050) * (black * _Sc_NightLook.z);
}

// The blue-grey light black stone of brightness `lum` takes in a lava world (_Sc_LookMelt2.z), by its own pattern, tops a little
// more than walls. The blocks and the far land ask the same function, or the last chunks would end in a step.
float3 BbtsCharcoal(float lum, float up)
{
    return float3(0.42, 0.66, 1.00) * (0.75 * lum * (0.80 + 0.20 * up));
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
