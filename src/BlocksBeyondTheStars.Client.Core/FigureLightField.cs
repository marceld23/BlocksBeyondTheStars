// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The light of the place around the player, cell by cell, for everything that is no block — animals, avatars, robots,
    /// tools, furniture. A block face gets the light of lamps, lava and crystals and its skylight from the mesher, baked into
    /// its corners; a figure walks about and has no such corners, so it looks its place up in this box of cells instead.
    /// <para>The light is the mesher's own flood (<c>ChunkMesher.BuildBlockLight</c>: the same start levels, steps and reach),
    /// so a figure is as bright as the ground it stands on and a wall keeps the light out for both. On top each lit cell knows
    /// where its light comes from: straight from the source it sees, or round the corner from where it is brighter. The
    /// skylight is the mesher's too (<see cref="SkylightField"/>).</para>
    /// <para>Unity-free, so the headless tests run it on hand-built worlds. The Unity side (<c>FigureLight</c>) hands it the
    /// chunks and the light sources on the main thread, lets <see cref="Solve"/> run on a worker and uploads
    /// <see cref="Light"/> and <see cref="Aim"/> as two 3D textures.</para>
    /// </summary>
    public sealed class FigureLightField
    {
        /// <summary>The box in cells (and the size of the two textures).</summary>
        public const int SizeX = 64, SizeY = 48, SizeZ = 64;

        /// <summary>The box moves in steps of this many cells, so it is worked out anew only now and then.</summary>
        public const int Snap = 8;

        /// <summary>Cells around the box the flood runs through as well: light from a source out there reaches in.</summary>
        public const int Margin = BlockLight.DefaultRadius - 1;

        /// <summary>The brightest light <see cref="Light"/> can hold (the shader's <c>BBTS_FIGURE_PEAK</c>). The mesher's
        /// colour correction lifts a strong colour by up to half.</summary>
        public const float Peak = 1.5f;

        /// <summary>How far past the box chunks are asked for: the skylight looks for openings up to ten cells around.</summary>
        private const int Around = WorldConstants.ChunkSize;

        /// <summary>A natural emitter starts a little below a lamp (<c>ChunkMesher.NaturalEmitterLevel</c>).</summary>
        public const float NaturalLevel = 0.8f;

        /// <summary>How far a lamp reaches (<c>ChunkMesher.LightRadius</c>).</summary>
        public const int Reach = BlockLight.DefaultRadius;

        /// <summary>The least skylight of a cell in a room: no light of the sky finds in, but nothing thicker than a floor or a
        /// roof lies over it, so the people in a dim house can still be seen from the street. The shader makes about a fifth of
        /// the way from a cave to daylight of it. Under rock (<see cref="MarkRock"/>) there is none.</summary>
        public const float RoomSky = 0.17f;

        private const int GridX = SizeX + (2 * Margin), GridY = SizeY + (2 * Margin), GridZ = SizeZ + (2 * Margin);
        private const int StepY = GridX, StepZ = GridX * GridY;
        private const int SkySide = SizeX;                  // SkylightField knows cubes only; the box is flatter than wide
        private const int ChunkSide = WorldConstants.ChunkSize;
        private const int ChunksWide = ((SizeX + (2 * Around)) / ChunkSide) + 1;
        private const int ChunksHigh = ((Around + SkySide + SkylightField.ScanAbove) / ChunkSide) + 2;
        private const ulong HashPrime = 1099511628211UL;

        // The six neighbours of a cell and their way in the grid.
        private static readonly int[] WayX = { 0, 0, 1, -1, 0, 0 };
        private static readonly int[] WayY = { 1, -1, 0, 0, 0, 0 };
        private static readonly int[] WayZ = { 0, 0, 0, 0, 1, -1 };

        /// <summary>Turns the flood's level (0..1 for each colour) into the light the shaders add: <c>ChunkMesher.DisplayLight</c>.</summary>
        public delegate void ToneLight(ref float r, ref float g, ref float b);

        private readonly ChunkData?[] _chunks = new ChunkData?[ChunksWide * ChunksHigh * ChunksWide];
        private readonly float[] _r = new float[GridX * GridY * GridZ];
        private readonly float[] _g = new float[GridX * GridY * GridZ];
        private readonly float[] _b = new float[GridX * GridY * GridZ];
        private readonly int[] _from = new int[GridX * GridY * GridZ]; // the cell of the source a cell has its light from
        private readonly bool[] _solid = new bool[GridX * GridY * GridZ];
        private readonly bool[] _rock = new bool[GridX * GridY * GridZ]; // see MarkRock
        private readonly byte[] _sky = new byte[SizeX * SizeY * SizeZ];
        private readonly List<int> _lit = new List<int>();
        private readonly Queue<int> _queue = new Queue<int>();
        private readonly SkylightField _skylight = new SkylightField(SkySide);
        private readonly Func<int, int, int, BlockId> _blockAt;
        private readonly Func<BlockId, bool> _stopsId;

        private bool[] _stops = Array.Empty<bool>();
        private int _chunkX, _chunkY, _chunkZ; // the lowest chunk asked for
        private ulong _lightKey, _skyKey;
        private bool _solved, _skySolved;
        private double _skyAt;
        private int _skyX, _skyY, _skyZ;

        /// <summary>An empty box; place it with <see cref="Place"/>.</summary>
        public FigureLightField()
        {
            _blockAt = (x, y, z) => new BlockId(IdAt(x, y, z));
            _stopsId = id => Stops(id.Value);
        }

        /// <summary>The light sources within the box and <see cref="Margin"/> cells around it, in the coordinates of the box
        /// (packed like <see cref="BlockLight.Pack"/>). Filled by the caller before <see cref="Solve"/>; others do no harm.</summary>
        public List<(Vector3i Pos, int Rgb)> Sources { get; } = new List<(Vector3i Pos, int Rgb)>();

        /// <summary>Four bytes a cell, x fastest, then y, then z (a Unity Texture3D): the square root of the light as a share of
        /// <see cref="Peak"/>, and 255 for a cell a figure can stand in, 0 for solid rock. The shader reads between cells and
        /// divides by that weight, so the dark inside of a wall takes nothing from a figure that leans against it.</summary>
        public byte[] Light { get; } = new byte[SizeX * SizeY * SizeZ * 4];

        /// <summary>Four bytes a cell, laid out like <see cref="Light"/>: the way to where the light comes from (-1..1 as 0..255,
        /// no length = from everywhere) and the skylight.</summary>
        public byte[] Aim { get; } = new byte[SizeX * SizeY * SizeZ * 4];

        /// <summary>The box's lowest cell.</summary>
        public int OriginX { get; private set; }

        public int OriginY { get; private set; }

        public int OriginZ { get; private set; }

        /// <summary>The number of chunks <see cref="SetChunk"/> asks for.</summary>
        public int ChunkCount => _chunks.Length;

        /// <summary>The box's lowest cell on one axis of <paramref name="size"/> cells for an eye in cell <paramref name="eye"/>.</summary>
        public static int OriginFor(int eye, int size) => (FloorDiv(eye + (Snap / 2), Snap) * Snap) - (size / 2);

        /// <summary>Moves the box so that the cell (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) lies in its
        /// middle. Every chunk must be handed over again.</summary>
        public void Place(int x, int y, int z)
        {
            OriginX = OriginFor(x, SizeX);
            OriginY = OriginFor(y, SizeY);
            OriginZ = OriginFor(z, SizeZ);
            _chunkX = FloorDiv(OriginX - Around, ChunkSide);
            _chunkY = FloorDiv(OriginY - Around, ChunkSide);
            _chunkZ = FloorDiv(OriginZ - Around, ChunkSide);
            Sources.Clear();
        }

        /// <summary>The coordinates of the <paramref name="index"/>-th chunk to hand over, in the box's own frame.</summary>
        public ChunkCoord ChunkAt(int index)
            => new ChunkCoord(_chunkX + (index % ChunksWide), _chunkY + (index / ChunksWide % ChunksHigh), _chunkZ + (index / (ChunksWide * ChunksHigh)));

        /// <summary>Whether light sources of that chunk can matter: it touches the box or the cells around it.</summary>
        public bool Lights(ChunkCoord chunk)
        {
            var low = WorldConstants.ChunkOrigin(chunk);
            return Touches(low.X, OriginX, SizeX) && Touches(low.Y, OriginY, SizeY) && Touches(low.Z, OriginZ, SizeZ);
        }

        /// <summary>Hands over a chunk (null = not there: air).</summary>
        public void SetChunk(int index, ChunkData? chunk) => _chunks[index] = chunk;

        /// <summary>Lets go of the world's chunks once the work is done, so an unloaded one is not kept alive.</summary>
        public void DropChunks() => Array.Clear(_chunks, 0, _chunks.Length);

        /// <summary>
        /// Works out <see cref="Light"/> and <see cref="Aim"/>; false when nothing has changed since the last time. The skylight
        /// is the dear part. It follows the box at once and an edited world after <paramref name="skyEvery"/> seconds.
        /// </summary>
        /// <param name="stops">By block id: whether the block stops light.</param>
        /// <param name="tone">See <see cref="ToneLight"/>.</param>
        /// <param name="now">The clock, in seconds.</param>
        /// <param name="skyEvery">The least time between two skylights of the same box.</param>
        public bool Solve(bool[] stops, ToneLight tone, double now, double skyEvery)
        {
            bool sameRules = ReferenceEquals(_stops, stops); // else the ids may mean other blocks now
            _stops = stops ?? throw new ArgumentNullException(nameof(stops));
            ulong blocks = BlocksKey();
            ulong light = SourcesKey(blocks);
            bool moved = _skyX != OriginX || _skyY != OriginY || _skyZ != OriginZ;
            bool skyDue = !_skySolved || !sameRules || moved || (blocks != _skyKey && now - _skyAt >= skyEvery);
            if (_solved && sameRules && light == _lightKey && !skyDue)
            {
                return false;
            }

            ReadSolid();
            Flood();
            if (skyDue)
            {
                SolveSky();
                (_skyKey, _skyAt, _skySolved) = (blocks, now, true);
                (_skyX, _skyY, _skyZ) = (OriginX, OriginY, OriginZ);
            }

            Pack(tone);
            _lightKey = light;
            _solved = true;
            return true;
        }

        private static bool Touches(int chunkLow, int boxLow, int size)
            => chunkLow + ChunkSide > boxLow - Margin && chunkLow < boxLow + size + Margin;

        private ushort IdAt(int x, int y, int z)
        {
            int cx = FloorDiv(x, ChunkSide) - _chunkX, cy = FloorDiv(y, ChunkSide) - _chunkY, cz = FloorDiv(z, ChunkSide) - _chunkZ;
            if ((uint)cx >= ChunksWide || (uint)cy >= ChunksHigh || (uint)cz >= ChunksWide)
            {
                return BlockId.AirValue;
            }

            var chunk = _chunks[(((cz * ChunksHigh) + cy) * ChunksWide) + cx];
            return chunk == null
                ? BlockId.AirValue
                : chunk.RawBlocks[WorldConstants.LocalIndex(x - ((cx + _chunkX) * ChunkSide), y - ((cy + _chunkY) * ChunkSide), z - ((cz + _chunkZ) * ChunkSide))];
        }

        private bool Stops(ushort id) => id < _stops.Length && _stops[id];

        /// <summary>A number for all blocks handed over and the place of the box: another one means something has changed.</summary>
        private ulong BlocksKey()
        {
            ulong key = 14695981039346656037UL;
            key = (key ^ (uint)OriginX) * HashPrime;
            key = (key ^ (uint)OriginY) * HashPrime;
            key = (key ^ (uint)OriginZ) * HashPrime;
            foreach (var chunk in _chunks)
            {
                if (chunk == null)
                {
                    key = (key ^ 1UL) * HashPrime;
                    continue;
                }

                foreach (ulong four in MemoryMarshal.Cast<ushort, ulong>(chunk.RawBlocks))
                {
                    key = (key ^ four) * HashPrime;
                    key ^= key >> 29; // the product carries upward only: without this the high ids would hardly count
                }
            }

            return key;
        }

        /// <summary>The same with the light sources. Their order says nothing (they come out of dictionaries), so each counts by itself.</summary>
        private ulong SourcesKey(ulong key)
        {
            ulong sum = 0;
            foreach (var (pos, rgb) in Sources)
            {
                ulong one = ((ulong)(uint)pos.X * 73856093UL) ^ ((ulong)(uint)pos.Y * 19349663UL) ^ ((ulong)(uint)pos.Z * 83492791UL) ^ ((ulong)(uint)rgb << 32);
                one = (one ^ (one >> 31)) * HashPrime;
                sum += one ^ (one >> 27);
            }

            return (key ^ sum) * HashPrime;
        }

        private void ReadSolid()
        {
            int lowY = OriginY - Margin, lowZ = OriginZ - Margin;
            for (int z = 0, row = 0; z < GridZ; z++)
            {
                for (int y = 0; y < GridY; y++, row += GridX)
                {
                    ReadRow(row, lowY + y, lowZ + z);
                }
            }
        }

        /// <summary>One row of cells along x: a chunk holds sixteen of them side by side.</summary>
        private void ReadRow(int row, int y, int z)
        {
            int cy = FloorDiv(y, ChunkSide), cz = FloorDiv(z, ChunkSide), lowX = OriginX - Margin;
            for (int x = lowX; x < lowX + GridX;)
            {
                int cx = FloorDiv(x, ChunkSide);
                int end = Math.Min((cx + 1) * ChunkSide, lowX + GridX);
                var chunk = _chunks[((((cz - _chunkZ) * ChunksHigh) + cy - _chunkY) * ChunksWide) + cx - _chunkX];
                if (chunk == null)
                {
                    Array.Clear(_solid, row + x - lowX, end - x);
                }
                else
                {
                    var ids = chunk.RawBlocks.Slice(WorldConstants.LocalIndex(x - (cx * ChunkSide), y - (cy * ChunkSide), z - (cz * ChunkSide)), end - x);
                    for (int i = 0; i < ids.Length; i++)
                    {
                        _solid[row + x - lowX + i] = Stops(ids[i]);
                    }
                }

                x = end;
            }
        }

        /// <summary>The mesher's flood, once for each reach, the longest first: a lamp starts at full level and loses one a
        /// block, a natural emitter starts lower and is gone after its own few blocks; where two meet the brighter one wins.</summary>
        private void Flood()
        {
            foreach (int i in _lit)
            {
                _r[i] = _g[i] = _b[i] = 0f;
            }

            _lit.Clear();
            for (int reach = Reach; reach >= 1; reach--)
            {
                float top = reach >= Reach ? Reach : Reach * NaturalLevel;
                if (Seed(reach, top))
                {
                    Spread(top / reach);
                }
            }
        }

        private bool Seed(int reach, float top)
        {
            _queue.Clear();
            foreach (var (pos, rgb) in Sources)
            {
                int x = pos.X - OriginX + Margin, y = pos.Y - OriginY + Margin, z = pos.Z - OriginZ + Margin;
                if (rgb == 0 || BlockLight.RadiusFrom(rgb) != reach || (uint)x >= GridX || (uint)y >= GridY || (uint)z >= GridZ)
                {
                    continue;
                }

                int cell = (((z * GridY) + y) * GridX) + x;
                Raise(cell, cell, ((rgb >> 16) & 255) / 255f * top, ((rgb >> 8) & 255) / 255f * top, (rgb & 255) / 255f * top);
                _queue.Enqueue(cell);
            }

            return _queue.Count > 0;
        }

        private void Spread(float step)
        {
            while (_queue.Count > 0)
            {
                int cell = _queue.Dequeue();
                float r = Math.Max(0f, _r[cell] - step), g = Math.Max(0f, _g[cell] - step), b = Math.Max(0f, _b[cell] - step);
                if (r <= 0f && g <= 0f && b <= 0f)
                {
                    continue;
                }

                int x = cell % GridX, y = cell / GridX % GridY, z = cell / StepZ;
                for (int f = 0; f < WayX.Length; f++)
                {
                    int nx = x + WayX[f], ny = y + WayY[f], nz = z + WayZ[f];
                    if ((uint)nx >= GridX || (uint)ny >= GridY || (uint)nz >= GridZ)
                    {
                        continue;
                    }

                    int next = cell + WayX[f] + (WayY[f] * StepY) + (WayZ[f] * StepZ);
                    if (!_solid[next] && Raise(next, _from[cell], r, g, b))
                    {
                        _queue.Enqueue(next);
                    }
                }
            }
        }

        /// <summary>Lifts a cell to at least that light; false when it already has it in every colour. The source that brings
        /// the most counts as where its light comes from.</summary>
        private bool Raise(int cell, int source, float r, float g, float b)
        {
            float hadR = _r[cell], hadG = _g[cell], hadB = _b[cell];
            bool dark = hadR <= 0f && hadG <= 0f && hadB <= 0f;
            if (!dark && r <= hadR && g <= hadG && b <= hadB)
            {
                return false;
            }

            if (dark)
            {
                _lit.Add(cell);
            }

            if (dark || Luma(r, g, b) > Luma(hadR, hadG, hadB))
            {
                _from[cell] = source;
            }

            _r[cell] = Math.Max(hadR, r);
            _g[cell] = Math.Max(hadG, g);
            _b[cell] = Math.Max(hadB, b);
            return true;
        }

        private static float Luma(float r, float g, float b) => (0.299f * r) + (0.587f * g) + (0.114f * b);

        private void SolveSky()
        {
            _skylight.Begin(_blockAt, _stopsId, OriginX, OriginY, OriginZ);
            MarkRock();
            for (int z = 0, i = 0; z < SizeZ; z++)
            {
                for (int y = 0; y < SizeY; y++)
                {
                    int cell = (((((z + Margin) * GridY) + y + Margin) * GridX) + Margin);
                    for (int x = 0; x < SizeX; x++, i++, cell++)
                    {
                        // A solid cell takes the light of the one on top of it: that counts only where the cell is a lamp.
                        int up = _solid[cell] ? 1 : 0;
                        _sky[i] = up == 1 && _solid[cell + StepY]
                            ? (byte)0
                            : ToByte(Math.Max(_skylight.At(OriginX + x, OriginY + y + up, OriginZ + z), UnderRock(cell) ? 0f : RoomSky));
                    }
                }
            }

            _skylight.End();
        }

        /// <summary>Marks what lies under rock: three light-stopping blocks on top of each other (<see cref="SkylightRules.CoverSolid"/>)
        /// somewhere above. The floors and the roof of a house are thinner, however many there are. What the grid does not see
        /// of a cover above it counts as rock.</summary>
        private void MarkRock()
        {
            int lowX = OriginX - Margin, topY = OriginY - Margin + GridY, lowZ = OriginZ - Margin;
            for (int y = GridY - 1; y >= 0; y--)
            {
                for (int z = 0; z < GridZ; z++)
                {
                    int cell = ((z * GridY) + y) * GridX;
                    for (int x = 0; x < GridX; x++, cell++)
                    {
                        _rock[cell] = y >= GridY - 2
                            ? _skylight.Top(lowX + x, lowZ + z) >= topY
                            : _rock[cell + StepY] || (_solid[cell] && _solid[cell + StepY] && _solid[cell + (2 * StepY)]);
                    }
                }
            }
        }

        /// <summary>Whether a cell of the box lies under rock with all four beside it: under a wall of the storey above only its own
        /// column does.</summary>
        private bool UnderRock(int cell)
            => _rock[cell] && _rock[cell + 1] && _rock[cell - 1] && _rock[cell + StepZ] && _rock[cell - StepZ];

        private void Pack(ToneLight tone)
        {
            for (int z = 0, i = 0; z < SizeZ; z++)
            {
                for (int y = 0; y < SizeY; y++)
                {
                    int cell = (((((z + Margin) * GridY) + y + Margin) * GridX) + Margin);
                    for (int x = 0; x < SizeX; x++, i++, cell++)
                    {
                        PackCell(i, cell, tone);
                    }
                }
            }
        }

        private void PackCell(int i, int cell, ToneLight tone)
        {
            float r = _r[cell], g = _g[cell], b = _b[cell];
            bool lit = r > 0f || g > 0f || b > 0f;
            bool open = lit || !_solid[cell]; // a lamp in its own cube shines, solid as it is
            int at = i * 4;
            float aimX = 0f, aimY = 0f, aimZ = 0f;
            if (lit)
            {
                (aimX, aimY, aimZ) = AimOf(cell);
                r /= Reach;
                g /= Reach;
                b /= Reach;
                tone(ref r, ref g, ref b);
            }

            Light[at] = Root(r);
            Light[at + 1] = Root(g);
            Light[at + 2] = Root(b);
            Light[at + 3] = open ? (byte)255 : (byte)0;
            Aim[at] = ToByte((aimX * 0.5f) + 0.5f);
            Aim[at + 1] = ToByte((aimY * 0.5f) + 0.5f);
            Aim[at + 2] = ToByte((aimZ * 0.5f) + 0.5f);
            Aim[at + 3] = open ? _sky[i] : (byte)0;
        }

        /// <summary>The way from a lit cell to its light: straight to the source when it lies in sight, else to where it is
        /// brighter — the open door and not the wall behind which the lamp hangs.</summary>
        private (float X, float Y, float Z) AimOf(int cell)
        {
            int source = _from[cell];
            int x = cell % GridX, y = cell / GridX % GridY, z = cell / StepZ;
            float dx = (source % GridX) - x, dy = (source / GridX % GridY) - y, dz = (source / StepZ) - z;
            if (source != cell && !InSight(x, y, z, dx, dy, dz))
            {
                (dx, dy, dz) = Brighter(cell, x, y, z); // none where it is as bright on two opposite sides
            }

            float length = (float)Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            return length > 1e-6f ? (dx / length, dy / length, dz / length) : (0f, 0f, 0f);
        }

        private bool InSight(int x, int y, int z, float dx, float dy, float dz)
        {
            int steps = (int)(2f * Math.Max(Math.Abs(dx), Math.Max(Math.Abs(dy), Math.Abs(dz))));
            for (int s = 1; s < steps - 1; s++) // the last half step lies in the source itself
            {
                float t = s / (float)steps;
                int sx = (int)(x + (dx * t) + 0.5f), sy = (int)(y + (dy * t) + 0.5f), sz = (int)(z + (dz * t) + 0.5f);
                if (_solid[(((sz * GridY) + sy) * GridX) + sx] && !IsSource(sx, sy, sz))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsSource(int x, int y, int z)
        {
            int cell = (((z * GridY) + y) * GridX) + x;
            return Luma(_r[cell], _g[cell], _b[cell]) > 0f; // a solid cell is lit only when it shines itself
        }

        /// <summary>The way it gets brighter around a cell. Rock says nothing: counted as dark, every wall, floor and ceiling would
        /// push the way off itself, toward cells that are darker than this one.</summary>
        private (float X, float Y, float Z) Brighter(int cell, int x, int y, int z)
        {
            float own = Luma(_r[cell], _g[cell], _b[cell]);
            float gx = 0f, gy = 0f, gz = 0f;
            for (int f = 0; f < WayX.Length; f++)
            {
                if ((uint)(x + WayX[f]) >= GridX || (uint)(y + WayY[f]) >= GridY || (uint)(z + WayZ[f]) >= GridZ)
                {
                    continue;
                }

                int next = cell + WayX[f] + (WayY[f] * StepY) + (WayZ[f] * StepZ);
                float luma = Luma(_r[next], _g[next], _b[next]);
                if (_solid[next] && luma <= 0f)
                {
                    continue;
                }

                gx += WayX[f] * (luma - own);
                gy += WayY[f] * (luma - own);
                gz += WayZ[f] * (luma - own);
            }

            return (gx, gy, gz);
        }

        private static byte Root(float light) => light <= 0f ? (byte)0 : ToByte((float)Math.Sqrt(light / Peak));

        private static byte ToByte(float v) => v <= 0f ? (byte)0 : v >= 1f ? (byte)255 : (byte)((v * 255f) + 0.5f);

        private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -(((-a) + b - 1) / b);
    }
}
