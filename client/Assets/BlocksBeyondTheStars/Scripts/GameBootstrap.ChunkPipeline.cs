// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Minecraft-inspired chunk-pipeline package (#1815): time budgets on the browser's single thread (#1819),
    /// the build order by view and travel (#1818), chunk visibility culling (#1823) and the hooks the far terrain and
    /// its haze read (#1820/#1822). Kept apart from the (very long) GameBootstrap body so the package reads as one piece.
    /// </summary>
    public sealed partial class GameBootstrap
    {
        // ---------------------------------------------------------------- #1819 budgets

        /// <summary>Whether chunk builds and collider cooks run inline on this thread (the browser build).</summary>
        private static bool InlineChunkWork => Application.platform == RuntimePlatform.WebGLPlayer;

        /// <summary>#1819: milliseconds per frame the browser spends on inline chunk builds (at least one build runs).</summary>
        private static float InlineBuildBudgetMs => BrowserDevice.IsMobileBrowser ? 2f : 4f;

        /// <summary>#1819: milliseconds per frame the browser spends on synchronous collider cooks, separately.</summary>
        private static float InlineCookBudgetMs => BrowserDevice.IsMobileBrowser ? 2f : 3f;

        /// <summary>#1819: upper bound on chunk builds dispatched in one frame when a time budget decides (browser).</summary>
        private const int InlineBuildCap = 12;

        private readonly System.Diagnostics.Stopwatch _frameWork = new System.Diagnostics.Stopwatch();

        /// <summary>#1819: browser cooks waiting for their frame budget, by chunk (value = the bake generation).</summary>
        private readonly Dictionary<ChunkCoord, (Mesh Collider, int Gen)> _syncCooks = new Dictionary<ChunkCoord, (Mesh, int)>();
        private readonly List<ChunkCoord> _syncCookScratch = new List<ChunkCoord>();

        /// <summary>#1819: parks a browser collider cook for <see cref="DrainSyncCooks"/> (replacing an older pending one).</summary>
        private void EnqueueSyncCook(ChunkCoord coord, Mesh collider, int bakeGen)
        {
            if (_syncCooks.TryGetValue(coord, out var old) && old.Collider != null && old.Collider != collider)
            {
                Destroy(old.Collider);
            }

            _syncCooks[coord] = (collider, bakeGen);
        }

        /// <summary>#1819: cooks parked browser colliders nearest first within the frame's cook budget. The chunk under
        /// the player always cooks, so the footing is never held back by the budget.</summary>
        private void DrainSyncCooks()
        {
            if (_syncCooks.Count == 0)
            {
                return;
            }

            _syncCookScratch.Clear();
            _syncCookScratch.AddRange(_syncCooks.Keys);
            var pp = PlayerPosition;
            _syncCookScratch.Sort((a, b) => ChunkDistSqToPlayer(a, pp).CompareTo(ChunkDistSqToPlayer(b, pp)));
            _frameWork.Restart();
            float budget = InlineCookBudgetMs;
            for (int i = 0; i < _syncCookScratch.Count; i++)
            {
                var coord = _syncCookScratch[i];
                bool footing = ChunkDistSqToPlayer(coord, pp) <= 24f * 24f;
                if (i > 0 && !footing && _frameWork.Elapsed.TotalMilliseconds >= budget)
                {
                    break;
                }

                var (collider, gen) = _syncCooks[coord];
                _syncCooks.Remove(coord);
                bool current = _colliderGen.TryGetValue(coord, out var wanted) && wanted == gen
                    && _chunkObjects.TryGetValue(coord, out var view) && view?.Collider != null;
                if (!current)
                {
                    Destroy(collider); // superseded while it waited
                    continue;
                }

                var mcol = _chunkObjects[coord].Collider;
                var previous = mcol.sharedMesh;
                mcol.sharedMesh = collider; // cooks on the spot
                _colliderAppliedGen[coord] = gen;
                if (previous != null && previous != collider)
                {
                    Destroy(previous);
                }
            }
        }

        /// <summary>#4045: PerfProbe's switch back to the rule before it (four dispatches and eight uploads a frame, whatever
        /// the machine), so the two rules can be compared in one build (<c>-perfFeature meshbudget=frame</c>).</summary>
        public static bool LegacyMeshBudget;

        /// <summary>#4045: PerfProbe's switch (<c>-perfFeature loadbudget=off</c>): the loading veil gets the budgets of play.</summary>
        public static bool LoadingBudgetOff;

        /// <summary>#4045: true while the loading veil hides the world (<see cref="WorldReady"/> is false): nobody sees a
        /// frame then, so the chunk pipeline takes the wide budgets and the veil lifts sooner.</summary>
        private bool ChunkLoadingBudget => !WorldReady && !LoadingBudgetOff;

        /// <summary>#4045: whether uploading another finished build this frame fits the frame's upload budget.</summary>
        private bool UploadBudgetLeft(int uploads, double budgetMs)
        {
            if (InlineChunkWork)
            {
                return true; // the browser built these inline, within its own budget (#1819)
            }

            return LegacyMeshBudget
                ? uploads < ChunkBuildBudget.LegacyUploadsPerFrame
                : ChunkBuildBudget.MayUpload(uploads, _frameWork.Elapsed.TotalMilliseconds, budgetMs);
        }

        /// <summary>#1819/#4045: whether dispatching another build this frame fits the budget.</summary>
        private bool BuildBudgetLeft(int built)
        {
            if (!InlineChunkWork)
            {
                // Worker threads: the builds in flight are capped by the machine's cores, the main thread's copies by time.
                bool loading = ChunkLoadingBudget;
                return LegacyMeshBudget
                    ? built < ChunkBuildBudget.LegacyDispatchesPerFrame
                    : ChunkBuildBudget.MayDispatch(BuildsInFlight, loading ? BuildsInFlightLoadingLimit : BuildsInFlightLimit, built,
                        _frameWork.Elapsed.TotalMilliseconds, ChunkBuildBudget.DispatchBudgetMs(loading));
            }

            return built == 0 || (built < InlineBuildCap && _frameWork.Elapsed.TotalMilliseconds < InlineBuildBudgetMs);
        }

        // ---------------------------------------------------------------- #1818 build order

        private Camera _viewCamera;
        private Vector3 _lastMotionSample;
        private float _motionSampleAge = -1f;
        private Vector2 _horizontalVelocity;

        /// <summary>#1818: seconds of the player's current horizontal velocity the build order looks ahead.</summary>
        private const float BuildLookAheadSeconds = 1.25f;

        /// <summary>#1818: samples the player's horizontal velocity (smoothed, reset on teleport-sized jumps).</summary>
        private void SampleMotion()
        {
            var p = PlayerPosition;
            if (_motionSampleAge < 0f)
            {
                _lastMotionSample = p;
                _motionSampleAge = 0f;
                return;
            }

            _motionSampleAge += Time.deltaTime;
            if (_motionSampleAge < 0.1f)
            {
                return;
            }

            var d = new Vector2(p.x - _lastMotionSample.x, p.z - _lastMotionSample.z);
            var v = d.sqrMagnitude > 96f * 96f ? Vector2.zero : d / _motionSampleAge;
            _horizontalVelocity = Vector2.Lerp(_horizontalVelocity, Vector2.ClampMagnitude(v, 120f), 0.5f);
            _lastMotionSample = p;
            _motionSampleAge = 0f;
        }

        /// <summary>#1818: the build-order key of a chunk (lower = sooner).</summary>
        private float BuildOrderKey(ChunkCoord coord, Vector3 player)
        {
            var o = WorldConstants.ChunkOrigin(coord);
            const float half = WorldConstants.ChunkSize * 0.5f;
            float dx = SceneX(o.X) + half - player.x;
            float dy = o.Y + half - player.y;
            float dz = SceneZ(o.Z) + half - player.z;
            if (dy < 0f && World.Measure.MapOnly(Time.timeAsDouble))
            {
                dy = 0f; // #4791: the ground under a high ship is as near as its column
            }

            if (_viewCamera == null)
            {
                _viewCamera = Camera.main;
            }

            Vector3 fwd = _viewCamera != null ? _viewCamera.transform.forward : Vector3.zero;
            var flat = new Vector2(fwd.x, fwd.z);
            if (flat.sqrMagnitude > 1e-4f)
            {
                flat.Normalize();
            }

            var ahead = _horizontalVelocity * BuildLookAheadSeconds;
            return ChunkBuildPriority.Key(dx, dy, dz, flat.x, flat.y, ahead.x, ahead.y);
        }

        // ---------------------------------------------------------------- #1823 visibility culling

        /// <summary>#1823: face connectivity per meshed chunk (canonical coordinates).</summary>
        private readonly Dictionary<ChunkCoord, ushort> _connectivity = new Dictionary<ChunkCoord, ushort>();
        private readonly HashSet<ChunkCoord> _walkVisible = new HashSet<ChunkCoord>();
        private readonly List<ChunkCoord> _walkScratch = new List<ChunkCoord>();
        private bool _visibilityDirty = true;
        private ChunkCoord _visibilityCameraChunk = new ChunkCoord(int.MinValue, 0, 0);
        private bool _visibilityWasOpenSky;
        private float _visibilityAge;

        /// <summary>#1823: whether visibility culling currently hides chunks (off under the open sky).</summary>
        public bool VisibilityCullingActive { get; private set; }

        /// <summary>#1823: chunks the last walk hid (diagnostics).</summary>
        public int ChunksHiddenByVisibility { get; private set; }

        private void RecordConnectivity(ChunkCoord coord, ushort connectivity)
        {
            var key = WorldConstants.CanonicalChunk(coord, Circumference);
            if (!_connectivity.TryGetValue(key, out var old) || old != connectivity)
            {
                _connectivity[key] = connectivity;
                _visibilityDirty = true;
            }
        }

        private void ForgetConnectivity(ChunkCoord coord)
        {
            if (_connectivity.Remove(WorldConstants.CanonicalChunk(coord, Circumference)))
            {
                _visibilityDirty = true;
            }
        }

        /// <summary>#1823: re-walks visibility when the camera enters another chunk, the sky exposure flips, or chunk
        /// connectivity changed (at most 5× a second), then applies it to the chunk renderers.</summary>
        private void UpdateVisibility()
        {
            _visibilityAge += Time.deltaTime;
            if (_viewCamera == null)
            {
                _viewCamera = Camera.main;
            }

            Vector3 camPos = _viewCamera != null ? _viewCamera.transform.position : PlayerPosition;
            var camChunk = new ChunkCoord(Mathf.FloorToInt(camPos.x / WorldConstants.ChunkSize),
                Mathf.FloorToInt(camPos.y / WorldConstants.ChunkSize), Mathf.FloorToInt(camPos.z / WorldConstants.ChunkSize));
            bool openSky = ExposedToSky || SpaceViewActive;
            bool changed = camChunk != _visibilityCameraChunk || openSky != _visibilityWasOpenSky;
            if (!changed && !(_visibilityDirty && _visibilityAge >= 0.2f))
            {
                return;
            }

            _visibilityCameraChunk = camChunk;
            _visibilityWasOpenSky = openSky;
            _visibilityDirty = false;
            _visibilityAge = 0f;
            _walkVisible.Clear();

            // Under the open sky the walk would cull little and risks hiding a distant ridge whose streamed bands do not
            // touch; underground and indoors is where it pays. Off → every chunk counts as visible.
            VisibilityCullingActive = !openSky;
            if (VisibilityCullingActive)
            {
                // The far columns stream only a band around their surface (server vertical LOD), so the walk needs to know,
                // per column, where the loaded band ends: unloaded chunks ABOVE it are open air the walk passes through
                // (a distant ridge is reached over the top), unloaded chunks below it are rock (the walk stops).
                _columnBands.Clear();
                int minY = camChunk.Y, maxY = camChunk.Y;
                foreach (var key in World.Chunks.Keys)
                {
                    var col = (key.X, key.Z);
                    if (_columnBands.TryGetValue(col, out var band))
                    {
                        _columnBands[col] = (Mathf.Min(band.Min, key.Y), Mathf.Max(band.Max, key.Y));
                    }
                    else
                    {
                        _columnBands[col] = (key.Y, key.Y);
                    }

                    minY = Mathf.Min(minY, key.Y);
                    maxY = Mathf.Max(maxY, key.Y);
                }

                // The walk runs in the camera's scene space; chunk keys are canonical. SceneX/Z map a canonical origin
                // to the copy nearest the player, so a raw coordinate is looked up by canonicalising it.
                int circ = Circumference;
                _walkScratch.Clear();
                ChunkVisibility.Walk(camChunk, raw =>
                {
                    var key = WorldConstants.CanonicalChunk(raw, circ);
                    if (_connectivity.TryGetValue(key, out var conn))
                    {
                        return conn;
                    }

                    if (World.TryGetChunk(key, out _))
                    {
                        return ChunkVisibility.AllConnected; // loaded, not meshed yet — never hide what we cannot judge
                    }

                    return _columnBands.TryGetValue((key.X, key.Z), out var b) && key.Y > b.Max
                        ? ChunkVisibility.Passable
                        : ChunkVisibility.Blocked;
                }, 24, minY, maxY + 1, _walkScratch);
                foreach (var raw in _walkScratch)
                {
                    _walkVisible.Add(WorldConstants.CanonicalChunk(raw, circ));
                }
            }

            ApplyChunkRendererStates();
        }

        /// <summary>#1823: lowest / highest loaded chunk Y per canonical column, rebuilt per walk.</summary>
        private readonly Dictionary<(int X, int Z), (int Min, int Max)> _columnBands = new Dictionary<(int, int), (int, int)>();

        /// <summary>#1823: whether the visibility walk lets a chunk be drawn.</summary>
        private bool VisibleByWalk(ChunkCoord canonical) => !VisibilityCullingActive || _walkVisible.Contains(canonical);

        /// <summary>URP's current shadow distance (0 when shadows are off).</summary>
        private static float CurrentShadowDistance()
            => GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp ? urp.shadowDistance : 0f;

        /// <summary>Sets every chunk renderer from the distance cull (RepositionChunks keeps
        /// <c>ChunkView.DistanceVisible</c>) and the visibility walk. A hidden chunk inside the shadow distance keeps
        /// casting (shadows only), so a hill behind the view still shades the ground in front of it.</summary>
        private void ApplyChunkRendererStates()
        {
            float shadowSq = CurrentShadowDistance();
            shadowSq *= shadowSq;
            var pp = PlayerPosition;
            int hidden = 0;
            foreach (var kv in _chunkObjects)
            {
                if (kv.Value?.Renderer != null && !ApplyRendererState(kv.Key, kv.Value, ChunkKeepDistSq(kv.Key, pp), shadowSq))
                {
                    hidden++;
                }
            }

            ChunksHiddenByVisibility = hidden;
        }

        /// <summary>Applies the distance cull + the visibility walk to one chunk renderer; returns false when the walk
        /// hid a chunk the distance cull would have drawn.</summary>
        private bool ApplyRendererState(ChunkCoord coord, ChunkView view, float distSq, float shadowSq)
        {
            bool walk = VisibleByWalk(WorldConstants.CanonicalChunk(coord, Circumference));
            bool shadowsOnly = !walk && view.DistanceVisible && distSq <= shadowSq;
            bool enabled = view.DistanceVisible && (walk || shadowsOnly);
            if (view.RendererEnabled != enabled)
            {
                view.Renderer.enabled = enabled;
                view.RendererEnabled = enabled;
            }

            if (view.ShadowsOnly != shadowsOnly)
            {
                view.Renderer.shadowCastingMode = shadowsOnly ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                view.ShadowsOnly = shadowsOnly;
            }

            return walk || !view.DistanceVisible;
        }

        // ---------------------------------------------------------------- #1820 / #1822 far view hooks

        /// <summary>#1820: the far-view range in blocks the world was built with (0 = off), from settings.</summary>
        public int FarViewBlocks;

        /// <summary>#1822: whether this world's distance haze is on right now (Sky; false on airless bodies and in space).</summary>
        public bool FogActive { get; set; } = true;

        /// <summary>#1820: calls <paramref name="visit"/> for every chunk that is meshed and drawn by distance — the far
        /// terrain hides itself over these columns. Scene-space chunk origin X/Z and the chunk's Y range.</summary>
        public void ForEachDrawnChunk(System.Action<float, float, int> visit)
        {
            foreach (var kv in _chunkObjects)
            {
                var view = kv.Value;
                if (view?.Go == null || !view.DistanceVisible)
                {
                    continue;
                }

                var o = WorldConstants.ChunkOrigin(kv.Key);
                visit(SceneX(o.X), SceneZ(o.Z), o.Y);
            }
        }

        // ---------------------------------------------------------------- edit neighbours + #2951 light reach

        private readonly HashSet<ChunkCoord> _lightReachScratch = new HashSet<ChunkCoord>();

        /// <summary>The chunks besides the edited one that a block change re-meshes: the face neighbour across a chunk
        /// edge, the water-surface reach (#1903) and the light reach (#2951). <paramref name="oldLight"/> and
        /// <paramref name="reachBefore"/> are the cell's light source and <see cref="ClientWorld.LightReachThrough"/>
        /// read before the change was applied.</summary>
        private void MarkEditNeighboursDirty(BlocksBeyondTheStars.Networking.Messages.BlockChanged m, ChunkCoord coord,
            BlockId oldId, int oldLight, int reachBefore)
        {
            // A block on a chunk edge also changes the NEIGHBOUR chunk's face toward it. Re-mesh that
            // neighbour too — otherwise mining a boundary block leaves the adjacent chunk's now-exposed
            // face missing (a hole you can see through), and placing leaves a stale hidden face.
            foreach (var d in _faceDirs)
            {
                var nc = new ChunkCoord(
                    WorldConstants.CanonicalChunkX(WorldConstants.WorldToChunk(m.X + d.X), Circumference),
                    WorldConstants.WorldToChunk(m.Y + d.Y),
                    WorldConstants.CanonicalChunkZ(WorldConstants.WorldToChunk(m.Z + d.Z), Circumference));
                if (!nc.Equals(coord))
                {
                    _dirty.Add(nc);
                }
            }

            MarkBellReachDirty(m.X, m.Y, m.Z, oldId);

            // #1903: a water surface reads its shore up to WaterSurface.MeshReach blocks away, so a flood spreading
            // inland also changes the foam of water in chunks that are not face neighbours of the edited cell. #4707: a bed
            // of water plants carries the water just as far, so an edit in or beside one reaches those chunks too.
            if (Content != null && WaterProbeNow().EditReachesWater(oldId.Value, m.Block, m.X, m.Y, m.Z))
            {
                MarkWaterReachDirty(m.X, m.Y, m.Z, sidesOnly: false);
            }
            else if (Content != null && WaterProbeNow().EditTurnsASide(oldId.Value, m.Block, m.X, m.Y, m.Z))
            {
                MarkWaterReachDirty(m.X, m.Y, m.Z, sidesOnly: true); // #4728: a bank dug away can turn the side above it into a fall
            }

            // #2951: a lamp placed, mined or recoloured, or a cell turned from light-stopping to open (or back) inside a
            // lamp's reach, changes the light that far — also in chunks that are not face neighbours. Water spreading
            // or a plain plant growing changes nothing the flood sees, so it costs no extra builds. A pane of glass set or broken
            // does where windows give light: the lit pane sends its own small flood into the open.
            int beyond = ChunkMesher.WindowReachNow;
            var newId = new BlockId(m.Block);
            if (Content != null && (oldLight != World.LightSourceAt(m.X, m.Y, m.Z)
                || ChunkMesher.StopsBlockLight(Content, oldId) != ChunkMesher.StopsBlockLight(Content, newId)
                || (beyond > 0 && ChunkMesher.IsPane(Content, oldId) != ChunkMesher.IsPane(Content, newId))))
            {
                MarkLightReachDirty(m.X, m.Y, m.Z, System.Math.Max(reachBefore, World.LightReachThrough(m.X, m.Y, m.Z, beyond)));
            }
        }

        /// <summary>#2951: re-meshes at once every already-meshed chunk whose baked light a change of the cell can alter —
        /// <paramref name="stepsLeft"/> (<see cref="ClientWorld.LightReachThrough"/>) steps around it plus the mesher's
        /// sampling margin; the way through a window is in it already. A placed lamp lights the chunk next door right away instead of stopping at the border.</summary>
        private void MarkLightReachDirty(int wx, int wy, int wz, int stepsLeft)
        {
            _lightReachScratch.Clear();
            LightReach.ChunksTouched(wx, wy, wz, stepsLeft, Circumference, _lightReachScratch);
            foreach (var c in _lightReachScratch)
            {
                if (_meshGen.ContainsKey(c))
                {
                    _dirty.Add(c);
                    _deferredDirty.Remove(c);
                }
            }
        }

        /// <summary>#2951: a freshly stored chunk's lamps reach its edge and corner neighbours too, not only the six face
        /// neighbours <see cref="MarkChunkAndNeighborsDirty"/> refreshes — already-meshed ones are parked the same way.</summary>
        private void DeferLitNeighbours(ChunkCoord coord)
        {
            _lightReachScratch.Clear();
            World.ChunksLitFrom(coord, _lightReachScratch, ChunkMesher.WindowReachNow);
            var self = WorldConstants.CanonicalChunk(coord, Circumference);
            float now = Time.time;
            foreach (var n in _lightReachScratch)
            {
                if (!n.Equals(self) && !_dirty.Contains(n) && _meshGen.ContainsKey(n) && !_deferredDirty.ContainsKey(n))
                {
                    _deferredDirty[n] = now;
                }
            }
        }

        /// <summary>#1820: the far terrain view of this world (created by WorldRig).</summary>
        public FarTerrainView FarView;
    }
}
