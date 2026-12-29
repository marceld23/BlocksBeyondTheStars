// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>One strut in ship-local blocks: the middle of its column, its top edge and how far it goes down.</summary>
public readonly struct GearStrut
{
    public GearStrut(float x, float top, float z, int length)
    {
        X = x;
        Top = top;
        Z = z;
        Length = length;
    }

    public float X { get; }

    public float Top { get; }

    public float Z { get; }

    public int Length { get; }
}

/// <summary>One slope in ship-local blocks: the middle of its upper edge at the hull, the way it goes down, its width and how many
/// blocks it covers.</summary>
public readonly struct GearSlope
{
    public GearSlope(float x, float y, float z, int outX, int outZ, int width, int steps)
    {
        X = x;
        Y = y;
        Z = z;
        OutX = outX;
        OutZ = outZ;
        Width = width;
        Steps = steps;
    }

    public float X { get; }

    public float Y { get; }

    public float Z { get; }

    /// <summary>The way down and away from the hull, a step along x or z.</summary>
    public int OutX { get; }

    /// <inheritdoc cref="OutX"/>
    public int OutZ { get; }

    public int Width { get; }

    public int Steps { get; }

    /// <summary>The length of the walking surface.</summary>
    public float Length => Steps * MathF.Sqrt(2f);
}

/// <summary>One ladder in ship-local blocks: the middle of its column, its top edge, the way it faces (away from the hull) and its
/// height.</summary>
public readonly struct GearRungs
{
    public GearRungs(float x, float top, float z, int outX, int outZ, int count)
    {
        X = x;
        Top = top;
        Z = z;
        OutX = outX;
        OutZ = outZ;
        Count = count;
    }

    public float X { get; }

    public float Top { get; }

    public float Z { get; }

    public int OutX { get; }

    /// <inheritdoc cref="OutX"/>
    public int OutZ { get; }

    public int Count { get; }
}

/// <summary>
/// The struts and the ramp or ladder of one parked ship, read from the numbers of the landed-ship message (#4796). Ramp cells that
/// make one even slope become one piece, so nobody trips over a seam between them. What is cut short or makes no sense is left out.
/// </summary>
public sealed class LandingGearPlan
{
    private const int LegNumbers = 4;
    private const int CellNumbers = 5;

    private readonly Dictionary<(int X, int Y, int Z), int> _cells = new Dictionary<(int X, int Y, int Z), int>();
    private readonly List<GearStrut> _struts = new List<GearStrut>();
    private readonly List<GearSlope> _slopes = new List<GearSlope>();
    private readonly List<GearRungs> _ladders = new List<GearRungs>();

    private LandingGearPlan(bool ladder)
    {
        IsLadder = ladder;
    }

    public IReadOnlyList<GearStrut> Struts => _struts;

    public IReadOnlyList<GearSlope> Slopes => _slopes;

    public IReadOnlyList<GearRungs> Ladders => _ladders;

    /// <summary>The way out is a ladder, not a ramp.</summary>
    public bool IsLadder { get; }

    /// <summary>Nothing to show.</summary>
    public bool IsEmpty => _struts.Count == 0 && _cells.Count == 0;

    /// <param name="legs">Four numbers a leg: x, z, top y, length.</param>
    /// <param name="cells">Five numbers a cell: x, y, z, shape, yaw (the high side, towards the hull).</param>
    /// <param name="ladder">The cells are the rungs of a ladder.</param>
    public static LandingGearPlan Read(int[]? legs, int[]? cells, bool ladder)
    {
        var plan = new LandingGearPlan(ladder);
        for (int i = 0; legs != null && i + LegNumbers <= legs.Length; i += LegNumbers)
        {
            if (legs[i + 3] > 0)
            {
                plan._struts.Add(new GearStrut(legs[i] + 0.5f, legs[i + 2] + 1f, legs[i + 1] + 0.5f, legs[i + 3]));
            }
        }

        for (int i = 0; cells != null && i + CellNumbers <= cells.Length; i += CellNumbers)
        {
            plan._cells[(cells[i], cells[i + 1], cells[i + 2])] = cells[i + 4] & 3;
        }

        if (ladder)
        {
            plan.FindLadders();
        }
        else
        {
            plan.FindSlopes();
        }

        return plan;
    }

    /// <summary>Whether a ship-local cell holds a piece of the ramp or the ladder, and which way its hull is (a yaw).</summary>
    public bool TryCell(int x, int y, int z, out int yaw) => _cells.TryGetValue((x, y, z), out yaw);

    private void FindLadders()
    {
        foreach (var (cell, yaw) in _cells)
        {
            if (Is((cell.X, cell.Y + 1, cell.Z), yaw))
            {
                continue; // not the top rung
            }

            int count = 1;
            while (Is((cell.X, cell.Y - count, cell.Z), yaw))
            {
                count++;
            }

            var (hx, hz) = ShapeCode.YawDirection(yaw);
            _ladders.Add(new GearRungs(cell.X + 0.5f, cell.Y + 1f, cell.Z + 0.5f, -hx, -hz, count));
        }
    }

    private void FindSlopes()
    {
        foreach (var (cell, yaw) in _cells)
        {
            var (hx, hz) = ShapeCode.YawDirection(yaw);
            if (Is((cell.X + hx, cell.Y + 1, cell.Z + hz), yaw))
            {
                continue; // not the uppermost cell
            }

            var (sx, sz) = (Math.Abs(hz), Math.Abs(hx)); // along the edge
            int steps = Steps(cell, yaw);
            if (Heads((cell.X - sx, cell.Y, cell.Z - sz), yaw, steps))
            {
                continue; // belongs to its neighbour's piece
            }

            int width = 1;
            while (Heads((cell.X + sx * width, cell.Y, cell.Z + sz * width), yaw, steps))
            {
                width++;
            }

            float side = (width - 1) * 0.5f;
            _slopes.Add(new GearSlope(
                cell.X + 0.5f + hx * 0.5f + sx * side, cell.Y + 1f, cell.Z + 0.5f + hz * 0.5f + sz * side,
                -hx, -hz, width, steps));
        }
    }

    /// <summary>A column of the same length begins here, at the hull's side.</summary>
    private bool Heads((int X, int Y, int Z) cell, int yaw, int steps)
    {
        var (hx, hz) = ShapeCode.YawDirection(yaw);
        return Is(cell, yaw) && !Is((cell.X + hx, cell.Y + 1, cell.Z + hz), yaw) && Steps(cell, yaw) == steps;
    }

    private int Steps((int X, int Y, int Z) top, int yaw)
    {
        var (hx, hz) = ShapeCode.YawDirection(yaw);
        int steps = 1;
        while (Is((top.X - hx * steps, top.Y - steps, top.Z - hz * steps), yaw))
        {
            steps++;
        }

        return steps;
    }

    private bool Is((int X, int Y, int Z) cell, int yaw) => _cells.TryGetValue(cell, out int its) && its == yaw;
}
