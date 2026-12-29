// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

public sealed partial class SpaceStructure
{
    /// <summary>#4762: the trim this ship was built with; null for a hull without one.</summary>
    internal ShipTrimOverlay? Trim { get; set; }

    /// <summary>The design's own cells that are no full cube, as they were built. Such a cell holds the air like the full
    /// plate it stands for as long as nobody changed it (<see cref="ShipExtensionGeometry.EnsureShipAir"/>). Small parts are
    /// not in it.</summary>
    internal Dictionary<Vector3i, (BlockId Block, int Shape)> DesignForms { get; } = new();

    /// <summary>The cells that count as ship when its size decides a value (a raider's hull points): without small parts.</summary>
    internal int HullCellCount => Cells.Count - (Trim?.PartsOn(this) ?? 0);

    /// <summary>What a cell shows now.</summary>
    internal HullLook LookAt(Vector3i cell)
    {
        var block = Get(cell);
        if (block.IsAir)
        {
            return default;
        }

        var (tint, glow) = Mods.TryGetValue(cell, out var m) ? m : (0, 0);
        return new HullLook(block.Value, tint, glow, Shapes.TryGetValue(cell, out int shape) ? shape : 0);
    }

    /// <summary>Snapshots the design after the hull is complete and before the owner's edits (<see cref="Baseline"/>,
    /// <see cref="DesignForms"/>). A small part is decoration and no protected hull: its owner may take it out or build in its
    /// place, and it is never a hole to repair.</summary>
    internal void SnapshotDesign()
    {
        Baseline.Clear();
        Baseline.UnionWith(Cells.Keys.Where(c => Trim?.IsPart(c) != true));
        DesignForms.Clear();
        foreach (var kv in Shapes)
        {
            if (Trim?.IsPart(kv.Key) != true)
            {
                DesignForms[kv.Key] = (Get(kv.Key), kv.Value);
            }
        }
    }
}

/// <summary>What the owner of a ship has in and on it, as far as the trim must respect it (#4762).</summary>
internal sealed class ShipOwnerCells
{
    /// <summary>Every stored row of the ship's cell edits by cell, removed cells included. The cell of a door is empty.</summary>
    public Dictionary<Vector3i, HullLook> Rows { get; } = new();

    /// <summary>The cells of the owner's doors: three high. One of them may be hull (<see cref="ShipTrimOverlay"/> asks).</summary>
    public HashSet<Vector3i> DoorCells { get; } = new();

    /// <summary>The hull cells a poster, a sign or a frame hangs on.</summary>
    public HashSet<Vector3i> PosterWalls { get; } = new();

    /// <summary>The cells in front of them.</summary>
    public HashSet<Vector3i> PosterFronts { get; } = new();
}

/// <summary>
/// #4762: a ship's trim on its live hull. The trim is part of the design, never of a save: the hull is built plain, the trim
/// is laid over it, then the owner's edits. It gives way to what the owner did:
/// <list type="bullet">
/// <item>A trimmed cell beside one of the owner's own blocks or doors, or behind one of their posters, keeps the plain
/// form, so the block stands against a full side. The colour stays.</item>
/// <item>A small part is not there when such a block stands beside it or anywhere straight in front of it (it would be inside
/// a room of the owner's), when a poster hangs there, when the hull cell that holds it is gone, or when the owner ever touched
/// its cell. It is decoration, no hull: its owner may take it out and build in its place.</item>
/// <item>A stored cell that looks like the design did or does (a repair, before or after the trim came) is no block of the
/// owner's: the design's look counts.</item>
/// </list>
/// While the ship is up a trimmed cell only ever changes toward the plain form (<see cref="GiveWay"/>); the slope comes back
/// with the next build of the hull. Only a repair brings parts back at once (<see cref="PutPartsBack"/>).
/// </summary>
internal sealed class ShipTrimOverlay
{
    private readonly Dictionary<Vector3i, ShipTrimChange> _changes;

    /// <summary>The whole hull as it is without the trim.</summary>
    private readonly Dictionary<Vector3i, HullLook> _plain;

    /// <summary>The cells of small parts the owner changed: whatever is in them now is theirs.</summary>
    private readonly HashSet<Vector3i> _owned = new();

    private ShipTrimOverlay(IEnumerable<ShipTrimChange> changes, SpaceStructure plain)
    {
        _changes = changes.ToDictionary(c => c.Cell);
        _plain = plain.Cells.Keys.ToDictionary(c => c, plain.LookAt);
    }

    /// <summary>Lays <paramref name="trim"/> over the plain hull <paramref name="s"/> and keeps it on the structure. Null or
    /// a trim that changes nothing leaves the hull as it is.</summary>
    public static void Lay(SpaceStructure s, ShipTrim? trim, GameContent content, ShipOwnerCells? owner)
    {
        var changes = ShipTrims.Resolve(trim, content, s.LookAt);
        if (changes.Count == 0)
        {
            return;
        }

        var overlay = new ShipTrimOverlay(changes, s);
        s.Trim = overlay;
        owner ??= new ShipOwnerCells();
        var built = overlay.OwnerBlocks(owner);
        foreach (var change in changes)
        {
            if (!change.Part)
            {
                bool flat = Beside(change.Cell, built) || owner.PosterWalls.Contains(change.Cell);
                Write(s, change.Cell, flat ? change.Yielded : change.Trimmed);
                continue;
            }

            if (owner.Rows.ContainsKey(change.Cell))
            {
                overlay._owned.Add(change.Cell);
            }

            if (HasRoom(change, owner, built))
            {
                Write(s, change.Cell, change.Trimmed);
            }
        }
    }

    /// <summary>Whether the trim puts a small part into this cell (it may be gone, see the class summary).</summary>
    public bool IsPart(Vector3i cell) => _changes.TryGetValue(cell, out var c) && c.Part;

    /// <summary>Whether a small part of the trim is in this cell now. To the owner such a cell is free to build in, and it
    /// holds no block beside it.</summary>
    public bool HoldsPart(SpaceStructure s, Vector3i cell)
        => _changes.TryGetValue(cell, out var c) && c.Part && !_owned.Contains(cell) && s.LookAt(cell) == c.Trimmed;

    /// <summary>The small parts that are on the ship now. A livery may have painted them, so the dye does not count.</summary>
    public int PartsOn(SpaceStructure s)
        => _changes.Values.Count(c => c.Part && s.LookAt(c.Cell) is var now && now.Block == c.Trimmed.Block && now.Shape == c.Trimmed.Shape);

    /// <summary>Whether a stored cell only says what the design says there: a repair, written before or after the trim. What
    /// is stored for the cell of a part is always the owner's.</summary>
    public bool IsDesignRow(Vector3i cell, HullLook row)
        => !row.IsAir && _changes.TryGetValue(cell, out var c) && !c.Part && c.IsDesignLook(row);

    /// <summary>What a repaired cell is stored as: the plain hull's own look, which every later trim reads as "the design".
    /// A cell without a trim is stored as it is.</summary>
    public HullLook StoredLook(Vector3i cell, HullLook look) => IsDesignRow(cell, look) ? _changes[cell].Plain : look;

    /// <summary>The owner changed <paramref name="edited"/>. Built into: the trimmed cells beside it take the plain form, the
    /// parts it stands beside or in front of go. Emptied: the part it held goes too. Returns the cells that changed.</summary>
    public List<Vector3i> GiveWay(SpaceStructure s, Vector3i edited)
    {
        var now = s.LookAt(edited);
        bool door = ShipExtensionGeometry.PlacedDoorCovering(s, edited) is not null && (now.IsAir || HoldsPart(s, edited));
        if (!door && IsPart(edited))
        {
            _owned.Add(edited);
        }

        bool built = door || (!now.IsAir && !IsHull(edited, now));
        var changed = new List<Vector3i>();
        foreach (var c in _changes.Values)
        {
            bool beside = built && ShipExtensionGeometry.AirSteps.Any(d => c.Cell + d == edited);
            bool goes = c.Part
                ? !_owned.Contains(c.Cell) && (beside || (built && (c.Cell == edited || c.Faces(edited))) || (now.IsAir && c.Support == edited))
                : beside;
            if (goes && c.Yielded != c.Trimmed && s.LookAt(c.Cell) == c.Trimmed)
            {
                Write(s, c.Cell, c.Yielded);
                changed.Add(c.Cell);
            }
        }

        return changed;
    }

    /// <summary>After a repair: the parts whose hull cell stands again come back with it, by the rules of the next build.
    /// <paramref name="owner"/> is only asked for when a part is missing. Returns the cells that changed.</summary>
    public List<Vector3i> PutPartsBack(SpaceStructure s, System.Func<ShipOwnerCells> owner)
    {
        var missing = _changes.Values.Where(c => c.Part && !_owned.Contains(c.Cell) && s.Get(c.Cell).IsAir && !s.Get(c.Support).IsAir).ToList();
        if (missing.Count == 0)
        {
            return new List<Vector3i>();
        }

        var cells = owner();
        var built = OwnerBlocks(cells);
        missing.RemoveAll(c => !HasRoom(c, cells, built));
        missing.ForEach(c => Write(s, c.Cell, c.Trimmed));
        return missing.ConvertAll(c => c.Cell);
    }

    private static bool HasRoom(ShipTrimChange part, ShipOwnerCells owner, HashSet<Vector3i> built)
        => !owner.Rows.ContainsKey(part.Cell) && !built.Contains(part.Cell) && !Beside(part.Cell, built) && !built.Any(part.Faces)
            && !owner.PosterFronts.Contains(part.Cell) && !(owner.Rows.TryGetValue(part.Support, out var under) && under.IsAir);

    private static bool Beside(Vector3i cell, HashSet<Vector3i> built) => ShipExtensionGeometry.AirSteps.Any(d => built.Contains(cell + d));

    /// <summary>Whether a cell with this look is the ship's own hull, with or without its trim: a plate put back by hand is no
    /// block of the owner's.</summary>
    private bool IsHull(Vector3i cell, HullLook look)
        => IsDesignRow(cell, look) || (_plain.TryGetValue(cell, out var hull) && hull == look);

    /// <summary>The cells that hold a block or a door of the owner's own, the design's repaired cells left out.</summary>
    private HashSet<Vector3i> OwnerBlocks(ShipOwnerCells owner)
    {
        // A door fills only what is empty: one of its three cells may lie in the hull.
        var built = new HashSet<Vector3i>(owner.DoorCells.Where(c => owner.Rows.TryGetValue(c, out var row) ? row.IsAir : !_plain.ContainsKey(c)));
        built.UnionWith(owner.Rows.Where(r => !r.Value.IsAir && !IsHull(r.Key, r.Value)).Select(r => r.Key));
        return built;
    }

    private static void Write(SpaceStructure s, Vector3i cell, HullLook look)
        => s.Set(cell, new BlockId(look.Block), look.Tint, look.Glow, look.Shape);
}
