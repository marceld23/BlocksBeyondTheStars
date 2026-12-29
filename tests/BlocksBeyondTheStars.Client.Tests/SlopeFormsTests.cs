// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4761 / #4762: the slopes of a hull. The corner points of the ramp family are read from the client's geometry source
/// (BlockShapeGeometry.cs, which no .NET test can load) and checked by calculation: every body is closed and faces outward,
/// a ramp and its two corners share the same edge on every common cell side in all 24 orientations, and the sides the hull
/// mesher treats as closed really are full squares. The wiring of the hull paint and of the ship editor is pinned as text.
/// </summary>
public sealed class SlopeFormsTests
{
    private const double Eps = 1e-6;

    private static readonly BlockShape[] Slopes = { BlockShape.Ramp, BlockShape.LowRamp, BlockShape.CornerRamp, BlockShape.InnerCornerRamp };

    public static TheoryData<BlockShape, double> Volumes() => new()
    {
        { BlockShape.Ramp, 1.0 / 2 },
        { BlockShape.LowRamp, 1.0 / 4 },
        { BlockShape.CornerRamp, 1.0 / 3 },
        { BlockShape.InnerCornerRamp, 2.0 / 3 },
    };

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "client", "Assets", "BlocksBeyondTheStars", "Scripts", file))
            .Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>The faces a slope's builder adds, as corner lists in the cell (0..1).</summary>
    private static List<(double X, double Y, double Z)[]> Faces(BlockShape shape)
    {
        string text = Script("BlockShapeGeometry.cs");
        int start = text.IndexOf($"private static void {shape}(List<Face> f)", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{shape}: no builder");
        string body = text.Substring(start, text.IndexOf("\n        }\n", start, StringComparison.Ordinal) - start);
        var faces = new List<(double, double, double)[]>();
        foreach (var line in body.Split('\n').Where(l => l.Contains("f.Add(", StringComparison.Ordinal)))
        {
            faces.Add(Regex.Matches(line, @"new\((?<x>[\d.]+)f?, (?<y>[\d.]+)f?, (?<z>[\d.]+)f?\)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5))
                .Select(m => (Number(m, "x"), Number(m, "y"), Number(m, "z"))).ToArray());
        }

        Assert.All(faces, f => Assert.True(f.Length is 3 or 4));
        return faces;
    }

    private static double Number(Match m, string group) => double.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture);

    private static (double X, double Y, double Z) TurnPoint(int descriptor, (double X, double Y, double Z) p)
    {
        // The turn is linear: the images of the three axes, applied about the centre of the cell.
        var x = BlockShapeFacts.Turn(descriptor, 1, 0, 0);
        var y = BlockShapeFacts.Turn(descriptor, 0, 1, 0);
        var z = BlockShapeFacts.Turn(descriptor, 0, 0, 1);
        double a = p.X - 0.5, b = p.Y - 0.5, c = p.Z - 0.5;
        return (0.5 + (a * x.X) + (b * y.X) + (c * z.X), 0.5 + (a * x.Y) + (b * y.Y) + (c * z.Y), 0.5 + (a * x.Z) + (b * y.Z) + (c * z.Z));
    }

    private static double Along((double X, double Y, double Z) p, (int X, int Y, int Z) d) => ((p.X - 0.5) * d.X) + ((p.Y - 0.5) * d.Y) + ((p.Z - 0.5) * d.Z);

    /// <summary>The corners of the face that lies in the cell side along <paramref name="dir"/>, without their coordinate across
    /// that side (the two cells of a joint then give the same points); empty when no face lies there.</summary>
    private static string[] SidePolygon(BlockShape shape, int descriptor, (int X, int Y, int Z) dir)
    {
        var points = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var face in Faces(shape))
        {
            var turned = face.Select(p => TurnPoint(descriptor, p)).ToArray();
            if (turned.All(p => Math.Abs(Along(p, dir) - 0.5) < Eps))
            {
                foreach (var p in turned)
                {
                    points.Add($"{In(p.X, dir.X)}|{In(p.Y, dir.Y)}|{In(p.Z, dir.Z)}");
                }
            }
        }

        return points.ToArray();
    }

    private static string In(double value, int across) => across != 0 ? "*" : value.ToString("0.0", CultureInfo.InvariantCulture);

    private static bool IsFullSquare(string[] side) => side.Length == 4 && !side.Any(p => p.Contains("0.5", StringComparison.Ordinal));

    private static (int X, int Y, int Z) Opposite((int X, int Y, int Z) d) => (-d.X, -d.Y, -d.Z);

    [Theory]
    [MemberData(nameof(Volumes))]
    public void EverySlope_IsAClosedBody_ThatFacesOutward(BlockShape shape, double volume)
    {
        var edges = new Dictionary<((double, double, double), (double, double, double)), int>();
        double sum = 0;
        foreach (var f in Faces(shape))
        {
            for (int i = 0; i < f.Length; i++)
            {
                var edge = (f[i], f[(i + 1) % f.Length]);
                edges[edge] = edges.GetValueOrDefault(edge) + 1;
            }

            for (int i = 1; i + 1 < f.Length; i++)
            {
                var (a, b, c) = (f[0], f[i], f[i + 1]);
                sum += ((a.X * ((b.Y * c.Z) - (b.Z * c.Y))) + (a.Y * ((b.Z * c.X) - (b.X * c.Z))) + (a.Z * ((b.X * c.Y) - (b.Y * c.X)))) / 6;
            }
        }

        Assert.All(edges, e => Assert.Equal(1, e.Value));
        Assert.All(edges.Keys, e => Assert.True(edges.ContainsKey((e.Item2, e.Item1)), $"{shape}: the edge {e} has no partner"));
        Assert.Equal(volume, sum, 6);
    }

    /// <summary>A ring of ramps in all 24 orientations: the ramp (yaw 0) and the ramp round the corner (yaw 3), joined by the
    /// outer corner at their high side and by the inner corner at the other. Each joint has the same outline on both cells.</summary>
    [Fact]
    public void ARampAndItsCorners_ShareTheirEdge_InAll24Orientations()
    {
        // (corner form, the side of the corner cell the neighbour ramp stands at, that ramp's quarter turns)
        var joints = new (BlockShape Corner, (int X, int Y, int Z) Side, int RampYaw)[]
        {
            (BlockShape.CornerRamp, (1, 0, 0), 0),
            (BlockShape.CornerRamp, (0, 0, 1), 3),
            (BlockShape.InnerCornerRamp, (-1, 0, 0), 0),
            (BlockShape.InnerCornerRamp, (0, 0, -1), 3),
        };
        for (int up = 0; up < 6; up++)
        {
            for (int yaw = 0; yaw < 4; yaw++)
            {
                foreach (var (corner, side, rampYaw) in joints)
                {
                    int cornerForm = ShapeCode.Pack(corner, yaw, up);
                    int rampForm = ShapeCode.Pack(BlockShape.Ramp, (yaw + rampYaw) & 3, up);
                    var dir = BlockShapeFacts.Turn(cornerForm, side.X, side.Y, side.Z);
                    var here = SidePolygon(corner, cornerForm, dir);
                    Assert.Equal(3, here.Length); // a ramp's side triangle
                    Assert.Equal(here, SidePolygon(BlockShape.Ramp, rampForm, Opposite(dir)));
                }
            }
        }
    }

    /// <summary>What the hull mesher takes for closed (<see cref="BlockShapeFacts.SlopeFillsSide"/>) is a full square in the
    /// geometry, and nothing else is: no cube loses a face that nothing covers.</summary>
    [Fact]
    public void SlopeFillsSide_IsExactlyTheFullSquares_OfTheGeometry()
    {
        foreach (var shape in Slopes)
        {
            for (int up = 0; up < 6; up++)
            {
                for (int yaw = 0; yaw < 4; yaw++)
                {
                    int form = ShapeCode.Pack(shape, yaw, up);
                    for (int face = 0; face < 6; face++)
                    {
                        var dir = ShapeCode.FaceDirection(face);
                        bool square = IsFullSquare(SidePolygon(shape, form, dir));
                        Assert.Equal(square, BlockShapeFacts.SlopeFillsSide(form, dir.X, dir.Y, dir.Z));
                    }
                }
            }
        }
    }

    /// <summary>A slope never carries a whole picture (its slanted faces and cut sides are the part "slope"); its full sides do.</summary>
    [Fact]
    public void TheSlantedFacesAndCutSides_AreThePartSlope()
    {
        string text = Script("BlockShapeGeometry.cs");
        foreach (var shape in Slopes)
        {
            int start = text.IndexOf($"private static void {shape}(List<Face> f)", StringComparison.Ordinal);
            string body = text.Substring(start, text.IndexOf("\n        }\n", start, StringComparison.Ordinal) - start);
            foreach (var line in body.Split('\n').Where(l => l.Contains("f.Add(", StringComparison.Ordinal)))
            {
                bool full = line.Contains("floor", StringComparison.Ordinal) || line.Contains("back wall", StringComparison.Ordinal);
                Assert.Equal(!full, line.Contains(".Finish(ShapePart.Slope)", StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void AShapedCell_TakesTheHullPaint_AsTheCubeBesideIt()
    {
        string cell = Script("ChunkMesher.CellKinds.cs");
        Assert.Contains("cell.Dyed ? cell.Dye : (isWood || cell.FloraTinted) ? cell.SpeciesTint : paint;", cell, StringComparison.Ordinal);
        Assert.Contains("cell.FloraTinted ? 1f : painted ? 2f : 0f;", cell, StringComparison.Ordinal);
        string mesher = Script("ChunkMesher.cs");
        Assert.Contains("tf, shapeDesc, designId, designRect, isWood, transparent, leafFlag, paint);", mesher, StringComparison.Ordinal);
        Assert.Contains("build.HullForms = paintTint != null;", mesher, StringComparison.Ordinal); // planets keep the bevel beside a slope
    }

    [Fact]
    public void TheEditors_DrawAFormTurnedAndTipped_AndTheShipBrushTipsIt()
    {
        string view = Script("EditorVoxelChunkView.cs");
        Assert.Contains("ShapeCode.UpFaceOf(data.Shape), ShapeCode.CellOf(data.Shape));", view, StringComparison.Ordinal);
        Assert.Contains("ShapeFaceTextures.FaceUvs(in face, data.Uv, slots, _atlas,", view, StringComparison.Ordinal);
        string editor = Script("ShipEditor.cs");
        Assert.Equal(2, Regex.Matches(editor, "upFace: _turn.Tip\\)", RegexOptions.None, TimeSpan.FromSeconds(5)).Count); // the ghost and the click
        Assert.Contains("Input.GetKeyDown(KeyCode.T)", Script("ShipEditor.Input.cs"), StringComparison.Ordinal);
        Assert.Contains("L(\"ui.ship.tip_t\")", Script("ShipEditor.Ui.cs"), StringComparison.Ordinal);
    }
}
