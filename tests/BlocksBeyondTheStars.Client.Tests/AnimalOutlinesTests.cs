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
/// Which shape a species' fins, crest and bare wings have: drawn from its own number, the same on every client, the natural
/// one on the animals of the earth, none on a creature somebody drew. And a ray's wing, whose three panels must make one edge.
/// </summary>
public sealed class AnimalOutlinesTests
{
    public static IEnumerable<object[]> Shapes()
        => typeof(AnimalOutlines).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(PartOutline)).Select(f => new object[] { f.Name });

    [Theory]
    [MemberData(nameof(Shapes))]
    public void EveryShape_IsACleanPlate_OfTheSizeItReplaces(string name)
    {
        var shape = (PartOutline)typeof(AnimalOutlines).GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var corners = Enumerable.Range(0, shape.Count).Select(i => new Vector2(shape.P(i), shape.Q(i))).ToList();
        Assert.Equal(corners.Count, corners.Distinct().Count());
        for (int i = 0; i < corners.Count; i++)
        {
            for (int k = i + 1; k < corners.Count; k++)
            {
                Assert.False(Cross(corners[i], corners[(i + 1) % corners.Count], corners[k], corners[(k + 1) % corners.Count]), $"{name}: edge {i} crosses edge {k}");
            }
        }

        // The part keeps its reach, and enough of it is left to read as a fin.
        Assert.True(corners.Max(c => c.X) - corners.Min(c => c.X) > 0.9f && corners.Max(c => c.Y) - corners.Min(c => c.Y) > 0.85f, name);
        Assert.Equal((shape.Count - 2) * 3, shape.Triangles().Length);
        float area = 0f;
        var triangles = shape.Triangles();
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector2 a = corners[triangles[t]], b = corners[triangles[t + 1]] - a, c = corners[triangles[t + 2]] - a;
            area += Math.Abs((b.X * c.Y) - (b.Y * c.X)) * 0.5f;
        }

        Assert.InRange(area, 0.4f, 0.99f);
    }

    [Fact]
    public void ASpecies_AlwaysDrawsTheSameShapes_AndSpeciesDiffer()
    {
        var back = new HashSet<string>();
        var side = new HashSet<string>();
        var tail = new HashSet<string>();
        var crest = new HashSet<string>();
        var wing = new HashSet<string>();
        for (int seed = 1; seed <= 80; seed++)
        {
            var one = AnimalOutlines.For("sp1", seed)!;
            var again = AnimalOutlines.For("sp1", seed)!;
            Assert.Same(one.BackFin, again.BackFin);
            Assert.Same(one.WingPanel(true, 1), again.WingPanel(true, 1));
            back.Add(one.BackFin.Key);
            side.Add(one.SideFin.Key);
            tail.Add(one.TailFin.Key);
            crest.Add(one.CrestPlate.Key);
            wing.Add(one.WingPanel(false, 1).Key);
            Assert.NotEqual(one.WingPanel(false, 1).Key, one.WingPanel(false, 2).Key); // two pairs are an insect's
        }

        Assert.Equal((4, 3, 3, 3, 3), (back.Count, side.Count, tail.Count, crest.Count, wing.Count));
    }

    [Fact]
    public void ADrawnCreature_KeepsItsDrawing_AndAnAnimalOfTheEarthIsItself()
    {
        foreach (string drawn in new[] { "au_kuh_alien", "au_hai_schwein", "au_verruecktes_huhn", "au_leni", "au_sreekmakra", "au_mini_michi_paul", "au_flowerling" })
        {
            Assert.True(AnimalOutlines.KeepsItsDrawing(drawn), drawn);
            Assert.Null(AnimalOutlines.For(drawn, 7));
        }

        foreach (string animal in new[] { "au_dolphin", "au_whale", "au_eagle", "au_elephant", "au_dog", "au_cat", "au_monkey" })
        {
            Assert.False(AnimalOutlines.KeepsItsDrawing(animal), animal);
            Assert.Same(PartOutline.Fin, AnimalOutlines.For(animal, 3)!.BackFin);
            Assert.Same(PartOutline.WingOuter, AnimalOutlines.For(animal, 3)!.WingPanel(true, 1));
        }

        Assert.False(AnimalOutlines.KeepsItsDrawing("sp4"));
        Assert.False(AnimalOutlines.KeepsItsDrawing(null));
    }

    [Fact]
    public void ARaysWing_IsOneEdgeFromTheDiscToTheTip()
    {
        for (int panel = 0; panel < 3; panel++)
        {
            float deep = AnimalOutlines.RaySeam(panel), middle = -AnimalOutlines.RaySweep(panel);
            var taper = AnimalOutlines.RayTaper(panel);
            float end = deep * taper.ShareB;
            Assert.InRange(end - AnimalOutlines.RaySeam(panel + 1), -0.02f, 0.02f); // as deep as the next one begins
            if (panel < 2)
            {
                float x = 0.5f, y = 0f, z = 0f; // the middle of the panel's outer end
                taper.Warp(ref x, ref y, ref z);
                Assert.InRange(middle + (z * deep) + AnimalOutlines.RaySweep(panel + 1), -0.02f, 0.02f); // and at the same place
            }
        }

        Assert.True(AnimalOutlines.RaySeam(3) < 0.15f); // a pointed tip
        Assert.True(AnimalOutlines.RaySweep(2) > AnimalOutlines.RaySweep(0)); // swept back
    }

    [Fact]
    public void ARaysWing_GrowsOutOfTheDisc_WithoutASlit()
    {
        // The disc's sides lean in, so the first panel has to reach under them over its whole thickness.
        float high = AnimalOutlines.RayPanelThick * 0.5f / AnimalOutlines.RayDiscThick;
        float root = AnimalOutlines.RayDiscHalf - (AnimalOutlines.RayLap(0) * AnimalOutlines.RayPanelWidth);
        foreach (float y in new[] { -high, 0f, high })
        {
            float x = 0.5f, up = y, z = 0f;
            AnimalOutlines.RayDiscTaper.Warp(ref x, ref up, ref z);
            Assert.True(root < (x * 2f * AnimalOutlines.RayDiscHalf) - 0.01f, $"a slit beside the disc at height {y}");
        }

        Assert.True(AnimalOutlines.RayLap(1) > 0f && AnimalOutlines.RayLap(2) > 0f);
    }

    private static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        => (Turn(a, b, c) * Turn(a, b, d)) < -1e-9f && (Turn(c, d, a) * Turn(c, d, b)) < -1e-9f;

    private static float Turn(Vector2 a, Vector2 b, Vector2 c) => ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
}
