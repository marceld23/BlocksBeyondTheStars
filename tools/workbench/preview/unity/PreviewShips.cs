// Preview tool (tools/workbench, never part of the game): the ships, the strangers' hulls and the giants, drawn by the flight view's own code.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.WorldGeneration;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    /// <summary>The hulls as the real server builds them. The server is made but never started: no world, no socket.</summary>
    internal sealed class PreviewHulls
    {
        private readonly GameContent _content;
        private readonly SvGameServer _server;

        public PreviewHulls(GameContent content)
        {
            _content = content;
            var config = new ServerConfig { WorldName = "preview", Seed = 1, MaxPlayers = 1, EnableWebSocket = false, AiLevel = AiLevel.Off, ChunkGenWorkers = 0 };
            var repo = new MemoryWorldRepository(new SaveGamePaths(Path.Combine(AppPaths.Root, "preview-server"), "preview"));
            _server = new SvGameServer(config, content, new LoopbackServerTransport(new LoopbackLink { PassObjects = true }), repo, new UnityGameLogger(),
                aiProvider: new BlocksBeyondTheStars.GameServer.NullAiMissionProvider());
        }

        private SpaceShipDesign Sent(object structure, string kind)
        {
            var parts = (IEnumerable<SpaceShipDesign>)Reach.Call(_server, "ShipDesignParts", structure, kind);
            var joined = new SpaceDesignAssembler();
            SpaceShipDesign whole = null;
            foreach (var part in parts)
            {
                whole = joined.Add(part) ?? whole;
            }

            return whole ?? throw new InvalidOperationException("the design did not come together");
        }

        /// <summary>A ship type as a player flies it.</summary>
        public SpaceShipDesign Player(string shipKey) => Sent(Reach.Call(_server, "BuildNpcShipStructure", "ship:preview", shipKey), "ship");

        public SpaceShipDesign Trader(string shipKey) => Sent(Reach.Call(_server, "BuildNpcShipStructure", "ship:npc:preview", shipKey), "ship_remote");

        public SpaceShipDesign Raider(string id, string shipKey)
        {
            var hull = Reach.Call(_server, "BuildNpcShipStructure", "ship:bandit:" + id, shipKey);
            Reach.Call(_server, "ApplyRaiderLivery", hull);
            return Sent(hull, "ship_remote");
        }

        public SpaceShipDesign Shuttle(string id) => Sent(Reach.Call(_server, "BuildHunterShuttleSpaceHull", "ship:bandit:" + id), "ship_remote");

        public SpaceShipDesign Guardian(string id, BlocksBeyondTheStars.GameServer.CombatEntityKind kind, string enemyKey)
        {
            var machine = new BlocksBeyondTheStars.GameServer.CombatEntity { Id = id, Kind = kind, EnemyKey = enemyKey };
            return Sent(Reach.Call(_server, "BuildGuardianHull", machine), "ship_remote");
        }

        /// <summary>A fresh space wreck of a ship, as a world of the newest generation holds it.</summary>
        public SpaceShipDesign Wreck(string id, string shipKey, long seed)
        {
            var ship = _content.GetShip(shipKey);
            var args = new List<object> { ship, _content.GetShipLayout(ship.Layout), seed, _content, -1, true };
            if (typeof(GameContent).GetMethod("GetShipTrim") is { } trimOf)
            {
                args.Add(trimOf.Invoke(_content, new object[] { shipKey })); // #4767: a new wreck shows its ship's trim
            }

            var wreck = Reach.CallOn(typeof(BlocksBeyondTheStars.WorldGeneration.WreckGenerator), null, "GenerateFromLayout", args.ToArray());
            return Sent(Reach.CallOn(typeof(SvGameServer), null, "MakeSpaceWreckStructure", id, new Vector3f(0f, 0f, 0f), wreck), null);
        }

        /// <summary>A giant wreck as it floats in space.</summary>
        public SpaceShipDesign Giant(string key, long seed)
        {
            var args = new List<object> { _content.GetGiantShip(key), seed, _content, key, false, true, true };
            bool trims = typeof(SvGameServer).GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)
                .Any(m => m.Name == "BuildGiantWreckParts" && m.GetParameters().Any(q => q.Name == "trim"));
            if (trims)
            {
                args.Add(true); // #4766: a new giant wreck carries its trim; without the word the server builds the plain, old one
            }

            var parts = Reach.CallOn(typeof(SvGameServer), null, "BuildGiantWreckParts", args.ToArray());
            var build = (BlocksBeyondTheStars.GameServer.SpaceStructure)Reach.Get(parts, "Build");
            build.Id = GiantShipRules.IdPrefix + key;
            build.Kind = "station";
            build.ShellOnly = true;
            build.Shell = (HullShell)Reach.Get(parts, "Shell");
            return Sent(build, null);
        }
    }

    /// <summary>The flight view without a world: its builders, its light, its sky and its camera, but nobody at the helm.</summary>
    internal sealed class FlightStage
    {
        /// <summary>From where the star shines: over the right shoulder, as on the main menu.</summary>
        public static readonly Vector3 ToStar = new Vector3(0.82f, 0.32f, -0.48f).normalized;

        private readonly PreviewDriver _driver;
        private readonly GameObject _sleeping, _world;
        private readonly RenderTexture _picture;
        private GameObject _idle;

        public readonly GameBootstrap Game;
        public readonly SpaceView View;
        public readonly Camera Camera;
        public readonly Transform Root;
        public float Throttle;
        public Vector3 Star = ToStar;

        public FlightStage(PreviewDriver driver)
        {
            _driver = driver;
            _sleeping = new GameObject("PreviewSleeping");
            _sleeping.SetActive(false); // neither the bootstrap nor the view wakes up: only their builders and fields are used
            Game = _sleeping.AddComponent<GameBootstrap>();
            Reach.Set(Game, "Content", driver.Content);
            Reach.TrySet(Game, "Settings", driver.Settings);
            Game.HullRgb = (int)Reach.CallOn(typeof(WorldRig), null, "Rgb", driver.Settings.HullColor);
            Game.SpaceViewActive = true;
            var atlas = BlockTextureAtlas.Acquire(driver.Content);
            var solid = new Material(Shader.Find("BlocksBeyondTheStars/BlockAtlas")) { mainTexture = atlas.Texture };
            atlas.BindNormals(solid);
            Reach.Set(Game, "Atlas", atlas);
            Reach.Set(Game, "ChunkMaterial", solid);
            Reach.Set(Game, "ChunkMaterialTransparent", new Material(Shader.Find("BlocksBeyondTheStars/BlockAtlasTransparent")) { mainTexture = atlas.Texture });

            _world = new GameObject("PreviewWorld");
            Camera = MakeCamera(driver.Settings);
            Root = new GameObject("SpaceScene").transform;
            Root.SetParent(_world.transform, false);
            View = _sleeping.AddComponent<SpaceView>();
            View.Game = Game;
            View.Camera = Camera;
            View._root = Root.gameObject;
            Reach.Set(View, "_phase", SpaceView.Phase.Cruise);
            Reach.Set(View, "_hasStar", true);
            StarLight.Take(SpaceStar.Plain);

            AddSkyAndPost(driver.Settings);
            IndirectLight.Attach(_world, driver.Content, atlas, solid, null);
            _picture = Shot.Target(1920, 1080, msaa: true);
            Camera.targetTexture = _picture;
            NoOwnShip();
            driver.EachUpdate = Tick;
        }

        private Camera MakeCamera(ClientSettings settings)
        {
            var go = new GameObject("Player Camera") { tag = "MainCamera" };
            go.transform.SetParent(_world.transform, false);
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 3000f; // SpaceView.Enter
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Reach.Static<Color>(typeof(SpaceView), "SpaceBackground");
            ClientSettings.ActiveCameraData = cam.GetUniversalAdditionalCameraData();
            settings.ApplyCameraLook();
            return cam;
        }

        /// <summary>The same components with the same switches as WorldRig gives them.</summary>
        private void AddSkyAndPost(ClientSettings s)
        {
            var sky = _world.AddComponent<Sky>();
            sky.Game = Game;
            sky.Camera = Camera;
            sky.ReducedEffects = s.ReducedEffects;
            var nebula = _world.AddComponent<NebulaField>();
            nebula.Game = Game;
            nebula.Camera = Camera;
            var stars = _world.AddComponent<Starfield>();
            stars.Game = Game;
            stars.Camera = Camera;
            var post = _world.AddComponent<UrpScenePost>();
            post.Game = Game;
            post.ReducedEffects = s.ReducedEffects;
            post.Preset = s.Preset;
            post.LensFlareEnabled = s.LensFlare;
            post.MotionBlurEnabled = s.MotionBlur;
            post.Brightness = s.Brightness;
            GameLook.Style = s.LookStyle;
            post.Cosiness = s.Cosiness;
        }

        /// <summary>What the flight view does every frame with its star, its engines and its hulls.</summary>
        private void Tick()
        {
            Reach.Set(View, "_starLocal", View._ship.transform.localPosition + (Root.InverseTransformDirection(Star) * 1500f));
            View.EngineFx.ApplyHelmThrottle(Throttle);
            View.EngineFx.UpdateEngineFlame(Throttle);
            Reach.Call(View, "UpdateFlightFx", Throttle);
            Reach.Call(View, "ReconcileStructs");
        }

        private void NoOwnShip()
        {
            _idle = new GameObject("NoShip");
            _idle.transform.SetParent(Root, false);
            View._ship = _idle;
        }

        /// <summary>Where the pilot is: the giants' near blocks and far skins go by it.</summary>
        public void Pilot(Vector3 at) => View._ship.transform.localPosition = at;

        /// <summary>The own ship, built as at a take-off.</summary>
        public Transform OwnShip(SpaceShipDesign design)
        {
            var space = Reach.Get(Game, "_space");
            Reach.Call(space, "OnDesignReady", design);
            View._ship = (GameObject)Reach.Call(View, "BuildShip", Root);
            Reach.Call(View, "AttachShipFx");
            if (Reach.TryGet(View, "_hatchMarker", out var marker) && marker is GameObject g && g != null)
            {
                g.SetActive(false); // the flight view shows it on a spacewalk only
            }

            View._ship.transform.localScale = Vector3.one * Reach.Static<float>(typeof(SpaceView), "FlightShipScale"); // SpaceView.LateUpdate
            var hull = View._ship.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null && m.sharedMesh.subMeshCount > 1).ToList();
            Debug.Log($"[Preview] own ship: {hull.Sum(m => m.sharedMesh.vertexCount)} vertices in its hull ({hull.Count} meshes), {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            return View._ship.transform;
        }

        /// <summary>Another pilot's ship or a trader's (SyncRemotePlayers).</summary>
        public Transform Trader(SpaceShipDesign design)
        {
            var root = new GameObject("RemoteShip").transform;
            root.SetParent(Root, false);
            var vox = ShipMeshBuilder.BuildVoxelShip(Game, root, design, out _, WorldRigColour(0xD1D6E0));
            vox.transform.localScale = Vector3.one * Reach.Static<float>(typeof(SpaceView), "FlightShipScale");
            foreach (var (at, size) in ShipMeshBuilder.ExhaustPoints(_driver.Content, design))
            {
                SpaceFx.EnginePlume(vox.transform, at, size, new Color(0.6f, 0.82f, 1f));
            }

            var cells = new object[] { design, null };
            var method = typeof(SpaceView).GetMethod("CellsFromDesign", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var grid = method.Invoke(null, cells);
            Reach.CallOn(typeof(ShipNavLights), null, "Attach", vox.transform, grid, ShipMeshBuilder.ShapesOf(design), (Vector3)cells[1], _driver.Content);
            return root;
        }

        /// <summary>A hostile's model, as SyncEntities asks for it when its design has arrived.</summary>
        public Transform Hostile(string kind, string id, SpaceShipDesign design)
        {
            if (design != null)
            {
                design.Kind = "ship_remote";
                design.Id = "ship:bandit:" + id;
                Reach.Call(Reach.Get(Game, "_space"), "OnDesignReady", design);
            }

            return ((GameObject)Reach.Call(View, "BuildEntityModel", new NetCombatEntity { Id = id, Kind = kind })).transform;
        }

        /// <summary>A hull that stands in space (a wreck, a giant).</summary>
        public object Structure(SpaceShipDesign design)
        {
            Reach.Call(View, "OnStructureDesign", design);
            return ((IDictionary)Reach.Get(View, "_structs"))[design.Id];
        }

        public void Clear(Transform model)
        {
            Reach.Call(View, "ClearStructs");
            if (Reach.TryGet(View, "_engineLight", out var light) && light is int id && id != 0)
            {
                FxLights.Remove(id);
                Reach.Set(View, "_engineLight", 0);
            }

            var own = View._ship;
            Reach.Set(View, "_thruster", null);
            ((IList)Reach.Get(View, "_extraThrusters")).Clear();
            ((IList)Reach.Get(View, "_nozzles")).Clear();
            NoOwnShip();
            if (own != null)
            {
                UnityEngine.Object.Destroy(own);
            }

            if (model != null)
            {
                UnityEngine.Object.Destroy(model.gameObject);
            }

            Throttle = 0f;
        }

        public void Look(Vector3 eye, Vector3 at, float fov)
        {
            Camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            Camera.fieldOfView = fov;
        }

        /// <summary>Lets the engines burn and the bloom settle, then takes the picture.</summary>
        public IEnumerator Take(string folder, string name, string row, string column, int frames = 36)
        {
            for (int i = 0; i < frames; i++)
            {
                if (i >= frames - 3)
                {
                    Camera.Render(); // what looks back at the last frame has one
                }

                yield return null;
            }

            Camera.Render();
            Shot.Save(_picture, folder, name, row, column);
        }

        public static Bounds SolidBounds(Transform model)
        {
            var rs = model.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            if (rs.Length == 0)
            {
                throw new InvalidOperationException("nothing to see on " + model.name);
            }

            var b = rs[0].bounds;
            foreach (var r in rs)
            {
                b.Encapsulate(r.bounds);
            }

            return b;
        }

        public void Dispose()
        {
            _driver.EachUpdate = null;
            Camera.targetTexture = null;
            _picture.Release();
            Game.Atlas.Release();
            UnityEngine.Object.Destroy(_world);
            UnityEngine.Object.Destroy(_sleeping);
            ClientSettings.ActiveCameraData = null;
        }

        private static Color WorldRigColour(int rgb) => PlanetWeatherVisuals.Rgb(rgb);
    }

    internal static class PreviewShips
    {
        private static readonly (string Name, string Label, float Yaw)[] Views =
        {
            ("front", "vorn", 145f), ("stern", "Heck", 40f), ("side", "Seite", 90f), ("below", "unten, von links hinten", -40f),
        };

        /// <summary>How a hull stands for a view. For the last one it is rolled as in a turn, so that the star lights its belly and port side.</summary>
        private static Quaternion Turned((string Name, string Label, float Yaw) view)
            => Quaternion.AngleAxis(view.Name == "below" ? 58f : 0f, Vector3.right) * Quaternion.Euler(0f, view.Yaw, 0f);

        /// <summary>The camera of a view, equally far off for every ship. The rolled hull is taken by its middle and from a little farther off, or a big one would leave the picture.</summary>
        private static void Aim(FlightStage stage, Transform hull, string view, float fov)
        {
            Vector3 middle = view == "below" ? FlightStage.SolidBounds(hull).center : Vector3.zero;
            stage.Look(middle + (view == "below" ? 1.2f : 1f) * Eye, middle, fov);
        }

        /// <summary>A whole group replaces its old pictures.</summary>
        private static void Fresh(PreviewDriver d, params string[] folders)
        {
            foreach (string folder in folders.Where(_ => d.Only.Length == 0))
            {
                Shot.Fresh(Path.Combine(d.Out, folder));
            }
        }

        private static readonly Vector3 Eye = new Vector3(0f, 4.5f, -13f); // the flight camera's own place behind the ship
        private static readonly float Far = Eye.magnitude;
        private const float ShipLens = 36f; // narrower than in flight (80), so that the blocks can be judged; the same for all ships

        /// <summary>How far off a big hull is looked at, in its own radii: seen from the side it may come nearer, end on its near end grows.</summary>
        private static float Distance(float yaw) => Mathf.Approximately(yaw, 90f) ? 1.3f : 1.6f;

        private static readonly (QualityPreset Preset, string Folder)[] Levels =
        {
            (QualityPreset.High, "ships"), (QualityPreset.Medium, "ships_medium"), (QualityPreset.Low, "ships_low"), (QualityPreset.Potato, "ships_potato"),
        };

        public static IEnumerator Ships(PreviewDriver d)
        {
            var hulls = new PreviewHulls(d.Content);
            var keys = d.Content.Ships.Values.Where(s => !s.WreckOnly).Select(s => s.Key).Where(d.Wants).ToList();
            Fresh(d, "ships", "ships_low");
            if (d.Wants("menu"))
            {
                // First, as at a start of the game: the flight view leaves its look (soft block edges) in the shaders' globals.
                d.Apply(QualityPreset.High);
                yield return Menu(d);
            }

            // High and Low, or what -Only level=Medium names; level=all takes every level.
            string asked = d.Only.FirstOrDefault(o => o.StartsWith("level=", StringComparison.OrdinalIgnoreCase))?.Substring(6);
            foreach (var (preset, level) in keys.Count > 0 ? Levels : Levels.Take(0))
            {
                bool wanted = asked == null ? preset is QualityPreset.High or QualityPreset.Low
                    : asked.Equals("all", StringComparison.OrdinalIgnoreCase) || asked.Equals(preset.ToString(), StringComparison.OrdinalIgnoreCase);
                if (!wanted)
                {
                    continue;
                }

                d.Apply(preset);
                var stage = new FlightStage(d);
                yield return PreviewDriver.Frames(5);
                foreach (string key in keys)
                {
                    var design = hulls.Player(key);
                    var ship = stage.OwnShip(design);
                    stage.Throttle = 0.6f;
                    var size = FlightStage.SolidBounds(ship).size;
                    Debug.Log($"[Preview] {key}: {design.Block.Length} blocks, {design.Width}x{design.Height}x{design.Length}, drawn {size}");
                    foreach (var view in Views)
                    {
                        ship.localRotation = Turned(view);
                        Aim(stage, ship, view.Name, ShipLens);
                        yield return stage.Take(Path.Combine(d.Out, level), key + "_" + view.Name, $"{key} ({design.Width}x{design.Height}x{design.Length})", view.Label);
                    }

                    if (PreviewDrafts.Has(key))
                    {
                        yield return PreviewDrafts.Take(d, stage, ship, design, key, Path.Combine(d.Out, preset == QualityPreset.High ? "drafts" : "drafts_low"));
                    }

                    yield return PreviewPilots.Take(stage, ship, key, Path.Combine(d.Out, level));
                    stage.Clear(ship);
                    yield return null;
                    if (d.Content.GetShip(key).OpenCockpit)
                    {
                        yield return PreviewPilots.TakeOther(d, stage, design, key, Path.Combine(d.Out, level));
                    }
                }

                stage.Dispose();
                yield return PreviewDriver.Frames(3);
            }
        }

        /// <summary>The main menu's own backdrop with its ship, without the buttons.</summary>
        private static IEnumerator Menu(PreviewDriver d)
        {
            var host = new GameObject("MenuBackground");
            var menu = host.AddComponent<MenuBackground>();
            menu.Shell = PreviewFilm.SleepingShell(d);
            var rt = Shot.Target(1920, 1080, msaa: true);
            yield return PreviewDriver.Frames(2);
            menu.Camera.targetTexture = rt;
            yield return d.Until(() => menu.Ready, 120f, "menu backdrop");
            yield return PreviewDriver.Frames(60);
            menu.Camera.Render();
            menu.Camera.Render();
            Shot.Save(rt, Path.Combine(d.Out, "ships"), "menu_backdrop", "main menu", "Hintergrund");
            UnityEngine.Object.Destroy(host);
            yield return null;
        }

        public static IEnumerator Npcs(PreviewDriver d)
        {
            d.Apply(QualityPreset.High);
            Fresh(d, "npc");
            var hulls = new PreviewHulls(d.Content);
            var stage = new FlightStage(d);
            yield return PreviewDriver.Frames(5);
            var list = new (string Key, string Label, Func<Transform> Build)[]
            {
                ("guardian_drone", "Waechter-Drohne", () => stage.Hostile("Drone", "drone", hulls.Guardian("drone", BlocksBeyondTheStars.GameServer.CombatEntityKind.Drone, EnemyCatalog.SpaceDrone))),
                ("guardian_commander", "Waechter-Kommandant", () => stage.Hostile("Drone", "commander", hulls.Guardian("commander", BlocksBeyondTheStars.GameServer.CombatEntityKind.Drone, EnemyCatalog.SpaceDroneCommander))),
                ("guardian_ufo", "Waechter-UFO", () => stage.Hostile("Ufo", "ufo", hulls.Guardian("ufo", BlocksBeyondTheStars.GameServer.CombatEntityKind.Ufo, EnemyCatalog.Ufo))),
                ("trader", "Haendler (hauler)", () => stage.Trader(hulls.Trader("hauler"))),
                ("raider", "Pirat (hammerhead)", () => stage.Hostile("BanditShip", "raider", hulls.Raider("raider", "hammerhead"))),
                ("hunter_shuttle", "Jaeger-Faehre", () => stage.Hostile("HunterShuttle", "shuttle", hulls.Shuttle("shuttle"))),
            };
            foreach (var (key, label, build) in list.Where(x => d.Wants(x.Key)))
            {
                var model = build();
                yield return null;
                float reach = FlightStage.SolidBounds(model).extents.magnitude;
                float fov = Mathf.Clamp(2f * Mathf.Rad2Deg * Mathf.Asin(Mathf.Clamp01(reach * 0.95f / Far)), 18f, 60f);
                Debug.Log($"[Preview] {key}: radius {reach:0.0}, lens {fov:0}");
                foreach (var view in Views)
                {
                    model.localRotation = Turned(view);
                    Aim(stage, model, view.Name, fov);
                    yield return stage.Take(Path.Combine(d.Out, "npc"), key + "_" + view.Name, $"{label}, {2f * reach:0} lang", view.Label);
                }

                stage.Clear(model);
                yield return null;
            }

            if (d.Wants("wreck"))
            {
                yield return Structures(d, stage, "npc", "wreck", "neues Wrack (corvette)", hulls.Wreck("wreck-preview", "corvette", 4711), Views, turnScene: true);
            }

            stage.Dispose();
        }

        public static IEnumerator Giants(PreviewDriver d)
        {
            d.Apply(QualityPreset.High);
            Fresh(d, "giants");
            var hulls = new PreviewHulls(d.Content);
            var stage = new FlightStage(d);
            var views = Views.Where(v => v.Name is "stern" or "side").ToArray();
            yield return PreviewDriver.Frames(5);
            if (d.Wants("escort_cruiser"))
            {
                yield return EscortCruiser(d, stage, views);
            }

            foreach (string key in d.Content.GiantShips.Select(g => g.Key).Where(k => k != "sample_hulk" && k != "escort_cruiser" && d.Wants(k)).ToList())
            {
                yield return Structures(d, stage, "giants", key, key + " (Wrack)", hulls.Giant(key, 20261228), views, turnScene: false);
            }

            stage.Dispose();
        }

        /// <summary>The boss as it flies: built of its blocks on worker threads while the camera is near.</summary>
        private static IEnumerator EscortCruiser(PreviewDriver d, FlightStage stage, (string Name, string Label, float Yaw)[] views)
        {
            var model = SpaceEscortCruisers.BuildEscortCruiserModel(stage.Root, stage.Game, picture: false, () => stage.Star).transform;
            stage.Look(new Vector3(0f, 8f, -40f), Vector3.zero, 60f); // the blocks are made for a camera nearer than 90
            var hull = model.GetComponent<EscortCruiserHullView>();
            yield return d.Until(() => Reach.TryGet(hull, "_settled", out var v) && v is true && Reach.TryGet(hull, "_near", out var n) && n is true
                && !((GameObject)Reach.Get(hull, "_skin")).activeInHierarchy, 120f, "escort cruiser's blocks");
            float reach = FlightStage.SolidBounds(model).extents.magnitude;
            Debug.Log($"[Preview] escort_cruiser: radius {reach:0.0}");
            foreach (var view in views)
            {
                model.localRotation = Quaternion.Euler(0f, view.Yaw, 0f);
                stage.Look(Eye.normalized * (reach * Distance(view.Yaw)), Vector3.zero, 60f);
                yield return stage.Take(Path.Combine(d.Out, "giants"), "escort_cruiser_" + view.Name, $"escort_cruiser (fliegt), {2f * reach:0} lang", view.Label);
            }

            stage.Clear(model);
            yield return null;
        }

        /// <summary>A hull that stands still in space. A small one turns with the scene; round a giant the camera goes, under one star.</summary>
        private static IEnumerator Structures(PreviewDriver d, FlightStage stage, string folder, string key, string label, SpaceShipDesign design,
            (string Name, string Label, float Yaw)[] views, bool turnScene)
        {
            var hull = stage.Structure(design);
            var half = (Vector3)Reach.Get(hull, "Half");
            float reach = half.magnitude;
            yield return null;
            yield return d.Until(() => ((ICollection)Reach.Get(hull, "Queue")).Count == 0 && Reach.Get(hull, "MeshDirty") is false && Reach.Get(hull, "Building") is false
                && Reach.Get(hull, "Far") is false, 300f, key + "'s blocks");
            Debug.Log($"[Preview] {key}: {design.Block.Length} blocks sent, {2f * half}");
            foreach (var view in views)
            {
                Vector3 eye = Eye.normalized * (reach * Distance(view.Yaw));
                if (turnScene)
                {
                    stage.Root.rotation = Turned(view);
                }
                else
                {
                    // The same picture as a hull turned by this much, but the star stays where it is for both views.
                    eye = Quaternion.Euler(0f, -view.Yaw, 0f) * eye;
                    stage.Star = Quaternion.Euler(0f, -65f, 0f) * FlightStage.ToStar;
                }

                stage.Look(eye, Vector3.zero, 58f);
                yield return stage.Take(Path.Combine(d.Out, folder), key + "_" + view.Name, $"{label}, {2f * Mathf.Max(half.x, half.z):0} lang", view.Label);
            }

            stage.Root.rotation = Quaternion.identity;
            stage.Star = FlightStage.ToStar;
            stage.Clear(null);
            yield return null;
        }
    }
}
#endif
