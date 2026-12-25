// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The shapes a creature part can take inside its box: the box that narrows towards one end and the plate cut to an
/// outline. Both must stay closed solids inside the unit cube, light the right way round, and read the hide where the
/// plain box reads it.
/// </summary>
public sealed class CreaturePartFormTests
{
    private static readonly PartTaper[] Tapers =
    {
        PartTaper.None,
        PartTaper.Front(0.6f, 0.5f, shiftY: 1f),
        PartTaper.Back(0.4f, 1f),
        PartTaper.Bottom(0.5f, 0.6f, shiftZ: -0.5f),
        PartTaper.Top(0.3f, 0.3f),
        PartTaper.Right(0.5f, 0.75f, shiftY: -1f),
        PartTaper.Left(1f, 0.4f, shiftZ: 1f),
    };

    /// <summary>Parts whose ends are drawn in: a chest, a rump, a one-piece trunk with its keel, a thigh.</summary>
    private static readonly PartTaper[] SoftTapers =
    {
        PartTaper.None.With(PartSoft.Trunk(front: true, back: false, 0.3f, 0.64f, 0.17f, 0.04f)),
        PartTaper.Back(0.8f, 0.7f, shiftY: 0.5f).With(PartSoft.Trunk(front: false, back: true, 0.4f, 0.64f, 0f, 0.75f, keel: 0.72f)),
        PartTaper.Front(0.9f, 0.8f).With(PartSoft.Trunk(front: true, back: true, 0.5f, 0.64f, 0.17f, 0.3f, keel: 0.72f)),
        PartTaper.Bottom(0.6f, 0.5f, shiftZ: -0.25f).With(PartSoft.Crown(0.45f, 0.5f)),
    };

    public static IEnumerable<object[]> NamedOutlines()
        => typeof(PartOutline).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(PartOutline)).Select(f => new object[] { f.Name });

    [Fact]
    public void NoTaper_IsTheDefault_AndLeavesTheCubeAlone()
    {
        Assert.True(default(PartTaper).IsNone);
        Assert.Equal(0, default(PartTaper).Key);
        Assert.True(PartTaper.Bottom(1f, 1f, shiftZ: 1f).IsNone); // nothing gets narrower: a plain box
        var cube = TiledCube.Build(2, 3, 4, false, 5);
        Assert.Same(cube, TiledCube.Tapered(cube, PartTaper.None));
    }

    [Fact]
    public void TheNarrowEnd_KeepsItsShare_AndSitsWhereItIsShifted()
    {
        var d = TiledCube.Tapered(TiledCube.Build(1, 1, 1, false), PartTaper.Front(0.5f, 0.25f, shiftY: 1f));
        var front = Points(d).Where(p => p.Z > 0.49f).ToList();
        var back = Points(d).Where(p => p.Z < -0.49f).ToList();
        Assert.Equal((-0.25f, 0.25f), (front.Min(p => p.X), front.Max(p => p.X)));
        Assert.Equal((0.25f, 0.5f), (front.Min(p => p.Y), front.Max(p => p.Y))); // flush with the top: a straight nose line
        Assert.Equal((-0.5f, 0.5f), (back.Min(p => p.X), back.Max(p => p.X)));
        Assert.Equal((-0.5f, 0.5f), (back.Min(p => p.Y), back.Max(p => p.Y)));
    }

    [Fact]
    public void EveryTaper_StaysAClosedBoxInsideTheCube_LitTheRightWayRound()
    {
        foreach (var taper in Tapers)
        {
            var d = TiledCube.Tapered(TiledCube.Build(2, 1, 3, false), taper);
            AssertClosedSolid(d, taper.End.ToString(), Vector3.One, minimumFacing: 0.999f);
        }
    }

    /// <summary>The extra rows a soft end needs meet at every edge, whichever way a face runs, and the light follows the bend.</summary>
    [Fact]
    public void EverySoftEnd_StaysAClosedBoxInsideTheCube_LitTheRightWayRound()
    {
        foreach (var taper in SoftTapers)
        {
            Assert.False(taper.IsNone);
            var d = TiledCube.Tapered(TiledCube.Build(2, 1, 3, false), taper);
            Assert.True(d.Positions.Length / 3 <= 90, $"{d.Positions.Length / 3} vertices for one box");
            AssertClosedSolid(d, $"soft {taper.End}", new Vector3(0.5f, 0.4f, 0.7f), minimumFacing: 0.6f);
        }

        Assert.Equal(SoftTapers.Length, SoftTapers.Select(t => t.Key).Distinct().Count());
    }

    [Fact]
    public void AMirroredTaper_IsTheSameShapeOnTheOtherSide()
    {
        foreach (var taper in Tapers.Concat(SoftTapers).Append(PartTaper.Top(0.5f, 0.5f, shiftX: 0.75f)))
        {
            Assert.Equal(taper, taper.Mirrored.Mirrored);
            foreach (var p in Points(TiledCube.Build(1, 1, 1, false)))
            {
                float x = p.X, y = p.Y, z = p.Z, mx = -p.X, my = p.Y, mz = p.Z;
                taper.Warp(ref x, ref y, ref z);
                taper.Mirrored.Warp(ref mx, ref my, ref mz);
                Assert.Equal(new Vector3(-x, y, z), new Vector3(mx, my, mz));
            }
        }
    }

    [Fact]
    public void Tapers_ShareAMesh_WhenTheyDifferByLessThanAStep()
    {
        Assert.Equal(PartTaper.Bottom(0.5f, 0.6f).Key, PartTaper.Bottom(0.505f, 0.597f).Key);
        Assert.NotEqual(PartTaper.Bottom(0.5f, 0.6f).Key, PartTaper.Bottom(0.6f, 0.5f).Key);
        Assert.NotEqual(PartTaper.Bottom(0.5f, 0.6f).Key, PartTaper.Top(0.5f, 0.6f).Key);
        Assert.NotEqual(PartTaper.Bottom(0.5f, 0.6f).Key, PartTaper.Bottom(0.5f, 0.6f, shiftZ: 0.25f).Key);
        Assert.Equal(PartTaper.Smallest, PartTaper.Top(0f, 0f).ShareA); // never a point
    }

    [Fact]
    public void ATaperedBox_ReadsTheHideStraightUnderItsCorners()
    {
        // The sides of a pinned part map v once over the height: a band drawn at a height must stay there.
        var pinned = TiledCube.Tapered(TiledCube.Build(3, 2, 4, true), PartTaper.Front(0.5f, 0.5f));
        for (int v = 0; v < 24; v++)
        {
            int face = v / 4;
            if (face is not 2 and not 3)
            {
                Assert.Equal(pinned.Positions[(v * 3) + 1] + 0.5f, pinned.Uvs[(v * 2) + 1], 5);
            }
        }

        // The end that keeps half the width shows half the repeats, so a texel is as large as at the wide end.
        var plain = TiledCube.Tapered(TiledCube.Build(4, 1, 1, false), PartTaper.Front(0.5f, 1f));
        var us = Enumerable.Range(16, 4).Select(v => plain.Uvs[v * 2]).ToList(); // +Z cap: u along X
        Assert.Equal(2f, us.Max() - us.Min(), 5);
    }

    [Theory]
    [MemberData(nameof(NamedOutlines))]
    public void EveryNamedOutline_IsAClosedPlate_OnEveryAxis(string name)
    {
        var outline = Named(name);
        Assert.Equal((outline.Count - 2) * 3, outline.Triangles().Length);
        foreach (PlateAxis thin in Enum.GetValues<PlateAxis>())
        {
            var size = Size(thin);
            var cube = TiledCube.Build(1, 2, 3, false);
            foreach (float radius in new[] { 0f, 0.0072f })
            {
                foreach (var cut in new[] { outline, PlateForm.OtherSide(outline, thin) })
                {
                    var d = PlateForm.Build(cut, thin, size, radius, cube);
                    AssertClosedSolid(d, $"{name} {thin} {radius}", size, minimumFacing: 0.5f);
                    Assert.InRange(Volume(d), (Area(outline) * (radius > 0f ? 0.9f : 1f)) - 1e-3f, Area(outline) + 1e-3f);
                }
            }
        }
    }

    [Fact]
    public void ATaperedPlate_StaysClosed_EvenWhenTheTaperIsStrong()
    {
        foreach (var taper in Tapers)
        {
            foreach (PlateAxis thin in Enum.GetValues<PlateAxis>())
            {
                AssertClosedSolid(PlateForm.Build(PartOutline.Comb, thin, Size(thin), 0.0072f, TiledCube.Build(1, 1, 1, false), taper: taper),
                    $"{taper.End} {thin}", Size(thin), minimumFacing: -1f);
            }
        }
    }

    [Fact]
    public void AFullPlate_ReadsTheHideWhereTheBoxDoes()
    {
        foreach (bool pinned in new[] { false, true })
        {
            var cube = TiledCube.Build(2, 3, 4, pinned, 6);
            var plate = PlateForm.Build(PartOutline.Square, PlateAxis.X, new Vector3(0.1f, 1.8f, 2.4f), 0f, cube, foldRim: !pinned);
            for (int v = 0; v < 8; v++)
            {
                int face = v / 4;
                var at = Points(plate)[v];
                int twin = Enumerable.Range(face * 4, 4).Single(c => Vector3.Distance(Points(cube)[c], at) < 1e-5f);
                Assert.Equal(cube.Uvs[twin * 2], plate.Uvs[v * 2], 4);
                Assert.Equal(cube.Uvs[(twin * 2) + 1], plate.Uvs[(v * 2) + 1], 4);
            }
        }
    }

    [Fact]
    public void ThePlatesRim_GoesOnFromItsFace_AtTheSameDensity()
    {
        // 0.6 m of hide per repeat: a rim 0.12 m deep is a fifth of a tile, not a smear of one row.
        var plate = PlateForm.Build(PartOutline.Square, PlateAxis.X, new Vector3(0.12f, 0.6f, 0.6f), 0f, TiledCube.Build(1, 1, 1, false));
        for (int row = 8; row < plate.Positions.Length / 3; row += 4)
        {
            var near = new Vector2(plate.Uvs[row * 2], plate.Uvs[(row * 2) + 1]);
            var far = new Vector2(plate.Uvs[(row + 2) * 2], plate.Uvs[((row + 2) * 2) + 1]);
            Assert.Equal(0.2f, Vector2.Distance(near, far), 4);
        }

        var pinned = PlateForm.Build(PartOutline.Square, PlateAxis.X, new Vector3(0.12f, 0.6f, 0.6f), 0f, TiledCube.Build(1, 1, 1, true), foldRim: false);
        Assert.All(Enumerable.Range(0, pinned.Uvs.Length / 2), v => Assert.InRange(pinned.Uvs[(v * 2) + 1], 0f, 1f));
    }

    [Fact]
    public void Outlines_HaveFourToEightCorners_AndOneKeyWhicheverWayTheyRun()
    {
        Assert.Throws<ArgumentException>(() => new PartOutline(0f, 0f, 1f, 0f, 1f, 1f));
        Assert.Throws<ArgumentException>(() => new PartOutline(new float[18]));
        Assert.Throws<ArgumentException>(() => new PartOutline(new float[9]));

        var one = new PartOutline(-0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f, -0.5f, 0.5f);
        Assert.Equal(PartOutline.Square.Key, one.Key);
        Assert.Equal(one.Key, new PartOutline(0.5f, 0.5f, 0.5f, -0.5f, -0.5f, -0.5f, -0.5f, 0.5f).Key); // the other way round
        Assert.NotEqual(PartOutline.EarPointed.Key, PartOutline.EarPointed.Mirrored(first: true).Key);
        Assert.Equal(PartOutline.EarPointed.Key, PartOutline.EarPointed.Mirrored(first: true).Mirrored(first: true).Key);
        Assert.True(PartOutline.Fin.Contains(0f, -0.3f));
        Assert.False(PartOutline.Fin.Contains(0.45f, 0.45f));
        Assert.False(PartOutline.TailFin.Contains(-0.45f, 0f)); // the notch
    }

    private static Vector3 Size(PlateAxis thin)
        => thin == PlateAxis.X ? new Vector3(0.06f, 0.5f, 0.9f) : thin == PlateAxis.Y ? new Vector3(0.7f, 0.06f, 0.5f) : new Vector3(0.4f, 0.6f, 0.06f);

    private static PartOutline Named(string name) => (PartOutline)typeof(PartOutline).GetField(name)!.GetValue(null)!;

    private static float Area(PartOutline outline)
    {
        float twice = 0f;
        for (int i = 0; i < outline.Count; i++)
        {
            twice += (outline.P(i) * outline.Q(i + 1)) - (outline.P(i + 1) * outline.Q(i));
        }

        return twice * 0.5f;
    }

    private static List<Vector3> Points(TiledCube.Data d)
        => Enumerable.Range(0, d.Positions.Length / 3).Select(i => new Vector3(d.Positions[i * 3], d.Positions[(i * 3) + 1], d.Positions[(i * 3) + 2])).ToList();

    private static float Volume(TiledCube.Data d)
    {
        var points = Points(d);
        float six = 0f;
        for (int t = 0; t < d.Triangles.Length; t += 3)
        {
            six += Vector3.Dot(points[d.Triangles[t]], Vector3.Cross(points[d.Triangles[t + 1]], points[d.Triangles[t + 2]]));
        }

        return six / 6f;
    }

    /// <summary>Every edge is walked once each way (no hole, nothing turned over), the solid lies inside the unit cube
    /// and has a volume, and at the part's real <paramref name="size"/> every normal looks the way its triangle does.</summary>
    private static void AssertClosedSolid(TiledCube.Data d, string what, Vector3 size, float minimumFacing)
    {
        var points = Points(d);
        Assert.Equal(d.Positions.Length, d.Normals.Length);
        Assert.Equal(points.Count * 2, d.Uvs.Length);
        Assert.All(points, p => Assert.True(Math.Abs(p.X) <= 0.50001f && Math.Abs(p.Y) <= 0.50001f && Math.Abs(p.Z) <= 0.50001f, $"{what}: {p} leaves the cube"));

        var welded = points.Select(p => points.FindIndex(q => Vector3.Distance(p, q) < 1e-5f)).ToArray();
        var edges = new Dictionary<(int From, int To), int>();
        for (int t = 0; t < d.Triangles.Length; t += 3)
        {
            int a = d.Triangles[t], b = d.Triangles[t + 1], c = d.Triangles[t + 2];
            foreach (var edge in new[] { (welded[a], welded[b]), (welded[b], welded[c]), (welded[c], welded[a]) })
            {
                edges[edge] = edges.GetValueOrDefault(edge) + 1;
            }

            var facing = Vector3.Cross((points[b] - points[a]) * size, (points[c] - points[a]) * size);
            if (facing.Length() < 1e-10f)
            {
                continue;
            }

            foreach (int v in new[] { a, b, c })
            {
                var normal = new Vector3(d.Normals[v * 3], d.Normals[(v * 3) + 1], d.Normals[(v * 3) + 2]);
                Assert.InRange(normal.Length(), 0.999f, 1.001f);
                Assert.True(Vector3.Dot(Vector3.Normalize(facing), Vector3.Normalize(normal / size)) >= minimumFacing - 1e-4f, $"{what}: a normal looks away from its face");
            }
        }

        Assert.All(edges.Where(e => e.Key.From != e.Key.To), e => Assert.Equal(e.Value, edges.GetValueOrDefault((e.Key.To, e.Key.From))));
        Assert.True(Volume(d) > 0f, $"{what}: inside out");
    }
}
