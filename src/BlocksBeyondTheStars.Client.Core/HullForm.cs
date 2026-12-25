// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Core;

/// <summary>
/// The body behind the steps of a hull's far skin (<see cref="HullSilhouette"/>): for every vertex which way the hull bulges
/// there and how open the place is, and which edges of its walls stand free. Lit by its six face directions alone, a hull of a
/// thousand squares is six flat areas; with this it is round where it is round and has a seam of light where the star stands
/// behind it (<see cref="HullLight"/>). Unity-free, and slow enough to belong on the worker thread that builds the skin.
/// </summary>
public sealed class HullForm
{
    /// <summary>How many cells round a corner count, each way: about the size of a hull's own bends.</summary>
    private const int Reach = 3;

    /// <summary>The cells round a corner: their offsets and the way from their middle to the corner.</summary>
    private static readonly (int X, int Y, int Z, Vector3 Away)[] Around = Neighbours();

    private static readonly (int X, int Y, int Z)[] Ways = { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) };

    private HullForm(Vector3[] bulge, float[] open, Edge[] edges)
    {
        Bulge = bulge;
        Open = open;
        Edges = edges;
    }

    /// <summary>Per vertex of the skin's mesh: which way the hull bulges round it (unit length; zero in the middle of nothing).</summary>
    public Vector3[] Bulge { get; }

    /// <summary>Per vertex: the share of open space round it. A wall has a half, a free edge three quarters, a corner between
    /// walls a quarter.</summary>
    public float[] Open { get; }

    /// <summary>The edges at which a wall ends and a light from behind it comes past, once per wall that ends there.</summary>
    public IReadOnlyList<Edge> Edges { get; }

    /// <summary>Reads the form of <paramref name="hull"/>'s skin.</summary>
    public static HullForm Of(HullSilhouette hull)
    {
        var mesh = hull.Mesh;
        var bulge = new Vector3[mesh.VertexCount];
        var open = new float[mesh.VertexCount];
        var edges = new List<Edge>();
        var cells = new Cells(hull);
        var known = new Dictionary<(int, int, int), (Vector3 Bulge, float Open)>();
        for (int i = 0; i < bulge.Length; i++)
        {
            var corner = cells.Corner(i);
            if (!known.TryGetValue(corner, out var form))
            {
                known[corner] = form = At(cells, corner);
            }

            (bulge[i], open[i]) = form;
        }

        for (int quad = 0; quad < mesh.QuadCount; quad++)
        {
            FreeEdges(cells, quad * 4, edges);
        }

        return new HullForm(bulge, open, edges.ToArray());
    }

    private static (Vector3 Bulge, float Open) At(Cells cells, (int X, int Y, int Z) corner)
    {
        var sum = Vector3.Zero;
        int filled = 0;
        foreach (var (x, y, z, away) in Around)
        {
            if (cells.Filled(corner.X + x, corner.Y + y, corner.Z + z))
            {
                sum += away;
                filled++;
            }
        }

        return (sum.LengthSquared() > 1e-4f ? Vector3.Normalize(sum) : Vector3.Zero, 1f - (filled / (float)Around.Length));
    }

    /// <summary>Notes the edges of the wall whose four corners start at <paramref name="first"/> beyond which nothing goes on: not
    /// the wall itself, not one that stands up from it, and not the back of a dent, which would keep out a light from behind.</summary>
    private static void FreeEdges(Cells cells, int first, List<Edge> edges)
    {
        var (nx, ny, nz) = cells.Normal(first);
        var a = cells.Corner(first);
        var c = cells.Corner(first + 2);
        int x = Math.Min(a.X, c.X) - Math.Max(nx, 0), y = Math.Min(a.Y, c.Y) - Math.Max(ny, 0), z = Math.Min(a.Z, c.Z) - Math.Max(nz, 0);
        foreach (var (tx, ty, tz) in Ways)
        {
            if ((tx * nx) + (ty * ny) + (tz * nz) != 0 || cells.Filled(x + tx, y + ty, z + tz)
                || cells.Filled(x + tx + nx, y + ty + ny, z + tz + nz) || cells.Filled(x + tx - nx, y + ty - ny, z + tz - nz))
            {
                continue;
            }

            for (int i = 0; i < 4; i++)
            {
                if (OnSide(cells.Corner(first + i)) && OnSide(cells.Corner(first + ((i + 1) % 4))))
                {
                    edges.Add(new Edge(first + i, first + ((i + 1) % 4), first + ((i + 2) % 4), first + ((i + 3) % 4), new Vector3(tx, ty, tz)));
                }
            }

            bool OnSide((int X, int Y, int Z) p) => ((((p.X - x) * 2) - 1) * tx) + ((((p.Y - y) * 2) - 1) * ty) + ((((p.Z - z) * 2) - 1) * tz) > 0;
        }
    }

    private static (int X, int Y, int Z, Vector3 Away)[] Neighbours()
    {
        var around = new List<(int, int, int, Vector3)>();
        for (int x = -Reach; x < Reach; x++)
        {
            for (int y = -Reach; y < Reach; y++)
            {
                for (int z = -Reach; z < Reach; z++)
                {
                    around.Add((x, y, z, -Vector3.Normalize(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f))));
                }
            }
        }

        return around.ToArray();
    }

    /// <summary>One free edge of a wall: its two vertices on the edge, the two across from them in the order that keeps the wall's
    /// winding, and the way over the edge into the open.</summary>
    public readonly struct Edge
    {
        public Edge(int from, int to, int innerTo, int innerFrom, Vector3 over)
        {
            From = from;
            To = to;
            InnerTo = innerTo;
            InnerFrom = innerFrom;
            Over = over;
        }

        public int From { get; }

        public int To { get; }

        public int InnerTo { get; }

        public int InnerFrom { get; }

        public Vector3 Over { get; }
    }

    /// <summary>The coarse model and its mesh, read by cells and corners of cells.</summary>
    private readonly struct Cells
    {
        private readonly byte[] _cells;
        private readonly float[] _positions, _normals;
        private readonly int _w, _h, _l, _step;

        public Cells(HullSilhouette hull)
        {
            _cells = hull.Model.Cells ?? Array.Empty<byte>();
            (_w, _h, _l, _step) = (hull.Model.Width, hull.Model.Height, hull.Model.Length, Math.Max(1, hull.Step));
            _positions = hull.Mesh.Positions;
            _normals = hull.Mesh.Normals;
        }

        public bool Filled(int x, int y, int z)
            => x >= 0 && y >= 0 && z >= 0 && x < _w && y < _h && z < _l && _cells[(((x * _h) + y) * _l) + z] != 0;

        public (int X, int Y, int Z) Corner(int vertex)
            => ((int)_positions[vertex * 3] / _step, (int)_positions[(vertex * 3) + 1] / _step, (int)_positions[(vertex * 3) + 2] / _step);

        public (int X, int Y, int Z) Normal(int vertex)
            => ((int)_normals[vertex * 3], (int)_normals[(vertex * 3) + 1], (int)_normals[(vertex * 3) + 2]);
    }
}
