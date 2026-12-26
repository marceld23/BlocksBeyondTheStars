// The open surface of the near water and of the far sea on Medium and High (BlockAtlasTransparent.shader, FarTerrain.shader):
// its ripples, the sky and the clouds in its mirror, the sun's path with its sparkles, the hue of its depths and the foam at
// its banks. The ice of a frozen lake (BlockAtlas.shader) mirrors the same sky. Needs AtmosphereCommon.hlsl and LookSurface.hlsl before it. On while _Sc_LookWater.x is above 1.5 (WaterLook.cs);
// at 1 the functions of LookSurface.hlsl draw the surface as they did before. The browser never takes it and does not even
// compile it: BBTS_SEA_SURFACE stays undefined there, for its shaders are built as the game starts.
#ifndef BBTS_WATER_SURFACE_INCLUDED
#define BBTS_WATER_SURFACE_INCLUDED

#if !defined(SHADER_API_GLES3) && !defined(SHADER_API_WEBGPU)
#define BBTS_SEA_SURFACE 1

#define BBTS_SEA_LUM float3(0.2126, 0.7152, 0.0722)

// The clouds' outlines for the mirror (CloudShapes.cs), one slice per silhouette: rg = the normal, a = the cover.
TEXTURE2D_ARRAY(_Sc_CloudShapes); SAMPLER(sampler_Sc_CloudShapes);
float4 _Sc_CloudFrom; // xyz = the direction the drawn deck is lit from (Clouds.cs): the sun, the moon across from it, the whole sky in bad weather

// The metres one pixel covers across the view at `dist`.
float BbtsSeaPixel(float dist)
{
    return dist * 2.0 / (max(abs(UNITY_MATRIX_P._m11), 0.1) * max(_ScaledScreenParams.y, 1.0));
}

// The length of a ripple octave (m) from its number alone, 2.1 times as long as the one before it (1.0703893 = log2 2.1), so no two of
// them share their crests. Nothing else may work it out: thousands of metres from the world's origin a wave's phase runs into the
// ten thousands, and two lengths that differ in the fifth digit put a ring on the sea where the next octave takes over.
float BbtsSeaSize(float octave)
{
    return 0.19 * exp2(1.0703893 * octave);
}

// The surface's slope at `p`, with the same meaning as BbtsWaterSlope: xy = how steeply it rises along x and z, z = the mean slope
// of the waves smaller than a pixel here. The ripples are the plain rule's too (BbtsRipple: the crests of a warped noise), for any sum
// of sine trains crosses into a woven pattern on a calm lake. Five octaves slide with the distance, down to ripples of a few cm at the
// feet, and the finest is gone before its cells are three pixels long along the view; what is lost makes the mirror rougher (z). Under them runs a slow swell,
// and each octave is pushed toward the crests of the longer waves it rides on, as on real water. Patches of ruffled and of almost
// smooth water lie side by side, or a wide lake is one even sheet.
float3 BbtsSeaSlope(float2 p, float t, float dist, float down)
{
    float row = BbtsSeaPixel(dist) / max(down, 0.006); // the metres of water one pixel covers along the view
    float finest = max(log2(row * 5.5 / 0.19) / 1.0703893, -1.6);
    float o = floor(finest);
    float f = finest - o;
    float ruffled = 0.5; // toward the horizon a patch is thinner than a pixel: rows of lines
    [branch] if (row < 6.0)
    {
        ruffled = smoothstep(0.22, 0.72, BbtsNoise2(float2(0.82 * p.x + 0.57 * p.y, -0.57 * p.x + 0.82 * p.y) / float2(64.0, 27.0) + float2(t * 0.006, t * 0.02)).x);
        ruffled = lerp(ruffled, 0.5, smoothstep(2.0, 6.0, row));
    }

    float2 swell = float2(0.0, 0.0);
    [branch] if (row * 1.3 < 2.0)
    {
        swell = BbtsRipple(p, 9.0, 1.7, t) * (1.8 * saturate(2.0 - row * 1.3));
    }

    float2 q = p - swell * 6.0;
    float2 s = float2(0.0, 0.0);
    [unroll] for (int k = 0; k < 5; k++)
    {
        float octave = o + 4.0 - k;
        float size = BbtsSeaSize(octave);
        float2 one = BbtsRipple(q, size, octave, t) * (k == 0 ? f : k == 4 ? 1.0 - f : 1.0);
        q -= one * size; // by its own length, for every octave alike, or a ring shows here as well
        s += one;
    }

    float lost = 0.050 * (1.0 - exp(-0.55 * max(finest, 0.0)));
    return float3(swell, 0.0) + float3(s * 1.6, lost) * lerp(0.35, 1.45, ruffled);
}

// The hue of the depths. Water that is bluer than it is green leans further to blue on the way down, for blue is the last light in a
// sea; turquoise, green, violet and red water and a colour the planet's data names keep their own. `way` = the metres of water the
// light passes.
float3 BbtsSeaHue(float3 hue, float way)
{
    float most = max(max(hue.r, max(hue.g, hue.b)), 1e-3);
    float lift = smoothstep(0.0, 0.35, (hue.g - hue.r) / most) * smoothstep(0.95, 1.40, hue.b / max(hue.g, 1e-3)) * (1.0 - saturate(_Sc_LookSea.x));
    float deep = lift * smoothstep(1.5, 7.0, way);
    return float3(hue.r * (1.0 - 0.7 * deep), hue.g, lerp(hue.b, max(hue.b, 1.45 * hue.g), deep));
}

// The light and dark sides of the ripples in the water's own colour. Looked down at the mirror shows next to nothing, and without them a
// lake seen from a hill is one flat sheet of paint; at a level view the mirror draws the ripples, and strong sides would only be
// dark bands. `down` = the eye's way down, 0 = level. Farther off only the longer and flatter waves are drawn, so there the sides count more.
float BbtsSeaFacet(float2 slope, float3 toSun, float down, float dist)
{
    float side = -dot(slope, normalize(toSun.xz + float2(1e-3, 1e-3)));
    float row = BbtsSeaPixel(dist) / max(down, 0.006);
    return 1.0 + clamp(side * lerp(2.0, 8.0, smoothstep(0.06, 0.40, down)) * (1.0 + 1.6 * saturate(row)), -0.24, 0.34);
}

// The water's body in the hue of its depths, and brighter there, for the steeper mirror leaves more of it to be seen. `body` was
// lit in the plain hue. A colour the planet's data names is bright already, and a nearly pure blue is so at the same lightness: lifted
// as well they were a signal blue. The pure one also takes a third of a slate blue, for without any red it was the colour of a poster.
float3 BbtsSeaBody(float3 body, float3 hue, float way)
{
    float pure = smoothstep(1.35, 2.3, hue.b / max(hue.g, 1e-3));
    body *= BbtsWaterDeep(BbtsSeaHue(hue, way)) * lerp(1.10, 1.35, smoothstep(1.5, 7.0, way))
        * lerp(1.0, 0.72, saturate(_Sc_LookSea.x)) * lerp(1.0, 0.62, pure) / max(BbtsWaterDeep(hue), 1e-5);
    return lerp(body, dot(body, BBTS_SEA_LUM) * float3(0.75, 1.0, 1.25), 0.35 * pure);
}

// The night's aurora (AuroraMirror.cs), three curtains: At = the direction its middle stands in, Side and Up = the ways along and up
// it, so long that the curtain is 1 wide and 1 high; the three w = its light, 0 without one.
#define BBTS_MIRROR_AURORAS 3
float4 _Sc_AuroraAt[BBTS_MIRROR_AURORAS];
float4 _Sc_AuroraSide[BBTS_MIRROR_AURORAS];
float4 _Sc_AuroraUp[BBTS_MIRROR_AURORAS];

// The aurora in the direction `d` as the water shows it: the hem, the height and the broad folds of the drawn curtain
// (Aurora.shader), without its thin rays, which the ripples blur anyway.
float3 BbtsMirrorAurora(float3 d)
{
    float3 glow = float3(0.0, 0.0, 0.0);
    [branch] if (_Sc_AuroraSide[0].w > 0.0)
    {
        [unroll] for (int k = 0; k < BBTS_MIRROR_AURORAS; k++)
        {
            float4 side = _Sc_AuroraSide[k];
            float4 rise = _Sc_AuroraUp[k];
            float2 uv = 0.5 + float2(dot(d, side.xyz), dot(d, rise.xyz)) / max(dot(d, _Sc_AuroraAt[k].xyz), 0.2);
            float up = uv.y * 1.11 - 0.11;
            float fold = 0.55 + 0.45 * sin(uv.x * 42.0 + sin(uv.x * 8.0 + _Time.y * 0.5) * 2.2 + _Time.y * 0.6);
            float body = smoothstep(-0.03, 0.08, up) * exp(-3.5 * saturate(up)) * (1.0 - smoothstep(0.70, 1.0, up));
            body *= smoothstep(0.0, 0.16, uv.x) * (1.0 - smoothstep(0.84, 1.0, uv.x)) * (0.45 + 0.70 * fold * fold);
            glow += float3(_Sc_AuroraAt[k].w, side.w, rise.w) * body;
        }
    }

    return glow;
}

// What a mirrored ray is moved sideways by. At a flat view a ripple moves it up and down but hardly sideways, and the side of a cloud
// or a bank stood on the lake as one straight upright cut. So the slope pushes the ray, and the side breaks up into level fingers,
// as the eye expects it from water. The push goes the way the ripple turns the ray anyway (against it the two cancel some 20
// degrees down, and the image stands still there). It stays whole down to 40 degrees, where the ripple's own turn is still small:
// a cloud whose crown stands higher than the picture has only its steep flank in the lake before the viewer's feet.
float3 BbtsSeaPush(float2 slope, float3 Vw)
{
    return float3(slope.x, 0.0, slope.y) * -saturate(1.5 + 0.8 * Vw.y);
}

// How far the ripples too small to see smear the mirrored sky (radians). Less than their full slope: smeared by all of it, the image
// lost the level streaks the drawn ripples cut it into.
float BbtsSeaSoft(float lost)
{
    return 0.012 + 0.75 * lost;
}

// Where the mirrored clouds are looked up.
float3 BbtsSeaCloudRay(float3 mirrorRay, float3 skyRay, float3 push)
{
    return normalize(lerp(mirrorRay, skyRay, 0.35) + push * 0.9);
}

// The sky the water mirrors in the direction `d`, with the glow over the horizon, the stars, the aurora and the largest clouds in
// their own outlines. `soft` = how far the ripples too small to see smear the image up and down (radians). Sideways it is half of
// that near the eye, as a light on water is drawn out into a column, and more than that far out: under the horizon no drawn wave
// breaks a cloud's side, and only the smear takes the upright cut away. a = how much of it is a cloud in the sun; the moon and a
// closed deck count for none.
float4 BbtsSeaSky(float3 sky, float3 horizon, float3 d, float soft)
{
    sky += BbtsMirrorGlow(d, horizon) + BbtsMirrorAurora(d);
    float bright = 0.0;
    float2 smear = float2(max(1.5 * soft - 0.012, 0.0), soft);
    float3 from = normalize(_Sc_CloudFrom.xyz + float3(0.0, 1e-4, 0.0));
    float fair = saturate(1.3 * (dot(_Sc_CloudLit.rgb, BBTS_SEA_LUM) / max(dot(horizon, BBTS_SEA_LUM), 1e-3) - 1.0)); // the sunny side outshines the sky: 0 under a closed deck by day. By night it is 1 as well, the sky being nearly black, and the shade below comes out close to the cloud's own
    float sunny = fair * (1.0 - BbtsWaterNight());
    float foot = smoothstep(0.0, 0.12, d.y); // the drawn cloud fades into the horizon as well, and the land hides its foot
    [unroll] for (int k = 0; k < BBTS_MIRROR_CLOUDS; k++)
    {
        float4 card = _Sc_CloudCard[k];
        float4 size = _Sc_CloudCardSize[k]; // z = the slice, w = where its flat base lies
        float along = dot(d, card.xyz);
        float2 half2 = 1.0 / max(size.xy, 1e-3) + float2(0.0, soft);
        [branch] if (card.w <= 0.0 || along <= 0.05 || along * along * (1.001 + dot(half2, half2)) < 1.0)
        {
            continue; // outside the circle around its card, as most of the sky is
        }

        float3 right = normalize(float3(card.z, 1e-5, -card.x));
        float3 up = cross(card.xyz, right);
        float2 q = float2(dot(d, right), dot(d, up)) * size.xy / along;
        [branch] if (abs(q.x) < 1.0 && abs(q.y) < 1.0 + soft * size.y)
        {
            float2 uv = 0.5 + 0.5 * float2(-q.x, q.y); // the card's own x runs against `right`
            float4 shape = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Sc_CloudShapes, sampler_Sc_CloudShapes, uv, size.z,
                float2(smear.x * size.x, 0.0), float2(0.0, smear.y * size.y));
            // Lit like the drawn cloud (Cloud.shader): by its own round heads, darker toward its base.
            float2 tn = shape.rg * 2.0 - 1.0;
            float3 n = up * tn.y - right * tn.x - card.xyz * sqrt(saturate(1.0 - dot(tn, tn)));
            float rise = saturate((uv.y - size.w) / 0.6);
            float lit = smoothstep(-0.30, 0.95, dot(n, from)) * (0.45 + 0.55 * smoothstep(0.0, 0.85, rise));
            // The bright lining of every round head on its side toward the sun. A line along the outline itself was a contour drawn on the lake.
            float toward = tn.y * dot(from, up) - tn.x * dot(from, right);
            lit = max(lit, smoothstep(0.40, 0.90, length(tn)) * smoothstep(-0.10, 0.55, toward) * smoothstep(0.05, 0.35, rise));
            // In fair weather a lake shows a cloud's lit crown and hardly its shade. With all of its shade at one even tone and thin bright
            // lines along its heads, the whole outline lay on the water as a grey slab. So the light rises evenly toward the crown, more on
            // a cloud across from the sun, and the shade below lets the sky through (`cover`).
            float crown = smoothstep(0.0, 1.0, rise) * lerp(0.55, 0.90, saturate(0.5 - 0.5 * dot(card.xyz, from)));
            lit = lerp(lit, max(0.45 * lit, crown), sunny);
            // Its shade in the hue of the sky it hangs in, at its own brightness: the drawn one has that from the air before it, and a warm grey
            // over blue water is brown.
            float3 dim = lerp(_Sc_CloudShade.rgb, horizon * (dot(_Sc_CloudShade.rgb, BBTS_SEA_LUM) / max(dot(horizon, BBTS_SEA_LUM), 1e-3)), 0.60);
            dim *= (0.95 + 0.35 * rise) * (1.0 + 0.55 * (1.0 - smoothstep(0.0, 0.5, rise))); // the base is lit from below, as on the drawn cloud
            // In fair weather the shade is lighter than it is: the water gives back a seventh of it, and darker than the sky around it a cloud is a stain.
            dim = lerp(dim, lerp(horizon, _Sc_CloudLit.rgb, 0.45) * float3(0.92, 1.0, 1.12), 0.75 * fair);
            float3 hue = lerp(dim, _Sc_CloudLit.rgb, lit);
            hue = lerp(hue, horizon, (0.12 + 0.26 * (1.0 - saturate(card.y * 2.5))) * (1.0 - 0.6 * lit)); // the air before it, or its shade is brown on blue water
            // Smeared far, the outline no longer ends inside its card: it fades toward the border, or a card's edge stood on the lake.
            float2 room = saturate((float2(1.0, 1.0 + soft * size.y) - abs(q)) / (smear * size.xy + 0.02));
            float cover = shape.a * room.x * room.y * saturate(card.w) * foot * (1.0 - 0.75 * sunny * (1.0 - smoothstep(0.0, 0.6, lit)));
            sky = lerp(sky, hue, cover);
            bright = lerp(bright, lit, cover);
        }
    }

    return float4(sky, bright * saturate(_Sc_LookWater.y) * (1.0 - BbtsWaterNight()));
}

// The mirror where it holds a sunlit cloud: more than its due. Looked down at, a true mirror gives a seventh of the cloud's light, and
// over blue water that seventh of a white or an orange cloud is grey. In rain and by night the true mirror has to do, or a grey lid
// lies on the lake. Before one's feet it is close to the true share again: lifted there as well, the pieces the ripples cut out of a
// cloud lay on the dark water as scraps of paper.
float BbtsSeaBright(float mirror, float bright, float facing)
{
    return lerp(mirror, max(mirror, 0.65), 0.70 * bright * (1.0 - 0.85 * smoothstep(0.22, 0.58, facing)));
}

// How much of the sky and the shore the surface mirrors, as BbtsWaterMirror but steeper: less where one looks into the water,
// so its own colour stays clear, and more at a flat view, where the clouds are to be read in it.
float BbtsSeaMirror(float facing, float shallow, float flatDist, float open)
{
    float flat01 = 1.0 - saturate(facing);
    float share = 0.05 + 0.91 * flat01 * flat01 * flat01;
    share = max(share, 0.24 * BbtsWaterNight() * open);
    return saturate(share) * (1.0 - 0.4 * saturate(_Sc_LookSea.x)) * (1.0 - 0.35 * saturate(shallow) * BbtsNearWater(flatDist));
}

// The mirror's own tint, as BbtsWaterTinted but weak: a white cloud stays white in the water and an evening's orange one orange.
float3 BbtsSeaTinted(float3 mirrored, float3 hue, float facing)
{
    float same = dot(mirrored, BBTS_SEA_LUM) / max(dot(hue, BBTS_SEA_LUM), 1e-3);
    float most = 1.7 * max(mirrored.r, max(mirrored.g, mirrored.b)) / max(max(hue.r, max(hue.g, hue.b)), 1e-3);
    return lerp(mirrored, hue * min(same, most), 0.10 * smoothstep(0.12, 0.50, facing));
}

// The sparkles: points that flash up where a ripple too small to draw throws the sun into the eye. Each cell of a grid along the
// sun's way holds at most one, for a moment: two or three pixels of light and a dash across them, at every distance. `chance` = the
// share of the cells that hold one. The sun turns all the time, and a grid turned with it slides under the water, by metres a second
// far from the world's origin: every point would flash for one frame. So the grid takes the sun's way in steps of a 32nd turn. The
// point itself lies along the eye's way, or beside the path it is a long slanted scratch.
float BbtsSeaSparkle(float2 p, float2 sunWay, float2 eyeWay, float across, float along, float t, float chance)
{
    float2 gridWay;
    sincos(round(atan2(sunWay.y, sunWay.x) * 5.0929582) * 0.1963495, gridWay.y, gridWay.x);
    float2 at = float2(dot(p, float2(-gridWay.y, gridWay.x)), dot(p, gridWay));
    float2 level = floor(log2(max(float2(across * 11.0, along * 5.0), 0.03)));
    float2 cell = exp2(level);
    chance *= (cell.x / (across * 11.0)) * (cell.y / (along * 5.0)); // as many on the screen whatever the cells' size
    float2 c = floor(at / cell);
    float h = BbtsHash2(c + level * 13.7);
    float turn = t * (0.5 + 0.7 * h) + h * 31.0;
    float2 dice = float2(BbtsHash2(c + floor(turn) * 1.7 + 5.3), BbtsHash2(c.yx + floor(turn) * 2.3 + 9.1));
    float life = frac(turn);
    float2 off = at - (c + 0.2 + 0.6 * dice) * cell;
    off = off.y * gridWay + off.x * float2(-gridWay.y, gridWay.x); // in the world, and from there along the eye's way
    off = abs(float2(dot(off, float2(-eyeWay.y, eyeWay.x)), dot(off, eyeWay))) / float2(across, along);
    // A bright heart, now a point and now a dash, and a fainter dash to either side.
    float shine = (0.5 + dice.y) * (saturate(1.5 - max(off.x / (0.7 + 2.0 * dice.x), off.y)) + 0.45 * saturate(1.0 - off.x / 5.5) * saturate(1.3 - off.y));
    return step(frac(h * 57.31 + dice.x), chance) * saturate(life * 8.0) * saturate(1.0 - life) * shine;
}

// The sun's path as a share of its light, as BbtsSunPath but broken by the crisp ripples and with sparkles in place of its
// wide soft shimmer: a glittering column toward a low sun, single points of light on the water before a high one. `cloudSun` =
// BbtsCloudShade at this place, which the water's body has asked for already.
float BbtsSeaGlitter(float3 toSun, float3 Vw, float3 wave, float facing, float2 p, float t, float dist, float cloudSun)
{
    float moon = BbtsMoonUp();
    float up = moon > 0.0 ? moon : smoothstep(-0.02, 0.06, toSun.y);
    toSun = moon > 0.0 ? -toSun : toSun;
    float3 halfway = normalize(toSun - Vw + float3(0.0, 1e-5, 0.0));
    float2 miss = halfway.xz / max(halfway.y, 0.05) + wave.xy * 1.3; // the tilt that is still missing
    float off = dot(miss, miss);
    float narrow = 0.5 / (0.0012 + wave.z * wave.z);
    float path = exp(-off * narrow) * (0.60 + 0.009 * narrow) + 0.14 * exp(-off * 25.0);
    // Dense in the path, a few single ones in the wide field around it, and by day a rare one anywhere near the eye: a sun behind
    // the viewer's back still finds a ripple that throws it over.
    float chance = 0.85 * exp(-off * 45.0) + 0.025 * exp(-off * 9.0) + 0.003 * step(moon, 0.0) * (1.0 - smoothstep(30.0, 60.0, dist));
    [branch] if (chance * up > 0.002)
    {
        float across = BbtsSeaPixel(dist);
        float2 sunWay = normalize(toSun.xz + float2(1e-4, 0.0));
        path += 4.5 * BbtsSeaSparkle(p, sunWay, normalize(Vw.xz + float2(1e-4, 0.0)), across, across / max(abs(Vw.y), 0.02), t, chance);
    }

    float open = 1.0 - saturate((1.0 - cloudSun) * 4.0); // a cloud's shadow takes a quarter of the light at most, but all of the glitter
    return path * up * open * lerp(0.10, 0.92, pow(1.0 - saturate(facing), 3.2));
}

// The far sea's whole mirror by the near water's functions, so no ring shows where the chunks end: `body` = its lit colour,
// `horizon` = the sky's colour there, `share` = how much of the surface is sea and not veiled by the haze. The mirrored sun takes it
// twice, as near by: once as a light in the haze, once with the whole mirror.
float3 BbtsSeaFar(float3 body, float3 horizon, float3 Vw, float3 wave, float3 hue, float3 light, float3 toSun, float3 wp, float t, float dist, float share, float cloudSun)
{
    float3 rn = normalize(float3(-wave.x, 1.0, -wave.y));
    float3 Rw = reflect(Vw, normalize(float3(-wave.x * 0.60, 1.0, -wave.y * 0.60)));
    Rw.y = max(Rw.y, 0.02);
    float facing = BbtsWaterFacing(Vw, rn, wave.z);
    float3 skyRay = BbtsWaterSkyRay(Vw, rn, wave.z);
    float4 seen = BbtsSeaSky(BbtsMirrorSky(skyRay, horizon), horizon, BbtsSeaCloudRay(Rw, skyRay, BbtsSeaPush(wave.xy, Vw)), BbtsSeaSoft(wave.z));
    float3 mirrored = BbtsSeaTinted(seen.rgb, hue, facing);
    mirrored += light * (min(pow(saturate(dot(Rw, toSun)), 220.0) * 1.5, 1.5) * share);
    float3 col = lerp(body, mirrored, BbtsSeaBright(BbtsSeaMirror(facing, 0.0, dist, 1.0), seen.a, facing) * share);
    return col + light * (BbtsSeaGlitter(toSun, Vw, wave, facing, wp.xz, t, dist, cloudSun) * _Sc_LookWater.z * share);
}

#ifdef BBTS_SEA_BANKS
// What only the near water draws, for it knows the depth and the colour of what lies in it (BBTS_SEA_BANKS, the near water's shader).

// Where on the screen the world point `p` lies (0..1), or `other` where it is behind the eye.
float2 BbtsSeaScreen(float3 p, float2 other)
{
    float4 cp = TransformWorldToHClip(p);
    float2 uv = cp.xy / max(cp.w, 1e-4) * 0.5 + 0.5;
    uv.y = _ProjectionParams.x < 0.0 ? 1.0 - uv.y : uv.y;
    return cp.w > 0.05 ? uv : other;
}

// Where the mirrored ray from `wp` along `R` meets what is drawn: xy = the spot on the screen, z = the metres to it, w = 1, or 0
// where it meets nothing. Eight steps that grow fast instead of the plain rule's fourteen, and on the screen instead of in the
// world: the ray is a straight line there too, so one step is a division and a look at the depth (clip w = the depth of a point).
float4 BbtsSeaMarch(float3 wp, float3 R)
{
    float4 from = TransformWorldToHClip(wp);
    float4 way = TransformWorldToHClip(wp + R) - from;
    float flip = _ProjectionParams.x < 0.0 ? -1.0 : 1.0;
    from.y *= flip;
    way.y *= flip;
    float2 size = _CameraDepthTexture_TexelSize.zw;
    float gone = 0.0;
    float stride = 0.7;
    [loop] for (int k = 0; k < 8; k++)
    {
        float before = gone;
        gone += stride;
        float thick = max(4.0, stride * 1.2); // a long step may land well behind the thing it hit
        stride *= 1.8;
        float4 cp = from + way * gone;
        float2 uv = cp.xy / max(cp.w, 1e-3) * 0.5 + 0.5;
        if (cp.w < 0.05 || any(uv != saturate(uv)))
        {
            break;
        }

        float behind = cp.w - LinearEyeDepth(LoadSceneDepth((uint2)min(uv * size, size - 1.0)), _ZBufferParams);
        if (behind > 0.1 && behind < thick)
        {
            // Close in on the hit between the last two steps, so a far shore's image has a clean edge.
            [unroll] for (int b = 0; b < 5; b++)
            {
                float half1 = (before + gone) * 0.5;
                float4 hp = from + way * half1;
                float2 at = saturate(hp.xy / max(hp.w, 1e-3) * 0.5 + 0.5);
                bool hit = hp.w > LinearEyeDepth(LoadSceneDepth((uint2)min(at * size, size - 1.0)), _ZBufferParams) + 0.05;
                before = hit ? before : half1;
                gone = hit ? half1 : gone;
                uv = hit ? at : uv;
            }

            return float4(uv, gone, 1.0);
        }
    }

    return float4(0.0, 0.0, 0.0, 0.0);
}

// What the water mirrors of the drawn scene along `R` over the mirrored sky `sky`. `share` = how much the image counts here, and
// `weeds` = how far out only the tips of water plants break the surface (their images flickered). The image is drawn out up and
// down, the more the farther the thing stands from the water, and gives way to the sky toward the frame's border. a = how much of the
// sky it covers.
float4 BbtsSeaShore(float3 sky, float3 wp, float3 R, float share, float weeds)
{
    float4 hit = BbtsSeaMarch(wp, R);
    if (hit.w < 0.5)
    {
        return float4(sky, 0.0);
    }

    int2 size = (int2)_CameraOpaqueTexture_TexelSize.zw;
    int2 at = (int2)(hit.xy * size);
    float spread = size.y * lerp(0.003, 0.010, saturate(hit.z / 40.0));
    float3 sum = LoadSceneColor((uint2)clamp(at, int2(0, 0), size - 1)) * 0.28;
    [unroll] for (int k = 1; k <= 2; k++)
    {
        int2 off = int2(k == 1 ? 1 : -1, (int)max(k, spread * k * 1.5));
        sum += (LoadSceneColor((uint2)clamp(at + off, int2(0, 0), size - 1)) + LoadSceneColor((uint2)clamp(at - off, int2(0, 0), size - 1))) * (k == 1 ? 0.22 : 0.14);
    }

    float2 rim = smoothstep(0.0, 0.08, hit.xy) * smoothstep(0.0, 0.08, 1.0 - hit.xy);
    float tips = weeds * (1.0 - smoothstep(0.2, 0.6, R.y * hit.z));
    float cover = rim.x * rim.y * (1.0 - tips) * share;
    return float4(lerp(sky, sum, cover), cover);
}

// How far a spot of the bed `deep` metres under a tilted ripple seems to move sideways, in the world. The light bends by about
// a quarter of the tilt; drawn is half as much again, so the bed sways visibly. The plain rule's bend was a fixed step on the
// screen, up to fifty pixels close to the eye, and carried the colour of a bank out into the lake.
float3 BbtsSeaBend(float2 slope, float deep)
{
    return float3(slope.x, 0.0, slope.y) * (-0.38 * min(deep, 4.0));
}

// 1 where land is drawn at the world point `over`, a spot on the top of a block beside the water; 0 for the bed, a higher wall and
// for whatever stands before it.
float BbtsSeaLandAt(float3 over, float2 screenUV)
{
    float3 way = over - _WorldSpaceCameraPos;
    float2 uv = BbtsSeaScreen(over, screenUV);
    float seen = LinearEyeDepth(SampleSceneDepth(saturate(uv)), _ZBufferParams) / max(-TransformWorldToView(over).z, 1e-3);
    float miss = abs(way.y * (seen - 1.0)); // how far above or below that spot the drawn thing lies
    return all(uv == saturate(uv)) && miss < 0.12 + 0.002 * length(way) ? 1.0 : 0.0;
}

// How near the water at `wp` is to a bank whose top stands just above it: 0 = out of `reach` … 1 at the stone. The depth behind the
// surface knows only the walls the eye looks at; the bank the player stands on hides its own, and there the water ended in a bare
// cut. Blocks stand on whole numbers, so the nearest border along x and z is known, and the depth a little beyond it tells
// whether land lies there. A bank between the eye and the water hides its first stretch: there the way starts where the eye's
// ray passes the height of its top.
float BbtsSeaBank(float3 wp, float3 Vw, float2 screenUV, float reach)
{
    float top = ceil(wp.y - 0.02);
    float2 past = wp.xz - Vw.xz * ((top - wp.y) / max(abs(Vw.y), 0.03));
    float2 gap = past - round(past);
    float2 near = step(0.0, gap * Vw.xz); // 1 = that border lies toward the eye
    float2 at = lerp(wp.xz, past, near);
    float2 border = round(at);
    gap = at - border;
    float2 beyond = border - sign(gap) * 0.12; // past a rounded edge
    float share = 0.0;
    [branch] if (abs(gap.x) < reach)
    {
        share = BbtsSeaLandAt(float3(beyond.x, top, at.y), screenUV) * (1.0 - abs(gap.x) / reach);
    }

    [branch] if (abs(gap.y) < reach)
    {
        share = max(share, BbtsSeaLandAt(float3(at.x, top, beyond.y), screenUV) * (1.0 - abs(gap.y) / reach));
    }

    return share;
}

// The foam at such a bank, 0..1: it laps like the line at a wall (BbtsLapLine) and breaks up into froth.
float BbtsSeaBankLine(float3 wp, float3 Vw, float t, float2 screenUV, float eyeDist)
{
    float lap = BbtsNoise2(wp.xz * 0.7 + float2(-0.10 * t, 0.13 * t)).x;
    float near = BbtsSeaBank(wp, Vw, screenUV, 0.10 + 0.20 * lap + 0.003 * eyeDist);
    [branch] if (near <= 0.0)
    {
        return 0.0;
    }

    float froth = BbtsNoise2(wp.xz * 5.2 + float2(t * 0.5, -t * 0.4)).x;
    return smoothstep(0.25, 1.0, near + 0.35 * (froth - 0.5)) * (0.55 + 0.6 * froth) * (1.0 - smoothstep(40.0, 60.0, eyeDist));
}
#endif
#endif
#endif
