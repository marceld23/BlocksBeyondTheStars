// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The server's side of the shared wet-cell rule (<see cref="WetCell"/>, partial of <see cref="GameServer"/>): who breathes, who
/// stands in toxic water, and (#4707) what stays in the cell of a water plant that is taken out.
/// </summary>
public sealed partial class GameServer
{
    private WetProbe? _wetProbe;

    /// <summary>The wet-cell questions of the active world, built on first use.</summary>
    private WetProbe WetCells => _wetProbe ??= new WetProbe(this);

    /// <summary>
    /// #4707: what a plant leaves in its cell when it is picked or loses its ground. A cell holds one block, so the plant stood
    /// where water belongs; taking it out used to leave a hole of air in the middle of a bed, which nothing filled because the
    /// automaton knows no water beside it. A water plant (<see cref="FloraCatalog.GrowsInWater"/>) whose cell is wet leaves water.
    /// <para>
    /// Only the pond's own STILL water counts for that: with nothing but flowing water around, or a fall, or a cell the pond is
    /// just draining from, the cell turns to air and the automaton decides as it does for any hole. The water left behind is
    /// still water like its neighbours and carries no source mark, so the generator's column says what it is: part of the finite
    /// pond, or of the endless sea.
    /// </para>
    /// <para>
    /// At or below the sea level that water is a source of its own, so a cell only the BED carries the water to leaves it where
    /// the bed closes it in, never at an opening: corals standing in the mouth of a dry tunnel hold the sea back, and picking
    /// the innermost one must not set a source eight cells further in.
    /// </para>
    /// </summary>
    private BlockId LeftByPlant(Vector3i pos, BlockId plant)
    {
        if (_waterId == 0 || !FloraCatalog.GrowsInWater(PlantKey(plant.Value)))
        {
            return BlockId.Air;
        }

        var cell = FluidCell(pos);
        if (InShipInterior(cell) || FluidDoorCells.Contains(cell) || _drained.Contains(cell)
            || ClassifyWater(cell) == WaterClass.ConfinedFall || !WetCells.IsInStillWater(cell, throughBed: !OpensBesideOrBelow(cell)))
        {
            return BlockId.Air;
        }

        return new BlockId(_waterId);
    }

    /// <summary>Whether water in the cell had a way out: an open side, or a hole below that leads on. A one-block pit under the
    /// plant is none: the water runs down into it and stays in the pond.</summary>
    private bool OpensBesideOrBelow(Vector3i cell)
    {
        foreach (var side in FloraHorizontalDirs)
        {
            if (FluidCanEnter(cell + side))
            {
                return true;
            }
        }

        var below = new Vector3i(cell.X, cell.Y - 1, cell.Z);
        return FluidCanEnter(below) && HasAirNeighbor(below);
    }

    /// <summary>Empties the cell of a plant or any other block that is taken out, for the world, every client and a station's
    /// grid. The water left in it (<see cref="LeftByPlant"/>) is woken once, so it runs into an opening beside it.</summary>
    private void AnnounceEmptied(Vector3i pos, BlockId left)
    {
        BroadcastToWorld(new BlockChanged { X = pos.X, Y = pos.Y, Z = pos.Z, Block = left.Value });
        // #1481: an interior edit is part of the station's build from now on. A harvested plant leaves Air in the grid
        // as in the world (the grid mirrors what stands there); its regrowth writes it back (#1857, StepFlora).
        WriteBackStationCell(pos, left);
        if (!left.IsAir)
        {
            WakeFluidCell(pos);
        }
    }

    /// <summary>Test seam: one cell of a blast (<see cref="BlastCellCore"/>).</summary>
    internal void BlastCellForTest(Vector3i cell, int maxToolTier) => BlastCellCore(string.Empty, true, cell, maxToolTier);

    /// <summary>The shared rule over the active world's blocks. One object instead of a delegate field per question.</summary>
    private sealed class WetProbe
    {
        /// <summary>Stands for water that is not still: no plant, no air and no water to the rule. No block has this id.</summary>
        private const ushort MovingWater = ushort.MaxValue;

        private readonly GameServer _server;
        private readonly Func<int, int, int, ushort> _blockAt;
        private readonly Func<int, int, int, ushort> _stillAt;
        private readonly Func<int, int, int, bool> _nonFull;
        private readonly Func<ushort, bool> _waterPlant;

        public WetProbe(GameServer server)
        {
            _server = server;
            _blockAt = BlockAt;
            _stillAt = StillAt;
            _nonFull = NonFull;
            _waterPlant = WetCell.WaterPlantTest(server._content);
        }

        /// <summary>Whether the cell is water, or a plant, ladder, lamp or form the water surrounds — the answer the client's
        /// <c>WaterProbe</c> and mesher give.</summary>
        public bool IsWet(int x, int y, int z)
            => WetCell.IsWet(_blockAt, _server._waterId, _nonFull, _waterPlant, null, x, y, z);

        /// <summary>The same rule for a cell that holds a plant, with the still water of a pond or sea alone, and without the
        /// bed rule unless <paramref name="throughBed"/>.</summary>
        public bool IsInStillWater(Vector3i cell, bool throughBed)
            => WetCell.IsWet(_stillAt, _server._waterId, _nonFull, throughBed ? _waterPlant : null, null, cell.X, cell.Y, cell.Z);

        private ushort BlockAt(int x, int y, int z) => _server._world.GetBlock(new Vector3i(x, y, z)).Value;

        private ushort StillAt(int x, int y, int z)
        {
            ushort id = BlockAt(x, y, z);
            if (id != _server._waterId)
            {
                return id;
            }

            var cell = _server.FluidCell(new Vector3i(x, y, z));
            bool still = !_server._fluidLevel.ContainsKey(cell) && !_server._settling.Contains(cell)
                && _server.ClassifyWater(cell) != WaterClass.ConfinedFall;
            return still ? id : MovingWater;
        }

        /// <summary>#1902: a block that fills only part of its cell — a plant, a slim prop or any non-cube building form.</summary>
        private bool NonFull(int x, int y, int z)
        {
            var pos = new Vector3i(x, y, z);
            return WetCell.IsNonFullKey(_server._content.BlockById(_server._world.GetBlock(pos))?.Key)
                || !ShapeCode.IsCube(_server._world.GetShape(pos));
        }
    }
}
