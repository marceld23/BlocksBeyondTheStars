// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// The cosy rooms (#4341, terrain generation 54): the furnisher's level 2. A level-2 room is first furnished exactly as
/// level 1 furnishes it — the same pieces on the same cells from the same random draws, so the caller's random stream moves
/// on exactly as it always did — and that result is then dressed (<see cref="CosyRoom"/>):
/// <list type="bullet">
/// <item>homes (house, upper floor, cabin): the floor light becomes a table lamp on the room's table (a floor lamp where the
/// room has no table), plus one cushioned armchair with its back to a wall and a dyed carpet in the middle of the room;</item>
/// <item>taverns and canteens: the floor light becomes a floor lamp, plus a cushioned sofa (sofa end, bench, sofa end) along
/// a wall and stools at the counter;</item>
/// <item>halls, markets and offices: the floor light becomes a floor lamp, plus a bookcase and a planter box at a wall;</item>
/// <item>store rooms: up to two wall shelves on free wall cells, every level-1 crate kept where it stands;</item>
/// <item>sick bays and workshops: unchanged.</item>
/// </list>
/// A lamp only ever REPLACES the room's light, so a room has as many lights as at level 1 — none where the ceiling lights
/// it (<see cref="Palette.CeilingLit"/>), and an alien room keeps its crystal-lit glow. Carpet and cushion take the
/// settlement's colour (<see cref="Palette.CosyTint"/>), else a warm tone of the style. Every piece stands upright with an
/// explicit yaw, never by the player's "auto" rule; the reserved cells (the NPC's spot, the door lanes, the ladder corner)
/// stay free; the extras never fill more than half of the room's floor. The extras draw from a random stream of their own,
/// seeded from the level-1 result, never from the caller's.
/// <para>A piece that blocks the way never cuts the room: every free floor cell that could be walked to from another
/// before the dressing still can afterwards, and every level-1 bed, crate, chair, terminal or station keeps a free cell
/// beside it. A piece turns its back only to a real wall (<see cref="Beside.Wall"/>), never to a counter, a crate, a
/// device, a bed, a ladder or a stair, and the floor in front of such a fixture stays free.</para>
/// </summary>
public static partial class RoomFurnisher
{
    /// <summary>The furnishing of every world before terrain generation 54.</summary>
    public const int ClassicLevel = 1;

    /// <summary>The cosy rooms of terrain generation 54 (#4341).</summary>
    public const int CosyLevel = 2;

    /// <summary>The furnishing level a room stamped in a world of <paramref name="terrainGeneration"/> gets.</summary>
    public static int LevelFor(int terrainGeneration)
        => terrainGeneration >= WorldDescription.CosyRoomsGeneration ? CosyLevel : ClassicLevel;

    /// <summary>The level-2 fields of a palette (#4341). All 0 on a level-1 palette.</summary>
    public sealed partial class Palette
    {
        /// <summary>The furnishing level (<see cref="ClassicLevel"/> or <see cref="CosyLevel"/>).</summary>
        public int Level = ClassicLevel;

        /// <summary>The carpet laid in the middle of a home (the rug, as a floor sheet).</summary>
        public ushort Carpet;

        /// <summary>The cushion of the armchair and the sofa.</summary>
        public ushort Cushion;

        /// <summary>The dye of the carpet and the cushions (0xRRGGBB): the settlement's colour, else the style's warm tone.</summary>
        public int CosyTint;

        /// <summary>The material of the shelves, the bookcase, the planter box and the stools.</summary>
        public ushort Joinery;

        /// <summary>The lamps that replace a room's floor light; 0 keeps the light (an alien room's crystal glow).</summary>
        public ushort TableLamp;

        public ushort FloorLamp;

        /// <summary>Whether a block is solid (a body cannot walk through it — a torch or a floor lamp it can); null reads
        /// every block as solid. Set from the content at level 2, so a light swapped in later is read right too.</summary>
        internal System.Func<ushort, bool>? IsSolid;

        /// <summary>This palette at level 1: what the level-1 walk of a level-2 room furnishes with.</summary>
        internal Palette AsClassic()
        {
            var classic = (Palette)MemberwiseClone();
            classic.Level = ClassicLevel;
            return classic;
        }
    }

    /// <summary>The warm tone the carpet and the cushions take in a settlement without a colour of its own.</summary>
    public static int WarmToneOf(Style style) => style switch
    {
        Style.Town => 0x8E2F3C,    // wine red
        Style.Alien => 0x8A4A8C,   // plum
        Style.Station => 0xB5651D, // copper
        _ => 0xA0522D,             // sienna
    };

    /// <summary>
    /// The palette of a style at a furnishing <paramref name="level"/> (<see cref="LevelFor"/>): level 1 is exactly
    /// <see cref="PaletteFor(Style, GameContent)"/>; level 2 adds the cosy pieces, its carpet and cushions dyed
    /// <paramref name="colour"/> (the settlement's colour, 0xRRGGBB) or, without one, the style's warm tone.
    /// </summary>
    public static Palette PaletteFor(Style style, GameContent content, int level, int colour = 0)
    {
        var p = PaletteFor(style, content);
        if (level < CosyLevel)
        {
            return p;
        }

        ushort B(string key, ushort fallback = 0) => content.GetBlock(key)?.NumericId.Value ?? fallback;
        p.Level = CosyLevel;
        p.IsSolid = id => content.BlockById(new BlockId(id))?.Solid ?? true;
        p.Carpet = B("rug");
        p.Cushion = B("cushion");
        p.CosyTint = colour != 0 ? colour & 0xFFFFFF : WarmToneOf(style);
        p.Joinery = style switch
        {
            Style.Village => B("wood_planks", p.TableMaterial),
            Style.Town => B("wood_planks_mahogany", p.TableMaterial),
            _ => p.TableMaterial,
        };
        if (style != Style.Alien)
        {
            p.TableLamp = B("table_lamp");
            p.FloorLamp = B("floor_lamp");
        }

        return p;
    }

    /// <summary>What level 2 adds to a room of each role.</summary>
    private enum CosyKind
    {
        None,
        Home,
        Tavern,
        Hall,
        Store,
    }

    private static CosyKind CosyKindOf(RoomRole role) => role switch
    {
        RoomRole.House or RoomRole.Upper or RoomRole.Cabin or RoomRole.CabinNoBed => CosyKind.Home,
        RoomRole.Tavern or RoomRole.Lounge => CosyKind.Tavern,
        RoomRole.Hall or RoomRole.Market or RoomRole.Board => CosyKind.Hall,
        RoomRole.Storage => CosyKind.Store,
        _ => CosyKind.None, // the sick bay and the workshop keep their level-1 pieces
    };

    /// <summary>One written cell.</summary>
    private readonly struct CosyCell
    {
        public CosyCell(int x, int y, int z, ushort block, int shape, int tint)
        {
            X = x;
            Y = y;
            Z = z;
            Block = block;
            Shape = shape;
            Tint = tint;
        }

        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        public ushort Block { get; }

        public int Shape { get; }

        public int Tint { get; }
    }

    /// <summary>Level 2 (#4341): the level-1 walk into a list, the list dressed, then every cell written in order. No piece
    /// of either level glows by its modifier (a lamp's light is its block's own). <paramref name="beside"/> tells the real
    /// walls and the used fixtures around the room (null: every side without a room cell is a wall);
    /// <paramref name="keepAsIs"/> are cells the dressing leaves exactly as level 1 left them (a resident's spot that is
    /// chosen after the room is furnished).</summary>
    private static int FurnishCosy(CellSink set, IReadOnlyList<(int X, int Z)> region, int floorY, int clearance,
        Palette p, RoomRole role, ICollection<(int X, int Z)> reserved, System.Random rng, BesideAt? beside,
        IReadOnlyCollection<(int X, int Z)>? keepAsIs)
    {
        var cells = new List<CosyCell>();
        Furnish((x, y, z, b, shape, tint, _) => cells.Add(new CosyCell(x, y, z, b, shape, tint)),
            region, floorY, clearance, p.AsClassic(), role, reserved, rng);

        var kind = CosyKindOf(role);
        if (cells.Count > 0 && kind != CosyKind.None)
        {
            new CosyRoom(region, floorY, p, reserved, cells, beside, keepAsIs).Dress(kind);
        }

        foreach (var c in cells)
        {
            set(c.X, c.Y, c.Z, c.Block, c.Shape, c.Tint, 0);
        }

        return cells.Count;
    }
}
