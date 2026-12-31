// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4890: the look of the small ships parked inside a giant ship (<see cref="StructureTemplate.ParkedShips"/>). The template holds
/// their plain hulls; this lays each ship's own trim (<see cref="ShipTrims"/>) over them and marks their engine blocks
/// (<see cref="StandingShipEngines"/>, #4891). Planned from the INTACT ship and laid over the finished wreck as the very last step,
/// so the rooms, the ruin, the markers and every random draw come out exactly as without it.
/// A wreck in a world from before this keeps its plain ships: the server marks the wrecks it builds with them (see
/// docs/developer/GIANT_SHIPS.md §4.2). Pure and deterministic.
/// </summary>
public sealed class ParkedShipTrim
{
    private readonly List<Plate> _plates = new();
    private readonly List<Fitting> _parts = new();

    private ParkedShipTrim()
    {
    }

    /// <summary>A block of a parked ship that looks different: its intact block and dye, and what it gets (form 0 = none).</summary>
    private readonly struct Plate
    {
        public Plate(int index, HullLook plain, int shape, bool dyed, int tint, int glow)
            => (Index, Plain, Shape, Dyed, Tint, Glow) = (index, plain, shape, dyed, tint, glow);

        public int Index { get; }

        public HullLook Plain { get; }

        public int Shape { get; }

        public bool Dyed { get; }

        public int Tint { get; }

        public int Glow { get; }
    }

    private readonly struct Fitting
    {
        public Fitting(int index, Vector3i cell, int support, HullLook look) => (Index, Cell, Support, Look) = (index, cell, support, look);

        public int Index { get; }

        public Vector3i Cell { get; }

        public int Support { get; }

        public HullLook Look { get; }
    }

    /// <summary>How many blocks change their look, and how many small parts there are.</summary>
    public (int Plates, int Parts) Size => (_plates.Count, _parts.Count);

    /// <summary>The look of the ships parked in <paramref name="t"/>, read from its intact cells in <paramref name="hull"/>, which lie
    /// turned by <paramref name="turns"/> quarter turns; null when nothing is parked there.</summary>
    internal static ParkedShipTrim? Plan(StructureTemplate t, VoxelGrid hull, GameContent content, int turns = 0)
    {
        if (t.ParkedShips.Count == 0)
        {
            return null;
        }

        var plan = new ParkedShipTrim();
        foreach (var parked in t.ParkedShips)
        {
            plan.Add(t, parked, hull, content, turns);
        }

        return plan;
    }

    private void Add(StructureTemplate t, ParkedShip parked, VoxelGrid hull, GameContent content, int turns)
    {
        Vector3i Place(Vector3i c)
        {
            var (x, z) = LandmarkGenerator.Turn(parked.X + c.X, parked.Z + c.Z, t.Width, t.Length, turns);
            return new Vector3i(x, parked.Y + c.Y, z);
        }

        HullLook At(Vector3i c)
        {
            var p = Place(c);
            if (!hull.Solid(p.X, p.Y, p.Z))
            {
                return default;
            }

            int i = hull.Index(p.X, p.Y, p.Z);
            var (tint, glow) = hull.Mods.TryGetValue(i, out var m) ? m : (0, 0);
            return new HullLook(hull.Blocks[i], tint, glow, hull.ShapeAt(p.X, p.Y, p.Z));
        }

        ushort wall = content.GetBlock("iron_wall")?.NumericId.Value ?? 0;
        var formed = new HashSet<int>();
        foreach (var change in ShipTrims.Resolve(content.GetShipTrim(parked.Ship), content, At))
        {
            var p = Place(change.Cell);
            if (!hull.In(p.X, p.Y, p.Z))
            {
                continue;
            }

            int i = hull.Index(p.X, p.Y, p.Z);
            bool reshaped = change.Trimmed.Shape != change.Plain.Shape;
            int shape = reshaped ? LandmarkGenerator.TurnShape(change.Trimmed.Shape, turns) : 0;
            if (change.Part)
            {
                if (change.Trimmed.Block == wall) // a lamp among them has gone with the power
                {
                    AddPart(change.Trimmed.Tint, At(change.Support), p, Place(change.Support), shape, hull, wall);
                }

                continue;
            }

            bool dyed = change.Trimmed.Block == change.Plain.Block
                && (change.Trimmed.Tint, change.Trimmed.Glow) != (change.Plain.Tint, change.Plain.Glow);
            if (shape != 0 || dyed)
            {
                _plates.Add(new Plate(i, change.Plain, shape, dyed, change.Trimmed.Tint, change.Trimmed.Glow));
            }

            if (shape != 0)
            {
                formed.Add(i);
            }
        }

        AddEngines(parked, hull, content, turns, At, Place, formed);
    }

    /// <summary>A small part on the plate <paramref name="plate"/>. Without a dye of its own it has the colour of that plate, as in flight,
    /// where both wear the ship's paint.</summary>
    private void AddPart(int tint, HullLook plate, Vector3i cell, Vector3i support, int shape, VoxelGrid hull, ushort wall)
    {
        if (hull.Solid(support.X, support.Y, support.Z))
        {
            var look = new HullLook(wall, tint != 0 ? tint : plate.Block == wall ? plate.Tint : 0, 0, shape);
            _parts.Add(new Fitting(hull.Index(cell.X, cell.Y, cell.Z), cell, hull.Index(support.X, support.Y, support.Z), look));
        }
    }

    private void AddEngines(ParkedShip parked, VoxelGrid hull, GameContent content, int turns, Func<Vector3i, HullLook> at,
        Func<Vector3i, Vector3i> place, HashSet<int> formed)
    {
        ushort nozzle = StandingShipEngines.BlockOf(content);
        int mark = StandingShipEngines.MarkFor(turns);
        foreach (var c in content.GetShip(parked.Ship) is { } ship ? content.GetShipLayout(ship.Layout)?.Cells ?? new() : new())
        {
            var cell = new Vector3i(c.X, c.Y, c.Z);
            var plain = at(cell);
            var p = place(cell);
            if (nozzle != 0 && plain.Block == nozzle && plain.Shape == 0 && !formed.Contains(hull.Index(p.X, p.Y, p.Z)))
            {
                _plates.Add(new Plate(hull.Index(p.X, p.Y, p.Z), plain, mark, dyed: false, 0, 0));
            }
        }
    }

    /// <summary>
    /// Lays the look over a finished wreck of the same box. A form goes only where the block is still the intact one and has no form
    /// yet, a dye only where the plate still has its own (soot stays), a small part only on a free cell whose plate still stands and
    /// that nothing else uses (<paramref name="taken"/>: a chest, a doorway, the place where a boarder arrives).
    /// <paramref name="cavity"/>: the cells of a wreck on a planet that are carved free; a part fills its cell.
    /// </summary>
    public void Lay(ushort[] blocks, Dictionary<int, (int Tint, int Glow)> mods, Dictionary<int, int> shapes, Func<Vector3i, bool> taken,
        BitArray? cavity = null)
    {
        foreach (var p in _plates)
        {
            if (blocks[p.Index] != p.Plain.Block)
            {
                continue;
            }

            if (p.Shape != 0 && !shapes.ContainsKey(p.Index))
            {
                shapes[p.Index] = p.Shape;
            }

            if (p.Dyed && (mods.TryGetValue(p.Index, out var now) ? now : (0, 0)) == (p.Plain.Tint, p.Plain.Glow))
            {
                Dye(mods, p.Index, p.Tint, p.Glow);
            }
        }

        foreach (var p in _parts)
        {
            if (blocks[p.Index] != 0 || blocks[p.Support] == 0 || taken(p.Cell))
            {
                continue;
            }

            blocks[p.Index] = p.Look.Block;
            Dye(mods, p.Index, p.Look.Tint, 0);
            if (p.Look.Shape != 0)
            {
                shapes[p.Index] = p.Look.Shape;
            }

            if (cavity is not null)
            {
                cavity[p.Index] = false;
            }
        }
    }

    private static void Dye(Dictionary<int, (int Tint, int Glow)> mods, int index, int tint, int glow)
    {
        if (tint != 0 || glow != 0)
        {
            mods[index] = (tint, glow);
        }
        else
        {
            mods.Remove(index);
        }
    }
}
