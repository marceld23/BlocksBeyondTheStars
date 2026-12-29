// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight
{
    /// <summary>What the player knows of a piece of ground.</summary>
    public enum MapGroundKind : byte
    {
        /// <summary>Never seen.</summary>
        Unknown,

        /// <summary>Flown over.</summary>
        SeenFromAir,

        /// <summary>Been there.</summary>
        Walked,
    }

    /// <summary>A rectangle of the map's window (shares 0..1, v upwards).</summary>
    public readonly struct MapGroundRect
    {
        public MapGroundRect(float u0, float v0, float u1, float v1, MapGroundKind kind)
        {
            U0 = u0;
            V0 = v0;
            U1 = u1;
            V1 = v1;
            Kind = kind;
        }

        public float U0 { get; }

        public float V0 { get; }

        public float U1 { get; }

        public float V1 { get; }

        public MapGroundKind Kind { get; }
    }

    /// <summary>
    /// The three kinds of ground on a planet's map (#4799) and how they lie in its window. The cells are those of
    /// <see cref="ExploredMap"/>. The map draws the rectangles from here as geometry over the planet's picture, so neither a new
    /// cell nor a zoom step touches a picture.
    /// </summary>
    public sealed class MapGround
    {
        /// <summary>The most border lines drawn: a mesh of the user interface holds 65,000 corners.</summary>
        public const int MaxBorders = 6000;

        private readonly int _circumference;
        private readonly MapGroundKind[] _cells;
        private readonly List<Span> _across = new List<Span>();
        private readonly List<Span> _up = new List<Span>();

        public MapGround(int circumference)
        {
            _circumference = Math.Max(WorldConstants.ChunkSize * 4, circumference);
            (Cols, Rows) = ExploredMap.GridFor(_circumference);
            _cells = new MapGroundKind[Cols * Rows];
        }

        public int Cols { get; }

        public int Rows { get; }

        public MapGroundKind At(int col, int row) => _cells[(row * Cols) + col];

        /// <summary>The kind of the ground at a place, wherever it is written.</summary>
        public MapGroundKind AtBlock(int x, int z)
        {
            int cell = ExploredMap.CellIndex(
                WorldConstants.WrapX(x, _circumference) / WorldConstants.ChunkSize,
                (int)Math.Floor(WorldConstants.WrapZ(z, _circumference) / (double)WorldConstants.ChunkSize),
                _circumference);
            return cell >= 0 && cell < _cells.Length ? _cells[cell] : MapGroundKind.Unknown;
        }

        /// <summary>Takes what is known: the map of the places the player has been to, the cells of this session and the map seen from
        /// the air. Having been there counts more.</summary>
        public void Set(byte[]? walked, ICollection<int>? session, byte[]? seen)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] = ExploredMap.GetBit(walked, i) ? MapGroundKind.Walked
                    : ExploredMap.GetBit(seen, i) ? MapGroundKind.SeenFromAir
                    : MapGroundKind.Unknown;
            }

            if (session == null)
            {
                return;
            }

            foreach (int i in session)
            {
                if (i >= 0 && i < _cells.Length)
                {
                    _cells[i] = MapGroundKind.Walked;
                }
            }
        }

        /// <summary>The unknown ground and the ground only seen from the air in a window, neighbours in a row joined. What is not listed
        /// is ground the player has been to.</summary>
        public void Cover(PlanetMapViewport view, List<MapGroundRect> into)
        {
            into.Clear();
            Lay(view);
            foreach (var row in _up)
            {
                for (int i = 0; i < _across.Count; i++)
                {
                    var kind = At(_across[i].Cell, row.Cell);
                    if (kind == MapGroundKind.Walked)
                    {
                        continue;
                    }

                    float from = _across[i].From;
                    while (i + 1 < _across.Count && At(_across[i + 1].Cell, row.Cell) == kind)
                    {
                        i++;
                    }

                    into.Add(new MapGroundRect(from, row.From, _across[i].To, row.To, kind));
                }
            }
        }

        /// <summary>The lines around the ground the player has been to (a line is a rectangle without width or height). A planet
        /// with more than <see cref="MaxBorders"/> of them in the window keeps the first ones.</summary>
        public void Borders(PlanetMapViewport view, List<MapGroundRect> into)
        {
            into.Clear();
            Lay(view);
            for (int r = 0; r < _up.Count; r++)
            {
                for (int c = 0; c < _across.Count && into.Count < MaxBorders; c++)
                {
                    var here = _across[c];
                    var row = _up[r];
                    bool walked = Walked(c, r);
                    if (c + 1 < _across.Count && Walked(c + 1, r) != walked)
                    {
                        into.Add(new MapGroundRect(here.To, row.From, here.To, row.To, MapGroundKind.Walked));
                    }

                    if (r + 1 < _up.Count && Walked(c, r + 1) != walked)
                    {
                        into.Add(new MapGroundRect(here.From, row.To, here.To, row.To, MapGroundKind.Walked));
                    }
                }
            }
        }

        private bool Walked(int c, int r) => At(_across[c].Cell, _up[r].Cell) == MapGroundKind.Walked;

        private void Lay(PlanetMapViewport view)
        {
            Spans(view.CentreX, view.BlocksAcross, 1f, 0, _circumference, Cols, _across);
            int period = WorldConstants.LatitudePeriodFor(_circumference);
            Spans(view.CentreZ, view.BlocksAcross, view.HeightShare, -period / 2, period, Rows, _up);
        }

        /// <summary>The cells of one axis that a window shows, from its low end to its high end. The last cell of a lap may be
        /// narrower than the others.</summary>
        private static void Spans(float centre, float blocks, float share, int origin, int period, int cells, List<Span> into)
        {
            const int size = ExploredMap.CellChunks * WorldConstants.ChunkSize;
            into.Clear();
            float low = centre - (blocks * share * 0.5f), high = centre + (blocks * share * 0.5f);
            for (int lap = -1; lap <= 1; lap++)
            {
                float start = origin + ((float)lap * period);
                int first = Math.Max(0, (int)Math.Floor((low - start) / size));
                for (int i = first; i < cells; i++)
                {
                    float from = Math.Max(low, start + (i * size));
                    float to = Math.Min(high, start + Math.Min(period, (i + 1) * size));
                    if (start + (i * size) >= high)
                    {
                        break;
                    }

                    if (to - from > 0.001f)
                    {
                        into.Add(new Span(i, 0.5f + ((from - centre) / blocks), 0.5f + ((to - centre) / blocks)));
                    }
                }
            }
        }

        private readonly struct Span
        {
            public Span(int cell, float from, float to)
            {
                Cell = cell;
                From = from;
                To = to;
            }

            public int Cell { get; }

            public float From { get; }

            public float To { get; }
        }
    }
}
