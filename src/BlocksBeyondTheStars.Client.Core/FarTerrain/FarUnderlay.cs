// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.FarTerrain;

/// <summary>The arrays of one underlay mesh: x and z from its centre, y absolute.</summary>
public sealed class FarUnderlayMesh
{
    public float[] Positions = Array.Empty<float>();   // xyz per vertex
    public float[] Normals = Array.Empty<float>();     // xyz per vertex
    public uint[] Colors = Array.Empty<uint>();        // 0xAABBGGRR per vertex, the alpha as the far patches flag it
    public int[] Triangles = Array.Empty<int>();
    public float MinY;
    public float MaxY;

    public int VertexCount => Colors.Length;
}

/// <summary>The planet's map laid out as ground far below a flying ship (#4792): it shows where the far land is not built yet.</summary>
public static class FarUnderlay
{
    /// <summary>The ground lies this far below the map's heights, so that the finished land covers it.</summary>
    public const float Depth = 24f;

    /// <summary>The disc of the map around a world column. <paramref name="seaFlag"/> is the vertex alpha of open sea
    /// (128 water, 255 lava, 0 as land).</summary>
    public static FarUnderlayMesh Build(PlanetMapData map, float centreX, float centreZ, float radius, int seaLevel, byte seaFlag = 0)
    {
        float stepX = map.Circumference / (float)Math.Max(1, map.Width), stepZ = map.LatitudePeriod / (float)Math.Max(1, map.Height);
        if (radius <= 0f || stepX <= 0f || stepZ <= 0f)
        {
            return new FarUnderlayMesh();
        }

        var grid = new Grid(map, centreX, centreZ, radius, seaLevel, seaFlag, stepX, stepZ);
        return grid.Mesh();
    }

    /// <summary>The map's texel centres around one column, unwrapped: a column or row past the map's edge is the one on its other side.</summary>
    private sealed class Grid
    {
        private readonly PlanetMapData _map;
        private readonly float _centreX, _centreZ, _radius, _stepX, _stepZ;
        private readonly int _seaLevel, _firstX, _firstZ, _wide, _high;
        private readonly byte _seaFlag;

        public Grid(PlanetMapData map, float centreX, float centreZ, float radius, int seaLevel, byte seaFlag, float stepX, float stepZ)
        {
            (_map, _centreX, _centreZ, _radius, _seaLevel, _seaFlag, _stepX, _stepZ) = (map, centreX, centreZ, radius, seaLevel, seaFlag, stepX, stepZ);
            _firstX = (int)Math.Floor(Column(centreX - radius));
            _wide = (int)Math.Ceiling(Column(centreX + radius)) - _firstX + 1;
            _firstZ = (int)Math.Floor(Row(centreZ - radius));
            _high = (int)Math.Ceiling(Row(centreZ + radius)) - _firstZ + 1;
        }

        public FarUnderlayMesh Mesh()
        {
            var vertex = new int[_wide * _high];
            var places = new List<int>();
            var triangles = new List<int>();
            for (int j = 0; j + 1 < _high; j++)
                for (int i = 0; i + 1 < _wide; i++)
                {
                    if (!Reaches(i, j))
                    {
                        continue;
                    }

                    int a = Vertex(vertex, places, i, j), b = Vertex(vertex, places, i + 1, j);
                    int c = Vertex(vertex, places, i, j + 1), d = Vertex(vertex, places, i + 1, j + 1);
                    triangles.AddRange(new[] { a, c, b, b, c, d }); // clockwise seen from above
                }

            var mesh = new FarUnderlayMesh
            {
                Positions = new float[places.Count * 3],
                Normals = new float[places.Count * 3],
                Colors = new uint[places.Count],
                Triangles = triangles.ToArray(),
                MinY = float.MaxValue,
                MaxY = float.MinValue,
            };
            for (int v = 0; v < places.Count; v++)
            {
                Fill(mesh, v, places[v] % _wide, places[v] / _wide);
            }

            return mesh;
        }

        private float Column(float x) => (x / _stepX) - 0.5f;

        private float Row(float z) => (z / _stepZ) + (_map.Height * 0.5f) - 0.5f;

        private float X(int i) => ((_firstX + i + 0.5f) * _stepX) - _centreX;

        private float Z(int j) => ((_firstZ + j + 0.5f - (_map.Height * 0.5f)) * _stepZ) - _centreZ;

        /// <summary>Whether the square from this texel to the next one in both directions holds any of the disc.</summary>
        private bool Reaches(int i, int j)
        {
            float dx = Math.Max(0f, Math.Max(X(i), -X(i + 1))), dz = Math.Max(0f, Math.Max(Z(j), -Z(j + 1)));
            return (dx * dx) + (dz * dz) <= _radius * _radius;
        }

        private int Vertex(int[] vertex, List<int> places, int i, int j)
        {
            int at = (j * _wide) + i;
            if (vertex[at] == 0)
            {
                places.Add(at);
                vertex[at] = places.Count;
            }

            return vertex[at] - 1;
        }

        private int Texel(int i, int j)
        {
            int px = (((_firstX + i) % _map.Width) + _map.Width) % _map.Width, py = (((_firstZ + j) % _map.Height) + _map.Height) % _map.Height;
            return (py * _map.Width) + px;
        }

        private float Y(int i, int j) => Math.Max((int)_map.Heights[Texel(i, j)], _seaLevel) - Depth;

        private void Fill(FarUnderlayMesh mesh, int v, int i, int j)
        {
            float y = Y(i, j);
            mesh.Positions[v * 3] = X(i);
            mesh.Positions[(v * 3) + 1] = y;
            mesh.Positions[(v * 3) + 2] = Z(j);
            mesh.MinY = Math.Min(mesh.MinY, y);
            mesh.MaxY = Math.Max(mesh.MaxY, y);

            float nx = (Y(i - 1, j) - Y(i + 1, j)) / (2f * _stepX), nz = (Y(i, j - 1) - Y(i, j + 1)) / (2f * _stepZ);
            float inverse = 1f / (float)Math.Sqrt((nx * nx) + 1f + (nz * nz));
            mesh.Normals[v * 3] = nx * inverse;
            mesh.Normals[(v * 3) + 1] = inverse;
            mesh.Normals[(v * 3) + 2] = nz * inverse;

            int texel = Texel(i, j), o = texel * 4;
            bool openSea = (_map.Flags[texel] & (PlanetMapData.FlagSea | PlanetMapData.FlagFrozen)) == PlanetMapData.FlagSea;
            byte flag = openSea ? _seaFlag : (byte)0;
            mesh.Colors[v] = (uint)(flag << 24 | _map.Rgba[o + 2] << 16 | _map.Rgba[o + 1] << 8 | _map.Rgba[o]);
        }
    }
}
