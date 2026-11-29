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
/// The firework's look (#4105): the server's seed decides the pattern, the colours and every star, so all clients draw the
/// same burst; the colours are always vivid picks from the palette; the star count follows the preset's density.
/// </summary>
public sealed class FireworkShowTests
{
    [Fact]
    public void TheSameSeed_GivesTheSameShow_StarForStar()
    {
        var a = FireworkShow.For(123456789);
        var b = FireworkShow.For(123456789);
        Assert.Equal(a.Pattern, b.Pattern);
        Assert.Equal(a.Colours, b.Colours);
        int n = a.StarsAt(1f);
        for (int i = 0; i < n; i++)
        {
            Assert.Equal(a.StarDirection(i, n), b.StarDirection(i, n));
            Assert.Equal(a.StarColour(i, n), b.StarColour(i, n));
            Assert.Equal(a.StarSpeed(i, n), b.StarSpeed(i, n));
        }
    }

    [Fact]
    public void OverManySeeds_EveryPatternShows_AndTheShowsDiffer()
    {
        var patterns = new HashSet<FireworkPattern>();
        var looks = new HashSet<string>();
        for (int seed = 1; seed <= 600; seed++)
        {
            var show = FireworkShow.For(seed);
            patterns.Add(show.Pattern);
            looks.Add(show.Pattern + ":" + string.Join(",", show.Colours.Select(c => $"{c.R:0.00}/{c.G:0.00}/{c.B:0.00}")));
        }

        Assert.Equal(Enum.GetValues(typeof(FireworkPattern)).Length, patterns.Count);
        Assert.True(looks.Count > 60, $"only {looks.Count} different looks in 600 seeds");
    }

    [Fact]
    public void TheColours_AreOneToThreeDistinctVividPicks_TheWillowBurnsGold()
    {
        for (int seed = 1; seed <= 400; seed++)
        {
            var show = FireworkShow.For(seed * 7919);
            Assert.InRange(show.Colours.Count, 1, 3);
            Assert.Equal(show.Colours.Count, show.Colours.Distinct().Count());
            foreach (var c in show.Colours)
            {
                bool known = FireworkShow.Palette.Contains(c) || c == FireworkShow.Gold;
                Assert.True(known, $"seed {seed}: a colour off the palette");
                Assert.True(Math.Max(c.R, Math.Max(c.G, c.B)) >= 0.9f, $"seed {seed}: a dull colour");
            }

            if (show.Pattern == FireworkPattern.Willow)
            {
                Assert.Equal(FireworkShow.Gold, show.Colours[0]);
            }

            if (show.Pattern == FireworkPattern.TwoTone)
            {
                int n = show.StarsAt(1f);
                Assert.NotEqual(show.StarColour(0, n), show.StarColour(n - 1, n)); // inner and outer shell differ
                Assert.True(show.StarSpeed(0, n) < show.StarSpeed(n - 1, n));
            }
        }
    }

    [Fact]
    public void EveryStar_FliesOffOnAUnitDirection_ASphereReachesAllAround()
    {
        for (int seed = 1; seed <= 60; seed++)
        {
            var show = FireworkShow.For(seed);
            int n = show.StarsAt(1f);
            float minY = 1f, maxY = -1f;
            for (int i = 0; i < n; i++)
            {
                var d = show.StarDirection(i, n);
                float len = MathF.Sqrt((d.X * d.X) + (d.Y * d.Y) + (d.Z * d.Z));
                Assert.InRange(len, 0.999f, 1.001f);
                minY = Math.Min(minY, d.Y);
                maxY = Math.Max(maxY, d.Y);
            }

            if (show.Pattern != FireworkPattern.Ring)
            {
                Assert.True(minY < -0.8f && maxY > 0.8f, $"seed {seed}: the sphere does not reach round");
            }
        }
    }

    [Fact]
    public void TheStarCount_FollowsTheDensity_AndNeverDropsBelowTheFloor()
    {
        var show = FireworkShow.For(42);
        int high = show.StarsAt(1f), potato = show.StarsAt(0.35f), reduced = show.StarsAt(0.35f * 0.5f);
        Assert.InRange(high, 90, 200);
        Assert.True(potato < high);
        Assert.True(reduced <= potato);
        Assert.True(show.StarsAt(0f) >= FireworkShow.MinStars);
    }

    [Fact]
    public void TheBoom_CarriesFar_TheWhistleFarther_ThanAnEverydayClip()
    {
        Assert.Equal(AudioRange.Huge, AudioMixRules.RangeFor("firework_burst"));
        Assert.Equal(AudioRange.Huge, AudioMixRules.RangeFor("firework_crackle"));
        Assert.Equal(AudioRange.Large, AudioMixRules.RangeFor("flare_launch"));
    }
}
