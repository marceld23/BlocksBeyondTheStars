// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4229 — the pure price rules of the credit market (<see cref="MarketMath"/>): the stock factor's curve, bulk pricing
/// step by step, the round trip that never pays, recovery over in-game days, the day rate's band and stability, and the
/// purse cutting a sale short.
/// </summary>
public sealed class MarketMathTests
{
    private static readonly MarketRules Rules = new();

    [Theory]
    [InlineData(48, 48, 1.0)]    // normal
    [InlineData(96, 48, 0.6)]    // twice normal: a full store
    [InlineData(200, 48, 0.6)]   // capped beyond
    [InlineData(72, 48, 0.8)]    // halfway to full
    [InlineData(24, 48, 1.3)]    // half normal: a low store
    [InlineData(0, 48, 1.3)]     // capped beyond
    [InlineData(36, 48, 1.15)]   // halfway to low
    public void StockFactor_FollowsItsCurve(double level, double normal, double expected)
        => Assert.Equal(expected, MarketMath.StockFactor(level, normal, Rules.StockFactorFull, Rules.StockFactorLow), 9);

    [Fact]
    public void StockFactor_WithoutANormalLevel_HasNoEffect()
        => Assert.Equal(1.0, MarketMath.StockFactor(5, 0, Rules.StockFactorFull, Rules.StockFactorLow));

    [Fact]
    public void SellingALot_PaysLessPerPieceTowardsTheEnd()
    {
        // Iron ore at a miner: value 10, the specialist share 0.7, a normal stock of 48.
        double unit = 10 * 0.7;
        int first = MarketMath.SellPayout(unit, 48, 48, 1, Rules);
        int all = MarketMath.SellPayout(unit, 48, 48, 32, Rules);
        int lastEight = all - MarketMath.SellPayout(unit, 48, 48, 24, Rules);
        int firstEight = MarketMath.SellPayout(unit, 48, 48, 8, Rules);

        Assert.Equal(6, first); // 6.97 rounded down
        Assert.True(all < 32 * unit, "a bulk sale must pay less than 32 single prices at a normal stock");
        Assert.True(lastEight < firstEight, $"the last eight ({lastEight}) must pay less than the first eight ({firstEight})");
    }

    [Fact]
    public void BuyingALot_GetsDearerTowardsTheEnd()
    {
        int firstEight = MarketMath.BuyPrice(10, 48, 48, 8, 0, Rules);
        int nextEight = MarketMath.BuyPrice(10, 40, 48, 8, 0, Rules);

        Assert.True(nextEight > firstEight, $"{nextEight} must be above {firstEight}");
        Assert.InRange(firstEight + nextEight - MarketMath.BuyPrice(10, 48, 48, 16, 0, Rules), -1, 1); // steps add up (rounding aside)
    }

    [Fact]
    public void BuyPrice_IsNeverBelowOneCredit_AndNothingCostsNothing()
    {
        Assert.Equal(1, MarketMath.BuyPrice(0.2, 100, 10, 1, 0.25, Rules));
        Assert.Equal(0, MarketMath.BuyPrice(10, 48, 48, 0, 0, Rules));
        Assert.Equal(0, MarketMath.SellPayout(10, 48, 48, 0, Rules));
    }

    /// <summary>The rule the whole economy leans on: whatever the stock, the amount and the discount — buying and selling
    /// straight back never leaves the player with more credits, as long as the vendor pays at most 70 % of what it
    /// charges and the discount is at most 25 %.</summary>
    [Fact]
    public void BuyingAndSellingStraightBack_NeverPays()
    {
        foreach (double value in new[] { 0.6, 2.5, 5, 10, 45, 170, 470, 2550 })
        {
            foreach (double normal in new[] { 4.0, 11, 48, 256 })
            {
                foreach (double startRatio in new[] { 0.1, 0.5, 0.8, 1.0, 1.4, 2.0, 3.0 })
                {
                    foreach (int units in new[] { 1, 2, 3, 8, 32 })
                    {
                        foreach (double discount in new[] { 0.0, 0.1, 0.25 })
                        {
                            double level = Math.Round(normal * startRatio);
                            if (units > level)
                            {
                                continue; // cannot buy more than there is
                            }

                            int paid = MarketMath.BuyPrice(value, level, normal, units, discount, Rules);
                            int got = MarketMath.SellPayout(value * Rules.SpecialistShare, level - units, normal, units, Rules);
                            Assert.True(got <= paid, $"value {value}, normal {normal}, level {level}, {units} units, discount {discount}: paid {paid}, got back {got}");
                        }
                    }
                }
            }
        }
    }

    /// <summary>The other direction: selling into a stock and buying the same pieces back costs at least what was paid
    /// out — a vendor cannot be used to launder a discount either.</summary>
    [Fact]
    public void SellingAndBuyingStraightBack_NeverPays()
    {
        foreach (double value in new[] { 2.5, 10, 45, 470 })
        {
            foreach (int units in new[] { 1, 4, 16 })
            {
                int got = MarketMath.SellPayout(value * Rules.SpecialistShare, 48, 48, units, Rules);
                int paid = MarketMath.BuyPrice(value, 48 + units, 48, units, 0.25, Rules);
                Assert.True(paid >= got, $"value {value}, {units} units: got {got}, bought back for {paid}");
            }
        }
    }

    [Fact]
    public void TheStepBetweenTwoLevels_HasOnePriceForBothDirections()
    {
        // Selling one unit at level 50 crosses the step 50→51; buying one at level 51 crosses the same step back.
        double sold = MarketMath.SellRaw(10, 50, 48, 1, Rules);
        double bought = MarketMath.BuyRaw(10, 51, 48, 1, Rules);
        Assert.Equal(sold, bought, 9);
    }

    [Theory]
    [InlineData(96, 48, 1, 84)]      // one day closes a quarter of the gap of 48
    [InlineData(96, 48, 2, 75)]
    [InlineData(0, 400, 1, 100)]     // an empty purse of 400 is at 100 after one day
    [InlineData(48, 48, 5, 48)]      // nothing to recover
    [InlineData(96, 48, 0, 96)]      // no time passed
    public void Recover_ClosesAQuarterOfTheGapPerDay(double level, double normal, double days, double expected)
        => Assert.Equal(expected, MarketMath.Recover(level, normal, days, Rules.RecoveryPerDay), 6);

    [Fact]
    public void Recover_AfterSixDays_LeavesLessThanAFifthOfAGlut()
    {
        double left = (MarketMath.Recover(96, 48, 6, Rules.RecoveryPerDay) - 48) / 48;
        Assert.InRange(left, 0.17, 0.18); // 0.75^6
    }

    [Fact]
    public void DayRate_StaysInsideItsBand_IsStable_AndMovesSlowly()
    {
        var seen = new List<double>();
        for (long day = -40; day < 400; day++)
        {
            double rate = MarketMath.DayRate(4711, "village:3|miners", "iron_ore", day, Rules.DayRateSwing, Rules.DayRateKnotDays);
            Assert.InRange(rate, 1 - Rules.DayRateSwing, 1 + Rules.DayRateSwing);
            Assert.Equal(rate, MarketMath.DayRate(4711, "village:3|miners", "iron_ore", day, Rules.DayRateSwing, Rules.DayRateKnotDays));
            seen.Add(rate);
        }

        // Between two days the rate moves by at most the whole band divided by the days between two targets.
        double biggestStep = seen.Zip(seen.Skip(1), (a, b) => Math.Abs(a - b)).Max();
        Assert.True(biggestStep <= 2 * Rules.DayRateSwing / Rules.DayRateKnotDays + 1e-9, $"step {biggestStep}");
        Assert.True(seen.Max() - seen.Min() > Rules.DayRateSwing, "over 400 days the rate must really wander");
    }

    [Fact]
    public void DayRate_DiffersByPlaceGoodAndSeed_AndIsEvenWithoutASwing()
    {
        double baseRate = MarketMath.DayRate(1, "a", "iron_ore", 10, 0.15, 4);
        Assert.NotEqual(baseRate, MarketMath.DayRate(1, "b", "iron_ore", 10, 0.15, 4));
        Assert.NotEqual(baseRate, MarketMath.DayRate(1, "a", "copper_ore", 10, 0.15, 4));
        Assert.NotEqual(baseRate, MarketMath.DayRate(2, "a", "iron_ore", 10, 0.15, 4));
        Assert.Equal(1.0, MarketMath.DayRate(1, "a", "iron_ore", 10, 0, 4));
    }

    /// <summary>Between two targets the rate moves in a straight line: the day halfway lies halfway.</summary>
    [Fact]
    public void DayRate_MovesInAStraightLineBetweenItsTargets()
    {
        double a = MarketMath.DayRate(4711, "village:3|miners", "iron_ore", 8, 0.15, 4);
        double b = MarketMath.DayRate(4711, "village:3|miners", "iron_ore", 12, 0.15, 4);
        double between = MarketMath.DayRate(4711, "village:3|miners", "iron_ore", 10, 0.15, 4);
        Assert.Equal((a + b) / 2, between, 9); // halfway between two targets
    }

    [Fact]
    public void Pick_IsStable_InsideTheChoice_AndEmptyForNoChoice()
    {
        Assert.Equal(-1, MarketMath.Pick(1, "a", "sought", 3, 0));
        var picks = new HashSet<int>();
        for (long day = 0; day < 200; day++)
        {
            int pick = MarketMath.Pick(1, "a", "sought", day, 7);
            Assert.InRange(pick, 0, 6);
            Assert.Equal(pick, MarketMath.Pick(1, "a", "sought", day, 7));
            picks.Add(pick);
        }

        Assert.Equal(7, picks.Count); // every choice comes up over time
    }

    [Fact]
    public void UnitsPayable_CutsASaleAtThePurse()
    {
        double unit = 7; // 10 Cr at the specialist share
        int all = MarketMath.SellPayout(unit, 48, 48, 32, Rules);

        Assert.Equal(32, MarketMath.UnitsPayable(all, unit, 48, 48, 32, Rules));
        Assert.Equal(0, MarketMath.UnitsPayable(0, unit, 48, 48, 32, Rules));

        int part = MarketMath.UnitsPayable(50, unit, 48, 48, 32, Rules);
        Assert.InRange(part, 1, 31);
        Assert.True(MarketMath.SellPayout(unit, 48, 48, part, Rules) <= 50);
        Assert.True(MarketMath.SellPayout(unit, 48, 48, part + 1, Rules) > 50);
    }

    [Theory]
    [InlineData(1.0, 0)]
    [InlineData(1.07, 0)]
    [InlineData(1.08, 1)]
    [InlineData(1.3, 1)]
    [InlineData(0.93, 0)]
    [InlineData(0.92, -1)]
    [InlineData(0.6, -1)]
    public void Trend_MarksWhatIsClearlyAboveOrBelowNormal(double factor, int expected)
        => Assert.Equal(expected, MarketMath.Trend(factor));
}
