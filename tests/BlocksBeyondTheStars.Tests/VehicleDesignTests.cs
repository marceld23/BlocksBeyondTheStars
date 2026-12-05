// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The vehicle design's pure arithmetic (#4260): the build box behind a workshop block for each of its four fronts, the
/// driver's seat, and the text code a design is stored and sent as — what it writes it reads back, and anything that is
/// not a well-formed code reads as "no design".
/// </summary>
public sealed class VehicleDesignTests
{
    private static VehicleDesignCell[] Empty() => new VehicleDesignCell[VehicleDesign.CellCount];

    [Fact]
    public void TheBox_IsThreeWideThreeHighFiveLong()
    {
        Assert.Equal(45, VehicleDesign.CellCount);
        Assert.Equal(0, VehicleDesign.Index(0, 0, 0));
        Assert.Equal(44, VehicleDesign.Index(2, 2, 4));
        var seen = new HashSet<int>();
        for (int z = 0; z < VehicleDesign.Length; z++)
        {
            for (int y = 0; y < VehicleDesign.Height; y++)
            {
                for (int x = 0; x < VehicleDesign.Width; x++)
                {
                    Assert.True(VehicleDesign.InBox(x, y, z));
                    Assert.True(seen.Add(VehicleDesign.Index(x, y, z)));
                }
            }
        }

        Assert.False(VehicleDesign.InBox(3, 0, 0));
        Assert.False(VehicleDesign.InBox(0, 3, 0));
        Assert.False(VehicleDesign.InBox(0, 0, 5));
        Assert.False(VehicleDesign.InBox(-1, 0, 0));
    }

    [Fact]
    public void TheSeat_IsTheTwoCellsAboveTheMiddleOfTheFloor()
    {
        Assert.True(VehicleDesign.IsSeat(1, 1, 2));
        Assert.True(VehicleDesign.IsSeat(1, 2, 2));
        Assert.False(VehicleDesign.IsSeat(1, 0, 2)); // the floor under it
        Assert.False(VehicleDesign.IsSeat(0, 1, 2));
        Assert.False(VehicleDesign.IsSeat(1, 1, 3));
        Assert.True(VehicleDesign.IsSeatFloor(1, 0, 2));
        Assert.False(VehicleDesign.IsSeatFloor(1, 1, 2));
    }

    /// <summary>The box stands behind the block: its stern row touches the block's back, its bow points away from the
    /// block's front, and it is centred on the block.</summary>
    [Theory]
    [InlineData(5, 0, 1)]   // front −Z → the box toward +Z
    [InlineData(4, 0, -1)]  // front +Z → toward −Z
    [InlineData(3, 1, 0)]   // front −X → toward +X
    [InlineData(2, -1, 0)]  // front +X → toward −X
    public void TheBox_LiesBehindTheBlock_AwayFromItsFront(int front, int bx, int bz)
    {
        const int Wx = 100, Wy = 40, Wz = 200;
        VehicleDesign.Axes(front, out int ax, out int az, out int rx, out int rz);
        Assert.Equal((bx, bz), (ax, az));
        Assert.Equal(0, ax * rx + az * rz); // right is square to the bow

        // The middle of the stern row is the cell right behind the block; the middle of the bow row lies five cells out.
        Assert.Equal((Wx + bx, Wy, Wz + bz), VehicleDesign.BoxCell(Wx, Wy, Wz, front, 1, 0, 0));
        Assert.Equal((Wx + 5 * bx, Wy + 2, Wz + 5 * bz), VehicleDesign.BoxCell(Wx, Wy, Wz, front, 1, 2, 4));

        // 45 distinct world cells, none of them the block's own, all inside the bounds BoxBounds names.
        VehicleDesign.BoxBounds(Wx, Wy, Wz, front, out var min, out int sizeX, out int sizeZ);
        Assert.Equal(bx != 0 ? (5, 3) : (3, 5), (sizeX, sizeZ));
        Assert.Equal(Wy, min.Y);
        var cells = new HashSet<(int, int, int)>();
        for (int z = 0; z < VehicleDesign.Length; z++)
        {
            for (int y = 0; y < VehicleDesign.Height; y++)
            {
                for (int x = 0; x < VehicleDesign.Width; x++)
                {
                    var c = VehicleDesign.BoxCell(Wx, Wy, Wz, front, x, y, z);
                    Assert.True(cells.Add(c));
                    Assert.NotEqual((Wx, Wy, Wz), c);
                    Assert.InRange(c.X, min.X, min.X + sizeX - 1);
                    Assert.InRange(c.Y, min.Y, min.Y + VehicleDesign.Height - 1);
                    Assert.InRange(c.Z, min.Z, min.Z + sizeZ - 1);
                }
            }
        }

        Assert.Equal(VehicleDesign.CellCount, cells.Count);
    }

    /// <summary>x grows to the right of someone looking from the stern to the bow — the design keeps its left and right
    /// when it drives (the vehicle's own axes: forward +Z has +X on its right).</summary>
    [Fact]
    public void TheBoxKeepsLeftAndRight()
    {
        VehicleDesign.Axes(5, out _, out _, out int rx, out int rz); // bow toward +Z
        Assert.Equal((1, 0), (rx, rz));
        VehicleDesign.Axes(3, out _, out _, out rx, out rz); // bow toward +X
        Assert.Equal((0, -1), (rx, rz));
        Assert.Equal((10 + 1, 0, 10 + 1), VehicleDesign.BoxCell(10, 0, 10, 5, 2, 0, 0)); // starboard = +X
        Assert.Equal((10 - 1, 0, 10 + 1), VehicleDesign.BoxCell(10, 0, 10, 5, 0, 0, 0)); // port = −X
    }

    [Fact]
    public void AFrontThatIsNotStored_ReadsAsMinusZ()
    {
        Assert.Equal(VehicleDesign.BoxCell(0, 0, 0, 5, 2, 1, 3), VehicleDesign.BoxCell(0, 0, 0, -1, 2, 1, 3));
    }

    [Fact]
    public void ACode_ReadsBackWhatWasWritten_WithDyes()
    {
        var cells = Empty();
        for (int z = 0; z < VehicleDesign.Length; z++)
        {
            for (int x = 0; x < VehicleDesign.Width; x++)
            {
                cells[VehicleDesign.Index(x, 0, z)] = new VehicleDesignCell("iron_block");
            }
        }

        cells[VehicleDesign.Index(0, 1, 4)] = new VehicleDesignCell("planks", tint: 7);
        cells[VehicleDesign.Index(2, 1, 4)] = new VehicleDesignCell("planks", tint: 7, glow: 3);
        cells[VehicleDesign.Index(1, 2, 0)] = new VehicleDesignCell("cut_stone");

        string code = VehicleDesign.Encode(cells);
        Assert.StartsWith("1;iron_block,cut_stone,planks~7,planks~7~3;", code); // materials in the order the cells meet them
        Assert.Equal(18, VehicleDesign.BlockCount(cells));

        Assert.True(VehicleDesign.TryDecode(code, out var back));
        Assert.Equal(VehicleDesign.CellCount, back.Length);
        for (int i = 0; i < cells.Length; i++)
        {
            Assert.Equal(cells[i].Key, back[i].Key);
            Assert.Equal(cells[i].Tint, back[i].Tint);
            Assert.Equal(cells[i].Glow, back[i].Glow);
        }

        Assert.Equal(code, VehicleDesign.Encode(back)); // stable: the same design always gives the same code
    }

    [Fact]
    public void AnEmptyOrWrongSizedBox_HasNoCode()
    {
        Assert.Equal(string.Empty, VehicleDesign.Encode(Empty()));
        Assert.Equal(string.Empty, VehicleDesign.Encode(new[] { new VehicleDesignCell("stone") }));
        var bad = Empty();
        bad[0] = new VehicleDesignCell("Not A Key;,~");
        Assert.Equal(string.Empty, VehicleDesign.Encode(bad));
    }

    /// <summary>More distinct materials than there are symbols cannot be written — and 45 cells can never have more than
    /// 45, which the 52 symbols cover.</summary>
    [Fact]
    public void FortyFiveDifferentMaterials_StillFit()
    {
        var cells = Enumerable.Range(0, VehicleDesign.CellCount).Select(i => new VehicleDesignCell("stone", tint: i + 1)).ToArray();
        string code = VehicleDesign.Encode(cells);
        Assert.NotEqual(string.Empty, code);
        Assert.True(code.Length < VehicleDesign.MaxCodeLength);
        Assert.True(VehicleDesign.TryDecode(code, out var back));
        Assert.Equal(45, back[44].Tint);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("2;stone;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]        // a version this build does not know
    [InlineData("1;stone;aaaa")]                                                 // too few cells
    [InlineData("1;stone;bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb")]        // a symbol past the material list
    [InlineData("1;stone;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa!")]        // not a symbol at all
    [InlineData("1;Stone;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]        // not a block key
    [InlineData("1;stone~x;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]      // a dye that is no number
    [InlineData("1;stone~1~2~3;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]  // too many fields
    [InlineData("1;stone;.............................................")]        // nothing in it
    [InlineData("1;stone;aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa;extra")]
    public void AnythingElse_IsNoDesign(string? code)
    {
        Assert.False(VehicleDesign.TryDecode(code, out var cells));
        Assert.Equal(VehicleDesign.CellCount, cells.Length);
        Assert.All(cells, c => Assert.True(c.IsEmpty));
    }

    [Fact]
    public void AnOverlongCode_IsNotRead()
    {
        string code = "1;" + new string('a', VehicleDesign.MaxCodeLength) + ";" + new string('a', VehicleDesign.CellCount);
        Assert.False(VehicleDesign.TryDecode(code, out _));
    }

    [Fact]
    public void TheKind_IsTheBoatOrElseTheSpeeder()
    {
        Assert.Equal(VehicleDesign.BoatKind, VehicleDesign.NormalizeKind("boat"));
        Assert.Equal(VehicleDesign.SpeederKind, VehicleDesign.NormalizeKind("speeder"));
        Assert.Equal(VehicleDesign.SpeederKind, VehicleDesign.NormalizeKind(null));
        Assert.Equal(VehicleDesign.SpeederKind, VehicleDesign.NormalizeKind(string.Empty));
        Assert.Equal(VehicleDesign.SpeederKind, VehicleDesign.NormalizeKind("rocket"));
    }
}
