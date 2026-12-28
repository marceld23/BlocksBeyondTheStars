// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The client's "is this cell under water?" for the underwater wash, the audio muffle and swimming — the same
    /// <see cref="WetCell"/> rule the server's oxygen drain uses (#1902), so a head inside a submerged kelp stalk or
    /// ladder looks, sounds and breathes like water everywhere. Built once per world + content pair: the delegates
    /// are allocated here, not on every per-frame probe.
    /// </summary>
    public sealed class WaterProbe
    {
        private readonly ClientWorld _world;
        private readonly GameContent _content;
        private readonly ushort _water;
        private readonly Func<int, int, int, ushort> _blockAt;
        private readonly Func<int, int, int, bool> _nonFull;
        private readonly Func<int, int, int, bool> _loaded;
        private readonly Func<ushort, bool> _waterPlant;
        private readonly Func<int, int, int, BlockId> _block;
        private readonly Func<int, int, int, bool> _carries;

        public WaterProbe(ClientWorld world, GameContent content)
        {
            _world = world;
            _content = content;
            _water = content.GetBlock("water")?.NumericId.Value ?? 0;
            _blockAt = (x, y, z) => _world.GetBlock(x, y, z).Value;
            _nonFull = (x, y, z) => WetCell.IsNonFullKey(_content.BlockById(_world.GetBlock(x, y, z))?.Key)
                || !ShapeCode.IsCube(_world.GetShape(x, y, z));
            _loaded = (x, y, z) => _world.TryGetBlock(x, y, z, out _);
            _waterPlant = WetCell.WaterPlantTest(content);
            _block = _world.GetBlock;
            _carries = (x, y, z) => WetCell.IsWet(_blockAt, _water, _nonFull, _waterPlant, _loaded, x, y, z);
        }

        /// <summary>A still liquid by block data (#2106: oil) — swum in and drowned in like water, so a player can climb
        /// out of a pocket; it is not the automaton's water and gets none of water's surroundings rule.</summary>
        private bool IsLiquidCell(int x, int y, int z) => _content.BlockById(_world.GetBlock(x, y, z))?.Liquid ?? false;

        /// <summary>True when this probe was built for exactly this world and content (the caller rebuilds it on a
        /// world swap).</summary>
        public bool IsFor(ClientWorld world, GameContent content) => ReferenceEquals(world, _world) && ReferenceEquals(content, _content);

        /// <summary>True when the cell is water, or a plant / slim prop / building form the water surrounds.</summary>
        public bool IsWet(int x, int y, int z) => IsLiquidCell(x, y, z) || _carries(x, y, z);

        /// <summary>Whether an edit can change water that is drawn in chunks beside the edited cell's own
        /// (<see cref="WaterSurface.EditReachesWater"/>).</summary>
        public bool EditReachesWater(ushort oldId, ushort newId, int x, int y, int z)
            => WaterSurface.EditReachesWater(_blockAt, _waterPlant, _water, oldId, newId, x, y, z);

        /// <summary>#4728: whether an edit can turn the open side of the water near it from a lake's into a fall's or back
        /// (<see cref="WaterfallDetect.EditTurnsASide"/>).</summary>
        public bool EditTurnsASide(ushort oldId, ushort newId, int x, int y, int z)
            => WaterfallDetect.EditTurnsASide(_blockAt, _water, oldId, newId, x, y, z);

        /// <summary>#4728: whether the water of the cell runs down free, by the rule the mesher draws it with
        /// (<see cref="WaterfallDetect.RunsFree"/>): plants and forms standing in a lake are a part of it.</summary>
        public bool RunsFree(int x, int y, int z) => WaterfallDetect.RunsFree(_block, new BlockId(_water), x, y, z, _loaded, _carries);

        /// <summary>#4728: how far the water falls that lands on the cell; 0 where none does
        /// (<see cref="WaterfallDetect.FreeDrop"/>).</summary>
        public int FreeDrop(int x, int y, int z, int cap) => WaterfallDetect.FreeDrop(_block, new BlockId(_water), x, y, z, cap, _loaded, _carries);
    }
}
