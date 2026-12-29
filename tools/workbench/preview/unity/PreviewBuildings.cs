// Preview tool (tools/workbench, never part of the game): buildings on the ground of a planet, meshed and lit as the game does it, from fixed places.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration.Sources;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    /// <summary>
    /// The group "buildings": every scene of <see cref="BuildingScenes"/> from its fixed places, and what its mesh costs on each graphics
    /// level. -Only takes scene names ("station_*" = all that begin so) and "level=Low"; without a level the pictures are taken on High
    /// and the numbers on all four. The numbers are those of the building alone: its chunks with it minus the same chunks without it.
    /// </summary>
    internal static class PreviewBuildings
    {
        /// <summary>The generation the terrain's colours are rolled with: always this one, so that the light does not change with the buildings.</summary>
        private const int ColourGeneration = 63;

        private static readonly QualityPreset[] Levels = { QualityPreset.High, QualityPreset.Medium, QualityPreset.Low, QualityPreset.Potato };

        public static IEnumerator Run(PreviewDriver d)
        {
            int asked = int.Parse(Args.Value("-bbtsGeneration") ?? "0", CultureInfo.InvariantCulture);
            int generation = asked > 0 ? asked : WorldDescription.CurrentTerrainGeneration;
            var scenes = Picked(d);
            string level = d.Only.FirstOrDefault(o => o.StartsWith("level=", StringComparison.OrdinalIgnoreCase))?.Substring(6);
            var pictures = level != null ? (QualityPreset)Enum.Parse(typeof(QualityPreset), level, true) : QualityPreset.High;
            var levels = level != null ? new[] { pictures } : Levels;
            string folder = Path.Combine(d.Out, pictures == QualityPreset.High ? "buildings" : "buildings_" + pictures.ToString().ToLowerInvariant());
            if (scenes.Count == BuildingScenes.All(d.Content).Count)
            {
                Shot.Fresh(folder);
            }

            Debug.Log($"[Preview] {scenes.Count} building scenes, terrain generation {generation}");
            var forge = new BuildingForge(d.Content, generation);
            var boxes = new SceneBoxes();
            var costs = new SceneCosts();
            var keep = BlockTextureAtlas.Acquire(d.Content); // held over all scenes, or each one paints the atlas anew
            var built = scenes.ToDictionary(s => s, s => s.Build(forge));
            foreach (var preset in levels)
            {
                d.Apply(preset);
                yield return null;
                foreach (var scene in scenes)
                {
                    double start = d.Seconds;
                    var stage = new BuildingStage(d, scene, built[scene], boxes, withGround: preset == pictures);
                    yield return stage.Count(costs, preset);
                    if (preset == pictures)
                    {
                        yield return stage.Pictures(folder);
                    }

                    stage.Dispose();
                    yield return null;
                    Debug.Log($"[Preview] {scene.Key} {preset}: {d.Seconds - start:0.0} s");
                }

                costs.Write(d.Out); // after each level: a run that is stopped keeps what it has
            }

            keep.Release();
            boxes.Write(d.Out);
        }

        private static List<BuildingScene> Picked(PreviewDriver d)
        {
            var all = BuildingScenes.All(d.Content);
            var names = d.Only.Where(o => !o.Contains('=')).ToList();
            foreach (string name in names.Where(n => !all.Any(s => Matches(s, n))))
            {
                Debug.LogWarning($"[Preview] WARNING no building scene {name}; there are: {string.Join(", ", all.Select(s => s.Key))}");
            }

            return names.Count == 0 ? all : all.Where(s => names.Any(n => Matches(s, n))).ToList();
        }

        private static bool Matches(BuildingScene scene, string name)
            => name.EndsWith("*", StringComparison.Ordinal) ? scene.Key.StartsWith(name.TrimEnd('*'), StringComparison.OrdinalIgnoreCase)
                : string.Equals(scene.Key, name, StringComparison.OrdinalIgnoreCase);

        /// <summary>The world a scene stands in: the colours a real world of this type has.</summary>
        public static FilmWorld World(SceneGround ground, GameContent content)
        {
            const long seed = 4711;
            const string body = "preview";
            string type = BuildingForge.PlanetOf(ground);
            var planet = content.GetPlanet(type);
            bool air = ground != SceneGround.Bare;
            const int sky = 0x7FB4E6; // a plain blue one on every ground: it colours all shade
            return new FilmWorld
            {
                TerrainGeneration = ColourGeneration,
                Seed = seed,
                PlanetType = type,
                BodyId = body,
                FloraKey = "Preview · " + ground,
                Circumference = 8192,
                SeaLevel = 8,
                SkyRgb = air ? sky : 0,
                CloudRgb = air ? AtmosphereTints.CloudRgb(seed, body, planet, sky, ColourGeneration) : 0,
                FloraRgb = FloraTints.ForWorld(seed, body, ColourGeneration, planet),
                WaterRgb = 0x2E6FA0,
                MistRgb = -1,
                AirDensity = air ? 0.15f : 0f, // clear air: the far side of a giant is to be seen
                CloudBaseY = air ? 700f : 0f,
                CloudTopY = air ? 760f : 0f,
            };
        }
    }

    /// <summary>The space round a building the cameras go by, from the middle of the scene and the top of the ground.</summary>
    internal readonly struct SceneBox
    {
        public readonly Vector3 Min, Max;

        public SceneBox(Vector3 min, Vector3 max) => (Min, Max) = (min, max);

        public Vector3 Size => Max - Min;

        public Vector3 Centre => (Min + Max) / 2f;

        public bool IsLarge => Mathf.Max(Size.x, Mathf.Max(Size.y, Size.z)) > 48f;
    }

    /// <summary>
    /// The pinned boxes (buildings_boxes.tsv beside this script): a building that grows a porch or a higher roof must not move the camera
    /// of its scene. A scene without a line gets the box of today's building, and boxes.tsv in the run's folder has the line to add.
    /// </summary>
    internal sealed class SceneBoxes
    {
        private const string FileName = "buildings_boxes.tsv";

        private readonly Dictionary<string, SceneBox> _pinned = new Dictionary<string, SceneBox>();
        private readonly SortedDictionary<string, SceneBox> _today = new SortedDictionary<string, SceneBox>(StringComparer.Ordinal);

        public SceneBoxes()
        {
            string path = Path.Combine(Application.dataPath, "ZzPreviewTool", FileName);
            foreach (string line in File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>())
            {
                var f = line.Split('\t');
                if (f.Length == 7)
                {
                    var n = f.Skip(1).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    _pinned[f[0]] = new SceneBox(new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]));
                }
            }
        }

        public SceneBox For(string key, SceneBox today)
        {
            _today[key] = today;
            if (!_pinned.TryGetValue(key, out var box))
            {
                Debug.LogWarning($"[Preview] WARNING {key} has no pinned box yet: add its line of boxes.tsv to {FileName}");
                return today;
            }

            if (box.Min != today.Min || box.Max != today.Max)
            {
                Debug.Log($"[Preview] {key}: {today.Min:0} to {today.Max:0} now, camera pinned to {box.Min:0} to {box.Max:0}");
            }

            return box;
        }

        public void Write(string folder)
            => File.WriteAllLines(Path.Combine(folder, "boxes.tsv"), _today.Select(b => string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}",
                b.Key, b.Value.Min.x, b.Value.Min.y, b.Value.Min.z, b.Value.Max.x, b.Value.Max.y, b.Value.Max.z)));
    }

    /// <summary>What the meshes cost, per scene and graphics level: counts.tsv in the run's folder and a line in the log.</summary>
    internal sealed class SceneCosts
    {
        private readonly List<string> _lines = new List<string>();

        public void Add(string scene, QualityPreset level, int blocks, (long Verts, long Tris, long Collider) cost, int chunks)
        {
            _lines.Add(string.Join("\t", scene, level, blocks, chunks, cost.Verts, cost.Tris, cost.Collider));
            Debug.Log($"[Preview] cost {scene} {level}: {blocks} blocks, {chunks} chunks, {cost.Verts} vertices, {cost.Tris} triangles, {cost.Collider} collider triangles");
        }

        public void Write(string folder)
            => File.WriteAllLines(Path.Combine(folder, "counts.tsv"), new[] { "scene\tlevel\tblocks\tchunks\tvertices\ttriangles\tcollider_triangles" }.Concat(_lines));
    }

    /// <summary>One scene: flat ground, the building on it, the sky over it and the camera. Everything goes with <see cref="Dispose"/>.</summary>
    internal sealed class BuildingStage
    {
        /// <summary>The top block of the ground, and the column the building's middle stands on. It has to lie within the
        /// latitudes of the world (a quarter of its circumference): beyond the pole a chunk does not find its neighbours.</summary>
        private const int GroundY = 71, Middle = 512;

        private const int Size = WorldConstants.ChunkSize;
        private const float Eye = 1.62f, Fov = 80f, Turn = 30f;

        private readonly PreviewDriver _driver;
        private readonly BuildingScene _scene;
        private readonly BuiltStructure _blocks;
        private readonly SceneBox _box;
        private readonly GameObject _root, _air;
        private readonly AppShell _shell;
        private readonly GameBootstrap.FilmGame _game;
        private readonly Vector3Int _origin;
        private readonly int _reach;
        private readonly bool _wide;
        private readonly FilmDaylight _light;
        private readonly HashSet<ChunkCoord> _own = new HashSet<ChunkCoord>();
        private RenderTexture _picture;
        private Camera _camera;
        private bool _cut;

        public BuildingStage(PreviewDriver driver, BuildingScene scene, SceneBuild build, SceneBoxes boxes, bool withGround)
        {
            (_driver, _scene, _blocks) = (driver, scene, build.Blocks);
            _origin = new Vector3Int(Middle - (_blocks.Width / 2), GroundY - _blocks.GroundRow, Middle - (_blocks.Length / 2));
            _box = boxes.For(scene.Key, Measure(build));
            _reach = Mathf.CeilToInt(((Mathf.Max(_box.Size.x, _box.Size.z) / 2f) + (_box.IsLarge ? 190f : 130f)) / Size);
            _wide = withGround && !Bare;
            float hour = scene.Side switch { 0 => 0.61f, 1 => 0.39f, _ => 0.55f }; // the sun stands behind the camera, a little aside
            _light = new FilmDaylight("preview", hour, hour) { Clouds = scene.Ground == SceneGround.Bare ? 0f : 0.25f, Wind = 0.1f };
            _root = new GameObject("PreviewBuilding");
            _air = new GameObject("PreviewAir");
            _air.transform.SetParent(_root.transform, false);
            _shell = PreviewFilm.SleepingShell(driver);
            _game = new GameBootstrap.FilmGame(new FilmSetBlocks(Set(), driver.Content), _root.transform, driver.Settings, driver.Content);
            _game.Enter();
            _game.Fill();
        }

        private bool Bare => _scene.Ground == SceneGround.Bare;

        /// <summary>The blocks above the ground (all of them where there is none), or the part the scene names.</summary>
        private SceneBox Measure(SceneBuild build)
        {
            int low = Bare ? 0 : _blocks.GroundRow + 1;
            Vector3Int min = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue), max = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
            var f = build.Focus ?? (0, 0, _blocks.Width - 1, _blocks.Length - 1);
            for (int x = f.Item1; x <= f.Item3; x++)
            {
                for (int y = low; y < _blocks.Height; y++)
                {
                    for (int z = f.Item2; z <= f.Item4; z++)
                    {
                        if (_blocks.Get(x, y, z) != 0)
                        {
                            min = Vector3Int.Min(min, new Vector3Int(x, y, z));
                            max = Vector3Int.Max(max, new Vector3Int(x, y, z));
                        }
                    }
                }
            }

            if (max.x < min.x)
            {
                throw new InvalidOperationException(_scene.Key + ": nothing stands above the ground");
            }

            var shift = _origin - new Vector3Int(Middle, GroundY + 1, Middle);
            return new SceneBox(min + shift, max + shift + Vector3Int.one);
        }

        /// <summary>The ground as a film set, with room for the building in it.</summary>
        private FilmSet Set()
        {
            var keys = new[] { string.Empty, BuildingForge.SurfaceOf(_scene.Ground), _scene.Ground == SceneGround.Sand ? "sand" : "dirt", "stone" };
            var ground = new ushort[Size * Size * Size];
            var stone = new ushort[ground.Length];
            Array.Fill(stone, (ushort)3);
            var none = new ushort[ground.Length];
            for (int x = 0; x < Size; x++)
            {
                for (int z = 0; z < Size; z++)
                {
                    for (int y = 0; y <= GroundY - 64; y++)
                    {
                        ground[WorldConstants.LocalIndex(x, y, z)] = (ushort)(y == GroundY - 64 ? 1 : y > GroundY - 68 ? 2 : 3);
                    }
                }
            }

            var plain = new SortedDictionary<int, FilmCellLook>();
            var chunks = new List<FilmChunk>();
            Vector3Int lo = Chunk(_origin - Vector3Int.one), hi = Chunk(_origin + new Vector3Int(_blocks.Width, _blocks.Height, _blocks.Length));
            int middle = Middle / Size, reach = _wide ? _reach : 0;
            for (int cx = Mathf.Min(lo.x, middle - reach); cx <= Mathf.Max(hi.x, middle + reach); cx++)
            {
                for (int cz = Mathf.Min(lo.z, middle - reach); cz <= Mathf.Max(hi.z, middle + reach); cz++)
                {
                    bool own = cx >= lo.x && cx <= hi.x && cz >= lo.z && cz <= hi.z;
                    if (!_wide && !own)
                    {
                        continue;
                    }

                    for (int cy = own ? Mathf.Min(lo.y, 4) : 4; cy <= (own ? Mathf.Max(hi.y, 4) : 4); cy++)
                    {
                        var coord = new ChunkCoord(cx, cy, cz);
                        chunks.Add(new FilmChunk(coord, FilmChunkUse.Full, Bare || cy > 4 ? none : cy == 4 ? ground : stone, plain));
                        if (own && cy >= lo.y && cy <= hi.y)
                        {
                            _own.Add(coord);
                        }
                    }
                }
            }

            return new FilmSet(PreviewBuildings.World(_scene.Ground, _driver.Content), keys, chunks, Array.Empty<FilmTownCell>());
        }

        private static Vector3Int Chunk(Vector3Int cell) => new Vector3Int(cell.x >> 4, cell.y >> 4, cell.z >> 4);

        /// <summary>What the building's chunks cost with it less what they cost without it; afterwards the building stands.</summary>
        public IEnumerator Count(SceneCosts costs, QualityPreset level)
        {
            var bare = new MeshSum();
            yield return MeshOwn(bare);
            StandBuilding();
            var full = new MeshSum();
            yield return MeshOwn(full);
            costs.Add(_scene.Key, level, _blocks.CountBlocks(), (full.Verts - bare.Verts, full.Tris - bare.Tris, full.Collider - bare.Collider), _own.Count);
        }

        private sealed class MeshSum
        {
            public long Verts, Tris, Collider;
        }

        /// <summary>Runs the building's chunks through the same mesher call the picture's chunks go through.</summary>
        private IEnumerator MeshOwn(MeshSum sum)
        {
            object done = Reach.Get(_game, "_built");
            var take = done.GetType().GetMethod("TryDequeue");
            var waiting = new Queue<ChunkCoord>(_own);
            int running = 0;
            double slice = _driver.Seconds;
            while (waiting.Count > 0 || running > 0)
            {
                while (waiting.Count > 0 && running < 12)
                {
                    Reach.Call(_game, "Dispatch", waiting.Dequeue());
                    running++;
                }

                var job = new object[1];
                if (!(bool)take.Invoke(done, job))
                {
                    System.Threading.Thread.Sleep(1);
                }
                else
                {
                    running--;
                    if (Reach.Get(job[0], "Error") is string error)
                    {
                        throw new InvalidOperationException($"{_scene.Key}: {error}");
                    }

                    var data = (ChunkMeshData)Reach.Get(job[0], "Data");
                    sum.Verts += data.Verts.Count;
                    sum.Tris += (data.OpaqueTris.Count + data.TransparentTris.Count + data.PaintTris.Count) / 3;
                    sum.Collider += data.ColliderTris.Count / 3;
                    data.Release();
                }

                if (_driver.Seconds - slice > 1.0)
                {
                    yield return null;
                    slice = _driver.Seconds;
                }
            }

            Reach.Set(_game, "_running", 0); // the counted chunks are nobody's work any more
        }

        /// <summary>Puts the building into the world as a server's structure arrives: block, dye, glow and form per cell, its cells marked as built.</summary>
        private void StandBuilding()
        {
            foreach (var coord in _own)
            {
                _game.Game.World.TryGetChunk(coord, out var before);
                var blocks = before.RawBlocks.ToArray();
                var built = new ChunkData(coord);
                List<int> dyed = new List<int>(), tints = new List<int>(), glows = new List<int>(), formed = new List<int>(), forms = new List<int>();
                for (int i = 0; i < blocks.Length; i++)
                {
                    var (lx, ly, lz) = Locals[i];
                    int x = (coord.X * Size) + lx - _origin.x, y = (coord.Y * Size) + ly - _origin.y, z = (coord.Z * Size) + lz - _origin.z;
                    if (!_blocks.InBounds(x, y, z))
                    {
                        continue;
                    }

                    ushort block = _blocks.Get(x, y, z);
                    if (block == 0)
                    {
                        if (y > _blocks.GroundRow || Bare || _blocks.IsCavity(x, y, z))
                        {
                            blocks[i] = 0;
                        }

                        continue;
                    }

                    blocks[i] = block;
                    built.MarkEditedLocal(i);
                    var (tint, glow) = _blocks.GetModifier(x, y, z);
                    if (tint != 0 || glow != 0)
                    {
                        dyed.Add(i);
                        tints.Add(tint);
                        glows.Add(glow);
                    }

                    int form = _blocks.GetShape(x, y, z);
                    if (form != 0)
                    {
                        formed.Add(i);
                        forms.Add(form);
                    }
                }

                _game.Game.World.StoreChunk(coord, blocks, dyed.ToArray(), tints.ToArray(), glows.ToArray(), formed.ToArray(), forms.ToArray(), built.EditedRuns());
            }
        }

        private static readonly (int X, int Y, int Z)[] Locals = MakeLocals();

        private static (int X, int Y, int Z)[] MakeLocals()
        {
            var at = new (int, int, int)[Size * Size * Size];
            for (int x = 0; x < Size; x++)
            {
                for (int y = 0; y < Size; y++)
                {
                    for (int z = 0; z < Size; z++)
                    {
                        at[WorldConstants.LocalIndex(x, y, z)] = (x, y, z);
                    }
                }
            }

            return at;
        }

        /// <summary>All pictures of the scene.</summary>
        public IEnumerator Pictures(string folder)
        {
            double start = _driver.Seconds;
            OpenEyes();
            while (!_game.Built)
            {
                _game.Build(50f);
                if (_game.Error != null)
                {
                    throw new InvalidOperationException($"{_scene.Key}: {_game.Error}");
                }

                yield return null;
            }

            double stood = _driver.Seconds;
            int drawn = 0;
            void Counted(UnityEngine.Rendering.ScriptableRenderContext c, Camera cam) => drawn += cam == _camera ? 1 : 0;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Counted;
            bool first = true;
            foreach (var (name, eye, look) in Views())
            {
                Aim(name, eye, look);
                _driver.EachLateUpdate = Draw;
                yield return PreviewDriver.Frames(first ? 40 : 20); // the sky, the exposure and the indirect light settle
                Shot.Save(_picture, folder, _scene.Key + "_" + name, _scene.Key, name);
                first = false;
            }

            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Counted;
            Debug.Log($"[Preview] {_scene.Key}: ground {stood - start:0.0} s, pictures {_driver.Seconds - stood:0.0} s, {drawn} drawn frames");
        }

        private void Aim(string name, Vector3 eye, Vector3 look)
        {
            Reach.Set(Reach.Get(_game.Game, "_player"), "StationName", name == "inside" ? _scene.Key : string.Empty); // aboard, the station's own light
            var world = _game.Game.World;
            if (!world.GetBlock(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z)).IsAir)
            {
                Debug.LogWarning($"[Preview] WARNING {_scene.Key} {name}: the camera stands in a block");
            }

            _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look.normalized, Vector3.up));
            _cut = true;
        }

        private void Draw()
        {
            _game.Show(0);
            _game.Light(_light, 0f, _camera.transform.position, _cut);
            _game.Game.Environment.SpaceSky = Bare;
            _game.Tick(Time.deltaTime);
            _cut = false;
            _camera.Render();
        }

        /// <summary>The places of the pictures: eye height at 8, 15 and 30 m (large ones 30, 60 and 150 m) from the building's edge, and from above.
        /// Stations are seen from outside, from above, from below and from where one arrives.</summary>
        private IEnumerable<(string Name, Vector3 Eye, Vector3 Look)> Views()
        {
            var at = new Vector3(Middle, GroundY + 1, Middle);
            float yaw = (_scene.Side switch { 0 => 180f, 1 => 0f, 2 => 270f, _ => 90f }) + ((_scene.Side is 0 or 1) == _scene.OtherHand ? -Turn : Turn);
            Vector3 aside = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, middle = _box.Centre;
            float edge = EdgeAlong(aside), radius = _box.Size.magnitude / 2f;
            if (Bare)
            {
                foreach (float far in new[] { 1.1f, 2f })
                {
                    Vector3 from = middle + ((aside + (Vector3.up * 0.25f)).normalized * ((radius * far) + 8f));
                    yield return (far < 1.5f ? "near" : "far", at + from, middle - from);
                }
            }
            else
            {
                foreach (int far in _box.IsLarge ? new[] { 30, 60, 150 } : new[] { 8, 15, 30 })
                {
                    Vector3 eye = new Vector3(middle.x, Eye, middle.z) + (aside * (edge + far));
                    float foot = Mathf.Atan2(-Eye, far), top = Mathf.Atan2(_box.Max.y - Eye, far);
                    Vector3 look = (-aside * Mathf.Cos((foot + top) / 2f)) + (Vector3.up * Mathf.Sin((foot + top) / 2f));
                    yield return ($"{far:000}m", at + eye, look);
                }
            }

            Vector3 above = middle + ((aside + Vector3.up).normalized * ((radius * 1.45f) + 5f));
            yield return ("above", at + above, middle - above);
            if (Bare)
            {
                Vector3 below = middle + ((aside + (Vector3.down * 0.8f)).normalized * ((radius * 1.45f) + 5f));
                yield return ("below", at + below, middle - below);
                var arrival = _blocks.Markers.Where(m => m.Type == "spawn").Select(m => ((int X, int Y, int Z)?)(m.X, m.Y, m.Z)).FirstOrDefault();
                if ((_scene.Inside ?? arrival) is { } cell)
                {
                    Vector3 stand = _origin + new Vector3(cell.X + 0.5f, cell.Y + Eye, cell.Z + 0.5f);
                    yield return ("inside", stand, Farthest(stand));
                }
            }
        }

        /// <summary>From the middle of the box to its side along a direction.</summary>
        private float EdgeAlong(Vector3 way)
        {
            float x = Mathf.Abs(way.x) < 1e-4f ? float.MaxValue : _box.Size.x / 2f / Mathf.Abs(way.x);
            float z = Mathf.Abs(way.z) < 1e-4f ? float.MaxValue : _box.Size.z / 2f / Mathf.Abs(way.z);
            return Mathf.Min(x, z);
        }

        /// <summary>The level direction in which one sees farthest.</summary>
        private Vector3 Farthest(Vector3 from)
        {
            var world = _game.Game.World;
            Vector3 best = Vector3.forward;
            float seen = 0f;
            for (int yaw = 0; yaw < 360; yaw += 15)
            {
                Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float far = 0f;
                while (far < 60f && world.GetBlock(Mathf.FloorToInt(from.x + (way.x * far)), Mathf.FloorToInt(from.y), Mathf.FloorToInt(from.z + (way.z * far))).IsAir)
                {
                    far += 0.5f;
                }

                if (far > seen)
                {
                    (best, seen) = (way, far);
                }
            }

            return best;
        }

        /// <summary>The camera, the sky, the haze and the picture's finish, with the switches a world gets from its settings.</summary>
        private void OpenEyes()
        {
            var s = _driver.Settings;
            var go = new GameObject("Player Camera") { tag = "MainCamera" };
            go.transform.SetParent(_root.transform, false);
            _camera = go.AddComponent<Camera>();
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 2000f;
            _camera.fieldOfView = Fov;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            ClientSettings.ActiveCameraData = _camera.GetUniversalAdditionalCameraData();
            s.ApplyCameraLook();
            _picture = Shot.Target(1920, 1080, msaa: true);
            _camera.targetTexture = _picture;
            int view = _box.IsLarge ? _reach * 3 / 2 : _reach; // the haze hides the edge of the ground, but not a giant 150 m away
            _game.Game.ViewDistanceChunks = view;
            _game.Light(_light, 0f, new Vector3(Middle, GroundY + 20f, Middle), cut: true);
            var (probe, sky) = WorldRig.AddProbeAndSky(_shell, _air, _game.Game, _camera);
            sky.ViewChunks = view;
            WorldRig.AddLightAndMist(_shell, _air, _game.Game, _camera, probe, sky);
            WorldRig.AddAirFx(_shell, _air, _game.Game, _camera);
            _air.GetComponent<MicroFaunaView>().enabled = false; // a bee before the camera is in no two runs the same
            WorldRig.AddSkyBackdropsAndClouds(_shell, _air, _game.Game, _camera, probe, sky);
            var post = _air.AddComponent<UrpScenePost>();
            post.Game = _game.Game;
            post.ReducedEffects = s.ReducedEffects;
            post.Preset = s.Preset;
            post.LensFlareEnabled = s.LensFlare;
            post.MotionBlurEnabled = false; // the camera jumps from place to place
            post.Brightness = s.Brightness;
            GameLook.Style = s.LookStyle;
            post.Cosiness = s.Cosiness;
            IndirectLight.Attach(_air, _driver.Content, _game.Game.Atlas, _game.Game.ChunkMaterial, _game.Game.ChunkMaterialPaint);
        }

        public void Dispose()
        {
            _driver.EachLateUpdate = null;
            if (_camera != null)
            {
                _camera.targetTexture = null;
            }

            UnityEngine.Object.DestroyImmediate(_air);
            _game.Leave();
            UnityEngine.Object.Destroy(_root);
            UnityEngine.Object.Destroy(_shell.gameObject);
            if (_picture != null)
            {
                _picture.Release();
                UnityEngine.Object.Destroy(_picture);
            }
        }
    }
}
#endif
