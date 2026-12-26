// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The sheet of forms the weather's particles wear on Medium and High: <see cref="WeatherForms"/>.</summary>
public sealed class WeatherFormsTests
{
    private static readonly byte[] Sheet = WeatherForms.BuildAtlas();

    [Fact]
    public void TheSheet_IsWhole_AndTheSameEveryTime()
    {
        Assert.Equal(WeatherForms.AtlasSize * WeatherForms.AtlasSize * 4, Sheet.Length);
        Assert.Equal(16, WeatherForms.CellCount); // the shader counts four cells to a row
        Assert.Equal(4, WeatherForms.Columns);
        Assert.True(Sheet.AsSpan().SequenceEqual(WeatherForms.BuildAtlas()));
    }

    /// <summary>A form that touched the edge of its cell would leak into its neighbour as soon as the picture gets small.</summary>
    [Fact]
    public void EveryCell_IsEmptyAtItsBorder()
    {
        foreach (var (cell, x, y, i) in Texels())
        {
            if (x < 3 || y < 3 || x >= WeatherForms.CellSize - 3 || y >= WeatherForms.CellSize - 3)
            {
                Assert.True(Sheet[i + 3] == 0, $"cell {cell} covers its border at {x},{y}");
            }
        }
    }

    /// <summary>Form comes from light and dark, never from a colour: every cell has both, and none is an empty or a full square.</summary>
    [Fact]
    public void EveryForm_HasASilhouette_AndLightAndDark()
    {
        var covered = new int[WeatherForms.CellCount];
        var low = Enumerable.Repeat(255, WeatherForms.CellCount).ToArray();
        var high = new int[WeatherForms.CellCount];
        foreach (var (cell, _, _, i) in Texels())
        {
            if (Sheet[i + 3] > 150)
            {
                covered[cell]++;
                low[cell] = Math.Min(low[cell], Sheet[i + 2]);
                high[cell] = Math.Max(high[cell], Sheet[i + 2]);
            }
        }

        for (int c = 0; c < WeatherForms.CellCount; c++)
        {
            float share = covered[c] / (float)(WeatherForms.CellSize * WeatherForms.CellSize);
            Assert.InRange(share, 0.08f, 0.75f);
            Assert.True(high[c] - low[c] >= 40, $"cell {c} is flat: {low[c]}..{high[c]}");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void ASnowflake_HasSixEqualArms(int kind)
    {
        const float C = 0.5f, S = 0.8660254f; // a sixth of a turn
        for (float x = -0.8f; x <= 0.8f; x += 0.1f)
        {
            for (float y = -0.4f; y <= 0.4f; y += 0.1f)
            {
                float here = WeatherForms.Sample(WeatherForms.Snow + kind, x, y).Cover;
                float turned = WeatherForms.Sample(WeatherForms.Snow + kind, (x * C) - (y * S), (x * S) + (y * C)).Cover;
                Assert.Equal(here, turned, 0.02f);
            }
        }
    }

    private static IEnumerable<(int Cell, int X, int Y, int Index)> Texels()
    {
        const int N = WeatherForms.CellSize;
        for (int c = 0; c < WeatherForms.CellCount; c++)
        {
            int x0 = (c % WeatherForms.Columns) * N, y0 = (c / WeatherForms.Columns) * N;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    yield return (c, x, y, (((y0 + y) * WeatherForms.AtlasSize) + x0 + x) * 4);
                }
            }
        }
    }
}
