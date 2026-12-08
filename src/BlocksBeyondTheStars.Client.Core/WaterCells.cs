// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The water rules of one chunk build (#4298), with their answers kept for the build: which plant or slim prop stands
    /// in water (#1902, #4075 — <see cref="WetCell"/>), which neighbour a water face shows toward, how a surface cell is
    /// classified (<see cref="WaterSurface"/>) and the corner-smoothed surface weights (#1749). One instance per meshing
    /// thread, reused build after build through <see cref="Begin"/>; its delegates are bound once, so a build allocates
    /// none. Unity-free, so the headless tests run it on hand-built scenes.
    /// <para>A cell in a chunk the client does not hold is not open air (#987): the fluid rules ask
    /// <see cref="Loaded"/>, because "air above" makes water a surface and "air beside" makes it a waterfall.</para>
    /// </summary>
    public sealed class WaterCells
    {
        private readonly Dictionary<(int X, int Y, int Z), WaterSurfaceData> _surface = new Dictionary<(int X, int Y, int Z), WaterSurfaceData>();
        private readonly Dictionary<(int X, int Y, int Z), bool> _wetProps = new Dictionary<(int X, int Y, int Z), bool>();
        private readonly Func<int, int, int, ushort> _valueFn;
        private readonly Func<int, int, int, bool> _propCellFn;
        private Func<int, int, int, BlockId>? _block;
        private Func<int, int, int, bool>? _loaded;
        private Func<BlockId, bool>? _passable;
        private Func<BlockId, bool>? _prop;
        private BlockId _water;

        public WaterCells()
        {
            LoadedFn = Loaded;
            PassableFn = PassableInWater;
            _valueFn = (x, y, z) => _block!(x, y, z).Value;
            _propCellFn = IsPropCell;
        }

        /// <summary><see cref="Loaded"/> as a delegate, bound once.</summary>
        public Func<int, int, int, bool> LoadedFn { get; }

        /// <summary><see cref="PassableInWater"/> as a delegate, bound once.</summary>
        public Func<int, int, int, bool> PassableFn { get; }

        /// <summary>The water block of the content (air when it has none).</summary>
        public BlockId Water => _water;

        /// <summary>
        /// Starts a build: forgets the last build's answers. <paramref name="block"/> reads the world, <paramref name="loaded"/>
        /// says which cells the client holds (null = all of them), <paramref name="passable"/> which blocks a water body runs
        /// through (plants, crowns, slim props — a reed is not a shore), <paramref name="prop"/> which blocks are a plant or a
        /// slim prop that water can stand in, and <paramref name="water"/> is the water block (air = none).
        /// </summary>
        public void Begin(Func<int, int, int, BlockId> block, Func<int, int, int, bool>? loaded, Func<BlockId, bool> passable,
            Func<BlockId, bool> prop, BlockId water)
        {
            _block = block ?? throw new ArgumentNullException(nameof(block));
            _loaded = loaded;
            _passable = passable ?? throw new ArgumentNullException(nameof(passable));
            _prop = prop ?? throw new ArgumentNullException(nameof(prop));
            _water = water;
            _surface.Clear();
            _wetProps.Clear();
        }

        /// <summary>Drops the world accessors of the last build, so the reused instance does not keep its chunks alive.</summary>
        public void End()
        {
            _block = null;
            _loaded = null;
            _passable = null;
            _prop = null;
        }

        /// <summary>Whether the client holds the cell (a missing chunk reads as air but is not open air).</summary>
        public bool Loaded(int x, int y, int z) => _loaded == null || _loaded(x, y, z);

        /// <summary>Whether a water body runs through the cell: a plant, a crown or a slim prop standing in it.</summary>
        public bool PassableInWater(int x, int y, int z) => _passable!(_block!(x, y, z));

        /// <summary>Whether the cell holds a plant or a slim prop (what water can stand in).</summary>
        public bool IsPropCell(int x, int y, int z) => _prop!(_block!(x, y, z));

        /// <summary>#1902, #4075: whether the cell is a plant or slim prop the water surrounds (the stalk rule included).</summary>
        public bool WetProp(int x, int y, int z)
        {
            if (_water.IsAir || !IsPropCell(x, y, z))
            {
                return false;
            }

            var key = (x, y, z);
            if (!_wetProps.TryGetValue(key, out bool wet))
            {
                wet = WetCell.WaterSurrounds(_valueFn, _water.Value, _propCellFn, x, y, z);
                _wetProps[key] = wet;
            }

            return wet;
        }

        /// <summary>The water carries on into this cell, so a face toward it stays hidden: water, or a wet plant/prop.</summary>
        public bool WaterContinues(int x, int y, int z)
            => (!_water.IsAir && _block!(x, y, z).Value == _water.Value) || WetProp(x, y, z);

        /// <summary>Water shows a face toward this cell: loaded air, or a plant/prop the water does NOT surround (the bank).</summary>
        public bool OpenForWater(int x, int y, int z) => OpenForWaterBlock(_block!(x, y, z), x, y, z);

        /// <summary><see cref="OpenForWater"/> for a cell whose block the caller already read.</summary>
        public bool OpenForWaterBlock(BlockId b, int x, int y, int z)
        {
            if (b.IsAir)
            {
                return Loaded(x, y, z);
            }

            return _prop!(b) && !WetProp(x, y, z);
        }

        /// <summary>The classification of the water surface cell (each cell is sampled by up to four corners).</summary>
        public WaterSurfaceData Surface(BlockId waterId, int x, int y, int z)
        {
            var key = (x, y, z);
            if (!_surface.TryGetValue(key, out var d))
            {
                d = WaterSurface.Classify(_block!, waterId, x, y, z, LoadedFn, PassableFn);
                _surface[key] = d;
            }

            return d;
        }

        /// <summary>
        /// The sums behind the corner-smoothed water weights at the surface corner (<paramref name="x"/>, <paramref name="z"/>)
        /// on level <paramref name="y"/>, over the four cells meeting there: a surface cell adds its weights, a bank or step
        /// cell adds a full share of foam, a plant standing in the surface adds nothing (#1749). The mesher scales each sum by
        /// a quarter, so a corner shared by neighbouring faces gets the identical value from each.
        /// </summary>
        public void CornerSums(BlockId waterId, int x, int y, int z, out float open, out float foam, out float flowX, out float flowZ)
        {
            open = 0f;
            foam = 0f;
            flowX = 0f;
            flowZ = 0f;
            for (int ox = -1; ox <= 0; ox++)
            {
                for (int oz = -1; oz <= 0; oz++)
                {
                    int cx = x + ox, cz = z + oz;
                    bool surface = _block!(cx, y, cz).Value == waterId.Value && _block!(cx, y + 1, cz).IsAir && Loaded(cx, y + 1, cz);
                    if (!surface)
                    {
                        if (!PassableInWater(cx, y, cz))
                        {
                            foam += 1f; // the shore itself
                        }

                        continue;
                    }

                    var d = Surface(waterId, cx, y, cz);
                    open += d.Open;
                    foam += d.Foam;
                    flowX += d.FlowX;
                    flowZ += d.FlowZ;
                }
            }
        }
    }
}
