// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Where the generated sofa's armrests and the pieces' backs really end up (#4341) — checked on the voxels the game draws
/// and collides with, not on the furnisher's own yaw arithmetic. A bitmap form is drawn by the client's
/// <c>BlockShapeGeometry.Build</c>: the bitmap's micro boxes in cell-local coordinates (bitmap x → cell x, z → z), turned
/// by <c>BlockShapeGeometry.Yaw(p, ShapeCode.OrientationOf(descriptor))</c> about the cell centre, then offset by the cell
/// (<c>ChunkMesher.AddShapedBlock</c>: <c>cell + face</c>); the collider (<c>ColliderFaces</c>) takes the same turn. That
/// turn lives in the Unity assembly, which this suite cannot call, so it is restated here in sixteenths of a cell and its
/// source is pinned by <see cref="TheMeshersTurn_IsTheOneTheseChecksRestate"/>: a change to it fails that test first.
/// </summary>
public sealed partial class CosyRoomsGenerationTests
{
    /// <summary>The voxels at or above this layer are the parts above the seat (the seat top is layer 3).</summary>
    private const int AboveTheSeat = 4;

    /// <summary><c>BlockShapeGeometry.Yaw</c> in sixteenths of a cell (integers, so no float decides a side): per quarter
    /// turn about the centre, x' = 0.5 − (z − 0.5), z' = 0.5 + (x − 0.5).</summary>
    private static (int X, int Z) TurnLikeTheMesher(int x16, int z16, int quarterTurns)
    {
        for (int i = 0; i < (quarterTurns & 3); i++)
        {
            (x16, z16) = (16 - z16, x16);
        }

        return (x16, z16);
    }

    /// <summary>The voxels of a placed bitmap form above the seat, as offsets from the cell centre in sixteenths (world
    /// axes), split into the back (the deepest row of them, local +Z) and the rest (an armrest).</summary>
    private static (List<(int X, int Z)> Back, List<(int X, int Z)> Others) VoxelsAboveTheSeat(int descriptor)
    {
        Assert.Equal(ShapeCode.UpPlusY, ShapeCode.UpFaceOf(descriptor)); // upright: the mesher's tilt does not apply
        Assert.True(BuiltInBitmapForms.TryGetVoxels(ShapeCode.ShapeOf(descriptor), out string voxels));
        var cells = new List<(int X, int Y, int Z)>();
        for (int y = AboveTheSeat; y < 8; y++)
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 8; x++)
                {
                    if (voxels[CustomShape.IndexOf(x, y, z, 8)] != '0')
                    {
                        cells.Add((x, y, z));
                    }
                }

        int backZ = cells.Max(c => c.Z);
        (int X, int Z) World((int X, int Y, int Z) c)
        {
            var (x, z) = TurnLikeTheMesher((2 * c.X) + 1, (2 * c.Z) + 1, ShapeCode.OrientationOf(descriptor));
            return (x - 8, z - 8);
        }

        return (cells.Where(c => c.Z == backZ).Select(World).ToList(), cells.Where(c => c.Z != backZ).Select(World).ToList());
    }

    /// <summary>The side the back voxels lean to, as a unit step (the axis their mean offset is largest on).</summary>
    private static (int X, int Z) SideOf(List<(int X, int Z)> offsets)
    {
        int sx = offsets.Sum(o => o.X), sz = offsets.Sum(o => o.Z);
        Assert.True(System.Math.Abs(sx) != System.Math.Abs(sz), "the back leans to no single side");
        return System.Math.Abs(sx) > System.Math.Abs(sz) ? (System.Math.Sign(sx), 0) : (0, System.Math.Sign(sz));
    }

    /// <summary>Source text with every run of white space made one blank, so a reformat does not fail the pin.</summary>
    private static string Squeeze(string text)
        => string.Join(" ", text.Split((char[]?)null, System.StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void TheMeshersTurn_IsTheOneTheseChecksRestate()
    {
        string scripts = Path.Combine(TestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        string geometry = Squeeze(File.ReadAllText(Path.Combine(scripts, "BlockShapeGeometry.cs")));
        string mesher = Squeeze(File.ReadAllText(Path.Combine(scripts, "ChunkMesher.cs")));
        Assert.Contains("private static Vector3 Yaw(Vector3 p, int quarterTurns) { float x = p.x, z = p.z; for (int i = 0; i < (quarterTurns & 3); i++) "
            + "{ float dx = x - 0.5f, dz = z - 0.5f; x = 0.5f - dz; z = 0.5f + dx; } return new Vector3(x, p.y, z); }", geometry);
        Assert.Contains("faces[i] = faces[i].Map(p => Yaw(p, orientation));", geometry);           // after the bitmap's boxes
        Assert.Contains("float x0 = box.X0 / g, y0 = box.Y0 / g, z0 = box.Z0 / g;", geometry);    // bitmap x → cell x, z → z
        Assert.Contains("Vector3 a = cell + Scaled(face.A)", mesher);                                // cell + local, no mirror
    }

    /// <summary>Every generated sofa: at both ends the armrest voxels stand on the OUTER side of the row, and every end's
    /// backrest voxels on the wall side.</summary>
    [Fact]
    public void TheSofasArmrests_StandAtTheOuterEnds_InTheVoxelsTheGameDraws()
    {
        int ends = 0;
        foreach (var (name, cosy, _, room, _, two) in Cases().Where(c => IsTavern(c.Role)))
        {
            var region = new HashSet<(int X, int Z)>(room.Region);
            var sofa = two.Where(w => w.B == cosy.Cushion && Form(w) is (int)BlockShape.SofaLeft or (int)BlockShape.SofaRight or (int)BlockShape.Bench)
                .ToDictionary(w => (w.X, w.Z));
            foreach (var end in sofa.Values.Where(w => Form(w) != (int)BlockShape.Bench))
            {
                var inner = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Single(d => sofa.ContainsKey((end.X + d.Item1, end.Z + d.Item2)));
                (int X, int Z) outer = (-inner.Item1, -inner.Item2);
                var (back, armrest) = VoxelsAboveTheSeat(end.Shape);
                Assert.NotEmpty(armrest);
                Assert.True(armrest.All(v => (v.X * outer.X) + (v.Z * outer.Z) > 0),
                    $"{name}: the {(BlockShape)Form(end)} at ({end.X},{end.Z}) has its armrest toward the rest of the sofa");
                AssertBackToTheWall(name, end, back, region);
                ends++;
            }
        }

        Assert.True(ends > 40, $"only {ends} sofa ends");
    }

    /// <summary>Every generated armchair and bookcase turns the back of its voxels to the wall and its open side to the room.</summary>
    [Fact]
    public void TheArmchairsAndBookcases_TurnTheBackOfTheirVoxelsToTheWall()
    {
        int armchairs = 0, bookcases = 0;
        foreach (var (name, _, _, room, _, two) in Cases())
        {
            var region = new HashSet<(int X, int Z)>(room.Region);
            foreach (var w in two.Where(w => Form(w) is (int)BlockShape.Armchair or (int)BlockShape.Bookcase or (int)BlockShape.Shelf))
            {
                AssertBackToTheWall(name, w, VoxelsAboveTheSeat(w.Shape).Back, region);
                armchairs += Form(w) == (int)BlockShape.Armchair ? 1 : 0;
                bookcases += Form(w) == (int)BlockShape.Bookcase ? 1 : 0;
            }
        }

        Assert.True(armchairs > 20 && bookcases > 20, $"{armchairs} armchairs, {bookcases} bookcases");
    }

    private static void AssertBackToTheWall(string name, W w, List<(int X, int Z)> back, HashSet<(int X, int Z)> region)
    {
        var side = SideOf(back);
        Assert.True(!region.Contains((w.X + side.X, w.Z + side.Z)), $"{name}: the {(BlockShape)Form(w)} at ({w.X},{w.Z}) has its back to the room");
        Assert.True(region.Contains((w.X - side.X, w.Z - side.Z)), $"{name}: the {(BlockShape)Form(w)} at ({w.X},{w.Z}) faces a wall");
    }
}
