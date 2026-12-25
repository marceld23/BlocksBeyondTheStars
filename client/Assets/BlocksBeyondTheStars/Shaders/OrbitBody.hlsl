// Blocks Beyond the Stars — shared by everything that belongs to a world seen from a ship: its globe (SkyBodyPhase), its clouds
// and the rim of its air (PlanetLimb) and its ring (PlanetRing).
//
// Pure HLSL on top of the URP core include; the Built-in passes do not use it.
#ifndef BBTS_ORBIT_BODY_INCLUDED
#define BBTS_ORBIT_BODY_INCLUDED

// A camera with a wide view draws a ball at the side of the picture as an egg, stretched away from the middle: right as
// geometry, wrong to the eye. This takes the stretch back on the screen. `cs` = the corner's clip position, `middle` = the
// world's middle, `radius` = the globe's radius in the scene (0 = off).
// The middle, the depth and the world position stay as they are: the target frame, the name, the way there and the light all
// still fit. The move is linear in clip space, so everything that hangs on one globe (clouds, air, ring) moves with it, and
// nothing between two corners bends. It melts away for a globe that fills more than a small part of the view: near by the
// stretch is the wide view the player is used to, and a landing must not pull the ground about. It melts away toward the side
// and the back of the view, too: a ring reaches more than twice as far as its globe and is still in the picture when the globe
// has left it. SpaceLook.OnRound does the same for the effects that hang on a globe: change both.
float4 BbtsRoundBody(float4 cs, float3 middle, float radius)
{
    if (radius <= 0.0)
    {
        return cs;
    }

    float3 at = mul(UNITY_MATRIX_V, float4(middle, 1.0)).xyz;
    float far = max(length(at), 1e-3);
    float ahead = -at.z / far;                                              // cosine of the angle to the middle of the picture
    float sinSize = saturate(radius / far);                                 // sine of the globe's own angle
    float weight = (1.0 - smoothstep(0.12, 0.30, sinSize)) * smoothstep(0.40, 0.65, ahead);
    if (weight <= 0.0)
    {
        return cs;
    }

    float2 place = at.xy / -at.z;
    float off = length(place);
    if (off < 1e-4)
    {
        return cs;
    }

    float2 outward = place / off;
    float squeeze = sqrt(max(ahead * ahead - sinSize * sinSize, 0.02) / max(1.0 - sinSize * sinSize, 0.02)); // short over long side of the egg
    float2 lens = float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11);
    float2 q = cs.xy / lens;
    q += outward * ((dot(q, outward) - off * cs.w) * (min(squeeze, 1.0) - 1.0) * weight);
    cs.xy = q * lens;
    return cs;
}

float3 OrbitHash(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yxx) * p.zyx);
}

// Three independent smooth noises at once, each -0.5 .. 0.5.
float3 OrbitNoise(float3 p)
{
    float3 c = floor(p);
    float3 f = p - c;
    f = f * f * (3.0 - 2.0 * f);
    float3 low = lerp(lerp(OrbitHash(c), OrbitHash(c + float3(1, 0, 0)), f.x),
                      lerp(OrbitHash(c + float3(0, 1, 0)), OrbitHash(c + float3(1, 1, 0)), f.x), f.y);
    float3 high = lerp(lerp(OrbitHash(c + float3(0, 0, 1)), OrbitHash(c + float3(1, 0, 1)), f.x),
                       lerp(OrbitHash(c + float3(0, 1, 1)), OrbitHash(c + float3(1, 1, 1)), f.x), f.y);
    return lerp(low, high, f.z) - 0.5;
}

// The same in up to four sizes, each about half as large and half as strong as the one before: the shape of a coast or of a
// cloud's edge. A size that would be finer than two pixels is left out, so a far globe neither shimmers nor pays for it.
// `pixel` = how far `p` moves from one pixel to the next.
float3 OrbitFbm(float3 p, float pixel, float sizes)
{
    float3 sum = float3(0.0, 0.0, 0.0);
    float gain = 1.0;
    float wave = 1.0;
    [loop]
    for (int k = 0; k < 4; k++)
    {
        float seen = saturate(1.5 - 2.2 * wave * pixel);
        if (k >= (int)sizes || seen <= 0.0)
        {
            break;
        }

        sum += OrbitNoise(p * wave + k * 19.7) * (gain * seen);
        wave *= 2.17;
        gain *= 0.56;
    }

    return sum;
}

#endif
