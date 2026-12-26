// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

public sealed partial class SpaceStructure
{
    /// <summary>#4669: the doors the ship's design came with, and how they hang in the hull as it is now. Null on
    /// everything that is no ship, and on a ship without a design door.</summary>
    internal HullHatches? Hatches { get; set; }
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

    /// <summary>The wall the hatch belongs to runs along X. Fixed by the design: a missing wall never turns the hatch.</summary>
    public bool AxisX { get; }

    /// <summary>The doorway the design leaves open, along the wall from <see cref="Design"/>.</summary>
    public int DesignLo { get; }
    public int DesignHi { get; }

    /// <summary>A door on open floor in the design itself (no wall beside it, none above): it hangs there regardless.</summary>
    public bool FreeStanding { get; set; }

    /// <summary>The player took this hatch out of the ship. It stays out until an energy door is hung in its doorway.</summary>
    public bool Taken { get; set; }

    /// <summary>The cell the hatch hangs at now, or null while it does not hang (taken out, or no doorway is left).</summary>
    public Vector3i? Cell { get; set; }

    /// <summary>The doorway it fills now, measured from <see cref="Cell"/>.</summary>
    public DoorProbe.Fit Fit { get; set; }

    /// <summary>The base cell <paramref name="step"/> cells along the wall from <paramref name="from"/>.</summary>
    public Vector3i Along(Vector3i from, int step)
        => AxisX ? new Vector3i(from.X + step, from.Y, from.Z) : new Vector3i(from.X, from.Y, from.Z + step);

    /// <summary>Whether the doorway the hatch fills now holds this cell: its width along the wall, three cells high.</summary>
    public bool Holds(Vector3i cell)
    {
        if (Cell is not { } at || cell.Y < at.Y || cell.Y > at.Y + 2)
        {
            return false;
        }

        int along = AxisX ? cell.X - at.X : cell.Z - at.Z;
        int across = AxisX ? cell.Z - at.Z : cell.X - at.X;
        return across == 0 && along >= Fit.Lo && along <= Fit.Hi;
    }
}

/// <summary>
/// The design doors of one ship and their doorways (#4669, a player report: "the door did not adapt to my rebuilt
/// ship"). A hatch used to be measured when the ship was parked and then stayed as it was, whatever happened to the hull
/// beside it. Now every cell written into the hull near a hatch measures it again (<see cref="CellChanged"/>), so a hull
/// edit, a repair, a hit and a rebuilt ship all follow the same rule:
/// <list type="bullet">
/// <item>The hatch fills the doorway between the blocks beside it, at most <see cref="DoorProbe.DefaultReach"/> cells to
/// each side. On a side without a block it reaches as far as the wall did, never out into the open.</item>
/// <item>When its own cell is walled up, it moves to the nearest part of the wall that is still open.</item>
/// <item>When no doorway is left — walled up, or nothing beside and above it any more — it does not hang. It is back as
/// soon as there is a doorway again.</item>
/// <item>A hatch the player took out stays out (<see cref="Take"/>), until an energy door is hung in its doorway
/// (<see cref="RehangAt"/>).</item>
/// </list>
/// <see cref="SpaceStructure.DoorCells"/> always lists exactly the doors that hang, so everybody who reads it (the doors
/// of the parked ship, the airtight check, the flight view's hatch) follows without knowing about any of this.
/// </summary>
internal sealed class HullHatches
{
    /// <summary>How far below the ship the note "this hatch was taken out" lies in the ship's cell edits (#4669). The note
    /// is an air edit with the owner's mark, on a cell no ship can ever have: a save without it reads as "hatch still
    /// there", and a server that does not know it only sees an empty cell far away from the hull. It cannot lie on the
    /// hatch's own cell, because a block built there later would overwrite it.</summary>
    private const int RecordDepth = 4096;

    /// <summary>The cells above a doorway's floor that may hold its lintel.</summary>
    private const int LintelHeight = 3;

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
            // The hatch may hang up to its reach beside its design cell, and measures its reach and one block more from there.
            const int Near = (DoorProbe.DefaultReach * 2) + 1;
            int along = h.AxisX ? cell.X - h.Design.X : cell.Z - h.Design.Z;
            int across = h.AxisX ? cell.Z - h.Design.Z : cell.X - h.Design.X;
            int up = cell.Y - h.Design.Y;
            // A self-built door reads its wall from the blocks on all four sides, so a cell in front of it counts too.
            int depth = h.SelfBuilt ? Near : 0;
            if (System.Math.Abs(along) <= Near && System.Math.Abs(across) <= depth && up >= -1 && up <= LintelHeight)
            {
                Sync();
                return;
            }
        }
    }

    /// <summary>Measures every hatch in the hull as it is now and brings the ship's door list in step.</summary>
    public void Sync()
    {
        bool changed = false;
        foreach (var h in _hatches)
        {
            var oldCell = h.Cell;
            var oldFit = h.Fit;
            h.Cell = Measure(h, out var fit);
            h.Fit = fit;
            if (oldCell == h.Cell && (h.Cell is null || SameFit(oldFit, fit)))
            {
                continue;
            }

            changed = true;
            _lost |= oldCell is not null && h.Cell is null && !h.Taken;
            Relist(oldCell, h.Cell);
        }

        if (changed)
        {
            Changed = true;
            _hull.Revision++;
        }
    }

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
        hatch.Taken = true;
        Sync();
    }

    /// <summary>Hangs a hatch the player took out again, when <paramref name="cell"/> is a floor cell of its doorway. Null
    /// when no taken hatch belongs there.</summary>
    public HullHatch? RehangAt(Vector3i cell)
    {
        foreach (var h in _hatches)
        {
            if (!h.Taken)
            {
                continue;
            }

            h.Taken = false;
            if (Measure(h, out var fit) is { } at && at.Y == cell.Y)
            {
                h.Cell = at;
                h.Fit = fit;
                if (h.Holds(cell))
                {
                    h.Cell = null; // so that Sync sees it come back
                    Sync();
                    return h;
                }

                h.Cell = null;
            }

            h.Taken = true;
        }

        return null;
    }

    /// <summary>The cell the note "this hatch was taken out" is stored at.</summary>
    public static Vector3i RecordCell(HullHatch hatch) => new(hatch.Design.X, hatch.Design.Y - RecordDepth, hatch.Design.Z);

    /// <summary>True when a stored cell edit is a hatch note and no cell of the ship.</summary>
    public static bool IsRecord(Vector3i cell) => cell.Y <= -RecordDepth / 2;

    /// <summary>Reads a hatch note back. A note of a door the design no longer has is ignored.</summary>
    public void LoadRecord(Vector3i record, bool taken)
    {
        foreach (var h in _hatches)
        {
            if (!h.SelfBuilt && RecordCell(h) == record)
            {
                h.Taken = taken;
                Sync();
            }
        }
    }

    // ---------------------------------------------------------------- measuring

    private static bool SameFit(DoorProbe.Fit a, DoorProbe.Fit b) => a.Lo == b.Lo && a.Hi == b.Hi && a.AxisX == b.AxisX;

    /// <summary>How a design door hangs by the shared door rule: the rear wall runs along X, any other wall is probed.</summary>
    private DoorProbe.Fit Probe(Vector3i d)
        => DoorProbe.Measure((x, y, z) => !_hull.Get(new Vector3i(x, y, z)).IsAir, d.X, d.Y, d.Z, d.Z == 0 ? true : null);

    /// <summary>Where the hatch hangs in the hull as it is now, and the doorway it fills there; null = nowhere.</summary>
    private Vector3i? Measure(HullHatch h, out DoorProbe.Fit fit)
    {
        fit = default;
        if (h.SelfBuilt)
        {
            fit = Probe(h.Design);
            return h.Design;
        }

        if (h.Taken)
        {
            return null;
        }

        // Its own cell first; when that is walled up, the nearest open part of the wall (the wider one of two as near).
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
                fit = doorway;
                return h.Along(h.Design, at);
            }
        }

        return null;
    }

    /// <summary>The doorway of the hatch at a cell of its wall, or null when there is none to hang in.</summary>
    private DoorProbe.Fit? Doorway(HullHatch h, int step)
    {
        var at = h.Along(h.Design, step);
        if (Filled(at))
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
