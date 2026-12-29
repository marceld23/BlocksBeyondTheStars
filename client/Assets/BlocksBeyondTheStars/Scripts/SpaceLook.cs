// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What gives the flight view depth: a hard light from the star against a dark side, two soft lights that keep that side
    /// readable — the gas clouds' cool one from across the star and what the worlds around throw back, in their own colour — and the
    /// switches for the drawn-out globes, clouds and rings. Desktop presets from Medium up; the others keep one even light and the
    /// plain globes. Only a picture: where things are, what a target is and what the ship touches do not depend on it.
    /// </summary>
    internal static class SpaceLook
    {
        /// <summary>The flight view without this class: <c>space=off</c>. Read every frame, but a hull's far skin, the stars and the
        /// rim of the coloured lamps' lenses stay as they were built.</summary>
        public static bool Off;

        /// <summary>The light from around and from the star on a hull, and what is left of the first from below. The plain numbers
        /// light the dark side almost like the bright one, because there is nothing else to see it by; with the two soft lights it
        /// can be dark and still show its form.</summary>
        private const float PlainAmbient = 0.86f, PlainSun = 1.20f, PlainBelow = 0.80f;
        private const float FineAmbient = HullLight.Even, FineSun = HullLight.Sun, FineBelow = 0.70f;

        /// <summary>How strongly a lamp-lit cabin shines out of a hull's panes.</summary>
        private const float PaneGlow = 0.9f;

        /// <summary>The soft lights hang this far from the ship and reach this far: far enough that a station or a rock beside the
        /// ship is lit from the same side as the ship.</summary>
        private const float LightAway = 300f, LightReach = 3000f;

        private const float GasStrength = 0.50f;

        /// <summary>What of the soft lights arrives at a hull some way off: they fall off over their reach.</summary>
        private const float SoftFar = 0.78f;

        /// <summary>How much of a block's lit edge stays on a hull or a rock while the block is a few pixels wide.</summary>
        private const float EdgeShare = 0.75f;

        private static readonly int EdgesId = Shader.PropertyToID("_Sc_SpaceEdges"); // read by BlockAtlas.shader; 0 outside the flight view

        private static readonly Color Gas = new Color(0.78f, 0.88f, 1f);

        /// <summary>Where the star's light comes from while the system's star is not known (as in <c>Sky.Space.cs</c>).</summary>
        private static readonly Vector3 NoStar = new Vector3(0.4f, 0.7f, -0.55f).normalized;

        private static Transform _gas, _world; // where the two lights hang; they go with the scene
        private static int _gasId, _worldId;
        private static Vector3 _ship;
        private static WorldShine _shine; // the worlds' light so far this frame

        public static bool Fine => !Off && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        /// <summary>In how many sizes noise shapes the coasts and clouds of a globe; 0 = the plain globe. Medium takes two: that is no
        /// more noise than the plain globe reads.</summary>
        public static float Octaves => !Fine ? 0f : FxKit.Preset >= QualityPreset.High ? 4f : 2f;

        public static float Ambient => Fine ? FineAmbient : PlainAmbient;

        public static float Sun => Fine ? FineSun * StarLight.Gain : PlainSun;

        public static float Below => Fine ? FineBelow : PlainBelow;

        public static float WindowGlow => Fine ? PaneGlow : 0f;

        /// <summary>What a globe's shaders take as its radius to draw it round at the side of a wide picture; 0 leaves it as the lens
        /// draws it.</summary>
        public static float Round(float radius) => Fine ? radius : 0f;

        /// <summary>Once per frame in flight: the gas clouds' light on the ship at <paramref name="ship"/> (world space), from across
        /// the star and a little from one side, so that the two sides of a hull that both turn away from the star still differ.</summary>
        public static void Fly(Transform scene, Vector3 ship, Vector3 toStar)
        {
            if (!Fine || scene == null)
            {
                Leave();
                return;
            }

            _ship = ship;
            Hang(ref _gas, ref _gasId, scene, "GasLight", ship + (FromGas(toStar) * LightAway));
            FxLights.Set(_gasId, Gas, GasStrength);
            Shader.SetGlobalFloat(EdgesId, EdgeShare);
        }

        private static Vector3 FromGas(Vector3 toStar)
        {
            Vector3 star = toStar.sqrMagnitude > 1e-6f ? toStar.normalized : NoStar; // the dark side is never left without its light
            Vector3 side = Vector3.Cross(Vector3.up, star);
            return ((star * -0.8f) + (side * 0.5f) + (Vector3.up * 0.35f)).normalized;
        }

        /// <summary>The same three lights as they fall on a big hull, which takes more from around than a ship or a rock.</summary>
        public static HullLight OnHull(Vector3 toStar, WorldShine worlds)
        {
            Vector3 star = StarLight.OnHulls(toStar.sqrMagnitude > 1e-6f ? toStar : NoStar);
            return new HullLight(Plain(star), Plain(StarLight.Key, 1f), Plain(FromGas(toStar)), Plain(ShaderColor.Srgb(Gas), GasStrength * SoftFar),
                Plain(worlds.Way), Plain(ShaderColor.Srgb(worlds.Hue), worlds.Strength * SoftFar)); // the colours as FxLights hands them on
        }

        private static System.Numerics.Vector3 Plain(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        private static System.Numerics.Vector3 Plain(Color c, float strength) => new System.Numerics.Vector3(c.r, c.g, c.b) * strength;

        /// <summary>Once per frame in flight for every world: the light it throws back. <see cref="ShineWorlds"/> makes one light of
        /// them all.</summary>
        public static void LightOf(Transform world, float radius, Color hue, Vector3 toStar)
        {
            if (_gas == null || world == null)
            {
                return; // not flying, or the preset draws none of this
            }

            _shine.Add(world.position - _ship, radius, hue, toStar);
        }

        /// <summary>After the last world of the frame. The sum of their lights and not that of the nearest one alone: on the way from a
        /// planet to its moon the light passes over from the one to the other instead of jumping where both are equally near.</summary>
        public static void ShineWorlds()
        {
            if (_gas != null && _shine.Any)
            {
                Hang(ref _world, ref _worldId, _gas.parent, "WorldLight", _ship + (_shine.Way.normalized * LightAway));
                FxLights.Set(_worldId, _shine.Hue, _shine.Strength);
            }

            _shine = default;
        }

        /// <summary>The colour of the light a world throws back: its ground and the air over it.</summary>
        public static Color HueOf(OrbitAtmosphere atmosphere, PlanetMapData map)
        {
            Color ground = map != null ? PlanetWeatherVisuals.Rgb(map.GroundRgb) : new Color(0.75f, 0.72f, 0.68f);
            Color hue = atmosphere.HasAir ? Color.Lerp(ground, PlanetWeatherVisuals.Rgb(atmosphere.SkyRgb), 0.4f) : ground;
            float top = Mathf.Max(hue.r, hue.g, hue.b, 0.05f);
            return new Color(hue.r / top, hue.g / top, hue.b / top);
        }

        /// <summary>Where a point over a globe shows in the picture, for an effect that hangs there (lightning, a meteor): moved as
        /// <c>BbtsRoundBody</c> in OrbitBody.hlsl moves the globe itself, by the same numbers. The depth stays.</summary>
        public static Vector3 OnRound(Camera eye, Vector3 point, Vector3 middle, float radius)
        {
            if (!Fine || eye == null)
            {
                return point;
            }

            Matrix4x4 view = eye.worldToCameraMatrix; // looks along -z
            Vector3 at = view.MultiplyPoint3x4(middle), p = view.MultiplyPoint3x4(point);
            float far = Mathf.Max(at.magnitude, 1e-3f);
            float ahead = -at.z / far;
            float sinSize = Mathf.Clamp01(radius / far);
            float weight = (1f - Smooth(0.12f, 0.30f, sinSize)) * Smooth(0.40f, 0.65f, ahead);
            var outward = new Vector2(at.x, at.y).normalized;
            if (weight <= 0f || outward == Vector2.zero)
            {
                return point;
            }

            float off = new Vector2(at.x, at.y).magnitude / -at.z;
            float squeeze = Mathf.Sqrt(Mathf.Max((ahead * ahead) - (sinSize * sinSize), 0.02f) / Mathf.Max(1f - (sinSize * sinSize), 0.02f));
            Vector2 move = outward * ((Vector2.Dot(p, outward) + (off * p.z)) * (Mathf.Min(squeeze, 1f) - 1f) * weight);
            return eye.cameraToWorldMatrix.MultiplyPoint3x4(p + (Vector3)move);
        }

        private static float Smooth(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

        /// <summary>The flight is over, or the preset no longer draws the soft lights.</summary>
        public static void Leave()
        {
            Drop(ref _gas, ref _gasId);
            Drop(ref _world, ref _worldId);
            HullSkinLight.Leave();
            Shader.SetGlobalFloat(EdgesId, 0f);
        }

        private static void Hang(ref Transform at, ref int id, Transform scene, string name, Vector3 place)
        {
            if (at == null || !FxLights.Has(id)) // a world or the start film that ended took all effect lights with it
            {
                if (at == null)
                {
                    at = new GameObject(name).transform;
                    at.SetParent(scene, false);
                }

                id = FxLights.Attach(at, Vector3.zero, Color.black, 0f, LightReach);
            }

            at.position = place;
        }

        private static void Drop(ref Transform at, ref int id)
        {
            if (id != 0)
            {
                FxLights.Remove(id);
                id = 0;
            }

            if (at != null)
            {
                Object.Destroy(at.gameObject);
                at = null;
            }
        }
    }

    /// <summary>The light that the worlds around throw back on one place, added up world by world.</summary>
    internal struct WorldShine
    {
        /// <summary>A world lights a hull by how much of the sky it fills and how much of its day side is seen from there; close above
        /// a bright world that is still less than the star itself.</summary>
        private const float Strongest = 2.0f, Most = 0.85f;

        private Color _hues; // the worlds' colours, each weighted with its strength; the alpha adds the strengths up

        /// <summary>The way the light comes from, as long as it is strong.</summary>
        public Vector3 Way { get; private set; }

        public readonly bool Any => _hues.a > 1e-4f;

        public readonly Color Hue => Any ? _hues / _hues.a : Color.clear;

        public readonly float Strength => Mathf.Min(Most, Way.magnitude);

        /// <summary>Adds a world that lies <paramref name="way"/> from the place.</summary>
        public void Add(Vector3 way, float radius, Color hue, Vector3 toStar)
        {
            float far = Mathf.Max(way.magnitude, radius, 1e-3f);
            float sky = radius * radius / (far * far);
            float day = 0.5f - (0.5f * Vector3.Dot(way / far, toStar.normalized)); // 1 between the star and the world, 0 behind it
            float strength = Strongest * sky * day;
            Way += way / far * strength;
            _hues += Color.Lerp(Color.white, hue, 0.6f) * strength;
        }
    }
}
