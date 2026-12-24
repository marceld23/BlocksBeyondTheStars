// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4615: a grass cell with a broken top edge keeps its grass. The form reports the missing piece (<see cref="TopNotch"/>);
/// blades, flowers and the fringe grow on the ground that is left, and nothing hangs in the air over the gap.
/// </summary>
public sealed class TopNotchTests
{
    private const int G = TerrainForms.G;
    private const long Salt = 20261224;

    // Bit f = the neighbour across face f is air: the top with one side or two sides (corners and ridges).
    private static readonly int[] Edges =
    {
        1 | (1 << 2), 1 | (1 << 3), 1 | (1 << 4), 1 | (1 << 5), 1 | (1 << 2) | (1 << 4), 1 | (1 << 2) | (1 << 5),
        1 | (1 << 3) | (1 << 4), 1 | (1 << 3) | (1 << 5), 1 | (1 << 2) | (1 << 3), 1 | (1 << 4) | (1 << 5),
    };

    private static IEnumerable<(int Open, bool[] Vox, TopNotch Notch)> GrassEdges()
    {
        foreach (int open in Edges)
        {
            for (int c = 0; c < 400; c++)
            {
                var vox = new bool[TerrainForms.Cells];
                if (TerrainForms.TrySelect(TerrainForms.FamilyGrass, open, (c * 37) - 900, (c % 11) + 40, (c * 13) - 300, Salt, 2f, vox, out var notch))
                {
                    yield return (open, vox, notch);
                }
            }
        }
    }

    private static bool Inside(TopNotch n, int x, int y, int z)
        => n.Any && x >= n.X0 && x < n.X1 && z >= n.Z0 && z < n.Z1 && y >= n.Floor;

    [Fact]
    public void TheNotch_IsExactlyThePieceThatIsMissing()
    {
        var sides = new HashSet<int>();
        int intact = 0;
        foreach (var (open, vox, notch) in GrassEdges())
        {
            if (!notch.Any)
            {
                intact++;
                for (int z = 0; z < G; z++)
                {
                    for (int x = 0; x < G; x++)
                    {
                        Assert.True(vox[TerrainForms.Index(x, G - 1, z)], "an unreported gap in the top");
                    }
                }

                continue;
            }

            sides.Add(notch.Side);
            Assert.NotEqual(0, open & (1 << notch.Side));
            Assert.InRange(notch.Depth, 2, 3);
            for (int i = 0; i < TerrainForms.Cells; i++)
            {
                int x = i % G, z = (i / G) % G, y = i / (G * G);
                Assert.Equal(!Inside(notch, x, y, z), vox[i]);
            }
        }

        Assert.Equal(new[] { 2, 3, 4, 5 }, sides.OrderBy(s => s));
        Assert.True(intact > 100, $"only {intact} grass edges keep their top (the overhanging sod)");
    }

    [Fact]
    public void OnlyGrass_ReportsANotch()
    {
        var vox = new bool[TerrainForms.Cells];
        foreach (byte family in new[] { TerrainForms.FamilyRock, TerrainForms.FamilySoft })
        {
            for (int c = 0; c < 2000; c++)
            {
                TerrainForms.TrySelect(family, 1 | (1 << 2), c, 40, c * 3, Salt, 2f, vox, out var notch);
                Assert.False(notch.Any);
            }
        }
    }

    [Fact]
    public void ThePackedNumbers_ReadBackTheSame()
    {
        Assert.Equal(0, default(TopNotch).Pack());
        Assert.False(TopNotch.Unpack(0).Any);
        Assert.Equal(0f, default(TopNotch).ShaderCode(false));
        Assert.Equal(0f, default(TopNotch).ShaderCode(true));
        foreach (var (_, _, notch) in GrassEdges().Where(e => e.Notch.Any))
        {
            var again = TopNotch.Unpack(notch.Pack());
            Assert.Equal(notch, again);

            // The shader's own way back to the box (BbtsShellNotch in GrassShellCommon.hlsl), in float steps.
            float code = notch.ShaderCode(false);
            Assert.True(code > 0f);
            Assert.Equal(-code, notch.ShaderCode(true));
            float c = Math.Abs(code) - 1f;
            float a = MathF.Floor((c + 0.5f) / 9f), b = MathF.Floor((a + 0.5f) / 9f), d = MathF.Floor((b + 0.5f) / 9f);
            Assert.Equal((notch.X0, notch.Z0, notch.X1, notch.Z1), ((int)(c - (9f * a)), (int)(a - (9f * b)), (int)(b - (9f * d)), (int)d));
        }
    }

    [Fact]
    public void TheFringe_HangsOverEveryEdgeThatIsLeft_AndOverNothingElse()
    {
        var pieces = new List<TopNotch.EdgePiece>();
        int inner = 0;
        foreach (var (open, vox, notch) in GrassEdges())
        {
            for (int edge = 0; edge < 4; edge++)
            {
                if ((open & (1 << (edge + 2))) == 0)
                {
                    continue;
                }

                notch.EdgePieces(edge, pieces);
                Assert.True(pieces.Sum(p => p.Length) <= G);
                var covered = new int[G];
                Array.Fill(covered, -1);
                foreach (var piece in pieces)
                {
                    for (int t = piece.From; t < piece.To; t++)
                    {
                        Assert.Equal(-1, covered[t]);
                        covered[t] = piece.Inset;
                    }
                }

                for (int t = 0; t < G; t++)
                {
                    bool filled = Top(vox, edge, 0, t);
                    if (filled)
                    {
                        Assert.Equal(0, covered[t]); // the cell's own border is still there
                    }
                    else if (covered[t] >= 0)
                    {
                        Assert.True(Top(vox, edge, covered[t], t), "a fringe with no ground under its roots");
                        Assert.False(Top(vox, edge, covered[t] - 1, t), "a fringe in the middle of the ground");
                        inner++;
                    }
                    else
                    {
                        Assert.NotEqual(notch.Side - 2, edge); // only the open end of a notch round a corner stays without one
                    }
                }
            }
        }

        Assert.True(inner > 500, $"only {inner} micro cells of inner edge in the sweep");
    }

    // Whether the top micro cell `inset` steps behind an edge is filled; `t` runs along the edge.
    private static bool Top(bool[] vox, int edge, int inset, int t) => edge switch
    {
        0 => vox[TerrainForms.Index(G - 1 - inset, G - 1, t)],
        1 => vox[TerrainForms.Index(inset, G - 1, t)],
        2 => vox[TerrainForms.Index(t, G - 1, G - 1 - inset)],
        _ => vox[TerrainForms.Index(t, G - 1, inset)],
    };

    [Fact]
    public void ClumpsTuftsAndFlowers_StandOnTheGroundThatIsLeft()
    {
        foreach (var (_, _, notch) in GrassEdges().Where(e => e.Notch.Any))
        {
            // A clump squeezed by IntactShare around the middle fills exactly the strip behind the notch.
            float half = notch.IntactShare / 2f, across = notch.AlongX ? notch.MiddleX : notch.MiddleZ;
            float low = across - half, high = across + half;
            bool atHighSide = notch.Side is 2 or 4;
            Assert.Equal(atHighSide ? -0.5f : 0.5f, atHighSide ? low : high, 4);
            Assert.Equal((atHighSide ? (notch.AlongX ? notch.X0 : notch.Z0) : (notch.AlongX ? notch.X1 : notch.Z1)) / 8f - 0.5f, atHighSide ? high : low, 4);
            Assert.False(notch.Covers(notch.MiddleX, notch.MiddleZ, 0.2f));

            for (float ox = -MeadowField.MaxFlowerOffset; ox <= MeadowField.MaxFlowerOffset; ox += 0.05f)
            {
                for (float oz = -MeadowField.MaxFlowerOffset; oz <= MeadowField.MaxFlowerOffset; oz += 0.05f)
                {
                    var (x, z) = notch.KeepClear(ox, oz, 0.05f);
                    Assert.False(notch.Covers(x, z, 0.05f), $"a flower over the gap at {x}, {z}");
                    if (!notch.Covers(ox, oz, 0.05f))
                    {
                        Assert.Equal((ox, oz), (x, z)); // a flower on firm ground stays where it is
                    }
                }
            }
        }
    }

    [Fact]
    public void AnIntactTop_ChangesNothing()
    {
        var none = default(TopNotch);
        var pieces = new List<TopNotch.EdgePiece>();
        for (int edge = 0; edge < 4; edge++)
        {
            none.EdgePieces(edge, pieces);
            var piece = Assert.Single(pieces);
            Assert.Equal((0, G, 0, 0f), (piece.From, piece.To, piece.Inset, piece.Middle));
        }

        Assert.Equal((0f, 0f, 1f, 0f), (none.MiddleX, none.MiddleZ, none.IntactShare, none.Drop));
        Assert.Equal((0.3f, -0.3f), none.KeepClear(0.3f, -0.3f, 0.05f));
    }
}
