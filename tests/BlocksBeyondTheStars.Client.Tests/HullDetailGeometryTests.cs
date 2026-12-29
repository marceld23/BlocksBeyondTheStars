// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4763, #4764: the faces of the bells and the raised plates.</summary>
public sealed class HullDetailGeometryTests
{
    private static readonly HullDetailLevel[] Levels = { HullDetailLevel.Potato, HullDetailLevel.Low, HullDetailLevel.Medium, HullDetailLevel.High };

    private static List<HullQuad> Bell(int w, int h, HullDetailLevel level)
    {
        var quads = new List<HullQuad>();
        HullDetailGeometry.AddBell(quads, new HullBell(2, 3, 4, w, h), level);
        return quads;
    }

    private static List<HullQuad> Plate(int face, int a, int b, HullPlatePattern pattern, bool turned, HullDetailLevel level)
    {
        var quads = new List<HullQuad>();
        HullDetailGeometry.AddPlate(quads, new HullPlate(2, 3, 4, face, a, b, pattern, turned, 3), level);
        return quads;
    }

    private static Vector3 Normal(HullQuad q) => Vector3.Normalize(Vector3.Cross(q.B - q.A, q.C - q.A));

    private static IEnumerable<Vector3> Corners(HullQuad q) => q.IsTriangle ? new[] { q.A, q.B, q.C } : new[] { q.A, q.B, q.C, q.D };

    private static Vector3 Middle(HullQuad q) => Corners(q).Aggregate(Vector3.Zero, (s, v) => s + v) / Corners(q).Count();

    private static int Vertices(IEnumerable<HullQuad> quads) => quads.Sum(q => q.IsTriangle ? 3 : 4);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(6, 1)]
    public void ABell_PointsAstern_InsideItsOwnOpening_WithARecessedThroat(int w, int h)
    {
        foreach (var level in Levels)
        {
            var quads = Bell(w, h, level);
            var points = quads.SelectMany(Corners).ToList();
            float length = HullDetailGeometry.BellLength(w, h);
            Assert.InRange(length, 0.4f, 0.95f);
            Assert.All(points, p =>
            {
                Assert.InRange(p.X, 2f - 1e-4f, 2f + w + 1e-4f);
                Assert.InRange(p.Y, 3f - 1e-4f, 3f + h + 1e-4f);
                Assert.InRange(p.Z, 4f - length - 1e-4f, 4f + 1e-4f); // only behind the engine, never beside it
            });

            var throat = quads.Where(q => q.Part == HullPart.Throat).ToList();
            Assert.NotEmpty(throat);
            Assert.All(throat, q => Assert.True(Normal(q).Z < -0.99f, "the throat looks astern"));
            Assert.All(throat, q => Assert.True(Middle(q).Z > 4f - length + 0.25f, "the throat lies deep in the bell"));

            // The bell's outside looks away from its middle line, its inside looks at it.
            float straightX = Math.Max(0f, (w - h) * 0.5f), straightY = Math.Max(0f, (h - w) * 0.5f);
            foreach (var q in quads.Where(q => q.Part is HullPart.Bell or HullPart.Lining))
            {
                var m = Middle(q) - new Vector3(2f + (w * 0.5f), 3f + (h * 0.5f), 0f);
                var away = new Vector3(m.X - Math.Clamp(m.X, -straightX, straightX), m.Y - Math.Clamp(m.Y, -straightY, straightY), 0f);
                float along = Vector3.Dot(Normal(q), away);
                Assert.True(q.Part == HullPart.Bell ? along > 0f : along < 0f, $"{level} {q.Part} {w}x{h}");
            }
        }
    }

    /// <summary>Every edge of a bell lies between two faces, so nobody looks in behind its rim or into its wall. Only the foot on the
    /// engine or on the mounting plate is open.</summary>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    public void ABell_IsClosed_FromItsFootOn(int w, int h)
    {
        foreach (var level in Levels)
        {
            var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
            (int, int, int) Key(Vector3 v) => ((int)MathF.Round(v.X * 1000f), (int)MathF.Round(v.Y * 1000f), (int)MathF.Round(v.Z * 1000f));
            foreach (var q in Bell(w, h, level).Where(q => q.Part != HullPart.Mount))
            {
                var ring = Corners(q).Select(Key).ToList();
                for (int i = 0; i < ring.Count; i++)
                {
                    var (a, b) = (ring[i], ring[(i + 1) % ring.Count]);
                    if (a != b)
                    {
                        edges[(a, b)] = edges.GetValueOrDefault((a, b)) + 1;
                    }
                }
            }

            int foot = edges.Keys.Max(e => e.Item1.Item3);
            Assert.All(edges.Where(e => e.Key.Item1.Item3 != foot || e.Key.Item2.Item3 != foot),
                e => Assert.True(edges.GetValueOrDefault((e.Key.Item2, e.Key.Item1)) == e.Value, $"{level} {w}x{h}: the edge {e.Key} is open"));
        }
    }

    [Fact]
    public void ABell_CostsLessOnTheLowerLevels()
    {
        int[] vertices = Levels.Select(l => Vertices(Bell(1, 1, l))).ToArray();

        Assert.InRange(vertices[0], 60, 130);   // Potato: a ring
        Assert.InRange(vertices[1], 130, 260);  // Low and the browser: hard edges
        Assert.InRange(vertices[2], 400, 600);  // Medium and High: soft edges
        Assert.Equal(vertices[2], vertices[3]);
    }

    [Fact]
    public void APlate_IsAClosedRaisedBody_OnItsOwnFaces()
    {
        for (int face = 0; face < 6; face++)
        {
            foreach (var pattern in Enum.GetValues<HullPlatePattern>())
            {
                foreach (var level in new[] { HullDetailLevel.Low, HullDetailLevel.Medium, HullDetailLevel.High })
                {
                    foreach (bool turned in new[] { false, true })
                    {
                        foreach (var (a, b) in new[] { (2, 1), (2, 2), (3, 1), (3, 2) })
                        {
                            CheckPlate(face, a, b, Plate(face, a, b, pattern, turned, level), $"{face} {pattern} {level} {turned} {a}x{b}");
                        }
                    }
                }
            }
        }
    }

    private static void CheckPlate(int face, int a, int b, List<HullQuad> quads, string what)
    {
        var plate = new HullPlate(2, 3, 4, face, a, b, HullPlatePattern.Slab, false, 0);
        var last = plate.Cell(a - 1, b - 1);
        var lo = new Vector3(2, 3, 4);
        var hi = new Vector3(last.X + 1, last.Y + 1, last.Z + 1);
        int axis = face < 2 ? 1 : face < 4 ? 0 : 2;
        bool positive = face % 2 == 0;
        float plane = positive ? Get(hi, axis) : Get(lo, axis);
        float thickest = face == 0 ? 0.08f : 0.18f; // on top people walk
        foreach (var q in quads)
        {
            foreach (var p in Corners(q))
            {
                float up = (Get(p, axis) - plane) * (positive ? 1f : -1f);
                Assert.True(up >= -1e-4f && up <= thickest, $"{what}: {up} off the hull");
                for (int other = 0; other < 3; other++)
                {
                    if (other != axis)
                    {
                        Assert.True(Get(p, other) >= Get(lo, other) + 0.12f && Get(p, other) <= Get(hi, other) - 0.12f, $"{what}: over its edge");
                    }
                }
            }
        }

        // Closed and turned outward: the flux of the position field through all faces is the volume above the hull (the open
        // bottom lies in the plane, where the field measured from it is flat), and it is positive.
        var foot = axis == 0 ? new Vector3(plane, 0, 0) : axis == 1 ? new Vector3(0, plane, 0) : new Vector3(0, 0, plane);
        double volume = 0;
        foreach (var q in quads.Where(q => q.Part != HullPart.VentFloor))
        {
            volume += Vector3.Dot(q.A - foot, Vector3.Cross(q.B - foot, q.C - foot)) / 6.0;
            volume += Vector3.Dot(q.A - foot, Vector3.Cross(q.C - foot, q.D - foot)) / 6.0;
        }

        Assert.InRange(volume, a * b * 0.012, a * b * thickest);
    }

    private static float Get(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

    /// <summary>The ceiling: what the bells and plates of a ship add, on top of its blocks (LOOK.md).</summary>
    [Theory]
    [MemberData(nameof(HullDetailPlanTests.Layouts), MemberType = typeof(HullDetailPlanTests))]
    public void TheDetailsOfAShip_StayWithinTheirShare(string layout)
    {
        int Added(HullDetailLevel level)
        {
            var plan = HullDetailPlan.Build(HullDetailPlanTests.Ship(layout, trimmed: true), TestContent.Shared, new HullDetailOptions { Level = level });
            var quads = new List<HullQuad>();
            foreach (var bell in plan.Bells)
            {
                HullDetailGeometry.AddBell(quads, bell, level);
            }

            foreach (var plate in plan.Plates)
            {
                HullDetailGeometry.AddPlate(quads, plate, level);
            }

            return Vertices(quads);
        }

        int high = Added(HullDetailLevel.High), medium = Added(HullDetailLevel.Medium), low = Added(HullDetailLevel.Low);
        Assert.InRange(high, 800, 6000);
        Assert.True(medium < high * 0.95, $"{layout}: {medium} of {high}");
        Assert.True(low < medium * 0.6, $"{layout}: {low} of {medium}");
    }
}
