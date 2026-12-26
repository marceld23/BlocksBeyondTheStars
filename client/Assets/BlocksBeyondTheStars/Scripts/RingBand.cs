// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The planet's OWN ring seen from its surface (#596): standing on a ringed planet, the ring system
    /// arcs across the sky as a pale banded ribbon — bold at night, a pale sky-washed arc by day (the
    /// real-Saturn look). A camera-following annulus (the shared <see cref="PlanetRings"/> mesh/texture,
    /// so the bands match what you saw from orbit) whose plane sits offset from the eye, which turns the
    /// ring into a wide arc instead of a hairline; the far half sits below the horizon. Purely cosmetic,
    /// driven by the star map's RingSeed for the active body.
    /// <para>Player report 2026-11-27 ("the ring does not stand at the horizon, it juts up from somewhere in the
    /// middle"): the annulus sits 0.24–0.42 × far from the eye, but the far view draws terrain to 1024 m (2048 m on
    /// High), so everything beyond the ring was painted over — the ring grew out of the landscape. It now draws in
    /// the sky depth band (<c>_SkyDepth</c> 2, SkyDepth.hlsl: just in front of the far plane, in front of the moons) at
    /// the end of the opaque queue right after the sky domes (#1582), so terrain at any distance covers it, and water
    /// and clouds (Transparent) are drawn over it. Same look over open sky as before.</para>
    /// </summary>
    public sealed class RingBand : MonoBehaviour
    {
        /// <summary>The end of the opaque queue, one after the sky domes (Geometry+499) — after the domes like before
        /// (the old 3001 drew it over them too), but before water and clouds.</summary>
        internal const int SkyRenderQueue = 2500;

        /// <summary><c>_SkyDepth</c> mode of the band: the nearest sky layer (SkyDepth.hlsl).</summary>
        internal const float SkyDepthNearest = 2f;

        /// <summary>The sine of the height (8 degrees) from which the band is fully there; below, the air swallows it.</summary>
        private const float FadeHeight = 0.139f;

        private static readonly int SkyDepthId = Shader.PropertyToID("_SkyDepth");
        private static readonly int SkyWashId = Shader.PropertyToID("_SkyWash");
        private static readonly int HorizonId = Shader.PropertyToID("_Horizon");
        private static readonly int SkyColorId = Shader.PropertyToID("_Sc_Sky");

        public GameBootstrap Game;
        public Camera Camera;

        private Transform _band;
        private Material _mat;
        private string _builtFor = "\0";
        private int _ringSeed;
        private Quaternion _ringRot; // #1554: seeded tilt/azimuth, derived once per ring (was two System.Random per frame)
        private Color _tint;
        private float _fade = -1f; // smoothed day/night strength; <0 = snap to the target on first sight
                                   // (playtest: the ramp-in from 0 left the band invisible for minutes)

        private void Awake()
        {
            var shader = Shader.Find("BlocksBeyondTheStars/PlanetRing") ?? Shader.Find("BlocksBeyondTheStars/ParticleAlpha");
            if (shader == null)
            {
                enabled = false;
                return;
            }

            _mat = new Material(shader) { renderQueue = SkyRenderQueue };
            var go = new GameObject("RingBand");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = PlanetRings.AnnulusMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sortingOrder = GreatSkyBody.BandOrder; // the planet's own ring circles in front of every other body
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            _band = go.transform;
            go.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_band == null || Game == null || Camera == null)
            {
                return;
            }

            string active = Game.StarMap?.ActiveLocationId ?? "\0";
            if (active != _builtFor)
            {
                Rebuild(active);
            }

            bool show = _ringSeed != 0
                && !Game.SpaceViewActive                       // the space view renders the real ring disc itself
                && string.IsNullOrEmpty(Game.StationName)      // not from inside a station
                && !Game.OnFootInSpace
                && Game.Environment != null;
            if (_band.gameObject.activeSelf != show)
            {
                _band.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            // The ring plane: seeded near-vertical inclination (a flat one would circle the horizon like a
            // halo; steep arcs read as "the ring stands in the sky"), seeded azimuth. Offsetting the plane
            // from the eye along its normal is what gives the arc its visible width (~10-12°).
            float r = Mathf.Max(200f, Camera.farClipPlane) * 0.35f;
            var rot = _ringRot;
            Vector3 normal = rot * Vector3.up;
            _band.SetPositionAndRotation(Camera.transform.position + normal * (r * 0.3f), rot);
            _band.localScale = new Vector3(r, r, r);

            // Day/night strength, matched to the starfield's dusk ramp; airless worlds keep the deep-space
            // look at all hours.
            var env = Game.Environment;
            float night;
            if (env.SpaceSky)
            {
                night = 1f;
            }
            else
            {
                float sunHeight = Mathf.Sin((Game.LocalTimeOfDay - 0.25f) * Mathf.PI * 2f);
                float t = Mathf.Clamp01((0.12f - sunHeight) / 0.52f);
                night = t * t * (3f - 2f * t);
            }

            float dayLen = Mathf.Max(30f, env.DayLengthSeconds);
            float rate = Mathf.Clamp(240f / dayLen, 0.25f, 1.0f);
            _fade = env.SpaceSky || _fade < 0f ? night : Mathf.MoveTowards(_fade, night, Time.deltaTime * rate);

            Dress(env.SpaceSky);
        }

        /// <summary>The band's light. At night it dominates the sky in its own colour. By day it is sunlit ice behind bright air: its
        /// own light on top of the sky's, never instead of it (#585's lesson: a sky object without the sky's light reads as a dark
        /// silhouette), so it stays a clearly visible pale arc (the playtest read a 0.10 day alpha as "no rings at all").
        /// Thick weather hides most of that arc.</summary>
        private void Dress(bool airless)
        {
            float day = 1f - _fade;
            // By day the arc is lit haze: in the star's colour, broad and faint (PlanetRing.shader softens it), never a white strip.
            var col = ShaderColor.Srgb(_tint) * Color.Lerp(Color.white, Sky.PlainSunHue, 0.75f * day) * Mathf.Lerp(1.15f, 1f, _fade);
            col.a = Mathf.Lerp(0.20f * (1f - (0.7f * Mathf.Clamp01(Game.WeatherIntensity))), 0.55f, _fade);
            // #4089: under water the band fades with the murk half-way up the sky (it spans the sky; it draws after the
            // atmosphere dome's veil, which cannot cover it). 0 under a space sky.
            col.a *= 1f - Sky.UnderwaterSkyCover(0.5f);
            _mat.color = col;
            Vector4 wash = Shader.GetGlobalVector(SkyColorId) * day; // the live sky, already linear, with the weather in it
            wash.w = day;
            _mat.SetVector(SkyWashId, wash);
            // Set every frame like the colour: a material switch set only once right after `new Material` did not reach
            // its shader on WebGPU (#2843).
            _mat.SetFloat(SkyDepthId, SkyDepthNearest);
            _mat.SetFloat(HorizonId, airless ? 0f : FadeHeight);
        }

        private void Rebuild(string activeId)
        {
            _builtFor = activeId;
            _ringSeed = 0;
            var map = Game.StarMap;
            if (map?.Systems != null)
            {
                foreach (var sys in map.Systems)
                {
                    foreach (var b in sys.Bodies)
                    {
                        if (b.Id == activeId)
                        {
                            _ringSeed = b.RingSeed;
                            break;
                        }
                    }
                }
            }

            if (_ringSeed != 0)
            {
                _mat.mainTexture = PlanetRings.BandTexture(_ringSeed);
                _tint = PlanetRings.TintFor(_ringSeed, Color.white);
                _ringRot = Quaternion.AngleAxis(PlanetRings.AzimuthDegrees(_ringSeed), Vector3.up)
                           * Quaternion.AngleAxis(90f - Mathf.Abs(PlanetRings.TiltDegrees(_ringSeed)), Vector3.right);
            }
        }
    }
}
