// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;
using static BlocksBeyondTheStars.Client.ModelKit;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What one orbit body is: its world (seed, body, planet type, size, terrain options) and how much of it to draw.</summary>
    internal sealed class OrbitBodySpec
    {
        public GameContent Content;
        public BlockTextureAtlas Atlas;
        public long WorldSeed;

        /// <summary>The body's look key: its location id, else its location name — salts the map bake, the cloud pattern and
        /// the world's sky and cloud tints.</summary>
        public string Key = string.Empty;

        /// <summary>The "System · Body" key the world's vegetation colour is rolled with.</summary>
        public string FloraKey = string.Empty;

        public string PlanetType = string.Empty;

        /// <summary>The star map's kind ("Planet", "Moon", "AsteroidField") — an airless moon is cratered.</summary>
        public string Kind = string.Empty;

        public int Circumference;
        public TerrainSettings Terrain;

        /// <summary>The planetary ring style (#596), 0 = none.</summary>
        public int RingSeed;

        /// <summary>The system star's hue (normalised colour) — it washes the body, its clouds and its rim.</summary>
        public Color SunHue = Color.white;

        /// <summary>Queue order of the map bake (higher first).</summary>
        public int MapPriority = 1;

        /// <summary>The baked map's size: the flight view's small orbit map by default; the shell's showcase planet fills a
        /// third of the screen and asks for more (a 96 × 48 map read as a blurred mosaic on the poster).</summary>
        public int MapWidth = OrbitBodyBuilder.MapWidth;
        public int MapHeight = OrbitBodyBuilder.MapHeight;

        /// <summary>Detail switches: the shell backdrop drops the rim on Potato/Low (#3705); the flight view draws all.</summary>
        public bool Clouds = true;
        public bool Limb = true;

        /// <summary>The highest the air may reach over the ground, in units (<see cref="OrbitBodyBuilder.AirCeiling"/>). A globe no ship
        /// lands on may lift it: the start film's big world would have an air as thin as paper.</summary>
        public float AirCeiling = OrbitBodyBuilder.AirCeiling;

        /// <summary>How far the night side's ground goes from its own colours toward a cool grey, 0 to 1 (a picture that is mostly
        /// night). The flight view keeps 0.</summary>
        public float NightGrey;
    }

    /// <summary>
    /// The real planet renderer of the orbit view, shared by everything that shows a planet from space (#3705): the flight view
    /// (<see cref="SpaceView"/>), the shell backdrop and the first-start intro film (<see cref="ShowcaseScene"/>) and the story's
    /// <c>space_vista</c> stage (<see cref="CutsceneStage"/>). One body is the pole-free globe (<see cref="FxKit.GlobeMesh"/>,
    /// #3127) sun-phase-lit in the flat data-driven colour until its REAL world map is baked off the main thread
    /// (<see cref="WorldMinimap.RequestGlobe"/>, #2172/#3128), a cloud shell from the planet's data, shaded toward its star
    /// (#2170/#2175), the atmosphere limb (<c>PlanetLimb</c>, #2400) and its rings (#596). Extracted from
    /// <c>SpaceView.SpawnBody</c> unchanged — the flight view keeps its weather, spin and storms on top, through the parts
    /// <see cref="Body"/> hands back. Nothing here needs a server: the shell builds a world the client generates itself.
    /// </summary>
    internal static class OrbitBodyBuilder
    {
        /// <summary>The map texture size of an orbit body (the flight view's, also in the shell).</summary>
        public const int MapWidth = 96;
        public const int MapHeight = 48;

        /// <summary>How far the air reaches: a share of the planet's radius, but never higher than <see cref="AirCeiling"/> — a
        /// ship keeps ten blocks from the ground, and an eye inside the shell would see no rim at all.</summary>
        private const float AirShell = 1.07f;

        /// <inheritdoc cref="AirShell"/>
        internal const float AirCeiling = 8f;

        /// <summary>The clouds lie right above the ground (a share of the radius, but at least <see cref="CloudGap"/> units so that
        /// a small far globe does not flicker): past the edge of the disc a higher shell is seen edge-on, as a plain brown band
        /// with a kinked outline beside the planet.</summary>
        private const float CloudShare = 0.012f, CloudGap = 0.35f, CloudMost = 0.035f;

        /// <summary>The order of the see-through layers: the clouds, the lit air on top of them, the ring.</summary>
        private const int CloudQueue = 2997, AirQueue = 2998, RingQueue = 2999;

        /// <summary>The map width of the planet the ship is at: the finer presets show its coasts, the rest keep the small map
        /// (the bake runs off the main thread; the height is half the width).</summary>
        public static int NearMapWidth => !HighDetails.DesktopClass || FxKit.Preset < QualityPreset.Medium ? MapWidth
            : FxKit.Preset >= QualityPreset.High ? 256 : 192;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ShadeColorId = Shader.PropertyToID("_ShadeColor");
        private static readonly int CloudSunDirId = Shader.PropertyToID("_CloudSunDir");
        private static readonly int SunShadeId = Shader.PropertyToID("_SunShade");
        private static readonly int GlobeSunId = Shader.PropertyToID("_PhaseSunDir");
        private static readonly int NightGreyId = Shader.PropertyToID("_NightGrey");
        private static readonly int BulgeId = Shader.PropertyToID("_Bulge");
        private static readonly int CullId = Shader.PropertyToID("_Cull");

        /// <summary>The parts of one built body, for the owner's per-frame look (weather, spin, drift).</summary>
        internal sealed class Body
        {
            public Transform Sphere;
            public PlanetType Planet;
            public OrbitAtmosphere Atmosphere;
            public Material SurfaceMat;
            public Transform Shell;
            public Material ShellMat;
            public Texture2D ShellTex;
            public Color32[] ShellBuffer;
            public float[] Noise;
            public float ShellPhaseDeg;
            public Material HazeMat;
            public Color HazeColor;
            public Transform Ring;
            public Quaternion RingBase = Quaternion.identity;

            /// <summary>The baked world map once it is in (null until then).</summary>
            public PlanetMapData Map;
        }

        /// <summary>
        /// Builds one body under <paramref name="parent"/> at <paramref name="localPos"/>, <paramref name="diameter"/> across,
        /// lit from <paramref name="sunDir"/> (world space, toward the star). Every material and texture it makes goes into
        /// <paramref name="owned"/> (the caller destroys them with the scene). <paramref name="onMap"/> runs once the world map
        /// is on the sphere (never when the bake fails or the scene is gone by then).
        /// </summary>
        public static Body Build(OrbitBodySpec spec, Transform parent, string name, Vector3 localPos, float diameter, Vector3 sunDir,
            List<Object> owned, System.Action<Body> onMap = null)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            sphere.GetComponent<MeshFilter>().sharedMesh = FxKit.GlobeMesh; // #3127: no wedges at the poles
            StripCollider(sphere);
            sphere.transform.SetParent(parent, false);
            sphere.transform.localPosition = localPos;
            sphere.transform.localScale = Vector3.one * diameter;

            var body = new Body { Sphere = sphere.transform, Planet = spec.Content?.GetPlanet(spec.PlanetType ?? string.Empty) };
            body.SurfaceMat = SurfaceMaterial(spec, body, sunDir, owned, onMap);
            sphere.GetComponent<Renderer>().sharedMaterial = body.SurfaceMat;

            // Atmosphere from DATA (#2170): no clouds on airless bodies, the type's cloud cover otherwise, the world's own cloud
            // and sky tints — the hard-coded table left 33 of 51 types cloudless from orbit.
            body.Atmosphere = OrbitLook.For(body.Planet, spec.WorldSeed, spec.Key, spec.Terrain.Generation); // #2692: the save's generation
            DressSurface(body, sunDir);
            if (spec.Clouds && body.Atmosphere.HasClouds)
            {
                AddCloudShell(body, spec.SunHue, sunDir, CloudSeed(spec.Key), spec.Key, owned);
            }

            if (spec.Limb && body.Atmosphere.HasAir)
            {
                AddLimb(body, spec.SunHue, sunDir, Mathf.Min(AirShell, 1f + (spec.AirCeiling / Mathf.Max(diameter * 0.5f, 1e-3f))), owned);
            }

            // Planetary rings (#596): a seeded, tilted band disc, drawn after the cloud shell and the haze and before everything
            // that flies in front of it — flames, sparks and dust (3000); the opaque planet sphere occludes the far half.
            if (spec.RingSeed != 0)
            {
                var ring = PlanetRings.Attach(body.Sphere, spec.RingSeed, spec.SunHue, 0.62f, RingQueue, out var ringMat);
                PlanetRings.LightFrom(ringMat, sunDir, diameter * 0.5f);
                owned?.Add(ringMat);
                body.Ring = ring != null ? ring.transform : null;
                body.RingBase = ring != null ? ring.transform.localRotation : Quaternion.identity;
            }

            return body;
        }

        /// <summary>The way to the star as a globe seen from <paramref name="toEye"/> (from its middle) is lit: on a desktop from
        /// Medium up <see cref="StarLight.OnGlobe"/>, on the plain tiers the true direction.</summary>
        public static Vector3 LightWay(Vector3 toStar, Vector3 toEye, float radius)
            => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium ? StarLight.OnGlobe(toStar, toEye, radius) : toStar;

        /// <summary>Lights the parts of a body from one side (<paramref name="toStar"/>, world space) and lets them follow the
        /// graphics preset of the moment. Parts it does not have are null.</summary>
        public static void Light(Material globe, PlanetType planet, Material clouds, Material rim, Material ring, Vector3 toStar, float radius)
        {
            if (globe != null)
            {
                globe.SetVector(GlobeSunId, toStar);
                FollowPreset(globe, planet);
            }

            if (clouds != null)
            {
                FollowPreset(clouds, toStar);
            }

            if (rim != null)
            {
                rim.SetVector(SunDirId, toStar);
                FollowPreset(rim);
            }

            if (ring != null)
            {
                PlanetRings.LightFrom(ring, toStar, radius);
            }
        }

        /// <summary>What the bare map lacks from orbit: the air over the lit part of the disc and — from Medium up — a fine
        /// structure that hides the small map's raster. The night side keeps the shader's own floor.</summary>
        private static void DressSurface(Body body, Vector3 sunDir)
        {
            var mat = body.SurfaceMat;
            if (mat == null || !mat.HasProperty(AtmoId))
            {
                return;
            }

            FollowPreset(mat, body.Planet);
            if (body.Atmosphere.HasAir && sunDir.sqrMagnitude > 1e-6f)
            {
                var sky = ShaderColor.Srgb(PlanetWeatherVisuals.Rgb(body.Atmosphere.SkyRgb));
                sky.a = body.Atmosphere.Breathable ? 0.75f : 0.6f;
                mat.SetColor(AtmoId, sky);
            }
        }

        /// <summary>The fine structure for the graphics preset of the moment, and in how many sizes noise shapes its coasts. The flight
        /// view asks for it every frame, so a globe drops its noise as soon as the player lowers the preset.</summary>
        public static void FollowPreset(Material globe, PlanetType planet)
        {
            if (globe.HasProperty(DetailId))
            {
                float detail = planet != null && planet.IsGasWorld ? 0.5f : 1f; // cloud bands have no coasts
                globe.SetFloat(DetailId, HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium ? detail : 0f);
                globe.SetFloat(OctavesId, SpaceLook.Octaves);
            }
        }

        /// <summary>The same for the clouds: from Medium up on a desktop noise draws their edges (the cloud part of
        /// <c>PlanetLimb.shader</c>), the others keep the plain shell of <c>Cloud.shader</c>. Both read the same weather texture.</summary>
        public static void FollowPreset(Material clouds, Vector3 toStar)
        {
            clouds.SetVector(CloudSunDirId, toStar);
            clouds.SetFloat(CullId, (float)UnityEngine.Rendering.CullMode.Back); // the shell's far half shows through a globe that stands in the sky's depth (StationBackdrop)
            var wanted = SpaceLook.Fine ? DrawnClouds : PlainClouds;
            if (wanted == null)
            {
                return;
            }

            if (clouds.shader != wanted)
            {
                clouds.shader = wanted;
                clouds.renderQueue = CloudQueue; // a new shader brings its own
                clouds.SetFloat(SunShadeId, 1f);
                clouds.SetFloat(BulgeId, 0f);
                clouds.SetFloat(CloudsId, 1f);
                clouds.SetColor(WarmId, ShaderColor.Srgb(new Color(1f, 0.66f, 0.42f)));
            }

            clouds.SetVector(SunDirId, toStar);
            clouds.SetFloat(OctavesId, SpaceLook.Octaves);
        }

        /// <summary>The air's rim: whether the star's light runs along it.</summary>
        public static void FollowPreset(Material rim) => rim.SetFloat(SunlitId, SpaceLook.Fine ? 1f : 0f);

        private static Shader _drawnClouds, _plainClouds;

        private static Shader DrawnClouds => _drawnClouds != null ? _drawnClouds : _drawnClouds = Shader.Find("BlocksBeyondTheStars/PlanetLimb");

        private static Shader PlainClouds => _plainClouds != null ? _plainClouds : _plainClouds = Shader.Find("BlocksBeyondTheStars/Cloud");

        /// <summary>The map the live weather is projected onto: always the small size, whatever the globe's picture has — the
        /// projection visits every cell on the main thread each time the weather moves. The baked map is shared through a cache,
        /// so a finer one is copied down, never changed.</summary>
        public static PlanetMapData WeatherMap(PlanetMapData map)
        {
            if (map == null || map.Width <= MapWidth)
            {
                return map;
            }

            const int cells = MapWidth * MapHeight;
            var small = new PlanetMapData
            {
                Width = MapWidth,
                Height = MapHeight,
                Circumference = map.Circumference,
                LatitudePeriod = map.LatitudePeriod,
                Heights = new short[cells],
                Biomes = new byte[cells],
                Temperatures = new sbyte[cells],
                Flags = new byte[cells],
                GroundRgb = map.GroundRgb,
                FloraRgb = map.FloraRgb,
                RealPoles = map.RealPoles,
            };
            for (int i = 0; i < cells; i++)
            {
                int x = ((i % MapWidth * 2) + 1) * map.Width / (MapWidth * 2);
                int y = ((i / MapWidth * 2) + 1) * map.Height / (MapHeight * 2);
                int from = (y * map.Width) + x;
                small.Heights[i] = map.Heights[from];
                small.Biomes[i] = map.Biomes[from];
                small.Temperatures[i] = map.Temperatures[from];
                small.Flags[i] = map.Flags[from];
            }

            return small;
        }

        private static readonly int AtmoId = Shader.PropertyToID("_Atmo");
        private static readonly int DetailId = Shader.PropertyToID("_Detail");
        private static readonly int OctavesId = Shader.PropertyToID("_Octaves");
        private static readonly int CloudsId = Shader.PropertyToID("_Clouds");
        private static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        private static readonly int WarmId = Shader.PropertyToID("_Warm");
        private static readonly int SunlitId = Shader.PropertyToID("_Sunlit");

        /// <summary>Stable per-body seed from its id/name so each planet's cloud shell pattern differs.</summary>
        public static int CloudSeed(string key)
        {
            int h = 17;
            foreach (char ch in key ?? string.Empty)
            {
                h = h * 31 + ch;
            }

            return h;
        }

        /// <summary>Data-driven orbital look before the map is in: sphere texture = the type's REAL surface block, tinted with a
        /// partial cast of the mixed orbit colour (ground + this world's own flora hue + water/lava) — so a mud flat reads brown
        /// and a lush world reads in ITS vegetation colour. Falls back to the legacy palette when the type is unknown (the old
        /// hardcoded map mis-coloured every newer planet type).</summary>
        public static (Color Tint, string Tex) FlatLook(GameContent content, BlockTextureAtlas atlas, long worldSeed, string planetType,
            string floraKey, string bodyId = null, int terrainGeneration = 0)
        {
            var legacy = LegacyLook(planetType);
            var planet = content?.GetPlanet(planetType ?? string.Empty);
            if (planet == null)
            {
                return legacy;
            }

            if (planet.IsGasWorld)
            {
                return (new Color(0.96f, 0.9f, 0.84f), "gas"); // #2112: the banded cloud tops are the whole face of a gas giant
            }

            Color ground = PlanetOrbitLook.GroundColor(content, atlas, worldSeed, floraKey, planetType, legacy.Tint, bodyId, terrainGeneration);
            // Partial cast only: the surface texture already carries the ground colour — full multiplication would
            // double-saturate and darken the sphere.
            return (Color.Lerp(Color.white, ground, 0.55f), planet.SurfaceBlock);
        }

        /// <summary>The flat look first (ground + this world's flora + water/lava), then the real map swapped in once its bake
        /// finishes off the main thread — building a whole system never freezes the frame.</summary>
        private static Material SurfaceMaterial(OrbitBodySpec spec, Body body, Vector3 sunDir, List<Object> owned,
            System.Action<Body> onMap)
        {
            var look = FlatLook(spec.Content, spec.Atlas, spec.WorldSeed, spec.PlanetType, spec.FloraKey, spec.Key, spec.Terrain.Generation); // generation 48: in the world's harmony
            Color bodyTint = Color.Lerp(look.Tint, look.Tint * spec.SunHue, 0.35f);
            var flatTex = LoadTex(look.Tex);
            var mat = LitPhase(bodyTint, sunDir, flatTex, new Vector2(3f, 2f));
            mat.SetFloat(NightGreyId, spec.NightGrey);
            owned?.Add(mat);
            if (flatTex != null)
            {
                owned?.Add(flatTex); // replaced by the baked map later — destroyed with the scene, not leaked
            }

            if (body.Planet == null || spec.Content == null)
            {
                return mat;
            }

            // Airless moons carry craters, as the server generates them (#2170).
            bool cratered = spec.Kind == "Moon" && body.Planet.IsAirless;
            var request = WorldMinimap.MakeRequest(spec.Content, spec.Atlas, spec.WorldSeed, spec.FloraKey, spec.PlanetType,
                spec.Circumference, spec.MapWidth, spec.MapHeight, spec.Key, spec.Terrain, cratered);
            Color washTint = Color.Lerp(Color.white, spec.SunHue, 0.35f);
            var sphere = body.Sphere;
            WorldMinimap.RequestGlobe(request, (tex, data) => // #3128: the map with polar caps; data stays the raw map
            {
                if (mat == null || sphere == null)
                {
                    return; // the scene was torn down while the map baked
                }

                mat.mainTexture = tex;
                mat.mainTextureScale = Vector2.one;
                mat.color = ShaderColor.Srgb(washTint);
                body.Map = data;
                onMap?.Invoke(body);
            }, spec.MapPriority);
            return mat;
        }

        /// <summary>Adds a semi-transparent cloud shell over the sphere (#2170/#2175) at the planet's base cover. Its texture's
        /// colour channel carries the cloud tint (the flight view recomposes it with the live weather: storm-dark, snow-white,
        /// acid, ash, sand, spores), the material only the star's light and the night-side shade, so the day/night terminator
        /// matches the planet's own.</summary>
        private static void AddCloudShell(Body body, Color sunHue, Vector3 sunDir, int seed, string key, List<Object> owned)
        {
            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "CloudShell";
            shell.GetComponent<MeshFilter>().sharedMesh = FxKit.GlobeMesh; // #3127: the planet's own mapping
            StripCollider(shell);
            shell.transform.SetParent(body.Sphere, false);
            shell.transform.localPosition = Vector3.zero;
            float radius = Mathf.Max(body.Sphere.localScale.x * 0.5f, 1e-3f);
            shell.transform.localScale = Vector3.one * (1f + Mathf.Clamp(CloudGap / radius, CloudShare, CloudMost)); // just above the surface

            var tex = PlanetWeatherVisuals.NewShellTexture("CloudShell_" + key);
            var shader = Shader.Find("BlocksBeyondTheStars/Cloud") ?? Shader.Find("Unlit/Transparent");
            var mat = new Material(shader) { mainTexture = tex, renderQueue = CloudQueue };
            var lit = Color.Lerp(Color.white, sunHue, 0.35f);
            lit.a = 0.9f;
            mat.SetColor(ColorId, ShaderColor.Srgb(lit));
            var shade = new Color(0.22f, 0.23f, 0.27f, lit.a);
            mat.SetColor(ShadeColorId, ShaderColor.Srgb(shade));
            mat.SetVector(CloudSunDirId, sunDir.sqrMagnitude > 1e-4f ? sunDir.normalized : Vector3.up);
            mat.SetFloat(SunShadeId, 1f);
            mat.SetFloat(BulgeId, 0f);
            FollowPreset(mat, sunDir.sqrMagnitude > 1e-4f ? sunDir.normalized : Vector3.up);

            var mr = shell.GetComponent<Renderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            body.Shell = shell.transform;
            body.ShellMat = mat;
            body.ShellTex = tex;
            body.ShellBuffer = new Color32[PlanetWeatherVisuals.ShellW * PlanetWeatherVisuals.ShellH];
            body.Noise = PlanetWeatherVisuals.Noise(seed);
            body.ShellPhaseDeg = Mathf.Repeat(seed * 0.37f, 360f); // every planet's pattern starts elsewhere
            owned?.Add(mat);
            owned?.Add(tex);
            PlanetWeatherVisuals.ComposeShell(tex, body.ShellBuffer, body.Noise, null, null, body.Atmosphere.CloudDensity,
                body.Atmosphere.CloudRgb, body.Atmosphere.CloudRgb, body.Atmosphere.CloudRgb, 0f);
        }

        /// <summary>The atmosphere limb (#2400): a thin shell whose glow sits on the rim and the sun-facing side, warm along the
        /// terminator, dark on the night side (PlanetLimb.shader) — a breathable atmosphere reads as a denser glow than a toxic
        /// one; airless bodies stay crisp bare rock.</summary>
        private static void AddLimb(Body body, Color sunHue, Vector3 sunDir, float air, List<Object> owned)
        {
            float atm = body.Atmosphere.Breathable ? 1f : 0.7f;
            var haze = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            haze.name = "Atmosphere";
            haze.GetComponent<MeshFilter>().sharedMesh = FxKit.GlobeMesh; // #3127: a round rim, no 24-segment facets
            StripCollider(haze);
            haze.transform.SetParent(body.Sphere, false);
            haze.transform.localScale = Vector3.one * air;
            var hShader = Shader.Find("BlocksBeyondTheStars/PlanetLimb") ?? Shader.Find("BlocksBeyondTheStars/Cloud") ?? Shader.Find("Unlit/Transparent");
            var sky = PlanetWeatherVisuals.Rgb(body.Atmosphere.SkyRgb);
            var hCol = Color.Lerp(Color.Lerp(sky, Color.white, 0.25f), sunHue, 0.25f);
            hCol.a = 0.35f + 0.35f * atm;
            var hMat = new Material(hShader) { mainTexture = Texture2D.whiteTexture, renderQueue = AirQueue };
            hMat.SetColor(ColorId, ShaderColor.Srgb(hCol));
            hMat.SetVector("_SunDir", sunDir);
            hMat.SetFloat("_Edge", Mathf.Sqrt(1f - (1f / (air * air))));
            hMat.SetColor(WarmId, ShaderColor.Srgb(Color.Lerp(new Color(1f, 0.6f, 0.3f), sunHue, 0.4f)));
            FollowPreset(hMat);
            var hMr = haze.GetComponent<Renderer>();
            hMr.sharedMaterial = hMat;
            hMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hMr.receiveShadows = false;
            body.HazeMat = hMat;
            body.HazeColor = hCol;
            owned?.Add(hMat);
        }

        /// <summary>Maps a biome / planet-type key to a planet tint + a fitting block texture. Unknown keys get a stable
        /// hash-derived colour so every world type still looks distinct.</summary>
        private static (Color Tint, string Tex) LegacyLook(string key)
        {
            switch ((key ?? string.Empty).ToLowerInvariant())
            {
                case "jungle":
                case "forest": return (new Color(0.32f, 0.55f, 0.30f), "grass");
                case "desert": return (new Color(0.82f, 0.68f, 0.42f), "sand");
                case "ice":
                case "frozen": return (new Color(0.72f, 0.86f, 0.96f), "ice");
                case "lava":
                case "volcanic": return (new Color(0.78f, 0.32f, 0.18f), "lava");
                case "swamp": return (new Color(0.40f, 0.45f, 0.30f), "mud");
                case "crystal": return (new Color(0.55f, 0.65f, 0.92f), "crystal");
                case "ocean":
                case "water": return (new Color(0.24f, 0.46f, 0.72f), "water");
                case "asteroid_icy": return (new Color(0.76f, 0.86f, 0.92f), "ice");
                case "asteroid_crystal": return (new Color(0.55f, 0.65f, 0.92f), "crystal");
                case "asteroid_metallic": return (new Color(0.44f, 0.43f, 0.46f), "stone");
                case "asteroid_carbon": return (new Color(0.26f, 0.25f, 0.24f), "stone");
                case "asteroid_kuba_w": return (new Color(0.40f, 0.62f, 0.36f), "grass"); // #3307: Jafar's green asteroid
                case "barren":
                case "asteroid":
                case "rock": return (new Color(0.52f, 0.50f, 0.47f), "stone");
                default:
                    return (HashColor(key), "stone");
            }
        }

        private static Color HashColor(string key)
        {
            int h = 0;
            foreach (char c in key ?? string.Empty)
            {
                h = h * 31 + c;
            }

            var rng = new System.Random(h);
            return new Color(
                0.40f + 0.45f * (float)rng.NextDouble(),
                0.40f + 0.45f * (float)rng.NextDouble(),
                0.40f + 0.45f * (float)rng.NextDouble());
        }
    }
}
