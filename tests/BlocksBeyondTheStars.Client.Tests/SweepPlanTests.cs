// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>PerfProbe's sweep: what its list means, the order of its rounds, and what its samples say a part costs.</summary>
public sealed class SweepPlanTests
{
    private static readonly string[] Known =
    {
        "msaa", "smaa", "nearshadows", "surfaceforms", "crowns", "crownmid", "middleblocks", "fineblocks", "ssao", "halfpixels", "growthforms",
    };

    [Theory]
    [InlineData("game.exe|-perfProbe", null)] // no sweep at all
    [InlineData("game.exe|-perfSweepRounds|3", null)] // the longer flag is not the shorter one
    [InlineData("game.exe|-perfSweep", "")]
    [InlineData("game.exe|-perfSweep|-perfOut|x", "")]
    [InlineData("game.exe|-perfsweep|medium|-perfSweepRounds|3", "medium")]
    [InlineData("game.exe|-perfSweep| msaa,crowns ", "msaa,crowns")]
    public void TheList_IsWhatFollowsTheFlag(string line, string? list) => Assert.Equal(list, SweepPlan.ListFrom(line.Split('|')));

    [Theory]
    [InlineData("-perfSweep", 1)]
    [InlineData("-perfSweepRounds", 1)]
    [InlineData("-perfSweepRounds|many", 1)]
    [InlineData("-perfSweepRounds|0", 1)]
    [InlineData("-perfSweep|medium|-perfSweepRounds|3", 3)]
    [InlineData("-perfSweepRounds|99", 5)] // a typo must not cost an hour
    public void TheRounds_StayWithinReason(string line, int rounds) => Assert.Equal(rounds, SweepPlan.RoundsFrom(line.Split('|')));

    [Fact]
    public void NoList_IsEveryPart_InItsOwnOrder()
    {
        var skipped = new List<string>();
        var plan = SweepPlan.Parse(string.Empty, Known, skipped);
        Assert.Equal(Known, plan.ConvertAll(e => e.Name));
        Assert.All(plan, e => Assert.Equal(new[] { e.Name }, e.Parts));
        Assert.Empty(skipped);
    }

    [Fact]
    public void Medium_StandsForItsTenParts()
    {
        var skipped = new List<string>();
        var plan = SweepPlan.Parse("Medium", Known, skipped);
        Assert.Equal(
            new[] { "msaa", "smaa", "nearshadows", "surfaceforms", "crowns", "crownmid", "middleblocks", "fineblocks", "ssao", "halfpixels" },
            plan.ConvertAll(e => e.Name));
        Assert.Empty(skipped);
    }

    [Fact]
    public void ADot_SwitchesPartsTogether()
    {
        var plan = SweepPlan.Parse("smaa.nearshadows.surfaceforms", Known, new List<string>());
        Assert.Equal(new[] { "smaa", "nearshadows", "surfaceforms" }, Assert.Single(plan).Parts);
    }

    [Fact]
    public void ANamedList_TakesMoreParts_AndNoPartTwice()
    {
        var plan = SweepPlan.Parse("medium, growthforms,,msaa", Known, new List<string>());
        Assert.Equal(11, plan.Count);
        Assert.Equal("growthforms", plan[10].Name);
    }

    /// <summary>A preset does not have every part. The run goes on without it, and a group misses as a whole: measured without one
    /// of its parts, its number would be read as the group's.</summary>
    [Fact]
    public void APartNobodyKnows_IsReported_AndNeverFatal()
    {
        var skipped = new List<string>();
        var plan = SweepPlan.Parse("msaa,traced,crowns.traced,crowns", Known, skipped);
        Assert.Equal(new[] { "msaa", "crowns" }, plan.ConvertAll(e => e.Name));
        Assert.Equal(new[] { "traced", "crowns.traced" }, skipped);
        Assert.Empty(SweepPlan.Parse("nonsense", Known, skipped));
    }

    [Fact]
    public void EvenRounds_RunBackwards()
    {
        Assert.Equal(new[] { 0, 1, 2 }, SweepPlan.Order(3, 1));
        Assert.Equal(new[] { 2, 1, 0 }, SweepPlan.Order(3, 2));
        Assert.Equal(new[] { 0, 1, 2 }, SweepPlan.Order(3, 3));
        Assert.Empty(SweepPlan.Order(0, 2));
    }

    [Fact]
    public void ACost_IsTheMeanOfItsRounds_AgainstTheirOwnNeighbours()
    {
        var costs = SweepPlan.Costs(new[]
        {
            Read("msaa", 14.0f, 13.0f, 14.2f, main: 0.2f), // 1.1
            Read("crowns", 14.2f, 14.2f, 14.2f),
            Read("msaa", 15.0f, 13.7f, 15.0f, main: 0.4f), // 1.3: the whole frame got dearer, the part did not
        });

        Assert.Equal(new[] { "msaa", "crowns" }, costs.ConvertAll(c => c.Part));
        var msaa = costs[0];
        Assert.Equal(2, msaa.Rounds);
        Assert.Equal(1.2, msaa.GpuMs, 3);
        Assert.Equal(1.1, msaa.GpuMinMs, 3);
        Assert.Equal(1.3, msaa.GpuMaxMs, 3);
        Assert.Equal(0.3, msaa.MainMs, 3);
        Assert.False(msaa.WithinNoise);
        Assert.True(costs[1].WithinNoise);
    }

    [Theory]
    [InlineData(true, 0.14f, 0.14f)] // below what parts that do nothing already read
    [InlineData(true, -0.10f, -0.10f)]
    [InlineData(false, 0.16f, 0.16f)]
    [InlineData(true, 0.90f, -0.20f)] // the rounds do not agree on the sign
    [InlineData(false, -0.50f, -0.40f)] // a part whose absence is dearer is a finding, not noise
    public void SmallOrTornSavings_AreCalledNoise(bool noise, float first, float second)
    {
        var cost = Assert.Single(SweepPlan.Costs(new[] { Read("x", 14f, 14f - first, 14f), Read("x", 14f, 14f - second, 14f) }));
        Assert.Equal(noise, cost.WithinNoise);
    }

    /// <summary>A GPU time of 0 means that nothing was drawn or timed; as a number it would make the part cost the whole frame.</summary>
    [Fact]
    public void ARoundWithoutGpuTime_DoesNotCount()
    {
        var cost = Assert.Single(SweepPlan.Costs(new[] { Read("x", 14f, 0f, 14f), Read("x", 14f, 13f, 14f) }));
        Assert.Equal(1, cost.Rounds);
        Assert.Equal(1.0, cost.GpuMs, 3);
        var none = Assert.Single(SweepPlan.Costs(new[] { Read("x", 0f, 0f, 0f, main: 0.5f) }));
        Assert.Equal(0, none.Rounds);
        Assert.True(none.WithinNoise);
        Assert.Equal(0.5, none.MainMs, 3);
    }

    /// <summary>A reading by its GPU times; <paramref name="main"/> is what the main thread saves without the part.</summary>
    private static SweepPlan.Reading Read(string part, float before, float without, float after, float main = 0f)
        => new(part, (before, 10f), (without, 10f - main), (after, 10f));
}
