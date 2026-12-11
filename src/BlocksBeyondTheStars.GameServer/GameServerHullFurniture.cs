// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Furniture aboard the own ship (#4343). A parked ship and the walkable interior in space are a hull: a
/// <see cref="SpaceStructure"/> placed on the world, whose cells never enter the world grid. Everything that reads the
/// world grid for furniture therefore missed the furniture built into a ship. Two readers learn about the hull here:
/// <list type="bullet">
/// <item><b>The stove</b> (#4340) is the cooking place aboard: the campfire station is available when the hull the player
/// stands in holds a stove anywhere — the whole ship, the way a ship module is a station for the whole ship. Nothing is
/// stored for it: the answer is read from the hull's cells (cached until a cell changes, <see cref="SpaceStructure.Holds"/>),
/// so building or taking out a stove changes it at the next station scan.</item>
/// <item><b>The seat.</b> A chair, a bench or a seat form built into the hull is a seat like one on the ground.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The hull the player stands in: the friend's ship they are visiting, else the placed hull whose interior holds
    /// them (<see cref="HullAt"/>), or null.</summary>
    private LandedShip? HullAroundPlayer(PlayerState player)
        => VisitedShipOf(player.PlayerId) is { Placed: true } visited ? visited : HullAt(player.Position);

    /// <summary>#4343: whether the hull the player stands in holds a stove — the campfire station aboard.</summary>
    private bool HullHoldsStove(PlayerState player)
        => _content.GetBlock(KitchenBath.Stove) is { } stove && stove.NumericId.Value != 0
           && HullAroundPlayer(player) is { } hull && hull.Structure.Holds(stove.NumericId);

    /// <summary>#4343: whether the world cell <paramref name="seat"/> is a seat built into a placed hull of this world (a
    /// chair, a bench or a seat form in the cell of a ship's structure).</summary>
    private bool HullSeatAt(Vector3i seat)
    {
        int circ = _world.Circumference;
        foreach (var (key, rec) in _worlds.Active.LandedShips)
        {
            if (!rec.Placed || IsIncidentObjectKey(key))
            {
                continue;
            }

            var local = rec.ToLocal(seat, circ);
            if (rec.Structure.Cells.ContainsKey(local) && rec.Structure.Shapes.TryGetValue(local, out int shape)
                && FurnitureShapes.IsSeat(ShapeCode.ShapeOf(shape)))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>The "does this hull hold a block of this kind" cache (#4343), valid until the next cell write.</summary>
public sealed partial class SpaceStructure
{
    private ushort _holdsBlock;
    private bool _holds;
    private int _holdsRevision = -1;

    /// <summary>Whether any cell of the structure holds <paramref name="block"/>. Read from the cells and cached until a
    /// cell changes (<see cref="Revision"/>), so the station scan that asks every half second does not walk the hull.</summary>
    public bool Holds(BlockId block)
    {
        if (_holdsRevision != Revision || _holdsBlock != block.Value)
        {
            _holds = Cells.ContainsValue(block);
            _holdsBlock = block.Value;
            _holdsRevision = Revision;
        }

        return _holds;
    }
}
