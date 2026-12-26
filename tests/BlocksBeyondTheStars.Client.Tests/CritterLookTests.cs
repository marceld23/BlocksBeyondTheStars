// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>What the finer micro-fauna wears: the wings of a world (<see cref="CritterWings"/>) and the depth of a tint
/// (<see cref="CritterTones"/>).</summary>
public sealed class CritterLookTests
{
    private static readonly string[] Winged = MicroFaunaKinds.All.Where(k => k.Build == CritterBuild.Moth).Select(k => k.Key).ToArray();

    private static IEnumerable<string> Worlds() => Enumerable.Range(0, 300).Select(i => "body_" + i);

    [Fact]
    public void AWorld_KeepsItsWings_AndNoTwoOfThemShareACutOrADrawing()
    {
        Assert.NotEmpty(Winged);
        foreach (string world in Worlds())
        {
            foreach (string kind in Winged)
            {
                var worn = Enumerable.Range(0, CritterWings.PerWorld).Select(i => CritterWings.Pick(world, kind, i)).ToList();
                Assert.Equal(CritterWings.PerWorld, worn.Select(w => w.Outline).Distinct().Count());
                Assert.Equal(CritterWings.PerWorld, worn.Select(w => w.Pattern).Distinct().Count());
                for (int individual = -7; individual < 40; individual++)
                {
                    Assert.Contains(CritterWings.Pick(world, kind, individual), worn);
                }
            }
        }
    }

    [Fact]
    public void EveryDesign_IsWornSomewhere_AndWorldsDiffer()
    {
        var all = Worlds().SelectMany(w => Enumerable.Range(0, CritterWings.PerWorld).Select(i => CritterWings.Pick(w, "butterfly", i).Index));
        Assert.Equal(Enumerable.Range(0, CritterWings.Designs), all.Distinct().Order());
        Assert.True(Worlds().Select(w => CritterWings.Pick(w, "butterfly", 0).Index).Distinct().Count() > 8);
    }

    [Fact]
    public void ADesignsNumber_LeadsBackToTheDesign()
    {
        for (int i = 0; i < CritterWings.Designs; i++)
        {
            Assert.Equal(i, CritterWings.Design(i).Index);
            Assert.Equal(i, CritterWings.Design(i + CritterWings.Designs).Index);
        }

        Assert.Equal(CritterWings.Pick(string.Empty, "moth", 1), CritterWings.Pick(null, "moth", 1));
    }

    [Fact]
    public void ALightsColour_ComesBackAsItIs()
    {
        var (r, g, b) = CritterTones.Deepen(0.55f, 0.95f, 0.35f, 0f);
        Assert.Equal(0.55f, r, 4);
        Assert.Equal(0.95f, g, 4);
        Assert.Equal(0.35f, b, 4);
    }

    /// <summary>The white goes, the hue stays: which channel leads, and the brightness of a strong colour.</summary>
    [Fact]
    public void AThinnedTint_GetsItsDepthBack_InItsOwnHue()
    {
        const float wash = CritterTones.PictureWash;
        float r = Thin(0.90f), g = Thin(0.35f), b = Thin(0.10f);
        var deep = CritterTones.Deepen(r, g, b, wash);
        Assert.True(deep.R > deep.G && deep.G > deep.B);
        Assert.InRange(deep.R, r - 0.03f, 1f);
        Assert.True(Depth(deep.R, deep.G, deep.B) > Depth(r, g, b) + 0.25f, "still chalk");

        static float Thin(float c) => 1f + ((c - 1f) * (1f - wash));
        static float Depth(float r, float g, float b) => 1f - (Math.Min(r, Math.Min(g, b)) / Math.Max(r, Math.Max(g, b)));
    }

    [Fact]
    public void AGrey_GetsDark_AndNothingLeavesTheRange()
    {
        var fly = CritterTones.Deepen(0.60f, 0.60f, 0.60f, CritterTones.PictureWash);
        Assert.True(fly.R < 0.35f, $"a fly at {fly.R:0.00} is chalk");
        for (int i = 0; i < 1000; i++)
        {
            var c = CritterTones.Deepen((i % 10) / 9f, (i / 10 % 10) / 9f, i / 100 / 9f, CritterTones.PictureWash);
            Assert.All(new[] { c.R, c.G, c.B }, v => Assert.InRange(v, 0f, 1.0001f));
        }
    }
}
