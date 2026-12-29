// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Threading;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The far terrain (#1820/#1821): a low-resolution horizon beyond the streamed chunks. Each world sends its exact
    /// generator settings (<see cref="FarTerrainWorldInfo"/>); the view samples the same generator in patches around the
    /// player (<see cref="FarTerrainLayout"/>), raises what the server reports as built (<see cref="FarTerrainOverlay"/>)
    /// and draws each patch as one small mesh. Where real chunks are drawn, a column mask tells the shader to discard
    /// the far terrain, so the streamed world always wins and a chunk not arrived yet shows far terrain, not a hole.
    /// <para>Desktop samples on a background thread (a new world's first generator queries can take a few hundred
    /// milliseconds); the browser build has no C# threads and samples a point at a time within a frame budget.</para>
    /// </summary>
    public sealed partial class FarTerrainView : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        /// <summary>The player's far-view setting in blocks (0 = off) as stored; "Maximum" (2048) applies on desktop High
        /// only (<see cref="FarViewRange.Effective"/>, #3059).</summary>
        public int RangeSetting;

        private const int MaskSize = 64;                 // chunk columns per side of the column mask
        private const float PlanMoveBlocks = 24f;        // re-plan the patch set after this much movement
        private const float MaskRefreshSeconds = 0.25f;

        /// <summary>#1991: how many chunk columns around the player count as covered as soon as a real chunk is
        /// drawn there, whatever height that chunk sits at. A far patch has no texture and no collider, so one
        /// standing in the near field reads as a white surface you can walk through — which is exactly how a
        /// player reported it from the browser build, at a landing pad.</summary>
        private const int NearCoverChunks = 6;
        private const float TileRequestSeconds = 0.5f;
        private const int MaxPatches = 480; // #3059: a 2048-block far view needs under 300

        private static readonly int MaskTexId = Shader.PropertyToID("_Sc_FarMask");
        private static readonly int MaskParamsId = Shader.PropertyToID("_Sc_FarMaskParams");
        private static readonly int CenterId = Shader.PropertyToID("_Sc_FarCenter");
        private static readonly int SeaWaterId = Shader.PropertyToID("_Sc_FarSeaWater"); // #2415: 1 = the sea is water
        private static readonly int FarAirId = Shader.PropertyToID("_Sc_FarAir");

        /// <summary>The far land's own haze only closes its last stretch and stands in where the shared haze is thin: the shared one
        /// (AtmosphereCommon.hlsl, _Sc_AirFar) parts the ridges, and a second full veil over it melted them into one band.</summary>
        private const float FarAirShare = 0.45f;
        private static readonly int LookSeaId = Shader.PropertyToID("_Sc_LookSea");

        private sealed class Patch
        {
            public GameObject Go;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public bool Dirty;
        }

        private readonly Dictionary<FarPatchKey, Patch> _patches = new Dictionary<FarPatchKey, Patch>();
        private readonly HashSet<FarPatchKey> _desiredSet = new HashSet<FarPatchKey>();
        private List<FarPatchKey> _desired = new List<FarPatchKey>();
        private readonly List<FarPatchKey> _dropScratch = new List<FarPatchKey>();
        private readonly FarTerrainOverlay _overlay = new FarTerrainOverlay();

        private FarTerrainSource _source;      // sampled by the worker (or inline in the browser)
        private FarTerrainSource _maskSource;  // main-thread queries (column mask)
        private FarTerrainWorldInfo _info;
        private readonly PlanetMapWait _mapWait = new PlanetMapWait(); // #3979: a map world waits for its map (browser)
        private int _epoch;
        private bool _subscribed;
        private Material _material;
        private Texture2D _mask;
        private readonly byte[] _maskBytes = new byte[MaskSize * MaskSize];
        private Transform _root;
        private Vector3 _plannedAt = new Vector3(float.MaxValue, 0f, float.MaxValue);
        private int _plannedRange = -1;
        private float _maskTimer;
        private float _requestTimer;
        private float _originalFarClip = -1f;
        private readonly Dictionary<ushort, Color> _blockColors = new Dictionary<ushort, Color>();
        private ushort _iceBlock; // the ice block's id in this world's content, 0 = none
        private Color _floraWash;
        private float _floraWeight;
        private Vector4 _seaLook; // what ReadSeaLook found: x = 1 a named water colour, y = 1 a painted water tile, w = 1 a painted ground tile, -1 a ground of shining crystal

        // Background sampling (desktop, #4048): every worker thread owns a source (a generator is not thread-safe) and
        // samples one builder at a time; a finished builder comes back through the worker's slot. One worker on a small
        // machine, up to three on a large one (FarPatchWorkers) — a 2048-block view is close to 300 patches.
        private Thread[] _workers = System.Array.Empty<Thread>();
        private FarTerrainSource[] _workerSources = System.Array.Empty<FarTerrainSource>();
        private FarPatchBuilder[] _workerJob = System.Array.Empty<FarPatchBuilder>();
        private FarPatchBuilder[] _workerDone = System.Array.Empty<FarPatchBuilder>();
        private readonly HashSet<FarPatchKey> _inFlight = new HashSet<FarPatchKey>(); // patches a worker holds (main thread)
        private readonly object _lock = new object();
        private bool _stopping;
        private FarPatchBuilder _inlineJob; // browser: sampled here, a point at a time

        /// <summary>#4048: the threads that sample far patches (0 in the browser, which samples inline).</summary>
        public int WorkerCount => _workers.Length;

        private readonly System.Diagnostics.Stopwatch _budget = new System.Diagnostics.Stopwatch();

        /// <summary>The far-view range in effect on this world (0 when off, not configured yet, or a void world).</summary>
        public int ActiveRange { get; private set; }

        /// <summary>Patches currently built (diagnostics).</summary>
        public int PatchCount => _patches.Count;

        /// <summary>#4044: wanted patches that are still missing or wait for a rebuild (diagnostics; 0 with the far view off).</summary>
        public int PendingPatchCount()
        {
            if (ActiveRange == 0 || _desired == null)
            {
                return 0;
            }

            int pending = 0;
            foreach (var key in _desired)
            {
                if (!_patches.TryGetValue(key, out var patch) || patch.Dirty)
                {
                    pending++;
                }
            }

            return pending;
        }

        /// <summary>#3277: this world's generator for MAIN-THREAD queries (the one the column mask uses; never the worker's) —
        /// the volcano crater smoke asks it where the craters are. Null before the world's info arrived and on a void world.
        /// Exists whatever the far-view range, even with the far view switched off.</summary>
        public FarTerrainSource MainThreadSource => _maskSource;

        private static bool Inline => Application.platform == RuntimePlatform.WebGLPlayer;
        private static float BudgetMs => BrowserDevice.IsMobileBrowser ? 1.5f : Application.platform == RuntimePlatform.WebGLPlayer ? 2.5f : 3f;

        private void Start()
        {
            gameObject.AddComponent<GiantTreeEdgeView>().Game = Game; // the giant trees where the real chunks end
            var shader = Shader.Find("BlocksBeyondTheStars/FarTerrain");
            if (shader == null)
            {
                Debug.LogWarning("[FarTerrain] Shader BlocksBeyondTheStars/FarTerrain missing — the far view stays off.");
                enabled = false;
                return;
            }

            _material = new Material(shader) { name = "FarTerrain", enableInstancing = false };
            _mask = new Texture2D(MaskSize, MaskSize, TextureFormat.R8, mipChain: false, linear: true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "FarTerrainMask",
            };
            Shader.SetGlobalTexture(MaskTexId, _mask);
            _root = new GameObject("FarTerrain").transform;
            _root.SetParent(transform, false);

            if (!Inline)
            {
                int count = FarPatchWorkers.For(System.Environment.ProcessorCount, SystemInfo.systemMemorySize);
                _workerSources = new FarTerrainSource[count];
                _workerJob = new FarPatchBuilder[count];
                _workerDone = new FarPatchBuilder[count];
                _workers = new Thread[count];
                for (int i = 0; i < count; i++)
                {
                    int slot = i;
                    _workers[i] = new Thread(() => WorkerLoop(slot)) { IsBackground = true, Name = "far-terrain-" + i, Priority = System.Threading.ThreadPriority.BelowNormal };
                    _workers[i].Start();
                }
            }

            // #3059: switching the preset into or out of High turns "Maximum" (2048) on or back to 1024 at once.
            HighDetails.Changed += ApplyInfo;
        }

        /// <summary>Forgets the current world (GameBootstrap.OnWorldReset) — the next world's info and tiles follow.</summary>
        public void ResetWorld()
        {
            _epoch++;
            _info = null;
            _source = null;
            _maskSource = null;
            _mapWait.Clear();
            ActiveRange = 0;
            _inlineJob = null;
            lock (_lock)
            {
                System.Array.Clear(_workerJob, 0, _workerJob.Length);
                System.Array.Clear(_workerDone, 0, _workerDone.Length);
            }

            _seaLook = Vector4.zero;
            _inFlight.Clear();
            System.Array.Clear(_workerSources, 0, _workerSources.Length);
            ClearPatches();
            _overlay.Reset(WorldConstants.Circumference);
            _plannedRange = -1;
        }

        /// <summary>The block atlas repainted tiles (#1952): the far patches bake each block's average colour into
        /// their vertices, so forget the colours and rebuild the patches for the same world.</summary>
        public void InvalidateBlockColors()
        {
            _blockColors.Clear();
            PrepareFloraWash(); // whether the ice is painted now
            PrepareTrees(); // crown and trunk colours from the repainted tiles
            _epoch++;
            ClearPatches();
            _plannedRange = -1;
            ReadSeaLook();
        }

        /// <summary>What the water and far shaders cannot know by themselves: whether the planet's data names the water's colour (a
        /// hex colour or the rainbow; <c>auto</c> draws one from the seed and does not count), and whether a player painted the
        /// water tile or the planet's ground tile — the far land then keeps its strong colours like the blocks
        /// do. <see cref="Update"/> publishes it.</summary>
        private void ReadSeaLook()
        {
            string tint = _source?.Planet?.WaterTint?.Trim() ?? string.Empty;
            bool named = tint.StartsWith("#", System.StringComparison.Ordinal) || string.Equals(tint, "rainbow", System.StringComparison.OrdinalIgnoreCase);
            string ground = _source?.Planet?.SurfaceBlock;
            _seaLook = new Vector4(named ? 1f : 0f, GameTextures.ShowsPaintedTile("water") ? 1f : 0f, 0f,
                !string.IsNullOrEmpty(ground) && GameTextures.ShowsPaintedTile(ground) ? 1f : ground == "crystal" ? -1f : 0f);
        }

        /// <summary>The settings changed the range live (pause menu).</summary>
        public void SetRange(int blocks)
        {
            RangeSetting = blocks;
            ApplyInfo();
        }

        private void OnWorldInfo(FarTerrainWorldInfo info)
        {
            _info = info;
            _epoch++;
            ClearPatches();
            _overlay.Reset(info.Circumference, info.MaxTileRangeBlocks); // #3059: never ask past what the server answers
            _plannedRange = -1;
            ApplyInfo();
        }

        private void ApplyInfo()
        {
            if (_info == null || Game == null || Game.Content == null)
            {
                ActiveRange = 0;
                return;
            }

            if (_source == null || _source.WorldId != _info.WorldId)
            {
                if (!_mapWait.Ready(PlanetMapFetcher.For(Game.Content), _info.PlanetType))
                {
                    _source = null; // #3979: the world's planet map is still on its way — Update builds once it arrived
                    _maskSource = null;
                    ActiveRange = 0;
                    ClearPatches();
                    return;
                }

                _source = FarTerrainSource.Create(Game.Content, Game.WorldSeed, _info);
                _maskSource = FarTerrainSource.Create(Game.Content, Game.WorldSeed, _info);
                for (int i = 0; i < _workerSources.Length; i++)
                {
                    // #4048: the first worker samples _source, every further one a source of its own.
                    _workerSources[i] = i == 0 || _source == null ? _source : FarTerrainSource.Create(Game.Content, Game.WorldSeed, _info);
                }
                _blockColors.Clear();
                PrepareFloraWash();
                PrepareTrees();
            }

            int range = FarViewRange.Effective(RangeSetting, HighDetails.Active); // #3059: 2048 on desktop High only
            ActiveRange = _source == null ? 0 : FarViewRange.ClampToWorld(range, _source.Circumference, _source.LatitudePeriod);
            // #2415: the shader tells a water sea (recoloured from the world's tint, vertex alpha 0.5) from a lava sea
            // (the old continuous glow in the alpha) by this global, not by the interpolated alpha itself.
            Shader.SetGlobalFloat(SeaWaterId, _source != null && _source.SeaIsWater ? 1f : 0f);
            ReadSeaLook();
            _plannedRange = -1;
            if (ActiveRange == 0)
            {
                ClearPatches();
            }
        }

        private void PrepareFloraWash()
        {
            var planet = _source?.Planet;
            if (planet == null)
            {
                return;
            }

            // A player's own painting of the ice keeps its colours out there as it does near by.
            _iceBlock = GameTextures.ShowsPaintedTile("ice") ? (ushort)0 : Game?.Content?.GetBlock("ice")?.NumericId.Value ?? 0;
            _floraWeight = Mathf.Min(0.45f, Mathf.Clamp01((float)planet.FloraDensity) * 0.8f);
            var (r, g, b) = FloraTints.For(Game.WorldSeed, Game.LocationName ?? string.Empty,
                planet.SurfaceBlock == "mycelium" ? "mushroom_cap" : "tree_leaves", planet, Game.FloraHarmony); // #3423: the type's flora palette; generation 48: the world's harmony
            _floraWash = new Color(r, g, b);
        }

        private FarTreePlan _trees;
        private bool _rich, _evenTrees; // the patches are built with trees and in steps; the trees lie evenly over the land

        /// <summary>Trees on the horizon, hills in steps and islands with a belly: Medium and High on a desktop. Low, Potato and
        /// the browser keep the smooth height field.</summary>
        private static bool RichNow => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        /// <summary>A preset change across Low builds every patch anew, and so does the look switch of the far woods.</summary>
        private void FollowPreset()
        {
            if (_rich != RichNow || _evenTrees != LookProbe.FarGrovesOff)
            {
                InvalidateBlockColors(); // it prepares the trees too
            }
        }

        /// <summary>The world's trees for the horizon (<see cref="FarTreePlan"/>): the generator's density on the surface
        /// blocks trees grow on, in the colour the crowns have near the player.</summary>
        private void PrepareTrees()
        {
            _trees = null;
            _rich = RichNow;
            _evenTrees = LookProbe.FarGrovesOff;
            var planet = _source?.Planet;
            if (planet == null || !_rich || _info is { NoPlants: true })
            {
                return;
            }

            double density = planet.TreeDensity ?? (planet.FloraDensity > 0.0 ? 0.012 : 0.0);
            var ground = new List<ushort>();
            foreach (string key in FarTreePlan.GroundKeys(planet))
            {
                var block = Game.Content.GetBlock(key);
                if (block != null)
                {
                    ground.Add(block.NumericId.Value);
                }
            }

            if (density <= 0.0 || ground.Count == 0)
            {
                return;
            }

            bool mushrooms = FarTreePlan.IsMushroomWorld(planet);
            var crownBlock = Game.Content.GetBlock(mushrooms ? "mushroom_cap" : "tree_leaves");
            var stemBlock = Game.Content.GetBlock(mushrooms ? "mushroom_stem" : "wood_log");
            Color crown = crownBlock == null ? _floraWash : mushrooms ? BlockColor(crownBlock.NumericId.Value) : LeafColor(crownBlock.NumericId.Value);
            Color trunk = stemBlock != null ? BlockColor(stemBlock.NumericId.Value) * 0.8f : new Color(0.3f, 0.22f, 0.16f);
            _trees = new FarTreePlan(density, ground, Pack(crown), Pack(trunk), unchecked((int)Game.WorldSeed), mushrooms, inWoods: !mushrooms && !_evenTrees);
        }

        /// <summary>The leaf tile recoloured as the block shader does it (FloraAccent.hlsl: the tile's brightness × the world's leaf
        /// colour × 1.6, in linear light), a little darker for the gaps between the leaves. Returned in sRGB like every
        /// far colour; the shader turns it linear again.</summary>
        private Color LeafColor(ushort leaves)
        {
            float lum = Game.Atlas != null ? ShaderColor.Srgb(Game.Atlas.AverageColor(leaves)).grayscale : 0.2f;
            Color lit = ShaderColor.Srgb(_floraWash) * (lum * 1.6f * 0.88f);
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? lit.gamma : lit;
        }

        private static uint Pack(Color c)
        {
            var c32 = (Color32)new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 0f);
            return (uint)(c32.b << 16 | c32.g << 8 | c32.r);
        }

        private void Subscribe()
        {
            if (_subscribed || Game?.Network == null)
            {
                return;
            }

            Game.Network.FarTerrainWorldInfoReceived += OnWorldInfo;
            Game.Network.FarTerrainTileReceived += OnTile;
            _subscribed = true;
        }

        private void OnTile(FarTerrainTile tile)
        {
            if (_info != null && (tile.WorldId == 0 || tile.WorldId == _info.WorldId))
            {
                _overlay.Apply(tile);
            }
        }

        private void Update()
        {
            Subscribe();
            if (_mapWait.Waiting != null && Game != null && _mapWait.ShouldRetry(PlanetMapFetcher.For(Game.Content)))
            {
                ApplyInfo();
            }

            bool show = ActiveRange > 0 && _source != null && Game != null && !Game.SpaceViewActive;
            if (_root != null && _root.gameObject.activeSelf != Drawn(show))
            {
                _root.gameObject.SetActive(Drawn(show));
            }

            Shader.SetGlobalVector(MaskParamsId, Vector4.zero); // off unless refreshed below
            // Where the streamed chunks end the far sea begins; there both waters mirror by the same strength.
            float ring = show ? Game.StreamViewDistanceChunks * WorldConstants.ChunkSize : 0f;
            Shader.SetGlobalVector(LookSeaId, new Vector4(_seaLook.x, _seaLook.y, ring, _seaLook.w));
            if (!show)
            {
                ForgetRange();
                return;
            }

            FollowPreset();
            var p = Game.PlayerPosition;
            // y = where the streamed chunks end: from there on the far shader lets the air thicken.
            Shader.SetGlobalVector(CenterId, new Vector4(p.x, ring, p.z, ActiveRange));
            Shader.SetGlobalFloat(FarAirId, FarHaze.EdgeAir(Game.Environment?.AtmosphereDensity ?? 0.4f) * FarAirShare);
            EnsureFarClip();
            Plan(p);
            MarkChangedTiles();
            RefreshMask(p);
            RequestTiles(p);
            Build(p);
        }

        private void EnsureFarClip()
        {
            if (Camera == null)
            {
                return;
            }

            if (_originalFarClip < 0f)
            {
                _originalFarClip = Camera.farClipPlane;
            }

            float needed = ActiveRange * 1.25f + 128f;
            if (Camera.farClipPlane < needed)
            {
                Camera.farClipPlane = needed;
            }
        }

        private void Plan(Vector3 p)
        {
            float dx = p.x - _plannedAt.x, dz = p.z - _plannedAt.z;
            if (_plannedRange == ActiveRange && dx * dx + dz * dz < PlanMoveBlocks * PlanMoveBlocks)
            {
                return;
            }

            _plannedAt = p;
            _plannedRange = ActiveRange;
            _desired = FarTerrainLayout.Desired(p.x, p.z, ActiveRange);
            _desiredSet.Clear();
            foreach (var k in _desired)
            {
                _desiredSet.Add(k);
            }

            _dropScratch.Clear();
            foreach (var k in _patches.Keys)
            {
                if (!_desiredSet.Contains(k))
                {
                    _dropScratch.Add(k);
                }
            }

            foreach (var k in _dropScratch)
            {
                DestroyPatch(_patches[k]);
                _patches.Remove(k);
            }
        }

        /// <summary>Tiles whose builds changed mark the patches over them for a rebuild (the old mesh stays until then).</summary>
        private void MarkChangedTiles()
        {
            var changed = _overlay.DrainChanged();
            if (changed.Count == 0 || _source == null)
            {
                return;
            }

            var set = new HashSet<(int, int)>(changed);
            foreach (var kv in _patches)
            {
                if (kv.Value.Dirty)
                {
                    continue;
                }

                int size = FarTerrainLayout.PatchSize(kv.Key.Level);
                for (int x = kv.Key.OriginX; x < kv.Key.OriginX + size && !kv.Value.Dirty; x += FarTerrainTile.TileBlocks)
                    for (int z = kv.Key.OriginZ; z < kv.Key.OriginZ + size; z += FarTerrainTile.TileBlocks)
                    {
                        var c = WorldConstants.CanonicalBlock(new Shared.Geometry.Vector3i(x, 0, z), _source.Circumference);
                        if (set.Contains((c.X >> 6, c.Z >> 6)))
                        {
                            kv.Value.Dirty = true;
                            break;
                        }
                    }
            }
        }

        private void RequestTiles(Vector3 p)
        {
            _requestTimer -= Time.deltaTime;
            if (_requestTimer > 0f || Game.Network == null)
            {
                return;
            }

            _requestTimer = TileRequestSeconds;
            var pairs = _overlay.NextRequest(p.x, p.z, ActiveRange, FarTerrainTile.MaxTilesPerRequest / 2, Time.unscaledTimeAsDouble);
            if (pairs.Length > 0)
            {
                Game.Network.SendFarTerrainTileRequest(pairs);
            }
        }

        /// <summary>Marks every chunk column where a real chunk holding the surface is drawn.</summary>
        private void RefreshMask(Vector3 p)
        {
            _maskTimer -= Time.deltaTime;
            int originCx = Mathf.FloorToInt(p.x / WorldConstants.ChunkSize) - MaskSize / 2;
            int originCz = Mathf.FloorToInt(p.z / WorldConstants.ChunkSize) - MaskSize / 2;
            Shader.SetGlobalVector(MaskParamsId, new Vector4(originCx * WorldConstants.ChunkSize, originCz * WorldConstants.ChunkSize,
                1f / (MaskSize * WorldConstants.ChunkSize), 1f));
            if (_maskTimer > 0f && _maskOriginCx == originCx && _maskOriginCz == originCz)
            {
                return;
            }

            _maskTimer = MaskRefreshSeconds;
            _maskOriginCx = originCx;
            _maskOriginCz = originCz;
            System.Array.Clear(_maskBytes, 0, _maskBytes.Length);
            var src = _maskSource;
            Game.ForEachDrawnChunk((sceneX, sceneZ, y) =>
            {
                int cx = Mathf.FloorToInt(sceneX / WorldConstants.ChunkSize) - originCx;
                int cz = Mathf.FloorToInt(sceneZ / WorldConstants.ChunkSize) - originCz;
                if ((uint)cx >= MaskSize || (uint)cz >= MaskSize || src == null)
                {
                    return;
                }

                // The column counts as covered when this chunk holds its visible surface (terrain or sea top)…
                int surface = ColumnSurface(src, Mathf.FloorToInt(sceneX) + 8, Mathf.FloorToInt(sceneZ) + 8);
                bool holdsSurface = surface >= y && surface < y + WorldConstants.ChunkSize;

                // …or when it is one of the columns right around the player (#1991). That surface comes from the
                // sampler, which knows the terrain the seed makes — not the levelled landing pad or the stamped
                // settlement standing on it. Where the two disagree the column stayed unmasked and the far patch
                // was drawn over ground the player is standing on. Near the player a drawn chunk is proof enough
                // that the real world is there; far away the surface test keeps deep cave chunks from punching
                // holes in the horizon.
                // (The mask window is centred on the player, so "near" is a box around its centre — which also
                // keeps the test honest across the longitude wrap.)
                const int centre = MaskSize / 2;
                bool nearPlayer = Mathf.Abs(cx - centre) <= NearCoverChunks && Mathf.Abs(cz - centre) <= NearCoverChunks;
                if (holdsSurface || nearPlayer)
                {
                    _maskBytes[cz * MaskSize + cx] = 255;
                }
            });
            _mask.SetPixelData(_maskBytes, 0);
            _mask.Apply(false);
        }

        private int _maskOriginCx = int.MinValue;
        private int _maskOriginCz = int.MinValue;

        // #4052: the mask is rebuilt four times a second from every drawn chunk, and each asked the generator for its
        // column's surface again — about 1200 samples per rebuild at view distance 8, on the main thread (the browser's
        // only one). The surface of a column never changes within a world, so it is asked once and remembered.
        private const int MaxColumnSurfaces = 16384;
        private readonly Dictionary<long, int> _columnSurface = new Dictionary<long, int>();
        private FarTerrainSource _columnSurfaceSource;

        /// <summary>The Y of the surface block of the column at a scene position (the terrain's or the sea's top), as
        /// <paramref name="src"/> samples it; remembered per column until the world's source changes.</summary>
        private int ColumnSurface(FarTerrainSource src, int x, int z)
        {
            if (!ReferenceEquals(src, _columnSurfaceSource) || _columnSurface.Count >= MaxColumnSurfaces)
            {
                _columnSurface.Clear();
                _columnSurfaceSource = src;
            }

            long key = ((long)x << 32) | (uint)z;
            if (!_columnSurface.TryGetValue(key, out int surface))
            {
                surface = src.Sample(x, z, detail: false).Top - 1;
                _columnSurface[key] = surface;
            }

            return surface;
        }

        private void Build(Vector3 p)
        {
            _budget.Restart();
            if (Inline)
            {
                while (_budget.Elapsed.TotalMilliseconds < BudgetMs)
                {
                    if (_inlineJob == null)
                    {
                        _inlineJob = NextBuilder(_source);
                        if (_inlineJob == null)
                        {
                            break;
                        }
                    }

                    _inlineJob.SamplePoint();
                    if (_inlineJob.Sampled)
                    {
                        var job = _inlineJob;
                        _inlineJob = null;
                        Finish(job);
                    }
                }

                return;
            }

            CollectWorkerBuilds();
            for (int slot = 0; slot < _workerJob.Length; slot++)
            {
                lock (_lock)
                {
                    if (_workerJob[slot] != null || _workerDone[slot] != null)
                    {
                        continue; // sampling, or its result waits for a frame with budget left
                    }
                }

                var next = NextBuilder(_workerSources[slot]);
                if (next == null)
                {
                    break; // nothing left to build
                }

                _inFlight.Add(next.Key);
                lock (_lock)
                {
                    _workerJob[slot] = next;
                    Monitor.PulseAll(_lock);
                }
            }
        }

        /// <summary>Takes the workers' finished builders and turns them into meshes — the first always, further ones while
        /// the frame budget lasts; the rest wait in their slots for the next frame. A patch built in steps takes two frames of
        /// its own (<see cref="_upload"/>).</summary>
        private void CollectWorkerBuilds()
        {
            if (_upload.Geometry != null)
            {
                if (_patches.TryGetValue(_upload.Key, out var waiting) && waiting == _upload.Patch)
                {
                    SetMesh(waiting, _upload.Geometry, _upload.Key); // not dropped meanwhile
                }

                _upload = default;
                return;
            }

            bool first = true;
            for (int slot = 0; slot < _workerDone.Length; slot++)
            {
                FarPatchBuilder done;
                lock (_lock)
                {
                    done = _workerDone[slot];
                    if (done == null || (!first && _budget.Elapsed.TotalMilliseconds >= BudgetMs))
                    {
                        continue;
                    }

                    _workerDone[slot] = null;
                }

                first = false;
                _inFlight.Remove(done.Key);
                Finish(done);
                if (_upload.Geometry != null)
                {
                    return; // one stepped patch at a time
                }
            }
        }

        /// <summary>The nearest desired patch that is missing or dirty and that no worker holds, to be sampled from
        /// <paramref name="source"/>.</summary>
        private FarPatchBuilder NextBuilder(FarTerrainSource source)
        {
            if (source == null)
            {
                return null;
            }

            foreach (var key in _desired)
            {
                if (_inFlight.Contains(key))
                {
                    continue;
                }

                if (!_patches.TryGetValue(key, out var patch) || patch.Dirty)
                {
                    if (patch == null && _patches.Count + _inFlight.Count >= MaxPatches)
                    {
                        return null;
                    }

                    return new FarPatchBuilder(key, ActiveRange, source, _epoch, _trees);
                }
            }

            return null;
        }

        private void WorkerLoop(int slot)
        {
            while (true)
            {
                FarPatchBuilder job;
                lock (_lock)
                {
                    while (!_stopping && _workerJob[slot] == null)
                    {
                        Monitor.Wait(_lock);
                    }

                    if (_stopping)
                    {
                        return;
                    }

                    job = _workerJob[slot];
                }

                try
                {
                    while (!job.Sampled)
                    {
                        job.SamplePoint();
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[FarTerrain] Sampling {job.Key} failed: {e.Message}");
                }

                lock (_lock)
                {
                    if (_workerJob[slot] == job)
                    {
                        _workerJob[slot] = null;
                        _workerDone[slot] = job;
                    }
                }
            }
        }

        private void Finish(FarPatchBuilder job)
        {
            if (job.Epoch != _epoch || !_desiredSet.Contains(job.Key) || job.Range != ActiveRange || !job.Sampled)
            {
                return; // the world, the range or the player moved on
            }

            var geo = job.BuildGeometry(_overlay, ColorOf, _trees, stepped: _rich);
            if (!_patches.TryGetValue(job.Key, out var patch))
            {
                var go = new GameObject($"Far {job.Key}");
                go.transform.SetParent(_root, false);
                patch = new Patch { Go = go, Filter = go.AddComponent<MeshFilter>(), Renderer = go.AddComponent<MeshRenderer>() };
                patch.Renderer.sharedMaterial = _material;
                patch.Renderer.shadowCastingMode = ShadowCastingMode.Off;
                patch.Renderer.receiveShadows = false;
                patch.Renderer.lightProbeUsage = LightProbeUsage.Off;
                patch.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _patches[job.Key] = patch;
            }

            patch.Go.transform.position = new Vector3(job.Key.OriginX, 0f, job.Key.OriginZ);
            patch.Dirty = false; // an edit that arrives before the upload marks it again
            if (Inline || !geo.Stepped)
            {
                SetMesh(patch, geo, job.Key);
            }
            else
            {
                _upload = (patch, geo, job.Key);
            }
        }

        /// <summary>A finished stepped patch waiting for its upload: it has many vertices, so building and uploading get a frame each.
        /// A smooth one is small and goes up at once.</summary>
        private (Patch Patch, FarPatchGeometry Geometry, FarPatchKey Key) _upload;

        private static void SetMesh(Patch patch, FarPatchGeometry geo, FarPatchKey key)
        {
            var stale = patch.Filter.sharedMesh;
            patch.Filter.sharedMesh = ToMesh(geo, key);
            if (stale != null)
            {
                Destroy(stale);
            }
        }

        private static Mesh ToMesh(FarPatchGeometry geo, FarPatchKey key)
        {
            int n = geo.VertexCount;
            var positions = new Vector3[n];
            var normals = new Vector3[n];
            var colors = new Color32[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                positions[i] = new Vector3(geo.Positions[i * 3], geo.Positions[i * 3 + 1], geo.Positions[i * 3 + 2]);
                normals[i] = new Vector3(geo.Normals[i * 3], geo.Normals[i * 3 + 1], geo.Normals[i * 3 + 2]);
                uint c = geo.Colors[i];
                colors[i] = new Color32((byte)(c & 0xFF), (byte)((c >> 8) & 0xFF), (byte)((c >> 16) & 0xFF), (byte)((c >> 24) & 0xFF));
                // #3958: the floating slabs after the height field carry their own discard radius (no doubled islands in
                // the levels' overlap ring). They and the caps on their stems stand free: half a block more on the (whole) radius
                // tells the shader, which lets them come in as a whole at the end of the view (FarEdge).
                // y = 1 on trees: their leaves turn with the season.
                bool tree = i >= geo.TreeVertexStart;
                uv[i] = new Vector2(i < geo.GridVertexCount ? geo.InnerRadius : tree ? geo.FloatInnerRadius : geo.FloatInnerRadius + 0.5f, tree ? 1f : 0f);
            }

            var mesh = new Mesh { name = $"Far {key}", indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(geo.Indices, 0, calculateBounds: false);
            int size = FarTerrainLayout.PatchSize(key.Level);
            float minY = geo.MinY, maxY = Mathf.Max(geo.MaxY, geo.MinY + 1f), wide = size + (2f * geo.Overhang);
            mesh.bounds = new Bounds(new Vector3(size * 0.5f, (minY + maxY) * 0.5f, size * 0.5f), new Vector3(wide, maxY - minY, wide));
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>Vertex colour of a column: the build's block where one stands taller, otherwise the surface block with
        /// the world's vegetation wash, or the sea.</summary>
        private uint ColorOf(FarSample sample, bool edited, FarEditTop edit)
        {
            Color c;
            if (edited)
            {
                c = BlockColor(edit.Block);
                if (edit.Tint != 0)
                {
                    var tint = new Color(((edit.Tint >> 16) & 0xFF) / 255f, ((edit.Tint >> 8) & 0xFF) / 255f, (edit.Tint & 0xFF) / 255f);
                    c = Color.Lerp(c, tint, 0.7f);
                }
            }
            else
            {
                switch (sample.Surface)
                {
                    case FarSurface.Water:
                        c = new Color(0.16f, 0.34f, 0.55f);
                        break;
                    case FarSurface.Lava:
                        c = new Color(1.4f, 0.45f, 0.12f); // HDR-ish: the shader lets lava glow through the haze a little
                        break;
                    case FarSurface.Gas:
                        c = new Color(0.78f, 0.58f, 0.42f); // #2112: the amber cloud tops of the gas sea
                        break;
                    default:
                        if (sample.Block != 0 && sample.Block == _iceBlock && FxKit.Preset >= QualityPreset.Medium)
                        {
                            // Ice as the blocks show it (BlockAtlas: BbtsIceLake, BbtsIceHill): the frozen sea dark and clear, ice on land snowed over.
                            c = sample.Top == _source.SeaLevel + 1 ? new Color(0.40f, 0.49f, 0.58f) : new Color(0.85f, 0.88f, 0.90f);
                            break;
                        }

                        c = BlockColor(sample.Block);
                        if (_floraWeight > 0.01f)
                        {
                            c = Color.Lerp(c, _floraWash * 0.9f, _floraWeight);
                        }

                        break;
                }
            }

            // The vertex alpha flags the surface for the shader: 1 = lava (glows through the haze), 0.5 = the sea
            // (#2415: recoloured on the GPU from the world's water tint / rainbow globals, like the near water), 0 = land.
            float flag = edited ? 0f : sample.Surface == FarSurface.Lava ? 1f : sample.Surface == FarSurface.Water ? 0.5f : 0f;
            var c32 = (Color32)new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), flag);
            return (uint)(c32.a << 24 | c32.b << 16 | c32.g << 8 | c32.r);
        }

        /// <summary>The world Y of the sea surface (the far mesh's sea plane), or a very low value when the world has no
        /// sea or its info has not arrived yet. <see cref="Sky"/> publishes it as <c>_Sc_SeaLevel</c> so wet ground and
        /// snow caps stay off the seabed (#2414).</summary>
        public float SeaSurfaceY => _source != null && _source.SeaLevel != int.MinValue ? _source.SeaLevel + 1f : -1e9f;

        private Color BlockColor(ushort id)
        {
            if (!_blockColors.TryGetValue(id, out var c))
            {
                c = Game?.Atlas != null && id != 0 ? Game.Atlas.AverageColor(id) : new Color(0.45f, 0.44f, 0.42f);
                _blockColors[id] = c;
            }

            return c;
        }

        private void ClearPatches()
        {
            foreach (var patch in _patches.Values)
            {
                DestroyPatch(patch);
            }

            _patches.Clear();
            _desired.Clear();
            _desiredSet.Clear();
            _upload = default;
        }

        private static void DestroyPatch(Patch patch)
        {
            if (patch?.Filter != null && patch.Filter.sharedMesh != null)
            {
                Destroy(patch.Filter.sharedMesh);
            }

            if (patch?.Go != null)
            {
                Destroy(patch.Go);
            }
        }

        private static void ForgetRange()
        {
            Shader.SetGlobalVector(CenterId, Vector4.zero); // no range: a landmark then ends at its own distance (FarEnd in FarTerrain.shader)
            Shader.SetGlobalFloat(FarAirId, 0f);
        }

        private void OnDestroy()
        {
            lock (_lock)
            {
                _stopping = true;
                Monitor.PulseAll(_lock);
            }

            HighDetails.Changed -= ApplyInfo;
            if (_subscribed && Game?.Network != null)
            {
                Game.Network.FarTerrainWorldInfoReceived -= OnWorldInfo;
                Game.Network.FarTerrainTileReceived -= OnTile;
            }

            ClearPatches();
            if (_material != null)
            {
                Destroy(_material);
            }

            if (_mask != null)
            {
                Destroy(_mask);
            }

            Shader.SetGlobalVector(MaskParamsId, Vector4.zero);
            Shader.SetGlobalVector(LookSeaId, Vector4.zero);
            ForgetRange();
            if (Camera != null && _originalFarClip > 0f)
            {
                Camera.farClipPlane = _originalFarClip;
            }
        }
    }
}
