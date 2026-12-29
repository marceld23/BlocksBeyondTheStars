// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The flying escort cruiser's hull (#4739): the blocks of its own ship template, so the ship a pilot fights is the ship whose
    /// wreck stays behind. The client builds it from its own content — the server sends nothing for it — and once per content.
    /// <list type="bullet">
    /// <item><b>Only the outside.</b> The hull doors are shut (<see cref="CloseDoor"/>), and what open space cannot reach is one
    /// solid filling: nobody sees the decks in the fight, and a mesher draws no inner face.</item>
    /// <item><b>Lights.</b> The panes of the bridge and the portholes, and the discs inside the engine bells, are lists of their
    /// own (<see cref="Windows"/>, <see cref="EngineGlow"/>), so the view can let them glow; behind a pane the hull is solid.</item>
    /// <item><b>Two pictures.</b> Near by the blocks (<see cref="Chunks"/>); far away one skin with the same outline in flat
    /// colours, its faces merged (<see cref="Skin"/>).</item>
    /// <item><b>The trim</b> (#4766, <see cref="GiantShipTrim"/>): slopes, small parts and red running lights, laid last. Only the
    /// near picture shows it; the far skin and what a shot meets (<see cref="DistanceToHull"/>) are the plain ship.</item>
    /// </list>
    /// Unity-free and never changed once built. Positions are in cells (cell x spans x … x + 1); <see cref="ToModel"/> turns them
    /// into the model's frame — flight units round the middle of the ship, the bow at +Z.
    /// </summary>
    public sealed class EscortCruiserHull
    {
        /// <summary>The largest opening in a hull side that counts as a door, in cells.</summary>
        private const int MaxDoorCells = 24;

        /// <summary>What lies behind the skin, and the leaf of a shut hull door.</summary>
        private const string FillingKey = "iron_block", DoorKey = "steel_wall";

        private static readonly Vector3i[] Steps =
        {
            new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 1, 0), new Vector3i(0, -1, 0), new Vector3i(0, 0, 1), new Vector3i(0, 0, -1),
        };

        private readonly ushort[] _blocks; // the shut ship, then (Fill) the outside picture: 0 = open space
        private readonly bool[] _open;     // open space reaches this cell (air, or a slab or stair it shines past)
        private readonly Dictionary<int, (int Tint, int Glow)> _mods = new Dictionary<int, (int Tint, int Glow)>();
        private readonly Dictionary<int, int> _shapes = new Dictionary<int, int>();
        private readonly HashSet<int> _panes = new HashSet<int>();
        private readonly HashSet<int> _engineDiscs = new HashSet<int>();
        private readonly HashSet<int> _parts = new HashSet<int>(); // small parts of the trim, on cells of open space

        private EscortCruiserHull(GiantSpaceLayout ship)
        {
            Width = ship.Width;
            Height = ship.Height;
            Length = ship.Length;
            _blocks = (ushort[])ship.Blocks.Clone();
            _open = new bool[_blocks.Length];
        }

        public int Width { get; }

        public int Height { get; }

        public int Length { get; }

        /// <summary>Half the ship's size in flight units.</summary>
        public Vector3f HalfSize => new Vector3f(Width * 0.5f * Scale, Height * 0.5f * Scale, Length * 0.5f * Scale);

        /// <summary>The front end of the long barrel, in the model's frame: the middle of the foremost blocks.</summary>
        public Vector3f Muzzle { get; private set; }

        /// <summary>The engines, in cells: one exhaust per bell.</summary>
        public IReadOnlyList<ShipExhausts.Exhaust> Engines { get; private set; } = Array.Empty<ShipExhausts.Exhaust>();

        /// <summary>The 16³ chunks that carry a face of the outside.</summary>
        public IReadOnlyList<ChunkCoord> Chunks { get; private set; } = Array.Empty<ChunkCoord>();

        /// <summary>How many block faces the outside has (the near picture draws two triangles for each).</summary>
        public int OpenFaces { get; private set; }

        /// <summary>The far picture; <see cref="HullFace.Look"/> − 1 is the index into <see cref="SkinBlocks"/>.</summary>
        public IReadOnlyList<HullFace> Skin { get; private set; } = Array.Empty<HullFace>();

        /// <summary>The blocks of the skin's colours, and their dyes (0 = none).</summary>
        public ushort[] SkinBlocks { get; private set; } = Array.Empty<ushort>();

        /// <summary>See <see cref="SkinBlocks"/>.</summary>
        public int[] SkinTints { get; private set; } = Array.Empty<int>();

        /// <summary>The panes that glow red.</summary>
        public IReadOnlyList<HullFace> Windows { get; private set; } = Array.Empty<HullFace>();

        /// <summary>The glowing discs inside the engine bells.</summary>
        public IReadOnlyList<HullFace> EngineGlow { get; private set; } = Array.Empty<HullFace>();

        private static float Scale => EscortCruiserRules.FlightScale;

        /// <summary>A point in cells as a point of the model's frame.</summary>
        public Vector3f ToModel(float x, float y, float z)
            => new Vector3f((x - (Width * 0.5f)) * Scale, (y - (Height * 0.5f)) * Scale, (z - (Length * 0.5f)) * Scale);

        /// <summary>The block of a cell in the outside picture: 0 in open space, the filling where nobody sees it.</summary>
        public ushort BlockAt(int x, int y, int z) => InBounds(x, y, z) ? _blocks[Index(x, y, z)] : (ushort)0;

        /// <summary>The packed shape of a cell (0 = a cube).</summary>
        public int ShapeAt(int x, int y, int z) => InBounds(x, y, z) && _shapes.TryGetValue(Index(x, y, z), out int s) ? s : 0;

        /// <summary>The dye and the glow of a cell.</summary>
        public (int Tint, int Glow) ModifierAt(int x, int y, int z)
            => InBounds(x, y, z) && _mods.TryGetValue(Index(x, y, z), out var m) ? m : (0, 0);

        /// <summary>How far the line from <paramref name="from"/> along <paramref name="direction"/> (model frame, any length) runs
        /// until it meets a block, in flight units; −1 when it passes the ship.</summary>
        public float DistanceToHull(Vector3f from, Vector3f direction)
        {
            float length = (float)Math.Sqrt((direction.X * direction.X) + (direction.Y * direction.Y) + (direction.Z * direction.Z));
            if (!(length > 1e-4f))
            {
                return -1f;
            }

            var d = new Vector3f(direction.X / length, direction.Y / length, direction.Z / length);
            var half = HalfSize;
            float enter = 0f, leave = float.MaxValue;
            if (!Clip(from.X, d.X, half.X, ref enter, ref leave) || !Clip(from.Y, d.Y, half.Y, ref enter, ref leave)
                || !Clip(from.Z, d.Z, half.Z, ref enter, ref leave))
            {
                return -1f;
            }

            float step = Scale * 0.4f; // finer than a block: only a grazed edge can be missed
            for (float t = enter; t <= leave; t += step)
            {
                int x = (int)Math.Floor(((from.X + (d.X * t)) / Scale) + (Width * 0.5f));
                int y = (int)Math.Floor(((from.Y + (d.Y * t)) / Scale) + (Height * 0.5f));
                int z = (int)Math.Floor(((from.Z + (d.Z * t)) / Scale) + (Length * 0.5f));
                if (BlockAt(x, y, z) != 0 && !_parts.Contains(Index(x, y, z)))
                {
                    return t;
                }
            }

            return -1f;
        }

        /// <summary>Builds the hull in one go; null when the content holds no such ship.</summary>
        public static EscortCruiserHull? Build(GameContent? content)
        {
            var steps = new Builder(content);
            while (!steps.Next())
            {
            }

            return steps.Hull;
        }

        /// <summary>The build in slices, for a client without worker threads (the browser): one <see cref="Next"/> per frame.</summary>
        public sealed class Builder
        {
            private readonly GameContent? _content;
            private readonly StructureTemplate? _template;
            private GiantSpaceLayout? _ship;
            private EscortCruiserHull? _hull;
            private int _step;

            public Builder(GameContent? content)
            {
                _content = content;
                _template = content?.GetGiantShip(CruiserWreckRules.TemplateKey);
            }

            /// <summary>The finished hull; null until then, and for content without the ship.</summary>
            public EscortCruiserHull? Hull { get; private set; }

            /// <summary>Does the next slice. True once there is nothing left to do.</summary>
            public bool Next()
            {
                if (_content is null || _template is null)
                {
                    return true;
                }

                switch (_step++)
                {
                    case 0:
                        _ship = GiantShipGenerator.BuildIntact(_template, _content);
                        return false;
                    case 1:
                        _hull = new EscortCruiserHull(_ship!);
                        _hull.CloseDoors(_ship!, _content);
                        _hull.FloodOpenSpace(_ship!, _content);
                        return false;
                    case 2:
                        _hull!.FindParts(_content);
                        _hull.Fill(_ship!, _content);
                        return false;
                    case 3:
                        _hull!.MergeSkin();
                        return false;
                    case 4:
                        _hull!.LayTrim(_ship!);
                        Hull = _hull;
                        return true;
                    default:
                        return true;
                }
            }
        }

        // ---------------------------------------------------------------- the build

        /// <summary>Shuts every hull door: in flight the ship is closed, and its decks are nobody's to see.</summary>
        private void CloseDoors(GiantSpaceLayout ship, GameContent content)
        {
            ushort leaf = IdOf(content, DoorKey, IdOf(content, FillingKey, 1));
            foreach (var m in ship.Markers)
            {
                if (m.Type == GiantShipRules.EntranceMarker)
                {
                    CloseDoor(m.LocalPos, leaf);
                }
            }
        }

        /// <summary>From an entrance straight out to the nearest side of the ship: the outermost opening that is no bigger than a
        /// door gets a leaf.</summary>
        private void CloseDoor(Vector3i at, ushort leaf)
        {
            bool alongX = Math.Min(at.X, Width - 1 - at.X) <= Math.Min(at.Z, Length - 1 - at.Z);
            int start = alongX ? at.X : at.Z, end = (alongX ? Width : Length) - 1;
            int step = start * 2 > end ? 1 : -1;
            List<Vector3i>? door = null;
            for (int i = start; i >= 0 && i <= end; i += step)
            {
                var cell = alongX ? new Vector3i(i, at.Y, at.Z) : new Vector3i(at.X, at.Y, i);
                if (_blocks[Index(cell.X, cell.Y, cell.Z)] != 0)
                {
                    break;
                }

                door = Opening(cell, alongX) ?? door;
            }

            foreach (var cell in door ?? new List<Vector3i>())
            {
                _blocks[Index(cell.X, cell.Y, cell.Z)] = leaf;
            }
        }

        /// <summary>The empty cells round <paramref name="from"/> in its own slice of the ship; null when they are more than a door
        /// or run to the edge of the ship's box.</summary>
        private List<Vector3i>? Opening(Vector3i from, bool alongX)
        {
            var cells = new List<Vector3i> { from };
            var seen = new HashSet<Vector3i> { from };
            for (int i = 0; i < cells.Count; i++)
            {
                foreach (var s in Steps)
                {
                    if ((alongX ? s.X : s.Z) != 0)
                    {
                        continue;
                    }

                    var n = cells[i] + s;
                    if (!InBounds(n.X, n.Y, n.Z) || cells.Count > MaxDoorCells)
                    {
                        return null;
                    }

                    if (_blocks[Index(n.X, n.Y, n.Z)] == 0 && seen.Add(n))
                    {
                        cells.Add(n);
                    }
                }
            }

            return cells;
        }

        /// <summary>Marks what open space reaches: air from outside, and past slabs and stairs. Glass stops it.</summary>
        private void FloodOpenSpace(GiantSpaceLayout ship, GameContent content)
        {
            var queue = new Queue<Vector3i>();
            void Visit(int x, int y, int z)
            {
                if (!InBounds(x, y, z))
                {
                    return;
                }

                int i = Index(x, y, z);
                if (!_open[i] && (_blocks[i] == 0 || !ShapeCode.IsCube(ship.GetShape(x, y, z))))
                {
                    _open[i] = true;
                    queue.Enqueue(new Vector3i(x, y, z));
                }
            }

            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    bool side = x == 0 || y == 0 || x == Width - 1 || y == Height - 1;
                    for (int z = 0; z < Length; z += side || Length < 2 ? 1 : Length - 1)
                    {
                        Visit(x, y, z);
                    }
                }
            }

            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var s in Steps)
                {
                    Visit(p.X + s.X, p.Y + s.Y, p.Z + s.Z);
                }
            }
        }

        /// <summary>The panes, the engines and the muzzle, read from the real blocks before the filling covers the inside.</summary>
        private void FindParts(GameContent content)
        {
            var glass = new HashSet<ushort> { IdOf(content, "glass", 0), IdOf(content, "glass_clear", 0) };
            ushort disc = IdOf(content, "engine_panel", 0), nozzle = IdOf(content, "engine_nozzle", 0);
            var nozzles = new List<(int X, int Y, int Z)>();
            var front = new BoundsOf();
            for (int i = 0; i < _blocks.Length; i++)
            {
                ushort b = _blocks[i];
                if (b == 0)
                {
                    continue;
                }

                var c = CellOf(i);
                front.Add(c);
                if (b == nozzle)
                {
                    nozzles.Add((c.X, c.Y, c.Z));
                }
                else if (glass.Contains(b) && Seen(c))
                {
                    _panes.Add(i);
                }
                else if (b == disc && OpenAt(c.X, c.Y, c.Z - 1))
                {
                    _engineDiscs.Add(i);
                }
            }

            Muzzle = ToModel(front.MiddleX, front.MiddleY, front.Z + 1);
            Engines = Bells(nozzles);
        }

        /// <summary>One exhaust per engine bell: the nozzle blocks that touch, over edges and corners too — a bell widens step by
        /// step, which <see cref="ShipExhausts.Find"/> would read as several rings. Its middle and size come from the faces that
        /// are open to the stern, as there.</summary>
        private List<ShipExhausts.Exhaust> Bells(List<(int X, int Y, int Z)> nozzles)
        {
            var bells = new List<ShipExhausts.Exhaust>();
            var left = new HashSet<(int X, int Y, int Z)>(nozzles);
            foreach (var first in nozzles)
            {
                if (!left.Remove(first))
                {
                    continue;
                }

                var bell = new List<(int X, int Y, int Z)> { first };
                float x = 0f, y = 0f;
                int faces = 0, rear = first.Z;
                for (int i = 0; i < bell.Count; i++)
                {
                    var c = bell[i];
                    if (BlockAt(c.X, c.Y, c.Z - 1) == 0)
                    {
                        x += c.X + 0.5f;
                        y += c.Y + 0.5f;
                        rear = Math.Min(rear, c.Z);
                        faces++;
                    }

                    for (int n = 0; n < 27; n++)
                    {
                        var next = (c.X + (n / 9) - 1, c.Y + (n / 3 % 3) - 1, c.Z + (n % 3) - 1);
                        if (left.Remove(next))
                        {
                            bell.Add(next);
                        }
                    }
                }

                if (faces > 0)
                {
                    bells.Add(new ShipExhausts.Exhaust(x / faces, y / faces, rear, faces));
                }
            }

            return bells;
        }

        /// <summary>Turns the ship into its outside picture: the seen blocks with their dye and shape, solid filling behind them.</summary>
        private void Fill(GiantSpaceLayout ship, GameContent content)
        {
            ushort filling = IdOf(content, FillingKey, 1);
            var chunks = new HashSet<ChunkCoord>();
            var seen = new bool[_blocks.Length];
            for (int i = 0; i < _blocks.Length; i++)
            {
                var c = CellOf(i);
                seen[i] = _blocks[i] != 0 && (_open[i] || Seen(c));
                foreach (var s in Steps)
                {
                    if (seen[i] && OpenAt(c.X + s.X, c.Y + s.Y, c.Z + s.Z))
                    {
                        OpenFaces++;
                        chunks.Add(WorldConstants.WorldToChunk(c));
                    }
                }
            }

            for (int i = 0; i < _blocks.Length; i++)
            {
                if (!seen[i])
                {
                    _blocks[i] = _open[i] ? (ushort)0 : filling;
                    continue;
                }

                if (_panes.Contains(i))
                {
                    _blocks[i] = filling; // the glowing pane lies in front of it
                    continue;
                }

                var c = CellOf(i);
                var mod = ship.GetModifier(c.X, c.Y, c.Z);
                if (mod != (0, 0))
                {
                    _mods[i] = mod;
                }

                int shape = ship.GetShape(c.X, c.Y, c.Z);
                if (shape != 0)
                {
                    _shapes[i] = shape;
                }
            }

            Chunks = new List<ChunkCoord>(chunks);
        }

        /// <summary>The far skin and the two lists of glowing faces, each merged into rectangles of one look.</summary>
        private void MergeSkin()
        {
            var looks = new Dictionary<(ushort Block, int Tint), int>();
            var blocks = new List<ushort>();
            var tints = new List<int>();
            int LookOf(int i)
            {
                var key = (_blocks[i], _mods.TryGetValue(i, out var m) ? m.Tint : 0);
                if (!looks.TryGetValue(key, out int look))
                {
                    looks[key] = look = blocks.Count + 1;
                    blocks.Add(key.Item1);
                    tints.Add(key.Item2);
                }

                return look;
            }

            // A slab or a stair counts as a full block here: from afar nobody tells.
            bool Air(int x, int y, int z) => BlockAt(x, y, z) == 0;
            Skin = HullFace.Merge(Width, Height, Length, (x, y, z, nx, ny, nz) =>
            {
                int i = Index(x, y, z);
                bool shown = _blocks[i] != 0 && !_panes.Contains(i) && Air(x + nx, y + ny, z + nz) && !(nz < 0 && _engineDiscs.Contains(i));
                return shown ? LookOf(i) : 0;
            });
            Windows = HullFace.Merge(Width, Height, Length, (x, y, z, nx, ny, nz)
                => _panes.Contains(Index(x, y, z)) && Air(x + nx, y + ny, z + nz) ? 1 : 0);
            EngineGlow = HullFace.Merge(Width, Height, Length, (x, y, z, nx, ny, nz)
                => nz < 0 && _engineDiscs.Contains(Index(x, y, z)) ? 1 : 0);
            SkinBlocks = blocks.ToArray();
            SkinTints = tints.ToArray();
        }

        /// <summary>#4766: the trim over the finished picture. What a slope lets the eye see beside it is the ship's own block again
        /// instead of the filling.</summary>
        private void LayTrim(GiantSpaceLayout ship)
        {
            if (ship.Trim is null)
            {
                return;
            }

            var plain = new HashSet<int>(_shapes.Keys);
            ship.Trim.Lay(_blocks, _mods, _shapes, lights: true);
            var chunks = new HashSet<ChunkCoord>(Chunks);
            foreach (int i in new List<int>(_shapes.Keys))
            {
                if (plain.Contains(i))
                {
                    continue;
                }

                var c = CellOf(i);
                chunks.Add(WorldConstants.WorldToChunk(c));
                if (ship.Blocks[i] == 0)
                {
                    _parts.Add(i);
                    continue;
                }

                foreach (var s in Steps)
                {
                    ShowOwnBlock(ship, new Vector3i(c.X + s.X, c.Y + s.Y, c.Z + s.Z));
                }
            }

            Chunks = new List<ChunkCoord>(chunks);
        }

        private void ShowOwnBlock(GiantSpaceLayout ship, Vector3i c)
        {
            int i = InBounds(c.X, c.Y, c.Z) ? Index(c.X, c.Y, c.Z) : -1;
            if (i < 0 || ship.Blocks[i] == 0 || _blocks[i] == ship.Blocks[i] || _panes.Contains(i))
            {
                return;
            }

            _blocks[i] = ship.Blocks[i];
            var mod = ship.GetModifier(c.X, c.Y, c.Z);
            if (mod != (0, 0))
            {
                _mods[i] = mod;
            }
        }

        // ---------------------------------------------------------------- small helpers

        /// <summary>The cells of the foremost slice met so far: its Z and the middle of its box.</summary>
        private sealed class BoundsOf
        {
            private int _minX, _maxX, _minY, _maxY;

            public int Z { get; private set; } = -1;

            public float MiddleX => (_minX + _maxX + 1) * 0.5f;

            public float MiddleY => (_minY + _maxY + 1) * 0.5f;

            public void Add(Vector3i c)
            {
                if (c.Z < Z)
                {
                    return;
                }

                if (c.Z > Z)
                {
                    (Z, _minX, _maxX, _minY, _maxY) = (c.Z, c.X, c.X, c.Y, c.Y);
                    return;
                }

                _minX = Math.Min(_minX, c.X);
                _maxX = Math.Max(_maxX, c.X);
                _minY = Math.Min(_minY, c.Y);
                _maxY = Math.Max(_maxY, c.Y);
            }
        }

        private static ushort IdOf(GameContent content, string key, ushort fallback) => content.GetBlock(key)?.NumericId.Value ?? fallback;

        private bool Seen(Vector3i c)
        {
            foreach (var s in Steps)
            {
                if (OpenAt(c.X + s.X, c.Y + s.Y, c.Z + s.Z))
                {
                    return true;
                }
            }

            return false;
        }

        private bool OpenAt(int x, int y, int z) => !InBounds(x, y, z) || _open[Index(x, y, z)];

        private bool InBounds(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < Width && y < Height && z < Length;

        private int Index(int x, int y, int z) => (((x * Height) + y) * Length) + z;

        private Vector3i CellOf(int index) => new Vector3i(index / Length / Height, index / Length % Height, index % Length);

        private static bool Clip(float from, float d, float half, ref float enter, ref float leave)
        {
            if (Math.Abs(d) < 1e-6f)
            {
                return Math.Abs(from) <= half;
            }

            float a = (-half - from) / d, b = (half - from) / d;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
            return enter <= leave;
        }
    }
}
