// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Client-side cache of chunks received from the server. This is a *view* of the
    /// authoritative world, not the source of truth: edits arrive as server messages.
    /// </summary>
    public sealed partial class ClientWorld
    {
        private readonly Dictionary<ChunkCoord, ChunkData> _chunks = new Dictionary<ChunkCoord, ChunkData>();

        // This world's circumference (set from WorldEnvironment) — chunk/block X wrap at the right size.
        private int _circumference = WorldConstants.Circumference;

        // World positions of coloured light sources (placed glow blocks + dedicated light blocks) → light
        // colour (0xRRGGBB), bucketed per canonical chunk (#1515). Lets the chunk mesher pull in nearby lights
        // ACROSS chunk seams so a placed lamp's colour propagates into neighbouring chunks, not just its own.
        // Per-chunk buckets make unloading a chunk one dictionary remove (it used to be 4096 removes per chunk,
        // 200k in one frame for a 50-chunk unload batch) and let LightSourcesNear visit only the neighbouring
        // chunks instead of every light in the world per mesh dispatch.
        private readonly Dictionary<ChunkCoord, Dictionary<Vector3i, int>> _lightSources = new Dictionary<ChunkCoord, Dictionary<Vector3i, int>>();

        // The inherent light colour of a block id (0 = not a light block), supplied once from GameContent.
        private System.Func<ushort, int> _blockLightColor = _ => 0;

        public IReadOnlyDictionary<ChunkCoord, ChunkData> Chunks => _chunks;

        /// <summary>Sets the world circumference (per-body size) so the wrap matches the server.</summary>
        public void SetCircumference(int circumference)
            => _circumference = circumference > 0 ? circumference : WorldConstants.Circumference;

        /// <summary>Provides the block-id → inherent-light-colour lookup (from the content registry) used to
        /// index dedicated light blocks as light sources.</summary>
        public void SetBlockLightResolver(System.Func<ushort, int> resolver) => _blockLightColor = resolver;

        // Generation 11: glowing plants that light their surroundings. Their light colour is the world's colour of the
        // species, or — the rainbow class — the colour of the plant's own cell, so it is asked per position; the id
        // table keeps that call off the (vast) majority of cells that are no such plant. #2858: the classic glowers
        // (a declared lightColor) are registered too, so they cast their world colour instead of the declared one.
        private bool[]? _cellLightIds;
        private System.Func<ushort, Vector3i, int>? _cellLightColor;

        /// <summary>Registers the blocks whose light colour depends on the world or on their cell (the glowing plants)
        /// and the resolver asked for them with the cell's canonical position; null clears it. For a registered block the
        /// resolver wins over the block's own light colour (0 from it falls back to that). Set it before a world's chunks
        /// are stored — a chunk already indexed keeps the lights it was indexed with.</summary>
        public void SetCellLightResolver(System.Func<ushort, Vector3i, int>? resolver, IEnumerable<ushort>? ids)
        {
            _cellLightColor = resolver;
            _cellLightIds = resolver == null ? null : IdFlags(ids);
        }

        // Bred plants (#2209): the glow channel of such a cell holds the plant's packed form (FloraForm), not a
        // light colour — whether and how brightly it lights is one field of that form, its colour is the cell's tint.
        private bool[]? _formIds;

        /// <summary>Registers the blocks whose glow channel is a packed <see cref="FloraForm"/> (the bred plant); null
        /// clears it. Such a cell is a light only when its form glows — see <see cref="FormLight"/>. Set it before a
        /// world's chunks are stored, like <see cref="SetCellLightResolver"/>.</summary>
        public void SetFormBlocks(IEnumerable<ushort>? ids) => _formIds = IdFlags(ids);

        // Sound blocks (#3906): their glow channel is their tone's brightness — a LOOK, drawn as emission by the mesher —
        // and never a light. A player may shape two thousand of them, and every indexed light is a flood fill.
        private bool[]? _glowLookIds;

        /// <summary>Registers the blocks whose per-cell glow is only how they look (the sound block of the other side); null
        /// clears it. Such a cell is never indexed as a light source, whatever its glow channel says. Set it before a
        /// world's chunks are stored, like <see cref="SetCellLightResolver"/>.</summary>
        public void SetGlowLookBlocks(IEnumerable<ushort>? ids) => _glowLookIds = IdFlags(ids);

        // #4011: the natural terrain whose change digs a cell (DugCells.Counts) — the live twin of the server's rule.
        private bool[]? _dugTerrainIds;

        /// <summary>Registers the blocks whose natural cell becomes a dug cell on its first change (<see cref="DugCells.Counts"/>;
        /// <see cref="DugCells.CountingIds"/> lists them); null clears it, and then no live change digs a cell.</summary>
        public void SetDugTerrainBlocks(IEnumerable<ushort>? ids) => _dugTerrainIds = IdFlags(ids);

        /// <summary>The light a bred plant casts as 0xRRGGBB (0 = none): its colour, dimmed to the share its glow level
        /// casts (<see cref="FloraForm.LightOf"/>) — a dim colour is a short reach in the mesher's flood fill. A plant
        /// without a colour of its own glows white. Shared with the mesher's own light scan (ships, stations).</summary>
        public static int FormLight(int tint, int packedForm)
        {
            float share = FloraForm.IsForm(packedForm) ? FloraForm.LightOf(FloraForm.Glow(packedForm)) : 0f;
            if (share <= 0f)
            {
                return 0;
            }

            int rgb = (tint & 0xFFFFFF) != 0 ? tint : 0xFFFFFF;
            return FloraTints.ToRgb24((((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f), share);
        }

        /// <summary>A lookup table "is this block id in the set" (null for an empty or missing set).</summary>
        private static bool[]? IdFlags(IEnumerable<ushort>? ids)
        {
            if (ids == null)
            {
                return null;
            }

            int size = 0;
            foreach (ushort id in ids)
            {
                size = System.Math.Max(size, id + 1);
            }

            var flags = new bool[size];
            foreach (ushort id in ids)
            {
                flags[id] = true;
            }

            return size > 0 ? flags : null;
        }

        /// <summary>Whether a block id is in an <see cref="IdFlags"/> table (false for a missing table).</summary>
        private static bool IdFlagged(bool[]? flags, ushort id) => flags != null && id < flags.Length && flags[id];

        /// <summary>The inherent light colour of a block at a canonical cell (0 = no light source): for a registered
        /// plant the per-cell resolver's, else (or when that says 0) the block's own colour. #2858: the resolver asks
        /// first, because a classic glower declares a fixed light colour of its own and is registered precisely so it
        /// casts this world's colour of its species instead.</summary>
        private int InherentLightAt(ushort id, Vector3i pos)
        {
            if (_cellLightIds is { } flags && id < flags.Length && flags[id] && _cellLightColor != null)
            {
                int cell = _cellLightColor(id, pos);
                if (cell != 0)
                {
                    return cell;
                }
            }

            return _blockLightColor != null ? _blockLightColor(id) : 0;
        }

        /// <summary>The light a cell casts (0 = none). Colour priority (#1126): an explicit glow always wins; otherwise
        /// a block that IS a light source (base colour non-zero) casts its DYE colour when dyed — a red-dyed lamp
        /// floods red — and its natural colour when plain. A dye on a non-source block never turns it into a lamp.
        /// A bred plant (#2209) is the exception: its glow channel is its form, read by <see cref="FormLight"/>.</summary>
        private int CellLight(ushort block, Vector3i pos, int tint, int glow)
        {
            if (_formIds is { } forms && block < forms.Length && forms[block])
            {
                return FormLight(tint, glow);
            }

            if (_glowLookIds is { } looks && block < looks.Length && looks[block])
            {
                return 0; // #3906: a sound block glows as a look only — it lights nothing
            }

            int baseRgb = block != BlockId.AirValue ? InherentLightAt(block, pos) : 0;
            // The base value is a PACKED source (#2407: colour + reach + surface-only); a dye keeps the reach.
            return glow != 0 ? glow : (baseRgb != 0 && tint != 0 ? BlockLight.Recolor(baseRgb, tint) : baseRgb);
        }

        /// <summary>The player's switch for the natural emitters' light (#2407, settings): off = only the full-reach
        /// fixtures are indexed. Read when a chunk is stored, so a change shows as chunks stream in.</summary>
        public static bool NaturalEmittersLight { get; set; } = true;

        /// <summary>Diagnostics (#2405): how many light sources the index holds in total, and how many of them are
        /// short-reach natural emitters — recounted whenever a chunk is stored.</summary>
        public int LightSourceCount { get; private set; }

        /// <summary>Diagnostics (#2405): the natural-emitter share of <see cref="LightSourceCount"/>.</summary>
        public int NaturalLightSourceCount { get; private set; }

        private void RecountLightSources()
        {
            int total = 0, natural = 0;
            foreach (var bucket in _lightSources.Values)
            {
                total += bucket.Count;
                foreach (int packed in bucket.Values)
                {
                    if (BlockLight.RadiusFrom(packed) < BlockLight.DefaultRadius)
                    {
                        natural++;
                    }
                }
            }

            LightSourceCount = total;
            NaturalLightSourceCount = natural;
        }

        /// <summary>#2407: a surface-only source (lava) lights only from a cell with an air neighbour — a lake lights at
        /// its shores and its top, not from its depth. A neighbour in a chunk not loaded yet counts as air.</summary>
        private bool CastsLight(int packed, Vector3i pos)
        {
            if (!NaturalEmittersLight && BlockLight.RadiusFrom(packed) < BlockLight.DefaultRadius)
            {
                return false; // a short-reach source is a natural emitter; the switch turns those off
            }

            if (!BlockLight.SurfaceOnlyFrom(packed))
            {
                return true;
            }

            return GetBlock(pos.X + 1, pos.Y, pos.Z).IsAir || GetBlock(pos.X - 1, pos.Y, pos.Z).IsAir
                || GetBlock(pos.X, pos.Y + 1, pos.Z).IsAir || GetBlock(pos.X, pos.Y - 1, pos.Z).IsAir
                || GetBlock(pos.X, pos.Y, pos.Z + 1).IsAir || GetBlock(pos.X, pos.Y, pos.Z - 1).IsAir;
        }

        // Round worlds: chunks are cached by canonical chunk coordinate (a chunk a lap away — east OR
        // north — is the same chunk), and block lookups canonicalize X AND Z so an unbounded player
        // coordinate still resolves after laps in any direction.
        public void StoreChunk(ChunkCoord coord, ushort[] blocks, int[]? modIndex = null, int[]? modTint = null, int[]? modGlow = null,
            int[]? shapeIndex = null, int[]? shapeData = null, ushort[]? editRuns = null, ushort[]? dugRuns = null)
        {
            coord = WorldConstants.CanonicalChunk(coord, _circumference);
            var chunk = ChunkData.FromRaw(coord, blocks);

            // Restore the dyed/glowing cells that came with the chunk (sparse parallel arrays).
            if (modIndex != null)
            {
                for (int i = 0; i < modIndex.Length; i++)
                {
                    int t = modTint != null && i < modTint.Length ? modTint[i] : 0;
                    int g = modGlow != null && i < modGlow.Length ? modGlow[i] : 0;
                    chunk.SetModifierLocal(modIndex[i], t, g);
                }
            }

            // Restore the shaped (non-cube) cells that came with the chunk (its own sparse parallel array).
            if (shapeIndex != null)
            {
                for (int i = 0; i < shapeIndex.Length; i++)
                {
                    int s = shapeData != null && i < shapeData.Length ? shapeData[i] : 0;
                    chunk.SetShapeLocal(shapeIndex[i], s);
                }
            }

            chunk.MarkEditedRuns(editRuns); // #3118: the built cells — the ground details stay off them
            chunk.MarkDugRuns(dugRuns); // #4011: the carved-out cells — the terrain forms stay off the rock around them

            _chunks[coord] = chunk;
            ScanChunkLightSources(coord, chunk);
            ScanChunkMarkers(coord, chunk); // #3275: geyser vents and other marker blocks
        }

        /// <summary>Drops all cached chunks (used when travelling to another world).</summary>
        public void Clear()
        {
            _chunks.Clear();
            _lightSources.Clear();
            ClearMarkers();
        }

        /// <summary>Drops a single chunk the client has travelled well out of view of, so the client-side chunk
        /// cache (and its light-source index) stays bounded over a long exploration instead of growing for the
        /// whole distance travelled. The server's far-chunk sweep forgets the same chunk, so it re-streams fresh
        /// if the player returns. Returns whether a chunk was actually removed.</summary>
        public bool RemoveChunk(ChunkCoord coord)
        {
            coord = WorldConstants.CanonicalChunk(coord, _circumference);
            if (!_chunks.Remove(coord))
            {
                return false;
            }

            // Clear this chunk's glow-block light sources too: one bucket remove (#1515).
            _lightSources.Remove(coord);
            RemoveChunkMarkers(coord);
            return true;
        }

        /// <summary>#3579: copies the (canonical) coordinates of every stored chunk into <paramref name="into"/>, cleared first —
        /// the client's unload sweep walks them without allocating, including the chunks that never got a GameObject.</summary>
        public void CollectChunkCoords(List<ChunkCoord> into)
        {
            into.Clear();
            foreach (var coord in _chunks.Keys)
            {
                into.Add(coord);
            }
        }

        public bool TryGetChunk(ChunkCoord coord, out ChunkData chunk)
            => _chunks.TryGetValue(WorldConstants.CanonicalChunk(coord, _circumference), out chunk);

        public BlockId GetBlock(int wx, int wy, int wz)
        {
            TryGetBlock(wx, wy, wz, out var block);
            return block;
        }

        /// <summary>Like <see cref="GetBlock"/> but reports whether the cell's chunk has actually been
        /// streamed: false = unknown (chunk not loaded), with <paramref name="block"/> = air. For callers
        /// that must not mistake not-yet-streamed terrain for open space (the prologue stage scan).</summary>
        public bool TryGetBlock(int wx, int wy, int wz, out BlockId block)
        {
            var pos = WorldConstants.CanonicalBlock(new Vector3i(wx, wy, wz), _circumference);
            var coord = WorldConstants.WorldToChunk(pos);
            if (!_chunks.TryGetValue(coord, out var chunk))
            {
                block = BlockId.Air;
                return false;
            }

            var local = WorldConstants.WorldToLocal(pos);
            block = chunk.Get(local.X, local.Y, local.Z);
            return true;
        }

        /// <summary>The packed shape descriptor (non-cube building form + orientation; 0 = plain cube) at a
        /// world cell — handed to the mesher so a cube next to a shaped neighbour still draws the face between
        /// them, across chunk seams. Unknown/unloaded cells are treated as plain cubes (0).</summary>
        public int GetShape(int wx, int wy, int wz)
        {
            var pos = WorldConstants.CanonicalBlock(new Vector3i(wx, wy, wz), _circumference);
            var coord = WorldConstants.WorldToChunk(pos);
            if (!_chunks.TryGetValue(coord, out var chunk))
            {
                return 0;
            }

            var local = WorldConstants.WorldToLocal(pos);
            return chunk.GetShape(local.X, local.Y, local.Z);
        }

        /// <summary>The glow colour (0xRRGGBB, 0 = none) stored for a world cell — its per-voxel glow modifier. #3908: a
        /// sound block's glow is its tone (<c>OtherSideRules.ToneOfGlow</c>), read when the player walks on it. Unknown or
        /// unloaded cells have none.</summary>
        public int GetGlow(int wx, int wy, int wz)
        {
            var pos = WorldConstants.CanonicalBlock(new Vector3i(wx, wy, wz), _circumference);
            if (!_chunks.TryGetValue(WorldConstants.WorldToChunk(pos), out var chunk))
            {
                return 0;
            }

            var local = WorldConstants.WorldToLocal(pos);
            return chunk.GetModifier(local.X, local.Y, local.Z).Glow;
        }

        /// <summary>The colour modifier stored for a world cell: its dye (0xRRGGBB, 0 = none) and its glow colour. #4521:
        /// the flame of a dyed torch or lantern burns in the cell's colour. Unknown or unloaded cells have none.</summary>
        public (int Tint, int Glow) GetModifier(int wx, int wy, int wz)
        {
            var pos = WorldConstants.CanonicalBlock(new Vector3i(wx, wy, wz), _circumference);
            if (!_chunks.TryGetValue(WorldConstants.WorldToChunk(pos), out var chunk))
            {
                return (0, 0);
            }

            var local = WorldConstants.WorldToLocal(pos);
            return chunk.GetModifier(local.X, local.Y, local.Z);
        }

        /// <summary>Applies a single authoritative block change (no colour modifier) from the server.</summary>
        public bool ApplyBlockChange(int wx, int wy, int wz, ushort block, out ChunkCoord affected)
            => ApplyBlockChange(wx, wy, wz, block, 0, 0, 0, out affected);

        /// <summary>Applies a single authoritative block change with a colour modifier but no shape (back-compat).</summary>
        public bool ApplyBlockChange(int wx, int wy, int wz, ushort block, int tint, int glow, out ChunkCoord affected)
            => ApplyBlockChange(wx, wy, wz, block, tint, glow, 0, out affected);

        /// <summary>Applies a single authoritative block change, carrying the placed cell's colour modifier
        /// (dyed surface tint / glow light colour; 0 = none) and its shape descriptor (0 = plain cube), and
        /// keeps the light-source registry in sync.</summary>
        public bool ApplyBlockChange(int wx, int wy, int wz, ushort block, int tint, int glow, int shape, out ChunkCoord affected)
        {
            var pos = WorldConstants.CanonicalBlock(new Vector3i(wx, wy, wz), _circumference);
            affected = WorldConstants.WorldToChunk(pos);
            if (!_chunks.TryGetValue(affected, out var chunk))
            {
                return false;
            }

            var local = WorldConstants.WorldToLocal(pos);
            int index = WorldConstants.LocalIndex(local.X, local.Y, local.Z);
            ushort previous = chunk.Get(local.X, local.Y, local.Z).Value;
            bool digs = !chunk.IsEditedLocal(index) && IdFlagged(_dugTerrainIds, previous);
            chunk.Set(local.X, local.Y, local.Z, new BlockId(block)); // clears any old modifier/shape when set to air
            chunk.SetModifier(local.X, local.Y, local.Z, tint, glow);
            chunk.SetShape(local.X, local.Y, local.Z, shape);
            chunk.MarkEditedLocal(index); // #3118: every server change is a delta (air stays unmarked)
            if (digs)
            {
                chunk.MarkDugLocal(index); // #4011: no natural rock any more (DugCells.DigsLive, as the server marks it)
            }

            int rgb = CellLight(block, pos, tint, glow);
            IndexLightSource(affected, pos, rgb != 0 && CastsLight(rgb, pos) ? rgb : 0);
            IndexMarker(affected, pos, block);

            // #2407: a surface-only emitter beside the changed cell may just have gained or lost its air neighbour —
            // mining the rock off a lava face lights the face, bricking a crystal in puts it out.
            ReindexSurfaceNeighbours(pos);
            return true;
        }

        /// <summary>Adds (<paramref name="rgb"/> ≠ 0) or removes a cell's entry in its chunk's light bucket.</summary>
        private void IndexLightSource(ChunkCoord coord, Vector3i pos, int rgb)
        {
            if (rgb != 0)
            {
                if (!_lightSources.TryGetValue(coord, out var bucket))
                {
                    bucket = new Dictionary<Vector3i, int>();
                    _lightSources[coord] = bucket;
                }

                bucket[pos] = rgb;
            }
            else if (_lightSources.TryGetValue(coord, out var bucket) && bucket.Remove(pos) && bucket.Count == 0)
            {
                _lightSources.Remove(coord);
            }
        }

        private static readonly (int X, int Y, int Z)[] Faces6 = { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) };

        /// <summary>Re-evaluates the six neighbours of a changed cell that are surface-only emitters (#2407).</summary>
        private void ReindexSurfaceNeighbours(Vector3i changed)
        {
            foreach (var f in Faces6)
            {
                var pos = WorldConstants.CanonicalBlock(new Vector3i(changed.X + f.X, changed.Y + f.Y, changed.Z + f.Z), _circumference);
                var coord = WorldConstants.WorldToChunk(pos);
                if (!_chunks.TryGetValue(coord, out var chunk))
                {
                    continue;
                }

                var local = WorldConstants.WorldToLocal(pos);
                var id = chunk.Get(local.X, local.Y, local.Z);
                if (id.IsAir)
                {
                    continue;
                }

                var (tint, glow) = chunk.GetModifier(local.X, local.Y, local.Z);
                int rgb = CellLight(id.Value, pos, tint, glow);
                if (rgb == 0 || !BlockLight.SurfaceOnlyFrom(rgb))
                {
                    continue; // not an emitter, or one that lights from any cell — nothing to re-decide
                }

                IndexLightSource(coord, pos, CastsLight(rgb, pos) ? rgb : 0);
            }
        }

        /// <summary>Light sources within <paramref name="radius"/> blocks of a chunk's box — handed to the
        /// mesher so a placed lamp's colour floods across chunk seams, not just its own chunk.
        /// Round worlds (#428): the sources are stored canonically, but the distance is measured the short way
        /// round BOTH wrap seams and every hit is re-expressed in the chunk's own (un-wrapped) frame — so a
        /// lamp at X = circumference − 2 reaches the chunk at X = 0 as X = −2, and the mesher's flood fill
        /// (which keys cells in that raw frame and canonicalizes block lookups) carries light across the seam
        /// like skylight and AO already do.</summary>
        public List<(Vector3i Pos, int Rgb)> LightSourcesNear(ChunkCoord coord, int radius)
        {
            var result = new List<(Vector3i, int)>();
            LightSourcesNear(coord, radius, result);
            return result;
        }

        /// <summary>Same as <see cref="LightSourcesNear(ChunkCoord, int)"/>, appending into a caller-owned list
        /// (#1550: the mesher dispatch reuses one list per pooled job).</summary>
        public void LightSourcesNear(ChunkCoord coord, int radius, List<(Vector3i Pos, int Rgb)> result)
        {
            if (_lightSources.Count == 0)
            {
                return;
            }

            coord = WorldConstants.CanonicalChunk(coord, _circumference);
            var origin = WorldConstants.ChunkOrigin(coord);
            int nsz = WorldConstants.ChunkSize;
            int lo = -radius, hi = nsz + radius;

            // #1515: only the chunks that can hold a source within `radius` blocks of this chunk's box are
            // visited (the 3×3×3 neighbourhood for the mesher's radius) — the per-source distance test below is
            // unchanged, so the result set is exactly what the world-wide scan produced.
            int span = (radius + nsz - 1) / nsz;
            for (int cx = -span; cx <= span; cx++)
                for (int cy = -span; cy <= span; cy++)
                    for (int cz = -span; cz <= span; cz++)
                    {
                        var neighbour = WorldConstants.CanonicalChunk(new ChunkCoord(coord.X + cx, coord.Y + cy, coord.Z + cz), _circumference);
                        if (!_lightSources.TryGetValue(neighbour, out var bucket))
                        {
                            continue;
                        }

                        foreach (var kv in bucket)
                        {
                            var p = kv.Key;
                            int dy = p.Y - origin.Y;
                            if (dy < lo || dy > hi)
                            {
                                continue;
                            }

                            int dx = WorldConstants.WrapDeltaX(p.X - origin.X, _circumference);
                            int dz = WorldConstants.WrapDeltaZ(p.Z - origin.Z, _circumference);
                            if (dx < lo || dx > hi || dz < lo || dz > hi)
                            {
                                continue;
                            }

                            result.Add((new Vector3i(origin.X + dx, p.Y, origin.Z + dz), kv.Value));
                        }
                    }

        }

        /// <summary>#2951: the indexed light source at a cell — its packed value (colour + reach), 0 when the cell casts
        /// none. Read before and after an edit to tell a lamp placed, mined or recoloured from any other change.</summary>
        public int LightSourceAt(int wx, int wy, int wz)
        {
            var pos = WorldConstants.CanonicalBlock(new Vector3i(wx, wy, wz), _circumference);
            return _lightSources.TryGetValue(WorldConstants.WorldToChunk(pos), out var bucket) && bucket.TryGetValue(pos, out int rgb)
                ? rgb
                : 0;
        }

        /// <summary>
        /// #2951: how many more face steps light can travel on from the cell (wx, wy, wz): for each indexed source its
        /// reach − 1 (the mesher's flood loses one level per step and is dark after that) minus its Manhattan steps to the
        /// cell, the largest of them; −1 when no light gets there. A change of that cell — a lamp placed or mined on it, a
        /// wall set into the light, a block mined out of its way — can only alter the light of cells that many steps
        /// around it (<see cref="LightReach.ChunksTouched"/>). Measured the short way round both wrap seams.
        /// <paramref name="beyond"/> = how many cells a lamp's light goes on behind a window (the mesher's WindowReach, 0 where
        /// windows give none); only lights of the full reach have it.
        /// </summary>
        public int LightReachThrough(int wx, int wy, int wz, int beyond = 0)
        {
            if (_lightSources.Count == 0)
            {
                return -1;
            }

            var pos = WorldConstants.CanonicalBlock(new Vector3i(wx, wy, wz), _circumference);
            var coord = WorldConstants.WorldToChunk(pos);
            int best = -1;

            // A reach is at most BlockLight.DefaultRadius (9) plus the few cells behind a window < ChunkSize, so the 3×3×3 chunks around hold every
            // source whose light can get here (a tiny world may visit one chunk twice — harmless for a maximum).
            for (int cx = -1; cx <= 1; cx++)
                for (int cy = -1; cy <= 1; cy++)
                    for (int cz = -1; cz <= 1; cz++)
                    {
                        var neighbour = WorldConstants.CanonicalChunk(new ChunkCoord(coord.X + cx, coord.Y + cy, coord.Z + cz), _circumference);
                        if (!_lightSources.TryGetValue(neighbour, out var bucket))
                        {
                            continue;
                        }

                        foreach (var kv in bucket)
                        {
                            int steps = System.Math.Abs(WorldConstants.WrapDeltaX(kv.Key.X - pos.X, _circumference))
                                + System.Math.Abs(kv.Key.Y - pos.Y)
                                + System.Math.Abs(WorldConstants.WrapDeltaZ(kv.Key.Z - pos.Z, _circumference));
                            best = System.Math.Max(best, ReachOf(kv.Value, beyond) - 1 - steps);
                        }
                    }

            return best;
        }

        /// <summary>#2951: every chunk the light sources stored in <paramref name="coord"/> can reach — a freshly stored
        /// chunk's lamps relight its edge and corner neighbours too, not only the six it shares a face with. <paramref name="beyond"/> as
        /// for <see cref="LightReachThrough"/>.</summary>
        public void ChunksLitFrom(ChunkCoord coord, ICollection<ChunkCoord> into, int beyond = 0)
        {
            if (!_lightSources.TryGetValue(WorldConstants.CanonicalChunk(coord, _circumference), out var bucket))
            {
                return;
            }

            foreach (var kv in bucket)
            {
                LightReach.ChunksTouched(kv.Key.X, kv.Key.Y, kv.Key.Z, ReachOf(kv.Value, beyond) - 1, _circumference, into);
            }
        }

        private static int ReachOf(int packed, int beyond)
        {
            int reach = BlockLight.RadiusFrom(packed);
            return reach >= BlockLight.DefaultRadius ? reach + beyond : reach;
        }

        /// <summary>Re-indexes a chunk's light sources (placed glow blocks + dedicated light blocks) into the
        /// chunk's own bucket — built fresh per store, so no per-cell removes for the (usual) all-dark chunk.</summary>
        private void ScanChunkLightSources(ChunkCoord coord, ChunkData chunk)
        {
            var origin = WorldConstants.ChunkOrigin(coord);
            int nsz = WorldConstants.ChunkSize;
            Dictionary<Vector3i, int>? bucket = null;
            for (int x = 0; x < nsz; x++)
                for (int y = 0; y < nsz; y++)
                    for (int z = 0; z < nsz; z++)
                    {
                        var id = chunk.Get(x, y, z);
                        if (id.IsAir)
                        {
                            continue;
                        }

                        // Same rule as ApplyBlockChange (CellLight): glow > dye-on-a-light-source > natural.
                        var (tint, glow) = chunk.GetModifier(x, y, z);
                        var pos = new Vector3i(origin.X + x, origin.Y + y, origin.Z + z);
                        int rgb = CellLight(id.Value, pos, tint, glow);
                        if (rgb != 0 && CastsLight(rgb, pos))
                        {
                            bucket ??= new Dictionary<Vector3i, int>();
                            bucket[pos] = rgb;
                        }
                    }

            if (bucket != null)
            {
                _lightSources[coord] = bucket;
            }
            else
            {
                _lightSources.Remove(coord);
            }

            RecountLightSources();
        }
    }
}
