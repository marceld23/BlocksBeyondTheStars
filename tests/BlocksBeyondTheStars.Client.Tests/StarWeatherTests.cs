// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4725: storms, eruptions and arcs on a star, and how its ball takes over from the picture in the sky.</summary>
public sealed class StarWeatherTests
{
    [Fact]
    public void AStar_HasItsOwnStorms_TheSameForEveryPilot()
    {
        var one = new StarWeather("sys-7");
        var again = new StarWeather("sys-7");
        var other = new StarWeather("sys-8");
        Assert.Equal(one.StormCount, again.StormCount);
        Assert.Equal(one.StormNow(0, 1234.5), again.StormNow(0, 1234.5));
        Assert.Equal(one.ArcNow(2, 1234.5), again.ArcNow(2, 1234.5));
        Assert.NotEqual(one.StormAt(0).Latitude, other.StormAt(0).Latitude);
    }

    [Fact]
    public void EveryStar_HasBrightAndDarkStorms_OfFittingSize()
    {
        for (int star = 0; star < 300; star++)
        {
            var weather = new StarWeather("sys-" + star);
            var storms = Enumerable.Range(0, weather.StormCount).Select(weather.StormAt).ToList();
            Assert.InRange(storms.Count, 4, StarWeather.MaxStorms);
            Assert.True(storms[0].Strength > 0f && storms[1].Strength < 0f); // so the short surface with its three has both
            var round = storms.Take(3).Select(s => s.Longitude).Order().ToList(); // … and shows one from every side
            Assert.All(new[] { round[1] - round[0], round[2] - round[1], round[0] + (MathF.PI * 2f) - round[2] }, gap => Assert.InRange(gap, 0.3f, 3.5f));
            Assert.All(storms, s =>
            {
                Assert.InRange(s.Size, 0.25f, 0.47f);
                Assert.InRange(MathF.Abs(s.Strength), 0.7f, 1f);
                Assert.InRange(MathF.Abs(s.Latitude), 0.099f, 0.57f); // none on the axis, none so high that a pilot never has it before the eye
                Assert.InRange(MathF.Abs(s.Turn), 0.04f, 0.11f); // a turn takes one to two minutes
            });
        }
    }

    /// <summary>Nothing on a star may blink: an eruption takes seconds to swell, and one that ends is dark when the next begins.</summary>
    [Fact]
    public void EruptionsAndArcs_SwellAndSinkSlowly()
    {
        for (int star = 0; star < 20; star++)
        {
            var weather = new StarWeather("sys-" + star);
            for (int slot = 0; slot < StarWeather.ArcSites; slot++)
            {
                var arc = weather.ArcNow(slot, 0);
                var burst = weather.BurstNow(slot % StarWeather.BurstCount, 0);
                float most = 0f;
                for (double at = 0.1; at < 240; at += 0.1)
                {
                    var nextArc = weather.ArcNow(slot, at);
                    var nextBurst = weather.BurstNow(slot % StarWeather.BurstCount, at);
                    Assert.True(MathF.Abs(nextArc.Strength - arc.Strength) < 0.02f && MathF.Abs(nextBurst.Strength - burst.Strength) < 0.02f, $"a blink at {at:0.0}");
                    Assert.True(nextArc.At == arc.At || nextArc.Strength < 0.01f, "an arc jumped while it was to be seen");
                    Assert.True(nextBurst.At == burst.At || nextBurst.Strength < 0.01f, "an eruption jumped while it was to be seen");
                    (arc, burst) = (nextArc, nextBurst);
                    most = Math.Max(most, nextArc.Strength);
                }

                Assert.True(most > 0.95f);
            }
        }
    }

    /// <summary>The shader has room for a few of the arcs: the strongest are drawn, and one that loses its place has faded before.</summary>
    [Fact]
    public void TheStrongestArcs_AreDrawn_AndNoneIsCutOff()
    {
        var best = new int[2];
        var shown = new float[2];
        Assert.Equal(0, StarWeather.Strongest(new float[4], best, shown));
        Assert.Equal(1, StarWeather.Strongest(new[] { 0f, 0.4f, 0f }, best, shown));
        Assert.Equal((1, 0.4f), (best[0], shown[0]));
        Assert.Equal(2, StarWeather.Strongest(new[] { 0.2f, 0.9f, 0.1f, 0.8f }, best, shown));
        Assert.Equal((1, 3), (best[0], best[1]));
        Assert.Equal((0.9f, 0.8f), (shown[0], shown[1]));
        Assert.Equal(2, StarWeather.Strongest(new[] { 0.5f, 0.5f, 0.5f }, best, shown)); // equals: each number once
        Assert.Equal((0, 1), (best[0], best[1]));
        Assert.Equal((0f, 0f), (shown[0], shown[1]));
        Assert.Equal(0, StarWeather.Strongest(new[] { 0.5f }, [], [])); // reduced effects ask for none

        float before = 0.9f;
        for (float rival = 0f; rival <= 1f; rival += 0.01f)
        {
            int count = StarWeather.Strongest(new[] { 0.9f, 0.5f, rival }, best, shown);
            int at = Array.IndexOf(best, 1, 0, count);
            float now = at < 0 ? 0f : shown[at];
            Assert.True(MathF.Abs(now - (rival <= 0f ? 0.5f : before)) < 0.06f, $"an arc was cut off at {rival:0.00}");
            before = now;
        }
    }

    [Fact]
    public void TheGas_IsTakenUpAnew_WhileItIsNotSeen()
    {
        float first = 0f, second = 0f;
        for (double at = 0; at < 200; at += 0.05)
        {
            var (a, b, w) = StarWeather.Shear(at);
            Assert.InRange(w, 0f, 1f);
            Assert.InRange(MathF.Abs(a), 0f, StarWeather.ShearSeconds / 2f);
            Assert.True(a >= first || w < 0.01f, "the first layer jumped in sight");
            Assert.True(b >= second || w > 0.99f, "the second layer jumped in sight");
            (first, second) = (a, b);
        }
    }

    [Fact]
    public void AStorm_TravelsWithItsBand()
    {
        var weather = new StarWeather("sys-3");
        for (int i = 0; i < weather.StormCount; i++)
        {
            var (at, east, north, _, _) = weather.StormNow(i, 0);
            var (later, _, _, _, _) = weather.StormNow(i, 10);
            Assert.Equal(1f, at.Length(), 4);
            Assert.Equal(0f, Vector3.Dot(at, east), 4);
            Assert.Equal(0f, Vector3.Dot(north, east), 4);
            Assert.Equal(at.Y, later.Y, 4); // along the band
            float turned = MathF.Atan2(Vector3.Dot(later, east), MathF.Cos(MathF.Asin(at.Y)));
            Assert.Equal(StarWeather.TurnRate(at.Y) * 10f, turned, 2);
        }
    }

    /// <summary>The shader turns the gas between the storms by the same line.</summary>
    [Fact]
    public void TheShader_TurnsTheBandsAsTheStormsTravel()
    {
        string root = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders", "StarSurface.hlsl");
        string shader = File.ReadAllText(root);
        Assert.Contains("return 0.012 * (0.6 - 1.1 * s * s + 0.3 * sin(11.0 * s));", shader);
        Assert.Contains("#define BBTS_STAR_STORMS " + StarWeather.MaxStorms, shader);
        Assert.Contains("float4 _Sc_StarBurst[" + StarWeather.BurstCount + "]", shader);
        Assert.Contains("#define BBTS_STAR_ARCS " + StarWeather.ArcCount, File.ReadAllText(root.Replace("StarSurface.hlsl", "StarCorona.shader", StringComparison.Ordinal)));
        Assert.Equal(0.0072f, StarWeather.TurnRate(0f), 5);
    }

    [Theory]
    [InlineData(StarPlace.MaxBall)]
    [InlineData(30f)]
    [InlineData(StarPlace.MinBall)]
    public void TheBall_ComesInWhereItIsAsBigAsThePicture_AndGrowsFromThere(float ball)
    {
        float before = 0f, shown = 0f;
        for (float distance = 3000f; distance > ball * 1.02f; distance *= 0.99f)
        {
            var sight = new StarSight(distance, ball);
            float seen = sight.Outline / sight.Plane * StarSight.PictureDistance;
            Assert.True(seen > before, "the star shrank on the way to it");
            Assert.True(sight.Shown <= 0f || seen >= StarSight.PictureDisc, "the ball showed while it was smaller than the picture");
            Assert.True(sight.Shown - shown < 0.05f, "it popped in");
            Assert.True(sight.Shown < 1f || distance < 2000f, "the ball has to stay in front of the far plane");
            Assert.True(sight.Shown is > 0f and < 1f ? sight.Gas < 0.01f : true, "at the change it must look like the picture");
            Assert.InRange(sight.GlowEdge(327f, 0.6f) * sight.Outline / sight.Plane, 0f, 5.8f); // 80 degrees: never the whole view
            (before, shown) = (seen, sight.Shown);
        }

        Assert.Equal(1f, shown);
        Assert.True(new StarSight(ball, ball).Inside);
        Assert.Equal(0f, new StarSight(500f, 0f).Shown);
        Assert.False(new StarSight(500f, 0f).Inside);
    }

    [Fact]
    public void AnArc_StandsOnTheEdge_AndPointsOutward()
    {
        var sight = new StarSight(100f, 48f);
        float sine = sight.Sine;
        var foot = new Vector3(MathF.Sqrt(1f - (sine * sine)), 0f, -sine); // on the outline, to the right; the star lies ahead (+z)
        var arc = sight.ArcOnOutline(foot, Vector3.UnitY, 0.25f, 0.2f, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY);
        Assert.Equal(1f, arc.Seen, 3);
        Assert.Equal(1f, arc.Foot.X, 3);
        Assert.Equal(0f, arc.Foot.Y, 3);
        Assert.InRange(1f / arc.ToHeight.X, 0.2f, 0.4f); // its top is that far outside the edge
        Assert.InRange(MathF.Abs(1f / arc.ToWidth.Y), 0.15f, 0.3f);
        Assert.Equal(0f, sight.ArcOnOutline(-Vector3.UnitZ, Vector3.UnitY, 0.25f, 0.2f, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY).Seen); // in the middle of the disc
        Assert.Equal(0f, sight.ArcOnOutline(foot, Vector3.UnitZ, 0.25f, 0.2f, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY).Seen, 2); // end-on
    }
}
