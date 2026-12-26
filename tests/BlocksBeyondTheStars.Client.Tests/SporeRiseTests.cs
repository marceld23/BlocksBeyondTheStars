// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>Where a rising spore starts (<see cref="SporeRise"/>): it used to start a few metres below the eye, which on flat ground is
/// inside the ground, so a player standing there never saw one.</summary>
public sealed class SporeRiseTests
{
    private const int Eye = 65; // the cell of the eye of a player standing on ground whose highest block is 63
    private const int High = Eye + 12;

    [Theory]
    [InlineData(-4)]
    [InlineData(-6)]
    [InlineData(-8)]
    public void OnFlatGround_ASporeRisesFromTheGround(int below)
        => Assert.Equal(64, Start(Column(63), Eye + below));

    [Fact]
    public void WhereTheGroundIsLower_TheStartStaysWhereItWas()
    {
        Assert.Equal(Eye - 6, Start(Column(40), Eye - 6));
        Assert.Equal(64, Start(Column(63), 64)); // right on top of the ground is open as well
    }

    [Fact]
    public void OnAHillOrACrown_ItRisesFromTheTop()
    {
        Assert.Equal(71, Start(Column(70), Eye - 6));
        var tree = Column(63);
        tree.UnionWith(new[] { 68, 69, 70 }); // leaves over a gap of air
        Assert.Equal(71, Start(tree, Eye - 6));
    }

    [Fact]
    public void UnderARoofOrAShip_ThereIsNone()
    {
        var hall = Column(63);
        hall.Add(High + 6); // above the search, but between the spore and the sky
        Assert.Equal(SporeRise.None, Start(hall, Eye - 6));
        Assert.Equal(SporeRise.None, SporeRise.Start((_, _, _) => false, (_, y, _) => y <= 63, 0, 0, Eye - 6, High)); // a parked ship is no block
    }

    [Fact]
    public void WhereTheGroundReachesAboveTheSearch_ThereIsNone()
    {
        Assert.Equal(SporeRise.None, Start(Column(High), Eye - 6));
        Assert.Equal(High, Start(Column(High - 1), Eye - 6));
        Assert.Equal(SporeRise.None, Start(Column(63), 60, high: 60)); // nothing to search
    }

    /// <summary>Whatever the column looks like: a start is air with nothing over it.</summary>
    [Fact]
    public void AStart_IsAlwaysInTheOpenAir()
    {
        var random = new Random(4);
        for (int n = 0; n < 500; n++)
        {
            var column = Column(50 + random.Next(30));
            for (int k = random.Next(4); k > 0; k--)
            {
                column.Add(55 + random.Next(50));
            }

            int start = Start(column, Eye - 4 - random.Next(4));
            Assert.True(start == SporeRise.None || !column.Any(y => y >= start && y <= start + 40), $"{n}: {start}");
        }
    }

    /// <summary>Only the weather that rises asks for it; rain and snow start in the air above as always.</summary>
    [Fact]
    public void OnlyRisingWeather_StartsAtTheGround()
    {
        string fx = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "WeatherFx3D.cs"));
        Assert.Contains("if (rises ? FindRise(ref p, camPos) : InSpawnSphere(p, camPos) && ColumnOpen(", fx);
        Assert.Equal(2, fx.Split("Rises = true").Length); // spores, and nothing else
        Assert.Contains("_riseFrom.Clear();", fx); // an edited block is seen within a second
    }

    private static HashSet<int> Column(int top) => Enumerable.Range(0, top + 1).ToHashSet();

    private static int Start(HashSet<int> column, int low, int high = High)
        => SporeRise.Start((_, from, _) => !column.Any(y => y >= from && y <= from + 40), (_, y, _) => column.Contains(y), 0, 0, low, high);
}
