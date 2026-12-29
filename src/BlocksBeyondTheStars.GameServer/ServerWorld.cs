// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The authoritative runtime world for the active planet. Chunks are generated on demand
/// from the seed and have persisted player edits applied on top; only edits are stored
/// (technical requirements §11). Loaded chunks are cached and unloaded when far from all
/// players. From terrain generation 39 a landmark's cells come from its structure overlay, applied under the edits
/// (ServerWorld.Overlays.cs).
/// </summary>
public sealed partial class ServerWorld
{
    private readonly GameContent _content;

    /// <summary>The server's generator — the galaxy-global settings (seed, world options, continents, terrain
    /// generation). This world never generates with it; it makes its own sibling from it (#2235).</summary>
    private readonly WorldGenerator _template;

    /// <summary>This world's OWN generator (#2235), configured once with this world's mode. One generator shared by all
    /// resident worlds was moved by every chunk another world generated inline, so a terrain query of the active world
    /// between that chunk and the next cursor switch read the other body — and every switch dropped the column memos.</summary>
    private WorldGenerator? _own;
    private readonly IWorldRepository _repo;
    private readonly Dictionary<ChunkCoord, ChunkData> _loaded = new();

    public PlanetType Planet { get; }
    public string PlanetKey { get; }

    /// <summary>
    /// The persistence key for this world's edits/landing-zones/containers. It is the celestial
    /// <b>body id</b> (e.g. "sys0-p1"), not the planet <i>type</i> — so two different bodies of the
    /// same type keep separate edits, and revisiting a planet restores what you left there.
    /// </summary>
    public string LocationId { get; }

    /// <summary>This world's walkable east–west circumference (longitude wrap + the noise circular domain).
    /// Varies by body size (asteroids small, planets large); the seam-free generation + chunk keys all use it.</summary>
    public int Circumference { get; }

    /// <summary>This world's planned landing pads for generation-time terrain levelling (ship-as-object).
    /// Filled by the server's deterministic pad planning right after the world becomes resident — BEFORE
    /// any pad-area chunk generates — and re-applied to the shared generator per chunk generation.</summary>
    public List<LandingPadFlatten> LandingPadFlats { get; } = new();

    /// <summary>Terrain generation 40 (#3569): the ground this world's stamped structures reserved — levelled and graded by
    /// the generator like the pads. Read back from the save in the landing-pad stage (before any chunk), grown while the
    /// first structures stage stamps, and applied with every mode change like <see cref="LandingPadFlats"/>.</summary>
    public List<SiteFlat> SiteFlats { get; } = new();

    /// <summary>Whether this body generates with airless-moon cratering (item 33). Stamped by the server
    /// at world-load so every chunk generation can fully re-configure the shared generator (#424 S13).</summary>
    public bool Cratered { get; set; }

    /// <summary>Frontier rare-vein multiplier for this body (#1122): 1.0 in the home/near systems, richer
    /// out in the frontier tier. Stamped by the server at world-load (like <see cref="Cratered"/>) so every
    /// chunk generation re-configures the shared generator with it.</summary>
    public double FrontierOreBoost { get; set; } = 1.0;

    public ServerWorld(GameContent content, WorldGenerator generator, IWorldRepository repo, PlanetType planet, string locationId, int circumference)
    {
        _content = content;
        _template = generator;
        _repo = repo;
        Planet = planet;
        PlanetKey = planet.Key;
        LocationId = string.IsNullOrEmpty(locationId) ? planet.Key : locationId;
        Circumference = circumference > 0 ? circumference : WorldConstants.Circumference;
    }

    public int LoadedChunkCount => _loaded.Count;

    /// <summary>Raised after every <see cref="SetBlock"/> with the canonical cell (#1367) — the hook for caches
    /// that key on the block grid (the walled-base fill invalidates the levels whose box the cell lies in).</summary>
    public event System.Action<Vector3i>? BlockSet;

    /// <summary>Raised after a <see cref="SetBlock"/> that carries a player <c>owner</c> (#1862) — a build, a dig, a
    /// dye — for the listeners that care WHO changed a cell, not only that it changed: the walled-base fill grows
    /// a base's box with what its players build, and must not grow it with fluid flow, fire or regrowth.</summary>
    public event System.Action<Vector3i>? PlayerBlockSet;

    /// <summary>Raised after a <see cref="SetBlock"/> that took a SHAPED block away (#1961): the cell held a
    /// non-cube form and now holds another block or another form. Carries what was there — the one thing
    /// <see cref="BlockSet"/> cannot tell. A form that spans several blocks listens here to fall as one piece,
    /// whoever removed the cell: the mining beam, fire, a fluid, falling sand, a bomb, a stamped structure.
    /// Repainting or re-dyeing a cell (same block, same form) does not raise it.</summary>
    public event System.Action<Vector3i, BlockId, int>? ShapedBlockReplaced;

    /// <summary>Whether a chunk is currently resident in the cache (canonicalized like the cache keys). For
    /// tests/diagnostics — e.g. asserting far-chunk eviction by <see cref="UnloadFarChunks"/>.</summary>
    public bool IsChunkLoaded(ChunkCoord coord) => _loaded.ContainsKey(WorldConstants.CanonicalChunk(coord, Circumference));

    /// <summary>The resident chunk at an already canonical chunk coordinate, or null when it is not loaded. Never loads or
    /// generates — the air fill (#2650) reads whole column runs out of one chunk and must not drag chunk generation.</summary>
    public ChunkData? LoadedChunkOrNull(ChunkCoord canonical) => _loaded.TryGetValue(canonical, out var chunk) ? chunk : null;

    public ChunkData GetOrLoadChunk(ChunkCoord coord)
    {
        // Longitude wraps: a chunk a whole lap away is the same chunk. Canonicalize X so the cache and
        // persistence stay coherent across the seam (terrain itself is generated seam-free, so generating
        // at the canonical coord yields the identical blocks).
        coord = WorldConstants.CanonicalChunk(coord, Circumference);
        if (_loaded.TryGetValue(coord, out var cached))
        {
            return cached;
        }

        // Re-apply this world's mode before generating (#424 S13): size, airless-moon cratering, pad flattening AND the
        // body identity (#478) together. With its own generator (#2235) nothing else moves it, so this is a comparison
        // unless the pads or the stamps changed since.
        ApplyGeneratorMode();
        return Store(coord, Generator.Generate(Planet, coord));
    }

    /// <summary>This world's own generator (#2235), in this world's mode: the one its chunks are generated with and the
    /// one the server's direct terrain queries use while its cursor points here. Re-made from the template when a
    /// galaxy-global setting changed after it was made (the chunk pool's rule, #1817).</summary>
    public WorldGenerator Generator
    {
        get
        {
            if (_own is null || !_own.SharesGlobalSettingsWith(_template))
            {
                _own = _template.CreateSibling();
                _own.SetWorldMode(Circumference, Cratered, LandingPadFlats, LocationId, FrontierOreBoost, SiteFlats);
            }

            return _own;
        }
    }

    /// <summary>Configures this world's generator with its mode: size, airless-moon cratering, pad flattening, the body
    /// identity and the frontier ore boost, all together. Before every chunk this world generates, after its pads or
    /// stamps change, and whenever the server points its cursor here. Applying the mode the generator already has is a
    /// comparison and nothing else (#1816).</summary>
    public void ApplyGeneratorMode()
        => Generator.SetWorldMode(Circumference, Cratered, LandingPadFlats, LocationId, FrontierOreBoost, SiteFlats);

    /// <summary>#1817: takes a chunk a worker generated for this world (with this world's mode) into the cache —
    /// persisted edits are applied here, on the tick thread, exactly as <see cref="GetOrLoadChunk"/> does. A chunk
    /// that got loaded inline in the meantime wins (generation is deterministic, the two are identical).</summary>
    public ChunkData AdoptGenerated(ChunkCoord coord, ChunkData generated)
    {
        coord = WorldConstants.CanonicalChunk(coord, Circumference);
        return _loaded.TryGetValue(coord, out var cached) ? cached : Store(coord, generated);
    }

    /// <summary>The blocks <see cref="PropShapes.StoredShape"/> heals, by numeric id, with the form each takes.</summary>
    private (ushort Block, int Shape)[]? _healedProps;

    /// <summary>The form a stored cell without one takes on load: 0 for all but a few props (#4572, #4721).</summary>
    private int HealedShape(ushort block)
    {
        _healedProps ??= PropShapes.HealedWhenStored
            .Select(key => ((_content.GetBlock(key)?.NumericId ?? BlockId.Air).Value, PropShapes.StoredShape(key, 0)))
            .Where(p => p.Item1 != BlockId.Air.Value)
            .ToArray();
        foreach (var (id, shape) in _healedProps)
        {
            if (id == block)
            {
                return shape;
            }
        }

        return 0;
    }

    private ChunkData Store(ChunkCoord coord, ChunkData chunk)
    {
        if (StructureOverlays.At(coord) is { } overlays)
        {
            // Generation 39: a landmark's cells (one overlay per placed landmark) under the edits — what players changed wins.
            foreach (var cells in overlays)
            {
                ApplyOverlayCells(chunk, cells, null);
            }
        }

        foreach (var edit in _repo.LoadChunkEdits(LocationId, coord))
        {
            int shape = edit.Shape == 0 ? HealedShape(edit.Block) : edit.Shape; // #4572
            var local = WorldConstants.WorldToLocal(edit.WorldPosition);
            var natural = chunk.Get(local.X, local.Y, local.Z);
            chunk.Set(local.X, local.Y, local.Z, new BlockId(edit.Block));
            if (DugCells.Counts(_content.BlockById(natural)))
            {
                chunk.MarkDugLocal(WorldConstants.LocalIndex(local.X, local.Y, local.Z)); // #4011/#4353: an edit on natural rock, whatever it holds
            }

            // Zeros are written too, as SetBlock does: the cell under the edit can carry a colour or a form of its own — an
            // overlay's stair or dyed stone, a tree fruit the generator hung in its colour (#2038) — and a plain block a
            // player put in its place must not inherit them. Zeros only clear a sparse entry: nothing more is kept.
            chunk.SetModifier(local.X, local.Y, local.Z, edit.Tint, edit.Glow); // dyed block / coloured light
            chunk.SetShape(local.X, local.Y, local.Z, shape); // non-cube building form (sphere/ramp/…)

            chunk.MarkEditedLocal(WorldConstants.LocalIndex(local.X, local.Y, local.Z)); // #3118: built, not natural (air is never marked)
        }

        _loaded[coord] = chunk;
        ChunkLoads++;
        return chunk;
    }

    /// <summary>#1824: how many chunks this world has loaded so far — a cheap "something new is resident" signal
    /// for systems that wait on terrain (parked fluid cells re-check when it moves).</summary>
    public long ChunkLoads { get; private set; }

    /// <summary>#1824: whether every chunk within <paramref name="reach"/> cells of <paramref name="world"/> is resident
    /// or may be loaded (<paramref name="mayLoad"/>, null = never). Only the chunks the reach box actually crosses are
    /// probed (a cell deep inside its chunk costs one lookup).</summary>
    public bool IsNeighbourhoodLoaded(Vector3i world, int reach, System.Func<ChunkCoord, bool>? mayLoad = null)
    {
        world = WorldConstants.CanonicalBlock(world, Circumference);
        var lo = WorldConstants.WorldToChunk(new Vector3i(world.X - reach, world.Y - reach, world.Z - reach));
        var hi = WorldConstants.WorldToChunk(new Vector3i(world.X + reach, world.Y + reach, world.Z + reach));
        for (int cx = lo.X; cx <= hi.X; cx++)
            for (int cy = lo.Y; cy <= hi.Y; cy++)
                for (int cz = lo.Z; cz <= hi.Z; cz++)
                {
                    var coord = WorldConstants.CanonicalChunk(new ChunkCoord(cx, cy, cz), Circumference);
                    if (!_loaded.ContainsKey(coord) && (mayLoad is null || !mayLoad(coord)))
                    {
                        return false;
                    }
                }

        return true;
    }

    public BlockId GetBlock(Vector3i world)
    {
        world = WorldConstants.CanonicalBlock(world, Circumference); // longitude wraps
        var chunk = GetOrLoadChunk(WorldConstants.WorldToChunk(world));
        var local = WorldConstants.WorldToLocal(world);
        return chunk.Get(local.X, local.Y, local.Z);
    }

    /// <summary>Like <see cref="GetBlock"/> but never loads or generates: cells in unloaded chunks read as
    /// air. For opportunistic periodic scans (e.g. the heal-tank regen field) that must not drag chunks
    /// into the cache — a placed device sits in a chunk its nearby player keeps resident, or, far from every player
    /// on the body, in a chunk the server anchors (Crystal Net cells and base builds, #3211, up to the host cap).</summary>
    public BlockId GetBlockIfLoaded(Vector3i world)
    {
        world = WorldConstants.CanonicalBlock(world, Circumference); // longitude wraps
        if (!_loaded.TryGetValue(WorldConstants.WorldToChunk(world), out var chunk))
        {
            return BlockId.Air;
        }

        var local = WorldConstants.WorldToLocal(world);
        return chunk.Get(local.X, local.Y, local.Z);
    }

    /// <summary>Sets a block (with an optional per-voxel colour modifier + shape descriptor), persists the
    /// edit, and returns the previous block id. <paramref name="tint"/>/<paramref name="glow"/> are 0xRRGGBB
    /// (0 = none); <paramref name="shape"/> is the packed non-cube shape descriptor (0 = plain cube).
    /// <paramref name="owner"/> is the player who caused the change, recorded as the cell's last editor
    /// (issue #490); leave it empty for server-internal writes — worldgen stamps, fluid flow, fire spread,
    /// flora regrowth — which must not claim authorship of a cell a player built.</summary>
    public BlockId SetBlock(Vector3i world, BlockId block, int tint = 0, int glow = 0, int shape = 0, string owner = "")
    {
        world = WorldConstants.CanonicalBlock(world, Circumference); // longitude wraps: store/cache the canonical column
        var chunk = GetOrLoadChunk(WorldConstants.WorldToChunk(world));
        var local = WorldConstants.WorldToLocal(world);
        var previous = chunk.Get(local.X, local.Y, local.Z);
        var previousModifier = chunk.GetModifier(local.X, local.Y, local.Z);
        int previousShape = chunk.GetShape(local.X, local.Y, local.Z);
        int index = WorldConstants.LocalIndex(local.X, local.Y, local.Z);
        bool digs = DugCells.DigsLive(_content.BlockById(previous), chunk.IsEditedLocal(index)); // #4011

        // #1990: a cell that already holds exactly this block needs no delta row. Settlements and stations
        // re-stamp their whole structure on every server start — a 256×256 city wrote 405 332 identical rows
        // per load — and the only thing that made the write necessary was that nobody compared first. A
        // player's build (owner set) always writes, so ownership and its timestamp stay authoritative, and a
        // cell that happens to match the terrain the seed generates needs no row either: the generator
        // produces it again, byte for byte, on the next load.
        bool unchanged = previous.Value == block.Value
                         && previousModifier.Tint == tint
                         && previousModifier.Glow == glow
                         && previousShape == shape;

        chunk.Set(local.X, local.Y, local.Z, block); // clears any old modifier/shape when set to air
        chunk.SetModifier(local.X, local.Y, local.Z, tint, glow);
        chunk.SetShape(local.X, local.Y, local.Z, shape);
        if (!unchanged || !string.IsNullOrEmpty(owner))
        {
            _repo.SetBlock(LocationId, world, block.Value, tint, glow, shape, owner);
            chunk.MarkEditedLocal(index); // #3118: the delta row makes it built
            if (digs)
            {
                chunk.MarkDugLocal(index); // #4011: no natural rock any more — the forms around it stay off (ClientWorld marks the same)
            }
        }

        BlockSet?.Invoke(world);
        if (!string.IsNullOrEmpty(owner))
        {
            PlayerBlockSet?.Invoke(world);
        }

        if (previousShape != 0
            && (previous.Value != block.Value || ShapeCode.WithoutDesign(previousShape) != ShapeCode.WithoutDesign(shape)))
        {
            ShapedBlockReplaced?.Invoke(world, previous, previousShape);
        }

        return previous;
    }

    /// <summary>#4351: clears a block that only the store holds — its chunk is not resident — without loading or generating
    /// anything: the next load applies the air like any other edit. False when the chunk is resident (use
    /// <see cref="SetBlock"/>) or when the stored block is not <paramref name="expected"/> any more. No subscriber hears of
    /// it; they all work on resident chunks.</summary>
    public bool ClearStoredBlock(Vector3i world, BlockId expected)
    {
        world = WorldConstants.CanonicalBlock(world, Circumference);
        var coord = WorldConstants.WorldToChunk(world);
        if (IsChunkLoaded(coord))
        {
            return false;
        }

        foreach (var edit in _repo.LoadChunkEdits(LocationId, coord))
        {
            if (edit.WorldPosition == world && edit.Block == expected.Value)
            {
                _repo.SetBlock(LocationId, world, BlockId.AirValue);
                return true;
            }
        }

        return false;
    }

    /// <summary>The colour modifier (Tint/Glow as 0xRRGGBB, 0 = none) stamped on a placed cell.</summary>
    public (int Tint, int Glow) GetModifier(Vector3i world)
    {
        world = WorldConstants.CanonicalBlock(world, Circumference);
        var chunk = GetOrLoadChunk(WorldConstants.WorldToChunk(world));
        var local = WorldConstants.WorldToLocal(world);
        return chunk.GetModifier(local.X, local.Y, local.Z);
    }

    /// <summary>The packed shape descriptor (non-cube building form + orientation; 0 = plain cube) on a cell.</summary>
    public int GetShape(Vector3i world)
    {
        world = WorldConstants.CanonicalBlock(world, Circumference);
        var chunk = GetOrLoadChunk(WorldConstants.WorldToChunk(world));
        var local = WorldConstants.WorldToLocal(world);
        return chunk.GetShape(local.X, local.Y, local.Z);
    }

    /// <summary>Whether a cell still holds the block the generator put there — nobody built, stamped or changed it (#3118). Never
    /// loads or generates: false for a cell in an unloaded chunk.</summary>
    public bool IsNaturalIfLoaded(Vector3i world)
    {
        world = WorldConstants.CanonicalBlock(world, Circumference);
        if (!_loaded.TryGetValue(WorldConstants.WorldToChunk(world), out var chunk))
        {
            return false;
        }

        var local = WorldConstants.WorldToLocal(world);
        return !chunk.IsEditedLocal(WorldConstants.LocalIndex(local.X, local.Y, local.Z));
    }

    /// <summary>Like <see cref="GetShape"/> but never loads or generates: a cell in an unloaded chunk reads as a plain
    /// cube (0), matching <see cref="GetBlockIfLoaded"/> reading it as air. For the per-tick NPC movement (#1895).</summary>
    public int GetShapeIfLoaded(Vector3i world)
    {
        world = WorldConstants.CanonicalBlock(world, Circumference);
        if (!_loaded.TryGetValue(WorldConstants.WorldToChunk(world), out var chunk))
        {
            return 0;
        }

        var local = WorldConstants.WorldToLocal(world);
        return chunk.GetShape(local.X, local.Y, local.Z);
    }

    public BlockDefinition? Definition(BlockId id) => _content.BlockById(id);

    /// <summary>Drops cached chunks intersecting an axis-aligned box (inclusive) so they regenerate on next
    /// access — used after deleting persisted block edits in that volume (legacy ship-stamp cleanup).</summary>
    public void ForgetChunksIn(Vector3i min, Vector3i max)
    {
        var minC = WorldConstants.WorldToChunk(min);
        var maxC = WorldConstants.WorldToChunk(max);
        var toRemove = new List<ChunkCoord>();
        foreach (var coord in _loaded.Keys)
        {
            // Compare on the canonical X of the box corners (the cache keys are canonical already).
            if (coord.Y < minC.Y || coord.Y > maxC.Y || coord.Z < minC.Z || coord.Z > maxC.Z)
            {
                continue;
            }

            for (int cx = minC.X; cx <= maxC.X; cx++)
            {
                if (WorldConstants.CanonicalChunkX(cx, Circumference) == coord.X)
                {
                    toRemove.Add(coord);
                    break;
                }
            }
        }

        foreach (var coord in toRemove)
        {
            _loaded.Remove(coord);
        }
    }

    /// <summary>Unloads cached chunks that are not within <paramref name="keepRadius"/> of any anchor and returns
    /// the coords that were dropped — the caller also clears them from each player's sent-set so they re-stream
    /// (fresh) if the player returns.</summary>
    public IReadOnlyList<ChunkCoord> UnloadFarChunks(IReadOnlyCollection<ChunkCoord> anchors, int keepRadius)
        => UnloadFarChunks(anchors, keepRadius, null);

    /// <summary>Like <see cref="UnloadFarChunks(IReadOnlyCollection{ChunkCoord}, int)"/>, but a chunk in
    /// <paramref name="pinned"/> (canonical coords — the server's anchored Crystal Net and base chunks, #3211) stays
    /// resident however far it is from every anchor.</summary>
    public IReadOnlyList<ChunkCoord> UnloadFarChunks(IReadOnlyCollection<ChunkCoord> anchors, int keepRadius, ISet<ChunkCoord>? pinned)
    {
        var viewers = new List<ChunkViewer>(anchors.Count);
        foreach (var anchor in anchors)
        {
            viewers.Add(new ChunkViewer(anchor, keepRadius - ChunkKeepRules.KeepMargin));
        }

        return UnloadFarChunks(viewers, pinned);
    }

    /// <summary>Unloads every cached chunk that <see cref="ChunkKeepRules"/> keeps for none of the <paramref name="viewers"/> (#4791:
    /// somebody in the air keeps the ground below, however high) and that is not <paramref name="pinned"/>.</summary>
    public IReadOnlyList<ChunkCoord> UnloadFarChunks(IReadOnlyCollection<ChunkViewer> viewers, ISet<ChunkCoord>? pinned)
    {
        if (viewers.Count == 0)
        {
            return System.Array.Empty<ChunkCoord>();
        }

        // #1502: the cache keys are canonical (X in [0, ChunksAround), Z in the latitude band) while a raw player
        // anchor may sit anywhere, and the world is a torus — the rule measures the short way round BOTH seams. The old
        // unwrapped DistanceSquared read every chunk across a seam as a world away, so a player standing on the
        // spawn pad (x = 0 on every world) had half their view evicted, regenerated and re-streamed on EVERY sweep
        // (228 chunks per 10 s at view distance 4, 603 at 8 — 21–42 % of the tick thread while standing still).
        var toRemove = new List<ChunkCoord>();
        foreach (var coord in _loaded.Keys)
        {
            bool near = pinned is not null && pinned.Contains(coord);
            foreach (var viewer in viewers)
            {
                if (near || ChunkKeepRules.KeepsInMemory(coord, viewer, Circumference))
                {
                    near = true;
                    break;
                }
            }

            if (!near)
            {
                toRemove.Add(coord);
            }
        }

        foreach (var coord in toRemove)
        {
            _loaded.Remove(coord);
        }

        return toRemove;
    }
}
