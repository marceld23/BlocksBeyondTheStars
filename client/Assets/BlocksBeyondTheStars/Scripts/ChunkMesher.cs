// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using Rendering = UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Builds a Unity <see cref="Mesh"/> for a chunk using simple per-face culling: a face
    /// is emitted only when the neighbouring block is air. Good enough for the blocky look;
    /// greedy meshing can replace this later for fewer triangles.
    /// </summary>
    public static partial class ChunkMesher
    {
        private static readonly Vector3i[] Faces =
        {
            new Vector3i(0, 1, 0), new Vector3i(0, -1, 0),
            new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0),
            new Vector3i(0, 0, 1), new Vector3i(0, 0, -1),
        };

        /// <summary>How far (in blocks) a placed light propagates its colour through open/transparent cells.
        /// Used both by the mesher's flood-fill and by callers when gathering nearby light sources.</summary>
        public const int LightRadius = 9;

        /// <summary>How many cells further a lamp's light can come through a window: a lit pane sends a small flood of its own into the
        /// open (<see cref="LightWindows"/>). Callers gather the lights that much further out.</summary>
        public const int WindowReach = 5;

        /// <summary>The same as it counts now: 0 on Low, Potato and in the browser, where windows give no light. There the five cells
        /// would only cost, twice as many chunks built anew for an edit beside a lamp.</summary>
        public static int WindowReachNow => GameLook.WindowLevel > 0f ? WindowReach : 0;

        private const byte LightPane = 3; // in the flood's cache of open and closed cells: a pane of glass

        /// <summary>#2407: how bright a natural emitter (lava, crystal, glowing flora) starts, as a share of a fixture's
        /// level — a crystal is not a lamp. Its light then fades over its own few blocks, not over the fixtures' reach.</summary>
        private const float NaturalEmitterLevel = 0.8f;
        [System.ThreadStatic] private static List<int> _lightReachScratch;

        /// <summary>Self-glow of a cell made with the Glow action (#2036) — the torch/strip-light level, so a glowing
        /// block shines and blooms like a fixture instead of only lighting the faces around it.</summary>
        public const float GlowCellEmission = 0.85f;

        /// <summary>Edge-bevel size (fraction of a block) for plain opaque cubes: exposed CONVEX edges are cut
        /// with a small 45° chamfer so silhouettes + lighting soften and the world reads less blocky. Only
        /// applied where two exposed faces meet (a flat field of ground adds ZERO extra geometry — its side
        /// faces are hidden, so it has no convex edges). Set to 0 to disable the whole bevel pass. Tunable.</summary>
        public const float BevelAmount = 0.06f;

        /// <summary>Whether an opaque cube's face toward <paramref name="neighbour"/> stays visible: air,
        /// see-through blocks, flora, foliage, slim props (torch/lantern/ladder) and cutout cubes (the energy
        /// fence, #3085) never fill their cell, so they can't seal the face behind them. This ONE predicate feeds
        /// the face cull, the bevel's open-edge mask and the AO occluder set — they drifted apart once (#382/#1031 grew the cull, the bevel mask
        /// stayed behind) and the mismatch opened a 6 cm see-through slit along every such edge (#1459).</summary>
        public static bool NeighbourExposesOpaqueFace(GameContent content, BlockId neighbour)
            => TraitsFor(content).ExposesOpaqueFace(neighbour);

        /// <summary>#2379: whether a crown leaf's face toward <paramref name="neighbour"/> stays visible — air, see-through
        /// blocks, and everything that never fills its cell (a fruit, a berry or any other cross-billboard plant, a slim
        /// prop). Another crown cell or an opaque cube seals it, so the crown stays a thin cutout shell.</summary>
        public static bool FoliageFaceOpensTo(GameContent content, BlockId neighbour)
            => TraitsFor(content).OpensFoliageFace(neighbour);

        /// <summary>How far a water SURFACE cell's top face sits below the block top (fraction of a block), so
        /// standing water reads as liquid in a hollow instead of a glass cube flush with the bank (#658). Water
        /// only: lava is opaque, so its neighbours cull their faces against it and a lowered lava top would open
        /// a seam into the bank (and the player stands ON lava's full-height collider).</summary>
        public const float WaterSurfaceInset = 0.15f;

        // Per-build scratch caches, reused across builds instead of freshly allocated each time. Thread-static
        // because desktop geometry builds run on thread-pool workers (each thread runs at most one build at a
        // time, and none of these ever escapes the call), so a Clear() at the point of use is all the isolation
        // needed. On WebGL everything runs on the single main thread — same invariant, one buffer set.
        [System.ThreadStatic] private static bool[] _groveKnownScratch;     // #2856: n²: the column's grove drift is read
        [System.ThreadStatic] private static Vector2[] _groveDriftScratch;  // #2856: n²: (hue shift, brightness factor)
        // #1528: dense per-build scratch for the world-chunk path — the AO occluder probes (OccluderWindow), the skylight column
        // tops and the block-light flood all address a bounded window around the chunk, so a flat array indexed by
        // (coordinate - window origin) replaces a tuple-keyed dictionary (order 10^5 hash lookups per chunk).
        [System.ThreadStatic] private static LightField _lightFieldDense;
        [System.ThreadStatic] private static byte[] _lightOpaqueDense;    // LightField.W³: 0 unknown, 1 open, 2 opaque, 3 a pane of glass
        [System.ThreadStatic] private static Queue<int> _lightQueueDense;
        [System.ThreadStatic] private static List<int> _lightTouchedScratch;

        /// <summary>#1528: the coloured block-light field of one build as a dense window — the flood reaches at
        /// most LightRadius - 1 cells past a source, sources lie within LightRadius of the chunk, so a
        /// (16 + 2·(2·LightRadius - 1) + 2)³ box holds every lit cell. Values stay on the flood's 0..LightRadius
        /// scale; <see cref="At"/> applies the same 1/LightRadius the old normalisation copy did.</summary>
        private sealed class LightField
        {
            public const int W = WorldConstants.ChunkSize + 2 * (2 * LightRadius - 1) + 2;
            public readonly Vector3[] Cells = new Vector3[W * W * W];
            public int Ox, Oy, Oz;

            public int IndexOf(int wx, int wy, int wz)
            {
                int ix = wx - Ox, iy = wy - Oy, iz = wz - Oz;
                return (uint)ix < W && (uint)iy < W && (uint)iz < W ? (iy * W + iz) * W + ix : -1;
            }

            public Vector3 At(int wx, int wy, int wz)
            {
                int i = IndexOf(wx, wy, wz);
                return i >= 0 ? DisplayLight(Cells[i] * (1f / LightRadius)) : Vector3.zero;
            }

            /// <summary>#2881: the box (world cells, inclusive) holding every lit cell of this build.</summary>
            public int LitMinX, LitMinY, LitMinZ, LitMaxX, LitMaxY, LitMaxZ;

            /// <summary>#2881: whether a face looking into this cell can see any light at its corners — they sample at
            /// most one cell off it, so a cell further than that outside the lit box reads dark all round and the face
            /// keeps the flat value without the per-corner probes (a lamp walled into rock lights a whole chunk's field
            /// and nothing else).</summary>
            public bool NearLit(int wx, int wy, int wz)
                => wx >= LitMinX - 1 && wx <= LitMaxX + 1 && wy >= LitMinY - 1 && wy <= LitMaxY + 1
                   && wz >= LitMinZ - 1 && wz <= LitMaxZ + 1;
        }

        /// <summary>sRGB → linear for the 256 byte levels, so <see cref="DisplayLight"/> costs table reads, not three
        /// Math.Pow calls per lit vertex.</summary>
        private static readonly float[] SrgbToLinearTable = BuildSrgbToLinearTable();

        private static float[] BuildSrgbToLinearTable()
        {
            var t = new float[256];
            for (int i = 0; i < t.Length; i++)
            {
                t[i] = SrgbToLinear(i / 255f);
            }

            return t;
        }

        private static float SrgbToLinearFast(float c) => SrgbToLinearTable[Mathf.Clamp((int)(c * 255f + 0.5f), 0, 255)];

        /// <summary>#2804: the flood runs on the authored 0xRRGGBB values — their per-channel reach is what the lamps were
        /// tuned with — but those values are sRGB, and the block shader adds the light in linear space, so every lamp
        /// lit paler than its colour (a torch pale yellow instead of amber, the cyan strip almost white). Here a lit
        /// cell is split into its hue (the channels over the brightest one) and its level (the brightest channel): the
        /// hue goes to linear like every other authored colour, then is scaled back to the luminance the shader got
        /// before (at most 1.5×), so a lamp keeps its brightness and gains its colour. White light is unchanged; Gamma
        /// space keeps the raw value.</summary>
        internal static Vector3 DisplayLight(Vector3 v)
        {
            float level = Mathf.Max(v.x, Mathf.Max(v.y, v.z));
            if (!LinearColorSpace || level <= 1e-5f)
            {
                return v;
            }

            float inv = 1f / level;
            float r = v.x * inv, g = v.y * inv, b = v.z * inv;
            float lr = SrgbToLinearFast(r), lg = SrgbToLinearFast(g), lb = SrgbToLinearFast(b);
            float lumaBefore = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            float lumaLinear = 0.2126f * lr + 0.7152f * lg + 0.0722f * lb;
            float k = lumaLinear > 1e-5f ? Mathf.Clamp(lumaBefore / lumaLinear, 1f, 1.5f) : 1f;
            k *= level;
            return new Vector3(lr * k, lg * k, lb * k);
        }

        [System.ThreadStatic] private static List<(int X, int Y, int Z, Vector3 Col, int Radius)> _lightSourcesScratch;

        // Per-face quad/UV scratch (one 4-element array per CALL SITE, so two live quads never alias): the
        // mesher touches these thousands of times per chunk, and a fresh array per face was a real share of
        // the per-build garbage.
        [System.ThreadStatic] private static Vector3[] _addFaceQuadScratch;
        [System.ThreadStatic] private static Vector3[] _bevelQuadScratch;
        [System.ThreadStatic] private static Vector3[] _waterQuadScratch;
        [System.ThreadStatic] private static Vector3[] _greebleQuadScratch;
        [System.ThreadStatic] private static Vector2[] _uvCornersScratch;

        // Collider greedy pass scratch: bit f of a cell records "the main loop emitted a collider face in
        // direction f here"; EmitGreedyColliderFaces then merges those bits into maximal rectangles per
        // direction + slice. Keeping the MAIN LOOP as the single source of which faces exist guarantees the
        // merged collider covers exactly the same surface as the per-face one did.
        [System.ThreadStatic] private static byte[] _colliderFaceScratch;
        [System.ThreadStatic] private static bool[] _colliderMaskScratch;

        // Throwaway collider sinks for the ladder (#803): its shaped visual must NOT collide — climbing
        // requires standing inside the cell — so AddShapedBlock writes its collider tris into these. The solid
        // crown of a bred plant (#2209) is decoration on top of the plant and goes the same way.
        [System.ThreadStatic] private static List<int> _ladderColliderTrisDump;
        [System.ThreadStatic] private static List<Vector3> _ladderColliderVertsDump;

        /// <summary>A bred plant in a flower pot (#2209) stands in the cell above the pot: drawn this much lower and
        /// at this scale it sits in the pot, where the pot's own decorative flower would be.</summary>
        private const float BredPotDrop = 0.6f;
        private const float BredPotScale = 0.6f;

        /// <summary>Builds the render mesh (opaque + see-through submeshes) and a separate collision mesh that
        /// excludes fluids (water/lava), so the player falls into water/lava instead of standing on it while
        /// glass/force-fields still block. The collider carries its own greedy-merged vertices (no normals/uvs).
        /// Convenience wrapper that builds the geometry and immediately uploads it to Unity meshes on the
        /// CALLING (main) thread — used by the one-shot ship/speeder meshers.</summary>
        public static (Mesh Render, Mesh Collider) Build(ChunkData chunk, GameContent content, System.Func<int, int, int, BlockId> worldBlock, BlockTextureAtlas atlas = null,
            System.Func<BlockId, Color> floraTint = null, System.Func<BlockId, Color> paintTint = null,
            IReadOnlyList<(Vector3i Pos, int Rgb)> lights = null,
            System.Func<int, int, int, int> worldShape = null,
            System.Func<int, Rect?> designUv = null,
            System.Func<int, int, int, bool> worldLoaded = null,
            HullDetailPlan hull = null)
        {
            var data = BuildGeometry(chunk, content, worldBlock, atlas, floraTint, paintTint, lights, worldShape, designUv, worldLoaded, hull: hull);
            var meshes = data.ToMeshes();
            data.Release();
            return meshes;
        }

        /// <summary>Builds ONLY the chunk geometry (vertex/index/attribute lists + flat normals + bounds) as
        /// plain data — NO Unity Mesh API calls, so it is safe to run on a worker thread; call
        /// <see cref="ChunkMeshData.ToMeshes"/> on the main thread to upload it. The planet chunk streamer uses
        /// this to move the heavy build off the main thread (A2). When called off-thread, every input it reads
        /// (the <paramref name="chunk"/>, the <paramref name="worldBlock"/>/<paramref name="worldShape"/>
        /// delegates, <paramref name="content"/>, <paramref name="atlas"/>, the tint resolvers and
        /// <paramref name="lights"/>) MUST be a thread-safe snapshot — atomic value reads with no concurrent
        /// dictionary mutation (see the planet streamer's neighbourhood snapshot in GameBootstrap).
        /// <paramref name="worldLoaded"/> tells the fluid rules apart which empty cells are real air and which are
        /// merely un-streamed (see <c>Loaded</c> below); null = the caller has all the data (ship/speeder meshers).</summary>
        /// <summary>#1528: the world-chunk mesher's neighbourhood — the centre chunk plus every chunk within
        /// ±2 horizontally and -2..+4 vertically, addressed by shift/mask instead of canonicalise → floor-divide →
        /// dictionary → modulo per block read (30–60k reads per build). Slots are filled from the CANONICAL chunk
        /// of each offset (two offsets of a tiny body may share a chunk), so a read at any unwrapped coordinate
        /// within the box lands exactly where the old canonicalising lambda looked; anything outside the box
        /// is Air / not loaded, as before. Requires a chunk-aligned circumference (every body is).</summary>
        public sealed class Neighbourhood
        {
            public const int SpanX = 5, SpanY = 7, SpanZ = 5, LoX = -2, LoY = -2, LoZ = -2;
            private readonly ChunkData[] _chunks = new ChunkData[SpanX * SpanY * SpanZ];
            private readonly Dictionary<int, int>[] _shapes = new Dictionary<int, int>[SpanX * SpanY * SpanZ];
            private int _ox, _oy, _oz;

            // #1550: the three lookups BuildGeometry takes, bound once per instance — a pooled neighbourhood is
            // reused across builds, so no delegate is allocated per dispatch.
            public readonly System.Func<int, int, int, BlockId> BlockFn;
            public readonly System.Func<int, int, int, bool> LoadedFn;
            public readonly System.Func<int, int, int, int> ShapeFn;
            public readonly System.Func<int, int, int, bool> DugFn; // #4011: carved-out cells, for the terrain forms
            public readonly System.Func<int, int, int, bool> EditedFn; // placed cells, for the growth on the ground beside them

            public Neighbourhood(ChunkCoord center)
            {
                BlockFn = Block;
                LoadedFn = Loaded;
                ShapeFn = Shape;
                DugFn = Dug;
                EditedFn = Edited;
                Reset(center);
            }

            /// <summary>Re-centres an empty (cleared) neighbourhood for the next build.</summary>
            public void Reset(ChunkCoord center)
            {
                var origin = WorldConstants.ChunkOrigin(center);
                _ox = origin.X;
                _oy = origin.Y;
                _oz = origin.Z;
            }

            /// <summary>Drops every chunk reference and hands the shape-dictionary copies back to
            /// <paramref name="shapePool"/> (cleared), so the instance can go back to its pool.</summary>
            public void Clear(Stack<Dictionary<int, int>> shapePool)
            {
                for (int s = 0; s < _chunks.Length; s++)
                {
                    _chunks[s] = null;
                    var sh = _shapes[s];
                    if (sh != null)
                    {
                        _shapes[s] = null;
                        sh.Clear();
                        shapePool?.Push(sh);
                    }
                }
            }

            private static int Slot(int dx, int dy, int dz) => ((dy - LoY) * SpanZ + (dz - LoZ)) * SpanX + (dx - LoX);

            /// <summary>Places the chunk that sits at chunk offset (dx, dy, dz) from the centre.</summary>
            public void Set(int dx, int dy, int dz, ChunkData chunk, Dictionary<int, int> shapes)
            {
                int s = Slot(dx, dy, dz);
                _chunks[s] = chunk;
                _shapes[s] = shapes;
            }

            public ChunkData ChunkAt(int dx, int dy, int dz) => _chunks[Slot(dx, dy, dz)];

            private int SlotOf(int wx, int wy, int wz)
            {
                // arithmetic shift = floor division by 16 for negatives too; the box test rejects everything else
                int dx = ((wx - _ox) >> 4) - LoX, dy = ((wy - _oy) >> 4) - LoY, dz = ((wz - _oz) >> 4) - LoZ;
                return (uint)dx < SpanX && (uint)dy < SpanY && (uint)dz < SpanZ ? (dy * SpanZ + dz) * SpanX + dx : -1;
            }

            public BlockId Block(int wx, int wy, int wz)
            {
                int s = SlotOf(wx, wy, wz);
                var ch = s >= 0 ? _chunks[s] : null;
                return ch == null ? BlockId.Air : ch.Get(wx & 15, wy & 15, wz & 15);
            }

            public bool Loaded(int wx, int wy, int wz)
            {
                int s = SlotOf(wx, wy, wz);
                return s >= 0 && _chunks[s] != null;
            }

            public int Shape(int wx, int wy, int wz)
            {
                int s = SlotOf(wx, wy, wz);
                var sh = s >= 0 ? _shapes[s] : null;
                return sh != null && sh.TryGetValue(WorldConstants.LocalIndex(wx & 15, wy & 15, wz & 15), out var v) ? v : 0;
            }

            /// <summary>#4011: whether a world cell is a dug cell (<see cref="ChunkData.IsDugLocal"/>); false when unloaded.</summary>
            public bool Dug(int wx, int wy, int wz)
            {
                int s = SlotOf(wx, wy, wz);
                var ch = s >= 0 ? _chunks[s] : null;
                return ch != null && ch.IsDugLocal(WorldConstants.LocalIndex(wx & 15, wy & 15, wz & 15));
            }

            /// <summary>Whether a world cell holds a stored edit (<see cref="ChunkData.IsEditedLocal"/>); false when unloaded.</summary>
            public bool Edited(int wx, int wy, int wz)
            {
                int s = SlotOf(wx, wy, wz);
                var ch = s >= 0 ? _chunks[s] : null;
                return ch != null && ch.IsEditedLocal(WorldConstants.LocalIndex(wx & 15, wy & 15, wz & 15));
            }
        }

        public static ChunkMeshData BuildGeometry(ChunkData chunk, GameContent content, System.Func<int, int, int, BlockId> worldBlock, BlockTextureAtlas atlas = null,
            System.Func<BlockId, Color> floraTint = null, System.Func<BlockId, Color> paintTint = null,
            IReadOnlyList<(Vector3i Pos, int Rgb)> lights = null,
            System.Func<int, int, int, int> worldShape = null,
            System.Func<int, Rect?> designUv = null,
            System.Func<int, int, int, bool> worldLoaded = null,
            System.Func<int, int, int> biomePalette = null, // #3289: column → biome palette (planet chunks only), ChunkMesher.BiomeLooks.cs
            bool terrainForms = false, // #3964 terrain forms (ChunkMesher.TerrainForms.cs): planet streaming only
            System.Func<int, int, int, bool> worldDug = null, // #4011: dug cells of the neighbour chunks (the forms stay off them)
            int flameLook = 0, // #4519: what the flame view draws flames for (GameLook.FlameLook; ChunkMesher.Fire.cs): world streaming only
            System.Func<int, int, int, bool> worldEdited = null, // placed cells of the neighbour chunks (small growth beside them, the ground a vent wears)
            HullDetailPlan hull = null) // #4763, #4764: a ship's bells and raised plates (ChunkMesher.HullDetail.cs); null = no ship
        {
            // Pooled output buffers: every build used to allocate ~13 fresh List<>s whose backing arrays are
            // large (a dense chunk's vertex list alone runs to six figures of bytes), making chunk (re)meshing
            // the dominant GC-pressure source on desktop and main-thread garbage on WebGL. The rented
            // ChunkMeshData travels to the main thread and MUST be returned via ChunkMeshData.Release()
            // once uploaded or discarded.
            var data = ChunkMeshData.Rent();
            var verts = data.Verts;
            var tris = data.OpaqueTris;           // submesh 0: opaque blocks
            var trisT = data.TransparentTris;     // submesh 1: see-through blocks (glass / force fields)
            var trisP = data.PaintTris;           // submesh 2: player-painted design faces (paint atlas)
            var colliderTris = data.ColliderTris;   // solid faces only (no fluids) → the collision mesh
            var colliderVerts = data.ColliderVerts; // the collision mesh's OWN vertices (greedy-merged rects + shaped blocks)
            var colors = data.Colors;
            var uvs = data.Uvs;
            var skyUv = data.SkyUv; // x = skylight (1 = sees sky); y = tint mode (1 flora, 2 hull paint, 3 player dye)
            // x = foliage flag (1 = clip the tile's alpha → cutout leaves); yzw = the face's tint RGB —
            // per-species flora colour (mode 1; black = the shader falls back to the global planet hue),
            // the ship's hull paint (mode 2) or the player's dye colour (mode 3).
            var leafUv = data.LeafUv;
            var blockLight = data.BlockLight; // TEXCOORD3: propagated coloured block-light at each vertex (0..1 rgb)
            var blockLightDir = data.BlockLightDir; // TEXCOORD4: dominant block-light direction (toward source), 0 = none
            var tangents = data.Tangents; // per-face tangents for normal mapping

            var origin = WorldConstants.ChunkOrigin(chunk.Coord);
            int n = WorldConstants.ChunkSize;

            var traits = TraitsFor(content); // #1528: every block classification below is a table read
            // The per-build context (ChunkMesher.BuildContext.cs): the coloured block light and the skylight the faces
            // sample, the ambient occlusion probes, the water rules (Client.Core WaterCells: wet plants #1902/#4075, water
            // faces toward the bank, surface classification #1749, the loaded-cell rule #987) and the neighbour rules of
            // shaped blocks and device forms, the preset's share of the look (read once per build, so a preset change during
            // the build cannot give one chunk two tiers) and the collider face bits. Read through locals in the loop below;
            // the rare cell kinds (ChunkMesher.CellKinds.cs) take the context itself.
            var build = BeginMeshBuild(data, chunk, content, atlas, traits, worldBlock, worldShape, floraTint, worldLoaded, origin, lights);
            build.WorldEdited = worldEdited;
            build.Hull = hull;
            var colliderFaces = build.ColliderFaces;
            var light = build.Light;
            var occlusion = build.Ao;
            var water = build.Water;
            var blockLightField = light.Field;
            bool deviceForms = build.DeviceForms;
            var terrainCtx = BeginTerrainForms(terrainForms && atlas != null && build.TerrainForms, chunk, origin, worldBlock, traits, worldDug,
                build.TerrainSteps, designUv);

            // #2856: the grove colour drift is read once per column per build (a tree's crown and trunk share their
            // columns) — taken and cleared at the first tree cell, so a chunk without trees pays nothing.
            Vector2[] groveDrift = null;
            bool[] groveKnown = null;

            bool recordCrowns = build.RecordCrowns, recordPlants = build.RecordPlants, recordGrass = build.RecordGrass;
            int crownFarTier = build.CrownFarTier;
            bool crownForms = build.CrownForms;

            // Vent ground: the vent's block id, 0 = the content has none. Planet chunks with an atlas only.
            ushort ventId = GameLook.VentGround && atlas != null && floraTint != null ? traits.VentOf() : (ushort)0;

            // #4519 / #4521, ChunkMesher.Fire.cs: the tiles of the burning things — off where the classic flame cube stays.
            var fireTiles = FireTilesFor(content, atlas, flameLook != 0);
            bool fireBodies = fireTiles.On && (flameLook & GameLook.FlameFire) != 0;
            bool torchSticks = fireTiles.On && (flameLook & GameLook.FlameTorch) != 0;

            for (int x = 0; x < n; x++)
            for (int y = 0; y < n; y++)
            for (int z = 0; z < n; z++)
            {
                var id = chunk.Get(x, y, z);
                if (id.IsAir)
                {
                    continue;
                }

                // Vent ground, ChunkMesher.Vent.cs: a geyser vent is drawn as the ground beside it — everything
                // below reads the ground block — and its top opens into a shaft with a stone rim (ChunkMesher.VentForm.cs).
                // The cell stays a vent in the world; one with no ground beside or below it keeps its own tile.
                bool ventHole = ventId != 0 && id.Value == ventId && TakeVentHost(build, origin.X + x, origin.Y + y, origin.Z + z, ref id);

                // See-through blocks (glass, force fields) render in a separate alpha-blended submesh and
                // don't hide the world behind them, so windows + energy barriers show space through.
                uint tf = traits.FlagsOf(id);
                bool transparent = (tf & TraitTransparent) != 0;

                // With an atlas, the texture carries the colour and vertex colour is just the
                // per-face shade; without one, fall back to the flat palette × shade.
                Color baseColor = atlas == null ? BlockColor(content, id) : Color.white;
                Rect uv = atlas != null ? atlas.TileUv(id.Value) : new Rect(0f, 0f, 1f, 1f);
                // Animated tile (#1957): "frames, speed, strip start", added to the tint mode of every face that
                // shows the block's OWN tile — the shader moves the UV onto the current frame of the strip. 0 for
                // a still tile. Faces that show another tile (a log's cap, a furniture part's slot, a painted
                // design, a variant) must not carry it.
                float animCode = atlas != null ? atlas.AnimationCode(id.Value) : 0f;
                ApplyBiomeLook(atlas, biomePalette, id, origin.X + x, origin.Z + z, ref uv, ref animCode); // #3289: the biome's colours
                // Per-block reflection params (gloss, metal) for the lit atlas shader.
                var mat = traits.MaterialOf(id);
                float matR = mat.x, matG = mat.y;
                // Emission (ores/crystals/lava/light blocks glow — the bloom pass catches them, and they
                // stay lit at night). Packed into the vertex-colour alpha for the atlas shader.
                float emission = atlas != null ? traits.EmissionOf(id) : 0f;
                WearCasing(build, id, x, y, z, ref uv, ref matR, ref matG, ref emission); // #4763, #4891: a ship's engine block, ChunkMesher.HullDetail.cs
                // Flora flag (TEXCOORD1.y): the block shader desaturates + re-tints these. With a tint
                // resolver every SPECIES rolls its own per-world colour (TEXCOORD2.yzw); without one the
                // shader falls back to the planet's uniform flora hue. Tree trunks (wood_log) take their own
                // per-world DARK bark hue (mode 4) so they read clearly darker than the leaves.
                bool isFlora = (tf & TraitFlora) != 0;
                // Tree trunk: a per-world DARK bark hue (resolved like flora, mode 4) so trunks read clearly
                // darker than the leaves. Only on planet chunks (floraTint != null) — ship meshes carry no
                // resolver, so wood_log stays a normal paintable hull block there.
                bool isWood = floraTint != null && (tf & TraitWood) != 0;
                // #2851: the saguaro is a solid plant body — an opaque, collidable cube that blocks light like a trunk,
                // but wears its species' flora colour (FloraTints.For) like the cactus. Not TraitFlora: that would let
                // light and the neighbours' faces through it as if it were a leaf. Drawn in the bark mode (4), which
                // recolours by luminance just like the flora mode but stands still: a cube face in mode 1 without a
                // cutout code is what the shader sways as solid flora (BbtsBlockSway), and a swaying cube column would
                // crack along its edges (its faces carry different skylight). Planet chunks only, like the bark.
                bool tintedBody = floraTint != null && (tf & TraitTintedBody) != 0;
                Color speciesTint = (isFlora || isWood || tintedBody) && floraTint != null ? floraTint(id) : Color.black;
                // Generation 11, the rainbow class: every plant takes its own colour from its cell instead of the one
                // per-world species hue (planet chunks only, like every flora tint).
                if (floraTint != null && (tf & TraitRainbowFlora) != 0)
                {
                    speciesTint = RainbowTint(origin.X + x, origin.Y + y, origin.Z + z);
                }
                // #3005, the palette class: the pumpkin's colour from its cell and the species' short list of colours.
                if (floraTint != null && (tf & TraitPaletteFlora) != 0)
                {
                    speciesTint = PaletteTint(traits.Content, id, origin.X + x, origin.Y + y, origin.Z + z);
                }
                // #1716: a farmed crop is flora for everything BUT the tint. It carries no species colour (the
                // tint map skips crops so a berry reads as ripe fruit on every world), and a black species tint
                // in tint mode 1 made the shader fall back to the WORLD hue — violet berries on a violet world,
                // the very confusion the exclusion was written to prevent. Mode 0 = the authored tile as is.
                bool floraTinted = isFlora && (tf & TraitCultivated) == 0;
                // Hull paint (item 32): ship meshes pass a per-block paint resolver — a painted face raises
                // the tint-mode flag (TEXCOORD1.y) to 2 and carries the ship's hull colour in TEXCOORD2.yzw
                // (the atlas shader multiplies it into the albedo; black = unpainted).
                Color paint = !isFlora && paintTint != null ? paintTint(id) : Color.black;
                bool painted = paint.r + paint.g + paint.b > 0.001f;
                // Player dye (always-available recolour): the placed cell carries a surface tint in its chunk
                // modifier. Mode 3 = a luminance-based recolour in the shader applied everywhere (independent
                // of the flora-tint global), so dyed building blocks read vividly on any world / in caves.
                var (modTint, modGlow) = chunk.GetModifierLocal(WorldConstants.LocalIndex(x, y, z));
                // A glowing cell (the Glow action, #2036) is a real light: besides flooding its colour into the
                // surroundings it shines itself — its surface takes the light colour (a dye on the same cell still
                // wins) and an opaque cell glows like a fixture. See-through cells only take the colour: the
                // transparent shader reads emission as an energy field and would drop the frosted pane.
                // Not the bred plant (#2209): its glow channel holds its packed form, and whether it glows is one
                // field of that form (see its branch below).
                bool bred = (tf & TraitBredPlant) != 0;
                if (modGlow != 0 && atlas != null && !transparent && !bred)
                {
                    emission = Mathf.Max(emission, GlowCellEmission);
                }

                int surfaceTint = SurfaceTintOf(atlas, id, modTint, modGlow); // #3289: a glowing rune keeps its own colours
                bool dyed = surfaceTint != 0;
                PaintDyedPlate(build, tf, modTint, modGlow, ref dyed, ref painted, ref paint); // #4764: a ship's second colour
                Color dye = dyed ? RgbToColor(surfaceTint) : Color.black;
                float floraFlag = dyed ? 3f : (isWood || tintedBody) ? 4f : floraTinted ? 1f : painted ? 2f : 0f;
                if (traits.IsFailingLamp(id))
                {
                    floraFlag = FailingLampMode; // #4444: the failing lamp's face stutters (ChunkMesher.FailingLamps.cs)
                }

                // Foliage flag (TEXCOORD2.x): tree crowns + leafy plants whose tile carries a baked alpha
                // mask — the shader clips it so the leaves are see-through (holes), not a solid cube.
                bool foliage = (tf & TraitFoliage) != 0;
                // TEXCOORD2.x: +1 foliage cutout, -1 clear glass (#1274 — the transparent shader skips its frost
                // on the negative sentinel; the channel is already packed for every face, so no layout change), 0 else.
                // A cube face of foliage is a crown shell face (LeafCodeCrown); the cross billboards below write their own code.
                // #3085: a cutout cube (the energy fence) clips the gaps of its tile like a torch — rigid, never swaying.
                bool cutoutCube = (tf & TraitCutoutCube) != 0;
                var body = build.CrownBodyAt(id, origin.X + x, origin.Y + y, origin.Z + z); // #4724, ChunkMesher.CrownBodies.cs
                float leafFlag = foliage ? LeafCodeCrown : body != CrownBodyKind.None ? CrownBodyCode(body, recordCrowns) : cutoutCube ? LeafCodeRigid : (tf & TraitClearGlass) != 0 ? -1f : 0f;
                // Water + fire render but don't collide — you swim/sink into water and walk through (and burn
                // in) fire. Lava DOES collide: you stand on its surface (and take contact damage from the cell
                // below) rather than dropping straight through it into a cave/void — you must not fall through
                // lava. The energy gate is a walk-through membrane: players (and server-side NPCs) pass it,
                // only fauna are held back by the server's fence check. Tree crowns (#2184) are walked through
                // like the plants below them.
                bool collidable = (tf & TraitCollidable) != 0;
                int wx = origin.X + x, wy = origin.Y + y, wz = origin.Z + z;

                // Crown forms: the spire of a conifer, in the cell above its bare top (ChunkMesher.CrownForms.cs). Not on Potato
                // (crownForms off): its conifer keeps the leaf shell it had before the look.
                if (crownForms && isWood && GameLook.StagedCrowns && ConiferTopAt(traits, worldBlock, wx, wy, wz))
                {
                    AddConiferSpire(data, build, x, y, z, wx, wy, wz);
                }

                // Per-cell flora tint jitter (#675): a deterministic ±8 % brightness wobble on the species
                // tint so a field stops being one flat colour. Flora species only (not tree leaves/logs —
                // a speckled crown would read as noise) and deliberately SMALL, so species identity (incl.
                // recognising a toxic species by its colour) stays readable.
                if (isFlora && (tf & TraitFloraPrefix) != 0
                    && speciesTint != Color.black)
                {
                    float tintJit = CrossPlantScale(wx, 0, wz, 0x9, 0.08f); // per column — stacked strands stay one shade
                    speciesTint = new Color(
                        Mathf.Clamp01(speciesTint.r * tintJit),
                        Mathf.Clamp01(speciesTint.g * tintJit),
                        Mathf.Clamp01(speciesTint.b * tintJit));
                }

                // #2856: the tinted crowns and the trunks drift gently between groves — a few degrees of hue and about
                // ±10 % brightness from a slow field over the columns (TreeTintJitter), so a wood stops reading as copies
                // of one tree while one crown (and its trunk, in the same columns) keeps one colour. Planet chunks only.
                if ((tf & TraitGroveTint) != 0 && floraTint != null && speciesTint != Color.black)
                {
                    if (groveKnown == null)
                    {
                        if (_groveKnownScratch == null || _groveKnownScratch.Length < n * n)
                        {
                            _groveKnownScratch = new bool[n * n];
                            _groveDriftScratch = new Vector2[n * n];
                        }

                        groveKnown = _groveKnownScratch;
                        groveDrift = _groveDriftScratch;
                        System.Array.Clear(groveKnown, 0, groveKnown.Length);
                    }

                    int column = (x * n) + z;
                    if (!groveKnown[column])
                    {
                        var (hueShift, value) = TreeTintJitter.At(wx, wz, GroveCircumference);
                        groveDrift[column] = new Vector2(hueShift, value);
                        groveKnown[column] = true;
                    }

                    var drift = groveDrift[column];
                    var (gr, gg, gb) = TreeTintJitter.Apply((speciesTint.r, speciesTint.g, speciesTint.b), drift.x, drift.y,
                        LinearColorSpace);
                    speciesTint = new Color(gr, gg, gb);
                }

                // #2834: blossoms and berries in a colour of their own. An accent species' plant picks one of three
                // accent colours by its column and carries the pick as the fraction of its cutout code (TEXCOORD2.x) —
                // every shader test of that channel is a ±0.5 window, so the codes keep their meaning. Planet chunks
                // only (the shader derives the accent from the species tint, which only they carry).
                float accentCode = floraTinted && !dyed && floraTint != null && (tf & TraitAccentFlora) != 0
                    ? AccentCodeAt(wx, wz) : 0f;
                // #4012: a flower the player dyed (a dyed flower seed): drawn in the dye mode (3), but only its blossom takes
                // the colour — the pick DyedBlossomCode tells the shader to keep the tile's own stem and leaves.
                bool dyedBlossom = dyed && isFlora && !bred && (tf & TraitAccentFlora) != 0;
                if (dyedBlossom)
                {
                    accentCode = DyedBlossomCode;
                }

                // Ground detail on open-topped planet ground cells: the T0 tufts and the #3056 grass carpet.
                // Render-only, drawn instanced (ChunkMesher.HighDetails.cs → GroundScatter / GrassShells).
                // Plain cube tops only: on a grass slab or stair a tuft or the carpet would float above the shape.
                // Cover under plants: layers add up. A plant is a block in the cell above, so the plain rule
                // ("only under air") would leave a bare patch of the flat tile under every plant; the grass also
                // grows under a plant that stands on a narrow foot (`under`: 2 = full, 1 = low, 0 = none — by the plant's
                // family, BlockTraits.CoverUnderOf). Display only: nothing in the world changes.
                bool terrFormed = false; // #3964 terrain forms: decided before the ground details,
                TopNotch terrNotch = default; // which keep clear of the piece a form broke out of the top edge (#4615)
                if (terrainCtx != null && !ventHole)
                {
                    terrFormed = terrainCtx.FormAt(wx, wy, wz, terrainCtx.Own, out terrNotch);
                }

                var aboveGround = worldBlock(wx, wy + 1, wz);
                bool ventOpen = ventHole && aboveGround.IsAir; // under anything else the ground stays whole
                // Both extras only where the clumps run (recordGrass): Low and Potato keep the classic "only under air".
                int under = aboveGround.IsAir || !GameLook.CoverUnderPlants || !recordGrass ? 0 : traits.CoverUnderOf(aboveGround);
                if (atlas != null && !ventHole // nothing grows on a vent: its opening lies there
                    && (traits.ScatterOf(id) >= 0 || traits.CarpetOf(id) || (recordGrass && GameLook.GroundCover && traits.ScrubOf(id) > 0))
                    && (aboveGround.IsAir || (under > 0 && traits.CarpetOf(id)))
                    && ShapeCode.IsCube(chunk.GetShapeLocal(WorldConstants.LocalIndex(x, y, z))))
                {
                    AddGroundDetail(data, traits, id, x, y, z, wx, wz, light.Skylight(wx, wy + 1, wz), light.BlockLightAt(wx, wy + 1, wz),
                        chunk.IsEditedLocal(WorldConstants.LocalIndex(x, y, z)), under > 0, recordGrass, terrNotch);

                    // Grass clumps: the sides where the ground drops away beside a carpet top — the clumps'
                    // fringe hangs over them. One entry per GrassTops entry (AddGroundDetail adds one per carpet host).
                    // Bit 4 = the clumps stay low here (a plant with leaves near the ground stands on this top).
                    if (recordGrass && traits.CarpetOf(id))
                    {
                        data.GrassEdges.Add((worldBlock(wx + 1, wy, wz).IsAir ? 1 : 0) | (worldBlock(wx - 1, wy, wz).IsAir ? 2 : 0)
                            | (worldBlock(wx, wy, wz + 1).IsAir ? 4 : 0) | (worldBlock(wx, wy, wz - 1).IsAir ? 8 : 0)
                            | (under == 1 ? 16 : 0));
                    }
                }

                // The living ground: small growth in groups where things gather - the foot of a rock, a tree, a shore
                // (ChunkMesher.GroundGrowth.cs, drawn by GrassClumps). Only where the clumps run, under open air, on a plain cube.
                if (recordGrass && atlas != null && !ventHole && floraTint != null && aboveGround.IsAir
                    && traits.GrowthGroundOf(id) != GrowthGround.None
                    && ShapeCode.IsCube(chunk.GetShapeLocal(WorldConstants.LocalIndex(x, y, z))))
                {
                    AddGroundGrowth(data, traits, chunk, worldBlock, worldDug, worldEdited, floraTint, id, new Vector3Int(x, y, z),
                        light.Skylight(wx, wy + 1, wz), light.BlockLightAt(wx, wy + 1, wz), terrNotch);
                }

                // Natural-block variation: a deterministic WORLD-position hash (stable across remeshes,
                // identical on all clients) picks one of the block's variant tiles and a 90° rotation
                // for the top/bottom faces — breaking the visible texture tiling on open ground.
                int uvRot = 0;
                if (animCode == 0f && atlas != null && atlas.TryGetVariants(id.Value, out var variantSlots))
                {
                    int hash = unchecked(wx * 73856093 ^ wy * 19349663 ^ wz * 83492791);
                    int pick = (int)((uint)hash % (uint)(variantSlots.Length + 1));
                    if (pick > 0)
                    {
                        uv = atlas.TileUv(variantSlots[pick - 1]);
                    }

                    uvRot = (hash >> 8) & 3;
                }

                // Per-face tiles (#837): a block may carry a distinct TOP/BOTTOM tile — the log's end grain,
                // so a cut trunk shows rings instead of bark on its ends. Resolved once per cell; the face
                // loop below swaps it in for dir.Y != 0. A painted design still wins over both.
                Rect capUv = default;
                bool hasCap = false;
                if (atlas != null && atlas.TryGetCapTile(id.Value, out ushort capSlot))
                {
                    capUv = atlas.TileUv(capSlot);
                    hasCap = true;
                    if (atlas.TurnsCapTile(id.Value)) // sand grain on the ground: turned like the variants above
                    {
                        uvRot = (unchecked(wx * 73856093 ^ wy * 19349663 ^ wz * 83492791) >> 8) & 3;
                    }
                }

                // Water SURFACE cells (air above, or a dry form) get their body weights — open water with gentle waves +
                // coastal foam, brook ripples along X or Z, calm basin for the rest — packed per corner into
                // the top face's TEXCOORD2 for the transparent shader. Other faces/blocks keep the flora-tint layout.
                bool isWater = (tf & TraitWater) != 0;
                // #1902: a dry plant poking out of the water above also leaves the surface open.
                bool isWaterSurface = isWater && build.IsWaterSurface(wx, wy, wz);
                // Falling-water column (a waterfall): fed from above + open on its sides. Its vertical flanks
                // are tagged mode 4 so the transparent shader streaks them downward. #4728: only where it runs down free; the
                // lower layers of a lake that is open at the side get a calm side, marked so its bright edge stays on top.
                bool isFallingWater = isWater && water.RunsFree(wx, wy, wz);
                bool isUnderWater = isWater && id.Value == build.WetWaterId.Value && water.WaterContinues(wx, wy + 1, wz);
                // #2128: the gas sea meshes like water (inset surface, corner light) but is shaded as a drifting haze of
                // its own — every gas face carries mode 5 in TEXCOORD2 instead of the water-body weights.
                bool isGas = (tf & TraitGas) != 0;
                // #2134: the dense gas under the gas sea — the same haze path, mode 6 (darker, near-opaque, churning), and it
                // faces the light gas above it: that face is the floor of the gas sea, where the bare rock used to show.
                bool isDenseGas = (tf & TraitDenseGas) != 0;

                // Lava SURFACE cell (air above): tag its faces as tint mode 5 so the opaque atlas shader animates
                // a slow molten crust over the otherwise-static glow (L1). Lava is opaque, so unlike water this
                // rides the opaque shader's skyl.y mode channel, not the transparent water layout.
                bool isLava = (tf & TraitLava) != 0;
                bool isLavaSurface = isLava && worldBlock(wx, wy + 1, wz).IsAir && water.Loaded(wx, wy + 1, wz);
                // Falling-lava column (a lavafall, L3): like falling water, but mode 6 → the opaque shader streaks
                // a hot glow straight DOWN the vertical flanks. WaterfallDetect is fluid-agnostic (takes the id).
                bool isFallingLava = isLava && WaterfallDetect.IsFalling(worldBlock, id, wx, wy, wz, water.LoadedFn);

                // #1902: a plant or slim prop the water surrounds stands IN the water — draw its cell's water volume.
                // #2519: the cross-plant path below reads the same answer (an aquatic plant keeps its sway under cover).
                bool propWet = atlas != null && (tf & (TraitFloraPrefix | TraitSlimProp)) != 0 && water.WetProp(wx, wy, wz);
                if (propWet)
                {
                    build.EmitWetCellWater(x, y, z, wx, wy, wz);
                }

                // The bred plant (#2209, ChunkMesher.CellKinds.cs): the one block of every plant the bio lab grows, its form packed
                // in the glow channel. A cell that carries no form falls through to the plain cross plant below (own tile).
                if (atlas != null && bred && FloraForm.IsForm(modGlow))
                {
                    AddBredPlant(data, build, new MeshCell(x, y, z, wx, wy, wz, id, uv, matR, matG, emission, animCode, dyed, dye, floraTinted, speciesTint),
                        modTint, modGlow);
                    continue;
                }

                // The burning cell (#4519, ChunkMesher.Fire.cs): the flame view draws its flames, the mesher what burns under
                // them. Something small burns over a bed of embers on the block below; a crown or a solid block stays as a
                // charred shell or cube — drawn by the cube path below, in its charred tile, glowing and flickering.
                bool burning = fireBodies && (tf & TraitFire) != 0;
                var fuel = FireFuelKind.Unknown;
                if (burning)
                {
                    fuel = FireFuel.FromStamp(chunk.GetShapeLocal(WorldConstants.LocalIndex(x, y, z)));
                    if (fuel != FireFuelKind.Crown && fuel != FireFuelKind.Block)
                    {
                        AddFireBed(data, build, fireTiles.Embers, x, y, z, wx, wy, wz);
                        continue;
                    }

                    bool charredCrown = fuel == FireFuelKind.Crown;
                    uv = charredCrown ? fireTiles.Leaves : fireTiles.Block;
                    transparent = false;
                    cutoutCube = charredCrown; // a rigid cutout like the energy fence: the gaps between the leaves are clipped
                    leafFlag = charredCrown ? LeafCodeRigid : 0f;
                    emission = FireBodyEmission;
                    floraFlag = FireFlickerMode;
                    animCode = 0f;
                }

                // Graphics quick-win: small leafy plants render as classic CROSS BILLBOARDS (two crossed
                // cutout quads, both windings) instead of decal-textured cubes — they read as real plants.
                // Tree crowns keep the cutout shell (a volume), solid flora (cactus/crystal/caps) stay cubes.
                // Cross plants get NO collider, so the player walks through grass/ferns instead of bumping.
                // A TORCH rides the same cross-billboard path: it must be a slim prop you can walk past, not a
                // full glowing cube — and it deliberately does NOT take the flora tint (isFlora is false for it,
                // so speciesTint stays black), because a torch is not a plant to be recoloured per world.
                bool isTorchProp = (tf & TraitTorchProp) != 0; // the lantern (#809) rides the same slim-prop path
                if (atlas != null
                    && (isTorchProp || (foliage && (tf & TraitFloraPrefix) != 0)))
                {
                    // #1759: a hanging plant roots in the ceiling and grows DOWN — its light comes from below.
                    bool hangingPlant = (tf & TraitHangingFlora) != 0;
                    float plantSky = light.Skylight(wx, hangingPlant ? wy - 1 : wy + 1, wz); // open sky above the plant (below a hanging one)
                    Vector3 plantBl = light.BlockLightAt(wx, wy, wz);  // coloured block-light reaching the plant
                    Vector3 plantBlDir = light.BlockLightDirAt(wx, wy, wz); // dominant light direction at the plant
                    emission = WithGrowthGlow(id, floraTint != null, emission); // on worlds with glowing plants some growth forms shine softly (ChunkMesher.GrowthGlow.cs)
                    var plantCol = new Color(matR, matG, 0.9f, emission);
                    // Per-plant size variance (a grass field is tall + short tufts, not a uniform lawn): a
                    // deterministic bell scale from the world cell, so all clients agree. Height varies more
                    // than width; they're keyed off different salts so a plant can be tall + slender or low + bushy.
                    // #675: the bell is blended with a coarse 8×8-cell component (FloraScale — meadows form
                    // PATCHES of tall/short growth) and multiplied by rare runt/giant outliers (FloraOutlier) —
                    // per-cell white noise alone averages back to a uniform carpet at viewing distance.
                    // Tall species (ferns, reeds, grass tufts…) get a taller billboard, so vegetation reads in
                    // layers — low ground cover beneath a taller upper storey — rather than one flat carpet.
                    float tallBoost = (tf & TraitTallFlora) != 0 ? 1.85f : 1f;
                    float plantOutlier = FloraOutlier(wx, wz);
                    float plantH = FloraScale(wx, wy, wz, 0x1, 0.35f) * tallBoost * plantOutlier;
                    plantH = propWet && traits.PlantFamilyOf(id) == PlantForms.Strand ? HeightUnderWater(build, wx, wy, wz, plantH) : plantH;
                    // A giant's width is left nearly alone (the cell clamp would eat it anyway); a runt shrinks fully.
                    float plantW = FloraScale(wx, wy, wz, 0x2, 0.20f) * Mathf.Min(plantOutlier, 1.1f);
                    // Per-plant top lean (deterministic, ±~0.12) so a field reads as naturally varied rather
                    // than a grid of upright cards.
                    var plantLean = new Vector2(
                        (CrossPlantScale(wx, wy, wz, 0x4, 1f) - 1f) * 0.12f,
                        (CrossPlantScale(wx, wy, wz, 0x8, 1f) - 1f) * 0.12f);
                    // De-grid (#675): every plant used to sit dead-centre on its cell with the same rosette
                    // orientation, which reads as identical stamps on a grid even where heights differ. A
                    // per-plant XZ offset (±0.13, AddCrossPlant re-clamps the width so geometry stays in the
                    // cell) + a per-plant rosette spin (±30° covers all orientations at 60° plane spacing).
                    // Both are keyed per COLUMN (wy = 0), so the stacked cells of a kelp/vine strand stay one
                    // straight, consistently-rotated strand instead of zigzagging segments.
                    var plantJitter = new Vector2(
                        (CrossPlantScale(wx, 0, wz, 0x10, 1f) - 1f) * 0.13f,
                        (CrossPlantScale(wx, 0, wz, 0x20, 1f) - 1f) * 0.13f);
                    float plantSpin = (CrossPlantScale(wx, 0, wz, 0x40, 1f) - 1f) * 30f;
                    int plantFamily = traits.PlantFamilyOf(id);
                    byte growthStep = GrowthCard(plantFamily, wx, wy, wz, ref plantH, ref plantW, ref plantLean, ref plantJitter); // ChunkMesher.Growth.cs
                    int vineWall = 0;
                    growthStep = plantFamily == PlantForms.WallVine ? WallVineAt(content, worldBlock, id, wx, wy, wz, out vineWall) : growthStep;

                    // A torch/lantern is manufactured, not grown: no size variance, no lean, no offset and no
                    // spin, so a row of them along a wall reads as deliberate lighting rather than a wonky hedge.
                    // The lantern is squatter and wider than the slim torch stick.
                    if (isTorchProp)
                    {
                        bool lanternProp = (tf & TraitLantern) != 0;
                        plantH = lanternProp ? 0.55f : 0.8f;
                        plantW = lanternProp ? 0.42f : 0.28f;
                        // #4521: a lit torch in the world wears its stick without the painted flame — the flame view
                        // stands the real flame on it (an unlit torch has no emission and keeps its darkened tile).
                        if (torchSticks && !lanternProp && emission > 0f)
                        {
                            uv = fireTiles.Stick;
                        }

                        plantLean = Vector2.zero;
                        plantJitter = Vector2.zero;
                        plantSpin = 0f;
                    }
                    // A DYED torch/lantern (#1126) switches from the flame-flicker mode (7, which takes no
                    // tint) to the player-dye recolour (3) carrying the cell's dye — the flame pixels tint
                    // with the body, which reads as a coloured flame. Undyed props keep the classic flicker;
                    // an unlit one (torch_off / lantern_off, #2520 — no emission) has no flame to flicker.
                    // #2519: the prop is a RIGID cutout (LeafCodeRigid) — clipped like a plant, but it never
                    // sways in the wind; a plant bends from its root (LeafCodePlant), and a plant the water
                    // surrounds (kelp, seagrass, a flooded reed — the same WetProp rule that draws its cell's
                    // water) keeps swaying under cover as if in a current (LeafCodeAquatic).
                    float propMode = dyed ? 3f : emission > 0f ? 7f : 0f;
                    float plantCode = isTorchProp ? LeafCodeRigid : StandsStill(plantFamily) ? LeafCodeStone : (propWet ? LeafCodeAquatic : LeafCodePlant) + accentCode;

                    // #2683: a torch or lantern placed against a WALL hangs on it, and a lantern placed under a ceiling
                    // hangs from it — the mount is stamped in the cell's descriptor (PropShapes.LightMountOf). A standing
                    // light and every light without a stamp (older saves, worldgen) keep the upright rosette below.
                    if (isTorchProp)
                    {
                        bool lanternMount = (tf & TraitLantern) != 0;
                        int lightMount = PropShapes.LightMountOf(chunk.GetShapeLocal(WorldConstants.LocalIndex(x, y, z)), lanternMount);
                        if (lightMount >= 1)
                        {
                            AddLightCards(verts, tris, colors, uvs, tangents, skyUv, leafUv, blockLight, blockLightDir,
                                new Vector3(x, y, z), plantCol, uv, plantSky, dyed ? dye : speciesTint, plantBl, plantBlDir,
                                propMode + animCode, LightMountGeometry.Build(lanternMount, lightMount));
                            continue;
                        }
                    }

                    // Plant bodies: a plant of a species that has a generated body (PlantForms — by now every small
                    // plant) is recorded for PlantBodies, which draws the body near the camera; its crossed picture stays in
                    // the mesh as the far picture and carries a mark in its cutout code, so the block shader hides it near
                    // the eye. Planet chunks only (only they get the component). The body's colour is what the picture's
                    // is: the species' colour on this world, the cell's own (a dyed plant, a tree fruit), or — for a crop or
                    // an authored plant — the colours of its own tile.
                    if (recordPlants && !isTorchProp && floraTint != null && traits.PlantFamilyOf(id) >= 0)
                    {
                        bool ownColour = !dyed && (!floraTinted || speciesTint == Color.black);
                        bool goesOn = worldBlock(wx, hangingPlant ? wy - 1 : wy + 1, wz).Value == id.Value;
                        data.PlantCells.Add(new PlantCell
                        {
                            Local = new Vector3(x, y, z), Block = id.Value,
                            Hash = unchecked((wx * 92837111) ^ (wy * 689287499) ^ (wz * 283923481)),
                            Column = PlantColumn(wx, wz), Wall = (byte)vineWall,
                            Tint = dyed ? dye : speciesTint, Accent = dyed ? 0 : Mathf.RoundToInt(accentCode * 10f),
                            Size = FloraScale(wx, wy, wz, 0x1, 0.35f) * plantOutlier,
                            Lean = plantLean, Jitter = plantJitter, Sky = plantSky, Light = plantBl, Emission = emission, Step = growthStep,
                            Flags = (byte)((hangingPlant ? PlantCell.Hanging : 0) | (propWet ? PlantCell.Aquatic : 0)
                                | (ownColour ? PlantCell.OwnColour : 0) | (goesOn ? PlantCell.Continues : 0)
                                | (dyedBlossom ? PlantCell.DyedBlossom : 0)), // #4012: the dye on the blossom only
                        });
                        plantCode += PlantBodies.StagedMark;
                    }

                    if (vineWall != 0)
                    {
                        AddWallVineCard(data, new Vector3(x, y, z), vineWall, growthStep, PlantColumn(wx, wz), uv, plantCol, plantSky, speciesTint,
                            plantBl, plantBlDir, 1f + animCode, plantCode);
                        continue;
                    }

                    // The picture wears the body's colour, or a plant changes colour where the one gives way to the other: the
                    // cell's own (a dyed flower, #4012; a tree's fruit, #2038), its species', or - a crop, an authored plant,
                    // #1716 - its tile's. A dyed blossom needs the dye mode; every other dyed plant takes the flora mode with
                    // its dye, for the season turns its body too. Aboard a ship (no flora tint) a dye is a dye.
                    float pictureMode = dyed ? (dyedBlossom || floraTint == null ? 3f : 1f) : floraTinted ? 1f : 0f;
                    AddCrossPlant(verts, tris, colors, uvs, tangents, skyUv, leafUv, blockLight, blockLightDir,
                        new Vector3(x, y, z), plantCol, uv, plantSky, dyed ? dye : speciesTint,
                        plantBl, plantBlDir, plantLean,
                        plantJitter, plantSpin, plantH, plantW,
                        (isTorchProp ? propMode : pictureMode) + animCode, // 7 = flame flicker (no tint); 3 = dye; 1 = flora; 0 = own tile
                        hangingPlant,
                        plantCode);
                    continue;
                }

                // Ladder (#803, #909, ChunkMesher.CellKinds.cs): a thin wall plate or a pole WITHOUT a collider.
                if (atlas != null && (tf & TraitLadder) != 0)
                {
                    AddLadder(data, build, new MeshCell(x, y, z, wx, wy, wz, id, uv, matR, matG, emission, animCode, dyed, dye, floraTinted, speciesTint));
                    continue;
                }

                // Solid flora (cactus/crystal/mushroom/puffball/…, ChunkMesher.CellKinds.cs): a fitting 3D form instead of a cube.
                if (atlas != null && (tf & TraitSolidFlora) != 0)
                {
                    AddSolidFlora(data, build, new MeshCell(x, y, z, wx, wy, wz, id, uv, matR, matG, emission, animCode, dyed, dye, floraTinted, speciesTint),
                        accentCode);
                    continue;
                }

                // Custom building SHAPE (sphere/dome/pyramid/ramp/…): a per-voxel form stamped on a placed
                // block. Like the cross-plant above, it replaces the standard cube faces with its own geometry
                // (+ a matching collider) and bows out of neighbour face-culling (see below), so a cube beside
                // it still draws the face between them, unless a full side of it lies there (ChunkMesher.FormSides.cs).
                // Carries the dye colour through.
                int shapeDesc = atlas != null ? chunk.GetShapeLocal(WorldConstants.LocalIndex(x, y, z)) : 0;

                // Player-painted design (#819): the shape descriptor's design bits reference a paint-atlas
                // tile. Painted faces take their UVs from that atlas and render in submesh 2 (the paint
                // material) — every face of the block carries the design, cubes and shapes alike. Dye/flora
                // tint modes are suppressed on painted faces: the design IS the surface. An unresolved id
                // (design not yet arrived / wiped) renders as the plain block, so nothing ever flashes pink.
                int designId = 0;
                Rect designRect = default;
                if (designUv != null && !transparent && ShapeCode.DesignOf(shapeDesc) is var did && did != 0
                    && designUv(did) is { } dRect)
                {
                    designId = did;
                    designRect = dRect;
                }

                if (!ShapeCode.IsCube(shapeDesc))
                {
                    if (water.WetForm(wx, wy, wz))
                    {
                        build.EmitWetCellWater(x, y, z, wx, wy, wz, form: true); // #4708: a stair or a fence standing in the pond
                    }

                    // ChunkMesher.CellKinds.cs: the shape's own geometry and collider, a flower pot's flower (#809).
                    AddShapedCell(data, build, new MeshCell(x, y, z, wx, wy, wz, id, uv, matR, matG, emission, animCode, dyed, dye, floraTinted, speciesTint),
                        tf, shapeDesc, designId, designRect, isWood, transparent, leafFlag, paint);
                    continue;
                }

                // Staged crowns (GameLook.StagedCrowns): a crown cell is RECORDED here for CrownClusters, which draws it near
                // the camera as a cluster of small cubes with real gaps (a cell with a face toward the open a dense
                // cluster, a cell inside the crown a twig and a few cubes); the cube path below meshes the cell's closed
                // far picture as usual. Display only: the cell stays a leaf block. Recorded only where the clusters run
                // (recordCrowns); on Potato, with nothing to record or form, the cell takes the plain cube path.
                if (foliage && atlas != null && designId == 0 && GameLook.StagedCrowns && (recordCrowns || recordPlants || crownForms))
                {
                    bool clInner = true;
                    float clSky = 0f;
                    uint clOpen = 0u; // on Medium the faces that look into air (CrownCell.OpenFaces)
                    for (int clF = 0; clF < Faces.Length; clF++)
                    {
                        var clDir = Faces[clF];
                        var clNb = worldBlock(wx + clDir.X, wy + clDir.Y, wz + clDir.Z);
                        if (!traits.Has(clNb, TraitFoliage))
                        {
                            clInner = false;
                            float clFaceSky = light.Skylight(wx + clDir.X, wy + clDir.Y, wz + clDir.Z);
                            clSky = Mathf.Max(clSky, clFaceSky);
                            clOpen |= build.RecordTufts && clNb.IsAir ? CrownCell.OpenFace(clF, clFaceSky) : 0u;
                        }
                    }

                    if (clInner)
                    {
                        clSky = light.Skylight(wx, wy + 1, wz);
                    }

                    int clHash = unchecked(wx * 92837111 ^ wy * 689287499 ^ wz * 283923481);
                    Color clTint = dyed ? dye : floraTinted ? speciesTint : Color.black;

                    // Crown forms: a needle cell is a bough cut to the tree's cone, a frond cell a long frond.
                    byte clForm = 0, clFormVariant = 0;
                    float clYaw = 0f;
                    if (crownForms)
                    {
                        CrownShapeOf(traits, worldBlock, id, wx, wy, wz, out clForm, out clFormVariant, out clYaw);
                    }

                    // A giant conifer is told from the other giants by its whole crown: boughs and a spire (ChunkMesher.CrownGiants.cs).
                    if (recordCrowns && id.Value == traits.GiantLeavesOf())
                    {
                        build.GiantConifers.ShapeOf(wx, wy, wz, ref clForm, ref clFormVariant, ref clYaw);
                    }

                    if (recordCrowns)
                    {
                        data.CrownCells.Add(new CrownCell
                        {
                            Local = new Vector3(x, y, z), Hash = clHash, Inner = clInner, Tint = clTint, TintMode = floraFlag,
                            Sky = clSky, Light = light.BlockLightAt(wx, wy + 1, wz), LightDir = light.BlockLightDirAt(wx, wy + 1, wz),
                            Tile = uv.center, Metal = matG, Emission = emission,
                            Form = clForm, Variant = clFormVariant, Yaw = clYaw,
                            OpenFaces = clForm != 0 ? 0u : clOpen,
                        });
                    }

                    // Crown vines: strands hang from the underside of a crown — the vines of the concept
                    // pictures' trees. Display only: no block, no collision, nothing in the world's data. Where the
                    // cell under a crown cell is air, about one in six grows a strand one to three cells long (as far
                    // as the air reaches), drawn by PlantBodies near the camera as the body of the hanging kelp (a stem
                    // with leaves), in that species' colour on this world. There is no far picture: beyond the plants'
                    // range the strands fade out. Never under leaves a player placed: a built canopy stays as built.
                    ushort vine = recordPlants && GameLook.CrownVines && floraTint != null && !chunk.IsEditedLocal(WorldConstants.LocalIndex(x, y, z))
                        ? traits.VineOf() : (ushort)0;
                    if (vine != 0 && worldBlock(wx, wy - 1, wz).IsAir)
                    {
                        uint vh = unchecked((uint)clHash * 2654435761u);
                        if ((vh >> 8) % 6u == 0u && !BlossomVineNear(traits, worldBlock, wx, wy - 1, wz))
                        {
                            int length = 1 + (int)((vh >> 16) % 3u);
                            Color vineTint = floraTint(new BlockId(vine));
                            for (int k = 1; k <= length && worldBlock(wx, wy - k, wz).IsAir; k++)
                            {
                                bool more = k < length && worldBlock(wx, wy - k - 1, wz).IsAir;
                                data.PlantCells.Add(new PlantCell
                                {
                                    Local = new Vector3(x, y - k, z), Block = vine,
                                    Hash = unchecked((wx * 92837111) ^ ((wy - k) * 689287499) ^ (wz * 283923481)),
                                    Column = unchecked((wx * 668265263) ^ (wz * 1013904223)),
                                    Tint = vineTint, Accent = 0, Size = 1f,
                                    Sky = light.Skylight(wx, wy - k, wz), Light = light.BlockLightAt(wx, wy - k, wz), Emission = 0.25f,
                                    // A species without a colour on this world (black = "none") wears its tile's own.
                                    Flags = (byte)(PlantCell.Hanging | (more ? PlantCell.Continues : 0)
                                        | (vineTint == Color.black ? PlantCell.OwnColour : 0)),
                                });
                            }
                        }
                    }

                    // Crown far forms (ChunkMesher.CrownFar.cs): a needle or frond cell with its own crown form is, beyond
                    // the clusters' range, that form's far form instead of the block shell. Its collider faces are the
                    // shell's (the same rule as the face loop below). A cell inside the crown too: the near clusters draw
                    // it as well, and the gaps between the outer boughs show it — on Medium and High. On Low it draws
                    // nothing: the outer cells' forms close the crown around it, and a shell cell beside it still draws its
                    // face toward it (CrownFarFormedAt), so no face goes missing.
                    if (clForm != 0 && CrownFarForms.Has(clForm))
                    {
                        for (int cf = 0; cf < Faces.Length; cf++)
                        {
                            int cfx = wx + Faces[cf].X, cfy = wy + Faces[cf].Y, cfz = wz + Faces[cf].Z;
                            if (collidable && (traits.OpensFoliageFace(worldBlock(cfx, cfy, cfz)) || build.ShapedNeighbourOpens(cfx, cfy, cfz))
                                && !build.FormOnlyOpens(cfx, cfy, cfz))
                            {
                                colliderFaces[WorldConstants.LocalIndex(x, y, z)] |= (byte)(1 << cf);
                            }
                        }

                        if (!clInner || crownFarTier == GameLook.CrownFarAll)
                        {
                            AddShapedBlock(verts, tris, colliderTris, colliderVerts, colors, uvs, tangents, skyUv, leafUv, blockLight, blockLightDir,
                                0, 0, ShapeCode.UpPlusY, new Vector3(x, y, z), uv, matR, matG, emission, clTint, floraFlag, clSky,
                                light.BlockLightAt(wx, wy + 1, wz), light.BlockLightDirAt(wx, wy + 1, wz), leafCode: LeafCodeCrown,
                                cluster: CrownFarFaces(clForm, build.GiantConifers.FarVariant(id, wx, wy, wz, clForm, clFormVariant), CrownFarYaw(clForm, clYaw, clHash)));
                        }

                        continue;
                    }
                }

                if (body != CrownBodyKind.None && recordCrowns)
                {
                    RecordCrownBody(data, build, body, new MeshCell(x, y, z, wx, wy, wz, id, uv, matR, matG, emission, animCode, dyed, dye, floraTinted, speciesTint), floraFlag);
                }

                // Per-side tiles of a plain cube (#2124): a machine keeps its picture on its FRONT and wears a casing on
                // its other sides, a crate gets a lid. The front is the face stored in the cell's descriptor or — for a
                // generated / pre-#2124 cell, which stores none — the side that looks into the open (CubeFacing.DeriveFront),
                // so a vendor against a station wall faces the room. A painted design still wins over all of it.
                var cubeTiles = atlas != null && designId == 0 ? ShapeFaceTextures.CubeTilesFor(content, id) : null;
                int front = -1;
                if (cubeTiles != null && cubeTiles.Facing)
                {
                    front = CubeFacing.FrontOf(shapeDesc);
                    if (front < 0)
                    {
                        front = OpenFront(build, wx, wy, wz);
                    }
                }

                // Device forms, ChunkMesher.DeviceForms.cs: a device with a form is drawn from the form's boxes instead of its six
                // cube faces (a painted design keeps the cube). #3964 terrain forms (ChunkMesher.TerrainForms.cs): a natural terrain
                // cell drawn as its form. Both record their collider faces with the cube loop's rule below, so the collision body is
                // the cube of today (ChunkMesher.CellKinds.cs); a terrain form over its budget falls through to the cube path.
                var dfInfo = deviceForms && designId == 0 && !transparent ? traits.DeviceFormOf(id) : null;
                if (dfInfo != null)
                {
                    if (water.WetForm(wx, wy, wz))
                    {
                        build.EmitWetCellWater(x, y, z, wx, wy, wz, form: true); // #4708: a lamp under water
                    }

                    AddFormedDevice(data, build, new MeshCell(x, y, z, wx, wy, wz, id, uv, matR, matG, emission, animCode, dyed, dye, floraTinted, speciesTint),
                        dfInfo, new CubeLook(hasCap, capUv, uvRot, cubeTiles, front, floraFlag, leafFlag, dyed ? dye : painted ? paint : speciesTint),
                        collidable);
                    continue;
                }

                if (terrFormed && designId == 0 && !transparent
                    && AddTerrainCell(data, build, terrainCtx,
                        new MeshCell(x, y, z, wx, wy, wz, id, uv, matR, matG, emission, animCode, dyed, dye, floraTinted, speciesTint),
                        new CubeLook(hasCap, capUv, uvRot, cubeTiles, front, floraFlag, leafFlag, dyed ? dye : painted ? paint : speciesTint),
                        collidable))
                {
                    continue;
                }

                // Edge bevel (T0): plain opaque cubes get their exposed convex edges chamfered. Fluids, glass/
                // fields, flora + foliage keep hard edges (their shaders/geometry are special). openMask marks
                // which of the 6 faces are exposed — used to inset only the beveled edges + emit chamfers/corners.
                // #3085: a cutout cube too — a chamfer strip would sample its rails' edge texels across the gaps. #4724: a crown body too.
                bool bevel = BevelAmount > 0f && atlas != null && !transparent && !isFlora && !isWood && !foliage && !cutoutCube && body == CrownBodyKind.None
                    && (tf & (TraitWater | TraitLava | TraitFire)) == 0
                    && designId == 0; // painted cubes keep hard edges — the bevel strips would sample the design edge texels
                int openMask = 0;
                if (bevel)
                {
                    for (int bf = 0; bf < Faces.Length; bf++)
                    {
                        var bd = Faces[bf];
                        // MUST agree with drawFace below: a face that is drawn but not "open" here gets no
                        // chamfer while its neighbouring face is still inset → a BevelAmount-wide slit along the
                        // edge you can look through (#1459: torches, plants, ladders, leaves beside a wall).
                        if (BevelFaceOpen(build, wx + bd.X, wy + bd.Y, wz + bd.Z, bf))
                        {
                            openMask |= 1 << bf;
                        }
                    }
                }

                for (int f = 0; f < Faces.Length; f++)
                {
                    var dir = Faces[f];
                    int nx = wx + dir.X, ny = wy + dir.Y, nz = wz + dir.Z;
                    var nb = worldBlock(nx, ny, nz);
                    // Opaque blocks hide faces behind solid neighbours but still draw faces behind glass/
                    // fields (so you see the wall through the window). See-through blocks only draw their
                    // faces toward open air — that culls glass↔glass seams + the hidden side against a wall.
                    // Foliage is meshed as a thin shell (culled against its own kind), so the cutout holes in
                    // the near leaf faces show the sky/world BEHIND the tree — a clearly see-through crown,
                    // not a dense volume whose holes just reveal more leaves.
                    //
                    // A FLORA/FOLIAGE neighbour never seals an opaque block's face: cross-plants are thin
                    // billboards, tree crowns are cutout shells, and SOLID flora (cactus/puffball/crystal) is a
                    // rounded shaped block that doesn't fill the cell's corners — none of them cover the ground/
                    // wall behind. Dropping this (batch 27afca87) culled the ground top UNDER every plant →
                    // see-through white holes ("the transparent plant floor"; solid-flora domes left white
                    // corner slivers). The same goes for SLIM PROPS (torch/lantern/ladder): they mesh their own
                    // slim geometry and never fill the cell, so a wall must keep its face (and collider face)
                    // behind them — otherwise placing a torch opened an x-ray hole into the world (#1031).
                    // Mirror AoOccluder's non-occluder set exactly (flora + foliage + slim props). Foliage's
                    // OWN faces stay a thin shell — the `foliage` branch draws toward air/glass only, so it still
                    // culls against opaque AND its own kind. (Solid flora meshes its own shape and never reaches
                    // this loop, so it needs no branch here — only its opaque NEIGHBOURS must keep their faces.)
                    //
                    // See-through blocks additionally require that "air" to be LOADED (#987): a face toward a
                    // chunk we simply don't have would draw a water/glass pane into the void at the streamed
                    // region's edge. Opaque blocks deliberately keep theirs — culling those would turn the edge
                    // of the loaded world see-through instead of closing it off with an ordinary wall.
                    // #1902: water also faces a dry bank plant, and never a wet one (its cell draws the water itself).
                    // #2134: the dense gas also faces the light gas over it (the gas never faces the dense gas — one face each).
                    // #2379 (Screelit): foliage also faces a neighbour that does not fill its cell — a fruit or a berry
                    // hanging under the crown, any cross-billboard plant, a torch/lantern/ladder. Those used to count as
                    // "its own kind", so the leaf face toward them was culled and the hollow crown shell opened onto
                    // the sky behind the fruit (an x-ray hole). Crown cells still cull against each other.
                    // #3085: a cutout cube (the energy fence) faces everything an opaque cube faces EXCEPT its own kind: a
                    // row of fence blocks is one plane of rails and beams on each side, not a stack of inner faces seen
                    // through the gaps.
                    bool drawFace = transparent
                        ? (isWater
                            ? water.OpenForWaterBlock(nb, nx, ny, nz) || (isDenseGas && (traits.FlagsOf(nb) & (TraitGas | TraitDenseGas)) == TraitGas)
                            : nb.IsAir && water.Loaded(nx, ny, nz))
                        : foliage ? traits.OpensFoliageFace(nb)
                        : cutoutCube ? traits.ExposesOpaqueFace(nb) && !traits.Has(nb, TraitCutoutCube)
                        : traits.ExposesOpaqueFace(nb);

                    // A non-cube SHAPED neighbour doesn't fill its cell, so it can't seal this face — draw toward
                    // it (otherwise a cube beside a sphere/ramp would leave a hole). Only checked when the face
                    // would otherwise be culled, so chunks with no shapes pay nothing. #4708: water faces it only while it
                    // stands dry; a form in the water draws the water of its own cell.
                    if (!drawFace && (isWater ? build.DryFormOpensWater(nx, ny, nz) : build.NeighbourOpens(body, foliage || transparent, nx, ny, nz)
                        && (foliage || transparent || !build.FormSeals(nx, ny, nz, f)))) // ChunkMesher.FormSides.cs
                    {
                        drawFace = true;
                    }

                    // Crown far forms, ChunkMesher.CrownFar.cs: a needle or frond neighbour that draws its far
                    // form no longer fills its cell, so a crown shell cell beside it draws the face between them.
                    if (!drawFace && foliage && crownForms && (CrownFarFormedAt(traits, worldBlock, nb, nx, ny, nz) || build.GiantConifers.FormedAt(nb, nx, ny, nz)))
                    {
                        drawFace = true;
                    }

                    drawFace &= !traits.IsCaplessSill(id, dir.Y); // #3220: the open lift gate has no lid
                    drawFace &= !(burning && FireBodyHides(build, fuel, nb, nx, ny, nz)); // #4519: charred body behind charred body

                    // A submerged cell of another fluid (the same fluid sits directly above it) must NOT draw its vertical
                    // SIDE faces: they'd paint the surface-looking tile onto an edge below the surface (B43). Water did the same
                    // until #4728; its sides look like water now, and without them one looked past a lake at its bed.
                    if (drawFace && dir.Y == 0 && (tf & TraitFluid) != 0 && !isWater && !isFallingLava
                        && worldBlock(wx, wy + 1, wz).Value == id.Value)
                    {
                        drawFace = false;
                    }

                    // #4728: the open side of a layer below the top one. None toward a machine or a trapdoor the water stands around:
                    // it takes no water in, and would stand in a box of four walls on the bed.
                    bool calmSide = isUnderWater && !isFallingWater && dir.Y == 0;
                    drawFace &= !(calmSide && build.ClosedUnderWater(nx, ny, nz));

                    if (!drawFace)
                    {
                        // #2984 (Lyxette's pond on a clear-glass floor): a see-through solid draws its faces only toward
                        // air, but the collision face must not follow the picture — under water, a torch or a plant the
                        // glass top was neither drawn nor collided, and the player sank through the floor. Collide
                        // toward every neighbour that does not hold the player up itself (no collider, or a plant/prop
                        // that never fills its cell); glass beside glass or a wall still gets no inner face.
                        if (collidable && (transparent || cutoutCube) && !isWater && !nb.IsAir && SeeThroughNeighbourOpensCollider(traits.FlagsOf(nb))) // #3174: a closed gate beside an open one
                        {
                            colliderFaces[WorldConstants.LocalIndex(x, y, z)] |= (byte)(1 << f);
                        }

                        continue; // face hidden
                    }

                    float s = FaceShade(f);
                    // With an atlas the lit shader does the directional shading, so the vertex colour
                    // carries material params instead: r=gloss, g=metal, b=per-vertex shade×AO (soft contact
                    // shadows in crevices). Without one, fall back to the flat palette colour × shade × AO.
                    // See-through blocks (glass/water) skip AO so the water/energy shaders read a clean shade.
                    Vector4 ao = transparent ? Vector4.one : occlusion.FaceAo(wx, wy, wz, f);
                    Color c0, c1, c2, c3;
                    if (atlas != null)
                    {
                        c0 = new Color(matR, matG, s * ao.x, emission);
                        c1 = new Color(matR, matG, s * ao.y, emission);
                        c2 = new Color(matR, matG, s * ao.z, emission);
                        c3 = new Color(matR, matG, s * ao.w, emission);
                    }
                    else
                    {
                        c0 = new Color(baseColor.r * s * ao.x, baseColor.g * s * ao.x, baseColor.b * s * ao.x, 1f);
                        c1 = new Color(baseColor.r * s * ao.y, baseColor.g * s * ao.y, baseColor.b * s * ao.y, 1f);
                        c2 = new Color(baseColor.r * s * ao.z, baseColor.g * s * ao.z, baseColor.b * s * ao.z, 1f);
                        c3 = new Color(baseColor.r * s * ao.w, baseColor.g * s * ao.w, baseColor.b * s * ao.w, 1f);
                    }

                    // Bevel cubes inset each exposed convex edge of the face by BevelAmount (edges against a
                    // solid neighbour stay flush → no gap); the chamfer strips + corners are added after the loop.
                    Vector3[] bevelQuad = bevel ? BevelInsetQuad(new Vector3(x, y, z), f, openMask) : null;

                    // Water SURFACE cells (#658): drop the top face by WaterSurfaceInset and shorten the exposed
                    // side faces to match, so shallow/standing water sits visibly IN the terrain hollow instead
                    // of ending flush with the bank like a glass cube. Bottom face stays flush; submerged cells
                    // (water above) keep the full cube, calm sides (#4728) and falling flanks alike, so the layers meet
                    // without a gap. Water never bevels, so bevelQuad is free here.
                    if (isWaterSurface && dir.Y >= 0)
                    {
                        bevelQuad = WaterSurfaceQuad(new Vector3(x, y, z), f);
                    }
                    // Top/bottom faces take the block's cap tile when it has one (log end grain, #837). A cube with
                    // per-side tiles takes its side's tile (#2124); its top picture turns to stand upright for someone
                    // in front of the block.
                    Rect faceUv = hasCap && dir.Y != 0 ? capUv : uv;
                    bool ownTile = !(hasCap && dir.Y != 0);
                    int faceRot = dir.Y != 0 ? uvRot : 0;
                    if (cubeTiles != null)
                    {
                        ushort sideSlot = cubeTiles.SlotOf(CubeFacing.SideOf(f, front));
                        if (sideSlot != 0)
                        {
                            faceUv = atlas.TileUv(sideSlot);
                            ownTile = false;
                        }

                        if (f == 0 && front >= 0)
                        {
                            faceRot = CubeFacing.TopUvTurns(front);
                        }
                    }

                    AddFace(verts, designId != 0 ? trisP : calmSide ? build.LowerSides : transparent ? trisT : tris, colors, uvs, tangents, new Vector3(x, y, z), f,
                        c0, c1, c2, c3, designId != 0 ? designRect : faceUv,
                        designId != 0 ? 0 : faceRot, bevelQuad); // rotate only top/bottom faces — sides keep their up-orientation (painted faces never rotate)
                    data.MarkRelief(verts.Count - 4, designId == 0 && !transparent && (body == CrownBodyKind.None || !ownTile) ? traits.ReliefOf(id) : 0f); // #3055
                    if (collidable && !build.DrawnOnly(body, nb, nx, ny, nz)) // Device forms: a face drawn only toward a formed device adds no collider face
                    {
                        // Recorded as a direction bit; the greedy pass after the loop merges these into big
                        // rectangles. Uses the FULL unit face (not the bevel-inset quad the render mesh may
                        // use) — the bevel is render-only decoration, the block still occupies its whole cell.
                        colliderFaces[WorldConstants.LocalIndex(x, y, z)] |= (byte)(1 << f);
                    }

                    float sky = light.Skylight(nx, ny, nz); // soft sky-occlusion (cave mouths feather, deep stays dark)
                    // mode 5 = animated molten lava surface; mode 6 = falling-lava flank (vertical hot streak).
                    // Painted faces force mode 0 — a dye tint (mode 3) would luminance-recolour the design.
                    float faceMode = designId != 0 ? 0f : isLavaSurface ? 5f : (isFallingLava && dir.Y == 0) ? 6f : floraFlag;
                    if (designId == 0 && ownTile)
                    {
                        faceMode += animCode; // #1957 — only a face that shows the block's own tile
                    }

                    Vector3 faceBl = light.BlockLightAt(nx, ny, nz);
                    if (transparent && !isWater)
                    {
                        faceBl = light.LampBehindPane(wx, wy, wz, dir);
                    }

                    // #1701: a FLUID's top face lights per CORNER, not per face. Every other block gets its
                    // edges feathered by per-vertex AO, but transparent faces skip AO entirely and took one
                    // skylight + one block-light value for all four vertices — invisible on a textured wall,
                    // glaring on a wide flat water surface, which then read as a grid of block-sized tiles with
                    // hard borders (a player photographed exactly that in a torch-lit moat). Averaging the four
                    // cells that meet at each corner makes neighbouring faces agree along their shared edge, so
                    // the plane lights as one surface. Fluid tops take skylight per corner too; opaque faces smooth
                    // their block light per corner since #2881 (AddFaceCornerBlockLight).
                    bool cornerLit = dir.Y == 1 && (isWaterSurface || isLavaSurface);
                    if (cornerLit)
                    {
                        // Corner offsets follow FaceQuad's +Y order: (0,0) (0,1) (1,1) (1,0).
                        light.AddCornerLight(skyUv, blockLight, wx, ny, wz, 0, 0, faceMode);
                        light.AddCornerLight(skyUv, blockLight, wx, ny, wz, 0, 1, faceMode);
                        light.AddCornerLight(skyUv, blockLight, wx, ny, wz, 1, 1, faceMode);
                        light.AddCornerLight(skyUv, blockLight, wx, ny, wz, 1, 0, faceMode);
                    }
                    else
                    {
                        AddFaceSky(skyUv, build, !transparent, wx, wy, wz, f, sky, faceMode); // corner by corner (ChunkMesher.SkyCorners.cs)
                        // Coloured block-light reaching the air cell this face looks into (same cell the skylight
                        // samples) — placed lights illuminate the wall regardless of sun/skylight. A chunk with no
                        // light nearby has no field and keeps the flat (all-zero) value without the corner probes.
                        if (blockLightField != null && !transparent && blockLightField.NearLit(nx, ny, nz))
                        {
                            occlusion.AddFaceCornerBlockLight(blockLight, wx, wy, wz, f, faceBl);
                        }
                        else
                        {
                            blockLight.Add(faceBl); blockLight.Add(faceBl); blockLight.Add(faceBl); blockLight.Add(faceBl);
                        }
                    }

                    Vector3 faceBlDir = light.BlockLightDirAt(nx, ny, nz);
                    occlusion.AddFaceLightDir(data, build.SmoothLamp && !transparent, wx, wy, wz, f, faceBlDir); // corner by corner like the light itself
                    // Water top faces carry the water-body data instead of the (always-zero-for-water)
                    // flora tint; only the transparent shader ever reads these vertices. Every channel is
                    // CORNER-smoothed (x = 1 + open, y = foam, z = brook along X, w = brook along Z) so the
                    // look blends seamlessly across neighbouring blocks. Until #1749 the mode and flow axis
                    // were per-face hard branches, and a body of varying width — or one full of reeds — drew
                    // a mosaic of ripple directions and brightness steps.
                    if (isGas || (isWater && traits.GlowsStill(id)))
                    {
                        // #2128: mode 5 → the transparent shader's gas haze (no waves, foam, reflection or depth blue);
                        // #2134: mode 6 → the dense gas under it; #3335/#3644: mode 7 → milky, glowing Ressaw or red fluid (ChunkMesher.Ressaw.cs).
                        var gas = new Vector4(isGas ? (isDenseGas ? 6f : 5f) : MilkyLiquidMode, 0f, 0f, 0f);
                        leafUv.Add(gas); leafUv.Add(gas); leafUv.Add(gas); leafUv.Add(gas);
                    }
                    else if (isWaterSurface && dir.Y == 1)
                    {
                        // Corner offsets follow FaceQuad's +Y order: (0,0) (0,1) (1,1) (1,0).
                        leafUv.Add(build.WaterCorner(id, wx, wy, wz));
                        leafUv.Add(build.WaterCorner(id, wx, wy, wz + 1));
                        leafUv.Add(build.WaterCorner(id, wx + 1, wy, wz + 1));
                        leafUv.Add(build.WaterCorner(id, wx + 1, wy, wz));
                    }
                    else if (isFallingWater && dir.Y == 0)
                    {
                        AddWaterMode(leafUv, FallingWaterMode);
                    }
                    else if (calmSide && designId == 0)
                    {
                        AddWaterMode(leafUv, LowerSideMark);
                    }
                    else
                    {
                        var tint = designId != 0 ? Color.black : dyed ? dye : painted ? paint : speciesTint;
                        var leaf = new Vector4(body != CrownBodyKind.None && !ownTile ? 0f : leafFlag, tint.r, tint.g, tint.b); // the gills under a cap are one closed face
                        leafUv.Add(leaf); leafUv.Add(leaf); leafUv.Add(leaf); leafUv.Add(leaf);
                    }

                    if (hull != null && f == 1 && designId == 0 && hull.WearsHullBelow(wx, wy, wz))
                    {
                        WearHullPlate(data, build, faceUv, paintTint); // the belly under a room's floor, ChunkMesher.HullDetail.cs
                    }

                    if (ventOpen && f == 0 && designId == 0)
                    {
                        OpenVentTop(data, new Vector3(x, y, z), traits.ReliefOf(id));
                    }

                    // Ship hull greeble (T2): a sparse set of raised, slightly darker plating panels on exposed
                    // hull faces so ships read as "built" rather than bare cubes. Ship/structure context only
                    // (paintTint != null), render-only, deterministic per world cell + face. Density/size tunable.
                    // #4764: a ship with raised plates (ChunkMesher.HullDetail.cs) has none of these; it keeps them on Potato.
                    if (paintTint != null && (tf & TraitIronWall) != 0 && (hull == null || hull.FlatPanels) && GreebleAt(wx, wy, wz, f))
                    {
                        var gTint = dyed ? dye : painted ? paint : speciesTint;
                        var gLeaf = new Vector4(leafFlag, gTint.r, gTint.g, gTint.b);
                        AddGreeblePanel(verts, tris, colors, uvs, tangents, skyUv, leafUv, blockLight, blockLightDir,
                            new Vector3(x, y, z), f, uv, matR, matG, s, emission, sky, faceMode, gLeaf, faceBl, faceBlDir);
                    }
                }

                // Bevel chamfer strips (per exposed convex edge) + corner triangles (per exposed convex
                // corner), render-only. Attributes are a representative snapshot of the block, the light that of the
                // faces a strip lies between (ChamferLight). Skipped for the collider (tiny inset).
                if (bevel)
                {
                    var bevTint = dyed ? dye : painted ? paint : speciesTint;
                    var bevLeaf = new Vector4(0f, bevTint.r, bevTint.g, bevTint.b); // not foliage-cutout
                    // A cube with a casing (#2124) chamfers its edges in the casing, not in the picture on its front.
                    ushort bevSlot = cubeTiles != null ? cubeTiles.SlotOf(FaceSide.Side) : (ushort)0;
                    EmitBevel(verts, tris, colors, uvs, tangents, skyUv, leafUv, blockLight, blockLightDir,
                        new Vector3(x, y, z), openMask, bevSlot != 0 ? atlas.TileUv(bevSlot) : uv, matR, matG, emission, floraFlag, bevLeaf,
                        light, ChamferSky.For(build, light, wx, wy, wz), new Vector3i(wx, wy, wz),
                        BevelCapMask(build, terrainCtx, designUv, wx, wy, wz, openMask)); // #4358, ChunkMesher.BevelCaps.cs
                }

                // The geyser's rim and shaft in the opening of the ground's top face (ChunkMesher.VentForm.cs).
                if (ventOpen && designId == 0)
                {
                    AddVentForm(data, build, new MeshCell(x, y, z, wx, wy, wz, id, uv, matR, matG, emission, animCode, dyed, dye, floraTinted, speciesTint),
                        new CubeLook(hasCap, capUv, uvRot, cubeTiles, front, floraFlag, leafFlag, dyed ? dye : painted ? paint : speciesTint));
                }
            }

            AddHullDetails(data, build, paintTint); // #4763, #4764
            AddStandingBells(data, build, paintTint); // #4891, ChunkMesher.StandingBells.cs
            build.GiantConifers.AddCaps(data); // boughs around a giant conifer's bare top, before the normals are worked out

            // Flat per-face normals + bounds computed analytically here (every face owns its own
            // unwelded vertices, so each vertex normal is just its triangle's geometric normal — this
            // reproduces what Mesh.RecalculateNormals did for this mesh). Doing it as pure data, instead
            // of the main-thread-only Mesh.RecalculateNormals/RecalculateBounds, both saves that work and
            // lets the whole build move onto a worker thread later (A2).
            // Collider greedy pass: merge the recorded per-cell face bits into maximal rectangles per
            // direction + slice, emitted into the collider's OWN vertex list. Because the bits were set at
            // exactly the spots the old code emitted a per-face collider quad, the merged mesh covers the
            // identical surface — just with far fewer triangles to cook/bake.
            EmitFormColliderRuns(build.FormRuns, colliderVerts, colliderTris); // slopes, slabs and panels, ChunkMesher.FormSides.cs
            EmitGreedyColliderFaces(colliderFaces, colliderVerts, colliderTris, n);

            build.PlaceLowerSides(); // #4728
            var normals = data.Normals;
            for (int i = 0; i < verts.Count; i++)
            {
                normals.Add(default);
            }

            AccumulateFlatNormals(verts, tris, normals);
            AccumulateFlatNormals(verts, trisT, normals);
            AccumulateFlatNormals(verts, trisP, normals);
            data.Bounds = ComputeBounds(verts, n);
            data.ColliderBounds = ComputeBounds(colliderVerts, n);

            // Interleave the per-attribute lists into the compact GPU vertex layout (#966). Done HERE, on the
            // build (worker) thread, because it is pure struct maths — doing it in ToMeshes would put a
            // per-vertex loop back on the main thread right next to the upload.
            data.ColliderHash = ChunkMeshData.HashCollider(colliderVerts, colliderTris); // #1529: on the worker
            // #1823: which faces see each other through non-opaque cells — the visibility walk's input. A cell blocks
            // sight only as a plain opaque cube: air, glass, fluids, flora, foliage, props and shaped blocks let it through.
            data.Connectivity = BlocksBeyondTheStars.Client.ChunkVisibility.ComputeConnectivity(build.BlocksSightFn);
            build.End(); // the reused context must not keep this build's chunks alive
            data.Pack();

            // Return plain data — the Unity Mesh upload happens in ChunkMeshData.ToMeshes() on the main thread.
            return data;
        }

        /// <summary>Greedy-merges the recorded collider face bits into maximal axis-aligned rectangles, one
        /// direction + slice at a time (classic voxel greedy meshing — but collider-only: the collision mesh
        /// carries no UVs/AO, so merging is lossless there while the render mesh keeps its per-face attributes).
        /// Corner order per direction mirrors <see cref="FaceQuad"/>, so windings/outward normals match the
        /// per-face quads this replaces.</summary>
        private static void EmitGreedyColliderFaces(byte[] faces, List<Vector3> colliderVerts, List<int> colliderTris, int n)
        {
            var mask = _colliderMaskScratch ??= new bool[n * n];
            for (int f = 0; f < 6; f++)
            for (int a = 0; a < n; a++)
            {
                // Slice mask over the two in-plane axes: u/v = (x,z) for ±Y, (y,z) for ±X, (x,y) for ±Z.
                bool any = false;
                for (int v = 0; v < n; v++)
                for (int u = 0; u < n; u++)
                {
                    int x = f < 2 ? u : f < 4 ? a : u;
                    int y = f < 2 ? a : f < 4 ? u : v;
                    int z = f < 4 ? v : a;
                    bool set = (faces[WorldConstants.LocalIndex(x, y, z)] & (1 << f)) != 0;
                    mask[u + v * n] = set;
                    any |= set;
                }

                if (!any)
                {
                    continue;
                }

                for (int v = 0; v < n; v++)
                for (int u = 0; u < n; u++)
                {
                    if (!mask[u + v * n])
                    {
                        continue;
                    }

                    // Grow the widest run along u, then extend it down v while every row stays full.
                    int w = 1;
                    while (u + w < n && mask[u + w + v * n])
                    {
                        w++;
                    }

                    int h = 1;
                    while (v + h < n)
                    {
                        bool full = true;
                        for (int k = 0; k < w; k++)
                        {
                            if (!mask[u + k + (v + h) * n])
                            {
                                full = false;
                                break;
                            }
                        }

                        if (!full)
                        {
                            break;
                        }

                        h++;
                    }

                    for (int dv = 0; dv < h; dv++)
                    for (int du = 0; du < w; du++)
                    {
                        mask[u + du + (v + dv) * n] = false;
                    }

                    EmitColliderRect(colliderVerts, colliderTris, f, a, u, v, w, h);
                    u += w - 1; // the whole run is consumed
                }
            }
        }

        /// <summary>Emits one merged collider rectangle: cells [u,u+w)×[v,v+h) of slice <paramref name="a"/>
        /// in face direction <paramref name="f"/>. Corner order matches <see cref="FaceQuad"/> for the unit
        /// case, so the geometric normal points outward exactly like the per-face quads did.</summary>
        private static void EmitColliderRect(List<Vector3> colliderVerts, List<int> colliderTris, int f, int a, int u, int v, int w, int h)
        {
            float u0 = u, u1 = u + w, v0 = v, v1 = v + h;
            float p = a + (f == 0 || f == 2 || f == 4 ? 1f : 0f); // positive directions sit on the far cell plane
            int baseIdx = colliderVerts.Count;
            switch (f)
            {
                case 0: // +Y (u=x, v=z)
                    colliderVerts.Add(new Vector3(u0, p, v0)); colliderVerts.Add(new Vector3(u0, p, v1));
                    colliderVerts.Add(new Vector3(u1, p, v1)); colliderVerts.Add(new Vector3(u1, p, v0));
                    break;
                case 1: // -Y (u=x, v=z)
                    colliderVerts.Add(new Vector3(u0, p, v1)); colliderVerts.Add(new Vector3(u0, p, v0));
                    colliderVerts.Add(new Vector3(u1, p, v0)); colliderVerts.Add(new Vector3(u1, p, v1));
                    break;
                case 2: // +X (u=y, v=z)
                    colliderVerts.Add(new Vector3(p, u0, v0)); colliderVerts.Add(new Vector3(p, u1, v0));
                    colliderVerts.Add(new Vector3(p, u1, v1)); colliderVerts.Add(new Vector3(p, u0, v1));
                    break;
                case 3: // -X (u=y, v=z)
                    colliderVerts.Add(new Vector3(p, u0, v1)); colliderVerts.Add(new Vector3(p, u1, v1));
                    colliderVerts.Add(new Vector3(p, u1, v0)); colliderVerts.Add(new Vector3(p, u0, v0));
                    break;
                case 4: // +Z (u=x, v=y)
                    colliderVerts.Add(new Vector3(u1, v0, p)); colliderVerts.Add(new Vector3(u1, v1, p));
                    colliderVerts.Add(new Vector3(u0, v1, p)); colliderVerts.Add(new Vector3(u0, v0, p));
                    break;
                default: // -Z (u=x, v=y)
                    colliderVerts.Add(new Vector3(u0, v0, p)); colliderVerts.Add(new Vector3(u0, v1, p));
                    colliderVerts.Add(new Vector3(u1, v1, p)); colliderVerts.Add(new Vector3(u1, v0, p));
                    break;
            }

            colliderTris.Add(baseIdx); colliderTris.Add(baseIdx + 1); colliderTris.Add(baseIdx + 2);
            colliderTris.Add(baseIdx); colliderTris.Add(baseIdx + 2); colliderTris.Add(baseIdx + 3);
        }

        /// <summary>Writes flat per-face normals into <paramref name="normals"/>: every face emitted by the
        /// mesher owns its own (unwelded) vertices, so a vertex's normal is simply its triangle's geometric
        /// normal. This reproduces Mesh.RecalculateNormals for this mesh exactly, but as plain data so the
        /// build can run off the main thread (no Mesh API calls).</summary>
        private static void AccumulateFlatNormals(List<Vector3> verts, List<int> tris, List<Vector3> normals)
        {
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                Vector3 nrm = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]).normalized;
                normals[i0] = nrm;
                normals[i1] = nrm;
                normals[i2] = nrm;
            }
        }

        /// <summary>Exact AABB over the chunk's vertices (replaces the main-thread-only
        /// Mesh.RecalculateBounds). Falls back to the full cube extent for an empty mesh.</summary>
        private static Bounds ComputeBounds(List<Vector3> verts, int n)
        {
            if (verts.Count == 0)
            {
                return new Bounds(new Vector3(n, n, n) * 0.5f, new Vector3(n, n, n));
            }

            Vector3 min = verts[0], max = verts[0];
            for (int i = 1; i < verts.Count; i++)
            {
                min = Vector3.Min(min, verts[i]);
                max = Vector3.Max(max, verts[i]);
            }

            return new Bounds((min + max) * 0.5f, max - min);
        }

        /// <summary>A deterministic per-cell "bell" size factor centred on 1.0 (average of two pseudo-randoms
        /// → triangular, so most plants are about normal and extremes are rare). <paramref name="salt"/> picks
        /// an independent axis (height vs width); pure function of the world cell, so all clients agree.</summary>
        private static float CrossPlantScale(int wx, int wy, int wz, int salt, float amp)
        {
            int h = unchecked((wx * 73856093) ^ (wy * 19349663) ^ (wz * 83492791) ^ (salt * 26699));
            uint u = (uint)h;
            float a = (u & 0xFFFF) / 65535f;
            float b = ((u >> 16) & 0xFFFF) / 65535f;
            float t = (a + b) * 0.5f;
            return 1f + (t - 0.5f) * 2f * amp;
        }

        /// <summary>Per-plant size factor with VISIBLE structure (#675): the plain per-cell bell hides ~2/3
        /// of plants within ±12 % and, being white noise, averages back to a uniform carpet at viewing
        /// distance. Blend the fine per-cell bell half-and-half with a COARSE bell shared by an 8×8-cell
        /// patch — meadows then form patches of tall and short growth, the scale the eye actually registers.
        /// Pure function of the world cell (like <see cref="CrossPlantScale"/>), so all clients agree.</summary>
        private static float FloraScale(int wx, int wy, int wz, int salt, float amp)
        {
            // The coarse hash ignores wy so a patch stays coherent on sloping terrain (and along a stacked
            // kelp/vine strand); pass wy = 0 for the fine term too when a roll must be per-COLUMN.
            float fine = CrossPlantScale(wx, wy, wz, salt, 1f) - 1f;                   // ±1, triangular
            float coarse = CrossPlantScale(wx >> 3, 0, wz >> 3, salt ^ 0x35, 1f) - 1f; // shared per 8×8 patch
            return 1f + (fine * 0.5f + coarse * 0.5f) * amp;
        }

        /// <summary>Rare size outliers (#675): ~5 % giants (×1.4–1.6) and ~8 % runts (×0.5–0.65).
        /// Keyed per COLUMN (no wy, no axis salt) so an outlier plant is consistently outsized in every
        /// dimension and a stacked strand (kelp/vine) is outsized as a whole, not in one odd segment.
        /// Rare-but-strong is what makes a field read as "sizes vary" — a uniform ±12 % never does.</summary>
        private static float FloraOutlier(int wx, int wz)
        {
            int h = unchecked((wx * 668265263) ^ (wz * 1013904223));
            uint u = (uint)h;
            float f = ((u >> 8) & 0xFF) / 255f;
            uint roll = u % 100u;
            if (roll < 5u)
            {
                return 1.4f + f * 0.2f;
            }

            return roll < 13u ? 0.5f + f * 0.15f : 1f;
        }

        // The three vertical plane orientations of a plant rosette (degrees around Y): 0/60/120 give six
        // half-planes of coverage, so a plant reads as a rounded 3D tuft from every angle instead of a flat cross.
        private static readonly float[] PlantPlaneAngles = { 0f, 60f, 120f };

        // #2519: the cutout codes in TEXCOORD2.x of the opaque submesh. Every code above 0.5 is alpha-clipped; the code
        // decides how the vertex moves in the wind (BbtsBlockSway in AtmosphereCommon.hlsl). All codes are exact in the
        // packed Float16 channel. Public so the EditMode tests can pin them.
        /// <summary>A tree-crown shell face: sways as one rigid piece, so a crown's leaf cubes never tear apart.</summary>
        public const float LeafCodeCrown = 1f;

        /// <summary>A rigid cutout prop (torch, lantern): clipped like foliage, never sways.</summary>
        public const float LeafCodeRigid = 2f;

        /// <summary>A cross-billboard plant: bends from its root, and stands still out of the wind (sky-light scaled —
        /// all its vertices carry the one skylight value of the plant, so the scale cannot split it).</summary>
        public const float LeafCodePlant = 3f;

        /// <summary>A cross-billboard plant the water surrounds (kelp, seagrass): bends like <see cref="LeafCodePlant"/>
        /// but is never sky-light scaled — the water above it counts as cover for the skylight, and underwater plants keep
        /// their sway (it reads as current).</summary>
        public const float LeafCodeAquatic = 4f;

        /// <summary>#2834: the accent pick an accent plant adds to its cutout code — 0.1, 0.2 or 0.3 for the first, second
        /// or third of the species' accent colours (the block shaders decode <c>round(frac × 10)</c>). Per COLUMN, so the
        /// two halves of a tall plant agree; a hash of the world column, so every client picks the same.</summary>
        /// <summary>#4012: the accent pick of a DYED accent plant (a flower from a dyed flower seed): 0.4, decoded as pick 4 —
        /// in the dye mode (3) the block shaders colour only the blossom texels with the dye (<c>BbtsDyedBlossom</c>) and keep
        /// the tile's own stem and leaves. Still inside the cutout code's ±0.5 window, with room for the 0.04 body mark.</summary>
        public const float DyedBlossomCode = 0.4f;

        public static float AccentCodeAt(int wx, int wz)
        {
            uint h = unchecked((uint)(wx * 73856093) ^ (uint)(wz * 83492791) ^ 0x2834u);
            h ^= h >> 13;
            h = unchecked(h * 0x5bd1e995u);
            h ^= h >> 15;
            return 0.1f * (1 + (int)(h % 3u));
        }

        /// <summary>Adds a leafy plant as a THREE-plane rosette of cutout quads through the cell (T3): fuller +
        /// more volumetric than the old flat cross, each plane emitted with BOTH windings (the atlas shaders cull
        /// back faces). <paramref name="lean"/> tilts the top for per-plant variation so a field doesn't look
        /// like uniform flat cards. Render-only — no collider, so small plants stay walk-through.
        /// <paramref name="heightScale"/> / <paramref name="widthScale"/> give each plant its own size;
        /// <paramref name="centerJitter"/> shifts the rosette off the cell centre and <paramref name="spinDeg"/>
        /// rotates it (#675) so a field doesn't read as identical stamps on a grid. <paramref name="leafCode"/> is the
        /// cutout code (#2519): <see cref="LeafCodePlant"/> for a plant, <see cref="LeafCodeAquatic"/> for one under water,
        /// <see cref="LeafCodeRigid"/> for a torch/lantern.</summary>
        private static void AddCrossPlant(List<Vector3> verts, List<int> tris, List<Color> colors, List<Vector2> uvs,
            List<Vector4> tangents, List<Vector2> skyUv, List<Vector4> leafUv, List<Vector3> blockLight, List<Vector3> blockLightDir, Vector3 cell, Color col, Rect uv, float sky,
            Color tint, Vector3 bl, Vector3 blDir, Vector2 lean, Vector2 centerJitter, float spinDeg,
            float heightScale = 1f, float widthScale = 1f, float tintMode = 1f, bool hanging = false, float leafCode = LeafCodePlant)
        {
            // Each plane is a vertical quad through the cell centre, its floor line along a rosette angle; the
            // width scales about the middle and is clamped inside the cell to avoid bleeding into neighbours.
            // An off-centre rosette gives back the room its offset takes (radial bound), so the floor line
            // stays inside the cell — only the existing top lean ever crosses a cell border, as before.
            // #1759: a HANGING plant is the same rosette mirrored — its root line is the cell's ceiling and the
            // tip hangs down, with the tile's root end kept at the top (the V axis flips with it).
            float half = Mathf.Clamp(PlantCardHalfWidth * widthScale, 0.18f, 0.49f);
            half = Mathf.Min(half, Mathf.Max(0.15f, 0.49f - centerJitter.magnitude));
            float cx = cell.x + 0.5f + centerJitter.x, cz = cell.z + 0.5f + centerJitter.y, cy = hanging ? cell.y + 1f : cell.y;
            var up = new Vector3(lean.x, hanging ? -heightScale : heightScale, lean.y); // top tilts by the per-plant lean
            float vRoot = hanging ? uv.yMax : uv.y, vTip = hanging ? uv.y : uv.yMax;

            foreach (float deg in PlantPlaneAngles)
            {
                float rad = (deg + spinDeg) * Mathf.Deg2Rad;
                float dx = Mathf.Cos(rad) * half, dz = Mathf.Sin(rad) * half;
                var a = new Vector3(cx - dx, cy, cz - dz);
                var b = new Vector3(cx + dx, cy, cz + dz);
                var tangent = (Vector4)((b - a).normalized);
                tangent.w = hanging ? 1f : -1f; // a hanging plane is turned over, so its handedness is too (BbtsPlantAsksAt reads the side from it)

                for (int winding = 0; winding < 2; winding++)
                {
                    int baseIdx = verts.Count;
                    if (winding == 0)
                    {
                        verts.Add(a); verts.Add(b); verts.Add(b + up); verts.Add(a + up);
                    }
                    else
                    {
                        verts.Add(b); verts.Add(a); verts.Add(a + up); verts.Add(b + up);
                    }

                    uvs.Add(new Vector2(uv.x, vRoot)); uvs.Add(new Vector2(uv.xMax, vRoot));
                    uvs.Add(new Vector2(uv.xMax, vTip)); uvs.Add(new Vector2(uv.x, vTip));
                    for (int i = 0; i < 4; i++)
                    {
                        colors.Add(col);
                        tangents.Add(tangent);
                        // Tint/anim mode: 1 = flora (species/world tint). A torch passes 7, which takes NO tint
                        // and instead makes the shader flicker its glow like a real flame.
                        skyUv.Add(new Vector2(sky, tintMode));
                        leafUv.Add(new Vector4(leafCode, tint.r, tint.g, tint.b)); // cutout code + per-species tint
                        blockLight.Add(bl); // coloured block-light reaching the plant
                        blockLightDir.Add(blDir); // matching block-light direction
                    }

                    tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                    tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
                }
            }
        }

        /// <summary>#2683: a torch or lantern fixed to a wall, or a lantern hanging from a ceiling — the cards of
        /// <see cref="LightMountGeometry"/> (the placement ghost draws the same list), each emitted with BOTH windings
        /// exactly like a <see cref="AddCrossPlant"/> plane, on its slice of the light's own tile, with the light's flame /
        /// dye mode (<paramref name="tintMode"/>) and the rigid cutout code, so it flickers, takes dye and stands still in
        /// the wind like the standing light. Render-only — no collider, a light stays walk-through.</summary>
        private static void AddLightCards(List<Vector3> verts, List<int> tris, List<Color> colors, List<Vector2> uvs,
            List<Vector4> tangents, List<Vector2> skyUv, List<Vector4> leafUv, List<Vector3> blockLight, List<Vector3> blockLightDir,
            Vector3 cell, Color col, Rect uv, float sky, Color tint, Vector3 bl, Vector3 blDir, float tintMode,
            IReadOnlyList<LightMountGeometry.Card> cards)
        {
            foreach (var card in cards)
            {
                var a = cell + new Vector3(card.A.X, card.A.Y, card.A.Z);
                var b = cell + new Vector3(card.B.X, card.B.Y, card.B.Z);
                var c = cell + new Vector3(card.C.X, card.C.Y, card.C.Z);
                var d = cell + new Vector3(card.D.X, card.D.Y, card.D.Z);
                float u0 = uv.x + (uv.width * card.U0), u1 = uv.x + (uv.width * card.U1);
                float v0 = uv.y + (uv.height * card.V0), v1 = uv.y + (uv.height * card.V1);
                var tangent = (Vector4)(b - a).normalized;
                tangent.w = -1f;

                for (int winding = 0; winding < 2; winding++)
                {
                    int baseIdx = verts.Count;
                    if (winding == 0)
                    {
                        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                    }
                    else
                    {
                        verts.Add(b); verts.Add(a); verts.Add(d); verts.Add(c);
                    }

                    // The same UV order on both windings (as the cross-billboard does), so the back reads unmirrored.
                    uvs.Add(new Vector2(u0, v0)); uvs.Add(new Vector2(u1, v0));
                    uvs.Add(new Vector2(u1, v1)); uvs.Add(new Vector2(u0, v1));
                    for (int i = 0; i < 4; i++)
                    {
                        colors.Add(col);
                        tangents.Add(tangent);
                        skyUv.Add(new Vector2(sky, tintMode));
                        leafUv.Add(new Vector4(LeafCodeRigid, tint.r, tint.g, tint.b));
                        blockLight.Add(bl);
                        blockLightDir.Add(blDir);
                    }

                    tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                    tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
                }
            }
        }

        /// <summary>Adds a non-cube building shape (sphere/dome/pyramid/ramp/…) at a cell: its own outward-faced
        /// geometry into the opaque submesh AND the collider (shape-matched collision), carrying the same
        /// per-vertex streams as a cube face so it textures, tints + lights identically. Per-face shade
        /// (vertex colour .b) comes from the face normal — top-bright/bottom-dark like cube faces — while the
        /// lit atlas shader does the main directional shading from the per-face normals.</summary>
        private static void AddShapedBlock(List<Vector3> verts, List<int> tris, List<int> colliderTris, List<Vector3> colliderVerts,
            List<Color> colors, List<Vector2> uvs, List<Vector4> tangents, List<Vector2> skyUv, List<Vector4> leafUv, List<Vector3> blockLight,
            List<Vector3> blockLightDir, int shapeIndex, int orientation, int upFace, Vector3 cell, Rect uv, float matR, float matG,
            float emission, Color tint, float tintMode, float sky, Vector3 bl, Vector3 blDir, float sizeXZ = 1f, float sizeY = 1f,
            FaceSlot[] slots = null, BlockTextureAtlas slotAtlas = null, int formCell = 0, float animCode = 0f, Rect ownTile = default,
            float leafCode = 0f, List<BlockShapeGeometry.Face> cluster = null, bool colourSlots = false, bool? softEdges = null,
            List<BlockShapeGeometry.Face> farForm = null, int hiddenSides = 0, bool collides = true)
        {
            // `cluster` = a crown cluster's ready faces (BlockShapeGeometry.CrownCluster) instead of a form —
            // display only (no collider: crowns are walked through), every cube with its own shade, tint and flutter phase.
            // softEdges: the build's tier (#4304); null = the preset of the moment, for a caller outside a chunk build.
            // farForm: faces to draw instead of the form's, which stays the collider (ChunkMesher.CrystalFar.cs).
            // hiddenSides: cell sides whose faces are left out; collides false: the collision faces come from elsewhere
            // (both ChunkMesher.FormSides.cs).
            var faces = cluster ?? BlockShapeGeometry.Build(shapeIndex, orientation, upFace, formCell, softEdges);
            if (faces == null)
            {
                return;
            }

            // A player form may draw other faces (colour slots, soft edges) than it collides with; the
            // collider keeps today's boxes. A painted or see-through form (`colourSlots` false) draws today's faces as well.
            var plainFaces = cluster == null ? BlockShapeGeometry.ColliderFaces(shapeIndex, orientation, upFace, formCell, faces, softEdges) : faces;
            if (!colourSlots)
            {
                faces = plainFaces;
            }

            faces = farForm ?? faces;
            bool ownCollider = !ReferenceEquals(plainFaces, faces);

            // Optional per-cell shrink (#675, solid flora only — building shapes always pass 1/1): scale the
            // unit-cell face coords about the cell-FLOOR centre BEFORE emission, so normals/tangents derive
            // from the final geometry and the collider (fed from the same verts) matches the visual exactly.
            Vector3 Scaled(Vector3 v) => sizeXZ == 1f && sizeY == 1f
                ? v
                : new Vector3(0.5f + (v.x - 0.5f) * sizeXZ, v.y * sizeY, 0.5f + (v.z - 0.5f) * sizeXZ);

            // Not foliage (x = 0, or the #2834 accent fraction 0.1..0.3 of solid flora); yzw = dye tint (mode 3) or black.
            var leaf = new Vector4(leafCode, tint.r, tint.g, tint.b);
            foreach (var face in faces)
            {
                if (hiddenSides != 0 && LiesInSide(in face, hiddenSides))
                {
                    continue;
                }

                Vector3 a = cell + Scaled(face.A), b = cell + Scaled(face.B), c = cell + Scaled(face.C);
                Vector3 d = face.IsQuad ? cell + Scaled(face.D) : Vector3.zero;
                Vector3 edge1 = b - a;
                Vector3 edge2 = (face.IsQuad ? d : c) - a;
                Vector3 nrm = Vector3.Cross(edge1, edge2).normalized;
                float shade = Mathf.Clamp(0.76f + 0.24f * nrm.y, 0.5f, 1f);
                var col = new Color(matR, matG, shade, emission);
                if (cluster != null)
                {
                    // The cube's class (the face's part): the twig is dark, the leaf cubes run from light to dark; the
                    // class rides in the gloss channel as k/255 — the vertex shader reads the flutter phase from it.
                    int cls = (int)face.Part;
                    bool twig = face.Part == BlockShapeGeometry.CrownTwig;
                    float tone = twig ? 0.5f : 1.14f - 0.07f * cls;
                    col = new Color(cls / 255f, matG, Mathf.Clamp01(shade * (twig ? 0.7f : 1f - 0.03f * cls)), emission);
                    leaf = new Vector4(leafCode, tint.r * tone, tint.g * tone, tint.b * tone);
                }

                var faceLeaf = leaf;
                float slotMode = tintMode;
                if (colourSlots && face.ColourSlot > 1)
                {
                    ApplyColourSlot(face.ColourSlot, ref col, ref faceLeaf, ref slotMode); // (ChunkMesher.ShapeLook.cs)
                }

                Vector3 tanDir = edge2.sqrMagnitude > 1e-8f ? edge2.normalized : edge1.normalized;
                float hand = Vector3.Dot(Vector3.Cross(nrm, tanDir), edge1) < 0f ? -1f : 1f;
                var tan = new Vector4(tanDir.x, tanDir.y, tanDir.z, hand);

                int baseIdx = verts.Count;
                // The collision mesh has its own vertex list (the cube faces in it are greedy-merged rects),
                // so shaped blocks append their vertices to BOTH streams with independent base indices.
                int collBase = colliderVerts.Count;
                int n = face.IsQuad ? 4 : 3;
                bool collide = collides && cluster == null && !ownCollider;
                verts.Add(a); verts.Add(b); verts.Add(c);
                if (collide)
                {
                    colliderVerts.Add(a); colliderVerts.Add(b); colliderVerts.Add(c);
                }

                // #1900: every face carries the slice of the tile it covers (form-local, so it rotates with the form);
                // a block with texture slots dresses a part's faces with another tile or a stretched region instead.
                ShapeFaceTextures.FaceUvs(face, uv, slots, slotAtlas, out var uvA, out var uvB, out var uvC, out var uvD);
                uvs.Add(uvA); uvs.Add(uvB); uvs.Add(uvC);
                // #1957: a furniture part may be dressed with ANOTHER block's tile (a slot) — such a face must not
                // be moved onto this block's frame strip. Without slots every face shows the own tile.
                float faceMode = slotMode;
                if (animCode != 0f && (slots == null || ownTile.width <= 0f
                    || (uvA.x >= ownTile.xMin - 0.0005f && uvA.x <= ownTile.xMax + 0.0005f
                        && uvA.y >= ownTile.yMin - 0.0005f && uvA.y <= ownTile.yMax + 0.0005f)))
                {
                    faceMode += animCode;
                }

                if (face.IsQuad)
                {
                    verts.Add(d);
                    if (collide)
                    {
                        colliderVerts.Add(d);
                    }

                    uvs.Add(uvD);
                }

                for (int i = 0; i < n; i++)
                {
                    colors.Add(col);
                    tangents.Add(tan);
                    skyUv.Add(new Vector2(sky, faceMode));
                    leafUv.Add(faceLeaf);
                    blockLight.Add(bl);
                    blockLightDir.Add(blDir);
                }

                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                if (collide)
                {
                    colliderTris.Add(collBase); colliderTris.Add(collBase + 1); colliderTris.Add(collBase + 2);
                }

                if (face.IsQuad)
                {
                    tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
                    if (collide)
                    {
                        colliderTris.Add(collBase); colliderTris.Add(collBase + 2); colliderTris.Add(collBase + 3);
                    }
                }
            }

            if (ownCollider && collides)
            {
                AddShapeColliderFaces(colliderVerts, colliderTris, plainFaces, cell, sizeXZ, sizeY);
            }
        }

        /// <summary>Deterministic "does this hull face carry a greeble panel" test (~1/3 of faces), stable per
        /// world cell + face so a ship looks the same on every client and across rebuilds.</summary>
        private static bool GreebleAt(int wx, int wy, int wz, int face)
        {
            int h = unchecked(wx * 92837111 ^ wy * 689287499 ^ wz * 283923481 ^ face * 49979687);
            return (uint)h % 3u == 0u;
        }

        /// <summary>Adds one raised, slightly darker plating panel proud of a hull face (T2 greeble): a single
        /// inset quad offset outward along the face normal — render-only, winding inherited from the face so it
        /// always shows. Carries the face's tint mode + hull-paint tint so it recolours with the ship. Conservative
        /// (top quad only, no rim); raise/inset are easy to tune.</summary>
        private static void AddGreeblePanel(List<Vector3> verts, List<int> tris, List<Color> colors, List<Vector2> uvs,
            List<Vector4> tangents, List<Vector2> skyUv, List<Vector4> leafUv, List<Vector3> blockLight, List<Vector3> blockLightDir,
            Vector3 cell, int face, Rect uv, float matR, float matG, float shade, float emission, float sky, float tintMode,
            Vector4 leaf, Vector3 bl, Vector3 blDir)
        {
            const float insetT = 0.26f, raise = 0.02f;
            var dir = Faces[face];
            var nrm = new Vector3(dir.X, dir.Y, dir.Z);
            var q = FaceQuad(cell, face, ref _greebleQuadScratch);
            Vector3 c = (q[0] + q[1] + q[2] + q[3]) * 0.25f;
            Vector3 off = nrm * raise;
            Vector3 p0 = Vector3.Lerp(q[0], c, insetT) + off;
            Vector3 p1 = Vector3.Lerp(q[1], c, insetT) + off;
            Vector3 p2 = Vector3.Lerp(q[2], c, insetT) + off;
            Vector3 p3 = Vector3.Lerp(q[3], c, insetT) + off;

            int baseIdx = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
            var col = new Color(matR, matG, shade * 0.82f, emission); // slightly darker → reads as a raised plate
            Vector3 tan3 = (p3 - p0).sqrMagnitude > 1e-8f ? (p3 - p0).normalized : (p1 - p0).normalized;
            float hand = Vector3.Dot(Vector3.Cross(nrm, tan3), p1 - p0) < 0f ? -1f : 1f;
            var tan = new Vector4(tan3.x, tan3.y, tan3.z, hand);

            // Per-vertex UVs projected across the tile like EmitBevel.Push: a single shared uv.center gave all
            // four corners a zero-area UV footprint, which on the mipmapped, gutter-less atlas sampled a coarse
            // cross-tile average that resolved to near-white — the washed-out greeble bug (#420 M13, the same
            // defect fixed for bevels in #382). The inset corners keep a real footprint so the plate samples the
            // hull's own texel and reads as slightly darker plating instead of a white blotch.
            Vector3 nAbs = new Vector3(Mathf.Abs(nrm.x), Mathf.Abs(nrm.y), Mathf.Abs(nrm.z));
            int domAxis = nAbs.x >= nAbs.y && nAbs.x >= nAbs.z ? 0 : (nAbs.y >= nAbs.z ? 1 : 2);
            int uAxis = domAxis == 0 ? 1 : 0;
            int vAxis = domAxis == 2 ? 1 : 2;
            void PushGreeble(Vector3 p) // verts were already appended above; this adds only the matching attributes
            {
                Vector3 loc = p - cell;
                var uvv = new Vector2(uv.xMin + Mathf.Clamp01(loc[uAxis]) * uv.width,
                                      uv.yMin + Mathf.Clamp01(loc[vAxis]) * uv.height);
                colors.Add(col); uvs.Add(uvv); tangents.Add(tan);
                skyUv.Add(new Vector2(sky, tintMode)); leafUv.Add(leaf); blockLight.Add(bl); blockLightDir.Add(blDir);
            }

            PushGreeble(p0); PushGreeble(p1); PushGreeble(p2); PushGreeble(p3);

            tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
            tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
        }

        /// <summary>Relative brightness per face (top brightest, bottom darkest) for a lit-looking blocky world.</summary>
        private static float FaceShade(int face) => face switch
        {
            0 => 1.00f, // +Y top
            1 => 0.50f, // -Y bottom
            2 => 0.82f, // +X
            3 => 0.72f, // -X
            4 => 0.66f, // +Z
            _ => 0.76f, // -Z
        };

        /// <summary>
        /// Per-block reflection params for the lit atlas shader: x=gloss (0 matte .. 1 mirror-ish),
        /// y=metal (0 dielectric .. 1 metal — metals tint their highlight + reflection by the albedo).
        /// Ice/glass/crystal are glossy, hull/ore metals reflective, soils matte.
        /// </summary>
        /// <summary>True for plant foliage the block shader re-tints: the small flora plants (block key
        /// "flora_*") and tree crowns ("tree_leaves" …). Each species carries its own per-world colour
        /// (FloraTints.For, mesh tint mode 1); a face without one falls back to the world's base hue
        /// (FloraTints.ForWorld, shipped by the server). Farmed crops are flora here (collision, exposure, the
        /// upper vegetation layer) but are NOT tinted — see TraitCultivated (#1716). The wood_log trunk takes
        /// its own dark bark hue (mode 4).</summary>
        private static bool IsFloraBlock(GameContent content, BlockId id) => TraitsFor(content).Has(id, TraitFlora);

        private static bool IsFloraBlockSlow(GameContent content, BlockId id)
        {
            var key = content.BlockById(id)?.Key;
            // #2851: the crowns that take the world's colour (TreeFoliage.IsTinted) — the three leaf slots, needles, fronds
            // and the giant crown. The Fifi plant's leaves and the blossom crown keep their painted colours: they are
            // foliage (cutout, walked through) but no flora, so no tint mode paints them in the planet's hue.
            // #3358: FloraCatalog.IsPlantKey = every flora_* key plus Soaniri's singing plants (no prefix; authored, so their
            // TraitCultivated keeps them in their own colours).
            return key != null
                && (BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.IsPlantKey(key)
                    || BlocksBeyondTheStars.Shared.Definitions.TreeFoliage.IsTinted(key));
        }

        /// <summary>True for the tree trunks (<c>TreeWood</c>: wood_log, the pale wood_log_b of #2851, giant_log): the block
        /// shader recolours them with a per-world bark hue (tint mode 4) — DARK for the common trunks, so they read
        /// clearly darker than the leaves they carry, LIGHT for the pale bark. Separate from <see cref="IsFloraBlock"/>
        /// because the bark uses its own tint band.</summary>
        private static bool IsWoodBlock(GameContent content, BlockId id) => TraitsFor(content).Has(id, TraitWood);

        private static bool IsWoodBlockSlow(GameContent content, BlockId id)
            => BlocksBeyondTheStars.Shared.Definitions.TreeWood.IsKey(content.BlockById(id)?.Key);

        // Tall cross-billboard flora (an upper vegetation layer above the low ground cover) and the structural /
        // solid / glowing-cap flora that read better as solid cubes (everything else leafy, plus tree crowns,
        // gets the alpha-cutout leaf look). #1721: both sets come from the ONE catalog (FloraCatalog.Species
        // .Height / .Solid) — they used to be hand-mirrored here, and a species added to Shared without a
        // client edit rendered at the wrong height or as a cutout with no baked mask. A server test holds
        // bake_leaf_alpha.py's FOLIAGE list to the same catalog.
        private static readonly HashSet<string> TallFlora =
            new HashSet<string>(BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.TallKeys());

        private static readonly HashSet<string> SolidFlora =
            new HashSet<string>(BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.SolidKeys());

        /// <summary>True for foliage that renders with alpha-cutout leaves (holes punched into the tile):
        /// tree crowns + leafy/flowering plants. The leaf tiles carry a baked alpha mask; the block shader
        /// clips it for leaf-flagged faces. Excludes structural/glowing flora (cactus, crystal, caps…) and
        /// never the ground "grass" block.</summary>
        private static bool IsFoliageBlock(GameContent content, BlockId id) => TraitsFor(content).Has(id, TraitFoliage);

        private static bool IsFoliageBlockSlow(GameContent content, BlockId id)
        {
            if (id.IsAir)
            {
                return false;
            }

            var key = content.BlockById(id)?.Key;
            if (key == null)
            {
                return false;
            }

            // #2085: the Fifi plant's yellow leaves are a cutout crown too — but no flora block, so they keep their colour.
            return BlocksBeyondTheStars.Shared.Definitions.TreeFoliage.IsKey(key)
                || (BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.IsPlantKey(key) && !SolidFlora.Contains(key));
        }

        /// <summary>True for fluids (water/lava) — they render but are excluded from the collision mesh.</summary>
        private static bool IsFluidBlock(GameContent content, BlockId id) => TraitsFor(content).Has(id, TraitFluid);

        private static bool IsFluidBlockSlow(GameContent content, BlockId id)
        {
            var def = content.BlockById(id);
            return def?.Key is "water" or "lava" || (def?.Liquid ?? false); // #2106: a still liquid (oil) meshes like one
        }

        /// <summary>True for slim props that mesh their OWN geometry and never fill their cell: the
        /// torch/lantern cross-billboards and the ladder wall plate/pole. Like flora, such a cell must not
        /// seal a neighbouring opaque block's face (#1031: the wall behind a placed torch turned see-through),
        /// must not occlude AO corners, and must not stop placed-light propagation. The other non-solid
        /// blocks (water/fire/energy_gate) are already covered by <see cref="IsTransparent"/>.</summary>
        private static bool IsSlimPropBlock(GameContent content, BlockId id) => TraitsFor(content).Has(id, TraitSlimProp);

        private static bool IsSlimPropBlockSlow(GameContent content, BlockId id)
        {
            if (id.IsAir)
            {
                return false;
            }

            string key = content.BlockById(id)?.Key;
            return IsTorchPropKey(key) || key == "ladder";
        }

        /// <summary>The torch/lantern slim props — lit, or switched off by the Crystal Net (#2520: <c>torch_off</c> /
        /// <c>lantern_off</c> used to mesh as full collidable cubes wearing the darkened tile; an unlit torch is still
        /// a torch on the wall).</summary>
        private static bool IsTorchPropKey(string key) => key is "torch" or "lantern" or "torch_off" or "lantern_off";

        /// <summary>The up-face that leans the ladder's wall plate against the first solid horizontal
        /// neighbour (#803), or -1 when the ladder stands free (→ slim pole instead). The Panel's body sits
        /// at LOW local Y, so up-face +X (2) rests the plate against the -X wall, and so on.</summary>
        private static int LadderMountUpFace(GameContent content, System.Func<int, int, int, BlockId> worldBlock, int wx, int wy, int wz)
        {
            if (IsLadderMountWall(content, worldBlock(wx - 1, wy, wz)))
            {
                return 2; // wall at -X → plate body toward -X (local +Y points +X)
            }

            if (IsLadderMountWall(content, worldBlock(wx + 1, wy, wz)))
            {
                return 3;
            }

            if (IsLadderMountWall(content, worldBlock(wx, wy, wz - 1)))
            {
                return 4; // wall at -Z → plate body toward -Z (local +Y points +Z)
            }

            if (IsLadderMountWall(content, worldBlock(wx, wy, wz + 1)))
            {
                return 5;
            }

            return -1;
        }

        /// <summary>A neighbour the ladder plate can visually hang on: an opaque solid — not air, glass,
        /// flora, foliage or another ladder. Public because the placement preview asks the same question
        /// (#909): a ghost that promises a wall mount the mesher would draw as a pole is worse than none.</summary>
        public static bool IsLadderMountWall(GameContent content, BlockId nb)
            => !nb.IsAir && !IsTransparent(content, nb) && !IsFloraBlock(content, nb) && !IsFoliageBlock(content, nb)
               && !IsCutoutCube(content, nb) // #3085: the fence was see-through before and stays no wall for a ladder
               && content.BlockById(nb)?.Key != "ladder";

        /// <summary>Ground-detail scatter host classification (<see cref="GroundScatterRules.TypeOf"/>): 0 = grass tuft on
        /// soft ground, -1 = no scatter. #3120: the pebbles on sand, snow, stone and basalt are gone.</summary>
        private static int ScatterType(string key) => GroundScatterRules.TypeOf(key);

        /// <summary>Maps a solid-flora block to a fitting <see cref="BlockShape"/> index (T3): columns → cylinder,
        /// crystalline/ember blooms → cone (their collider only), capped fungi → dome, bulbous forms → sphere. Reuses the tested
        /// building-shape geometry so structural plants read as 3D forms instead of cubes.</summary>
        private static int SolidFloraShape(string key) => key switch
        {
            "flora_cactus" or "flora_pitcher" or "flora_sporepod" or "flora_glowvine" => 8, // cylinder (columns)
            "flora_crystal" or "flora_shardbloom" or "flora_emberbloom" or "flora_frostflower" => 7, // cone: what it collides with; it is drawn as cut stones (ChunkMesher.CrystalFar.cs)
            "flora_mushroom" or "flora_glowcap" or "flora_cropshroom" or "flora_cavecap" => 3, // dome (caps)
            _ => 4, // sphere (puffball, succulent, bulb, gasbloom, …)
        };

        private static Vector2 BlockMaterial(GameContent content, BlockId id) => TraitsFor(content).MaterialOf(id);

        /// <summary>The (gloss, metal) pair the mesher packs into a face of this block — for anything outside the
        /// chunk path that wears <c>ChunkMaterial</c> on its own mesh (the drop packets, #2105) and must fill the
        /// vertex colour the shader reads.</summary>
        public static Vector2 MaterialFor(GameContent content, BlockId id) => BlockMaterial(content, id);

        /// <summary>The emission (0..1) the mesher packs into a face of this block — see <see cref="MaterialFor"/>.</summary>
        public static float EmissionFor(GameContent content, BlockId id) => BlockEmission(content, id);

        /// <summary>The gloss of ice and of snow. No other block without metal may use these two values: the block shader knows both by them
        /// (BlockAtlas.shader: the clear body of ice, the glints of frost and snow).</summary>
        private const float IceGloss = 0.87f, SnowGloss = 0.24f;

        /// <summary>The gloss of the round ceiling lamps, theirs alone like ice's: the block shader draws their lens and its metal
        /// ring itself, at the screen's resolution (BlockAtlas.shader, BbtsLampLens).</summary>
        private const float LampGloss = 0.07f;

        /// <summary>The gloss of worked material without a gloss of its own — planks, bricks, tiles, plates: a little smoother than
        /// soil and rock. No natural block may use it: the block shader lays such blocks tight, with a fine joint instead of
        /// the ground's (BlockAtlas.shader, BbtsJointShare; concrete and cut stone are known there by theirs).</summary>
        private const float WorkedGloss = 0.09f;

        /// <summary>A building block that is no tree trunk.</summary>
        private static bool IsWorked(BlocksBeyondTheStars.Shared.Definitions.BlockDefinition def)
            => string.Equals(def?.Category, "building", System.StringComparison.Ordinal) && !def.Key.Contains("_log", System.StringComparison.Ordinal);

        private static Vector2 BlockMaterialSlow(GameContent content, BlockId id)
        {
            var def = content.BlockById(id);
            // Data-driven override (Material Editor materials carry their own gloss/metal).
            if (def != null && (def.Gloss.HasValue || def.Metal.HasValue))
            {
                return new Vector2(def.Gloss ?? 0.05f, def.Metal ?? 0f);
            }

            switch (def?.Key)
            {
                case "glass": return new Vector2(0.90f, 0.0f);
                case "glass_clear": return new Vector2(0.95f, 0.0f);
                case "force_field": return new Vector2(0.60f, 0.0f);
                case "energy_fence": case "lift_gate": case "lift_gate_open": return new Vector2(0.60f, 0.0f); // #3174: the gate shines like the fence
                case "energy_gate": return new Vector2(0.60f, 0.0f);
                case "force_field_off": return new Vector2(0.60f, 0.0f);
                case "phase_block_open": return new Vector2(0.80f, 0.0f);
                case "ice": return new Vector2(IceGloss, 0.0f);
                case "snow": return new Vector2(SnowGloss, 0.0f);
                case "light_white": case "light_red": case "light_green": case "light_blue": return new Vector2(LampGloss, 0.0f);
                case "water": return new Vector2(0.80f, 0.0f);
                case "crystal": return new Vector2(0.95f, 0.15f);
                case "data_cache": return new Vector2(0.90f, 0.20f);
                case "iron_wall": return new Vector2(0.60f, 0.90f);
                case "titanium_ore": return new Vector2(0.50f, 0.70f);
                case "copper_ore": return new Vector2(0.45f, 0.60f);
                case "iron_ore": return new Vector2(0.35f, 0.50f);
                case "carbon": return new Vector2(0.30f, 0.10f);
                case "copper_block": case "bronze_block": case "brass_block": return new Vector2(0.55f, 0.88f);
                case "gold_block": return new Vector2(0.68f, 0.95f);
                case "silver_block": case "aluminium_block": return new Vector2(0.62f, 0.90f);
                case "titanium_block": return new Vector2(0.52f, 0.85f);
                case "step_plate": return new Vector2(0.48f, 0.80f);
                case "obsidian": return new Vector2(0.72f, 0.0f);
                case "concrete": return new Vector2(0.20f, 0.0f);
                case "travertine": case "cut_stone": return new Vector2(0.26f, 0.0f);
                case "silicate": return new Vector2(0.15f, 0.0f);
                case "basalt": return new Vector2(0.30f, 0.0f); // dark rock is read by what it mirrors
                default: return new Vector2(IsWorked(def) ? WorkedGloss : 0.05f, 0.0f); // stone, dirt, grass, sand, mud, lava, ...
            }
        }

        /// <summary>Per-block emission (0 = none .. 1 = full glow) packed into the atlas vertex alpha:
        /// light blocks + lava glow strongly, crystals + glowing flora medium, ores a faint sheen.</summary>
        private static float BlockEmission(GameContent content, BlockId id) => TraitsFor(content).EmissionOf(id);

        private static float BlockEmissionSlow(GameContent content, BlockId id)
        {
            var def = content.BlockById(id);
            if (def?.Emission is float e)
            {
                return e; // data-driven (Material Editor)
            }

            switch (def?.Key)
            {
                case "force_field": return 0.85f; // glowing energy barrier
                case "light_white": return 1.00f;
                case "light_red": return 1.00f;
                case "light_green": return 1.00f;
                case "light_blue": return 1.00f; // #3894
                case "lava": return 1.00f;
                case "flora_emberbloom": return 0.95f;
                case "flora_cinderbush": return 0.70f; // smouldering volcanic embers
                case "data_cache": return 0.90f;
                case "flora_glowcap": return 0.85f;
                case "flora_glowvine": return 0.80f;
                case "flora_bulb": return 0.75f;
                case "flora_crystal": return 0.70f;
                case "flora_shardbloom": return 0.6f;
                case "flora_sporepod": return 0.55f;
                case "crystal": return 0.42f; // 0.50 → 0.42 (Marcel 2026-11-23: crystal worlds nearly burnt out; a crystal world's whole ground is crystal)
                // #2858: no flora_frostflower here any more — the catalog never tagged it as a glowing species, and its
                // glow lit up every ice world. A frost flower is a flower.
                case "copper_ore": return 0.28f;
                case "titanium_ore": return 0.22f;
                case "iron_ore": return 0.18f;
                default: return 0f;
            }
        }

        /// <summary>Whether the project renders in Linear space — captured on the main thread (GameBootstrap) because the
        /// mesher may run on a worker, where Unity's QualitySettings must not be touched.</summary>
        internal static volatile bool LinearColorSpace;

        /// <summary>#2856: the current world's circumference, so the grove colour drift (<see cref="TreeTintJitter"/>) wraps
        /// with the world's seams. Set on the main thread (GameBootstrap) whenever the world's size is known; 0 = the
        /// classic size.</summary>
        internal static volatile int GroveCircumference;

        /// <summary>#2851: the saguaro — the giant cactus's body and arms, a solid plant body (see TraitTintedBody).</summary>
        public const string SaguaroKey = "saguaro";

        /// <summary>A rainbow-class plant's own colour (generation 11) as the value the block shader multiplies: the
        /// sRGB hue of <see cref="FloraTints.RainbowAt"/>, converted like <c>ShaderColor.Srgb</c> converts the
        /// per-species tints (by hand, so it is safe off the main thread).</summary>
        private static Color RainbowTint(int x, int y, int z)
        {
            var (r, g, b) = FloraTints.RainbowAt(x, y, z);
            return LinearColorSpace ? new Color(SrgbToLinear(r), SrgbToLinear(g), SrgbToLinear(b)) : new Color(r, g, b);
        }

        /// <summary>#3005, the palette class: the plant's colour from its cell and its species' authored list
        /// (<see cref="FloraTints.PaletteAt"/>), converted like <see cref="RainbowTint"/>.</summary>
        private static Color PaletteTint(GameContent content, BlockId id, int x, int y, int z)
        {
            string key = content?.BlockById(id)?.Key;
            var palette = key != null ? BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.PaletteOf(key) : null;
            var (r, g, b) = FloraTints.PaletteAt(x, y, z, palette ?? System.Array.Empty<(float, float, float)>());
            return LinearColorSpace ? new Color(SrgbToLinear(r), SrgbToLinear(g), SrgbToLinear(b)) : new Color(r, g, b);
        }

        private static float SrgbToLinear(float c)
            => c <= 0.04045f ? c / 12.92f : (float)System.Math.Pow((c + 0.055) / 1.055, 2.4);

        /// <summary>Converts a 0xRRGGBB integer to a linear-ish UnityEngine.Color (0..1 per channel).</summary>
        private static Color RgbToColor(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        /// <summary>A 0xRRGGBB colour as the tint value the block shader multiplies: converted like
        /// <c>ShaderColor.Srgb</c> converts the per-species flora tints (by hand, like <see cref="RainbowTint"/>, so it
        /// is safe off the main thread) — a bred plant in its species' colour then looks like the wild one (#2209).</summary>
        private static Color SrgbTint(int rgb)
        {
            var c = RgbToColor(rgb);
            return LinearColorSpace ? new Color(SrgbToLinear(c.r), SrgbToLinear(c.g), SrgbToLinear(c.b)) : c;
        }

        /// <summary>How one part (body or crown) of a bred plant (#2209) is drawn: the tile and the look of the
        /// species it is taken from.</summary>
        private struct BredPart
        {
            public Rect Uv;         // the species' atlas tile
            public float Anim;      // …and that tile's animation code (#1957)
            public Vector2 Mat;     // gloss, metal
            public float Emission;  // the species' own self-glow
            public Color Tint;      // the species' colour on this world — used while the plant has no colour of its own
            public float TintMode;  // 1 flora; 0 for a species that keeps its authored colour (#1716)
            public int SolidShape;  // the BlockShape of a solid species (cactus, cap, crystal …); -1 = a leafy cross plant
            public ushort Block;    // Plant bodies: the species' block id …
            public int Family;      // … and its body family (PlantForms.FamilyOf; -1 = it has none)
            public byte CrystalFar; // the far form of a crystal species (CrystalFarForms.KindOf; 0 = its solid shape)
        }

        // Plant bodies: whether the bred plant being meshed records its parts for PlantBodies (a planet chunk
        // that runs the near drawers), and the running hash that gives each part its own individual and turn. Per worker thread.
        [System.ThreadStatic] private static bool _bredStage;
        [System.ThreadStatic] private static bool _bredCrystals; // the build draws the crystal far forms (ChunkMesher.CrystalFar.cs)
        [System.ThreadStatic] private static int _bredHash;

        /// <summary>What one packed form (<see cref="FloraForm"/>) of a bred plant resolves to in a content set.</summary>
        private struct BredLook
        {
            public BredPart Body, Crown;
            public int Layout;      // FloraForm.LayoutPlain / Star / Tiered / Fan
            public float Height;    // FloraForm.HeightOf(size): 0.65 … 1.9 of a plain plant
            public float Glow;      // the emission its glow level gives the whole plant (0 = it does not glow)
        }

        /// <summary>Resolves a bred plant's packed form (#2209) to the tiles it is drawn from. A species this content
        /// set does not hold (an older client, a retired block) is drawn from the bred plant's <paramref name="own"/>
        /// tile, so the cell never comes out empty.</summary>
        private static BredLook ResolveBredLook(int packed, BlockId own, GameContent content, BlockTextureAtlas atlas,
            BlockTraits traits, System.Func<BlockId, Color> floraTint)
        {
            BredPart Part(string key)
            {
                var def = content.GetBlock(key);
                BlockId id = def != null && !def.NumericId.IsAir ? def.NumericId : own;
                uint flags = traits.FlagsOf(id);
                bool ownColour = (flags & TraitCultivated) != 0;
                bool solid = (flags & TraitSolidFlora) != 0;
                Rect uv = atlas.TileUv(id.Value);
                // A hanging species (#1759) is painted root-up. A bred plant stands on its soil, so its tile is
                // turned over: the root end goes to the ground, the tip points up.
                if (!solid && (flags & TraitHangingFlora) != 0)
                {
                    uv = new Rect(uv.x, uv.yMax, uv.width, -uv.height);
                }

                return new BredPart
                {
                    Uv = uv,
                    Anim = atlas.AnimationCode(id.Value),
                    Mat = traits.MaterialOf(id),
                    Emission = traits.EmissionOf(id),
                    Tint = floraTint != null && !ownColour ? floraTint(id) : Color.black,
                    TintMode = ownColour ? 0f : 1f,
                    SolidShape = solid ? traits.SolidFloraShapeOf(id) : -1,
                    Block = id.Value,
                    Family = traits.PlantFamilyOf(id),
                    CrystalFar = traits.CrystalFarOf(id),
                };
            }

            return new BredLook
            {
                Body = Part(FloraForm.BodyBlock(packed)),
                Crown = Part(FloraForm.CrownBlock(packed)),
                Layout = FloraForm.Layout(packed),
                Height = FloraForm.HeightOf(FloraForm.Size(packed)),
                Glow = FloraForm.Glow(packed) switch { 1 => 0.6f, 2 => 0.75f, 3 => GlowCellEmission, _ => 0f },
            };
        }

        /// <summary>One part of a bred plant (#2209), standing on the floor of <paramref name="cell"/> and shifted
        /// off its centre by <paramref name="offset"/>: a leafy species as a cross-billboard rosette, a solid one
        /// (cactus, cap, crystal …) as its 3D form — its tile has no cutout mask to make a billboard of. Only a
        /// solid part can collide. Returns how high the part reaches above that floor.</summary>
        private static float AddBredPart(ChunkMeshData data, BredPart part, Vector3 cell, float height, float width,
            float sky, Vector3 bl, Vector3 blDir, Vector2 lean, Vector2 offset, float spinDeg, bool collide)
        {
            if (part.SolidShape < 0)
            {
                // Plant bodies: a leafy part is the body of the species it is drawn from, in the plant's own
                // colour and at the part's size and place; its crossed picture stays as the far picture.
                float partCode = StandsStill(part.Family) ? LeafCodeStone : LeafCodePlant;
                if (_bredStage && part.Family >= 0)
                {
                    int partHash = unchecked(_bredHash++ * 16777619);
                    float partSize = BredGrowthSize(part.Family, height, out byte partStep); // ChunkMesher.Growth.cs
                    data.PlantCells.Add(new PlantCell
                    {
                        Local = cell, Block = part.Block, Hash = partHash, Column = partHash, Tint = part.Tint, Size = partSize, Step = partStep,
                        Lean = lean, Jitter = offset, Sky = sky, Light = bl, Emission = part.Emission,
                        Flags = (byte)(PlantCell.Exact | (part.TintMode < 0.5f || part.Tint == Color.black ? PlantCell.OwnColour : 0)),
                    });
                    partCode += PlantBodies.StagedMark;
                }

                AddCrossPlant(data.Verts, data.OpaqueTris, data.Colors, data.Uvs, data.Tangents, data.SkyUv, data.LeafUv, data.BlockLight, data.BlockLightDir,
                    cell, new Color(part.Mat.x, part.Mat.y, 0.9f, part.Emission), part.Uv, sky, part.Tint, bl, blDir,
                    lean, offset, spinDeg, height, width, part.TintMode + part.Anim, leafCode: partCode);
                return height;
            }

            var colliderTris = data.ColliderTris;
            var colliderVerts = data.ColliderVerts;
            if (!collide)
            {
                colliderTris = _ladderColliderTrisDump ??= new List<int>();
                colliderVerts = _ladderColliderVertsDump ??= new List<Vector3>();
                colliderTris.Clear();
                colliderVerts.Clear();
            }

            // 0.82 of the asked size is where the wild solid plants sit on average (see the solid flora branch).
            float sizeY = height * 0.82f;
            float sizeXZ = Mathf.Clamp(width * 0.82f, 0.25f, 1f);
            // Plant bodies: a solid part is the body of its species too, scaled like its collider.
            float solidCode = 0f;
            if (_bredStage && part.Family >= 0)
            {
                int partHash = unchecked(_bredHash++ * 16777619);
                data.PlantCells.Add(new PlantCell
                {
                    Local = cell + new Vector3(offset.x, 0f, offset.y), Block = part.Block, Hash = partHash, Column = partHash, Tint = part.Tint,
                    Size = sizeY, Width = sizeXZ, Sky = sky, Light = bl, Emission = part.Emission,
                    Flags = (byte)(PlantCell.Solid | (part.TintMode < 0.5f || part.Tint == Color.black ? PlantCell.OwnColour : 0)),
                });
                solidCode = PlantBodies.StagedMark;
            }

            AddShapedBlock(data.Verts, data.OpaqueTris, colliderTris, colliderVerts, data.Colors, data.Uvs, data.Tangents, data.SkyUv, data.LeafUv, data.BlockLight, data.BlockLightDir,
                part.SolidShape, 0, ShapeCode.UpPlusY, cell + new Vector3(offset.x, 0f, offset.y), part.Uv,
                part.Mat.x, part.Mat.y, part.Emission, part.Tint, part.TintMode, sky, bl, blDir, sizeXZ, sizeY, animCode: part.Anim,
                leafCode: solidCode, farForm: _bredCrystals ? CrystalFar.Of(part.CrystalFar, Mathf.FloorToInt(cell.x) + (3 * Mathf.FloorToInt(cell.z))) : null);
            return sizeY;
        }

        /// <summary>Light colour with the full modifier priority from #1126: glow > dye-on-a-light-source >
        /// natural. ClientWorld applies the same rule for planet chunks; this overload brings ships, landed
        /// ships and stations in line (#1159 — a red-dyed lamp aboard flooded its corridor white).</summary>
        public static int BlockLightColor(GameContent content, BlockId id, int glowMod, int tintMod)
        {
            // A bred plant (#2209) keeps its packed form in the glow channel — that is no light colour. It lights
            // only when the form glows, in its own colour (the one rule, shared with ClientWorld's light index).
            if (content != null && TraitsFor(content).Has(id, TraitBredPlant))
            {
                return ClientWorld.FormLight(tintMod, glowMod);
            }

            if (glowMod != 0)
            {
                return glowMod & 0xFFFFFF;
            }

            int baseRgb = BlockLightColor(content, id, 0);
            return baseRgb != 0 && tintMod != 0 ? BlocksBeyondTheStars.Shared.Definitions.BlockLight.Recolor(baseRgb, tintMod) : baseRgb;
        }

        /// <summary>
        /// The light a cell emits as a PACKED source (<see cref="BlocksBeyondTheStars.Shared.Definitions.BlockLight.Pack"/>:
        /// colour, reach, surface-only), or 0 if it is not a light source. A placed glow block carries its colour in
        /// <paramref name="glowMod"/> (full reach); otherwise the block type decides — the fixtures that declare a
        /// <c>lightColor</c> in data/blocks.json (lamps, torch, lantern, campfire, fire, forge, beam pad, strip
        /// lights; #2036) and, since #2407, the natural emitters (lava, crystals, glowing flora) with their small
        /// <c>lightRadius</c>. Ores and machines return 0 — self-glow only. Shared by the mesher and the client
        /// light-source registry.
        /// </summary>
        public static int BlockLightColor(GameContent content, BlockId id, int glowMod)
        {
            if (glowMod != 0)
            {
                return glowMod & 0xFFFFFF;
            }

            // The quiet NATURAL emitters reach further (GameLook.EmitterLight).
            // Placed lights with a small reach of their own (the festival lanterns) keep it — a room must not get brighter.
            var def = content?.BlockById(id);
            int packed = BlocksBeyondTheStars.Shared.Definitions.BlockLight.PackedLightOf(def);
            return def != null && def.Category == "light" ? packed : GameLook.EmitterLight(packed);
        }

        /// <summary>
        /// Per-channel coloured light flood-fill from nearby sources, returning the normalised (0..1) light
        /// colour reached at each cell (null when nothing is lit). Sources are the caller-supplied
        /// <paramref name="lights"/> (placed glow blocks + light blocks gathered across chunk seams) or, when
        /// none are passed (ship/asteroid meshes), the light blocks found inside the chunk itself. Light stops
        /// at solid blocks and passes through air/glass/water/plants. Cost scales with the lit volume.
        /// </summary>
        private static LightField BuildBlockLight(
            ChunkData chunk, GameContent content, System.Func<int, int, int, BlockId> worldBlock,
            Vector3i origin, int n, IReadOnlyList<(Vector3i Pos, int Rgb)> lights, float windowLevel)
        {
            var sources = _lightSourcesScratch ??= new List<(int X, int Y, int Z, Vector3 Col, int Radius)>();
            sources.Clear();
            if (lights != null)
            {
                // The sources arrive already re-expressed in THIS chunk's raw frame (ClientWorld.LightSourcesNear
                // measures across the wrap seams, #428), so a plain box test and raw-integer flood keys are
                // correct here: worldBlock() canonicalizes every lookup, so the flood crosses the seam.
                // (The field's window still holds them all. Light that runs out of it on the far side is too weak to come back.)
                int lamps = LightRadius + (windowLevel > 0f ? WindowReach : 0);
                foreach (var (pos, rgb) in lights)
                {
                    // Only a lamp goes on through a window; lava, crystals and plants further out than their own reach would be flooded for nothing.
                    int far = BlocksBeyondTheStars.Shared.Definitions.BlockLight.RadiusFrom(rgb) >= LightRadius ? lamps : LightRadius;
                    if (rgb == 0 || pos.X < origin.X - far || pos.X > origin.X + n + far || pos.Y < origin.Y - far || pos.Y > origin.Y + n + far
                        || pos.Z < origin.Z - far || pos.Z > origin.Z + n + far)
                    {
                        continue; // out of light range of this chunk
                    }

                    var c = RgbToColor(rgb); // reads the colour bits only; the reach rides in the upper byte (#2407)
                    sources.Add((pos.X, pos.Y, pos.Z, new Vector3(c.r, c.g, c.b), BlocksBeyondTheStars.Shared.Definitions.BlockLight.RadiusFrom(rgb)));
                }
            }
            else
            {
                for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                for (int z = 0; z < n; z++)
                {
                    var id = chunk.Get(x, y, z);
                    if (id.IsAir)
                    {
                        continue;
                    }

                    var (t, g) = chunk.GetModifierLocal(WorldConstants.LocalIndex(x, y, z));
                    int rgb = BlockLightColor(content, id, g, t); // glow > dye-on-a-light-source > natural (#1159)
                    if (rgb == 0)
                    {
                        continue;
                    }

                    // #2407: a massed emitter (lava) lights from its surface only — cells with an air neighbour; a cell
                    // on the chunk edge counts as surface (the neighbour is unknown here; ship meshes are small).
                    if (BlocksBeyondTheStars.Shared.Definitions.BlockLight.SurfaceOnlyFrom(rgb)
                        && !(x == 0 || y == 0 || z == 0 || x == n - 1 || y == n - 1 || z == n - 1
                             || chunk.Get(x + 1, y, z).IsAir || chunk.Get(x - 1, y, z).IsAir
                             || chunk.Get(x, y + 1, z).IsAir || chunk.Get(x, y - 1, z).IsAir
                             || chunk.Get(x, y, z + 1).IsAir || chunk.Get(x, y, z - 1).IsAir))
                    {
                        continue;
                    }

                    var c = RgbToColor(rgb);
                    sources.Add((origin.X + x, origin.Y + y, origin.Z + z, new Vector3(c.r, c.g, c.b), BlocksBeyondTheStars.Shared.Definitions.BlockLight.RadiusFrom(rgb)));
                }
            }

            if (sources.Count == 0)
            {
                return null;
            }

            // #1528: a dense window instead of three tuple-keyed dictionaries + a normalisation copy. A cell is
            // "present" exactly when it is non-zero (every stored level has a positive channel — the same
            // condition that enqueued it), so the max-merge below reads identically. Cleared per build by the
            // touched-index list, not a 1.7 MB Array.Clear.
            var field = _lightFieldDense ??= new LightField();
            var touched = _lightTouchedScratch ??= new List<int>();
            for (int i = 0; i < touched.Count; i++)
            {
                field.Cells[touched[i]] = Vector3.zero;
            }

            touched.Clear();
            field.Ox = origin.X - (2 * LightRadius - 1) - 1;
            field.Oy = origin.Y - (2 * LightRadius - 1) - 1;
            field.Oz = origin.Z - (2 * LightRadius - 1) - 1;
            int W = LightField.W;
            var opaqueCache = _lightOpaqueDense ??= new byte[W * W * W];
            System.Array.Clear(opaqueCache, 0, opaqueCache.Length);
            bool Opaque(int wx, int wy, int wz, int key)
            {
                byte state = opaqueCache[key];
                if (state != 0)
                {
                    return state == 2;
                }

                var id = worldBlock(wx, wy, wz);
                bool res = StopsBlockLight(content, id);
                opaqueCache[key] = res ? (byte)2 : IsPane(content, id) ? LightPane : (byte)1;
                return res;
            }

            var queue = _lightQueueDense ??= new Queue<int>();
            var cells = field.Cells;
            int WW = W * W;

            // One flood per reach (#2407): a fixture (LightRadius) starts at full level and loses 1 per block; a
            // natural emitter starts a little below full — a crystal is not a lamp — and loses level/reach per block,
            // so it is gone after its own few blocks. The floods share the field (max-merge), so the brighter light
            // wins wherever they overlap; the longest reach goes first, and a short flood never carries past a cell a
            // longer one already lit brighter.
            var reaches = _lightReachScratch ??= new List<int>(4);
            reaches.Clear();
            foreach (var s in sources)
            {
                int r = Mathf.Clamp(s.Radius, 1, LightRadius);
                if (!reaches.Contains(r))
                {
                    reaches.Add(r);
                }
            }

            reaches.Sort((a, b) => b.CompareTo(a));
            foreach (int reach in reaches)
            {
                bool fixtures = reach >= LightRadius;
                float top = fixtures ? LightRadius : LightRadius * NaturalEmitterLevel;
                float step = top / reach;
                queue.Clear();
                foreach (var s in sources)
                {
                    if (Mathf.Clamp(s.Radius, 1, LightRadius) != reach)
                    {
                        continue;
                    }

                    int key = field.IndexOf(s.X, s.Y, s.Z);
                    if (key < 0)
                    {
                        continue; // outside the window — cannot happen for a source inside the light box
                    }

                    var lvl = s.Col * top; // per-channel start level (0..LightRadius)
                    var ex = cells[key];
                    if (ex == Vector3.zero)
                    {
                        touched.Add(key);
                    }

                    cells[key] = ex != Vector3.zero ? Vector3.Max(ex, lvl) : lvl;
                    queue.Enqueue(key);
                }

                bool windows = fixtures && windowLevel > 0f;
                while (queue.Count > 0 || windows)
                {
                    if (queue.Count == 0)
                    {
                        windows = false; // the lamps are done: once more from the panes they reached
                        LightWindows(content, worldBlock, field, touched, opaqueCache, queue, windowLevel);
                        continue;
                    }

                    int p = queue.Dequeue();
                    var cur = cells[p];
                    int px = p % W, pz = p / W % W, py = p / WW;
                    for (int f = 0; f < Faces.Length; f++)
                    {
                        int ix = px + Faces[f].X, iy = py + Faces[f].Y, iz = pz + Faces[f].Z;
                        if ((uint)ix >= W || (uint)iy >= W || (uint)iz >= W)
                        {
                            continue; // beyond the window — unreachable within LightRadius - 1 steps of a source
                        }

                        int key = (iy * W + iz) * W + ix;
                        if (Opaque(field.Ox + ix, field.Oy + iy, field.Oz + iz, key))
                        {
                            continue; // solid blocks stop light (sources are already seeded)
                        }

                        var nl = new Vector3(Mathf.Max(0f, cur.x - step), Mathf.Max(0f, cur.y - step), Mathf.Max(0f, cur.z - step));
                        if (nl.x <= 0f && nl.y <= 0f && nl.z <= 0f)
                        {
                            continue;
                        }

                        var exist = cells[key];
                        if (exist != Vector3.zero)
                        {
                            var merged = Vector3.Max(exist, nl);
                            if (merged == exist)
                            {
                                continue; // no channel improved
                            }

                            cells[key] = merged;
                        }
                        else
                        {
                            cells[key] = nl;
                            touched.Add(key);
                        }

                        queue.Enqueue(key);
                    }
                }
            }

            // #2881: the lit box, for NearLit — every non-zero cell (sources included) is on the touched list. Nothing on
            // it means nothing is lit, which reads exactly like no field at all.
            if (touched.Count == 0)
            {
                return null;
            }

            int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;
            for (int i = 0; i < touched.Count; i++)
            {
                int key = touched[i];
                int tx = key % W, tz = key / W % W, ty = key / WW;
                minX = System.Math.Min(minX, tx); maxX = System.Math.Max(maxX, tx);
                minY = System.Math.Min(minY, ty); maxY = System.Math.Max(maxY, ty);
                minZ = System.Math.Min(minZ, tz); maxZ = System.Math.Max(maxZ, tz);
            }

            field.LitMinX = field.Ox + minX; field.LitMaxX = field.Ox + maxX;
            field.LitMinY = field.Oy + minY; field.LitMaxY = field.Oy + maxY;
            field.LitMinZ = field.Oz + minZ; field.LitMaxZ = field.Oz + maxZ;
            return field; // At() applies the 1/LightRadius normalisation the old copy baked in
        }

        /// <summary>A lit room's windows light the wall and the street before them. The lamp hangs in the ceiling, and through the pane its
        /// flood comes with a level or two left, so the glowing panes (BlockAtlasTransparent) stood in a dark wall. Every pane a lamp reaches
        /// starts a small flood in the open cell before it, at <see cref="GameLook.WindowLevel"/> however far off the lamp is, as the
        /// pane's own picture glows. Only out under the open sky: a street lamp lights the rooms it shines into no more than before.</summary>
        private static void LightWindows(
            GameContent content, System.Func<int, int, int, BlockId> worldBlock, LightField field, List<int> touched, byte[] cellKinds, Queue<int> queue,
            float level)
        {
            const int W = LightField.W;
            int lit = touched.Count; // the cells added here hold no new panes
            for (int i = 0; i < lit; i++)
            {
                int pane = touched[i];
                if (cellKinds[pane] != LightPane)
                {
                    continue;
                }

                int px = pane % W, pz = pane / W % W, py = pane / (W * W);
                var sent = WindowLight(field.Cells[pane], level);
                for (int f = 0; f < Faces.Length; f++)
                {
                    int ix = px + Faces[f].X, iz = pz + Faces[f].Z;
                    if (Faces[f].Y != 0 || (uint)ix >= W || (uint)iz >= W || !UnderOpenSky(content, worldBlock, field.Ox + ix, field.Oy + py, field.Oz + iz))
                    {
                        continue;
                    }

                    int key = (((py * W) + iz) * W) + ix;
                    var had = field.Cells[key];
                    var now = Vector3.Max(had, sent);
                    if (now == had)
                    {
                        continue;
                    }

                    if (had == Vector3.zero)
                    {
                        touched.Add(key);
                    }

                    field.Cells[key] = now;
                    queue.Enqueue(key);
                }
            }
        }

        /// <summary>A pane's light raised to <paramref name="level"/>. The flood takes the same step off every channel, so the difference between
        /// them names the lamp and stays; where only a weak red is left it was a golden lamp, as the pane's picture takes it too.</summary>
        private static Vector3 WindowLight(Vector3 light, float level)
        {
            float top = Mathf.Max(light.x, Mathf.Max(light.y, light.z)), lift = level - top;
            if (lift <= 0f)
            {
                return Vector3.zero; // right behind a lamp the flood itself is brighter
            }

            if (top < 3f && light.y <= 0f && light.z <= 0f)
            {
                return new Vector3(level, level - 2f, 0f);
            }

            return new Vector3(light.x > 0f ? light.x + lift : 0f, light.y > 0f ? light.y + lift : 0f, light.z > 0f ? light.z + lift : 0f);
        }

        private static bool UnderOpenSky(GameContent content, System.Func<int, int, int, BlockId> worldBlock, int wx, int wy, int wz)
        {
            if (!worldBlock(wx, wy, wz).IsAir)
            {
                return false;
            }

            for (int up = 1; up <= 12; up++)
            {
                if (StopsBlockLight(content, worldBlock(wx, wy + up, wz)))
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool IsPane(GameContent content, BlockId id)
            => IsTransparent(content, id) && content.BlockById(id)?.Key is "glass" or "glass_clear";

        /// <summary>See-through blocks: rendered in the alpha-blended submesh and treated like air when
        /// culling neighbouring opaque faces, so the world behind shows through (windows, energy fields).</summary>
        private static bool IsTransparent(GameContent content, BlockId id) => TraitsFor(content).Has(id, TraitTransparent);

        private static bool IsTransparentSlow(GameContent content, BlockId id)
        {
            if (id.IsAir)
            {
                return false;
            }

            var def = content.BlockById(id);
            // alpha-blended — see through them. #3085: no longer the energy fence — it is a cutout cube now (IsCutoutCubeKey).
            return def?.Key is "glass" or "glass_clear" or "force_field" or "water" or "gas" or "gas_dense" or "fire" or "energy_gate" // #2112: the gas sea (#2134: and the dense gas under it)
                or "phase_block_open" or "force_field_off" || LiquidLook.GlowsStill(def?.Key); // #2264: an open phase block / a switched-off field is a shimmer you see through; #3335/#3644: milky Ressaw and the red fluid (ChunkMesher.Ressaw.cs)
        }

        /// <summary>#3085: a SOLID cube whose own tile is a cutout mask (<c>TextureTiles</c>: the energy fence — rails and
        /// beams with see-through gaps). It is drawn in the opaque submesh with the rigid cutout code, so the gaps are
        /// clipped (no blending, no sorting) and the shadow has them too; like a crown shell it never seals a neighbour's
        /// face, lets the placed light through and culls only against its own kind. It still collides — creatures and
        /// players cannot pass it.</summary>
        private static bool IsCutoutCubeKey(string key) => key is "energy_fence" or "lift_gate" or "lift_gate_open"; // #3174: the lift gate pair too

        /// <summary>#3085: the cutout code TEXCOORD2.x of a block drawn as a single cube outside the world (a drop packet):
        /// <see cref="LeafCodeRigid"/> for a cutout cube, so its gaps are clipped like in the world; 0 otherwise.</summary>
        public static float CubeCutoutCode(GameContent content, BlockId id)
            => content != null && TraitsFor(content).Has(id, TraitCutoutCube) ? LeafCodeRigid : 0f;

        internal static bool IsCutoutCube(GameContent content, BlockId id) => TraitsFor(content).Has(id, TraitCutoutCube);

        /// <summary>The one deliberately CLEAR glass (#1274): the canopy/dome exception to the frosted rule
        /// (ART_BIBLE). Marked for the transparent shader via a -1 in TEXCOORD2.x.</summary>
        private static bool IsClearGlass(GameContent content, BlockId id) => TraitsFor(content).Has(id, TraitClearGlass);

        private static bool IsClearGlassSlow(GameContent content, BlockId id)
            => !id.IsAir && content.BlockById(id)?.Key == "glass_clear";

        /// <summary>#2984: whether a see-through solid needs a collision face toward a neighbour with these trait flags
        /// although it draws none there — the neighbour has no collider (water, gas, fire, a gate, an open twin) or never
        /// fills its cell (a plant, a crown, a torch, a lantern, a ladder).</summary>
        private static bool SeeThroughNeighbourOpensCollider(uint neighbourFlags)
            => (neighbourFlags & TraitCollidable) == 0 || (neighbourFlags & (TraitFlora | TraitFoliage | TraitSlimProp)) != 0;

        // #1528: block-trait flags. Every predicate the mesher's inner loops used to derive from the block KEY
        // (string compares, StartsWith, HashSet lookups, switches — ~100 string operations per solid voxel) is
        // resolved ONCE per content snapshot into a flat table indexed by the numeric id. The table is built by
        // the very same *Slow helpers, so the semantics cannot drift; the golden EditMode test pins the output.
        private const uint TraitTransparent = 1u << 0;
        private const uint TraitFlora = 1u << 1;
        private const uint TraitFoliage = 1u << 2;
        private const uint TraitSlimProp = 1u << 3;
        private const uint TraitFluid = 1u << 4;
        private const uint TraitClearGlass = 1u << 5;
        private const uint TraitWood = 1u << 6;
        private const uint TraitCollidable = 1u << 7;
        private const uint TraitFloraPrefix = 1u << 8;
        private const uint TraitTallFlora = 1u << 9;
        private const uint TraitSolidFlora = 1u << 10;
        private const uint TraitWater = 1u << 11;
        private const uint TraitLava = 1u << 12;
        private const uint TraitTorchProp = 1u << 13;
        private const uint TraitLantern = 1u << 14;
        private const uint TraitLadder = 1u << 15;
        private const uint TraitIronWall = 1u << 16;
        private const uint TraitFlowerPot = 1u << 17;
        private const uint TraitFire = 1u << 18;
        private const uint TraitExposesOpaqueFace = 1u << 19; // transparent | flora | foliage | slim prop | cutout cube (air handled by the caller)
        private const uint TraitCultivated = 1u << 20;        // #1716: a farmed crop (and #2085 an authored plant) — flora that keeps its authored colour (no tint mode)
        private const uint TraitHangingFlora = 1u << 21;      // #1759: a plant rooted in the block ABOVE — the billboard grows downward
        private const uint TraitRainbowFlora = 1u << 22;      // generation 11: every plant its own colour (FloraTints.RainbowAt)
        private const uint TraitGas = 1u << 23;               // #2128: the gas sea — shaded as a haze (TEXCOORD2.x = 5), not as water
        private const uint TraitDenseGas = 1u << 24;          // #2134: the dense gas under the gas sea (also TraitGas) — TEXCOORD2.x = 6
        private const uint TraitBredPlant = 1u << 25;         // #2209: the bred plant — its look rides on the cell's tint + glow channels (FloraForm)
        private const uint TraitThinPlant = 1u << 26;         // #2379: a "flora_" plant drawn as a cross billboard (not solid flora) — it never fills its cell
        private const uint TraitAccentFlora = 1u << 27;       // #2834: blossoms/berries take an accent colour of their own (BlockDefinition.Accent)
        private const uint TraitTintedBody = 1u << 28;        // #2851: a solid, opaque plant body (the saguaro) in its species' flora colour (bark mode 4, rigid)
        private const uint TraitGroveTint = 1u << 29;         // #2856: a tinted crown or a trunk — its colour drifts gently between groves
        private const uint TraitPaletteFlora = 1u << 30;      // #3005: a solid plant body whose every cell picks its colour from the species' palette (the pumpkin)
        private const uint TraitCutoutCube = 1u << 31;        // #3085: a solid cube with a cutout tile (the energy fence) — opaque submesh, rigid clip (IsCutoutCubeKey)

        private sealed partial class BlockTraits
        {
            public readonly GameContent Content;

            /// <summary>#3220: the numeric id of the open lift gate (-1 when the content has none) — a sill that draws only its
            /// side faces (<see cref="IsCaplessSill"/>).</summary>
            public readonly int SillId = -1;
            private readonly uint[] _flags;
            private readonly float[] _emission;
            private readonly Vector2[] _material;
            private readonly sbyte[] _scatter;
            private readonly byte[] _solidFloraShape;
            private readonly byte[] _room; // #4708: 1 = a non-full block of the shared wet-cell rule, 2 = a door
            private readonly sbyte[] _plantFamily; // Plant bodies: PlantForms.FamilyOf per block id (-1 = stays a picture)

            public BlockTraits(GameContent content)
            {
                Content = content;
                int size = 1;
                foreach (var b in content.Blocks.Values)
                {
                    size = Mathf.Max(size, b.NumericId.Value + 1);
                }

                _flags = new uint[size];
                _emission = new float[size];
                _material = new Vector2[size];
                _scatter = new sbyte[size];
                _solidFloraShape = new byte[size];
                _plantFamily = new sbyte[size];
                _room = new byte[size];
                for (int i = 0; i < size; i++)
                {
                    var id = new BlockId((ushort)i);
                    string key = content.BlockById(id)?.Key;
                    uint f = 0;
                    if (IsTransparentSlow(content, id)) f |= TraitTransparent;
                    if (IsFloraBlockSlow(content, id)) f |= TraitFlora;
                    if (IsFoliageBlockSlow(content, id)) f |= TraitFoliage;
                    if (IsSlimPropBlockSlow(content, id)) f |= TraitSlimProp;
                    if (IsFluidBlockSlow(content, id)) f |= TraitFluid;
                    if (IsClearGlassSlow(content, id)) f |= TraitClearGlass;
                    if (IsWoodBlockSlow(content, id)) f |= TraitWood;
                    bool liquid = content.BlockById(id)?.Liquid ?? false; // #2106: oil — you sink into it like water
                    // No collider for water, fire, the energy gate, a liquid, a tree crown (#2184: walked through like a plant —
                    // the trunk beside it keeps its own, foliage never seals a neighbour's face) or an open twin (#2264/#3174: the
                    // mesher reads keys, not the Solid flag). #3422: the Shared rule the player's out-of-world guard reads too, so
                    // a cell drawn without a collider is never one the guard calls "stuck in a block".
                    if (BlocksBeyondTheStars.Shared.Definitions.WalkThroughBlocks.CubeHasCollider(key, liquid)) f |= TraitCollidable;
                    if (BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.IsPlantKey(key)) f |= TraitFloraPrefix; // #3358: + the singing plants
                    if (key != null && TallFlora.Contains(key)) f |= TraitTallFlora;
                    if (key != null && SolidFlora.Contains(key)) f |= TraitSolidFlora;
                    if (key != null && BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.KeepsOwnColour(key)) f |= TraitCultivated;
                    if (PlantForms.Hangs(key)) f |= TraitHangingFlora;
                    if (key != null && BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.IsRainbow(key)) f |= TraitRainbowFlora;
                    if (key is "water" or "gas" or "gas_dense" || LiquidLook.GlowsStill(key)) f |= TraitWater; // #2112: the gas sea meshes like water (a see-through surface); #3335/#3644: Ressaw and the red fluid too
                    if (key == "gas") f |= TraitGas; // #2128: …but is shaded as a drifting haze
                    if (key == "gas_dense") f |= TraitGas | TraitDenseGas; // #2134: the dense gas under it — the darker haze (mode 6)
                    if (key == "lava") f |= TraitLava;
                    if (key == "fire") f |= TraitFire;
                    if (IsTorchPropKey(key)) f |= TraitTorchProp; // #2520: the unlit twins too
                    if (key == "lantern" || key == "lantern_off") f |= TraitLantern;
                    if (key == "ladder") f |= TraitLadder;
                    if (key == "iron_wall") f |= TraitIronWall;
                    if (key == "flower_pot") f |= TraitFlowerPot;
                    if (key == FloraForm.BlockKey) f |= TraitBredPlant;
                    if (content.BlockById(id)?.Accent == true) f |= TraitAccentFlora;
                    if (key == SaguaroKey) f |= TraitTintedBody;
                    // #3005: the pumpkin — a rigid solid body like the saguaro (mode 4), coloured per cell from its palette.
                    if (key != null && BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.PaletteOf(key) != null) f |= TraitTintedBody | TraitPaletteFlora;
                    if (BlocksBeyondTheStars.Shared.Definitions.TreeFoliage.IsTinted(key)
                        || BlocksBeyondTheStars.Shared.Definitions.TreeWood.IsKey(key)) f |= TraitGroveTint;
                    if (IsCutoutCubeKey(key)) f |= TraitCutoutCube; // #3085: the energy fence
                    if ((f & (TraitTransparent | TraitFlora | TraitFoliage | TraitSlimProp | TraitCutoutCube)) != 0) f |= TraitExposesOpaqueFace;
                    // #2379: the cross-billboard plants — the same set the cross path draws (foliage with the flora_ prefix).
                    if ((f & TraitFoliage) != 0 && (f & TraitFloraPrefix) != 0) f |= TraitThinPlant;
                    _flags[i] = f;
                    _emission[i] = BlockEmissionSlow(content, id);
                    _material[i] = BlockMaterialSlow(content, id);
                    _scatter[i] = (sbyte)ScatterType(key);
                    _solidFloraShape[i] = (byte)SolidFloraShape(key);
                    _room[i] = (byte)(content.BlockById(id)?.Category == "door" ? 2 : WetCell.IsNonFullKey(key) ? 1 : 0);
                    _plantFamily[i] = (sbyte)(key != null ? PlantForms.FamilyOf(key) : -1);
                    if (key == "lift_gate_open")
                    {
                        SillId = i;
                    }
                }
            }

            /// <summary>#3220 (Lyxette): an open lift gate is a sill — its side tile keeps only the bottom rail, so it has
            /// no lid. Its top and bottom faces are never drawn: the opaque fence plate at hip height read as a second lift
            /// platform the player walked through.</summary>
            public bool IsCaplessSill(BlockId id, int faceDirY) => faceDirY != 0 && id.Value == SillId;

            // An id beyond the table (no definition) behaves like a null key: no traits, collidable, no scatter.
            public uint FlagsOf(BlockId id) => id.Value < _flags.Length ? _flags[id.Value] : TraitCollidable;
            public bool Has(BlockId id, uint flag) => (FlagsOf(id) & flag) != 0;
            public bool ExposesOpaqueFace(BlockId id) => id.IsAir || (FlagsOf(id) & TraitExposesOpaqueFace) != 0;

            /// <summary>#2379: whether a foliage cell (a crown leaf) draws its face toward this neighbour — air, a see-through
            /// block, or anything that never fills its cell: a cross-billboard plant (a fruit, a berry, a hanging plant)
            /// or a slim prop. Another crown cell or an opaque cube seals it, which keeps the crown a thin shell. #3085: a
            /// cutout cube (the energy fence) is seen through as well, so the crown keeps its face toward it.</summary>
            public bool OpensFoliageFace(BlockId id) => id.IsAir || (FlagsOf(id) & (TraitTransparent | TraitThinPlant | TraitSlimProp | TraitCutoutCube)) != 0;
            public float EmissionOf(BlockId id) => id.Value < _emission.Length ? _emission[id.Value] : 0f;
            public Vector2 MaterialOf(BlockId id) => id.Value < _material.Length ? _material[id.Value] : new Vector2(0.05f, 0.0f);
            public int ScatterOf(BlockId id) => id.Value < _scatter.Length ? _scatter[id.Value] : -1;
            public int SolidFloraShapeOf(BlockId id) => id.Value < _solidFloraShape.Length ? _solidFloraShape[id.Value] : 4;
            public bool IsNonFull(BlockId id) => id.Value < _room.Length && _room[id.Value] == 1;
            public bool IsDoor(BlockId id) => id.Value < _room.Length && _room[id.Value] == 2;
            public int PlantFamilyOf(BlockId id) => id.Value < _plantFamily.Length ? _plantFamily[id.Value] : -1;
        }

        private static volatile BlockTraits _traitsSlot;
        private static readonly object TraitsLock = new object();

        /// <summary>The trait table of a content snapshot (one per process in practice, #1522); a different
        /// snapshot replaces the slot. Thread-safe: builds race benignly, the slot swap is atomic.</summary>
        private static BlockTraits TraitsFor(GameContent content)
        {
            var t = _traitsSlot;
            if (t != null && ReferenceEquals(t.Content, content))
            {
                return t;
            }

            lock (TraitsLock)
            {
                t = _traitsSlot;
                if (t == null || !ReferenceEquals(t.Content, content))
                {
                    t = new BlockTraits(content);
                    _traitsSlot = t;
                }

                return t;
            }
        }

        private static Color BlockColor(GameContent content, BlockId id)
        {
            var def = content.BlockById(id);
            if (def == null)
            {
                return Color.magenta;
            }

            // Data-driven base colour (Material Editor materials carry their own tint).
            if (def.Color is int rgb)
            {
                return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
            }

            // A curated palette so the world reads intentionally until a real texture atlas
            // lands (M27). Unknown keys fall back to a stable colour derived from the key.
            switch (def.Key)
            {
                case "stone": return new Color(0.55f, 0.55f, 0.57f);
                case "dirt": return new Color(0.45f, 0.32f, 0.20f);
                case "basalt": return new Color(0.24f, 0.24f, 0.27f);
                case "ice": return new Color(0.70f, 0.85f, 0.95f);
                case "iron_ore": return new Color(0.60f, 0.50f, 0.45f);
                case "copper_ore": return new Color(0.72f, 0.45f, 0.30f);
                case "silicate": return new Color(0.80f, 0.78f, 0.60f);
                case "carbon": return new Color(0.16f, 0.16f, 0.18f);
                case "titanium_ore": return new Color(0.60f, 0.62f, 0.68f);
                case "data_cache": return new Color(0.20f, 0.70f, 0.90f);
                case "glass": return new Color(0.70f, 0.90f, 0.95f);
                case "glass_clear": return new Color(0.86f, 0.95f, 0.98f);
                case "force_field": return new Color(0.35f, 0.80f, 1f);
                case "iron_wall": return new Color(0.55f, 0.57f, 0.62f);
            }

            int h = 0;
            foreach (char c in def.Key)
            {
                h = h * 31 + c;
            }

            var rng = new System.Random(h);
            return new Color(
                0.35f + 0.5f * (float)rng.NextDouble(),
                0.35f + 0.5f * (float)rng.NextDouble(),
                0.35f + 0.5f * (float)rng.NextDouble());
        }

        private static void AddFace(List<Vector3> verts, List<int> tris, List<Color> colors, List<Vector2> uvs, List<Vector4> tangents, Vector3 p, int face, Color col0, Color col1, Color col2, Color col3, Rect uv, int uvRot = 0, Vector3[] quad = null)
        {
            int baseIndex = verts.Count;
            Vector3[] q = quad ?? FaceQuad(p, face, ref _addFaceQuadScratch);
            verts.Add(q[0]); verts.Add(q[1]); verts.Add(q[2]); verts.Add(q[3]);
            // Per-corner colours (AO in .b) in the same q0..q3 order as the verts/uvs below.
            colors.Add(col0); colors.Add(col1); colors.Add(col2); colors.Add(col3);

            // Tangent = world-space direction of +u, w = handedness toward +v, for the UV mapping below: q0→q3 is +u and
            // q0→q1 is +v, turned with the 90° UV rotation (#3055 — the parallax shift and the normal-map light of a
            // rotated top face now point the way its texture does). Lets the shader work in the tile's tangent space.
            Vector3 e1 = q[1] - q[0], e3 = q[3] - q[0];
            Vector3 nrm = Vector3.Cross(e1, e3).normalized;
            Vector3 tan = ((uvRot & 3) switch { 1 => e1, 2 => -e3, 3 => -e1, _ => e3 }).normalized;
            Vector3 vDir = (uvRot & 3) switch { 1 => -e3, 2 => -e1, 3 => e3, _ => e1 };
            float hand = Vector3.Dot(Vector3.Cross(nrm, tan), vDir) < 0f ? -1f : 1f;
            var tv = new Vector4(tan.x, tan.y, tan.z, hand);
            tangents.Add(tv); tangents.Add(tv); tangents.Add(tv); tangents.Add(tv);

            // 90°-step UV rotation: cycle the corner order (uvRot 0..3).
            Vector2 c0 = new(uv.xMin, uv.yMin), c1 = new(uv.xMin, uv.yMax);
            Vector2 c2 = new(uv.xMax, uv.yMax), c3 = new(uv.xMax, uv.yMin);
            var corners = _uvCornersScratch ??= new Vector2[4];
            corners[0] = c0; corners[1] = c1; corners[2] = c2; corners[3] = c3;
            uvs.Add(corners[uvRot & 3]);
            uvs.Add(corners[(uvRot + 1) & 3]);
            uvs.Add(corners[(uvRot + 2) & 3]);
            uvs.Add(corners[(uvRot + 3) & 3]);
            tris.Add(baseIndex); tris.Add(baseIndex + 1); tris.Add(baseIndex + 2);
            tris.Add(baseIndex); tris.Add(baseIndex + 2); tris.Add(baseIndex + 3);
        }

        /// <summary>Fills (and returns) the caller's thread-static 4-corner scratch array instead of allocating —
        /// each call site passes its OWN scratch field so two quads that are alive at the same time never alias.
        /// Callers may mutate the returned array; it is only valid until their next FaceQuad call.</summary>
        private static Vector3[] FaceQuad(Vector3 p, int face, ref Vector3[] scratch)
        {
            var q = scratch ??= new Vector3[4];
            switch (face)
            {
                case 0: q[0] = p + new Vector3(0, 1, 0); q[1] = p + new Vector3(0, 1, 1); q[2] = p + new Vector3(1, 1, 1); q[3] = p + new Vector3(1, 1, 0); break; // +Y
                case 1: q[0] = p + new Vector3(0, 0, 1); q[1] = p + new Vector3(0, 0, 0); q[2] = p + new Vector3(1, 0, 0); q[3] = p + new Vector3(1, 0, 1); break; // -Y
                case 2: q[0] = p + new Vector3(1, 0, 0); q[1] = p + new Vector3(1, 1, 0); q[2] = p + new Vector3(1, 1, 1); q[3] = p + new Vector3(1, 0, 1); break; // +X
                case 3: q[0] = p + new Vector3(0, 0, 1); q[1] = p + new Vector3(0, 1, 1); q[2] = p + new Vector3(0, 1, 0); q[3] = p + new Vector3(0, 0, 0); break; // -X
                case 4: q[0] = p + new Vector3(1, 0, 1); q[1] = p + new Vector3(1, 1, 1); q[2] = p + new Vector3(0, 1, 1); q[3] = p + new Vector3(0, 0, 1); break; // +Z
                default: q[0] = p + new Vector3(0, 0, 0); q[1] = p + new Vector3(0, 1, 0); q[2] = p + new Vector3(1, 1, 0); q[3] = p + new Vector3(1, 0, 0); break; // -Z
            }

            return q;
        }

        /// <summary>The <see cref="Faces"/> index for a signed axis (axis 0=X,1=Y,2=Z; sign ±1) — maps an
        /// in-plane neighbour direction to its face so the bevel can test whether that face is exposed.</summary>
        private static int FaceIndexFor(int axis, int sign)
            => axis == 0 ? (sign > 0 ? 2 : 3) : axis == 1 ? (sign > 0 ? 0 : 1) : (sign > 0 ? 4 : 5);

        /// <summary>A cell-local point with the three axis coordinates assigned by axis index.</summary>
        private static Vector3 AxisVec(int a0, float c0, int a1, float c1, int a2, float c2)
        {
            var v = Vector3.zero;
            v[a0] = c0; v[a1] = c1; v[a2] = c2;
            return v;
        }

        /// <summary>The face quad for a water SURFACE cell with every top-of-cell corner pulled down by
        /// <see cref="WaterSurfaceInset"/> (#658): the +Y face drops whole, a side face keeps its bottom edge
        /// flush and shortens at the top. Corners on the cell floor are untouched, so the water still meets
        /// the ground/bank exactly where the full cube would.</summary>
        private static Vector3[] WaterSurfaceQuad(Vector3 cell, int face)
        {
            var q = FaceQuad(cell, face, ref _waterQuadScratch);
            for (int i = 0; i < 4; i++)
            {
                if (q[i].y - cell.y > 0.5f)
                {
                    q[i].y = cell.y + 1f - WaterSurfaceInset;
                }
            }

            return q;
        }

        /// <summary>#4708: how far the water in the cell of a form stands back from the cell's sides and floor. Less than any
        /// form is thick, so no gap shows, but a stair's own outer faces lie exactly on those planes and would flicker.</summary>
        private const float WetFormInset = 0.004f;

        /// <summary>One face of the water volume in a wet cell: the inset surface on top (<see cref="WaterSurfaceQuad"/>), the
        /// others the cell's own, for a form pulled in by <see cref="WetFormInset"/>.</summary>
        private static Vector3[] WetCellQuad(Vector3 cell, int face, bool surface, bool form)
        {
            var dir = Faces[face];
            var q = surface && dir.Y >= 0 ? WaterSurfaceQuad(cell, face) : FaceQuad(cell, face, ref _waterQuadScratch);
            if (form && !(surface && dir.Y == 1))
            {
                var inward = new Vector3(dir.X, dir.Y, dir.Z) * -WetFormInset;
                for (int i = 0; i < 4; i++)
                {
                    q[i] += inward;
                }
            }

            return q;
        }

        /// <summary>The face quad with each corner pulled inward by <see cref="BevelAmount"/> along an in-plane
        /// axis IFF that edge is a convex exposed edge (the in-plane neighbour face is open). Edges against a
        /// solid neighbour stay flush, so beveled and unbeveled cubes still tile without gaps.</summary>
        private static Vector3[] BevelInsetQuad(Vector3 cell, int face, int openMask)
        {
            var q = FaceQuad(cell, face, ref _bevelQuadScratch);
            var dir = Faces[face];
            int na = dir.X != 0 ? 0 : dir.Y != 0 ? 1 : 2;
            for (int i = 0; i < 4; i++)
            {
                var c = q[i];
                for (int axis = 0; axis < 3; axis++)
                {
                    if (axis == na)
                    {
                        continue;
                    }

                    int sgn = c[axis] - cell[axis] > 0.5f ? 1 : -1;
                    if ((openMask & (1 << FaceIndexFor(axis, sgn))) != 0)
                    {
                        c[axis] -= sgn * BevelAmount;
                    }
                }

                q[i] = c;
            }

            return q;
        }

        /// <summary>Adds the render-only bevel geometry for one plain opaque cube: a 45° chamfer strip for every
        /// exposed convex EDGE (both faces sharing it open) and a small triangle for every exposed convex CORNER
        /// (all three faces open). Windings are fixed so each polygon's geometric normal faces outward. Carries a
        /// representative attribute snapshot of the block and the light of the faces it lies between
        /// (<see cref="ChamferLight"/>; <paramref name="w"/> = the cube's world cell; <paramref name="soft"/> = their daylight point
        /// by point, null where a face has one value).</summary>
        private static void EmitBevel(List<Vector3> verts, List<int> tris, List<Color> colors, List<Vector2> uvs,
            List<Vector4> tangents, List<Vector2> skyUv, List<Vector4> leafUv, List<Vector3> blockLight, List<Vector3> blockLightDir,
            Vector3 cell, int openMask, Rect uv, float matR, float matG, float emission, float tintMode, Vector4 leaf,
            MeshLight light, ChamferSky soft, Vector3i w, int capMask = 0)
        {
            float b = BevelAmount;
            int lit = 0; // the faces the strip or corner being added lies between, and their light
            float sky = 0f;
            Vector3 bl = Vector3.zero, blDir = Vector3.zero;
            bool Open(int axis, int sign) => (openMask & (1 << FaceIndexFor(axis, sign))) != 0;

            void AddPoly(Vector3 a, Vector3 v1, Vector3 v2, bool isQuad, Vector3 v3, Vector3 outward)
            {
                a += cell; v1 += cell; v2 += cell;
                if (isQuad)
                {
                    v3 += cell;
                }

                Vector3 far = isQuad ? v3 : v2;
                bool flip = Vector3.Dot(Vector3.Cross(v1 - a, far - a), outward) < 0f;
                float shade = Mathf.Clamp(0.72f + 0.28f * outward.normalized.y, 0.5f, 1f);
                var col = new Color(matR, matG, shade, emission);
                Vector3 tan3 = (far - a).sqrMagnitude > 1e-8f ? (far - a).normalized : (v1 - a).normalized;
                var tan = new Vector4(tan3.x, tan3.y, tan3.z, -1f);
                int baseIdx = verts.Count;

                // Per-vertex UVs: project each vertex's cell-local position onto the plane perpendicular to
                // the polygon's dominant axis and map it across the block's tile. A single shared UV (uv.center)
                // gave every chamfer/corner a zero-area UV footprint, which on the mipmapped, gutter-less atlas
                // sampled a coarse cross-tile average that resolved to near-white — the "white corners" bug. A
                // real (non-degenerate) footprint makes the chamfer sample the block's own texel, correctly lit.
                Vector3 nAbs = new Vector3(Mathf.Abs(outward.x), Mathf.Abs(outward.y), Mathf.Abs(outward.z));
                int domAxis = nAbs.x >= nAbs.y && nAbs.x >= nAbs.z ? 0 : (nAbs.y >= nAbs.z ? 1 : 2);
                int uAxis = domAxis == 0 ? 1 : 0;
                int vAxis = domAxis == 2 ? 1 : 2;

                void Push(Vector3 p)
                {
                    Vector3 loc = p - cell;
                    var uvv = new Vector2(uv.xMin + Mathf.Clamp01(loc[uAxis]) * uv.width,
                                          uv.yMin + Mathf.Clamp01(loc[vAxis]) * uv.height);
                    verts.Add(p); colors.Add(col); uvs.Add(uvv); tangents.Add(tan);
                    skyUv.Add(new Vector2(soft != null ? soft.At(lit, loc) : sky, tintMode)); leafUv.Add(leaf); blockLight.Add(bl); blockLightDir.Add(blDir);
                }

                if (isQuad)
                {
                    if (!flip) { Push(a); Push(v1); Push(v2); Push(v3); }
                    else { Push(a); Push(v3); Push(v2); Push(v1); }
                    tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                    tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
                }
                else
                {
                    if (!flip) { Push(a); Push(v1); Push(v2); }
                    else { Push(a); Push(v2); Push(v1); }
                    tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                }
            }

            // Chamfer strips — one per exposed convex edge.
            for (int axisA = 0; axisA < 3; axisA++)
            for (int axisB = axisA + 1; axisB < 3; axisB++)
            {
                int axisC = 3 - axisA - axisB;
                for (int sa = -1; sa <= 1; sa += 2)
                for (int sb = -1; sb <= 1; sb += 2)
                {
                    if (!Open(axisA, sa) || !Open(axisB, sb))
                    {
                        continue;
                    }

                    float tLo = Open(axisC, -1) ? b : 0f;
                    float tHi = Open(axisC, 1) ? 1f - b : 1f;
                    float aMain = sa > 0 ? 1f : 0f, aInset = sa > 0 ? 1f - b : b;
                    float bMain = sb > 0 ? 1f : 0f, bInset = sb > 0 ? 1f - b : b;
                    Vector3 pAlo = AxisVec(axisA, aMain, axisB, bInset, axisC, tLo);
                    Vector3 pAhi = AxisVec(axisA, aMain, axisB, bInset, axisC, tHi);
                    Vector3 pBlo = AxisVec(axisB, bMain, axisA, aInset, axisC, tLo);
                    Vector3 pBhi = AxisVec(axisB, bMain, axisA, aInset, axisC, tHi);
                    lit = (1 << FaceIndexFor(axisA, sa)) | (1 << FaceIndexFor(axisB, sb));
                    ChamferLight(light, lit, w, out sky, out bl, out blDir);
                    AddPoly(pAlo, pAhi, pBhi, true, pBlo, AxisVec(axisA, sa, axisB, sb, axisC, 0f));

                    // Caps (#4358, ChunkMesher.BevelCaps.cs): the strip ends flush against a neighbour without this chamfer —
                    // the triangle the cut leaves open in the neighbour's plane, facing back along the strip.
                    int capBit = BevelEdgeIndex(axisA, axisB, sa, sb) * 2;
                    if ((capMask & (1 << capBit)) != 0)
                    {
                        AddPoly(AxisVec(axisA, aMain, axisB, bMain, axisC, 0f), pAlo, pBlo, false, Vector3.zero,
                            AxisVec(axisC, 1f, axisA, 0f, axisB, 0f));
                    }

                    if ((capMask & (2 << capBit)) != 0)
                    {
                        AddPoly(AxisVec(axisA, aMain, axisB, bMain, axisC, 1f), pAhi, pBhi, false, Vector3.zero,
                            AxisVec(axisC, -1f, axisA, 0f, axisB, 0f));
                    }
                }
            }

            // Corner triangles — one per exposed convex corner.
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                if (!Open(0, sx) || !Open(1, sy) || !Open(2, sz))
                {
                    continue;
                }

                float xI = sx > 0 ? 1f - b : b, yI = sy > 0 ? 1f - b : b, zI = sz > 0 ? 1f - b : b;
                Vector3 pX = new(sx > 0 ? 1f : 0f, yI, zI);
                Vector3 pY = new(xI, sy > 0 ? 1f : 0f, zI);
                Vector3 pZ = new(xI, yI, sz > 0 ? 1f : 0f);
                lit = (1 << FaceIndexFor(0, sx)) | (1 << FaceIndexFor(1, sy)) | (1 << FaceIndexFor(2, sz));
                ChamferLight(light, lit, w, out sky, out bl, out blDir);
                AddPoly(pX, pY, pZ, false, Vector3.zero, new Vector3(sx, sy, sz));
            }
        }
    }

    /// <summary>The plain-data result of <see cref="ChunkMesher.BuildGeometry"/>: the vertex/index/attribute
    /// lists plus precomputed flat normals and bounds, holding NO Unity Mesh objects — so it can be produced on
    /// a worker thread and uploaded later. <see cref="ToMeshes"/> performs the (main-thread-only) Mesh API
    /// calls to turn it into the render + collision meshes.
    /// POOLED: instances come from <see cref="Rent"/> and the consumer MUST call <see cref="Release"/> once the
    /// data has been uploaded or discarded — the lists (and their large backing arrays) are then reused by the
    /// next build instead of becoming per-remesh garbage.</summary>
    public sealed partial class ChunkMeshData
    {
        public readonly List<Vector3> Verts = new List<Vector3>();
        public readonly List<int> OpaqueTris = new List<int>();       // submesh 0 (BlockAtlas)
        public readonly List<int> TransparentTris = new List<int>();  // submesh 1 (BlockAtlasTransparent — glass / force fields)
        public readonly List<int> PaintTris = new List<int>();        // submesh 2 (paint atlas — player-painted design faces)
        public readonly List<int> ColliderTris = new List<int>();     // solid faces only (fluids excluded) → the collision mesh
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Vector2> SkyUv = new List<Vector2>();    // TEXCOORD1: skylight in .x, tint mode in .y
        public readonly List<Vector4> LeafUv = new List<Vector4>();   // TEXCOORD2: foliage cutout flag in .x, flora/hull/dye/bark tint in .yzw
        public readonly List<Vector3> BlockLight = new List<Vector3>();   // TEXCOORD3: propagated coloured block-light
        public readonly List<Vector3> BlockLightDir = new List<Vector3>();// TEXCOORD4: dominant block-light direction
        public readonly List<Vector4> Tangents = new List<Vector4>();
        public readonly List<Vector3> Normals = new List<Vector3>();  // flat per-face normals (see ChunkMesher.AccumulateFlatNormals)
        public readonly List<Vector3> ColliderVerts = new List<Vector3>(); // the collision mesh's own vertices (greedy rects + shaped blocks)
        public Bounds Bounds;
        public Bounds ColliderBounds;
        public readonly List<Vector4> Scatter = new List<Vector4>();  // ground-detail scatter points (xyz = local pos, w = type); NOT uploaded to the mesh
        public readonly List<Vector4> GrassTops = new List<Vector4>(); // #3056 carpet tops (xyz = local top centre, w = block id + skylight fraction); NOT uploaded
        public readonly List<CrownCell> CrownCells = new List<CrownCell>(); // Staged crowns: the crown cells for CrownClusters; NOT uploaded
        public readonly List<Vector4> ScrubTops = new List<Vector4>(); // Ground cover: open tops of bare ground that grow a dry tuft or carry pebbles (xyz = local top centre, w = block id + skylight fraction); NOT uploaded
        public readonly List<Vector4> ScrubLight = new List<Vector4>(); // Ground cover: per ScrubTops entry, xyz = the placed light above, w = 0 a tuft / 1 pebbles; NOT uploaded
        public readonly List<int> GrassEdges = new List<int>(); // Grass clumps: per GrassTops entry, the sides where the ground drops (bit 0 +X, 1 -X, 2 +Z, 3 -Z); NOT uploaded
        public readonly List<PlantCell> PlantCells = new List<PlantCell>(); // Plant bodies: the small plants PlantBodies draws as bodies near the camera; NOT uploaded

        /// <summary>The interleaved GPU vertex buffer produced by <see cref="Pack"/> — <see cref="PackedCount"/>
        /// valid entries (the array itself is grown geometrically and reused with the pooled instance).</summary>
        public PackedVertex[] Packed = System.Array.Empty<PackedVertex>();

        // Main-thread scratch for the 16-bit index upload (ToMeshes runs on the main thread only).
        private static ushort[] _index16Scratch;

        /// <summary>Indirect light (#4361): which parts the last <see cref="ToMeshes"/> gave the render mesh (a bit
        /// mask read by <c>IndirectLight.ApplyParts</c>), or -1 for the classic three parts.</summary>
        public int RayParts = -1;

        /// <summary>How many entries of <see cref="Packed"/> are valid (equals <c>Verts.Count</c> after
        /// <see cref="Pack"/>).</summary>
        public int PackedCount;

        /// <summary>#1529: FNV-1a over the collider vertices + triangles, computed on the worker. GameBootstrap
        /// skips the collision Mesh + the Physics cook when a rebuild's collider geometry is byte-identical to
        /// the one the chunk already carries (tint/glow/paint edits, neighbour re-dirties). 0 = not computed.</summary>
        public ulong ColliderHash;

        /// <summary>#1823: face-to-face connectivity through non-opaque cells (see <c>ChunkVisibility</c>), computed on
        /// the worker. Not part of the mesh; GameBootstrap feeds it to the visibility walk.</summary>
        public ushort Connectivity = BlocksBeyondTheStars.Client.ChunkVisibility.AllConnected;

        public static ulong HashCollider(List<Vector3> verts, List<int> tris)
        {
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                h = (h ^ (uint)System.BitConverter.SingleToInt32Bits(v.x)) * 1099511628211UL;
                h = (h ^ (uint)System.BitConverter.SingleToInt32Bits(v.y)) * 1099511628211UL;
                h = (h ^ (uint)System.BitConverter.SingleToInt32Bits(v.z)) * 1099511628211UL;
            }

            for (int i = 0; i < tris.Count; i++)
            {
                h = (h ^ (uint)tris[i]) * 1099511628211UL;
            }

            h = (h ^ (uint)verts.Count) * 1099511628211UL;
            return h == 0 ? 1UL : h;
        }

        // Small bounded pool: builds run on worker threads while Release happens on the main thread, so access
        // is lock-guarded (a handful of ops per frame — contention is negligible). The cap bounds how much list
        // capacity idles here; an over-cap Release simply drops the instance to the GC (= the old behaviour).
        private static readonly int MaxPooled = System.Math.Max(8, ChunkBuildBudget.InFlightWhileLoading(System.Environment.ProcessorCount)); // #4045: one per build in flight
        private static readonly Stack<ChunkMeshData> Pool = new Stack<ChunkMeshData>();
        private bool _pooled;

        /// <summary>A cleared instance from the pool (or a fresh one). Pair every Rent with a
        /// <see cref="Release"/> on the consuming side.</summary>
        public static ChunkMeshData Rent()
        {
            lock (Pool)
            {
                if (Pool.Count > 0)
                {
                    var d = Pool.Pop();
                    d._pooled = false;
                    return d;
                }
            }

            return new ChunkMeshData();
        }

        /// <summary>Returns the buffers to the pool. Call exactly once, after <see cref="ToMeshes"/> (the Mesh
        /// owns a copy of everything) or when the build is discarded; the instance and its lists must not be
        /// touched afterwards.</summary>
        public void Release()
        {
            lock (Pool)
            {
                if (_pooled || Pool.Count >= MaxPooled)
                {
                    return; // double-release, or the pool is full — let the GC take it
                }

                Verts.Clear(); OpaqueTris.Clear(); TransparentTris.Clear(); PaintTris.Clear(); ColliderTris.Clear(); ColliderVerts.Clear();
                Colors.Clear(); Uvs.Clear(); SkyUv.Clear(); LeafUv.Clear();
                BlockLight.Clear(); BlockLightDir.Clear(); Tangents.Clear(); Normals.Clear(); Scatter.Clear(); ScatterLight.Clear(); GrassTops.Clear(); GrassLight.Clear(); ReliefRuns.Clear();
                CrownCells.Clear();
                GrassEdges.Clear();
                GrassNotches.Clear();
                ScrubTops.Clear();
                ScrubLight.Clear();
                PlantCells.Clear();
                GrowthCells.Clear();
                PackedCount = 0; // the array itself stays — it is the buffer the next build packs into
                ColliderHash = 0;
                Connectivity = BlocksBeyondTheStars.Client.ChunkVisibility.AllConnected;
                Bounds = default;
                ColliderBounds = default;
                _pooled = true;
                Pool.Push(this);
            }
        }

        /// <summary>One vertex in the compact GPU layout (#966). The default Mesh API stores every channel as
        /// full floats — position + normal + tangent + colour + five UV sets came to 112 B/vertex, which at the
        /// ~1200 chunks a view distance of 8 keeps resident was the single largest block of client memory.
        /// Quantising the channels that do not need float precision brings that to 60 B; combined with
        /// <see cref="Mesh.UploadMeshData"/> dropping the system-RAM copy (see <see cref="ToMeshes"/>), chunk
        /// mesh memory falls to roughly a quarter of what it was.
        ///
        /// The field order MUST match <see cref="VertexLayout"/> — Unity derives each attribute's byte offset
        /// from the order of the descriptors within the stream. Shaders need no change: the GPU expands
        /// SNorm8/UNorm8/Float16 to float on read, exactly like the CPU-side floats it replaces.</summary>
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct PackedVertex
        {
            public Vector3 Position;              // Float32x3 — block-local position, needs full precision
            public sbyte Nx, Ny, Nz, Nw;          // SNorm8x4  — unit face normal; w = parallax relief 0..1 (#3055)
            public sbyte Tx, Ty, Tz, Tw;          // SNorm8x4  — tangent xyz + handedness (all exactly ±1/0)
            public byte Cr, Cg, Cb, Ca;           // UNorm8x4  — gloss / metal / shade×AO / emission, all 0..1
            public Vector2 Uv;                    // Float32x2 — atlas coordinates, kept float (tile precision)
            public float SkyX, SkyY;              // Float32x2 — skylight 0..1, tint mode + animation code (up to ~10⁶: #3062, a half clamped it)
            public ushort LeafX, LeafY, LeafZ, LeafW;  // Float16x4 — foliage flag + tint, or the water-body data
            public ushort BlX, BlY, BlZ, BlW;     // Float16x4 — propagated block-light colour (may exceed 1)
            public sbyte Dx, Dy, Dz, Dw;          // SNorm8x4  — block-light direction (unit or zero)
        }

        /// <summary>The vertex stream layout matching <see cref="PackedVertex"/>, in VertexAttribute enum order
        /// (Unity requires that within a stream). 60 B/vertex against the 112 B the plain Mesh setters use.</summary>
        private static readonly Rendering.VertexAttributeDescriptor[] VertexLayout =
        {
            new Rendering.VertexAttributeDescriptor(Rendering.VertexAttribute.Position, Rendering.VertexAttributeFormat.Float32, 3),
            new Rendering.VertexAttributeDescriptor(Rendering.VertexAttribute.Normal, Rendering.VertexAttributeFormat.SNorm8, 4),
            new Rendering.VertexAttributeDescriptor(Rendering.VertexAttribute.Tangent, Rendering.VertexAttributeFormat.SNorm8, 4),
            new Rendering.VertexAttributeDescriptor(Rendering.VertexAttribute.Color, Rendering.VertexAttributeFormat.UNorm8, 4),
            new Rendering.VertexAttributeDescriptor(Rendering.VertexAttribute.TexCoord0, Rendering.VertexAttributeFormat.Float32, 2),
            new Rendering.VertexAttributeDescriptor(Rendering.VertexAttribute.TexCoord1, Rendering.VertexAttributeFormat.Float32, 2),
            new Rendering.VertexAttributeDescriptor(Rendering.VertexAttribute.TexCoord2, Rendering.VertexAttributeFormat.Float16, 4),
            new Rendering.VertexAttributeDescriptor(Rendering.VertexAttribute.TexCoord3, Rendering.VertexAttributeFormat.Float16, 4),
            new Rendering.VertexAttributeDescriptor(Rendering.VertexAttribute.TexCoord4, Rendering.VertexAttributeFormat.SNorm8, 4),
        };

        // Nothing downstream re-reads or re-validates what we just built: the indices come from our own
        // emitters and the bounds are computed analytically, so skip both checks on every upload.
        private const Rendering.MeshUpdateFlags UploadFlags =
            Rendering.MeshUpdateFlags.DontRecalculateBounds | Rendering.MeshUpdateFlags.DontValidateIndices;

        /// <summary>Interleaves the per-attribute build lists into <see cref="Packed"/>. Pure struct maths — safe
        /// on the build worker thread, and kept off the main thread on purpose (the upload is already there).
        /// The emitters fill every channel in lockstep with <see cref="Verts"/>, so all lists have equal length.
        /// </summary>
        public void Pack()
        {
            int n = Verts.Count;
            if (Packed.Length < n)
            {
                // Geometric growth, so a chunk that keeps re-meshing at a similar size stops reallocating.
                Packed = new PackedVertex[Mathf.NextPowerOfTwo(Mathf.Max(n, 1024))];
            }

            var packed = Packed;
            for (int i = 0; i < n; i++)
            {
                Vector3 nrm = Normals[i];
                Vector4 tan = Tangents[i];
                Color col = Colors[i];
                Vector2 sky = SkyUv[i];
                Vector4 leaf = LeafUv[i];
                Vector3 bl = BlockLight[i];
                Vector3 dir = BlockLightDir[i];

                packed[i] = new PackedVertex
                {
                    Position = Verts[i],
                    Nx = SNorm(nrm.x), Ny = SNorm(nrm.y), Nz = SNorm(nrm.z), Nw = 0,
                    Tx = SNorm(tan.x), Ty = SNorm(tan.y), Tz = SNorm(tan.z), Tw = SNorm(tan.w),
                    Cr = UNorm(col.r), Cg = UNorm(col.g), Cb = UNorm(col.b), Ca = UNorm(col.a),
                    Uv = Uvs[i],
                    SkyX = sky.x, SkyY = sky.y,
                    LeafX = Half(leaf.x), LeafY = Half(leaf.y), LeafZ = Half(leaf.z), LeafW = Half(leaf.w),
                    BlX = Half(bl.x), BlY = Half(bl.y), BlZ = Half(bl.z), BlW = 0,
                    Dx = SNorm(dir.x), Dy = SNorm(dir.y), Dz = SNorm(dir.z), Dw = 0,
                };
            }

            ApplyRelief(packed);
            PackedCount = n;
        }

        /// <summary>Quantises a -1..1 value to the SNorm8 the GPU expands back by dividing by 127.</summary>
        public static sbyte SNorm(float v) => (sbyte)Mathf.Clamp(Mathf.RoundToInt(v * 127f), -127, 127);

        /// <summary>Quantises a 0..1 value to the UNorm8 the GPU expands back by dividing by 255.</summary>
        public static byte UNorm(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        [StructLayout(LayoutKind.Explicit)]
        private struct FloatBits
        {
            [FieldOffset(0)] public float F;
            [FieldOffset(0)] public uint U;
        }

        /// <summary>IEEE-754 float → half (binary16), round-to-nearest-even. Hand-rolled rather than
        /// <c>Mathf.FloatToHalf</c> so it is unambiguously pure managed maths on the build worker thread.
        /// Sub-normals flush to zero and overflow clamps to the largest finite half — both are far outside the
        /// 0..~8 range these channels carry, and a NaN/Inf leaking into a vertex buffer would be far worse.
        /// </summary>
        public static ushort Half(float value)
        {
            FloatBits bits = default;
            bits.F = value;
            uint x = bits.U;
            uint sign = (x >> 16) & 0x8000u;
            uint magnitude = x & 0x7FFFFFFFu;

            if (magnitude >= 0x7F800000u)
            {
                return (ushort)(sign | (magnitude > 0x7F800000u ? 0u : 0x7BFFu)); // NaN → ±0, Inf → max finite
            }

            int exp = (int)((x >> 23) & 0xFFu) - 127 + 15;
            uint mant = x & 0x7FFFFFu;
            if (exp <= 0)
            {
                return (ushort)sign; // sub-normal/underflow → signed zero
            }

            uint half = ((uint)exp << 10) | (mant >> 13);
            if ((mant & 0x1000u) != 0 && ((mant & 0xFFFu) != 0 || (half & 1u) != 0))
            {
                half++; // round half to even; a carry into the exponent is the correct rounded result
            }

            return (ushort)(sign | (half >= 0x7C00u ? 0x7BFFu : half));
        }

        /// <summary>Uploads the data into a render mesh (opaque + see-through submeshes) and a separate
        /// fluid-excluded collision mesh. MUST run on the main thread (the Unity Mesh API is not thread-safe).
        ///
        /// The render mesh is built through the low-level buffer API so it gets the compact
        /// <see cref="PackedVertex"/> layout, and is then uploaded with <c>markNoLongerReadable: true</c> —
        /// without that Unity keeps a full system-RAM copy of every chunk mesh next to the GPU one, doubling
        /// their cost (#966). Nothing reads a chunk mesh back: the collider has its own mesh, and the ship/
        /// speeder meshers only ever assign the render mesh to a MeshFilter.
        ///
        /// A consequence of the non-readable upload is that the previous mesh can no longer be Clear()ed and
        /// refilled, so every build returns a FRESH mesh — callers must destroy the one they replace (Unity does
        /// not collect Mesh objects), which is what <c>GameBootstrap.ApplyChunkMesh</c> does.</summary>
        /// <param name="buildCollider">false = the caller keeps the collider it already has (#1529, identical
        /// collider hash) — no collision Mesh is created.</param>
        /// <param name="worldChunk">true for a chunk of the world: while the indirect light is on (#4361, desktop High)
        /// its mesh is laid out for the light rays — only the parts it has, the glowing faces as a part of their own
        /// (<see cref="RayParts"/> says which). Everywhere else this changes nothing.</param>
        public (Mesh Render, Mesh Collider) ToMeshes(bool buildCollider = true, bool worldChunk = false)
        {
            // Indirect light: the faces of glowing blocks go to the end of the opaque list (0 while it is off).
            int nGlow = worldChunk ? IndirectLight.MoveGlowLast(Packed, OpaqueTris) : 0;
            // #1528: a chunk with ≤ 65535 vertices (all but pathological layouts) uploads 16-bit indices — half
            // the index bandwidth, and the format GLES/WebGL prefers.
            var indexFormat = PackedCount <= ushort.MaxValue ? Rendering.IndexFormat.UInt16 : Rendering.IndexFormat.UInt32;
            var mesh = new Mesh { indexFormat = indexFormat };
            if (worldChunk)
            {
                IndirectLight.PrepareMesh(mesh); // the light rays read the buffers on the graphics card
            }

            mesh.SetVertexBufferParams(PackedCount, VertexLayout);
            if (PackedCount > 0)
            {
                mesh.SetVertexBufferData(Packed, 0, 0, PackedCount, 0, UploadFlags);
            }

            // Three submeshes sharing one vertex buffer: 0 = opaque (BlockAtlas), 1 = see-through
            // (BlockAtlasTransparent), 2 = player-painted design faces (paint atlas). The renderer is given
            // the materials in the same order. An empty submesh just draws nothing — chunks without glass or
            // paint pay no extra draw call. They share one index buffer, laid out opaque | transparent | paint.
            int nOpaque = OpaqueTris.Count, nTransparent = TransparentTris.Count, nPaint = PaintTris.Count;
            int nTotal = nOpaque + nTransparent + nPaint;
            mesh.SetIndexBufferParams(nTotal, indexFormat);
            if (indexFormat == Rendering.IndexFormat.UInt16)
            {
                if (nTotal > 0)
                {
                    var buf = _index16Scratch;
                    if (buf == null || buf.Length < nTotal)
                    {
                        buf = _index16Scratch = new ushort[Mathf.NextPowerOfTwo(Mathf.Max(nTotal, 4096))];
                    }

                    int w = 0;
                    for (int i = 0; i < nOpaque; i++) buf[w++] = (ushort)OpaqueTris[i];
                    for (int i = 0; i < nTransparent; i++) buf[w++] = (ushort)TransparentTris[i];
                    for (int i = 0; i < nPaint; i++) buf[w++] = (ushort)PaintTris[i];
                    mesh.SetIndexBufferData(buf, 0, 0, nTotal, UploadFlags);
                }
            }
            else
            {
                if (nOpaque > 0)
                {
                    mesh.SetIndexBufferData(OpaqueTris, 0, 0, nOpaque, UploadFlags);
                }

                if (nTransparent > 0)
                {
                    mesh.SetIndexBufferData(TransparentTris, 0, nOpaque, nTransparent, UploadFlags);
                }

                if (nPaint > 0)
                {
                    mesh.SetIndexBufferData(PaintTris, 0, nOpaque + nTransparent, nPaint, UploadFlags);
                }
            }

            // Indirect light: a world chunk for the light rays gets only the parts it has (-1 while it is off).
            RayParts = worldChunk ? IndirectLight.LayOut(mesh, Bounds, nOpaque, nGlow, nTransparent, nPaint, UploadFlags) : -1;
            if (RayParts < 0)
            {
                mesh.subMeshCount = 3;
                // Every submesh gets the whole chunk's bounds: conservative (never culls something that is visible)
                // and free, where a per-submesh sweep would be another pass over the vertices.
                mesh.SetSubMesh(0, new Rendering.SubMeshDescriptor(0, nOpaque) { bounds = Bounds }, UploadFlags);
                mesh.SetSubMesh(1, new Rendering.SubMeshDescriptor(nOpaque, nTransparent) { bounds = Bounds }, UploadFlags);
                mesh.SetSubMesh(2, new Rendering.SubMeshDescriptor(nOpaque + nTransparent, nPaint) { bounds = Bounds }, UploadFlags);
            }

            mesh.bounds = Bounds;
            mesh.UploadMeshData(true); // drop the system-RAM copy — the mesh is render-only from here on

            // Collision mesh: its OWN vertex list (greedy-merged solid faces + shaped-block geometry, fluids
            // excluded so water is passable) — far fewer verts/tris than the render mesh, which is exactly
            // what makes the WebGL cook and the desktop Physics.BakeMesh cheap. Deliberately left readable and
            // on the plain float layout: Physics.BakeMesh/MeshCollider read this mesh back to cook it, and its
            // vertex count is a fraction of the render mesh's, so it is not where the memory sits.
            Mesh collider = null;
            if (buildCollider && ColliderTris.Count > 0)
            {
                collider = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                collider.SetVertices(ColliderVerts);
                collider.SetTriangles(ColliderTris, 0);
                collider.bounds = ColliderBounds;
            }

            return (mesh, collider);
        }
    }
}
