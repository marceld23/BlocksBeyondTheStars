// Blocks Beyond the Stars — the failing lamps of the ship wrecks (#4444): the stutter of a lamp's face (tint mode 8).
//
// A failing lamp (<lamp>_flicker, Shared/Definitions/FailingLamps.cs) lights its room with a constant dim block light; only
// its own face stutters, here, in the block shader — no relighting, no remeshing, no server tick. The face glows dimly
// (its block emission) and now and then blinks bright for a moment:
//   - time runs in slots of BBTS_FAIL_SLOT seconds, each lamp's own clock shifted by a hash of its cell, so lamps do not
//     blink together;
//   - a slot holds at most one blink (with BBTS_FAIL_CHANCE), which starts within the first BBTS_FAIL_WINDOW seconds of
//     the slot. Two blinks therefore start at least BBTS_FAIL_SLOT - BBTS_FAIL_WINDOW = 1 s apart, and a blink is one rise
//     and one fall: never more than three brightness changes in any second (WCAG 2.3.1), the ramps soft;
//   - the blink is scaled by the flicker scale (_Sc_FlickerScale): "Reduce flashes" and the atmosphere switch set it to 0
//     and leave a steady dim glow.
// Plain HLSL without globals, so the URP pass and the Built-in CG fallback both include it; no texture, no keyword.
#ifndef BBTS_FAILING_LAMP_INCLUDED
#define BBTS_FAILING_LAMP_INCLUDED

#define BBTS_FAIL_SLOT 1.6
#define BBTS_FAIL_WINDOW 0.6
#define BBTS_FAIL_CHANCE 0.45
#define BBTS_FAIL_BLINK 0.12
#define BBTS_FAIL_RAMP 0.04
#define BBTS_FAIL_PEAK 1.8

// A sine-free hash (Dave Hoskins' hash11/hash13): stable on large world coordinates and long session times, where
// frac(sin(x) * big) loses its precision on some GPUs.
float BbtsFailHash(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float BbtsFailHash3(float3 p3)
{
    p3 = frac(p3 * 0.1031);
    p3 += dot(p3, p3.zyx + 31.32);
    return frac((p3.x + p3.y) * p3.z);
}

// The emission multiplier of a failing lamp's face: 1 (the dim glow) most of the time, up to 1 + BBTS_FAIL_PEAK during a
// blink. cell = the lamp's block cell (the same for all its faces); time = the shader time in seconds; flickerScale 0..1.
float BbtsFailingLampGlow(float3 cell, float time, float flickerScale)
{
    if (flickerScale <= 0.001)
    {
        return 1.0;
    }

    float lamp = BbtsFailHash3(cell);
    float t = time + lamp * 97.0;
    float slot = floor(t / BBTS_FAIL_SLOT);
    float within = t - slot * BBTS_FAIL_SLOT;
    float roll = BbtsFailHash(slot + lamp * 157.0);
    float start = BbtsFailHash(slot * 1.37 + lamp * 311.0 + 17.0) * BBTS_FAIL_WINDOW;
    float on = smoothstep(start, start + BBTS_FAIL_RAMP, within)
             * (1.0 - smoothstep(start + BBTS_FAIL_BLINK, start + BBTS_FAIL_BLINK + BBTS_FAIL_RAMP, within));
    return 1.0 + BBTS_FAIL_PEAK * step(roll, BBTS_FAIL_CHANCE) * on * saturate(flickerScale);
}

#endif // BBTS_FAILING_LAMP_INCLUDED
