// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The drawn details of a hull: one bell per engine (#4763) and the raised plates over its outer faces (#4764). Made once from the
    /// whole hull and read chunk by chunk while its meshes are built, so a detail never depends on the chunk grid. Only the picture:
    /// nothing here reaches the save, the server, the air of a room or a collider. Everything that draws a ship makes its plan from the
    /// same cells, so a ship looks the same landed, in flight, in the menu and in an editor. After <see cref="Build"/> it is only read
    /// (by any thread), except <see cref="ForgetAround"/>. See docs/developer/LOOK.md.
    /// </summary>
    public sealed partial class HullDetailPlan
    {
        /// <summary>The glow of an ordinary ship's engines, like its plumes; raiders and Guardians burn red.</summary>
        public const int EngineBlue = 0x9AD8FF, EngineRed = 0xFF5A38;

        /// <summary>The hull metal that takes the ship's paint.</summary>
        private const string SkinKey = "iron_wall";

        /// <summary>A cluster of engine cells above this size gets a bell only when the opening is a real part of it: the giant ships'
        /// engines are bells built of blocks, and a bell in their wall would be nonsense.</summary>
        private const int BuiltBellCells = 32;

        private static readonly IReadOnlyList<HullBell> NoBells = Array.Empty<HullBell>();
        private static readonly IReadOnlyList<HullPlate> NoPlates = Array.Empty<HullPlate>();

        private readonly Dictionary<ChunkCoord, List<HullBell>> _bells = new Dictionary<ChunkCoord, List<HullBell>>();
        private readonly Dictionary<ChunkCoord, List<HullPlate>> _plates = new Dictionary<ChunkCoord, List<HullPlate>>();

        private readonly Dictionary<ChunkCoord, List<Vector3i>> _belly = new Dictionary<ChunkCoord, List<Vector3i>>();
        private readonly HashSet<Vector3i> _bellyCells = new HashSet<Vector3i>();

        private HullDetailPlan(HullDetailOptions options)
        {
            Level = options.Level;
            EngineRgb = options.EngineRgb;
            FlatPanels = options.FlatPanels && options.Level == HullDetailLevel.Potato;
        }

        public HullDetailLevel Level { get; }

        public int EngineRgb { get; }

        /// <summary>Whether the hull shows the old flat panels in place of raised plates.</summary>
        public bool FlatPanels { get; }

        public int BellCount { get; private set; }

        public int PlateCount { get; private set; }

        public IEnumerable<HullBell> Bells
        {
            get
            {
                foreach (var list in _bells.Values)
                {
                    foreach (var bell in list)
                    {
                        yield return bell;
                    }
                }
            }
        }

        public IEnumerable<HullPlate> Plates
        {
            get
            {
                foreach (var list in _plates.Values)
                {
                    foreach (var plate in list)
                    {
                        yield return plate;
                    }
                }
            }
        }

        public static HullDetailPlan Build(IReadOnlyCollection<HullCell> cells, GameContent content, HullDetailOptions options)
        {
            if (cells is null)
            {
                throw new ArgumentNullException(nameof(cells));
            }

            if (content is null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            if (options is null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            var plan = new HullDetailPlan(options);
            var grid = HullCellGrid.Read(cells, content);
            if (grid == null)
            {
                return plan;
            }

            var behindBells = plan.PlaceBells(grid);
            if (options.Plates && options.Belly && !options.Large)
            {
                plan.CloseBelly(grid, options);
            }

            if (options.Plates && options.Level != HullDetailLevel.Potato)
            {
                ushort skin = content.GetBlock(SkinKey)?.NumericId.Value ?? 0;
                new PlateLayout(grid, options, behindBells, plan._bellyCells, skin).Place(plan.Add);
            }

            return plan;
        }

        /// <summary>Whether the underside of a block is drawn as painted hull metal: seen from below the floors of the rooms are the belly of
        /// the ship, and their colours are for the inside.</summary>
        public bool WearsHullBelow(int x, int y, int z) => _bellyCells.Contains(new Vector3i(x, y, z));

        public IReadOnlyList<HullBell> BellsIn(ChunkCoord chunk) => _bells.TryGetValue(chunk, out var list) ? list : NoBells;

        public IReadOnlyList<HullPlate> PlatesIn(ChunkCoord chunk) => _plates.TryGetValue(chunk, out var list) ? list : NoPlates;

        /// <summary>The chunks whose details differ from those of <paramref name="other"/>: they are meshed again when a block of the hull
        /// changed.</summary>
        public HashSet<ChunkCoord> ChunksUnlike(HullDetailPlan other)
        {
            var changed = new HashSet<ChunkCoord>();
            Unlike(_bells, other._bells, changed);
            Unlike(other._bells, _bells, changed);
            Unlike(_plates, other._plates, changed);
            Unlike(other._plates, _plates, changed);
            Unlike(_belly, other._belly, changed);
            Unlike(other._belly, _belly, changed);
            return changed;
        }

        /// <summary>
        /// A block of a big structure changed: its details that touch the cell or a neighbour of it go, and the rest stays as it is. The
        /// caller meshes the changed cell's chunk and the 26 around it again. Making the plan anew would read the whole station for
        /// every block somebody takes out of it; that happens when the structure is next built as a whole.
        /// </summary>
        public void ForgetAround(Vector3i cell)
        {
            _bellyCells.Remove(cell);
            var own = WorldConstants.WorldToChunk(cell);
            for (int i = 0; i < 27; i++)
            {
                var chunk = new ChunkCoord(own.X + (i % 3) - 1, own.Y + ((i / 3) % 3) - 1, own.Z + (i / 9) - 1);
                if (_bells.TryGetValue(chunk, out var bells))
                {
                    BellCount -= bells.RemoveAll(b => Near(cell.X, b.X, b.W) && Near(cell.Y, b.Y, b.H) && Near(cell.Z, b.Z, 1));
                }

                if (_plates.TryGetValue(chunk, out var plates))
                {
                    PlateCount -= plates.RemoveAll(p => Touches(p, cell));
                }
            }
        }

        private static bool Near(int at, int from, int size) => at >= from - 1 && at <= from + size;

        private static bool Touches(in HullPlate p, Vector3i cell)
        {
            var end = p.Cell(p.A - 1, p.B - 1);
            return Near(cell.X, p.X, end.X - p.X + 1) && Near(cell.Y, p.Y, end.Y - p.Y + 1) && Near(cell.Z, p.Z, end.Z - p.Z + 1);
        }

        private static void Unlike<T>(Dictionary<ChunkCoord, List<T>> mine, Dictionary<ChunkCoord, List<T>> others, HashSet<ChunkCoord> changed)
            where T : struct, IEquatable<T>
        {
            foreach (var kv in mine)
            {
                bool same = others.TryGetValue(kv.Key, out var list) ? Same(kv.Value, list) : kv.Value.Count == 0;
                if (!same)
                {
                    changed.Add(kv.Key);
                }
            }
        }

        private static bool Same<T>(List<T> a, List<T> b)
            where T : struct, IEquatable<T>
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            var set = new HashSet<T>(a);
            return set.SetEquals(b);
        }

        private void CloseBelly(HullCellGrid grid, HullDetailOptions options)
        {
            for (int x = grid.X0; x < grid.X0 + grid.W; x++)
            {
                for (int y = grid.Y0; y < grid.Y0 + grid.H; y++)
                {
                    for (int z = grid.Z0; z < grid.Z0 + grid.L; z++)
                    {
                        if (grid.Belly(x, y, z) && options.FaceTaken?.Invoke(x, y, z, HullFaces.Down) != true)
                        {
                            var cell = new Vector3i(x, y, z);
                            _bellyCells.Add(cell);
                            ListOf(_belly, cell).Add(cell);
                        }
                    }
                }
            }
        }

        /// <summary>One bell per engine whose opening looks outside. Returns the cells right behind the bells.</summary>
        private HashSet<(int X, int Y, int Z)> PlaceBells(HullCellGrid grid)
        {
            var behind = new HashSet<(int X, int Y, int Z)>();
            if (grid.Engines.Count == 0)
            {
                return behind;
            }

            var clusters = new Dictionary<(int X, int Y, int Z), int>();
            foreach (var cluster in EngineGroups.Split(grid.Engines, corners: true))
            {
                foreach (var c in cluster)
                {
                    clusters[c] = cluster.Count;
                }
            }

            foreach (var engine in EngineGroups.Find(grid.Engines, grid.Occupied))
            {
                if (!engine.HasOpening || !LooksOutside(grid, engine) || IsBuiltBell(engine, clusters[engine.Cells[0]]))
                {
                    continue;
                }

                Add(new HullBell(engine.X, engine.Y, engine.Z, engine.W, engine.H));
                for (int i = 0; i < engine.W * engine.H; i++)
                {
                    behind.Add((engine.X + (i % engine.W), engine.Y + (i / engine.W), engine.Z - 1));
                }
            }

            return behind;
        }

        private static bool IsBuiltBell(in EngineGroup engine, int cluster)
            => cluster > BuiltBellCells && engine.W * engine.H * 2 < Math.Max(engine.OpenCells, cluster / 2);

        private static bool LooksOutside(HullCellGrid grid, in EngineGroup engine)
        {
            for (int i = 0; i < engine.W * engine.H; i++)
            {
                if (!grid.Outdoors(engine.X + (i % engine.W), engine.Y + (i / engine.W), engine.Z - 1))
                {
                    return false;
                }
            }

            return true;
        }

        private void Add(HullBell bell)
        {
            BellCount++;
            ListOf(_bells, bell.Anchor).Add(bell);
        }

        private void Add(HullPlate plate)
        {
            PlateCount++;
            ListOf(_plates, plate.Anchor).Add(plate);
        }

        private static List<T> ListOf<T>(Dictionary<ChunkCoord, List<T>> chunks, Vector3i anchor)
        {
            var coord = WorldConstants.WorldToChunk(anchor);
            if (!chunks.TryGetValue(coord, out var list))
            {
                chunks[coord] = list = new List<T>();
            }

            return list;
        }
    }
}
