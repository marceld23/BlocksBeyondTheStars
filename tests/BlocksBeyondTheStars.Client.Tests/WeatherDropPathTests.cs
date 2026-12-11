// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4350 (Lyxette, 2026-12-11: "the meteor shower falls through the ceiling"): a meteor streak moves more than two blocks per
/// frame, and only the point it ended at was checked — a roof one block thick sits between two frames.
/// </summary>
public sealed class WeatherDropPathTests
{
    /// <summary>A roof one block thick at y = 10 over an open room with its floor at y = 4.</summary>
    private static bool Room(int x, int y, int z) => y == 10 || y <= 4;

    [Fact]
    public void AFastStreak_StopsAtAThinCeiling()
    {
        Assert.False(Room(0, 12, 0));
        Assert.False(Room(0, 9, 0)); // both ends are free: the old check let it through
        Assert.True(WeatherDropPath.Blocked(Room, 0.5f, 12.2f, 0.5f, 0.6f, 9.1f, 0.7f, out float way));
        Assert.InRange(12.2f - (way * 3.1f), 10.99f, 11.01f); // on top of the roof
    }

    [Theory]
    [InlineData(0.6f)]  // rain at 60 frames a second
    [InlineData(2.4f)]  // a meteor streak at 60
    [InlineData(4.8f)]  // … at 30
    [InlineData(14f)]   // … in a very slow frame
    public void NoDrop_EverReachesTheRoom_AtAnyFrameRate(float perFrame)
    {
        for (float start = 11.05f; start < 11f + perFrame; start += 0.37f)
        {
            float y = start, x = 0.5f;
            for (int frame = 0; frame < 60; frame++)
            {
                if (WeatherDropPath.Blocked(Room, x, y, 0.5f, x + (perFrame * 0.25f), y - perFrame, 0.5f, out float way))
                {
                    y -= perFrame * way;
                    break;
                }

                y -= perFrame;
                x += perFrame * 0.25f;
            }

            Assert.InRange(y, 10.99f, 11.01f);
        }
    }

    [Fact]
    public void ASlantedStreak_StopsAtTheWallItCrosses()
    {
        static bool Wall(int x, int y, int z) => x == 3;
        Assert.True(WeatherDropPath.Blocked(Wall, 1.5f, 8f, 0.5f, 5.5f, 6f, 0.5f, out float way));
        Assert.Equal(0.375f, way, 3);
    }

    [Fact]
    public void ARisingMote_StopsUnderTheRoof()
    {
        Assert.True(WeatherDropPath.Blocked(Room, 0.5f, 9.5f, 0.5f, 0.5f, 11.5f, 0.5f, out float way));
        Assert.Equal(0.25f, way, 3);
    }

    [Fact]
    public void AClearWay_IsClear_AndABlockPlacedOnTheDropStopsIt()
    {
        Assert.False(WeatherDropPath.Blocked(Room, 0.5f, 8.5f, 0.5f, 0.5f, 6.5f, 0.5f, out float way));
        Assert.Equal(1f, way);
        Assert.True(WeatherDropPath.Blocked(Room, 0.5f, 10.5f, 0.5f, 0.5f, 10.4f, 0.5f, out way));
        Assert.Equal(0f, way);
    }

    [Fact]
    public void TheDrops_UseThePathCheck()
    {
        string source = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "WeatherFx3D.cs"));
        Assert.Contains("bool hit = !gone && Blocked(_pos[i], p, out way);", source);
        Assert.Contains("WeatherDropPath.Blocked(_stopsDrops,", source);
        Assert.DoesNotContain("InsideBlock(", source);
    }
}
