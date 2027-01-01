// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The fluid pump under water (#4915): a diver aims at the oil or the red fluid THROUGH the water, and pumps water only when
/// nothing else is there.
/// </summary>
public sealed class PumpAimTests
{
    private const float Reach = 8f; // PlayerController.Reach
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    /// <summary>A little world with water everywhere that nothing else stands.</summary>
    private readonly struct Sea : IAimCells
    {
        private readonly Dictionary<(int X, int Y, int Z), string?> _blocks;

        public Sea(Dictionary<(int X, int Y, int Z), string?> blocks) => _blocks = blocks;

        public AimCell At(int x, int y, int z, bool fromFluid) => KeyAt(x, y, z) == null ? AimCell.Open : AimCell.Block; // the pump's ordinary aim

        public bool IsFluid(int x, int y, int z) => KeyAt(x, y, z) is { } key && (key is "water" or "lava" || Content.GetBlock(key)?.Liquid == true);

        public string? KeyAt(int x, int y, int z) => _blocks.TryGetValue((x, y, z), out var key) ? key : "water";
    }

    /// <summary>What the pump draws when the diver at (0,0,0) looks along +X: the other fluid, else the ordinary aim.</summary>
    private static (string? Key, int X) Pumps(Dictionary<(int X, int Y, int Z), string?> blocks, float length = Reach)
    {
        var sea = new Sea(blocks);
        var ray = new AimRay(0.5f, 0.5f, 0.5f, 1f, 0f, 0f, length);
        if (PumpAim.TryOtherFluid(ref sea, ray, WorldConstants.Circumference, Pumpable, out var hit))
        {
            return (sea.KeyAt(hit.X, hit.Y, hit.Z), hit.X);
        }

        return AimWalk.March(ref sea, ray, WorldConstants.Circumference, out hit) ? (sea.KeyAt(hit.X, hit.Y, hit.Z), hit.X) : (null, 0);
    }

    private static bool Pumpable(string key) => Content.GetBlock(key) is { } block && MiningRules.IsPumpable(block);

    [Theory]
    [InlineData("oil")]
    [InlineData("lava")]
    [InlineData("gt_fluid")]
    public void ADiver_PumpsTheOtherFluid_ThroughTheWater(string fluid)
        => Assert.Equal((fluid, 4), Pumps(new() { [(4, 0, 0)] = fluid, [(5, 0, 0)] = fluid }));

    [Fact]
    public void WithoutAnotherFluid_TheDiverPumpsTheWaterAroundThem() => Assert.Equal(("water", 0), Pumps(new()));

    [Fact]
    public void ABlockInTheWay_LeavesTheWater()
        => Assert.Equal(("water", 0), Pumps(new() { [(3, 0, 0)] = "stone", [(4, 0, 0)] = "oil" }));

    [Fact]
    public void TheTipOfATallPlant_IsABlockInTheWay()
    {
        // A growth form stands in the cell below the ray and is drawn up into it.
        string key = GrowthForms.BigTuftKey;
        int x = 4;
        while (GrowthForms.StepAt(key, x, 0, 0) != GrowthForms.Steps - 1)
        {
            x++;
        }

        float tip = GrowthForms.HeightOfStep(key, GrowthForms.Steps - 1) - 0.03f;
        var ray = new AimRay(x - 2.5f, tip, 0.5f, 1f, 0f, 0f, Reach);
        var behindIt = new Sea(new() { [(x, 0, 0)] = key, [(x + 2, 1, 0)] = "oil" });
        Assert.False(PumpAim.TryOtherFluid(ref behindIt, ray, WorldConstants.Circumference, Pumpable, out _));

        var alone = new Sea(new() { [(x + 2, 1, 0)] = "oil" });
        Assert.True(PumpAim.TryOtherFluid(ref alone, ray, WorldConstants.Circumference, Pumpable, out _));
    }
    [Fact]
    public void OutOfReach_ItStaysTheWater() => Assert.Equal(("water", 0), Pumps(new() { [(6, 0, 0)] = "oil" }, length: 4f));

    [Fact]
    public void AnAirPocket_DoesNotEndTheLook()
        => Assert.Equal(("oil", 4), Pumps(new() { [(2, 0, 0)] = null, [(3, 0, 0)] = null, [(4, 0, 0)] = "oil" }));

    [Fact]
    public void AboveWater_TheFirstFluidCounts_AsBefore()
    {
        var blocks = new Dictionary<(int X, int Y, int Z), string?> { [(0, 0, 0)] = null, [(1, 0, 0)] = null, [(4, 0, 0)] = "oil" };
        Assert.Equal(("water", 2), Pumps(blocks));
    }

    [Fact]
    public void InAnotherFluid_ThePumpDrawsThatOne()
        => Assert.Equal(("oil", 0), Pumps(new() { [(0, 0, 0)] = "oil", [(4, 0, 0)] = "lava" }));
}
