// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The order of the friendly robot's own lines (#4854, <see cref="RobotStoryLines"/>): its story first and once, the line
/// about the player's original only for a player who knows what they are, and then a shuffle without repeats.
/// </summary>
public sealed class RobotStoryLinesTests
{
    private static readonly string[] Players = { "Ada", "Ben", "Justus", string.Empty };

    /// <summary>One talk as the server does it: the pick, then the pool's own count.</summary>
    private static int Talk(string player, Dictionary<string, int> counters, bool asked, bool knows)
    {
        int line = RobotStoryLines.Take(player, counters, asked, knows);
        string count = asked ? RobotDialogs.TellsCounter : RobotChatter.LinesHeardCounter;
        counters[count] = counters.GetValueOrDefault(count) + 1;
        return line;
    }

    private static List<int> Talks(string player, Dictionary<string, int> counters, bool asked, bool knows, int count)
        => Enumerable.Range(0, count).Select(_ => Talk(player, counters, asked, knows)).ToList();

    private static List<int> Pool(bool asked, bool knows)
        => (asked ? RobotDialogs.TellLines : Enumerable.Range(1, RobotChatter.LineCount)).Where(n => knows || n != RobotStoryLines.ImprintLine).ToList();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItsStoryComesFirst_AlsoForAPlayerWhoHeardOtherLinesBefore(bool asked)
    {
        foreach (string player in Players)
        {
            Assert.Equal(new[] { 15, 17, 18 }, Talks(player, new(), asked, knows: true, 3));

            var old = new Dictionary<string, int> { [RobotChatter.LinesHeardCounter] = 41, [RobotDialogs.TellsCounter] = 23, [RobotChatter.ExchangesHeardCounter] = 9 };
            Assert.Equal(new[] { 15, 17, 18 }, Talks(player, old, asked, knows: true, 3));
        }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void EveryRound_HoldsEachLineOnce_AndNeverTheSameTwiceInARow(bool asked, bool knows)
    {
        var pool = Pool(asked, knows);
        foreach (string player in Players)
        {
            var counters = new Dictionary<string, int>();
            int previous = 0;
            for (int round = 0; round < 6; round++)
            {
                var lines = Talks(player, counters, asked, knows, pool.Count);
                Assert.Equal(pool, lines.Order());
                Assert.All(lines.Prepend(previous).Zip(lines), pair => Assert.NotEqual(pair.First, pair.Second));
                previous = lines[^1];
            }
        }
    }

    [Fact]
    public void TheOrder_DiffersFromPlayerToPlayer()
        => Assert.NotEqual(Talks("Ada", new(), asked: false, knows: true, 18), Talks("Ben", new(), asked: false, knows: true, 18));

    /// <summary>However many lines were told before the reveal: the held line is the next one, and the round goes on without
    /// telling anything twice.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheHeldLine_IsTheNextOne_AsSoonAsThePlayerKnows(bool asked)
    {
        var pool = Pool(asked, knows: true);
        for (int before = 0; before < pool.Count; before++)
        {
            var counters = new Dictionary<string, int>();
            var lines = Talks("Ada", counters, asked, knows: false, before);
            Assert.DoesNotContain(RobotStoryLines.ImprintLine, lines);

            lines.AddRange(Talks("Ada", counters, asked, knows: true, pool.Count - before));
            Assert.Equal(pool, lines.Order());
            Assert.Equal(System.Math.Max(before, 2), lines.IndexOf(RobotStoryLines.ImprintLine));
        }
    }

    [Fact]
    public void ALineOfItsStory_CountsForBothWaysToHearIt()
    {
        var counters = new Dictionary<string, int>();
        Assert.Equal(15, Talk("Ada", counters, asked: true, knows: true));
        Assert.Equal(17, Talk("Ada", counters, asked: false, knows: true));
        Assert.Equal(18, Talk("Ada", counters, asked: true, knows: true));

        foreach (bool asked in new[] { true, false })
        {
            var rest = Talks("Ada", counters, asked, knows: true, Pool(asked, knows: true).Count - RobotStoryLines.Opening.Count);
            Assert.Empty(rest.Intersect(RobotStoryLines.Opening));
            Assert.Equal(rest.Count, rest.Distinct().Count());
        }
    }

    /// <summary>The round of one way holds only one line more, and the robot has just said that very line the other way.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheLastLineOfARound_IsNotSaidAgain_RightAfterItCameTheOtherWay(bool asked)
    {
        foreach (string player in Players)
        {
            var counters = new Dictionary<string, int>();
            var pool = Pool(asked, knows: true);
            int left = Assert.Single(pool.Except(Talks(player, counters, asked, knows: true, pool.Count - 1)));
            int told = 0;
            for (int i = 0; i < 60 && told != left; i++)
            {
                told = Talk(player, counters, !asked, knows: true);
            }

            if (told != left)
            {
                continue; // a question the robot asks by itself is no line of "Tell me something!"
            }

            Assert.NotEqual(left, Talk(player, counters, asked, knows: true));
        }
    }

    /// <summary>However the two ways to hear it mix, no line comes twice in a row.</summary>
    [Fact]
    public void BothWaysMixed_NeverTheSameTwiceInARow()
    {
        foreach (string player in Players)
        {
            var counters = new Dictionary<string, int>();
            var lines = Enumerable.Range(0, 600).Select(i => Talk(player, counters, asked: i % 5 is 0 or 3, knows: true)).ToList();
            Assert.All(lines.Zip(lines.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        }
    }

    /// <summary>A line heard once and then locked again (a Creative player back in Survival) is left out of the shuffle.</summary>
    [Fact]
    public void AfterCreative_TheLineIsHeldBackAgain()
    {
        var counters = new Dictionary<string, int>();
        Talks("Ada", counters, asked: false, knows: true, 3);
        Assert.DoesNotContain(RobotStoryLines.ImprintLine, Talks("Ada", counters, asked: false, knows: false, 100));
    }

    [Fact]
    public void TheMemory_HasABitForEveryLine()
    {
        Assert.InRange(RobotChatter.LineCount, RobotStoryLines.ImprintLine, 30);
        Assert.All(RobotStoryLines.Opening, n => Assert.Contains(n, RobotDialogs.TellLines));
    }
}
