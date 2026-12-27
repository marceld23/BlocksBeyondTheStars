// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The flight view and its star (#3075, #4725): <see cref="SpaceStar"/> draws it and knows its colour and its limit; here is what the
    /// scene, the helm and the suit ask of it.
    /// </summary>
    public sealed partial class SpaceView
    {
        private Color SunColor => _star != null ? _star.Color : SpaceStar.Plain;

        /// <summary>The star after a change of the preset or of the star map, and the far hulls' skins that lie in its light.</summary>
        private void FollowStar()
        {
            if (_star != null && _star.Follow(Game))
            {
                DropHullSkins();
            }
        }

        /// <summary>The room that what the server hung into the scene leaves for the star's ball. It is no part of the bodies' layout.</summary>
        private float RoomBesideStations(Vector3 star)
        {
            float room = float.MaxValue;
            var space = Game?.Space;
            if (space?.Entities == null)
            {
                return room;
            }

            foreach (var e in space.Entities)
            {
                Vector3 off = new Vector3(e.X, e.Y, e.Z) - star;
                room = Mathf.Min(room, e.Kind switch
                {
                    "SpaceStation" => StarPlace.RoomBesideStation(off.x, off.y, off.z, e.Z, e.Id.StartsWith("pstation:", System.StringComparison.Ordinal)),
                    "Wreck" or "Wormhole" => off.magnitude - 12f,
                    "DebrisField" => off.magnitude - 20f,
                    _ => float.MaxValue,
                });
            }

            return room;
        }

        /// <summary>The soft stop before the star's limit, for the ship and the suit. In a planet's landing zone there is none.</summary>
        private Vector3 BrakeAtStar(Vector3 from, Vector3 move, float topSpeed)
        {
            if (_star == null || !_star.Place.Stands)
            {
                return move;
            }

            float zone = float.MaxValue;
            foreach (var body in _landables)
            {
                zone = Mathf.Min(zone, (body.Pos - from).magnitude - (body.Radius + KeepOutMargin + LandBand));
            }

            return _star.Brake(from, move, topSpeed * Time.deltaTime, zone);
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

        /// <summary>Within this many units of the star's limit its light on the hulls around grows, by at most a quarter.</summary>
        internal const float NearReach = 150f;
        private const float NearGain = 0.25f;

        /// <summary>How long that takes to go and to come back where a big hull's blocks are drawn, seconds.</summary>
        private const float AloneSeconds = 1.5f;

        private static float _alone = 1f;

        private static readonly int CalmId = Shader.PropertyToID("_Sc_SpaceCalm");

        /// <summary>The light's linear colour, luminance about 1: enough of the star's hue to tell an orange sun from a blue one,
        /// too little to repaint a painted hull.</summary>
        internal static Color Key { get; private set; } = Color.white;

        /// <summary>How near the ship is to the star's limit, 0 to 1 (<see cref="SpaceStar"/>).</summary>
        internal static float Near { get; set; }

        internal static float Gain => 1f + (NearGain * Near * _alone);

        /// <summary>A big hull's far skin carries the plain light in its colours, so its blocks get no stronger one, or the hull would jump
        /// where they take over. Once per frame.</summary>
        internal static void Beside(bool bigHull) => _alone = Mathf.MoveTowards(_alone, bigHull ? 0f : 1f, Time.deltaTime / AloneSeconds);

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
        internal static void CalmHulls(bool flying)
        {
            Near = flying ? Near : 0f;
            Shader.SetGlobalFloat(CalmId, flying && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium ? Calm : 0f);
        }
    }
}
