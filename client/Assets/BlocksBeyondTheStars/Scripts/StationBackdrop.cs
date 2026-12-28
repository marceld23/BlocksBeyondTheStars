// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// While the player is aboard an orbital station or a wreck, this renders the view <b>outside</b> the windows: the planet
    /// the station belongs to and the system's sun, far off in fixed directions. Combined with the transparent
    /// glass/force-field rendering and the <see cref="Starfield"/>, looking out a station viewport shows real space. The hull
    /// covers the backdrop, so it only shows through the windows. Hidden everywhere else (it follows the camera so the bodies
    /// stay at "infinity"). Presentation only.
    /// <para>The planet is the real one (#4731): <see cref="StationHost"/> says which, and <see cref="OrbitBodyBuilder"/> draws it
    /// with its map, clouds, air, rings and light, as the flight view does. It takes the flight view's map from the cache or has
    /// it baked off the main thread; until then the planet wears its flat colour. A station without a host has no planet outside.</para>
    /// <para>The rest of the system (its moons, neighbour planets, asteroids) is drawn by <see cref="SkyBodiesView"/>, which
    /// leaves out only the host and the sun (#1856).</para>
    /// </summary>
    public sealed class StationBackdrop : MonoBehaviour
    {
        /// <summary>Where the planet hangs and how wide it is: at eye level and big (#1474), 55 degrees across. It stands nearer than
        /// the discs of <see cref="SkyBodiesView"/>, so no moon behind it cuts into its edge.</summary>
        private static readonly Vector3 PlanetPlace = new Vector3(0f, 24f, 416f);
        private const float PlanetDiameter = 384f;

        /// <summary>The ring is a little narrower than in flight: at full width it would reach past the station itself.</summary>
        private const float RingScale = 0.85f;

        private static readonly Vector3 SunPlace = new Vector3(560f, 200f, 140f); // +X wall

        /// <summary><c>_SkyDepth</c> of the planet and its ring: behind every part of the station, by distance among themselves
        /// (SkyDepth.hlsl). The ring comes close to the eye and would show in front of the far end of a long hull.</summary>
        private const float SkyDepthByDistance = 1f;

        private static readonly int SkyDepthId = Shader.PropertyToID("_SkyDepth");

        public GameBootstrap Game;
        public Camera Camera;

        private readonly List<Object> _owned = new List<Object>();
        private GameObject _root;
        private Transform _sun;
        private OrbitBodyBuilder.Body _planet;
        private Material _ringMat;
        private string _planetId = string.Empty;

        // What the scene was last checked against: the host is only looked up again when one of these changes.
        private StarMapData _map;
        private string _station;
        private int _sunColor = -1;
        private string _builtId;
        private int _builtSun;

        private void LateUpdate()
        {
            bool boarded = Game != null && Camera != null
                           && !string.IsNullOrEmpty(Game.StationName) && !Game.SpaceViewActive;
            if (!boarded)
            {
                if (_root != null && _root.activeSelf)
                {
                    _root.SetActive(false); // kept: boarding the same station again builds nothing
                }

                return;
            }

            Ensure();
            _root.SetActive(true);

            // Ride with the camera so the planet + sun stay at a fixed direction/distance (no parallax),
            // like a skybox — the hull walls still occlude them, so they only show through the windows.
            _root.transform.position = Camera.transform.position;
            _sun.rotation = Quaternion.LookRotation(_sun.position - Camera.transform.position, Vector3.up);
            if (_planet != null)
            {
                DressPlanet();
            }
        }

        private void OnDestroy() => Clear();

        private void Ensure()
        {
            int sunColor = Game.Environment != null ? Game.Environment.SunColor : 0xFFF5E0;
            if (_root != null && ReferenceEquals(_map, Game.StarMap) && _station == Game.StationName && _sunColor == sunColor)
            {
                return;
            }

            _map = Game.StarMap;
            _station = Game.StationName;
            _sunColor = sunColor;
            var host = StationHost.Aboard(_map, _station);
            string id = host?.Host.Id ?? string.Empty;
            if (_root != null && id == _builtId && sunColor == _builtSun)
            {
                return; // a fresh star map, but the same planet and the same sun
            }

            Clear();
            _builtId = id;
            _builtSun = sunColor;
            _root = new GameObject("StationBackdrop");
            _root.transform.SetParent(transform, false);
            BuildSun(Rgb(sunColor));
            if (host is { } found)
            {
                BuildPlanet(found.System, found.Host, Rgb(sunColor));
            }
        }

        /// <summary>The planet, by the flight view's own renderer and with the same keys as its home planet, so both share one map.</summary>
        private void BuildPlanet(NetStarSystem system, NetBody host, Color sun)
        {
            float top = Mathf.Max(sun.r, Mathf.Max(sun.g, sun.b));
            var spec = new OrbitBodySpec
            {
                Content = Game.Content,
                Atlas = Game.Atlas,
                WorldSeed = Game.WorldSeed,
                Key = host.Id,
                FloraKey = PlanetOrbitLook.LocationKeyFor(system.Name, host.Name),
                PlanetType = string.IsNullOrEmpty(host.PlanetType) ? "asteroid" : host.PlanetType,
                Kind = host.Kind,
                Circumference = BodySize.CircumferenceOf(host),
                Terrain = Game.Terrain,
                RingSeed = host.RingSeed,
                SunHue = top > 0.001f ? new Color(sun.r / top, sun.g / top, sun.b / top) : Color.white,
                MapPriority = 10,
                MapWidth = OrbitBodyBuilder.NearMapWidth,
                MapHeight = OrbitBodyBuilder.NearMapWidth / 2,
            };
            _planet = OrbitBodyBuilder.Build(spec, _root.transform, "BackdropPlanet", PlanetPlace, PlanetDiameter, PlanetLight(), _owned);
            _planetId = host.Id;
            if (_planet.Ring != null)
            {
                _planet.Ring.localScale = Vector3.one * RingScale;
                _ringMat = _planet.Ring.GetComponent<Renderer>().sharedMaterial;
            }
        }

        /// <summary>The way from the planet to the sun outside the other window (the root never turns, so it is world space).</summary>
        private static Vector3 PlanetLight() => OrbitBodyBuilder.LightWay(SunPlace.normalized, -PlanetPlace, PlanetDiameter * 0.5f);

        /// <summary>Per frame, as in flight: the light and the preset, the planet's own time of day, the drift of its clouds.</summary>
        private void DressPlanet()
        {
            Vector3 toStar = PlanetLight();
            OrbitBodyBuilder.Light(_planet.SurfaceMat, _planet.Planet, _planet.ShellMat, _planet.HazeMat, _ringMat, toStar, PlanetDiameter * 0.5f);
            _planet.SurfaceMat.SetFloat(SkyDepthId, SkyDepthByDistance); // every frame: set only once it does not arrive on WebGPU (#2843)
            if (_ringMat != null)
            {
                _ringMat.SetFloat(SkyDepthId, SkyDepthByDistance);
            }

            float wind = 0.2f;
            if (PlanetWeatherVisuals.TryBodyWeather(Game, _planetId, out var weather))
            {
                wind = weather.WindSpeed;
                PlanetWeatherVisuals.Spin(_planet.Sphere, PlanetWeatherVisuals.TimeOfDay(Game, weather, _planet.Planet), SunPlace);
                if (_planet.Ring != null)
                {
                    _planet.Ring.localRotation = Quaternion.Inverse(_planet.Sphere.localRotation) * _planet.RingBase; // a ring does not turn with the day
                }
            }

            if (_planet.Shell != null)
            {
                _planet.ShellPhaseDeg = Mathf.Repeat(_planet.ShellPhaseDeg + (Time.deltaTime * (0.2f + (0.8f * wind))), 360f);
                _planet.Shell.localRotation = Quaternion.Euler(0f, _planet.ShellPhaseDeg, 0f);
            }
        }

        /// <summary>The system's sun, in its own colour (additive glow billboard).</summary>
        private void BuildSun(Color color)
        {
            var sun = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sun.name = "BackdropSun";
            StripCollider(sun);
            sun.transform.SetParent(_root.transform, false);
            sun.transform.localPosition = SunPlace;
            sun.transform.localScale = Vector3.one * 150f;
            var sunShader = Shader.Find("BlocksBeyondTheStars/SunGlow") ?? Shader.Find("Unlit/Color");
            var glow = GlowTexture();
            var sunMat = new Material(sunShader) { mainTexture = glow };
            sunMat.SetColor("_Color", ShaderColor.Srgb(color));
            _owned.Add(glow);
            _owned.Add(sunMat);
            var smr = sun.GetComponent<MeshRenderer>();
            smr.sharedMaterial = sunMat;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            smr.receiveShadows = false;
            _sun = sun.transform;
        }

        /// <summary>Removes the scene with the materials and textures it made (the shared planet map stays in its cache).</summary>
        private void Clear()
        {
            if (_root != null)
            {
                Destroy(_root);
                _root = null;
            }

            foreach (var o in _owned)
            {
                if (o != null)
                {
                    Destroy(o);
                }
            }

            _owned.Clear();
            _planet = null;
            _ringMat = null;
            _planetId = string.Empty;
        }

        private static Texture2D GlowTexture()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Clamp01(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c);
                float core = Mathf.Clamp01(1f - d * 4f);
                float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 2.5f);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(core * 0.85f + halo * 0.6f));
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static void StripCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }
        }

        private static Color Rgb(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
