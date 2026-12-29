// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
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
/// <item><b>The seat.</b> A chair, a bench or a seat form built into the hull is a seat like one on the ground — and a
/// shaped item built into the hull keeps its form (<see cref="HullFormDescriptor"/>; it used to become a plain cube) and
/// comes back as that shaped item when it is taken out again (<see cref="HullCellDrops"/>).</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The hull the player stands in: the friend's ship they are visiting, else the placed hull whose interior holds
    /// them (<see cref="HullAt"/>), or null.</summary>
    private LandedShip? HullAroundPlayer(PlayerState player)
        => VisitedShipOf(player.PlayerId) is { Placed: true } visited ? visited : HullAt(player.Position);

    /// <summary>#4343: whether the hull the player stands in holds a stove — the campfire station aboard. #4344: at the helm
    /// in flight no hull is placed; there the pilot's own ship as it flies counts (<see cref="FlownHull"/>), the way its
    /// modules count there.</summary>
    private bool HullHoldsStove(PlayerState player)
        => _content.GetBlock(KitchenBath.Stove) is { } stove && stove.NumericId.Value != 0
           && (HullAroundPlayer(player)?.Structure ?? FlownHull(player)) is { } hull && hull.Holds(stove.NumericId);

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

    /// <summary>#4343: the form a shaped item keeps when it is built into a hull — a chair, a bench or a seat form crafted
    /// from a building material — packed like a hand placement on the ground (<see cref="PlacedFormDescriptor"/>): the
    /// intent's quarter turn or the player's heading, the intent's up-face or the surface the cell rests on. 0 when the item
    /// carries no form this save can mesh, or the block takes no form; the caller then keeps its own stamp. A form over
    /// several blocks stays a planet and base feature (<see cref="MaterialUnitsOfShape"/>): a hull cell is one cell, so
    /// it becomes a plain cube here, as it did before #4343 — keeping it would draw one piece of the form only.</summary>
    private int HullFormDescriptor(SpaceStructure s, StructureEditIntent intent, BlockDefinition block, Vector3i pos, float playerYaw)
    {
        int shapeIndex = ItemKey.Shape(intent.ItemKey);
        if (!block.Shapeable || shapeIndex == 0 || !ShapeCode.IsPlaceableShape(shapeIndex, HasCustomShape)
            || MaterialUnitsOfShape(shapeIndex) > 1)
        {
            return 0;
        }

        bool chosenYaw = intent.Yaw is >= 0 and <= 3;
        int facing = chosenYaw ? intent.Yaw : ((int)System.MathF.Round(playerYaw / 90f)) & 3;
        if (ShapeCode.IsValidUpFace(intent.UpFace))
        {
            return ShapeCode.Pack(shapeIndex, facing, intent.UpFace);
        }

        int surface = HullSurfaceUpFace(s, pos);
        return BuiltInBitmapForms.TryAutoOrientation(shapeIndex, chosenYaw ? -1 : surface, facing, out int formYaw, out int formUp)
            ? ShapeCode.Pack(shapeIndex, formYaw, formUp)
            : ShapeCode.Pack(shapeIndex, facing, surface);
    }

    /// <summary>The hull's twin of <see cref="DeriveShapeUpFace"/>: the form's base rests on the first filled neighbour
    /// cell — the floor first, then the walls, then the ceiling; none → upright.</summary>
    private static int HullSurfaceUpFace(SpaceStructure s, Vector3i pos)
    {
        bool Filled(int dx, int dy, int dz) => !s.Get(new Vector3i(pos.X + dx, pos.Y + dy, pos.Z + dz)).IsAir;

        if (Filled(0, -1, 0)) return 0;
        if (Filled(-1, 0, 0)) return 2;
        if (Filled(1, 0, 0)) return 3;
        if (Filled(0, 0, -1)) return 4;
        if (Filled(0, 0, 1)) return 5;
        if (Filled(0, 1, 0)) return 1;
        return 0;
    }

    /// <summary>
    /// The form a broken block of the world takes into its item, 0 = none. Every way a block is mined comes through here: by hand, the
    /// area drills, the auto-drill, the mining laser, the gadgets, the people who live by it.
    /// <list type="bullet">
    /// <item>A prop's server-stamped form is not player data — dropping it plain keeps the mined item stacking with crafted ones (a
    /// "bed#s01" would never merge with a "bed"). Asking the shared helper rather than comparing against the ONE default matters for
    /// the ladder (#909), which is stamped as a wall plate OR a free-standing pole.</item>
    /// <item>#4819: a form the world placed — the slope of a roof, a pillar in a ruin — gives the plain block, which counts and stacks
    /// as material. Only a cell a player has worked on keeps its form; the stamps carry no owner.</item>
    /// </list>
    /// </summary>
    private int DroppedForm(BlockDefinition def, Vector3i pos, int descriptor)
    {
        int form = ShapeCode.ShapeOf(descriptor);
        return form == 0 || PropShapes.IsStampedForm(def.Key, form) || !NpcCellPlayerEdited(pos) ? 0 : form;
    }

    /// <summary>#4343: what a hull cell gives back when it is mined — the block's drops, and a crafted form comes back as
    /// the shaped item it was built from (as on the ground), so a chair taken out of the cabin is still a chair. A prop's
    /// server-stamped form (a bed, a ladder, a lamp's mount) is no player data and drops plain. #4344: the dye and glow
    /// come back with it, on the item that places the block — for a switched-off lamp (an "_off" twin) the lit lamp, the
    /// rule <c>BreakBlockCore</c> applies on the ground.</summary>
    private IEnumerable<ItemAmount> HullCellDrops(BlockDefinition def, HullCellLook look)
    {
        int form = ShapeCode.ShapeOf(look.Shape);
        if (form != 0 && (!def.Shapeable || PropShapes.IsStampedForm(def.Key, form)))
        {
            form = 0;
        }

        if (form == 0 && look.Tint == 0 && look.Glow == 0)
        {
            return def.Drops;
        }

        string placed = CrystalNetRules.LightOnKey(FailingLamps.LitKeyOf(def.Key)); // #4444: a failing lamp gives the lamp too
        return def.Drops.Select(d => _content.GetItem(d.Item)?.PlacesBlock == placed
            ? new ItemAmount(ItemKey.Compose(d.Item, look.Tint, look.Glow, form), d.Count)
            : d).ToList();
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
