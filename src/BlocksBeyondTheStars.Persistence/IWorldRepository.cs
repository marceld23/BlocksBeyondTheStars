// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>A persisted world container (storage crate, salvage capsule, ...).</summary>
public sealed class StoredContainer
{
    public string Id { get; set; } = string.Empty;
    public string Planet { get; set; } = string.Empty;
    public string Kind { get; set; } = "container";
    public Vector3i Position { get; set; }
    public List<ItemStack> Items { get; set; } = new();

    /// <summary>Base item keys allowed into this container on a stash (#1032). Empty = everything allowed
    /// (the pre-filter behaviour, and what every container saved before this shipped deserializes to).</summary>
    public List<string> Filter { get; set; } = new();

    /// <summary>Seconds of player-present uptime left before a creature-loot drop packet expires (#1312);
    /// 0 = never, which is every crate, capsule and mining-overflow packet — and every packet saved before
    /// this shipped. Checkpointed to the store every so often, not per tick.</summary>
    public double LifetimeLeft { get; set; }

    /// <summary>#3294: the player id this crate is locked to (the finale's reward crate, a knocked-out robot's parts); empty =
    /// anybody's, which is every container saved before this shipped. While it is set AND the crate holds items only the owner
    /// takes, nobody puts anything in and nobody but an admin mines it; emptied, the server clears it again.</summary>
    public string Owner { get; set; } = string.Empty;

    /// <summary>#3294: the owner's display name at the time the crate was locked — the "only {name} can open it" line.</summary>
    public string OwnerName { get; set; } = string.Empty;
}

/// <summary>A player-built door, persisted by its world cell so it survives the deterministic door rebuild.</summary>
public sealed class StoredDoor
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public string Kind { get; set; } = "hinge"; // "slide" | "hinge"
    public bool AxisX { get; set; }

    /// <summary>#2253: the player who hung the door (empty for doors from older saves until a wire adopts them): only
    /// their own or their alliance's Crystal Net may lock it or hold it open.</summary>
    public string Owner { get; set; } = string.Empty;

    /// <summary>#4620: the lock a key was linked to, or 0 for a door without one (every door of an older save).</summary>
    public uint LockId { get; set; }

    /// <summary>#4620: whether that lock is shut.</summary>
    public bool Locked { get; set; }
}

/// <summary>A player-painted block design: a 64×64 pixel bitmap, or a 32×32 one stored before #4139 and kept as it is
/// (palette indices, one symbol per pixel) registered
/// once per save and referenced from painted blocks by id (packed into the shape descriptor's design bits).
/// Save-global, not per planet — the id must resolve wherever the shape descriptor travels.</summary>
public sealed class StoredPaintDesign
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = string.Empty;

    /// <summary>Display name of the designer, kept so a player copying the design off a block into their own
    /// library can credit it (#846). Empty for designs registered before that shipped.</summary>
    public string OwnerName { get; set; } = string.Empty;
    public string Pixels { get; set; } = string.Empty;
}

/// <summary>A player-designed block form (#843): a micro-voxel bitmap registered once per save and referenced
/// from blocks + items by an ordinary shape index. Save-global for the same reason a paint design is — the
/// index must resolve wherever the item or the shape descriptor travels. Unlike a design, a form carries a
/// player-chosen NAME: it is offered by name in the crafting menu, so the name is part of the record.</summary>
public sealed class StoredCustomShape
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Voxels { get; set; } = string.Empty;
}

/// <summary>A world texture (#1958): a 64×64 tile — or up to eight frames of one — that an admin published for
/// everyone in the save. Keyed by the texture it overrides (publishing again replaces it), so there is no id and
/// no tombstone: nothing references a world texture, the key IS the reference.</summary>
public sealed class StoredWorldTexture
{
    public string Key { get; set; } = string.Empty;
    public int Frames { get; set; } = 1;
    public int Fps { get; set; }

    /// <summary>Base64 of the deflated raw RGBA32 frames (<c>WorldTextureCodec</c>).</summary>
    public string Data { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public long CreatedUnix { get; set; }
}

/// <summary>A structure overlay (terrain generation 39): the final cells of one placed structure — a landmark — as one
/// compressed blob (<c>Shared.World.StructureOverlay</c>), instead of a block edit per cell. Keyed by the body and the
/// structure's own key (a landmark's stamped-feature key, <c>landmark:&lt;index&gt;</c>); written once, when the structure is
/// stamped, and applied under the players' block edits whenever one of its chunks loads.</summary>
public sealed class StoredStructureOverlay
{
    public string Planet { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;

    /// <summary>The blob <c>StructureOverlay.Encode</c> wrote.</summary>
    public byte[] Data { get; set; } = Array.Empty<byte>();
}

/// <summary>A player report against a painted block or a player-designed form (moderation v1): who reported
/// what where, kept for operator review. Deliberately append-only; wiping the design does not delete its
/// reports. <see cref="Kind"/> tells the two apart ("paint" — the original rows — or "shape").</summary>
public sealed class StoredPaintReport
{
    public string ReporterId { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public int DesignId { get; set; }

    /// <summary>"paint" (default, and what every pre-existing row is) or "shape".</summary>
    public string Kind { get; set; } = "paint";

    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public long CreatedUnix { get; set; }
}

/// <summary>#3508: one row of the world's own report list — every report route files one (a player report, a paint / shape /
/// texture report, an F1/F2 feedback title, a "Call an admin" request), so the admins of THIS world see it in the admin
/// view. Persisted per world (table <c>player_report</c>); the state is the only thing that changes after filing.</summary>
public sealed class StoredPlayerReport
{
    /// <summary>The row id, assigned by the repository when the row is added (0 before that).</summary>
    public long Id { get; set; }

    /// <summary>"player", "paint", "shape", "texture", "help" or "feedback".</summary>
    public string Kind { get; set; } = string.Empty;

    public string ReporterId { get; set; } = string.Empty;
    public string ReporterName { get; set; } = string.Empty;

    /// <summary>The reported player, or the owner of the reported content; empty for help and feedback.</summary>
    public string TargetId { get; set; } = string.Empty;
    public string TargetName { get; set; } = string.Empty;

    /// <summary>The reporter's note, the help text, the feedback title, or which design/texture was reported.</summary>
    public string Note { get; set; } = string.Empty;

    /// <summary>The place (a body id + position) when it is known.</summary>
    public string Planet { get; set; } = string.Empty;
    public bool HasPosition { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }

    /// <summary>The reported player's recent chat lines, one per line ('\n'-separated), as the others saw them.</summary>
    public string Evidence { get; set; } = string.Empty;

    public long CreatedUnix { get; set; }

    /// <summary>"open" or "done".</summary>
    public string State { get; set; } = "open";

    /// <summary>The admin who last changed <see cref="State"/>, and when (Unix seconds); empty / 0 while untouched.</summary>
    public string HandledBy { get; set; } = string.Empty;
    public long HandledUnix { get; set; }
}

/// <summary>A placed radio beacon, persisted by its world cell with its player-typed label + owner (item 37).</summary>
public sealed class StoredBeacon
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public string Label { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
}

/// <summary>A placed beam block (teleporter pad), persisted by its world cell with its player-typed name + owner.
/// The beam_block voxel itself comes back via the normal block-edit store; this row carries the metadata + lets
/// the player beam between their own and allied pads on the same world.</summary>
public sealed class StoredBeam
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
}

/// <summary>A player-built landing pad next to a base (#3069), persisted by its world cell with its player-typed name, owner
/// and access (<c>BasePadAccess</c>: 0 only the owner, 1 the owner and allies, 2 everyone). The base_pad block itself
/// comes back via the normal block-edit store; this row carries the metadata.</summary>
public sealed class StoredBasePad
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public int Access { get; set; }
}

/// <summary>A player-founded planet base (Grundstein), persisted by its world cell with its player-typed name +
/// owner. The base_core block itself comes back via the normal block-edit store; this row carries the metadata.</summary>
public sealed class StoredBase
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
}

/// <summary>A persisted alliance between two players (server-wide, not per-world). Pairwise + mutual: the two
/// ids are stored normalised (<see cref="PlayerA"/> sorts before <see cref="PlayerB"/>) so each pair is one row.
/// Allied players co-own each other's stations + bases and cannot harm one another. <see cref="FormedUtc"/> is an
/// ISO-8601 timestamp shown as "allied since" in the menu.</summary>
public sealed class StoredAlliance
{
    public string PlayerA { get; set; } = string.Empty;
    public string PlayerB { get; set; } = string.Empty;
    public string FormedUtc { get; set; } = string.Empty;

    /// <summary>Orders a player-id pair so each alliance is stored under exactly one (a, b) key — the one rule all
    /// repositories share (#2789: the in-memory one kept no copy of it and stored pairs as passed).</summary>
    internal static (string A, string B) NormalizePair(string x, string y)
        => string.CompareOrdinal(x, y) <= 0 ? (x, y) : (y, x);
}

/// <summary>A persisted crew (#1216): a named group of up to 8 players (server-wide, like the alliance
/// graph). Membership rows live in <see cref="StoredCrewMember"/>; membership implies pairwise alliance while
/// it lasts, but the crew edges are kept separate from <see cref="StoredAlliance"/> rows on purpose.</summary>
public sealed class StoredCrew
{
    public string CrewId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string CreatedUtc { get; set; } = string.Empty;
}

/// <summary>One crew membership row (#1216). <see cref="JoinedUtc"/> orders members by seniority — the oldest
/// member inherits a crew whose owner leaves.</summary>
public sealed class StoredCrewMember
{
    public string CrewId { get; set; } = string.Empty;
    public string PlayerId { get; set; } = string.Empty;
    public string JoinedUtc { get; set; } = string.Empty;
}

/// <summary>The persisted per-save state of one active story pack (server-wide, like the alliance graph —
/// not per-world): the progress counters, how far the ordered beat arc has been revealed, the finale flags,
/// and the set of net fragments already found (dedupe). Stored as one JSON-blob row keyed by
/// <see cref="StoryId"/>, mirroring the player/ship/metadata blobs. Per-player "seen beats" live in the
/// player blob, not here.</summary>
public sealed class StoredStoryState
{
    public string StoryId { get; set; } = string.Empty;
    public int FragmentsFound { get; set; }
    public int MachineKills { get; set; }
    public int Milestones { get; set; }
    public int BeatsRevealed { get; set; }
    public bool GuardianSystemRevealed { get; set; }
    public bool GuardianDefeated { get; set; }
    public List<string> FoundFragmentKeys { get; set; } = new();

    /// <summary>Once-per-save milestone keys already counted (#1105). Absent in older blobs → empty.</summary>
    public List<string> MilestoneKeys { get; set; } = new();

    /// <summary>Pity budget (#1109): bodies stamped in a row without a surface fragment. Absent → 0.</summary>
    public int BodiesWithoutFragment { get; set; }

    /// <summary>#4907: the worlds that were given a fragment and keep it. Absent in older blobs → empty.</summary>
    public List<string> FragmentWorlds { get; set; } = new();

    /// <summary>The posts of the core's guard that were beaten (#4375). Absent in older blobs → empty.</summary>
    public List<string> CoreGuardsDefeated { get; set; } = new();

    /// <summary>#4830: some player has started the story track. Null in older blobs: the server works it out once.</summary>
    public bool? Begun { get; set; }

    /// <summary>#4835: Hard Survival's half-counted machines. Absent in older blobs → none.</summary>
    public bool HalfKill { get; set; }

    public int HalvedKills { get; set; }

    /// <summary>#2460 (B05): true on the row of the save's ACTIVE pack. Every write of the active state sets it, and
    /// an admin switch clears it on the row it switched away from — so a save that holds several rows (one per pack
    /// it ever ran) restores the right one instead of whichever the database lists first. Absent in older blobs →
    /// false; the loader then falls back to <see cref="UpdatedUtc"/> and finally to a fixed preference order.</summary>
    public bool Active { get; set; }

    /// <summary>#2460 (B05): when this row was last written (ISO-8601 UTC, round-trip format) — the tie-breaker
    /// between rows. Absent in older blobs → empty.</summary>
    public string UpdatedUtc { get; set; } = string.Empty;
}

/// <summary>A persisted player-built space station (item 20 S4): its voxel cells + registry row (owner, name,
/// the body it orbits, flight-scene position). Reappears on the star map + boardable across sessions.</summary>
public sealed class StoredSpaceStructure
{
    public string Id { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>The body id whose space instance this station floats in (e.g. "sys0-p1").</summary>
    public string Location { get; set; } = string.Empty;
    public float PosX { get; set; }
    public float PosY { get; set; }
    public float PosZ { get; set; }
    public bool Boardable { get; set; }

    /// <summary>The voxel grid, serialized as "x:y:z:block" cells joined by ';'.</summary>
    public string Blocks { get; set; } = string.Empty;

    /// <summary>Whether the station's interior world has been stamped at least once (#1481). Once it has, the
    /// stamp anchor below is fixed for the life of the station: the interior world and the cell grid map onto each
    /// other through it, so interior edits can be written back into the cells and a later stamp never shifts.</summary>
    public bool Stamped { get; set; }

    /// <summary>The cell-grid minimum the first stamp was anchored at (#1481) — the build cell that landed on the
    /// interior world's origin. Meaningless while <see cref="Stamped"/> is false.</summary>
    public int StampMinX { get; set; }
    public int StampMinY { get; set; }
    public int StampMinZ { get; set; }
}

/// <summary>A single persisted player block edit (placement or removal) in world space, with its
/// optional per-voxel colour modifier (dyed surface tint / glow light colour; 0 = none) and its packed
/// shape descriptor (non-cube building form + orientation; 0 = plain cube).</summary>
public readonly struct BlockEdit
{
    public readonly Vector3i WorldPosition;
    public readonly ushort Block;
    public readonly int Tint;
    public readonly int Glow;
    public readonly int Shape;

    /// <summary>Player id of the <b>last</b> editor of this cell, or empty when unknown (server-internal write,
    /// or a cell edited before attribution existed — issue #490). The table is keyed by cell and updated in
    /// place, so this is deliberately "who changed it last", not a history: griefing is by definition the most
    /// recent edit, which is the question the data has to answer.</summary>
    public readonly string Owner;

    /// <summary>When the last edit happened (UTC), or null when unknown.</summary>
    public readonly DateTime? EditedUtc;

    public BlockEdit(Vector3i worldPosition, ushort block, int tint = 0, int glow = 0, int shape = 0,
        string owner = "", DateTime? editedUtc = null)
    {
        WorldPosition = worldPosition;
        Block = block;
        Tint = tint;
        Glow = glow;
        Shape = shape;
        Owner = owner ?? string.Empty;
        EditedUtc = editedUtc;
    }
}

/// <summary>#1821: the highest non-air persisted edit of one (x, z) block column — what a far view needs to draw
/// builds and structures it cannot derive from the seed.</summary>
public readonly struct EditColumnTop
{
    public readonly int X;
    public readonly int Y;
    public readonly int Z;
    public readonly ushort Block;
    public readonly int Tint;

    public EditColumnTop(int x, int y, int z, ushort block, int tint)
    {
        X = x;
        Y = y;
        Z = z;
        Block = block;
        Tint = tint;
    }
}

/// <summary>A scheduled surface-flora regrowth: a harvested plant that returns on its cell after a delay,
/// as long as its host block stays intact. Persisted so the regrow survives a server restart — otherwise a
/// harvest-then-restart removes the plant for good (the harvest leaves a persisted air edit that overrides
/// the procedural baseline, and the in-memory regrow timer that would bring it back is lost).</summary>
public readonly struct StoredFloraRegrow
{
    public readonly Vector3i WorldPosition;
    public readonly ushort Block;
    public readonly double Timer;

    /// <summary>The colour modifier (0xRRGGBB) the plant grows back with — a fruit's tree-kind colour (#2038), 0 for
    /// every other plant.</summary>
    public readonly int Tint;

    public StoredFloraRegrow(Vector3i worldPosition, ushort block, double timer, int tint = 0)
    {
        WorldPosition = worldPosition;
        Block = block;
        Timer = timer;
        Tint = tint;
    }
}

/// <summary>A block the WEATHER laid down (#900) — snow settling during a blizzard — with the warm seconds it
/// has left before it melts. Tracked in its own table rather than as a plain block edit for one reason: the
/// melt pass must be able to tell weather snow from snow a PLAYER placed, and only ever remove its own.
/// Persisted so a restart doesn't strand cells that could then never melt.</summary>
public readonly struct StoredWeatherDeposit
{
    public readonly Vector3i WorldPosition;
    public readonly ushort Block;
    public readonly double Timer;

    public StoredWeatherDeposit(Vector3i worldPosition, ushort block, double timer)
    {
        WorldPosition = worldPosition;
        Block = block;
        Timer = timer;
    }
}

/// <summary>A persisted <b>flowing</b> fluid cell: its level (1..8) and whether it was filled from above (feeds
/// a waterfall column). Sources are deliberately NOT stored — an untracked fluid block IS a source by definition.
/// Persisted because the fluid block itself survives a restart as a block edit while the in-memory level table
/// would not: without this row every flowing tongue reloads as untracked, i.e. as a permanent full source that
/// can never dry up (#657).</summary>
public readonly struct StoredFluidCell
{
    public readonly Vector3i WorldPosition;
    public readonly byte Level;
    public readonly bool Falling;

    public StoredFluidCell(Vector3i worldPosition, byte level, bool falling)
    {
        WorldPosition = worldPosition;
        Level = level;
        Falling = falling;
    }
}

/// <summary>A persisted <b>burning</b> cell: how much burn time it has left and how many hops of spread it is
/// from the fire's origin. Persisted for the same reason fluid levels are (#784): the <c>fire</c> block itself
/// survives a restart as a block edit, so without this row a burning cell reloads untracked — a permanent,
/// inert flame that never turns to ash yet still burns whoever stands in it.</summary>
public readonly struct StoredFireCell
{
    public readonly Vector3i WorldPosition;
    public readonly double Remaining;
    public readonly int Generation;

    public StoredFireCell(Vector3i worldPosition, double remaining, int generation)
    {
        WorldPosition = worldPosition;
        Remaining = remaining;
        Generation = generation;
    }
}

/// <summary>
/// Abstraction over savegame persistence. SQLite remains the portable default; PostgreSQL is available
/// for hosted dedicated servers that need managed storage and easier cloud operations.
/// </summary>
public interface IWorldRepository : IDisposable
{
    /// <summary>The world's save folder on disk (for sidecar files like diagnostics/bump snapshots).</summary>
    string WorldDirectory { get; }

    /// <summary>Opens/creates the database and ensures the schema exists.</summary>
    void Initialize();

    /// <summary>Records the current block-id palette (numeric id → block key) and, if a stored palette from an
    /// earlier content set is present and differs, remaps every persisted numeric block id (block edits,
    /// structure edits, flora regrowth, weather deposits, stored space structures, the hulls of self-built
    /// ships and the cells of the structure overlays) to the current assignment BEFORE any world loads. Call once at startup after
    /// <see cref="Initialize"/>. This is what stops a content update that
    /// inserts a block — which shifts the sort-order-assigned ids — from silently decoding every existing
    /// save's edits to the wrong blocks. A block key no longer in content maps to air (0).</summary>
    void EnsureBlockPalette(IReadOnlyDictionary<ushort, string> currentPalette);

    /// <summary>True when <see cref="EnsureBlockPalette"/> would REWRITE stored block ids for this palette
    /// (#2223): the save recorded a palette and at least one of its ids now belongs to another key. False for a
    /// fresh save and for an unchanged block set. Lets the server take a backup before the remap, and only then.</summary>
    bool BlockPaletteNeedsRemap(IReadOnlyDictionary<ushort, string> currentPalette);

    /// <summary>The palette the save has on record (numeric id → block key) — the block set of the build that
    /// wrote it last; empty for a fresh save. Lets the server name the block keys a remap is about to drop.</summary>
    IReadOnlyDictionary<ushort, string> LoadBlockPalette();

    WorldMetadata? LoadMetadata();
    void SaveMetadata(WorldMetadata metadata);

    /// <summary>Records a single block change (only deltas against the procedural baseline are stored).
    /// <paramref name="tint"/>/<paramref name="glow"/> carry the optional per-voxel colour modifier (0 = none);
    /// <paramref name="shape"/> the packed non-cube shape descriptor (0 = plain cube).
    /// <paramref name="owner"/> is the player who made the change (empty for server-internal writes like
    /// worldgen stamps or flora regrowth) — see <see cref="BlockEdit.Owner"/> for the "last editor wins"
    /// semantics this stores.</summary>
    void SetBlock(string planet, Vector3i worldPosition, ushort block, int tint = 0, int glow = 0, int shape = 0, string owner = "");

    /// <summary>Attribution for one cell: who last changed it and when (issue #490). Null when the cell has no
    /// stored edit at all; the owner is empty for cells edited before attribution existed or written by the
    /// server itself.</summary>
    (string Owner, DateTime? EditedUtc)? GetBlockAttribution(string planet, Vector3i worldPosition);

    /// <summary>Loads all stored block edits that fall inside the given chunk.</summary>
    IReadOnlyList<BlockEdit> LoadChunkEdits(string planet, ChunkCoord chunk);

    /// <summary>#1821: for every (x, z) column inside the inclusive horizontal box that holds a non-air edit, the
    /// highest such edit (any height). Bounded by the box — the far-terrain tiles ask 64×64 blocks at a time.</summary>
    IReadOnlyList<EditColumnTop> LoadEditColumnTops(string planet, int minX, int minZ, int maxX, int maxZ);

    /// <summary>Stores (inserts or replaces) a scheduled flora regrowth, keyed by its world cell. <paramref name="tint"/>
    /// is the colour modifier the plant grows back with (a fruit's, #2038; 0 = none).</summary>
    void SaveFloraRegrow(string planet, Vector3i worldPosition, ushort block, double timer, int tint = 0);

    /// <summary>Lists all scheduled flora regrowths on a planet (restored into the regrow queue on world load).</summary>
    IReadOnlyList<StoredFloraRegrow> ListFloraRegrow(string planet);

    /// <summary>Removes a scheduled flora regrowth (the plant returned, or its host was lost).</summary>
    void DeleteFloraRegrow(string planet, Vector3i worldPosition);

    /// <summary>Stores (inserts or replaces) a weather-deposited cell — snow the sky laid down (#900).</summary>
    void SaveWeatherDeposit(string planet, Vector3i worldPosition, ushort block, double timer);

    /// <summary>Lists all weather deposits on a planet (restored on world load so they can still melt).</summary>
    IReadOnlyList<StoredWeatherDeposit> ListWeatherDeposits(string planet);

    /// <summary>Removes a weather deposit (it melted, or the player mined/replaced the cell).</summary>
    void DeleteWeatherDeposit(string planet, Vector3i worldPosition);

    /// <summary>Stores (inserts or replaces) a flowing fluid cell's level state, keyed by its world cell.</summary>
    void SaveFluidCell(string planet, Vector3i worldPosition, byte level, bool falling);

    /// <summary>Lists all flowing fluid cells on a planet (restored into the fluid automaton on world load,
    /// so a restart doesn't promote them to sources).</summary>
    IReadOnlyList<StoredFluidCell> ListFluidCells(string planet);

    /// <summary>Removes a flowing fluid cell's level state (it dried up, settled into a source, or its block
    /// was replaced).</summary>
    void DeleteFluidCell(string planet, Vector3i worldPosition);

    /// <summary>Marks a player-placed water source (#2515). Placed water stays a bottomless source, while generated
    /// water above the sea level is finite — so the mark is what tells the two apart after a restart. Idempotent.</summary>
    void SaveFluidSource(string planet, Vector3i worldPosition);

    /// <summary>Lists the player-placed water sources on a planet (restored into the fluid automaton on world load).</summary>
    IReadOnlyList<Vector3i> ListFluidSources(string planet);

    /// <summary>Removes a placed-source mark (the water was mined, displaced, quenched or replaced).</summary>
    void DeleteFluidSource(string planet, Vector3i worldPosition);

    /// <summary>The one-time migration of #2515: marks every cell whose block edit holds <paramref name="waterBlock"/>,
    /// names a player as its last editor and carries no flowing-level row — water a player placed before the marks
    /// existed. A cell the automaton filled always has a level row, so a hole a player dug and the water then ran
    /// into is not mistaken for a placed block. Returns the number of cells marked.</summary>
    int MarkPlacedWaterSources(ushort waterBlock);

    /// <summary>Stores (inserts or replaces) a burning cell's remaining burn time + spread generation.</summary>
    void SaveFireCell(string planet, Vector3i worldPosition, double remaining, int generation);

    /// <summary>Lists all burning cells on a planet (restored into the fire automaton on world load, so a
    /// restart doesn't strand them as permanent flames).</summary>
    IReadOnlyList<StoredFireCell> ListFireCells(string planet);

    /// <summary>Removes a burning cell's state (it burned out, was doused, or its block was replaced).</summary>
    void DeleteFireCell(string planet, Vector3i worldPosition);

    PlayerState? LoadPlayer(string playerId);
    void SavePlayer(PlayerState player);
    IReadOnlyList<string> ListPlayerIds();

    ShipState? LoadShip(string shipId);
    void SaveShip(string shipId, ShipState ship);

    /// <summary>Stores (inserts or replaces) a world container.</summary>
    void SaveContainer(StoredContainer container);

    /// <summary>Lists all containers on a planet (e.g. to retrieve salvage capsules).</summary>
    IReadOnlyList<StoredContainer> ListContainers(string planet);

    void DeleteContainer(string id);

    /// <summary>Stores (inserts or replaces) a player-built door, keyed by its world cell.</summary>
    void SaveDoor(StoredDoor door);

    /// <summary>Lists all player-built doors on a planet (re-added after the generated doors on load).</summary>
    IReadOnlyList<StoredDoor> ListDoors(string planet);

    void DeleteDoor(string planet, int x, int y, int z);

    /// <summary>Stores (inserts or replaces) a placed radio beacon, keyed by its world cell.</summary>
    void SaveBeacon(StoredBeacon beacon);

    /// <summary>Lists all placed radio beacons on a planet (restored on world load).</summary>
    IReadOnlyList<StoredBeacon> ListBeacons(string planet);

    /// <summary>Lists placed beacons across <b>every</b> body. The per-world lists only cover the resident
    /// world; the admin build inventory (issue #488) means "everywhere", so it reads the save instead.</summary>
    IReadOnlyList<StoredBeacon> ListAllBeacons();

    void DeleteBeacon(string planet, int x, int y, int z);

    /// <summary>Stores (inserts or replaces) a paint design, keyed by its save-global id.</summary>
    void SavePaintDesign(StoredPaintDesign design);

    /// <summary>Lists every registered paint design (restored once at server start).</summary>
    IReadOnlyList<StoredPaintDesign> ListPaintDesigns();

    /// <summary>Removes a paint design (moderation wipe — every referencing block goes blank).</summary>
    void DeletePaintDesign(int id);

    /// <summary>Stores (inserts or replaces) a player-designed form, keyed by its save-global shape id.</summary>
    void SaveCustomShape(StoredCustomShape shape);

    /// <summary>Lists every registered player-designed form (restored once at server start).</summary>
    IReadOnlyList<StoredCustomShape> ListCustomShapes();

    /// <summary>Removes a player-designed form (moderation wipe — the id is freed and every referencing
    /// block falls back to a plain cube).</summary>
    void DeleteCustomShape(int id);

    /// <summary>Stores (inserts or replaces) the world texture for its key (#1958).</summary>
    void SaveWorldTexture(StoredWorldTexture texture);

    /// <summary>Lists every world texture of the save (restored once at server start).</summary>
    IReadOnlyList<StoredWorldTexture> ListWorldTextures();

    /// <summary>Removes the world texture for a key — the official texture shows again.</summary>
    void DeleteWorldTexture(string key);

    /// <summary>Appends a paint report row (moderation v1) for operator review.</summary>
    void SavePaintReport(StoredPaintReport report);

    /// <summary>Lists every stored paint report.</summary>
    IReadOnlyList<StoredPaintReport> ListPaintReports();

    /// <summary>#3508: appends a row to the world's report list and returns its new id (also written to
    /// <see cref="StoredPlayerReport.Id"/>).</summary>
    long AddPlayerReport(StoredPlayerReport report);

    /// <summary>#3508: an admin marked a report done or open again; unknown ids are ignored.</summary>
    void SetPlayerReportState(long id, string state, string handledBy, long handledUnix);

    /// <summary>#3508: every row of the world's report list, oldest first.</summary>
    IReadOnlyList<StoredPlayerReport> ListPlayerReports();

    /// <summary>Stores (inserts or replaces) a placed beam block, keyed by its world cell.</summary>
    void SaveBeam(StoredBeam beam);

    /// <summary>Lists all placed beam blocks on a planet (restored on world load).</summary>
    IReadOnlyList<StoredBeam> ListBeams(string planet);

    /// <summary>Lists placed beam pads across <b>every</b> body — see <see cref="ListAllBeacons"/>.</summary>
    IReadOnlyList<StoredBeam> ListAllBeams();

    void DeleteBeam(string planet, int x, int y, int z);

    // --- Crystal Net cells (#2046: conduits + devices, keyed by cell) ---

    /// <summary>Inserts or updates a Crystal Net cell (a conduit or a device with its owner / mode / config).</summary>
    void SaveCrystalCell(StoredCrystalCell cell);

    /// <summary>Every Crystal Net cell of a world — the index is rebuilt from these rows alone on activation.</summary>
    IReadOnlyList<StoredCrystalCell> ListCrystalCells(string planet);

    /// <summary>Forgets a Crystal Net cell (its conduit / device block was mined or blasted).</summary>
    void DeleteCrystalCell(string planet, int x, int y, int z);

    /// <summary>Stores (inserts or replaces) a player-founded planet base, keyed by its world cell.</summary>
    void SaveBase(StoredBase basePoint);

    /// <summary>Lists all player-founded bases across every body (restored at server start).</summary>
    IReadOnlyList<StoredBase> ListAllBases();

    void DeleteBase(string planet, int x, int y, int z);

    /// <summary>Stores (inserts or replaces) a base landing pad (#3069), keyed by its world cell.</summary>
    void SaveBasePad(StoredBasePad pad);

    /// <summary>Lists every base landing pad across every body (restored at server start: the land chooser asks about any
    /// body, loaded or not).</summary>
    IReadOnlyList<StoredBasePad> ListAllBasePads();

    void DeleteBasePad(string planet, int x, int y, int z);

    /// <summary>Stores (inserts or replaces) a player alliance, keyed by the normalised player-id pair.</summary>
    void SaveAlliance(StoredAlliance alliance);

    /// <summary>Lists every alliance across the server (restored once at server start).</summary>
    IReadOnlyList<StoredAlliance> ListAlliances();

    /// <summary>Removes the alliance between the two players (order-independent).</summary>
    void DeleteAlliance(string playerA, string playerB);

    /// <summary>Stores (inserts or replaces) a crew row, keyed by its crew id (#1216).</summary>
    void SaveCrew(StoredCrew crew);

    /// <summary>Removes a crew AND all of its membership rows.</summary>
    void DeleteCrew(string crewId);

    /// <summary>Lists every crew across the server (restored once at server start).</summary>
    IReadOnlyList<StoredCrew> ListCrews();

    /// <summary>Stores (inserts or replaces) one crew membership row, keyed by (crew, player).</summary>
    void SaveCrewMember(StoredCrewMember member);

    /// <summary>Removes one player's membership row from a crew.</summary>
    void DeleteCrewMember(string crewId, string playerId);

    /// <summary>Lists every crew membership row across the server (restored once at server start).</summary>
    IReadOnlyList<StoredCrewMember> ListCrewMembers();

    /// <summary>Stores (inserts or replaces) the per-save state of one story pack, keyed by its story id.</summary>
    void SaveStoryState(StoredStoryState state);

    /// <summary>Lists every persisted story-pack state (restored once at server start).</summary>
    IReadOnlyList<StoredStoryState> ListStoryStates();

    /// <summary>Stores (inserts or replaces) a small named JSON document (#2201): data that belongs to the save or to one
    /// player or world but must not ride in a record that is rewritten on every autosave — the bio lab's species
    /// register, a player's research book, a world's bred plants. The caller owns the JSON; written only on change.</summary>
    void SaveNamedBlob(string key, string json);

    /// <summary>The named JSON document stored under <paramref name="key"/>, or null when there is none.</summary>
    string? LoadNamedBlob(string key);

    /// <summary>Stores (inserts or replaces) a player-built space station (item 20 S4).</summary>
    void SaveSpaceStructure(StoredSpaceStructure structure);

    /// <summary>Lists all persisted player-built space stations (restored at server start).</summary>
    IReadOnlyList<StoredSpaceStructure> ListSpaceStructures();

    void DeleteSpaceStructure(string id);

    /// <summary>Records a single player edit (mine or place, incl. air) on an in-space voxel structure —
    /// the own-ship hull during an EVA. Only deltas against the deterministic baseline are stored, keyed by
    /// the structure id (e.g. "ship:&lt;playerId&gt;"), mirroring the per-cell planet block-edit model. The packed
    /// shape+orientation rides along (#1943) so furniture built into a ship keeps its form across a rebuild —
    /// 0 is the plain cube every edit stored before. The dye and glow (0xRRGGBB, 0 = none) ride along too (#4344), so a
    /// dyed block built into a ship keeps its colour — 0 is what every edit stored before them reads as.</summary>
    void SetStructureBlock(string structureId, Vector3i position, ushort block, int shape = 0, int tint = 0, int glow = 0);

    /// <summary>Loads all stored edits for an in-space voxel structure (re-applied on top of the rebuilt
    /// baseline when the structure is reconstructed on space entry / server restart).</summary>
    IReadOnlyList<BlockEdit> LoadStructureEdits(string structureId);

    /// <summary>Removes all stored edits for an in-space voxel structure (e.g. the ship hull was reset).</summary>
    void DeleteStructureEdits(string structureId);

    /// <summary>Deletes all world block edits inside an axis-aligned box (inclusive). Ship-as-object
    /// migration: pre-object saves persisted the stamped hull as block edits — placing the ship object
    /// clears that residue from its volume so the old block hull doesn't reappear.</summary>
    void DeleteBlockEdits(string planet, Vector3i min, Vector3i max);

    /// <summary>True if any block edit inside an axis-aligned box (inclusive) carries a player
    /// <see cref="BlockEdit.Owner"/> — i.e. somebody built, dyed or mined there. Server-internal writes
    /// (worldgen stamps, fluid flow, fire, flora regrowth) have no owner and do not count. Used by worldgen
    /// to keep a structure that ships in a later release off ground players already claimed (#527);
    /// <see cref="LoadChunkEdits"/> deliberately drops attribution (it runs per streamed chunk), so this
    /// question needs its own bounded query.</summary>
    bool HasPlayerBlockEdits(string planet, Vector3i min, Vector3i max);

    /// <summary>#3146: true if any edit inside the inclusive box carries a player <see cref="BlockEdit.Owner"/> AND leaves a
    /// block standing that is not one of <paramref name="passable"/> — something a player BUILT there (a mined cell is air
    /// and never counts, nor does an open prop the caller lists as passable). The landing pads ask it so a hull is never
    /// stamped into a building, also on a body whose world is not loaded. Coordinates are canonical — a box that straddles
    /// the longitude seam must be asked as two boxes. #3176: a cell that still holds the block its weather-deposit row
    /// tracks (<see cref="SaveWeatherDeposit"/> — the sky's snow, a festival deposit) never counts either: a server write
    /// keeps the owner of a cell a player once mined or paved, so a snow drift on a paved pad read as built.</summary>
    bool HasPlayerBuiltBlocks(string planet, Vector3i min, Vector3i max, IReadOnlyCollection<ushort> passable);

    /// <summary>#4795: <see cref="HasPlayerBuiltBlocks"/> without what the players in <paramref name="ownPlayerIds"/> built — whether
    /// somebody ELSE built in the box. A ship lands beside its pilot's own walls, never at a stranger's.</summary>
    bool HasBlocksBuiltByOthers(string planet, Vector3i min, Vector3i max, IReadOnlyCollection<ushort> passable, IReadOnlyCollection<string> ownPlayerIds);

    /// <summary>The axis-aligned bounds (inclusive) of every block edit inside the box that carries a player
    /// <see cref="BlockEdit.Owner"/> — the footprint of what players built, dug or dyed there. False when there is
    /// none. One aggregate query, so a base can size its enclosure fill by what its players actually built (#1862)
    /// without streaming a single chunk. Coordinates are the store's canonical ones: a box that straddles the
    /// longitude seam must be asked as two boxes.</summary>
    bool TryGetPlayerBlockEditBounds(string planet, Vector3i min, Vector3i max, out Vector3i lo, out Vector3i hi);

    /// <summary>#3211: the distinct chunks (<see cref="WorldConstants.WorldToChunk(Vector3i)"/> of the cells — floor
    /// division, also for negative coordinates) that hold at least one block edit inside the inclusive box carrying a
    /// player <see cref="BlockEdit.Owner"/>, at most <paramref name="limit"/> of them, in no particular order. One
    /// aggregate query, so the server can keep a base's built chunks resident without reading a single voxel.
    /// Coordinates are canonical — a box that straddles the longitude seam must be asked as two boxes.</summary>
    IReadOnlyList<ChunkCoord> ListPlayerEditedChunks(string planet, Vector3i min, Vector3i max, int limit);

    /// <summary>#1865: every stored edit inside the inclusive box whose block is one of <paramref name="blocks"/>
    /// OR whose packed shape descriptor carries one of <paramref name="shapeIndices"/> (the 6-bit form index,
    /// <c>(shape &gt;&gt; 2) &amp; 63</c>) — capped at <paramref name="limit"/> rows. Air edits never match. A base
    /// indexes its beds, seats, posts and workshops with one bounded query instead of scanning a million voxels:
    /// every one of those was placed by a player, so the edit store holds them all. Coordinates are canonical — a
    /// box that straddles the longitude seam must be asked as two boxes.</summary>
    IReadOnlyList<BlockEdit> ListBlockEditsMatching(string planet, Vector3i min, Vector3i max,
        IReadOnlyCollection<ushort> blocks, IReadOnlyCollection<int> shapeIndices, int limit);

    /// <summary>True if the location holds ANY persisted block edit, by any writer — worldgen stamps
    /// included, and a structure overlay counts as one (it IS a worldgen stamp, only stored as one blob).
    /// This is the ground truth for "was this world ever materialised before?" (#586): a world
    /// with zero edits has never had its stamp chain run, so the placement search may use the current
    /// algorithm freely; a world with edits must re-derive legacy positions so structures stay attached
    /// to their stamped blocks. Metadata markers can't answer this — saves from before the stamp registry
    /// carry none.</summary>
    bool HasAnyBlockEdits(string planet);

    /// <summary>Stores (inserts or replaces) a structure overlay, keyed by its body and key (terrain generation 39).</summary>
    void SaveStructureOverlay(StoredStructureOverlay overlay);

    /// <summary>Every structure overlay of a body — all of them are applied whenever one of their chunks loads, so the
    /// server reads them once when the world becomes resident.</summary>
    IReadOnlyList<StoredStructureOverlay> ListStructureOverlays(string planet);

    /// <summary>Removes a structure overlay (the cells it held fall back to the generated terrain under the edits).</summary>
    void DeleteStructureOverlay(string planet, string key);

    /// <summary>Stores (inserts or replaces) a sound block of the other side (#3907), keyed by its world cell — the sound
    /// layer's own table, apart from the block edits: nothing that reads the real world ever sees a row of it.</summary>
    void SaveSoundCell(string planet, Vector3i worldPosition, int glow, string owner);

    /// <summary>Every sound block of a location (read once, when the server first needs that world's sound layer).</summary>
    IReadOnlyList<StoredSoundCell> ListSoundCells(string planet);

    /// <summary>Removes a sound block (dissolved, or a real block took its cell).</summary>
    void DeleteSoundCell(string planet, Vector3i worldPosition);

    /// <summary>How many sound blocks <paramref name="owner"/> has standing in a location — what the cap counts.</summary>
    int CountSoundCells(string planet, string owner);

    /// <summary>Stores (inserts or replaces) the lamps of a light switch (#4587), keyed by its scope — a world's location
    /// id or a ship's store id — and its cell in that scope.</summary>
    void SaveLightSwitch(StoredLightSwitch row);

    /// <summary>Every light switch of a scope that has lamps (read once, when the server first needs that scope).</summary>
    IReadOnlyList<StoredLightSwitch> ListLightSwitches(string planet);

    /// <summary>Forgets the lamps of a light switch (its last lamp was dropped, or the switch is gone).</summary>
    void DeleteLightSwitch(string planet, Vector3i cell);

    /// <summary>Stores (inserts or replaces) a poster (#4141, #4142), keyed by its scope — a world's location id or a
    /// ship's store id — and its id within that scope.</summary>
    void SavePoster(StoredPoster poster);

    /// <summary>Every poster of a scope, ordered by id (read once, when the world becomes resident or the ship is
    /// placed).</summary>
    IReadOnlyList<StoredPoster> ListPosters(string scope);

    /// <summary>Removes a poster (taken down, its wall gone, or wiped). Nothing there: no error.</summary>
    void DeletePoster(string scope, int id);

    /// <summary>Deletes every row a world load can have written for a location (#4789). Never bases, base pads or reports.
    /// Whether the location may be forgotten at all is the caller's question: nothing here asks who built what.</summary>
    void DeleteBody(string location);

    /// <summary>Records the generation/discovery status of a location (system or body).</summary>
    void SetLocationStatus(string locationId, string status);

    /// <summary>Loads all stored location statuses (id → status).</summary>
    IReadOnlyDictionary<string, string> LoadLocationStatuses();

    /// <summary>Stores (inserts or replaces) a player/admin-created mission definition.</summary>
    void SaveMission(MissionDefinition mission);

    /// <summary>Lists all stored (player/admin-created) mission definitions.</summary>
    IReadOnlyList<MissionDefinition> ListMissions();

    void DeleteMission(string id);

    /// <summary>Runs <paramref name="body"/> inside a single database transaction so a burst of writes (e.g.
    /// stamping a station voxel-by-voxel, or saving every player at once) commits once instead of paying a
    /// WAL commit per row — turning a multi-second stall on the tick thread into a single commit. Reentrant:
    /// a nested call just runs the body in the already-open transaction. Rolls back if the body throws.</summary>
    void RunInTransaction(Action body);

    /// <summary>Flushes any pending writes durably to disk.</summary>
    void Flush();

    /// <summary>Creates a consistent backup copy of the world and returns its path. A label of one of the
    /// server's own kinds (<see cref="BackupRotation.IsRotationLabel"/>) is the file's name, extension aside —
    /// the rotation finds its copies by that prefix. Also what the server takes before a block-id remap (#2223),
    /// in every repository.</summary>
    string CreateBackup(string label);

    /// <summary>Whether the server may take ROTATING backups of this save while it runs (#2223). False for the
    /// in-memory repository of the browser singleplayer — its save is a blob the host stores, and the browser
    /// has no background thread to write copies on. The one copy before a block-id remap does not depend on
    /// this: it goes through <see cref="CreateBackup"/> on the calling thread.</summary>
    bool SupportsAutomaticBackups { get; }

    /// <summary>Like <see cref="CreateBackup"/>, but safe to call from a background thread WHILE the tick thread
    /// keeps reading and writing (#2223): the copy runs on a connection of its own and sees the last committed
    /// state, so the tick never waits for it. Returns the path, or null when
    /// <see cref="SupportsAutomaticBackups"/> is false.</summary>
    string? CreateBackgroundBackup(string label);
}

/// <summary>A Crystal Net cell (#2046): a crystal conduit or a device block, persisted by its world cell. The voxel
/// itself comes back via the normal block-edit store; this row carries what the voxel grid cannot — the kind, the
/// owner, the picked mode and the kind-specific config (a recipe, a pair target, a period) — and lets the server
/// rebuild every network from the rows alone on world activation, without touching a chunk.</summary>
public sealed class StoredCrystalCell
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }

    /// <summary>The <c>CrystalDeviceKind</c> name ("Conduit", "Switch", …).</summary>
    public string Kind { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public int Mode { get; set; }
    public string Config { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
}
