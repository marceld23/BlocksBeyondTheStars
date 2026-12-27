// Shared surface looks: a smooth 2D noise with its slope, the sky a glossy face mirrors, the open water's ripples and its
// mirror, the lava's crust and the ice. Included by BlockAtlasTransparent (water), FarTerrain (the far sea), BlockAtlas
// (gloss, lava), LitColor (tools, figures) and PlantBody (crystals). Needs AtmosphereCommon.hlsl before it.
#ifndef BBTS_LOOK_SURFACE_INCLUDED
#define BBTS_LOOK_SURFACE_INCLUDED

float4 _Sc_SkyZenith; // Sky.Look.cs: rgb = the sky's colour overhead (linear), a = the gradient's strength (0 = none)
float4 _Sc_LookSea;   // FarTerrainView.cs: x = 1 where the planet's own data names its water colour, y = 1 while a painted water tile shows, z = where the far sea begins (m from the player, 0 = there is none), w = 1 while the planet's ground tile is a painted one, -1 on a world whose ground is shining crystal (the far land glows there), 0 otherwise

// One texel per tile of the block atlas (BlockTextureAtlas.CalmTiles.cs): 0 = a tile a player painted, 1 = a tile the texture
// calm may fade toward its mean, in between = a tile that is drawn calm already.
TEXTURE2D(_Sc_LookTileMask);

#include "DesktopSwitch.hlsl"
BBTS_FINE_SWITCH(float4, _Sc_LookGround); // GameLook.Near.cs, Medium and High (0 elsewhere): x = how far pale ground in the sun is held below white (BbtsPaleKnee), y = 1: a plain of crystal is one body of ice-like stone instead of a field of tiles

// Pale ground in full sun, held back as a whole before the tone curve does it channel by channel: there yellow sand ran to nearly
// white, and its grain, its ripples and its steps with it. `lit` = the light on the face's plane and `albedo` the colour of the
// ground as a whole, so all texels of a face take the same factor and the pattern keeps its contrast. What light a face has beyond
// that of the shade is cut to one share for the whole land, by the sun that level ground gets at this hour: a knee for each face
// alone would bring the sides of a step and its top to the same brightness. Red sand, grass, dark ground and all shade are not
// touched, snow stays the whitest there is, and pale sand may glow in the evening. Under a strongly coloured sun snow is not white
// either: there it gives up a part of its exemption, or the curve washes the sun's colour out of it. `held` 0..1 = the look may
// change the face.
float BbtsPaleKnee(float3 albedo, float3 lit, float held)
{
    float over = 0.62 * max(lit.r, max(lit.g, lit.b)) - 0.40;
    float pale = smoothstep(0.16, 0.42, dot(albedo, float3(0.2126, 0.7152, 0.0722)));
    UNITY_BRANCH
    if (_Sc_LookGround.x * held * _Sc_LookDay.x <= 0.0 || over <= 0.0 || pale <= 0.0)
    {
        return 1.0;
    }

    float level = 0.62 * _Sc_Look.w * _Sc_LookSunHue.a * max(_Sc_LookSunHue.r, max(_Sc_LookSunHue.g, _Sc_LookSunHue.b)) * BbtsSunFacing(saturate(_Sc_LookSunDir.y));
    float kept = 0.65 / (0.65 + level);
    float white = smoothstep(0.55, 0.85, min(albedo.r, min(albedo.g, albedo.b)) / max(max(albedo.r, max(albedo.g, albedo.b)), 1e-3));
    white *= 1.0 - 0.35 * (1.0 - smoothstep(0.30, 0.65, min(lit.r, min(lit.g, lit.b)) / max(max(lit.r, max(lit.g, lit.b)), 1e-3)));
    float weight = pale * (1.0 - 0.85 * white) * lerp(0.15, 1.0, smoothstep(0.20, 0.60, _Sc_LookSunDir.y));
    return lerp(1.0, (0.40 + over * kept) / (0.40 + over), weight * _Sc_LookGround.x * held * _Sc_LookDay.x * _Sc_Look.x);
}

float BbtsTileMask(float2 uv)
{
    return LOAD_TEXTURE2D_LOD(_Sc_LookTileMask, (int2)(uv * 32.0), 0).r;
}

// 1 = the look may hold this tile's strongest colours back, 0 = a player painted it, so its colours stay.
float BbtsTileHeld(float mask)
{
    return mask > 0.002 ? 1.0 : 0.0;
}

float BbtsHash2(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

// Value noise with its exact slope: x = the value 0..1, yz = d/dp. The quintic blend keeps the slope smooth, so the
// mirror never shows the lattice (sums of axis-aligned sines drew loops up close and a grid far out).
float3 BbtsNoise2(float2 p)
{
    float2 c = floor(p);
    float2 f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
    float a = BbtsHash2(c);
    float b = BbtsHash2(c + float2(1.0, 0.0));
    float d = BbtsHash2(c + float2(0.0, 1.0));
    float e = BbtsHash2(c + float2(1.0, 1.0));
    float k = a - b - d + e;
    return float3(a + (b - a) * u.x + (d - a) * u.y + k * u.x * u.y,
                  du * (float2(b - a, d - a) + k * u.yx));
}

// One octave of ripples: long low crests about `size` metres apart, each octave running its own way, so no two line up.
// Returns the slope.
float2 BbtsRipple(float2 p, float size, float octave, float t)
{
    float turn = 0.9 * sin(octave * 2.4 + 0.6);
    float2 dir = float2(cos(turn), sin(turn));
    float2 side = float2(-dir.y, dir.x);
    float2 q = float2(dot(p, dir) / 1.9, dot(p, side)) / size;
    q += 0.35 * sin(q.yx * float2(1.3, 0.9) + octave * 1.7); // no crest runs dead straight, none is as long as the next
    float2 g = BbtsNoise2(q + float2(octave * 17.3, t * 0.55 / sqrt(size))).yz;
    // Small ripples stand steeper than long swells, so far water, where only the swells are left, lies flatter.
    return (dir * (g.x / 1.9) + side * g.y) * (0.030 / (1.0 + 0.09 * size));
}

// The surface's slope at `p` (metres): xy = how steeply it rises along x and z, z = the mean slope of the waves that are
// smaller than a pixel here. Water carries waves of every length; drawn are always the four octaves that begin at the finest
// one the pixels at this place can show, which follows from the distance and from how flat the view is (`down` = the eye's way
// down, 0 = level). So the ripples stay a few pixels high from the shore to the horizon and grow longer and flatter on the way,
// as on a real lake. One octave fades in while the finest fades out, so nothing pops. What is finer than a pixel makes the
// mirror softer and the sun's path wider (z) instead of noise. Slow gusts leave smoother and rougher stretches.
float3 BbtsWaterSlope(float2 p, float t, float dist, float down)
{
    float pixel = dist * 2.0 / (max(abs(UNITY_MATRIX_P._m11), 0.1) * max(_ScaledScreenParams.y, 1.0)) / max(down, 0.02);
    float finest = log2(max(pixel * 5.0 / 0.17, 1.0)); // about five pixels a crest: finer ones flickered in rows of dashes
    float o = floor(finest);
    float f = finest - o;
    float size = 0.17 * exp2(o);
    float gust = BbtsNoise2(float2(0.82 * p.x + 0.57 * p.y, -0.57 * p.x + 0.82 * p.y) / float2(85.0, 34.0) + float2(t * 0.006, t * 0.02)).x;
    float2 s = BbtsRipple(p, size, o, t) * (1.0 - f)
             + BbtsRipple(p, size * 2.0, o + 1.0, t)
             + BbtsRipple(p, size * 4.0, o + 2.0, t)
             + BbtsRipple(p, size * 8.0, o + 3.0, t) * f;
    float lost = 0.050 * (1.0 - exp(-0.55 * finest));
    return float3(s, lost) * (lerp(0.60, 1.40, gust));
}

// The hue of a world's water from its water colour `tint` (linear). A colour drawn from the seed leans to blue-green, as deep
// water does — a pure signal blue reads as paint; one its planet's data names is kept as it is.
float3 BbtsWaterHue(float3 tint)
{
    float blue = max(lerp(tint.b, min(tint.b, 2.4 * tint.g), 0.8), 0.6 * tint.g);
    float3 own = float3(tint.r * 0.6, tint.g, blue);
    own = lerp(own, dot(own, float3(0.2126, 0.7152, 0.0722)).xxx, 0.14); // no water is one pure channel: that is bottle glass
    return lerp(own, tint, saturate(_Sc_LookSea.x));
}

// The water's own colour, as deep water sends the light back: its hue (BbtsWaterHue), dark and saturated; brighter where the
// planet's data names the colour. Dark on purpose, but never black: near the viewer one looks into it and should see its colour.
float3 BbtsWaterDeep(float3 hue)
{
    float named = saturate(_Sc_LookSea.x);
    float lum = max(dot(hue, float3(0.2126, 0.7152, 0.0722)), 1e-3);
    float level = clamp(lum * lerp(0.36, 0.55, named), lerp(0.030, 0.022, named), lerp(0.080, 0.24, named));
    return hue * (level / lum);
}

// The lower tiers draw neither the ripples nor what they mirror, so their water's body carries its colour alone and is this much
// brighter than the richer tiers'; the near water and the far sea take the same factor.
#define BBTS_WATER_PLAIN lerp(1.25, 1.6, saturate(_Sc_LookSea.x))

// What the classic water without a colour of its own is made of: a deep teal blue.
#define BBTS_WATER_CLASSIC float3(0.022, 0.19, 0.42)

// How much of the bed's light comes through `way` metres of water, per channel: the water's own hue travels farthest. Even a
// hand of water dims and tints what lies in it, after two metres the water's colour has the upper hand, and below about five only
// shapes are left: the shore shows its bed, a lake its depth.
float3 BbtsWaterClear(float3 hue, float way)
{
    float3 reach = sqrt(saturate(hue / max(max(hue.r, max(hue.g, hue.b)), 1e-3)));
    float3 swallow = lerp(float3(1.10, 1.10, 1.10), float3(0.34, 0.34, 0.34), reach);
    return 0.88 * exp(-swallow * way);
}

// The bed as one sees it through `depth` metres of water: its light runs into the water's hue at about its own brightness, so
// yellow or orange sand turns turquoise on the way down. Dimming alone laid blue over orange, and the two made a murky grey.
float3 BbtsWaterBed(float3 bed, float3 hue, float depth)
{
    float3 w = float3(0.2126, 0.7152, 0.0722);
    float same = dot(bed, w) / max(dot(hue, w), 1e-3);
    float most = max(bed.r, max(bed.g, bed.b)) / max(max(hue.r, max(hue.g, hue.b)), 1e-3);
    return lerp(bed, hue * min(same, most), 0.62 * (1.0 - exp(-1.0 * max(depth, 0.0)))); // sand stays sand in the shallows
}

// How far the moon lights the water: it stands across from a sun well under the horizon, as for the clouds. 0 in a station.
float BbtsMoonUp()
{
    return smoothstep(0.20, 0.34, -_Sc_LookSunDir.y) * _Sc_LookDay.y;
}

// 1 at night, when the sky's own glow and the stars are all that lies on the water … 0 by day.
float BbtsWaterNight()
{
    return (1.0 - smoothstep(0.12, 0.35, _Sc_LookSunHue.a)) * _Sc_Look.x * saturate(_Sc_AirSky.x);
}

// The light in the water's body: the sky's from all sides, the sun's by `direct` (N·L × shadow), and the faint cool fill that
// keeps water at night from falling below the land. `open` = the skylight. The light gives brightness and only a part of its
// hue, under every star and in the evening too: orange light multiplied into teal is mud. The orange of an evening sea is the
// sky and the sun in its mirror.
float3 BbtsWaterLit(float3 light, float3 sunLight, float direct, float open)
{
    float3 even = lerp(light, dot(light, float3(0.2126, 0.7152, 0.0722)).xxx, _Sc_Look.x * lerp(0.35, 0.70, saturate(_Sc_LookSunDir.w)));
    return even * (0.55 + 0.45 * direct) + BbtsNightFill(sunLight, float3(0.0, 1.0, 0.0), open);
}

// The light and dark sides of the ripples in the water's own colour. Slight: a ripple is seen by what it mirrors, and strong
// sides would draw dark bands on calm water.
float BbtsWaterFacet(float2 slope, float3 toSun)
{
    return 1.0 + clamp(-dot(slope, normalize(toSun.xz + float2(1e-3, 1e-3))) * 2.0, -0.16, 0.22);
}

// The cosine between the ripple's normal `n` and the way to the eye. Waves too small to see turn their near sides to the eye, so
// rough water far out keeps more of its own colour than a flat sheet would. The tilt counts more than it is steep: crests that
// turn away are streaks of bare sky, the sides toward the eye show the water's own colour, and the two do not mix to one tone.
float BbtsWaterFacing(float3 Vw, float3 n, float lost)
{
    return saturate(dot(-Vw, normalize(float3(n.x * 1.7, n.y, n.z * 1.7))) + 0.8 * lost);
}

// The surface seen from under it, `slope` = its ripples. x = how far one looks out through it: Snell's window, open overhead and shut
// beyond the critical angle (48.6 degrees, cosine 0.66), where water mirrors only itself. y = the light and dark sides of the ripples.
float2 BbtsWaterBelow(float3 Vw, float2 slope)
{
    if (Vw.y <= 0.0) { return float2(1.0, 1.0); } // looked down on (the eye just over the surface, a pool farther down) it is a thin sheet
    float steep = saturate(dot(Vw, normalize(float3(-slope.x, 1.0, -slope.y))));
    float side = dot(slope, normalize(Vw.xz + float2(1e-3, 1e-3)));
    return float2(0.85 * smoothstep(0.52, 0.80, steep), 1.0 + clamp(side * 2.0, -0.10, 0.14));
}

// The way a look at the water goes on into the sky. The waves too small to see show their near sides, which are tilted toward
// the eye, so rough water mirrors a higher and darker part of the sky than a still pool: that sets a lake apart from the
// bright horizon behind it. Only the last stretch before the horizon mirrors the horizon itself, so an open sea runs into the
// sky without an edge. `n` = the ripple's normal, `lost` = BbtsWaterSlope's z.
float3 BbtsWaterSkyRay(float3 Vw, float3 n, float lost)
{
    float3 r = reflect(Vw, n);
    r.y = max(r.y, 0.02) + (0.05 + 1.6 * lost) * smoothstep(0.004, 0.035, abs(Vw.y));
    return normalize(r);
}

// What the water mirrors, in its own tint: looked at steeply the light has been a hand deep in the water and brings some of its
// hue back, at a flat view it is nearly the bare sky. So a blue river under a yellow sky stays blue instead of turning grey. The tint
// keeps the brightness, but a pure hue gets only a little brighter than the sky's own brightest channel, or it would glow.
float3 BbtsWaterTinted(float3 mirrored, float3 hue, float facing)
{
    float3 w = float3(0.2126, 0.7152, 0.0722);
    float same = dot(mirrored, w) / max(dot(hue, w), 1e-3);
    float most = 1.7 * max(mirrored.r, max(mirrored.g, mirrored.b)) / max(max(hue.r, max(hue.g, hue.b)), 1e-3);
    return lerp(mirrored, hue * min(same, most), lerp(0.16, 0.75, smoothstep(0.10, 0.45, facing)));
}

// 1 near the player … 0 before the far sea begins. The far sea knows neither its depth nor whether it is a lake, so whatever the
// near water draws from those ends here first, and the two meet at the same colour. `flatDist` = metres from the eye, level.
float BbtsNearWater(float flatDist)
{
    return _Sc_LookSea.z > 0.0 ? 1.0 - smoothstep(0.45, 0.90, flatDist / _Sc_LookSea.z) : 1.0;
}

// The direction to the sun in the air; straight up where none is set, so nothing normalises a zero vector.
float3 BbtsSkySunDir()
{
    return normalize(_Sc_FogSunDir.xyz + float3(0.0, 1e-4, 0.0));
}

// The open sky in the direction `d` (mirrored: d.y > 0): the horizon's colour rising into the zenith's, warmer toward a
// low sun — the same gradient the sky dome draws, so a reflection that leaves the screen still shows a sky, not one flat colour.
float3 BbtsMirrorSky(float3 d, float3 horizon)
{
    float overhead = _Sc_SkyZenith.a * BbtsZenithRise(d.y);
    float3 sky = lerp(horizon, _Sc_SkyZenith.rgb, overhead);
    UNITY_BRANCH
    if (_Sc_FogSun.a > 0.0) // no sun in the air at night, without air and where nothing set the direction (it is 0 there)
    {
        float4 cool = BbtsSkyCool(d, horizon); // under the zenith's colour, as in the dome
        sky = lerp(lerp(horizon, cool.rgb, cool.a), _Sc_SkyZenith.rgb, overhead) + BbtsSkyWarm(d, horizon) * (1.0 - cool.a);
        float toSun = pow(saturate(dot(d, BbtsSkySunDir())), 6.0) * _Sc_FogSun.a;
        sky = lerp(sky, _Sc_FogSun.rgb, toSun * 0.7);
    }

    return sky;
}

// The cloud deck as still water shows it. Clouds are see-through cards, in neither the colour copy nor the depth the mirror is
// marched through, so the largest of them are handed over by Clouds.cs (CloudMirror) and drawn into the mirrored sky.
#define BBTS_MIRROR_CLOUDS 8
float4 _Sc_CloudCard[BBTS_MIRROR_CLOUDS];     // xyz = where the cloud stands, seen from the camera, w = its cover (0 = none)
float4 _Sc_CloudCardSize[BBTS_MIRROR_CLOUDS]; // xy = 1 / its half width and height as it looks from there
float4 _Sc_CloudLit;                          // the deck's colour toward the sun
float4 _Sc_CloudShade;                        // and away from it

// What else the dome shows in the direction `d`: the bright band along the horizon with the glow of a low sun, and at night the
// sky's faint light and the stars, which dance as points of light on the ripples. Low over the horizon, where the ripples are
// smaller than a pixel, no star is left.
float3 BbtsMirrorGlow(float3 d, float3 horizon)
{
    float3 glow = BbtsHorizonBand(d, horizon, _Sc_LookSunHue.rgb * _Sc_LookSunHue.a) * saturate(_Sc_AirSky.x);
    float night = BbtsWaterNight();
    UNITY_BRANCH
    if (night > 0.0)
    {
        float2 q = d.xz / (max(d.y, 0.0) + 0.4) * 24.0;
        float2 c = floor(q);
        float h = BbtsHash2(c);
        float2 off = q - c - 0.3 - 0.4 * float2(frac(h * 57.31), frac(h * 113.7));
        float star = step(0.90, h) * (1.0 - smoothstep(0.04, 0.17, length(off))) * smoothstep(0.12, 0.40, d.y);
        glow += BbtsNightGlow(d) + float3(0.80, 0.92, 1.0) * (1.1 * star * night);
    }

    return glow;
}

// The open sky `sky` in the direction `d` with everything that stands in it: the glow over the horizon, the stars, the clouds.
float3 BbtsMirrorClouds(float3 sky, float3 horizon, float3 d)
{
    sky += BbtsMirrorGlow(d, horizon);
    float n = BbtsNoise2(d.xz / (d.y + 0.35) * 7.0).x;
    float3 sun = BbtsSkySunDir();
    [unroll] for (int k = 0; k < BBTS_MIRROR_CLOUDS; k++)
    {
        float3 c = _Sc_CloudCard[k].xyz;
        float along = dot(d, c);
        float3 right = normalize(float3(c.z, 1e-5, -c.x));
        float3 up = cross(c, right);
        float2 q = float2(dot(d, right), dot(d, up)) * _Sc_CloudCardSize[k].xy / max(along, 0.05);
        float body = 1.0 - smoothstep(0.25, 1.0, dot(q, q) + (n - 0.5) * 1.1);
        // As on the drawn clouds, only the side toward the sun is bright: one that stands before the sun shows its shaded side.
        float sunny = saturate(0.42 + 0.40 * (q.y * (0.35 + 0.65 * saturate(sun.y)) + q.x * dot(sun, right)) - 0.25 * dot(c, sun));
        sunny *= sunny;
        // Air lies before a cloud, the more the lower it stands, so its mirror image leans to the horizon's colour as well.
        float3 hue = lerp(lerp(_Sc_CloudShade.rgb, _Sc_CloudLit.rgb, sunny), horizon, 0.35 * (1.0 - saturate(c.y * 2.0)));
        sky = lerp(sky, hue, body * _Sc_CloudCard[k].w * 0.8 * step(0.05, along));
    }

    return sky;
}

// How much of the sky and the shore a water surface mirrors: next to nothing looking straight down, where one looks into it,
// and four fifths at the flattest view, where water is a mirror. `facing` = the cosine between the surface and the way to the
// eye, `shallow` = 1 at the waterline … 0 over deep water: the shallows show their bed instead, as far out as the near water
// knows it (BbtsNearWater). Water in a colour its planet's data names keeps more of that colour. The curve is steep, so a ripple
// is either sky or water and not half of each; far out the mirror wins until the sea runs into the sky, and at night, when
// the water has no light of its own to show, some of the sky lies on it at every view.
float BbtsWaterMirror(float facing, float shallow, float flatDist, float open)
{
    float flat01 = 1.0 - saturate(facing);
    float share = lerp(0.06, 0.80, pow(1.0 - saturate(facing), 3.0)) * lerp(1.0, flat01 * sqrt(flat01), 0.45); // a pond seen from its bank shows its trees
    share = lerp(share, 0.95 * flat01, smoothstep(120.0, 600.0, flatDist));
    share = max(share, 0.24 * BbtsWaterNight() * open); // no sky lies on a lake in a cave
    return saturate(share) * (1.0 - 0.4 * saturate(_Sc_LookSea.x)) * (1.0 - 0.35 * saturate(shallow) * BbtsNearWater(flatDist));
}

// The sun's path on the water, as a share of the sun's light: how far this wavelet is from the tilt that would throw the sun
// into the eye. Under a low sun that is a long column toward the viewer, under a high one a round patch: single flashes on the
// wavelets that hit it, in a wide soft shimmer of all the others. `Vw` = from the eye to the water, `wave` = BbtsWaterSlope.
float BbtsSunPath(float3 toSun, float3 Vw, float3 wave, float facing, float2 p, float t, float dist)
{
    float moon = BbtsMoonUp(); // at night the moon draws the path, across from the sun, in the night's own weak light
    float up = moon > 0.0 ? moon : smoothstep(-0.02, 0.06, toSun.y);
    toSun = moon > 0.0 ? -toSun : toSun;
    float3 halfway = normalize(toSun - Vw + float3(0.0, 1e-5, 0.0));
    float2 miss = halfway.xz / max(halfway.y, 0.05) + wave.xy * 1.6;
    float off = dot(miss, miss);
    float narrow = 0.5 / (0.0012 + wave.z * wave.z);
    float path = (exp(-off * narrow) * (0.45 + 0.006 * narrow) + 0.24 * exp(-off * 20.0)) * up;
    float near = 1.0 - smoothstep(8.0, 40.0, dist); // farther out the flashes are smaller than a pixel
    if (near > 0.0)
    {
        float twinkle = smoothstep(0.50, 0.95, BbtsNoise2(p * 3.4 + float2(t * 1.1, -t * 0.9)).x);
        path *= lerp(1.0, 0.35 + 1.4 * twinkle, near);
    }

    return path * lerp(0.07, 0.92, pow(1.0 - saturate(facing), 3.2));
}

// The surroundings a glossy thing in the open mirrors in the direction `d`: the sky above, the lit ground below, and a
// soft step between them, so a metal edge shows a bright and a dark side. `rough` blurs the step.
float3 BbtsMirrorWorld(float3 d, float3 horizon, float3 ground, float rough)
{
    float soft = lerp(0.04, 0.6, rough);
    return lerp(ground, BbtsMirrorSky(float3(d.x, max(d.y, 0.0), d.z), horizon), smoothstep(-soft, soft, d.y));
}

// How far the point `q` lies from the nearest border of a lattice of irregular cells (0 = on it).
float BbtsCellGap(float2 q)
{
    float2 c = floor(q);
    float2 f = q - c;
    float d1 = 8.0;
    float d2 = 8.0;
    [unroll] for (int y = -1; y <= 1; y++)
    {
        [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 o = float2(x, y);
            float h = BbtsHash2(c + o);
            float2 r = o + 0.15 + 0.7 * float2(h, frac(h * 57.31)) - f;
            float d = dot(r, r);
            if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) { d2 = d; }
        }
    }

    return sqrt(d2) - sqrt(d1);
}

// The metres one pixel covers across the view at `dist`.
float BbtsPixelWide(float dist)
{
    return dist * 2.0 / (max(abs(UNITY_MATRIX_P._m11), 0.1) * max(_ScaledScreenParams.y, 1.0));
}

// The cracks in clear ice at `p` (metres): the borders of a lattice of irregular cells, `dens` of them to the metre. x = the crack's
// line on the surface, y = its wall, the pale plane that goes down for `deep` metres and is seen through the ice, both 0..1. `V` = the
// way to the eye, `px` = the metres of a pixel. `bend` (in cells) sets small jags into the straight pieces: much more of it and the
// lattice folds over itself, which drew arcs and lenses. Each crack has a strength of its own, or they are a net.
float2 BbtsIceCrack(float2 p, float dens, float deep, float bend, float3 V, float px)
{
    float3 jag = BbtsNoise2(p * 0.9 + 9.0);
    float2 q = p * dens + jag.yz * bend;
    float2 c = floor(q);
    float2 f = q - c;
    float3 r1 = float3(8.0, 8.0, 0.0); // the way to the nearest point and that point's hash
    float3 r2 = r1;
    float d1 = 64.0;
    float d2 = 64.0;
    [unroll] for (int y = -1; y <= 1; y++)
    {
        [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 o = float2(x, y);
            float h = BbtsHash2(c + o);
            float3 r = float3(o + 0.15 + 0.7 * float2(h, frac(h * 57.31)) - f, h);
            float d = dot(r.xy, r.xy);
            if (d < d1) { d2 = d1; r2 = r1; d1 = d; r1 = r; } else if (d < d2) { d2 = d; r2 = r; }
        }
    }

    float2 n = normalize(r2.xy - r1.xy);
    float gap = 0.5 * dot(r1.xy + r2.xy, n); // to the border, in cells
    float power = smoothstep(0.15, 0.85, frac((r1.z + r2.z) * 7.31)) * lerp(0.55, 1.25, jag.x);
    float wide = max(0.0012, dens * px);
    float seam = (1.0 - smoothstep(0.0, wide, gap)) * max(0.0012 / wide, 0.3); // thinner than a pixel it gets weaker, not wider
    float2 bent = V.xz / 1.31; // the way of the sight inside the ice
    float reach = dens * deep * lerp(0.35, 1.0, power) * -dot(bent, n) / sqrt(1.0 - dot(bent, bent));
    float wall = saturate(1.0 - gap / max(reach, 1e-5)); // 0 on the side where the plane leans away from the eye
    return float2(seam, wall * wall) * power;
}

// The surface of a lava lake at `p` (metres) on Low, Potato and in the browser: slow waves of glow, no plates (Medium and High draw
// BbtsLavaFloes, BlockAtlas.shader). x = how much the glow shows, y = the crust's share, here always 0.
float2 BbtsLavaCrust(float2 p, float t)
{
    float lt = t * 0.25;
    float wave = sin(p.x * 0.16 + lt) * sin(p.y * 0.19 - lt * 0.7);
    float veins = smoothstep(0.5, 1.0, 0.5 + 0.5 * sin((p.x + p.y) * 0.55 + lt * 1.1) + wave * 0.3);
    return float2(clamp(1.0 + 0.7 * wave + 0.9 * veins, 0.2, 2.2), 0.0);
}

// Falling lava at `wp`: how much its glow shows. `fine`: torn strands instead of even streaks.
float BbtsLavaFall(float3 wp, float t, bool fine)
{
    float across = wp.x + wp.z;
    if (!fine)
    {
        float ph = wp.y * 2.5 + t * 5.0;
        return clamp(0.6 + 0.6 * sin(ph) + 0.5 * smoothstep(0.7, 1.0, sin(ph * 1.7 + across * 2.0)), 0.4, 2.4);
    }

    float strand = BbtsNoise2(float2(across * 1.9, wp.y * 0.35 + t * 1.6)).x;
    float drop = BbtsNoise2(float2(across * 4.3 + 11.0, wp.y * 0.9 + t * 3.4)).x;
    return 0.30 + 1.2 * smoothstep(0.3, 0.85, strand) + 0.5 * smoothstep(0.65, 0.95, drop);
}

// Falling water at `wp`: x = the white strands, y = the soft ripple under them, both 0..1. A strand is many times longer than it is wide,
// so the lines run DOWN the fall (#4715: a phase that followed the height drew bright waves across it). `across` places a strand; its
// share in the second coordinate only staggers where strands begin. x + z changes along every upright block face and is continuous
// round a corner. `fine`: two layers that fall at 3 and 6 m/s, else one at 4.5. A layer goes over into its mean as its strands get
// thinner than two pixels. `Vw` = from the eye to the water, `N` = the face's normal.
float2 BbtsWaterFall(float3 wp, float3 N, float3 Vw, float dist, float t, bool fine)
{
    float across = wp.x + wp.z;
    float slant = Vw.x * N.z - Vw.z * N.x; // a face seen from the side is narrower on the screen, but not lower
    float px = BbtsPixelWide(dist) / sqrt(max(1.0 - slant * slant, 0.0025));
    if (!fine)
    {
        float n = BbtsNoise2(float2(across * 3.7, wp.y * 0.40 + across * 1.3 + t * 1.8)).x;
        float keep = 1.0 - smoothstep(0.2, 0.5, px * 3.7);
        return lerp(float2(0.1245, 0.5), float2(smoothstep(0.686, 0.886, n), smoothstep(0.15, 0.85, n)), keep);
    }

    float wide = BbtsNoise2(float2(across * 2.6, wp.y * 0.32 + across * 0.9 + t * 0.96)).x;
    float thin = BbtsNoise2(float2(across * 6.1 + wide + 11.0, wp.y * 0.55 - across * 1.7 + t * 3.3)).x;
    float2 keep = 1.0 - smoothstep(0.2, 0.5, px * float2(2.6, 6.1));
    float2 strand = smoothstep(0.755, 0.955, float2(wide, thin)) - 0.0642; // 0.0642 = the mean of each
    return float2(saturate(0.1284 + dot(strand, keep)), 0.5 + (smoothstep(0.15, 0.85, wide) - 0.5) * keep.x);
}

// Points of frost that flash up one after the other as one walks past. 0 beyond 25 m, where a point is smaller than a pixel.
float BbtsFrostGlint(float3 wp, float3 V, float dist)
{
    float3 p = floor(wp * 18.0);
    float h = BbtsHash2(p.xz + p.y * 7.13);
    float turn = frac(h * 57.0 + dot(V, float3(2.3, 1.1, 1.9)) * 3.0);
    return step(0.93, h) * smoothstep(0.88, 1.0, turn) * (1.0 - smoothstep(12.0, 25.0, dist));
}

// The same frost on the ground of Medium and High as points of light: a cell lit as a whole was a square of confetti on the snow. A
// point is a grain of 3.5 mm or a pixel, whatever is larger, and round as the eye sees it. The cells grow with what a pixel covers, or at a
// flat view the points would fall between two pixels.
float BbtsFrostPoint(float3 wp, float3 N, float3 V, float dist)
{
    float px = BbtsPixelWide(dist);
    float size = exp2(max(ceil(log2(px * 65.0 / max(dot(N, V), 0.05))), 0.0)) / 26.0;
    float3 q = wp / size;
    float3 c = floor(q);
    float h = BbtsHash2(c.xz + c.y * 7.13);
    // Where in its cell the point lies must have nothing to do with when it flashes (the 57 below), or all that are lit line up.
    float3 off = (q - c - 0.25 - 0.5 * frac(h * float3(377.3, 463.1, 521.9))) * size;
    off -= N * dot(off, N);
    off -= V * dot(off, V);
    float r = max(0.0035, 0.7 * px);
    float turn = frac(h * 57.0 + dot(V, float3(2.3, 1.1, 1.9)) * 3.0);
    float keep = lerp(1.0, 0.6, saturate((r - 0.0035) / 0.015)); // farther out a point is larger than its grain, so weaker
    return step(0.72, h) * smoothstep(0.88, 1.0, turn) * (1.0 - smoothstep(0.5 * r, r, length(off))) * keep * (1.0 - smoothstep(12.0, 25.0, dist));
}

#endif
