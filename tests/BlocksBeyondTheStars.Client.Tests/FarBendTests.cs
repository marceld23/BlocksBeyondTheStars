// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.FarTerrain;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4792: how the land far away sinks behind the horizon, and when a near chunk hides it.</summary>
[Trait("Suite", "ClientCore")]
public sealed class FarBendTests
{
    [Fact]
    public void NearChunk_InTheAir_NeedsTheGround()
    {
        const int surface = 70;
        Assert.True(FarBend.NearChunkCovers(true, 64, surface));   // the chunk that holds the surface
        Assert.True(FarBend.NearChunkCovers(true, 80, surface));   // and one above it
        Assert.False(FarBend.NearChunkCovers(true, 176, surface)); // beside a high ship there is only air
        Assert.True(FarBend.NearChunkCovers(false, 176, surface)); // on foot every loaded chunk counts
    }

    [Fact]
    public void OnFoot_NothingBends()
    {
        var flat = FarBend.For(height: 2f, drawEdge: 256f, readyRadius: 1024f, strength: FarBend.Strength(2f));
        Assert.Equal((0f, 0f, 0f), (flat.Curve, flat.DipSine, flat.DipSlope));
        Assert.Equal(1024f, flat.Horizon);
        Assert.Equal(0f, FarBend.Drop(flat, 1000f));
    }

    /// <summary>The visible edge is the horizon and never the end of the finished land, but where the steepest slope allows no more.</summary>
    [Theory]
    [InlineData(60f)]
    [InlineData(150f)]
    [InlineData(250f)]
    public void TheHorizon_LiesInsideTheFinishedLand(float height)
    {
        for (float ready = 512f; ready <= 2048f; ready += 64f)
        {
            var s = FarBend.For(height, 256f, ready, 1f);
            Assert.InRange(s.DipSlope, 0f, FarBend.MaxDipSlope + 1e-4f);
            bool steepest = Math.Abs((2f * s.Curve * (ready - s.Start)) - FarBend.MaxDipSlope) < 1e-3f;
            Assert.True(steepest || s.Horizon <= 0.91f * ready, $"height {height}, ready {ready}: horizon {s.Horizon}");

            // The line of sight that touches the land there clears every other place of it: what lies behind is hidden.
            for (float d = s.Start; d <= ready; d += 16f)
            {
                Assert.True(-FarBend.Drop(s, d) <= height - (d * s.DipSlope) + 0.6f, $"height {height}, ready {ready}: {d} stands over the horizon");
            }
        }
    }

    [Theory]
    [InlineData(150f, 256f, 1024f, 1.91e-4f, 14.3f)]
    [InlineData(250f, 256f, 1024f, 3.19e-4f, 23.0f)]
    [InlineData(120f, 256f, 512f, 7.54e-4f, 19.1f)] // the browser
    public void TheNumbers_AreTheOnesWorkedOut(float height, float drawEdge, float ready, float curve, float dipDegrees)
    {
        var s = FarBend.For(height, drawEdge, ready, 1f);
        Assert.Equal(curve, s.Curve, 2e-6f);
        Assert.Equal(dipDegrees, Math.Asin(s.DipSine) * 180.0 / Math.PI, 0.1);
        Assert.Equal(s.DipSlope, Math.Tan(Math.Asin(s.DipSine)), 1e-4);
    }

    /// <summary>The streamed chunks are flat, so the land behind them must begin at their height.</summary>
    [Fact]
    public void NoStep_WhereTheChunksEnd()
    {
        for (float ready = 0f; ready <= 2048f; ready += 32f)
        {
            for (float height = 5f; height <= 250f; height += 5f)
            {
                Assert.InRange(FarBend.Drop(FarBend.For(height, 256f, ready, 1f), 256f), 0f, 0.999f);
            }
        }
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(-20f, 1f)]
    [InlineData(200f, 0f)]
    [InlineData(float.NaN, 1f)]
    public void WithoutHeightOrStrength_TheLandIsFlat(float height, float strength)
    {
        var s = FarBend.For(height, 256f, 1024f, strength);
        Assert.Equal((0f, 0f, 0f, 1024f), (s.Curve, s.DipSine, s.DipSlope, s.Horizon));
        Assert.Equal(0f, FarBend.Drop(s, 1e6f));
    }

    [Fact]
    public void TheDrop_NeverPasses_MaxDrop()
    {
        foreach (float height in new[] { 1f, 250f, 5000f, 1e9f })
        {
            var s = FarBend.For(height, 256f, 512f, 1f);
            Assert.InRange(s.DipSine, 0f, 0.45f);
            Assert.InRange(s.Horizon, 0f, 512f);
            Assert.InRange(FarBend.Drop(s, 1e5f), 0f, FarBend.MaxDrop);
        }
    }

    [Fact]
    public void TheBend_GrowsWithTheHeight_WithoutAJump()
    {
        Assert.Equal(0f, FarBend.Strength(FarBend.FadeFrom));
        Assert.Equal(1f, FarBend.Strength(FarBend.FadeTo));
        float before = 0f;
        for (float height = 0f; height <= 250f; height += 1f)
        {
            float dip = FarBend.For(height, 256f, 1024f, FarBend.Strength(height)).DipSlope;
            Assert.InRange(dip - before, -1e-5f, 0.02f);
            before = dip;
        }
    }

    /// <summary>The shaders bend the land and the CPU places smoke, marks and ships on it: one rule, written twice. The formula lines of
    /// the include are quoted here and worked out as they stand.</summary>
    [Fact]
    public void TheShader_HasTheSameRule()
    {
        string hlsl = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders", "FarBend.hlsl"));
        Assert.Contains("float beyond = max(0.0, distance(xz, _WorldSpaceCameraPos.xz) - _Sc_FarBend.x);", hlsl);
        Assert.Contains("return min(_Sc_FarBend.y * beyond * beyond, _Sc_FarBend.w);", hlsl);
        Assert.Contains("float3 low = float3(d.x, (d.y + _Sc_FarBend.z) / (1.0 + _Sc_FarBend.z), d.z);", hlsl);
        Assert.Contains("return _Sc_FarBend.z > 0.0 ? normalize(low) : d;", hlsl);

        string view = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "FarSightView.cs"));
        Assert.Contains("new Vector4(Bend.Start, Bend.Curve, Bend.DipSine, FarBend.MaxDrop)", view);

        foreach (float height in new[] { 40f, 120f, 250f })
        {
            foreach (float ready in new[] { 96f, 512f, 1024f, 2048f })
            {
                var s = FarBend.For(height, 256f, ready, FarBend.Strength(height));
                var bend = new System.Numerics.Vector4(s.Start, s.Curve, s.DipSine, FarBend.MaxDrop);
                for (float distance = 0f; distance <= 4096f; distance += 64f)
                {
                    float beyond = Math.Max(0f, distance - bend.X);
                    Assert.Equal(Math.Min(bend.Y * beyond * beyond, bend.W), FarBend.Drop(s, distance), 1e-4f);
                }

                // What lies on the sunken horizon shows the foot of the sky, and the point overhead stays overhead.
                Assert.Equal(0f, (-s.DipSine + bend.Z) / (1f + bend.Z), 1e-4f);
                Assert.Equal(1f, (1f + bend.Z) / (1f + bend.Z), 1e-4f);
            }
        }
    }
}
