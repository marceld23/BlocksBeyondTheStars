// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4707: in water one cell deep the inner plants of a dense bed have plants beside them and air above, so the wet-cell rule
/// called them dry and the bed showed boxes without water. The plants that grow in water carry it from one to the next.
/// </summary>
public sealed class WetBedTests
{
    private const ushort Stone = 1;
    private const ushort Water = 7;
    private const ushort Coral = 9;
    private const ushort Lily = 10;
    private const ushort Flower = 11;
    private const ushort Torch = 12;

    private sealed class Grid
    {
        private readonly Dictionary<(int, int, int), ushort> _cells = new();

        public int UnloadedFromX { get; set; } = int.MaxValue;

        public Grid Set(int x, int y, int z, ushort id)
        {
            _cells[(x, y, z)] = id;
            return this;
        }

        public Grid Fill(int x0, int x1, int y, int z0, int z1, ushort id)
        {
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    Set(x, y, z, id);
                }

            return this;
        }

        public ushort At(int x, int y, int z) => Loaded(x, y, z) && _cells.TryGetValue((x, y, z), out var id) ? id : (ushort)0;

        public bool Loaded(int x, int y, int z) => x < UnloadedFromX;

        public bool NonFull(int x, int y, int z) => At(x, y, z) >= Coral;

        /// <summary>The answer without the species test: the rule every other block keeps.</summary>
        public bool WetBefore(int x, int y, int z) => WetCell.IsWet(At, Water, NonFull, x, y, z);

        public bool IsWet(int x, int y, int z)
            => WetCell.IsWet(At, Water, NonFull, id => id is Coral or Lily, Loaded, x, y, z);

        /// <summary>A pond one cell deep (y 0) of the given half width, sand under it, a bank around it at the same level.</summary>
        public static Grid Pond(int half)
            => new Grid().Fill(-half - 1, half + 1, -1, -half - 1, half + 1, Stone)
                .Fill(-half - 1, half + 1, 0, -half - 1, half + 1, Stone)
                .Fill(-half, half, 0, -half, half, Water);

        /// <summary>A straight ditch along x between two stone walls, open at the top: a plant in it has two solid sides.</summary>
        public static Grid Ditch(int length)
            => new Grid().Fill(-1, length, -1, -1, 1, Stone).Fill(-1, length, 0, -1, -1, Stone).Fill(-1, length, 0, 1, 1, Stone);
    }

    [Fact]
    public void AThreeByThreeBed_InAOneDeepPond_IsWetToItsMiddle()
    {
        var g = Grid.Pond(4).Fill(-1, 1, 0, -1, 1, Coral);
        Assert.False(g.WetBefore(0, 0, 0)); // the box: four corals beside it, air above it
        Assert.False(g.WetBefore(1, 0, 0)); // and the middle of an edge: one water side only
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                Assert.True(g.IsWet(x, 0, z), $"coral ({x}, {z})");
            }
    }

    [Fact]
    public void ABedThatFillsThePondToItsBanks_IsWetFromTheOneWaterCellLeft()
    {
        var g = Grid.Pond(2).Fill(-2, 2, 0, -2, 2, Lily).Set(-2, 0, -2, Water);
        Assert.True(g.IsWet(2, 0, 1)); // seven steps from the plant beside the water
        Assert.True(g.IsWet(0, 0, 0));
    }

    [Fact]
    public void APairInADitch_CarriesTheWaterOn_AndADryPairDoesNot()
    {
        var wet = Grid.Ditch(4).Set(0, 0, 0, Water).Set(1, 0, 0, Coral).Set(2, 0, 0, Coral);
        Assert.False(wet.WetBefore(1, 0, 0));
        Assert.True(wet.IsWet(1, 0, 0)); // two walls, water, a coral
        Assert.True(wet.IsWet(2, 0, 0)); // two walls, a coral, one open side

        var dry = Grid.Ditch(4).Set(1, 0, 0, Coral).Set(2, 0, 0, Coral);
        Assert.False(dry.IsWet(1, 0, 0)); // two plants without water never wet each other
        Assert.False(dry.IsWet(2, 0, 0));
    }

    [Fact]
    public void TheWaterRunsEightPlantsFar_NotNine()
    {
        var g = Grid.Ditch(14).Set(0, 0, 0, Water).Fill(1, 12, 0, 0, 0, Coral);
        Assert.Equal(8, WetCell.MaxBedSteps);
        Assert.True(g.IsWet(1 + WetCell.MaxBedSteps, 0, 0)); // eight steps to the plant beside the water
        Assert.False(g.IsWet(2 + WetCell.MaxBedSteps, 0, 0));
        // Asked again from the near end: the answers do not depend on the order.
        Assert.True(g.IsWet(1, 0, 0));
        Assert.False(g.IsWet(2 + WetCell.MaxBedSteps, 0, 0));
    }

    [Fact]
    public void APlantOnTheBank_WithTwoOpenSides_StaysAsItIs_AndCarriesNothing()
    {
        var bank = new Grid().Fill(-3, 3, -1, -3, 3, Stone).Set(0, 0, 0, Coral).Set(1, 0, 0, Water).Set(-1, 0, 0, Coral);
        Assert.False(bank.IsWet(0, 0, 0)); // water, a plant, two open sides
        Assert.False(bank.IsWet(-1, 0, 0)); // and nothing goes through it

        // With water on two sides it was wet before, two open sides or not, and still is.
        var corner = new Grid().Fill(-3, 3, -1, -3, 3, Stone).Fill(-3, 3, 0, -3, -1, Water)
            .Set(0, 0, 0, Coral).Set(1, 0, 0, Water);
        Assert.True(corner.IsWet(0, 0, 0));
        Assert.Equal(corner.WetBefore(0, 0, 0), corner.IsWet(0, 0, 0));
    }

    [Fact]
    public void WaterBelow_NeverCounts()
    {
        var g = Grid.Ditch(3).Fill(0, 2, -1, 0, 0, Water).Set(0, 0, 0, Lily).Set(1, 0, 0, Lily).Set(2, 0, 0, Lily);
        Assert.False(g.IsWet(1, 0, 0));
    }

    [Theory]
    [InlineData(Flower)]
    [InlineData(Torch)]
    [InlineData(Stone)]
    public void AnotherBlockBetweenTwoCorals_CarriesNothing_AndStaysAsItWas(ushort between)
    {
        var g = Grid.Ditch(5).Set(0, 0, 0, Water).Set(1, 0, 0, Coral).Set(2, 0, 0, between).Set(3, 0, 0, Coral);
        Assert.True(g.IsWet(1, 0, 0));
        Assert.False(g.IsWet(2, 0, 0)); // one coral beside it is no water
        Assert.False(g.IsWet(3, 0, 0));
    }

    [Fact]
    public void ACoralUnderAWetLily_IsWet_ByTheStalkRule()
    {
        // Two cells deep: corals on the bed, a lily mat on them. No water above any coral, and its bed level is walled in.
        var g = Grid.Pond(3).Fill(-4, 4, -1, -4, 4, Stone).Fill(-1, 1, 0, -1, 1, Lily).Set(0, -1, 0, Coral);
        Assert.False(g.WetBefore(0, -1, 0));
        Assert.True(g.IsWet(0, 0, 0));
        Assert.True(g.IsWet(0, -1, 0));
        // A torch down there stands under the same water: what stands above it is wet.
        Assert.True(g.Set(0, -1, 0, Torch).IsWet(0, -1, 0));
    }

    [Fact]
    public void ABedThatRunsOverTheLoadedEdge_ShowsNoDryBox()
    {
        var g = Grid.Ditch(8).Set(7, 0, 0, Water).Fill(2, 6, 0, 0, 0, Coral);
        g.UnloadedFromX = 5; // the water and the last two corals are in a chunk that is not here
        Assert.True(g.IsWet(3, 0, 0));
        Assert.True(g.IsWet(4, 0, 0));
        Assert.False(WetCell.IsWet(g.At, Water, g.NonFull, id => id == Coral, null, 3, 0, 0)); // read as air, it would be a box
    }

    [Fact]
    public void ThePlantsThatCarryWater_AreExactlyTheAquaticOnesAndTheFingerCoral()
    {
        var expected = new[] { "flora_coral", "flora_fingercoral", "flora_kelp", "flora_lily", "flora_seagrass" };
        var content = TestContent.Shared;
        Assert.Equal(expected, content.Blocks.Keys.Where(FloraCatalog.GrowsInWater).OrderBy(k => k, StringComparer.Ordinal));
        Assert.False(FloraCatalog.GrowsInWater("flora_hangkelp"));
        Assert.False(FloraCatalog.GrowsInWater(null));
        Assert.Equal(expected, content.Blocks.Keys.Where(k => FloraCatalog.RegrowsInWater(k, waterAbove: false)).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(new[] { GrowthForms.FingerCoralKey }, content.Blocks.Keys.Where(k => FloraCatalog.RegrowsInWater(k, waterAbove: true)));
        Assert.False(FloraCatalog.Find(GrowthForms.FingerCoralKey)!.Aquatic); // that flag would hand it to the water pass

        var test = WetCell.WaterPlantTest(content);
        Assert.Equal(expected, content.Blocks.Values.Where(b => test(b.NumericId.Value)).Select(b => b.Key).OrderBy(k => k, StringComparer.Ordinal));
        Assert.False(test(ushort.MaxValue));
    }

    [Theory]
    [InlineData("torch")]
    [InlineData("torch_off")]
    [InlineData("lantern")]
    [InlineData("lantern_off")]
    public void AnUnlitTorch_LeavesItsCellAsFreeAsALitOne(string key) => Assert.True(WetCell.IsNonFullKey(key));
}
