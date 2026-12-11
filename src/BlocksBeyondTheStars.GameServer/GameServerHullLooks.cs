// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4344: what a hull cell wears beyond its block — the packed form and facing (<see cref="ShapeCode"/>, negative for a
/// form index of 128 or more), the dye and the glow (0xRRGGBB, 0 = none). The same three values a world cell keeps.
/// </summary>
internal readonly record struct HullCellLook(int Shape, int Tint, int Glow)
{
    /// <summary>A plain, undyed cube.</summary>
    public bool IsEmpty => Shape == 0 && Tint == 0 && Glow == 0;

    /// <summary>The look of a structure cell right now.</summary>
    public static HullCellLook Of(SpaceStructure s, Vector3i pos)
    {
        var (tint, glow) = s.Mods.TryGetValue(pos, out var m) ? m : (0, 0);
        return new HullCellLook(s.Shapes.TryGetValue(pos, out int shape) ? shape : 0, tint, glow);
    }

    /// <summary>Reads the look fields of one split blob cell ("x:y:z:shape[:tint[:glow]]:block" — the fields between the
    /// coordinates and the block). A four-field cell has none; a field that does not read counts as 0; fields past the
    /// glow are ignored.</summary>
    public static HullCellLook FromCellFields(string[] fields)
    {
        int Field(int index) => index < fields.Length - 1 && TryReadInt(fields[index], out int v) ? v : 0;
        return new HullCellLook(Field(3), Field(4), Field(5));
    }

    /// <summary>One integer field of a blob cell — the invariant form this build writes, or the current culture's (a blob
    /// an older build wrote with the machine's own minus sign keeps reading as it did).</summary>
    public static bool TryReadInt(string text, out int value)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
           || int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value);

    /// <summary>Writes the look fields of one blob cell (each with its leading ':'): nothing for a plain cube — the old
    /// four-field cell — else the shape, then the tint and the glow only as far as they are needed.</summary>
    public void AppendFields(StringBuilder sb)
    {
        if (IsEmpty)
        {
            return;
        }

        sb.Append(':').Append(Shape.ToString(CultureInfo.InvariantCulture));
        if (Tint != 0 || Glow != 0)
        {
            sb.Append(':').Append(Tint.ToString(CultureInfo.InvariantCulture));
        }

        if (Glow != 0)
        {
            sb.Append(':').Append(Glow.ToString(CultureInfo.InvariantCulture));
        }
    }
}

/// <summary>
/// #4344: ship hulls keep the dye and the form of what is built into them. An authored ship's edit keeps its form, dye and
/// glow in its <c>structure_edit</c> row; a self-built ship keeps them inside its cell blob (<see cref="ShipState.BuiltCells"/>,
/// <see cref="HullCellLook"/> fields between the coordinates and the block id) — on the keel's construction site, through
/// commissioning and through every later edit. A cell taken out again gives back the shaped, dyed item
/// (<see cref="HullCellDrops"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The dye and glow a block built from <paramref name="itemKey"/> wears — only a tintable block honours them,
    /// the rule of a placement on the ground (<c>ResolvePlacedVoxel</c>).</summary>
    private static (int Tint, int Glow) HullDye(BlockDefinition def, string itemKey)
        => def.Tintable && ItemKey.HasModifier(itemKey) ? (ItemKey.Tint(itemKey), ItemKey.Glow(itemKey)) : (0, 0);

    /// <summary>The packed form a block takes when it is built into a hull: a crafted form (<see cref="HullFormDescriptor"/>),
    /// else a prop's own stamp (<see cref="StampStructurePropShape"/>), else — for a block with a front (#2124: a stove, a
    /// terminal; #4339: a wall lamp's "wall" mode) — the side its front faces, packed like on a planet.</summary>
    private int HullPlacementShape(SpaceStructure s, StructureEditIntent intent, BlockDefinition blockDef, Vector3i pos, float playerYaw)
    {
        int shape = HullFormDescriptor(s, intent, blockDef, pos, playerYaw) is int form && form != 0
            ? form
            : StampStructurePropShape(s, intent, blockDef.Key, pos, playerYaw);
        if (shape == 0 && blockDef.Facing != null && PropShapes.DefaultPlaceShape(blockDef.Key) == 0)
        {
            // A ship grid is axis-aligned with the world, so the world rule applies unchanged.
            shape = CubeFacing.Pack(CubeFacing.FrontForPlacement(blockDef.Facing, intent.Yaw, playerYaw, intent.UpFace));
        }

        return shape;
    }

    /// <summary>The look a block built into a SELF-BUILT hull keeps in the blob: form, facing and dye as in an authored
    /// hull. A door becomes a door cell and keeps nothing; a bed stays the one-cell bed (a blob cell is one cell — the
    /// two-cell bed of an authored cabin would leave an orphan half here).</summary>
    private HullCellLook CustomHullPlacementLook(SpaceStructure s, StructureEditIntent intent, BlockDefinition blockDef, Vector3i pos, float playerYaw)
    {
        if (DoorBlocks.IsDoorBlock(blockDef.Key))
        {
            return default;
        }

        int shape = HullPlacementShape(s, intent, blockDef, pos, playerYaw);
        if (blockDef.Key == BedBlock && FurnitureShapes.TryBedPartnerOffset(shape, out _, out _))
        {
            shape = PropShapes.BedSingleCell;
        }

        var (tint, glow) = HullDye(blockDef, intent.ItemKey);
        return new HullCellLook(shape, tint, glow);
    }

    /// <summary>The look one cell of a self-built hull's blob carries (none when it carries none).</summary>
    private static HullCellLook CustomCellLook(string blob, Vector3i pos)
    {
        var looks = new Dictionary<Vector3i, HullCellLook>();
        ParseCustomCells(blob, looks);
        return looks.TryGetValue(pos, out var look) ? look : default;
    }

    /// <summary>The looks moved by the step a <see cref="NormalizeCustomCells"/> moved their cells (<paramref name="shift"/>
    /// = how far the origin moved; the cells moved the other way).</summary>
    private static Dictionary<Vector3i, HullCellLook> ShiftedLooks(Dictionary<Vector3i, HullCellLook> looks, Vector3i shift)
    {
        if (looks.Count == 0 || shift == Vector3i.Zero)
        {
            return looks;
        }

        var moved = new Dictionary<Vector3i, HullCellLook>(looks.Count);
        foreach (var (pos, look) in looks)
        {
            moved[new Vector3i(pos.X - shift.X, pos.Y - shift.Y, pos.Z - shift.Z)] = look;
        }

        return moved;
    }

    /// <summary>A self-built hull's blob: every cell as "x:y:z:block", or with its look "x:y:z:shape[:tint[:glow]]:block" —
    /// the block id always last (see <see cref="ParseCustomCells(string, Dictionary{Vector3i, HullCellLook})"/>). A cell
    /// without a look is written exactly as before #4344, so a hull nobody dyed or shaped keeps its old blob.</summary>
    internal static string SerializeCustomCells(Dictionary<Vector3i, BlockId> cells, IReadOnlyDictionary<Vector3i, HullCellLook> looks)
    {
        var sb = new StringBuilder();
        foreach (var (pos, block) in cells)
        {
            if (sb.Length > 0)
            {
                sb.Append(';');
            }

            sb.Append(pos.X.ToString(CultureInfo.InvariantCulture)).Append(':')
              .Append(pos.Y.ToString(CultureInfo.InvariantCulture)).Append(':')
              .Append(pos.Z.ToString(CultureInfo.InvariantCulture));
            if (!block.IsAir && looks.TryGetValue(pos, out var look))
            {
                look.AppendFields(sb);
            }

            sb.Append(':').Append(block.Value.ToString(CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    /// <summary>The blob of an edited self-built hull with every look carried over: the looks the stored blob
    /// (<paramref name="before"/>) had, the edited cell's own replaced by <paramref name="placed"/> (none for a mined
    /// cell), all moved by the step the edit's normalisation moved the cells (<paramref name="shift"/>). Read from the
    /// stored blob itself, so no edit path can drop the looks of the cells it did not touch.</summary>
    private static string SerializeEditedHull(string before, Dictionary<Vector3i, BlockId> normalized, Vector3i shift,
        Vector3i editedCell, HullCellLook placed)
    {
        var looks = new Dictionary<Vector3i, HullCellLook>();
        ParseCustomCells(before, looks);
        looks.Remove(editedCell);
        if (!placed.IsEmpty)
        {
            looks[editedCell] = placed;
        }

        return SerializeCustomCells(normalized, ShiftedLooks(looks, shift));
    }

    /// <summary>The structure edit everyone receives for one changed hull cell, with the cell's form, dye and glow.</summary>
    private static StructureBlockChanged HullCellChanged(SpaceStructure s, Vector3i cell, ushort block)
    {
        var look = block == BlockId.AirValue ? default : HullCellLook.Of(s, cell);
        return new StructureBlockChanged
        {
            StructureId = s.Id,
            X = cell.X,
            Y = cell.Y,
            Z = cell.Z,
            Block = block,
            Tint = look.Tint,
            Glow = look.Glow,
            Shape = look.Shape,
        };
    }

    /// <summary>What a cell of a structure mined on a spacewalk gives back. The own ship's cell keeps its look in the drop
    /// when the player built it (#4344: everything added to an authored hull, and the whole blob of a self-built one); the
    /// authored design's own cells and every other structure drop plainly, as they always did.</summary>
    private IEnumerable<ItemAmount> EvaHullCellYield(SpaceStructure s, BlockDefinition def, Vector3i pos)
        => s.Kind == "ship" && (!s.Baseline.Contains(pos) || _ship.IsCustom)
            ? HullCellDrops(def, HullCellLook.Of(s, pos))
            : def.Drops;

    /// <summary>The item one repaired cell costs — the mirror of <see cref="EvaHullCellYield"/>. A cell the owner took out
    /// of a self-built hull on a spacewalk gave its shaped, dyed item back, so asking for it back takes exactly that item
    /// again: taking a cell out and putting it back never makes material, dye or glow. Everything else is paid with the
    /// plain block, as before: a cell lost to damage, and an authored hull's own cell, which drops plainly.</summary>
    private string RepairItemForCell(SpaceStructure live, SpaceStructure design, BlockDefinition def, Vector3i cell)
    {
        string plain = RepairItemForBlock(def);
        if (!_ship.IsCustom || !live.OwnerRemoved.Contains(cell))
        {
            return plain;
        }

        foreach (var drop in HullCellDrops(def, HullCellLook.Of(design, cell)))
        {
            if (ItemKey.Base(drop.Item) == plain)
            {
                return drop.Item;
            }
        }

        return plain;
    }

    /// <summary>#4344: the hull a pilot flies — the own ship's structure in the space instance, while they sit at its helm
    /// (not walking its interior, not out on a spacewalk). It is built once per entry into space (and kept in step with every
    /// spacewalk edit), so asking it costs nothing.</summary>
    private SpaceStructure? FlownHull(PlayerState player)
        => !player.InEva && !_inShipInterior.ContainsKey(player.PlayerId)
           && _playerInstance.TryGetValue(player.PlayerId, out var iid) && _spaceInstances.TryGetValue(iid, out var instance)
           && instance.Structures.TryGetValue("ship:" + player.PlayerId, out var hull)
            ? hull
            : null;

    /// <summary>Test seam: the live structure of a player's placed hull on the active world — the construction site with
    /// <paramref name="construction"/>, else the parked ship — or null.</summary>
    internal SpaceStructure? PlacedHullForTest(string playerId, bool construction)
    {
        if (FindSessionByPlayerId(playerId) is { } session)
        {
            Serve(session);
        }

        return _worlds.Active.LandedShips.TryGetValue(construction ? ConstructionKey(playerId) : playerId, out var rec) && rec.Placed
            ? rec.Structure
            : null;
    }
}
