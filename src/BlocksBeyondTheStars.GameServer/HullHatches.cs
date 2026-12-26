// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

public sealed partial class SpaceStructure
{
    /// <summary>#4669: the doors the ship's design came with, and how they hang in the hull as it is now. Null on
    /// everything that is no ship, and on a ship without a design door.</summary>
    internal HullHatches? Hatches { get; set; }
}

/// <summary>Where the owner of a ship wants one of its own doors (#4669), as the note in the ship's cell edits says.</summary>
internal enum HatchNote
{
    /// <summary>No note: the hull decides (<see cref="HullHatches"/>).</summary>
    None,

    /// <summary>The owner hung it in an opening of their choice; it hangs there or nowhere.</summary>
    Hung,

    /// <summary>The owner took it out: it stays out until an energy door is hung.</summary>
    Out,

    /// <summary>The note v2026.12.27 wrote. The hatch could only be taken out of its old doorway then, so it stays out of
    /// that one alone and may hang in an opening further out.</summary>
    OutOfRearWall,
}

/// <summary>A doorway in the hull: the cell its door hangs at, and how far it reaches along the wall from there.</summary>
internal readonly record struct HatchDoorway(Vector3i Cell, DoorProbe.Fit Fit)
{
    /// <summary>Whether the doorway holds this cell: its width along the wall, three cells high.</summary>
    public bool Holds(Vector3i cell)
    {
        int along = Fit.AxisX ? cell.X - Cell.X : cell.Z - Cell.Z;
        int across = Fit.AxisX ? cell.Z - Cell.Z : cell.X - Cell.X;
        return across == 0 && along >= Fit.Lo && along <= Fit.Hi && cell.Y >= Cell.Y && cell.Y <= Cell.Y + 2;
    }
}

/// <summary>
/// One door of a ship's design (#4669). On a ready-made ship it is the rear hatch or a door between two cabins; on a
/// self-built ship it is a door block of the player's own design.
/// </summary>
internal sealed class HullHatch
{
    public HullHatch(Vector3i design, bool selfBuilt, DoorProbe.Fit fit)
    {
        Design = design;
        SelfBuilt = selfBuilt;
        Fit = fit;
        AxisX = fit.AxisX;
        DesignLo = fit.Lo;
        DesignHi = fit.Hi;
        Cell = design;
    }

    /// <summary>The cell the design puts the door in. It names the hatch for good, wherever it hangs now.</summary>
    public Vector3i Design { get; }

    /// <summary>A door block of a self-built ship: it hangs as long as the block is in the design, on its own cell.</summary>
    public bool SelfBuilt { get; }

    /// <summary>The wall of the design the hatch belongs to runs along X. A missing wall never turns the hatch.</summary>
    public bool AxisX { get; }

    /// <summary>The doorway the design leaves open, along the wall from <see cref="Design"/>.</summary>
    public int DesignLo { get; }
    public int DesignHi { get; }

    /// <summary>A door on open floor in the design itself (no wall beside it, none above): it hangs there regardless.</summary>
    public bool FreeStanding { get; set; }

    /// <summary>The way out: the step along which the design's doorway looks straight into space. Null for a door between
    /// two cabins, which never leaves its wall.</summary>
    public Vector3i? Out { get; set; }

    /// <summary>The design's own blocks in the hatch's wall, on its floor row. Engines and wings beside the design box are
    /// no wall.</summary>
    public List<(Vector3i Cell, BlockId Block)> Wall { get; } = new();

    /// <summary>Where the owner wants the hatch.</summary>
    public HatchNote Note { get; set; }

    /// <summary>With <see cref="HatchNote.Hung"/>: a floor cell of the opening, and the axis of its wall.</summary>
    public Vector3i HungCell { get; set; }
    public bool HungAxisX { get; set; }

    /// <summary>The cell the hatch hangs at now, or null while it does not hang (taken out, or no doorway is left).</summary>
    public Vector3i? Cell { get; set; }

    /// <summary>The doorway it fills now, measured from <see cref="Cell"/>.</summary>
    public DoorProbe.Fit Fit { get; set; }

    /// <summary>The base cell <paramref name="step"/> cells along the wall from <paramref name="from"/>.</summary>
    public Vector3i Along(Vector3i from, int step)
        => AxisX ? new Vector3i(from.X + step, from.Y, from.Z) : new Vector3i(from.X, from.Y, from.Z + step);

    /// <summary>Whether the doorway the hatch fills now holds this cell.</summary>
    public bool Holds(Vector3i cell) => Cell is { } at && new HatchDoorway(at, Fit).Holds(cell);
}

/// <summary>
/// The design doors of one ship and their doorways (#4669, a player report: "the door did not adapt to my rebuilt
/// ship"). A hatch used to be measured when the ship was parked and then stayed as it was, whatever happened to the hull
/// beside it. Now every cell written into the hull near a hatch measures it again (<see cref="CellChanged"/>), so a hull
/// edit, a repair, a hit and a rebuilt ship (its stored edits as a whole) all follow the same rule:
/// <list type="bullet">
/// <item>The hatch fills the doorway between the blocks beside it, at most <see cref="DoorProbe.DefaultReach"/> cells to
/// each side. On a side without a block it reaches as far as the wall did, never out into the open.</item>
/// <item>When its own cell is walled up, it moves to the nearest part of the wall that is still open.</item>
/// <item>When no doorway is left — walled up, or nothing beside and above it any more — it does not hang. It is back as
/// soon as there is a doorway again.</item>
/// <item>When the rear wall of the design is gone altogether, the hatch hangs in the outermost framed opening straight
/// behind it that it makes airtight: the player built the ship further out (<see cref="Outer"/>). A stern rebuilt in
/// other blocks keeps it, when the room behind has a door of its own or none is worth closing.</item>
/// <item>A hatch the player took out stays out (<see cref="Take"/>), until an energy door is hung in its doorway or in any
/// other framed opening more than one cell wide (<see cref="RehangAt"/>). It then hangs there or nowhere.</item>
/// </list>
/// <see cref="SpaceStructure.DoorCells"/> always lists exactly the doors that hang, so everybody who reads it (the doors
/// of the parked ship, the airtight check, the flight view's hatch) follows without knowing about any of this.
/// </summary>
internal sealed class HullHatches
{
    /// <summary>How far below the ship the note about a hatch (<see cref="HatchNote"/>) lies in the ship's cell edits
    /// (#4669). The note is an air edit on a cell no ship can ever have: a save without it reads as "hatch still there",
    /// and a server that does not know it only sees an empty cell far away from the hull. It cannot lie on the hatch's own
    /// cell, because a block built there later would overwrite it.</summary>
    private const int RecordDepth = 4096;

    /// <summary>The tint of a "taken out" note since the hatch can leave its wall; v2026.12.27 wrote 0.</summary>
    private const int OutMark = 1;

    /// <summary>The bits and the offset of one coordinate of the cell a <see cref="HatchNote.Hung"/> note names.</summary>
    private const int CellBits = 10;
    private const int CellOffset = 1 << (CellBits - 1);

    /// <summary>The cells above a doorway's floor that may hold its lintel.</summary>
    private const int LintelHeight = 3;

    /// <summary>The widest opening the hatch fills: its reach to both sides of the middle.</summary>
    private const int MaxWidth = (DoorProbe.DefaultReach * 2) + 1;

    /// <summary>How far the floor of an opening may lie below the cell it is measured from — a click at any height of it.</summary>
    private const int MaxDrop = 2;

    private readonly SpaceStructure _hull;
    private readonly List<HullHatch> _hatches = new();

    private HullHatches(SpaceStructure hull) => _hull = hull;

    /// <summary>True when a hatch hangs differently than at the last <see cref="TakeChanges"/>.</summary>
    public bool Changed { get; private set; }

    private bool _lost;

    /// <summary>The server time from which on a hatch may be taken out. A mining button still held on the block that just
    /// left the doorway hits the hatch that comes back in its place — that is no wish to take the hatch out.</summary>
    public double TakeableFrom { get; set; }

    /// <summary>Notes the doors of a ship's design. Call once, when the design is complete and before the player's edits
    /// are laid over it.</summary>
    public static void Adopt(SpaceStructure hull)
    {
        hull.Hatches = null;
        if (hull.DoorCells.Count == 0)
        {
            return;
        }

        var set = new HullHatches(hull);
        foreach (var d in hull.DoorCells)
        {
            var fit = set.Probe(d);
            var hatch = new HullHatch(d, hull.DoorKinds.ContainsKey(d), fit);
            hatch.FreeStanding = !set.Framed(hatch, d, fit.Lo, fit.Hi);
            set._hatches.Add(hatch);
        }

        foreach (var hatch in set._hatches)
        {
            hatch.Out = hatch.SelfBuilt || hatch.FreeStanding ? null : set.WayOut(hatch);
            set.NoteWall(hatch);
        }

        hull.Hatches = set;
    }

    /// <summary>The hatch that hangs at this cell (an entry of <see cref="SpaceStructure.DoorCells"/>), or null.</summary>
    public HullHatch? At(Vector3i cell)
    {
        foreach (var h in _hatches)
        {
            if (h.Cell is { } at && at == cell)
            {
                return h;
            }
        }

        return null;
    }

    /// <summary>The hatch of a ready-made ship whose doorway holds the cell, or null.</summary>
    public HullHatch? Holding(Vector3i cell)
    {
        foreach (var h in _hatches)
        {
            if (!h.SelfBuilt && h.Holds(cell))
            {
                return h;
            }
        }

        return null;
    }

    /// <summary>A cell of the hull was written: the hatches are measured again when it lies in reach of one.</summary>
    public void CellChanged(Vector3i cell)
    {
        foreach (var h in _hatches)
        {
            if (Concerns(h, cell))
            {
                Sync();
                return;
            }
        }
    }

    private bool Concerns(HullHatch h, Vector3i cell)
    {
        int up = cell.Y - h.Design.Y;
        if (h.Out is not null && ((up >= -1 - MaxDrop && up <= LintelHeight) || WallGone(h)))
        {
            return true; // the outer wall may stand anywhere behind the hatch, and a hole anywhere lets the air out
        }

        if (h.Note == HatchNote.Hung && cell.Y >= h.HungCell.Y - 1 && cell.Y <= h.HungCell.Y + LintelHeight)
        {
            return true;
        }

        // The hatch may hang up to its reach beside its design cell, and measures its reach and one block more from there.
        const int Near = (DoorProbe.DefaultReach * 2) + 1;
        int along = h.AxisX ? cell.X - h.Design.X : cell.Z - h.Design.Z;
        int across = h.AxisX ? cell.Z - h.Design.Z : cell.X - h.Design.X;
        // A self-built door reads its wall from the blocks on all four sides, so a cell in front of it counts too.
        int depth = h.SelfBuilt ? Near : 0;
        return System.Math.Abs(along) <= Near && System.Math.Abs(across) <= depth && up >= -1 && up <= LintelHeight;
    }

    /// <summary>Measures every hatch in the hull as it is now and brings the ship's door list in step. Where they hung before
    /// does not count: a flying ship and the same ship built again from its edits have the same doors.</summary>
    public void Sync()
    {
        var before = _hatches.ConvertAll(h => (h.Cell, h.Fit));
        _hatches.ForEach(h => h.Cell = null);
        foreach (var h in _hatches.OrderBy(Turn))
        {
            var doorway = Measure(h);
            h.Cell = doorway?.Cell;
            h.Fit = doorway?.Fit ?? default;
        }

        bool changed = false;
        for (int i = 0; i < _hatches.Count; i++)
        {
            var h = _hatches[i];
            var (oldCell, oldFit) = before[i];
            if (oldCell == h.Cell && (h.Cell is null || SameFit(oldFit, h.Fit)))
            {
                continue;
            }

            changed = true;
            _lost |= oldCell is not null && h.Cell is null && h.Note != HatchNote.Out;
            Relist(oldCell, h.Cell);
        }

        if (changed)
        {
            Changed = true;
            _hull.Revision++;
        }
    }

    /// <summary>The order the hatches take their places in, each going round the ones before it: where the owner hung one, then
    /// the doors between cabins, last the rear hatch, which finds its place by itself.</summary>
    private static int Turn(HullHatch h) => h.Note == HatchNote.Hung ? 0 : h.Out is null ? 1 : 2;

    /// <summary>Clears the change mark; true when a hatch the player did not take out is gone since the last call.</summary>
    public bool TakeChanges()
    {
        bool lost = _lost;
        Changed = false;
        _lost = false;
        return lost;
    }

    /// <summary>The player takes the hatch out of the ship.</summary>
    public void Take(HullHatch hatch)
    {
        hatch.Note = HatchNote.Out;
        Sync();
    }

    /// <summary>The player hangs an energy door at <paramref name="cell"/> (any height of an opening): a hatch that does not
    /// hang is back, in its own doorway or in the framed opening the cell belongs to, and fills it whole. Null when no
    /// hatch is missing, or the opening is only one cell wide: an ordinary door closes that. <paramref name="axisX"/> is
    /// the wall an ordinary door would hang in, for a cell that is framed both ways.</summary>
    public HullHatch? RehangAt(Vector3i cell, bool axisX)
    {
        static bool Missing(HullHatch h) => !h.SelfBuilt && h.Cell is null;

        foreach (var h in _hatches)
        {
            if (Missing(h) && Outer(h) is null && DesignDoorway(h) is { } own && own.Holds(cell))
            {
                h.Note = HatchNote.None;
                Sync();
                return h;
            }
        }

        // One the owner took out goes first, then one that lost its doorway.
        var missing = _hatches.Find(h => Missing(h) && h.Note != HatchNote.None) ?? _hatches.Find(Missing);
        if (missing is null || ChosenOpening(missing, cell, axisX) is not { } opening)
        {
            return null;
        }

        missing.Note = HatchNote.Hung;
        missing.HungCell = opening.Cell;
        missing.HungAxisX = opening.Fit.AxisX;
        Sync();
        return missing;
    }

    /// <summary>The cell the note about a hatch is stored at.</summary>
    public static Vector3i RecordCell(HullHatch hatch) => new(hatch.Design.X, hatch.Design.Y - RecordDepth, hatch.Design.Z);

    /// <summary>True when a stored cell edit is a hatch note and no cell of the ship.</summary>
    public static bool IsRecord(Vector3i cell) => cell.Y <= -RecordDepth / 2;

    /// <summary>The note about a hatch as the shape and tint of its row: taken out, hung along X or Z at a cell, or none.</summary>
    public static (int Shape, int Tint) Record(HullHatch hatch) => hatch.Note switch
    {
        HatchNote.None => (0, 0),
        HatchNote.Hung => (
            hatch.HungAxisX ? ShipExtensionGeometry.PlacedDoorAxisX : ShipExtensionGeometry.PlacedDoorAxisZ,
            ((hatch.HungCell.X + CellOffset) << (2 * CellBits)) | ((hatch.HungCell.Y + CellOffset) << CellBits) | (hatch.HungCell.Z + CellOffset)),
        _ => (ShipExtensionGeometry.OwnerRemovedMark, OutMark),
    };

    /// <summary>Reads a hatch note back; <see cref="Sync"/> then hangs the hatch. A note of a door the design no longer has
    /// is ignored.</summary>
    public void LoadRecord(Vector3i record, int shape, int tint)
    {
        const int Mask = (1 << CellBits) - 1;
        foreach (var h in _hatches)
        {
            if (h.SelfBuilt || RecordCell(h) != record)
            {
                continue;
            }

            h.Note = shape switch
            {
                ShipExtensionGeometry.OwnerRemovedMark => tint == OutMark ? HatchNote.Out : HatchNote.OutOfRearWall,
                ShipExtensionGeometry.PlacedDoorAxisX or ShipExtensionGeometry.PlacedDoorAxisZ => HatchNote.Hung,
                _ => HatchNote.None,
            };
            h.HungAxisX = shape == ShipExtensionGeometry.PlacedDoorAxisX;
            h.HungCell = new Vector3i(
                ((tint >> (2 * CellBits)) & Mask) - CellOffset, ((tint >> CellBits) & Mask) - CellOffset, (tint & Mask) - CellOffset);
        }
    }

    // ---------------------------------------------------------------- measuring

    private static bool SameFit(DoorProbe.Fit a, DoorProbe.Fit b) => a.Lo == b.Lo && a.Hi == b.Hi && a.AxisX == b.AxisX;

    /// <summary>How a design door hangs by the shared door rule: the rear wall runs along X, any other wall is probed.</summary>
    private DoorProbe.Fit Probe(Vector3i d)
        => DoorProbe.Measure((x, y, z) => !_hull.Get(new Vector3i(x, y, z)).IsAir, d.X, d.Y, d.Z, d.Z == 0 ? true : null);

    /// <summary>Where the hatch hangs in the hull as it is now, and the doorway it fills there; null = nowhere.</summary>
    private HatchDoorway? Measure(HullHatch h)
    {
        if (h.SelfBuilt)
        {
            return new HatchDoorway(h.Design, Probe(h.Design));
        }

        return h.Note switch
        {
            HatchNote.Out => null,
            HatchNote.OutOfRearWall => Outer(h),
            HatchNote.Hung => Opening(h, h.HungCell, h.HungAxisX),
            _ => Outer(h) ?? DesignDoorway(h),
        };
    }

    /// <summary>The doorway of the hatch in its own wall: its own cell first; when that is walled up, the nearest open part
    /// of the wall (the wider one of two as near).</summary>
    private HatchDoorway? DesignDoorway(HullHatch h)
    {
        for (int step = 0; step <= DoorProbe.DefaultReach; step++)
        {
            int at = -step;
            var found = Doorway(h, -step);
            if (step > 0 && Doorway(h, step) is { } other && other.Width > (found?.Width ?? 0f))
            {
                at = step;
                found = other;
            }

            if (found is { } doorway)
            {
                return new HatchDoorway(h.Along(h.Design, at), doorway);
            }
        }

        return null;
    }

    /// <summary>Where the hatch hangs once nothing of the rear wall is left (a second report behind #4669: the ship was
    /// built out at the stern, with the opening in its new outer wall): in the outermost framed opening straight behind it
    /// that makes the ship airtight. A roofed deck outside the outer wall has a frame too, but keeps no air in. Null = in
    /// its own wall, which may stand again in other blocks (<see cref="StandsAsWall"/>): the hatch stays there when the
    /// room behind already has a door of its own, or cannot be closed anyway.</summary>
    private HatchDoorway? Outer(HullHatch h)
    {
        if (h.Out is not { } step || !WallGone(h))
        {
            return null;
        }

        var openings = OuterOpenings(h, step);
        bool stern = DesignDoorway(h) is { } own && StandsAsWall(h, own, step);
        bool closedWithoutIt = false;
        foreach (var opening in openings)
        {
            // Side walls that run on past it frame every row of a hall, and the row in front of a stern that stands is no
            // wall either: with a hole in the hull such a row may still keep some air in, but the hatch does not jump there.
            bool wall = (opening == openings[0] || EndsOutward(h, opening, step))
                && !(stern && IsNextRow(h.Design + step, opening.Cell, h.AxisX));
            if (!Leaks(h, opening, step, hung: false))
            {
                closedWithoutIt = true;
            }
            else if (wall && !Leaks(h, opening, step, hung: true))
            {
                return opening;
            }
        }

        if (openings.Count == 0 || (h.Note == HatchNote.None && stern)
            || (closedWithoutIt && (h.Note == HatchNote.OutOfRearWall || Filled(h.Design))))
        {
            return null;
        }

        // The hull has a hole somewhere, or doors of the player's own keep the air in: the outer wall, not a deck's posts.
        int outer = openings.FindIndex(o => EndsOutward(h, o, step) && Attached(h, o, step));
        return openings[System.Math.Max(0, outer)];
    }

    private static bool IsNextRow(Vector3i row, Vector3i cell, bool axisX) => axisX ? cell.Z == row.Z : cell.X == row.X;

    /// <summary>The framed openings straight behind the hatch that look into space, the outermost first. A railing one
    /// block high frames no doorway.</summary>
    private List<HatchDoorway> OuterOpenings(HullHatch h, Vector3i step)
    {
        var (min, max) = ShipExtensionGeometry.CellExtents(_hull);
        var c = h.Design;
        while (InBox(c + step, min, max))
        {
            c += step;
        }

        var found = new List<HatchDoorway>();
        for (; c != h.Design; c -= step)
        {
            if (Opening(h, c, h.AxisX) is { } opening && Jambs(h, opening).All(High) && LooksOut(h, opening, step, min, max))
            {
                found.Add(opening);
            }
        }

        return found;
    }

    private static Vector3i[] Jambs(HullHatch h, HatchDoorway d) => new[] { h.Along(d.Cell, d.Fit.Lo - 1), h.Along(d.Cell, d.Fit.Hi + 1) };

    /// <summary>Whether a column is closed as high as somebody who walks into it.</summary>
    private bool High(Vector3i foot) => Filled(foot) && Filled(new Vector3i(foot.X, foot.Y + 1, foot.Z));

    /// <summary>Whether a doorway sits in a wall across the ship: the wall at both ends of it does not run on outward.</summary>
    private bool EndsOutward(HullHatch h, HatchDoorway d, Vector3i step)
        => Jambs(h, d) is var ends && Ends(ends[0], h.Along(ends[0], -1), step) && Ends(ends[1], h.Along(ends[1], 1), step);

    /// <summary>Whether the wall ends outward at the block beside a doorway, or else at the next one along the wall: an engine or
    /// a deck's side wall may stand right in front of the first. What sticks out sideways from a hall's side wall is no wall
    /// across the ship: followed inward, it ends before the side wall does.</summary>
    private bool Ends(Vector3i jamb, Vector3i beside, Vector3i step)
    {
        if (!High(jamb) || !High(jamb + step))
        {
            return High(jamb);
        }

        if (!High(beside) || High(beside + step))
        {
            return false;
        }

        while (High(jamb) && High(beside))
        {
            jamb -= step;
            beside -= step;
        }

        return !High(jamb);
    }

    /// <summary>Whether the blocks at both ends of a doorway belong to a wall, beside them or further in. Posts do not.</summary>
    private bool Attached(HullHatch h, HatchDoorway d, Vector3i step)
        => Jambs(h, d) is var ends && (High(ends[0] - step) || High(h.Along(ends[0], -1))) && (High(ends[1] - step) || High(h.Along(ends[1], 1)));

    /// <summary>Whether the hatch's own doorway sits in a wall again, of whatever blocks: each end stands where the design had
    /// its wall, or does not run on outward.</summary>
    private bool StandsAsWall(HullHatch h, HatchDoorway d, Vector3i step)
        => EndsOutward(h, d, step) || Jambs(h, d).All(j => High(j) && (!High(j + step) || h.Wall.Exists(w => w.Cell == j)));

    /// <summary>Whether the air behind an opening gets out of the ship, with or without the hatch hanging there. Any block
    /// keeps it in: a grille or a slab makes no other opening the right one.</summary>
    private bool Leaks(HullHatch h, HatchDoorway opening, Vector3i step, bool hung)
    {
        var (min, max) = ShipExtensionGeometry.CellExtents(_hull);
        var seen = new HashSet<Vector3i>();
        var next = new Queue<Vector3i>();
        void Reach(Vector3i c)
        {
            if (!(hung && opening.Holds(c)) && !Closed(h, c) && seen.Add(c))
            {
                next.Enqueue(c);
            }
        }

        for (int w = opening.Fit.Lo; w <= opening.Fit.Hi; w++)
        {
            var behind = h.Along(opening.Cell, w) - step;
            for (int dy = 0; dy <= 2; dy++)
            {
                Reach(new Vector3i(behind.X, behind.Y + dy, behind.Z)); // a rug or a crate may lie on the floor
            }
        }

        if (next.Count == 0)
        {
            return true; // nothing behind it
        }

        while (next.Count > 0)
        {
            var c = next.Dequeue();
            if (!InBox(c, min, max) || c.Y < min.Y || c.Y > max.Y)
            {
                return true;
            }

            foreach (var d in ShipExtensionGeometry.AirSteps)
            {
                Reach(c + d);
            }
        }

        return false;
    }

    /// <summary>Whether a straight line from any cell of the opening leaves the ship, as in
    /// <see cref="ShipExtensionGeometry.ShipHatchCells"/>: an outer wall closes the view, a rug or a railing on the deck
    /// outside does not. Neither do the player's own doors, which are a way out — but a hatch that was once taken out does
    /// not come back behind an opening its owner closed with them.</summary>
    private bool LooksOut(HullHatch h, HatchDoorway opening, Vector3i step, Vector3i min, Vector3i max)
    {
        bool Shut(Vector3i c) => h.Note == HatchNote.OutOfRearWall ? Closed(h, c) : !_hull.Get(c).IsAir || HeldByOther(h, c);

        for (int w = opening.Fit.Lo; w <= opening.Fit.Hi; w++)
        {
            for (int dy = 0; dy <= 2; dy++)
            {
                var foot = h.Along(opening.Cell, w);
                var c = new Vector3i(foot.X, foot.Y + dy, foot.Z);
                while (InBox(c, min, max) && !Shut(c))
                {
                    c += step;
                }

                if (!InBox(c, min, max))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool InBox(Vector3i c, Vector3i min, Vector3i max) => c.X >= min.X && c.X <= max.X && c.Z >= min.Z && c.Z <= max.Z;

    private void NoteWall(HullHatch h)
    {
        for (int i = 0; i < (h.AxisX ? _hull.Width : _hull.Length); i++)
        {
            var c = h.AxisX ? new Vector3i(i, h.Design.Y, h.Design.Z) : new Vector3i(h.Design.X, h.Design.Y, i);
            if (_hull.Get(c) is { IsAir: false } block)
            {
                h.Wall.Add((c, block));
            }
        }
    }

    /// <summary>Whether none of the design's own blocks stands any more in the hatch's wall, on its floor row. Any other
    /// block there is furniture: the row is the middle of a hall now. A roof or side walls around the empty place frame a
    /// doorway for <see cref="Framed"/>, but the hatch would hang in the middle of that hall.</summary>
    private bool WallGone(HullHatch h) => h.Wall.Count > 0 && h.Wall.TrueForAll(w => _hull.Get(w.Cell) != w.Block);

    /// <summary>The step along which a door of the untouched design looks straight into space, or null. The inner door of a
    /// ship may stand in line with its hatch: that one closes its view.</summary>
    private Vector3i? WayOut(HullHatch h)
    {
        var (min, max) = ShipExtensionGeometry.CellExtents(_hull);
        foreach (int dir in new[] { -1, 1 })
        {
            var step = h.AxisX ? new Vector3i(0, 0, dir) : new Vector3i(dir, 0, 0);
            var c = h.Design;
            while (InBox(c, min, max) && !Closed(h, c))
            {
                c += step;
            }

            if (!InBox(c, min, max))
            {
                return step;
            }
        }

        return null;
    }

    /// <summary>The opening the player means with an energy door at a cell: along the wall an ordinary door would hang in,
    /// else along the other one. Null when the cell is a one-cell opening one way or the other.</summary>
    private HatchDoorway? ChosenOpening(HullHatch h, Vector3i cell, bool axisX)
    {
        var first = Opening(h, cell, axisX);
        var second = Opening(h, cell, !axisX);
        return first is { Fit.Width: <= 1f } || second is { Fit.Width: <= 1f } ? null : first ?? second;
    }

    /// <summary>The framed opening a cell belongs to, measured from the floor below it: open cells between a block at each
    /// end, with a floor under and a lintel over every one. The door hangs in its middle. Null when there is none, when it
    /// is wider than <see cref="MaxWidth"/>, or when another door of the ship already fills it.</summary>
    private HatchDoorway? Opening(HullHatch h, Vector3i from, bool axisX)
    {
        var floor = from;
        while (!Closed(h, floor) && !HasFloor(floor))
        {
            floor = new Vector3i(floor.X, floor.Y - 1, floor.Z);
            if (from.Y - floor.Y > MaxDrop)
            {
                return null;
            }
        }

        Vector3i At(int w) => axisX ? new Vector3i(floor.X + w, floor.Y, floor.Z) : new Vector3i(floor.X, floor.Y, floor.Z + w);
        bool Part(int w) => !Closed(h, At(w)) && HasFloor(At(w)) && HasLintel(At(w));

        if (!Part(0))
        {
            return null;
        }

        int lo = 0, hi = 0;
        while (hi - lo < MaxWidth && Part(lo - 1))
        {
            lo--;
        }

        while (hi - lo < MaxWidth && Part(hi + 1))
        {
            hi++;
        }

        if (hi - lo >= MaxWidth || !Filled(At(lo - 1)) || !Filled(At(hi + 1)))
        {
            return null;
        }

        int middle = lo + ((hi - lo) / 2);
        var cell = At(middle);
        return Filled(new Vector3i(cell.X, cell.Y + 1, cell.Z)) // too low to walk through
            ? null
            : new HatchDoorway(cell, new DoorProbe.Fit(axisX, lo - middle, hi - middle, hasJamb: true));
    }

    private bool HasFloor(Vector3i c) => !_hull.Get(new Vector3i(c.X, c.Y - 1, c.Z)).IsAir;

    /// <summary>A block, a door the player hung, or the doorway another door of the design fills.</summary>
    private bool Closed(HullHatch h, Vector3i c) => Filled(c) || HeldByOther(h, c);

    private bool HeldByOther(HullHatch h, Vector3i c) => _hatches.Exists(o => o != h && !o.SelfBuilt && o.Holds(c));

    /// <summary>The doorway of the hatch at a cell of its wall, or null when there is none to hang in.</summary>
    private DoorProbe.Fit? Doorway(HullHatch h, int step)
    {
        var at = h.Along(h.Design, step);
        if (Closed(h, at))
        {
            return null;
        }

        // Away from its own cell it only takes what was wall or doorway in the design, high enough to walk through.
        if (step != 0 && (!InWall(h, at) || Filled(new Vector3i(at.X, at.Y + 1, at.Z))))
        {
            return null;
        }

        int lo = -Reach(h, at, -1), hi = Reach(h, at, 1);
        return (step == 0 && h.FreeStanding) || Framed(h, at, lo, hi)
            ? new DoorProbe.Fit(h.AxisX, lo, hi, hasJamb: true)
            : null;
    }

    /// <summary>How many cells the doorway runs on in one direction: up to the next block, or — with no block in reach —
    /// as far as the wall did, or a lintel still does.</summary>
    private int Reach(HullHatch h, Vector3i at, int dir)
    {
        int wall = 0;
        bool floored = true;
        for (int step = 1; step <= DoorProbe.DefaultReach; step++)
        {
            var c = h.Along(at, dir * step);
            if (Filled(c))
            {
                return floored ? step - 1 : wall;
            }

            bool held = InWall(h, c) || HasLintel(c);
            if (held && wall == step - 1)
            {
                wall = step;
            }

            floored &= held || Filled(new Vector3i(c.X, c.Y - 1, c.Z));
        }

        return wall;
    }

    /// <summary>Whether anything still makes this a doorway: a block beside it, or a lintel above it.</summary>
    private bool Framed(HullHatch h, Vector3i at, int lo, int hi)
    {
        if (Filled(h.Along(at, lo - 1)) || Filled(h.Along(at, hi + 1)))
        {
            return true;
        }

        for (int step = lo; step <= hi; step++)
        {
            if (HasLintel(h.Along(at, step)))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasLintel(Vector3i c)
    {
        for (int dy = 1; dy <= LintelHeight; dy++)
        {
            if (Filled(new Vector3i(c.X, c.Y + dy, c.Z)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the design has its wall (or this hatch's own doorway) at a floor cell of the hatch's wall.</summary>
    private bool InWall(HullHatch h, Vector3i c)
    {
        int along = h.AxisX ? c.X - h.Design.X : c.Z - h.Design.Z;
        return (along >= h.DesignLo && along <= h.DesignHi) || _hull.Baseline.Contains(c);
    }

    /// <summary>A block, or a door the player hung: both end a doorway.</summary>
    private bool Filled(Vector3i c) => !_hull.Get(c).IsAir || ShipExtensionGeometry.PlacedDoorCovering(_hull, c) is not null;

    /// <summary>Moves one entry of the ship's door list. A cell the player hung their own door in stays theirs.</summary>
    private void Relist(Vector3i? from, Vector3i? to)
    {
        int index = from is { } old && !_hull.PlacedDoorAxes.ContainsKey(old) ? _hull.DoorCells.IndexOf(old) : -1;
        if (to is { } cell)
        {
            if (index >= 0)
            {
                _hull.DoorCells[index] = cell;
            }
            else
            {
                _hull.DoorCells.Add(cell);
            }
        }
        else if (index >= 0)
        {
            _hull.DoorCells.RemoveAt(index);
        }
    }
}
