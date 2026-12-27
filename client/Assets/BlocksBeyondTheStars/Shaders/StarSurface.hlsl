// Blocks Beyond the Stars — the face of the flight view's star (#4725): what StarBall.shader and StarCorona.shader share.
//
// One star per flight, so all of it is globals (StarBall.cs sets them every frame it shows). The storms, eruptions and arcs come from
// StarWeather in Client.Core. Everything lies on the ball itself, in its own turning frame: it does not swim when a ship flies round it.
// Needs FxCommon.hlsl and OrbitBody.hlsl before it.
#ifndef BBTS_STAR_SURFACE_INCLUDED
#define BBTS_STAR_SURFACE_INCLUDED

#define BBTS_STAR_STORMS 6

float4 _Sc_StarBall;  // xyz its middle (world), w its radius
float4 _Sc_StarHue;   // xyz log2 of the star's linear colour, brightest channel 1; w the power that makes its darkest tone
float4 _Sc_StarSeen;  // x how much of the ball shows, y its gas, z its storms and eruptions (0 far .. 1 near), w how strong its contrasts are
float4 _Sc_StarClock; // x the gas' slow drift, y z how long the two layers have been followed (seconds), w how much of the first shows
float4 _Sc_StarForm;  // x number of storms, y the radius to draw it round at the picture's side (OrbitBody.hlsl), z 1 = High
float4 _Sc_StarAxis[3];                      // the axes of the ball's own frame (world)
float4 _Sc_StarStorm[BBTS_STAR_STORMS * 3];  // each: xyz at, w size | xyz east, w how far the arms have turned | xyz north, w strength
float4 _Sc_StarWind[BBTS_STAR_STORMS];       // x how far its arms are wound up
float4 _Sc_StarBurst[3];                     // xyz at, w strength

// The star's own colour from its coolest to its hottest gas: powers of one colour. A red star so goes from deep red over orange, a
// blue one from deep blue to blue-white, and only the very hottest comes near white.
float3 StarColour(float heat)
{
    heat = saturate(heat);
    // Its red stays strong to the end and its green comes in before its blue: heat reads as fire, not as a paler tint.
    float3 power = lerp(float3(_Sc_StarHue.w, _Sc_StarHue.w, _Sc_StarHue.w), float3(0.34, 0.20, 0.50), smoothstep(0.0, 1.0, heat));
    return exp2(_Sc_StarHue.xyz * power) * (0.42 + 0.60 * heat + 1.75 * heat * heat);
}

// The picture from afar, which differs by the preset as the one in the sky does. Medium and High: white-hot in the middle, its own colour
// toward the edge (SunGlow.shader's disc and the glow over it). The others: the soft round glow, which has no edge; its outline is as
// bright as the glow around it (StarBall.PlainGlowFar).
float3 StarFromAfar(float mu, float grain)
{
#if defined(BBTS_STAR_FINE)
    float hot = mu * mu * mu * mu * mu;
    return exp2(_Sc_StarHue.xyz * 0.62) * ((2.0 + 1.2 * mu) * grain) + lerp(exp2(_Sc_StarHue.xyz), float3(1.0, 1.0, 1.0), 0.8) * (2.4 * hot);
#else
    float up = mu * mu;
    return exp2(_Sc_StarHue.xyz) * ((0.28 + 0.5 * up + 1.2 * up * up * up * up) * grain) + exp(38.0 * (up - 1.0));
#endif
}

// One storm at `q` (on the ball): turns `q` round its middle, so that the gas there is drawn wound up, and returns its own heat. The arms
// turn as one; only the gas between them is wound, by an angle that ends at the storm's edge, or time would draw it out into threads.
float StarStorm(int k, inout float3 q)
{
    float4 at = _Sc_StarStorm[k * 3];
    float4 east = _Sc_StarStorm[k * 3 + 1];
    float4 north = _Sc_StarStorm[k * 3 + 2];
    float2 u = float2(dot(q, east.xyz), dot(q, north.xyz)) / at.w;
    float r2 = dot(u, u);
    float up = dot(q, at.xyz);
    if (up <= 0.0 || r2 >= 1.0)
    {
        return 0.0;
    }

    float r = sqrt(r2);
    float hold = (1.0 - r2) * (1.0 - r2);
    float s, c;
    float wind = _Sc_StarWind[k].x * north.w / max(abs(north.w), 1e-3) * (at.y < 0.0 ? -1.0 : 1.0);
    sincos(wind * hold, s, c);
    float2 wound = float2(c * u.x - s * u.y, s * u.x + c * u.y);
    q = at.xyz * up + (east.xyz * wound.x + north.xyz * wound.y) * at.w;

    sincos(wind * (1.0 - r) - east.w, s, c);
    float2 arm = float2(c * u.x - s * u.y, s * u.x + c * u.y);
    float arms = 0.5 + 0.5 * (arm.x * arm.x - arm.y * arm.y) / max(r2, 1e-3);
    float eye = exp(-34.0 * r2);
    float collar = exp(-46.0 * (r - 0.27) * (r - 0.27));
    float heat = ((arms * arms * 1.15 - 0.34) * smoothstep(0.10, 0.34, r) + collar * 0.45) * smoothstep(1.0, 0.62, r) - eye * 0.45;
    // A dark one is a spot: its middle is cool, its rim brighter than the gas around.
    float rim = exp(-60.0 * (r - 0.78) * (r - 0.78)) * smoothstep(1.0, 0.9, r);
    float dark = 0.66 * smoothstep(0.76, 0.34, r) * (0.35 + 0.65 * arms) - 0.42 * rim;
    return north.w > 0.0 ? heat * north.w : dark * north.w;
}

#if defined(BBTS_STAR_FINE)
// The same line as StarWeather.TurnRate: the storms travel with the gas.
float StarTurnRate(float s) { return 0.012 * (0.6 - 1.1 * s * s + 0.3 * sin(11.0 * s)); }

float3 StarFollowed(float3 q, float seconds)
{
    float s, c;
    sincos(StarTurnRate(q.y) * seconds, s, c);
    return float3(q.x * c + q.z * s, q.y, q.z * c - q.x * s);
}

// Cells of gas with dark lanes between them, in two sizes on High; `large` bends them.
float StarCells(float3 q, float3 large, float pixel)
{
    float drift = _Sc_StarClock.x;
    float3 a = OrbitNoise(q * 8.5 + large * 2.4 + float3(0.0, drift, drift * 0.6));
    float thread = saturate(1.0 - abs(a.x) * 5.5); // hot gas wells up in bright threads between the cells
    float heat = 0.10 + thread * thread * 0.34 + a.y * 0.42;
    float seen = _Sc_StarForm.z * saturate(1.6 - 26.0 * pixel);
    if (seen > 0.0)
    {
        float3 b = OrbitNoise(q * 21.0 + a * 1.9 - float3(drift, 0.0, drift * 1.4));
        thread = saturate(1.0 - abs(b.x) * 4.5);
        heat += (thread * thread * 0.26 - 0.07 + b.y * 0.20) * seen;
    }

    return heat;
}

// 0 = the coolest gas, 1 = the hottest. Noise: 3 lookups on Medium, 5 on High (each three noises in one).
float StarHeat(float3 q, float pixel)
{
    float storm = 0.0;
    int storms = (int)_Sc_StarForm.x;
    [loop]
    for (int k = 0; k < BBTS_STAR_STORMS; k++)
    {
        if (k >= storms)
        {
            break;
        }

        storm += StarStorm(k, q);
    }

    float3 large = OrbitNoise(q * 3.4 + float3(_Sc_StarClock.x * 0.35, 0.0, 0.0));
    float first = StarCells(StarFollowed(q, _Sc_StarClock.y), large, pixel);
    float second = StarCells(StarFollowed(q, _Sc_StarClock.z), large, pixel);
    float w = _Sc_StarClock.w;
    float cells = 0.24 + (lerp(second, first, w) - 0.24) / sqrt(w * w + (1.0 - w) * (1.0 - w)); // two patterns laid over each other are paler
    float bands = 0.07 * sin(q.y * 15.0 + large.x * 5.0);
    float spot = smoothstep(0.17, 0.29, large.z);
    float rim = smoothstep(0.09, 0.17, large.z) * (1.0 - spot);
    float heat = 0.24 + cells + bands + large.y * 0.34 - spot * 0.34 + rim * 0.12;
    heat = lerp(0.46, heat, _Sc_StarSeen.w);

    float burst = 0.0;
    [unroll]
    for (int b = 0; b < 3; b++)
    {
        float3 off = q - _Sc_StarBurst[b].xyz;
        // The noise frays its outline. Held above 0, or it would light up far away from its place.
        burst += _Sc_StarBurst[b].w * exp(-46.0 * dot(off, off) * max(1.0 + 1.6 * large.x + 1.2 * cells, 0.35));
    }

    return heat + (storm * (0.65 + 0.6 * cells) + burst * 0.75) * _Sc_StarSeen.z;
}
#else
// Low, Potato, the browser: one lookup of one noise, and at most three storms.
float StarHeat(float3 q, float pixel)
{
    float storm = StarStorm(0, q) + StarStorm(1, q) + StarStorm(2, q);
    float3 p = q * 5.5 + float3(0.0, _Sc_StarClock.x, 0.0);
    float3 c = floor(p);
    float3 f = p - c;
    f = f * f * (3.0 - 2.0 * f);
    float2 a = c.xy + c.z * 37.17;
    float2 b = a + 37.17;
    float lo = lerp(lerp(BbtsHash21(a), BbtsHash21(a + float2(1, 0)), f.x), lerp(BbtsHash21(a + float2(0, 1)), BbtsHash21(a + float2(1, 1)), f.x), f.y);
    float hi = lerp(lerp(BbtsHash21(b), BbtsHash21(b + float2(1, 0)), f.x), lerp(BbtsHash21(b + float2(0, 1)), BbtsHash21(b + float2(1, 1)), f.x), f.y);
    float gas = lerp(lo, hi, f.z) - 0.5;
    float thread = saturate(1.0 - abs(gas) * 5.0);
    return 0.34 + (gas * 0.66 + thread * thread * 0.14) * _Sc_StarSeen.w + storm * _Sc_StarSeen.z;
}
#endif

// The light of the star at `n` (world, outward) seen under the cosine `mu`.
float3 StarLightAt(float3 n, float mu)
{
    float3 q = float3(dot(n, _Sc_StarAxis[0].xyz), dot(n, _Sc_StarAxis[1].xyz), dot(n, _Sc_StarAxis[2].xyz));
    float pixel = length(fwidth(q));
    float heat = StarHeat(q, pixel);
    float3 near = StarColour(heat * lerp(0.62, 1.0, sqrt(mu)) + 0.02) * lerp(0.55, 1.0, mu);
    float low = 1.0 - mu;
    near += exp2(_Sc_StarHue.xyz * 0.8) * (low * low * low * low * 0.55); // the thin glowing rim
    return lerp(StarFromAfar(mu, 0.86 + 0.28 * heat), near, _Sc_StarSeen.y);
}

#endif
