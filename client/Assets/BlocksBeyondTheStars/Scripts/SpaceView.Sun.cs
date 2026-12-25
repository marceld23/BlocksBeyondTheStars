// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The colour of the flight view's star (#3075): the star of the system the flight is in, read from the star map
    /// (<see cref="FlightStar"/>) — the environment's sun colour belongs to the world last landed on, and a hyperjump in
    /// flight brings no new environment, so every system used to show the departure system's star.
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>How far the star's core is washed toward white — 0.85 read white-hot whatever the star (#3077 made it
        /// 0.6, #3125 0.3: with the white centre on top, 0.6 still clipped most of the disc to white).</summary>
        private const float SunCoreWhite = 0.3f;

        /// <summary>#3125: the size of the blazing white centre on top of the core (it was 64 — the star's colour showed only
        /// as a thin rim around it).</summary>
        private const float SunCentreSize = 44f;

        /// <summary>The size of the corona, and of the drawn one, which falls off softly enough to reach farther.</summary>
        private const float SunCorona = 320f, SunCoronaDrawn = 720f;

        private static readonly int CoronaId = Shader.PropertyToID("_Corona");
        private static readonly int DiscId = Shader.PropertyToID("_Disc");

        private Material _sunCoreMat;
        private StarMapData _sunMap; // the star map the star was last coloured from

        /// <summary>The star of the system the flight is in; the environment's sun, then the stylised default, as fallbacks.</summary>
        private Color FlightStarColor()
        {
            _sunMap = Game?.StarMap;
            int rgb = FlightStar.ColorOf(_sunMap, Game?.Environment != null ? Game.Environment.SunColor : 0);
            Color star = rgb != 0 ? Rgb(rgb) : new Color(1f, 0.96f, 0.88f);
            StarLight.Take(star);
            return star;
        }

        private static Color SunCoreColor(Color star) => Color.Lerp(star, Color.white, SunCoreWhite);

        /// <summary>The star and the far hulls for the graphics preset of the moment, also when it changes in flight: on a desktop from
        /// Medium up the outer layer is a wide drawn glow, the middle one the star's own disc, and the far skins lie in its light.
        /// Potato, Low and the browser keep the plain round glow, which costs no noise, and plain skins. The corona's material
        /// tells which of the two is on screen.</summary>
        private void FollowPreset()
        {
            bool fine = HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;
            if (_sunMat == null || !_sunMat.HasProperty(CoronaId) || (_sunMat.GetFloat(CoronaId) > 0.5f) == fine)
            {
                return;
            }

            _sunMat.SetFloat(CoronaId, fine ? 1f : 0f);
            _sunCoreMat.SetFloat(DiscId, fine ? 1f : 0f);
            _sun.GetChild(0).localScale = Vector3.one * (fine ? SunCoronaDrawn : SunCorona);
            DropHullSkins();
        }

        /// <summary>A star map that arrives after the scene was built (normally it comes in the same network batch as the
        /// flight state) re-tints the star — corona, core and the lens flare that reads <see cref="_sunColor"/> — and has the far
        /// hulls' skins, which carry its light in their colours, made anew.</summary>
        private void RetintSunOnNewMap()
        {
            if (_sunMat == null || ReferenceEquals(_sunMap, Game?.StarMap))
            {
                return;
            }

            Color lit = StarLight.Key;
            _sunColor = FlightStarColor();
            if (StarLight.Key != lit)
            {
                DropHullSkins();
            }

            _sunMat.SetColor("_Color", ShaderColor.Srgb(_sunColor));
            if (_sunCoreMat != null)
            {
                _sunCoreMat.SetColor("_Color", ShaderColor.Srgb(SunCoreColor(_sunColor)));
            }
        }
    }

    /// <summary>The star's light on hulls and models in the flight view: from where it comes, its colour, and how calm the hulls'
    /// textures are out there.</summary>
    internal static class StarLight
    {
        /// <summary>How far the light on hulls comes from above, as a share of its way along the flight plane (about 23°).</summary>
        private static readonly float Lift = 0.42f;

        /// <summary>How much of the star's own hue its light on a hull has; the rest is white.</summary>
        private const float HueShare = 0.35f;

        /// <summary>How far a hull's texture fades toward its blocks' mean colour at the flight camera's distance.</summary>
        private const float Calm = 0.5f;

        private static readonly int CalmId = Shader.PropertyToID("_Sc_SpaceCalm");

        /// <summary>The light's linear colour, luminance about 1: enough of the star's hue to tell an orange sun from a blue one,
        /// too little to repaint a painted hull.</summary>
        internal static Color Key { get; private set; } = Color.white;

        internal static void Take(Color star)
        {
            Color lin = FxKit.Lin(star);
            float top = Mathf.Max(lin.r, lin.g, lin.b);
            float level = Mathf.Max((lin.r * 0.2126f) + (lin.g * 0.7152f) + (lin.b * 0.0722f), top * 0.55f, 1e-4f);
            Key = Color.Lerp(Color.white, new Color(lin.r / level, lin.g / level, lin.b / level), HueShare);
        }

        /// <summary>The way to the star as hulls are lit from it. Star, ships and planets lie in one plane, and the camera looks
        /// from behind and above: lit exactly from the star, a ship that flies toward it shows only its shaded faces. A little from
        /// above, its roof and its upper edges catch the light.</summary>
        internal static Vector3 OnHulls(Vector3 toStar) =>
            toStar.sqrMagnitude > 1e-4f ? (toStar.normalized + (Vector3.up * Lift)).normalized : Vector3.zero;

        /// <summary>The way to the star as a globe is lit from it. One that hangs between the ship and the star turns its night to
        /// the eye and stood beside the star as a black disc; its light comes round until half of the disc, the half on the
        /// star's side, lies in the day. The planet the ship is at keeps the true direction, for its ground, its ring and the
        /// landing, and so does a globe right in front of the star.</summary>
        internal static Vector3 OnGlobe(Vector3 toStar, Vector3 toEye, float radius)
        {
            float far = toEye.magnitude;
            if (toStar.sqrMagnitude < 1e-6f || far < 1e-3f)
            {
                return toStar;
            }

            Vector3 star = toStar.normalized, eye = toEye / far;
            float front = Vector3.Dot(star, eye);
            Vector3 side = star - (eye * front);
            float aside = side.magnitude;
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.10f, aside)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.25f, 0.6f, radius / far));
            if (front >= 0f || turn <= 0f)
            {
                return star;
            }

            front *= 1f - turn;
            return (side * (Mathf.Sqrt(1f - (front * front)) / aside)) + (eye * front);
        }

        /// <summary>How brightly a face of a hull's far skin is lit (a factor on its colour): full light on the side of the star, the
        /// gas clouds' cool light on the rest, a little less of it from below. The skin's shader multiplies the star's hue
        /// in, so the shade takes it out again. The shaded side is lighter than near by: from afar a dark hull before black space is
        /// lost. Only without <see cref="SpaceLook"/>, whose skins have <see cref="HullSkinLight"/>.</summary>
        internal static Color OnSkin(Vector3 normal, Vector3 toStar, float height)
        {
            float direct = 1.40f * Mathf.Max(0f, Vector3.Dot(normal, toStar));
            float shade = 1.90f * Mathf.Lerp(0.8f, 1f, (normal.y * 0.5f) + 0.5f) * Mathf.Lerp(0.8f, 1.15f, height);
            return new Color(
                direct + (shade * 1.15f / Mathf.Max(Key.r, 0.2f)),
                direct + (shade * 1.05f / Mathf.Max(Key.g, 0.2f)),
                direct + (shade * 1.05f / Mathf.Max(Key.b, 0.2f)));
        }

        /// <summary>From the flight camera a block is a few dozen pixels wide, and its point-filtered texture breaks up into stripes
        /// and noise. The desktop presets from Medium up fade it toward the block's mean colour there; 0 outside the flight view.</summary>
        internal static void CalmHulls(bool flying) =>
            Shader.SetGlobalFloat(CalmId, flying && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium ? Calm : 0f);
    }
}
