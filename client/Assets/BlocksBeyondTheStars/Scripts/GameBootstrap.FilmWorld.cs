// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>GameBootstrap's part for the first-start film: a world without a game (<see cref="FilmGame"/>).</summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>
        /// The landscape of the first-start film as a world (docs/developer/INTRO_FILM_SET.md). It fills a <see cref="GameBootstrap"/>
        /// that never wakes up: no server, no player, no Start and no Update. Its blocks come from a <see cref="FilmSet"/>, the same
        /// mesher builds them on worker threads, and the views of a real world (sky, clouds, far land, grass and crowns) read their
        /// hour, their colours and their place from it as from any game. So the film shows the game's own picture, and what changes in
        /// the mesher or the shaders changes the film with it.
        /// </summary>
        internal sealed class FilmGame
        {
            /// <summary>The layers of the picture: the land alone, the town with all its lights off, then one more per step of them.</summary>
            private const int Land = 0, Town = 1;

            private readonly FilmSetBlocks _set;
            private readonly Transform _root;
            private readonly List<Dictionary<ChunkCoord, ChunkView>> _layers = new List<Dictionary<ChunkCoord, ChunkView>>();
            private readonly Queue<ChunkCoord> _waiting = new Queue<ChunkCoord>();
            private readonly ConcurrentQueue<Job> _built = new ConcurrentQueue<Job>();
            private readonly int _atOnce = Mathf.Clamp(System.Environment.ProcessorCount - 2, 1, 6);
            private readonly long _seed;
            private int _running;
            private int _layer = -1;
            private int _uploaded;
            private int _expected;
            private int _shown = -1;
            private bool _townStands;

            /// <summary>Chunks built so far, and the triangles of their meshes (diagnostics).</summary>
            public int Chunks { get; private set; }

            public long Triangles { get; private set; }

            /// <summary>What the first chunk that could not be built said; null = all is well.</summary>
            public string Error { get; private set; }

            /// <summary>The stand-in the views read. Its object stays switched off.</summary>
            public GameBootstrap Game { get; }

            /// <summary>All chunks of all layers stand.</summary>
            public bool Built => _layer == LayerCount - 1 && _waiting.Count == 0 && _running == 0 && _built.IsEmpty;

            /// <summary>How much of the work is done, 0 to 1.</summary>
            public float Progress => _expected == 0 ? 0f : Mathf.Clamp01(_uploaded / (float)_expected);

            private int LayerCount => _set.Set.TownSteps == 0 ? 1 : _set.Set.TownSteps + 2;

            /// <param name="set">The blocks.</param>
            /// <param name="root">Where the chunks hang; it stays switched on.</param>
            /// <param name="settings">The player's settings.</param>
            /// <param name="content">The game's content.</param>
            public FilmGame(FilmSetBlocks set, Transform root, ClientSettings settings, Shared.Content.GameContent content)
            {
                _set = set;
                _root = root;
                _seed = set.Set.World.Seed;
                var body = new GameObject("FilmGame");
                body.SetActive(false); // before the component: it must never wake up
                body.transform.SetParent(root, false);
                Game = body.AddComponent<GameBootstrap>();
                Game.Settings = settings;
                Game.Content = content;
                Game.ViewDistanceChunks = Mathf.CeilToInt((settings.Preset >= QualityPreset.Medium ? FilmViews.Reach : FilmViews.SmallReach) / WorldConstants.ChunkSize);
                foreach (var _ in set.DrawnChunks())
                {
                    _expected++;
                }
            }

            /// <summary>The world's name, its colours and its materials: main thread, once, before <see cref="Fill"/>.</summary>
            public void Enter()
            {
                var from = _set.Set.World;
                GameLook.LatchWorldTier(); // the reach of the natural lights is fixed before the first chunk is stored
                GameLook.TerrainFormsSalt = _seed;
                Game._worldSeed = _seed;
                Game.LocationName = from.FloraKey;
                Game.LocationId = from.BodyId;
                Game.LoadingPlanetType = from.PlanetType;
                Game.Terrain = new TerrainSettings(Showcase.ShowcaseMotif.Continents, from.TerrainGeneration, startBodyId: from.BodyId);
                Game.Circumference = from.Circumference;
                var content = Game.Content;
                Game.World = new ClientWorld();
                Game.World.SetCircumference(from.Circumference);
                Game.World.SetBlockLightResolver(id => ChunkMesher.BlockLightColor(content, new BlockId(id), 0));
                Game.World.SetDugTerrainBlocks(DugCells.CountingIds(content.Blocks.Values));
                Game._knowledge.OnStarMap(new StarMapData
                {
                    ActiveLocationId = from.BodyId,
                    Systems = new[] { new NetStarSystem { Bodies = new[] { new NetBody { Id = from.BodyId, RingSeed = Showcase.ShowcaseMotif.RingSeed } } } },
                });
                DressIn();
                Game.RebuildFloraTints(from.PlanetType);
            }

            /// <summary>Stores the blocks. Nobody else may use the world meanwhile, so it can run on a worker.</summary>
            public void Fill() => _set.Fill(Game.World);

            /// <summary>One slice of the work: hands chunks to the workers and uploads what is ready, for at most this long.</summary>
            public void Build(float milliseconds)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                do
                {
                    if (_built.TryDequeue(out var job))
                    {
                        _running--;
                        Upload(job);
                    }
                    else if (_running < _atOnce && (_waiting.Count > 0 || NextLayer()))
                    {
                        Dispatch(_waiting.Dequeue());
                    }
                    else
                    {
                        return;
                    }
                }
                while (clock.Elapsed.TotalMilliseconds < milliseconds);
            }

            /// <summary>Puts a layer on the screen: -1 = nothing, 0 = the land, 1 = the town in the dark, 1 + n = with the first n steps of its
            /// lights.</summary>
            public void Show(int layer)
            {
                layer = Mathf.Min(layer, LayerCount - 1);
                if (layer == _shown)
                {
                    return;
                }

                _shown = layer;
                StandTown(layer >= Town);
                var picked = new Dictionary<ChunkCoord, ChunkView>();
                for (int i = Land; i <= layer && i < _layers.Count; i++)
                {
                    foreach (var (coord, view) in _layers[i])
                    {
                        picked[coord] = view;
                    }
                }

                foreach (var (coord, view) in Game._chunkObjects)
                {
                    if (!picked.TryGetValue(coord, out var stays) || !ReferenceEquals(stays, view))
                    {
                        Switch(view, false);
                    }
                }

                Game._chunkObjects.Clear();
                foreach (var (coord, view) in picked)
                {
                    if (view != null)
                    {
                        Game._chunkObjects[coord] = view;
                        Switch(view, true);
                    }
                }
            }

            /// <summary>The blocks follow the picture: what asks the world for its lamps and its roofs must not find a town that is not
            /// there.</summary>
            private void StandTown(bool stands)
            {
                if (stands == _townStands)
                {
                    return;
                }

                _townStands = stands;
                foreach (var coord in _set.TownChunks)
                {
                    _set.FillTown(Game.World, coord, stands ? _set.Set.TownSteps : FilmSetBlocks.NoTown);
                }
            }

            /// <summary>The hour, the weather and the place for the views. <paramref name="cut"/>: a new picture, so nothing may ease in
            /// from the old one.</summary>
            public void Light(FilmDaylight light, float share, Vector3 eye, bool cut)
            {
                Game.PlayerPosition = eye;
                Game.CaptureEnvActive = true; // the sky then stands exactly at the hour it is told
                Game.Environment = light.Environment(_set.Set.World, share, eye.x);
                if (cut)
                {
                    Game.RequestCaptureSnap();
                }
            }

            /// <summary>One frame: the world's clock and the grass, plants and crowns near the camera.</summary>
            public void Tick(float seconds)
            {
                Game._worldClock.Advance(seconds);
                Game.TickWeatherSmoothing();
                Game.DrawChunkDetail();
            }

            /// <summary>Frees everything as leaving a world does. Jobs that still run end by themselves; nobody takes their meshes.</summary>
            public void Leave()
            {
                _waiting.Clear();
                Game._chunkObjects.Clear();
                foreach (var layer in _layers)
                {
                    foreach (var view in layer.Values)
                    {
                        Game.DestroyChunkView(view);
                    }
                }

                _layers.Clear();
                Object.Destroy(Game.ChunkMaterial);
                Object.Destroy(Game.ChunkMaterialTransparent);
                Object.Destroy(Game.ChunkMaterialPaint);
                Game.PaintAtlas?.Destroy();
                if (Game.Atlas != null)
                {
                    Game.Atlas.SetLooks(new Dictionary<ushort, string>()); // the atlas is shared: every plant in its own tile again
                    Game.Atlas.Release();
                    Game.Atlas = null;
                }

                Object.Destroy(Game.gameObject);
            }

            /// <summary>The block atlas and the chunk materials, as Start makes them for a world.</summary>
            private void DressIn()
            {
                var opaque = Shader.Find("BlocksBeyondTheStars/BlockAtlas");
                var clear = Shader.Find("BlocksBeyondTheStars/BlockAtlasTransparent");
                if (opaque == null || clear == null)
                {
                    throw new System.InvalidOperationException("The block shaders are missing.");
                }

                Game.Atlas = BlockTextureAtlas.Acquire(Game.Content);
                Game.ChunkMaterial = new Material(opaque) { mainTexture = Game.Atlas.Texture };
                Game.Atlas.BindNormals(Game.ChunkMaterial);
                Game.ChunkMaterialTransparent = new Material(clear) { mainTexture = Game.Atlas.Texture };
                Game.PaintAtlas = new PaintDesignAtlas();
                Game.ChunkMaterialPaint = new Material(opaque) { mainTexture = Game.PaintAtlas.Texture };
                Game.ChunkMaterialPaint.SetTexture("_NormalTex", Game.PaintAtlas.FlatNormal);
            }

            /// <summary>Opens the next layer once every chunk of the last one is with a worker: a job holds the chunks it reads, so the
            /// world may go on to the next picture while it runs.</summary>
            private bool NextLayer()
            {
                if (_layer >= LayerCount - 1)
                {
                    return false;
                }

                _layer++;
                _layers.Add(new Dictionary<ChunkCoord, ChunkView>());
                foreach (var coord in _layer == Land ? _set.DrawnChunks() : TownWork(_layer - Town))
                {
                    _waiting.Enqueue(coord);
                }

                _expected += _layer == Land ? 0 : _waiting.Count;
                return _waiting.Count > 0 || NextLayer();
            }

            /// <summary>Changes the world to a step of the town and tells which chunks look different then.</summary>
            private HashSet<ChunkCoord> TownWork(int step)
            {
                _townStands = true;
                var changed = new HashSet<ChunkCoord>(step == 0 ? _set.TownChunks : _set.LightsOf(step));
                foreach (var coord in changed)
                {
                    _set.FillTown(Game.World, coord, step);
                }

                var work = new HashSet<ChunkCoord>(changed);
                foreach (var coord in changed)
                {
                    Game.World.ChunksLitFrom(coord, work, ChunkMesher.WindowReachNow);
                    if (step == 0)
                    {
                        AddNeighbours(coord, work); // the ground beside a new wall lies in its shade
                    }
                }

                work.RemoveWhere(coord => !_set.Drawn(coord) && !changed.Contains(coord));
                return work;
            }

            private static void AddNeighbours(ChunkCoord coord, HashSet<ChunkCoord> into)
            {
                for (int i = 0; i < 27; i++)
                {
                    into.Add(new ChunkCoord(coord.X + (i % 3) - 1, coord.Y + (i / 3 % 3) - 1, coord.Z + (i / 9) - 1));
                }
            }

            private void Dispatch(ChunkCoord coord)
            {
                var job = new Job { Coord = coord, Layer = _layer, Hood = new ChunkMesher.Neighbourhood(coord), Center = _set.Around(Game.World, coord) };
                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dy = -2; dy <= 4; dy++)
                    {
                        for (int dz = -2; dz <= 2; dz++)
                        {
                            var chunk = _set.Around(Game.World, new ChunkCoord(coord.X + dx, coord.Y + dy, coord.Z + dz));
                            if (chunk != null)
                            {
                                job.Hood.Set(dx, dy, dz, chunk, chunk.Shapes is { Count: > 0 } shapes ? new Dictionary<int, int>(shapes) : null);
                            }
                        }
                    }
                }

                Game.World.LightSourcesNear(coord, ChunkMesher.LightRadius + ChunkMesher.WindowReachNow, job.Lights);
                job.Tints = Game._floraTintByBlock;
                job.Designs = Game.PaintAtlas.Snapshot();
                (job.Content, job.Atlas) = (Game.Content, Game.Atlas);
                _running++;
                Task.Run(() =>
                {
                    job.Run();
                    _built.Enqueue(job);
                });
            }

            private void Upload(Job job)
            {
                _uploaded++;
                if (job.Error != null)
                {
                    Error ??= $"{job.Coord}: {job.Error}";
                    return;
                }

                var data = job.Data;
                var (mesh, _) = data.ToMeshes(buildCollider: false, worldChunk: true);
                ChunkView view = null;
                if (mesh != null && (mesh.vertexCount > 0 || data.Scatter is { Count: > 0 }))
                {
                    view = Hang(job.Coord, mesh, data);
                    Chunks++;
                    for (int i = 0; i < mesh.subMeshCount; i++)
                    {
                        Triangles += mesh.GetIndexCount(i) / 3;
                    }
                }
                else if (mesh != null)
                {
                    Object.Destroy(mesh);
                }

                data.Release();
                _layers[job.Layer][job.Coord] = view; // null = nothing to see here in this layer
            }

            private ChunkView Hang(ChunkCoord coord, Mesh mesh, ChunkMeshData data)
            {
                var go = new GameObject($"Chunk {coord.X},{coord.Y},{coord.Z}");
                go.transform.SetParent(_root, false);
                var origin = WorldConstants.ChunkOrigin(coord);
                var place = new Vector3(origin.X, origin.Y, origin.Z);
                go.transform.position = place;
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.enabled = false;
                var view = new ChunkView { Go = go, Filter = filter, Renderer = renderer, RendererEnabled = false, ScenePos = place, ScenePosKnown = true };
                if (data.RayParts < 0 || !IndirectLight.ApplyParts(renderer, data.RayParts, Game.ChunkMaterial, Game.ChunkMaterialTransparent, Game.ChunkMaterialPaint))
                {
                    renderer.sharedMaterials = Game.ClassicChunkMaterials();
                }

                Game.ApplyGroundDetail(view, coord, data);
                Game.ForgetDetail(view); // it joins the detail pass when its layer is shown
                return view;
            }

            private void Switch(ChunkView view, bool on)
            {
                view.Renderer.enabled = view.RendererEnabled = on;
                if (on)
                {
                    Game.TrackDetail(view);
                }
                else
                {
                    Game.ForgetDetail(view);
                }
            }

            /// <summary>One chunk for a worker, with all it reads.</summary>
            private sealed class Job
            {
                public readonly List<(Shared.Geometry.Vector3i Pos, int Rgb)> Lights = new List<(Shared.Geometry.Vector3i Pos, int Rgb)>();
                public ChunkCoord Coord;
                public int Layer;
                public ChunkMesher.Neighbourhood Hood;
                public ChunkData Center;
                public Dictionary<ushort, Color> Tints;
                public System.Func<int, Rect?> Designs;
                public Shared.Content.GameContent Content;
                public BlockTextureAtlas Atlas;
                public ChunkMeshData Data;
                public string Error;

                public void Run()
                {
                    try
                    {
                        Data = ChunkMesher.BuildGeometry(Center, Content, Hood.BlockFn, Atlas, id => Tints.TryGetValue(id.Value, out var tint) ? tint : Color.black, null, Lights,
                            Hood.ShapeFn, Designs, Hood.LoadedFn, null, terrainForms: true, worldDug: Hood.DugFn, flameLook: GameLook.FlameLook, worldEdited: Hood.EditedFn);
                    }
                    catch (System.Exception e)
                    {
                        Error = e.ToString();
                    }
                }
            }
        }
    }
}
