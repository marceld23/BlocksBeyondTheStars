// The light, the coat and the eyes of an animal: what the body (LitColor with _Beast) and the fur on it (CreatureCoat) share, so
// that the two stay one animal. Nothing here is for avatars, doors, furniture or tools.
//
//   _Sc_BeastLook  x = how much more of the sun an animal takes than the plain model light gives it, y = 1: the rest of this file,
//                  z = 1: the sun shines through ears, fins and feathers (desktop from Medium up), w = the share of x that is left
//                  where nothing tells whether the sun reaches the animal. CreatureShade.cs publishes it for every camera;
//                  all 0 = an animal is drawn exactly as without this file (LookProbe.AnimalsOff).
//   _Sc_LookCoat   x = the felt's range in metres, y = the band at its end over which it shrinks away
//
// Where a part sits on its animal comes with the renderer, 32 bits packed by CreatureBodyShade.cs (0 = unknown: the part is shaded
// by its own height, as ever). It needs no material of its own and keeps the SRP Batcher.
// Needs Core.hlsl, AtmosphereCommon.hlsl and FigureLight.hlsl before it.
#ifndef BBTS_CREATURE_LIGHT_INCLUDED
#define BBTS_CREATURE_LIGHT_INCLUDED

float4 _Sc_BeastLook;
float4 _Sc_LookCoat;

static const float3 BBTS_EYE = float3(0.2126, 0.7152, 0.0722);

// ---------------------------------------------------------------- the whole body

struct BbtsPart
{
    float known;  // 1 = the values below are set
    float height; // the part's origin on the body: -1 the feet, 1 the back
    float slope;  // ... and how much that grows per metre upward
    float reach;  // how far a joint's shade runs into the part, in metres
    float furred; // 1 = this is fur with depth, or the skin under it (an animal made from somebody's drawing has none)
    float thin;   // 1 = an ear, a fin, a wing's skin
    uint joined;  // the faces that go into a bigger neighbour: +x, +y, +z, -x, -y, -z
};

BbtsPart BbtsPartOf(uint bits)
{
    BbtsPart p;
    p.known = (bits & 0x40000000u) != 0u && _Sc_BeastLook.y > 0.0 ? 1.0 : 0.0;
    p.height = float(bits & 127u) / 63.5 - 1.0;
    uint slope = (bits >> 7) & 63u;
    p.slope = slope == 0u ? 0.0 : 0.02 * exp2(float(slope) * (11.0 / 63.0));
    p.joined = (bits >> 13) & 63u;
    p.furred = p.known * float((bits >> 19) & 1u);
    p.thin = p.known * float((bits >> 20) & 1u);
    p.reach = 0.03 * exp2(float((bits >> 21) & 7u));
    return p;
}

// The size of a part: its mesh fills the unit cube, the transform scales it.
float3 BbtsPartSize()
{
    float4x4 m = UNITY_MATRIX_M;
    return float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
}

// Where the world height `y` sits on the animal: -1 the feet, 1 the back.
float BbtsBodyHeight(BbtsPart p, float y)
{
    return p.height + p.slope * (y - UNITY_MATRIX_M._m13);
}

// The soft shade where a part goes into a bigger one (a leg into the belly, a neck into the chest): 1 at the joint, 0 out of its
// reach. `local` = the point in the part's own axes, in metres from its middle.
float BbtsContact(BbtsPart p, float3 local, float3 size)
{
    float3 hi = 0.5 * size - local, lo = 0.5 * size + local;
    hi += float3((p.joined & 1u) != 0u ? 0.0 : 1e3, (p.joined & 2u) != 0u ? 0.0 : 1e3, (p.joined & 4u) != 0u ? 0.0 : 1e3);
    lo += float3((p.joined & 8u) != 0u ? 0.0 : 1e3, (p.joined & 16u) != 0u ? 0.0 : 1e3, (p.joined & 32u) != 0u ? 0.0 : 1e3);
    float away = max(min(min(min(hi.x, hi.y), hi.z), min(min(lo.x, lo.y), lo.z)), 0.0);
    float into = saturate(1.0 - away / p.reach);
    return into * into * p.known;
}

// How the whole body shades a point. x = the change of all its light (for LitColor's `back`: a light back is above 0, a dark
// underside below it, and that half is for the sun only), y and z = factors on the light from all around and on the sun.
// `height` = BbtsBodyHeight, `contact` = BbtsContact. In the shade it stays gentle, and without the day (`day` = BbtsBeastDay) it
// takes nothing from the light all around: at night and in a cave the animal has to be seen as well as ever.
float3 BbtsWholeBody(float height, float contact, float3 N, float day)
{
    contact *= day;
    float at = clamp(height, -1.0, 1.0);
    float aside = 1.0 - saturate(-N.y); // what looks straight down keeps its light, so a flier seen from below stays readable
    float back = (at > 0.0 ? 0.12 : lerp(0.20, 0.36, day)) * at * aside;
    return float3(back, (1.0 + 0.12 * day * min(at, 0.0) * aside) * (1.0 - 0.26 * contact), 1.0 - 0.45 * contact);
}

// ---------------------------------------------------------------- the light

// How far the day's light on an animal goes: 0 at night, in a cave, in a station and out in space, where it is lit as ever.
float BbtsBeastDay(float modelLight)
{
    return _Sc_BeastLook.y * _Sc_LookDay.x * saturate((modelLight - 0.2) * 3.0);
}

// How far the sky is open over an animal at `wp`, like over the ground. Where its place is not known the shadow map tells, and beyond
// the end of that nothing does: there it takes only the small share that Potato takes everywhere, or it would shine under a roof.
float BbtsBeastOpen(BbtsFigure here, float3 wp)
{
    return lerp(lerp(1.0, _Sc_BeastLook.w, GetMainLightShadowFade(wp)), saturate(here.sky * 2.0), here.known);
}

// The sun's share on a coat: `own` = the plain model light's, `day` = BbtsBeastDay, `open` = BbtsBeastOpen. Together with what
// comes from all around it lights an animal's bright side about three times as strong as its shaded one, like the blocks it
// stands on (1.6 without it).
float BbtsBeastSun(float own, float day, float open)
{
    return own + _Sc_BeastLook.x * day * open;
}

// A pale coat gives a part of the sun away, most of it under a high one, as pale ground does (BbtsPaleGround), or white fur would
// lose every form. A factor on the sun's light only: in the shade nothing is taken from it.
float BbtsPaleCoat(float3 coat, float day)
{
    float high = 0.6 + 0.4 * smoothstep(0.15, 0.55, _Sc_LookSunDir.y);
    return 1.0 - 0.32 * min(_Sc_BeastLook.x, 1.0) * day * high * smoothstep(0.28, 0.80, dot(coat, BBTS_EYE));
}

// The share of the bright rim: by day only toward the light and where the sun reaches. `plain` = the share without all this.
float BbtsBeastRim(float plain, float3 N, float3 sunDir, float shadow, float day)
{
    return lerp(plain, 1.15 * smoothstep(-0.30, 0.45, dot(N, sunDir)) * (0.10 + 0.90 * shadow), day);
}

// The light on the shaded outline without the hue of the shade: blue light on orange fur is grey. The coat gives back as much of
// it as of `amb`.
float3 BbtsOutlineLight(float3 amb, float3 coat)
{
    float grey = dot(coat * amb, BBTS_EYE) / max(dot(coat, BBTS_EYE), 1e-4);
    return lerp(amb, float3(grey, grey, grey), 0.85 * _Sc_BeastLook.y);
}

// The sheen on the outline, which lies on every coat whatever its colour: it takes the coat's own hue. A coat close to black has
// none to give; there it stays the light's, and so it does on a wet or polished hide (`polish`).
float3 BbtsOwnSheen(float3 sheen, float3 coat, float polish)
{
    float lum = dot(coat, BBTS_EYE);
    float own = _Sc_BeastLook.y * smoothstep(0.008, 0.05, lum) * (1.0 - saturate(2.0 * polish));
    return lerp(sheen, coat * (dot(sheen, BBTS_EYE) / max(lum, 1e-4)), own);
}

// The sun through something thin with the sun behind it: `shadow` = how much of it reaches the far side.
float3 BbtsShineThrough(float3 coat, float3 N, float3 sunDir, float shadow, float day)
{
    float behind = saturate(0.15 - dot(N, sunDir));
    float3 warm = coat * lerp(float3(1.0, 1.0, 1.0), coat / max(max(coat.r, max(coat.g, coat.b)), 1e-3), 0.6);
    return warm * _Sc_LookSunHue.rgb * (0.95 * behind * shadow * day * _Sc_BeastLook.z);
}

// ---------------------------------------------------------------- the coat

// Light that is thrown to and fro between the hairs comes out darker and richer; the tips stand in the open. What the roots and the
// skin lose the tips gain: on the whole a furry animal is as bright as its bare coat (within a tenth), so it is seen in the shade and
// in the dark as well as ever, and it does not change where the felt ends. Pale hair lets light through, so its roots stay
// lighter and its tips keep their form in the sun.

// The richer hue between the hairs, as a factor on the coat's own colour that keeps its brightness. Grey stays grey.
float3 BbtsFurHue(float3 coat)
{
    float3 rich = pow(max(coat / max(max(coat.r, max(coat.g, coat.b)), 1e-3), 1e-3), 0.35);
    return rich * ((dot(coat, BBTS_EYE) + 1e-5) / (dot(coat * rich, BBTS_EYE) + 1e-5));
}

float BbtsFurContrast(float3 coat)
{
    return 1.0 - 0.5 * smoothstep(0.30, 0.80, dot(coat, BBTS_EYE));
}

// A factor on the coat's own colour at the height `tip` on a hair: 0 the root, 1 the tip. `deep` = BbtsPart's furred.
float3 BbtsFurDepth(float3 coat, float tip, float deep)
{
    float much = BbtsFurContrast(coat);
    float3 rich = BbtsFurHue(coat);
    float3 light = (0.6 + 0.4 * rich) * (1.0 + 0.66 * much); // the tone curve takes hue from what is bright: a light tip would go pale
    return lerp(float3(1.0, 1.0, 1.0), lerp(rich * (1.0 - 0.18 * much), light, tip), deep);
}

// ... and on the skin, so no light patch shows between two hairs. Beyond the felt's range it is the coat itself.
float3 BbtsSkinUnderFur(float3 coat, float dist, float felt)
{
    float grown = saturate((_Sc_LookCoat.x - dist) / max(_Sc_LookCoat.y, 0.1));
    return lerp(float3(1.0, 1.0, 1.0), BbtsFurHue(coat) * (1.0 - 0.12 * BbtsFurContrast(coat)), grown * felt);
}

// Where felt stands on a part: on its own box (a snout, a tassel or toes in the same mesh stick out of it and are bare), and not on
// its underside, which hardly any felt covers. `local` and `size` as for BbtsContact.
float BbtsFeltOn(float3 local, float3 size, float3 N)
{
    float3 past = abs(local) - 0.505 * size;
    float below = -dot(N, normalize(UNITY_MATRIX_M._m01_m11_m21));
    return step(max(past.x, max(past.y, past.z)), 0.0) * (1.0 - smoothstep(0.5, 0.9, below));
}

// ---------------------------------------------------------------- the eyes

// An eye: `paint` = its drawing, `had` = the light on it, `toLight` = the way to the light of its place. It takes the brightness of
// that light but not its hue, never sinks into the dark, and carries one clear point of light on the side the light comes from.
// The point is drawn as wide as at least a pixel, so it fades with the distance and does not flicker.
float3 BbtsEye(float3 paint, float3 had, float3 N, float3 V, float3 toLight)
{
    float level = clamp(dot(had, BBTS_EYE), 0.34, 1.12);
    float facing = saturate(dot(N, V));
    float ball = (0.84 + 0.16 * saturate(N.y * 0.5 + 0.5)) * (1.0 - 0.30 * pow(1.0 - facing, 3.0));
    float3 col = paint * (level * ball);

    toLight -= V * min(dot(toLight, V), 0.0); // a light behind the animal shines on the rim that is still seen
    float2 at = float2(dot(N, normalize(V + 0.85 * toLight)), dot(N, normalize(V - 0.55 * toLight))); // ... and a faint one across
    float2 wide = max(fwidth(at), 1e-4);
    float2 spot = smoothstep(float2(0.972, 0.992) - wide, float2(0.972, 0.992) + wide, at);
    return lerp(col, max(1.25 * level, 0.70).xxx, max(spot.x * 0.95, spot.y * 0.35));
}

// The way to the light an eye mirrors: the sun as far as it shines here, the lamp as far as it does, the sky above always a little.
float3 BbtsEyeLight(float3 sunDir, float sun, BbtsFigure here)
{
    float lamp = dot(here.lamp, BBTS_EYE) * here.aim.w;
    return normalize(sunDir * sun + here.aim.xyz * (2.0 * lamp) + float3(0.0, 0.35, 0.0));
}

#endif
