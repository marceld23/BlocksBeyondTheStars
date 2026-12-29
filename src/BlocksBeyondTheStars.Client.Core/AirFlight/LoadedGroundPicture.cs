// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight
{
    /// <summary>
    /// The loaded land seen from above, block by block (#4799): the sharp part of the planet's map around the player. It is worked
    /// out in small pieces, a few milliseconds a frame, and belongs to a fixed place in the world — moving or zooming the map
    /// only moves it. No more than <see cref="MaxPixels"/> pixels wide whatever the view distance is.
    /// </summary>
    public sealed class LoadedGroundPicture
    {
        /// <summary>The widest picture, in pixels.</summary>
        public const int MaxPixels = 512;

        /// <summary>Land further away than this many chunks is left to the planet's own picture.</summary>
        public const int MaxReachChunks = 40;

        private const int N = WorldConstants.ChunkSize;
        private const int RowsPerPiece = 8;

        private readonly List<ChunkCoord> _chunks = new List<ChunkCoord>();
        private int[] _heights = Array.Empty<int>();
        private ushort[] _blocks = Array.Empty<ushort>();
        private int _nextChunk;
        private int _nextRow;
        private int _lowest;
        private int _highest;
        private int _circumference;

        /// <summary>The picture's width and height in pixels.</summary>
        public int Size { get; private set; }

        /// <summary>Blocks per pixel.</summary>
        public int Step { get; private set; } = 1;

        /// <summary>The width of the land in the picture, in blocks.</summary>
        public int Side { get; private set; }

        /// <summary>The place in the middle.</summary>
        public int CentreX { get; private set; }

        public int CentreZ { get; private set; }

        /// <summary>RGBA, row by row from the south; clear where no land is loaded, and on the outermost pixels.</summary>
        public byte[] Rgba { get; private set; } = Array.Empty<byte>();

        /// <summary>A picture is being worked out.</summary>
        public bool Busy { get; private set; }

        /// <summary>Starts a new picture around a place. <paramref name="shown"/> says for the west and south edge of a chunk whether
        /// its land may be drawn; null = all of it.</summary>
        public void Begin(ClientWorld world, int circumference, float x, float z, Func<int, int, bool>? shown)
        {
            _circumference = circumference;
            CentreX = (int)Math.Floor(x / N) * N;
            CentreZ = (int)Math.Floor(z / N) * N;
            _chunks.Clear();
            int reach = 1;
            int most = Math.Min(MaxReachChunks, (WorldConstants.LatitudePeriodFor(circumference) / N / 2) - 1);
            foreach (var coord in world.Chunks.Keys)
            {
                var o = WorldConstants.ChunkOrigin(coord);
                var (dx, dz) = Offset(o.X, o.Z);
                int far = Math.Max(Math.Max(-dx, dx + N), Math.Max(-dz, dz + N)) / N;
                if (far <= most && (shown == null || shown(o.X, o.Z)))
                {
                    _chunks.Add(coord);
                    reach = Math.Max(reach, far);
                }
            }

            _chunks.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : b.Y.CompareTo(a.Y));
            Side = (reach + 1) * 2 * N;
            Step = Math.Max(1, (Side + MaxPixels - 1) / MaxPixels);
            Size = (Side + Step - 1) / Step;
            Prepare();
        }

        /// <summary>Works on for at most <paramref name="milliseconds"/> (at least one piece). True once the picture is done;
        /// <see cref="Rgba"/> holds it until the next <see cref="Begin"/>.</summary>
        public bool Work(ClientWorld world, Func<ushort, int> colour, double milliseconds)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (Busy)
            {
                if (_nextChunk < _chunks.Count)
                {
                    if (world.TryGetChunk(_chunks[_nextChunk], out var chunk))
                    {
                        Look(_chunks[_nextChunk], chunk);
                    }

                    _nextChunk++;
                }
                else if (_nextRow < Size)
                {
                    int to = Math.Min(Size, _nextRow + RowsPerPiece);
                    Paint(_nextRow, to, colour);
                    _nextRow = to;
                }
                else
                {
                    Busy = false;
                }

                if (Busy && clock.Elapsed.TotalMilliseconds >= milliseconds)
                {
                    return false;
                }
            }

            return true;
        }

        private void Prepare()
        {
            int pixels = Size * Size;
            if (_heights.Length != pixels)
            {
                _heights = new int[pixels];
                _blocks = new ushort[pixels];
                Rgba = new byte[pixels * 4];
            }

            Array.Fill(_heights, int.MinValue);
            Array.Clear(Rgba, 0, Rgba.Length);
            _nextChunk = _nextRow = 0;
            _lowest = int.MaxValue;
            _highest = int.MinValue;
            Busy = true;
        }

        /// <summary>From the middle of the picture to a place, the short way round the planet.</summary>
        private (int X, int Z) Offset(int x, int z)
            => (WorldConstants.WrapDeltaX(x + (N / 2) - CentreX, _circumference) - (N / 2),
                WorldConstants.WrapDeltaZ(z + (N / 2) - CentreZ, _circumference) - (N / 2));

        /// <summary>The top block of every column of one chunk. The chunks of a column come from above, so whatever a higher one has
        /// already found hides this one.</summary>
        private void Look(ChunkCoord coord, ChunkData chunk)
        {
            var o = WorldConstants.ChunkOrigin(coord);
            var (dx, dz) = Offset(o.X, o.Z);
            int west = dx + (Side / 2), south = dz + (Side / 2);
            for (int lz = 0; lz < N; lz++)
            {
                int row = (south + lz) / Step * Size;
                for (int lx = 0; lx < N; lx++)
                {
                    int at = row + ((west + lx) / Step);
                    if (_heights[at] >= o.Y + N)
                    {
                        continue;
                    }

                    for (int ly = N - 1; ly >= 0; ly--)
                    {
                        var block = chunk.Get(lx, ly, lz);
                        if (block.IsAir)
                        {
                            continue;
                        }

                        int y = o.Y + ly;
                        if (y > _heights[at])
                        {
                            _heights[at] = y;
                            _blocks[at] = block.Value;
                            _lowest = Math.Min(_lowest, y);
                            _highest = Math.Max(_highest, y);
                        }

                        break;
                    }
                }
            }
        }

        /// <summary>Colours some rows: the block's own colour, darker in the valleys and brighter on the heights.</summary>
        private void Paint(int from, int to, Func<ushort, int> colour)
        {
            float span = Math.Max(1, _highest - _lowest);
            for (int py = Math.Max(1, from); py < Math.Min(Size - 1, to); py++)
            {
                for (int px = 1; px < Size - 1; px++)
                {
                    int i = (py * Size) + px;
                    if (_heights[i] == int.MinValue)
                    {
                        continue;
                    }

                    int rgb = colour(_blocks[i]);
                    float shade = 0.55f + (0.55f * (_heights[i] - _lowest) / span);
                    Rgba[i * 4] = Shaded((rgb >> 16) & 0xFF, shade);
                    Rgba[(i * 4) + 1] = Shaded((rgb >> 8) & 0xFF, shade);
                    Rgba[(i * 4) + 2] = Shaded(rgb & 0xFF, shade);
                    Rgba[(i * 4) + 3] = 255;
                }
            }
        }

        private static byte Shaded(int channel, float shade) => (byte)Math.Min(255f, channel * shade);
    }
}
