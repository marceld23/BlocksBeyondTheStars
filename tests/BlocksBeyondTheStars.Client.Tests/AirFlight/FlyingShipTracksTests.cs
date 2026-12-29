// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4794: ten lists a second become a smooth flight, also over the seam of the world.</summary>
public sealed class FlyingShipTracksTests
{
    private const int World = 6000;

    private static FlyingShips List(params NetFlyingShip[] ships) => new() { Ships = ships };

    private static NetFlyingShip At(double x, double z, string id = "pilot", float pitch = 0f, float roll = 0f)
        => new()
        {
            PlayerId = id,
            X = (float)WorldConstants.WrapX(x, World),
            Y = 120f,
            Z = (float)WorldConstants.WrapZ(z, World),
            Yaw = 90f,
            Pitch = pitch,
            Roll = roll,
            Speed = 100f,
        };

    private static float Way(float from, float to)
    {
        float way = (to - from) % World;
        return way > World / 2f ? way - World : way < -World / 2f ? way + World : way;
    }

    /// <summary>A hundred blocks a second, ten lists a second, sixty pictures a second: no picture stands still, none jumps.</summary>
    [Theory]
    [InlineData(1000.0, 1000.0, 1.0, 0.0)]
    [InlineData(2900.0, 0.0, 1.0, 0.0)]  // over the seam in X
    [InlineData(5900.0, 0.0, 1.0, 0.0)]
    [InlineData(0.0, 2900.0, 0.0, 1.0)]  // over the seam in Z
    [InlineData(0.0, -5900.0, 0.0, -1.0)]
    public void AFastShip_GlidesOnEvenly(double x0, double z0, double dx, double dz)
    {
        var tracks = new FlyingShipTracks();
        double nextList = 0;
        AirPose? last = null;
        for (int frame = 0; frame < 240; frame++)
        {
            double now = frame / 60.0;
            if (now >= nextList)
            {
                tracks.Take(List(At(x0 + (dx * 100 * now), z0 + (dz * 100 * now))), now);
                nextList += 0.1;
            }

            Assert.True(tracks.Sample("pilot", now, World, out var pose));
            if (now > 0.5 && last is { } before)
            {
                float along = (Way(before.X, pose.X) * (float)dx) + (Way(before.Z, pose.Z) * (float)dz);
                Assert.InRange(along, 0.4f, 4f); // 1.67 blocks a picture
            }

            last = pose;
        }
    }

    [Fact]
    public void AShipNobodyNames_IsGoneAfterTwoSeconds()
    {
        var tracks = new FlyingShipTracks();
        tracks.Take(List(At(0, 0, "a"), At(50, 0, "b")), 10);
        tracks.Take(List(At(0, 0, "a")), 11.5);

        tracks.Drop(11.9);
        Assert.Equal(2, tracks.All.Count);

        tracks.Drop(12.1);
        Assert.Equal("a", Assert.Single(tracks.All).Key);
        Assert.False(tracks.Sample("b", 12.1, World, out _));
    }

    [Fact]
    public void NoseAndCurve_FollowSoftly_FromTheirFirstValueOn()
    {
        var tracks = new FlyingShipTracks();
        tracks.Take(List(At(0, 0, pitch: 10f, roll: -20f)), 0);
        tracks.Sample("pilot", 0, World, out var pose);
        Assert.Equal((10f, -20f), (pose.Pitch, pose.Bank));

        tracks.Take(List(At(0, 0, pitch: -10f, roll: 20f)), 0.1);
        tracks.Sample("pilot", 0.1, World, out pose);
        Assert.InRange(pose.Pitch, -9f, 9.9f);
        Assert.InRange(pose.Bank, -19.9f, 19f);

        tracks.Sample("pilot", 1.5, World, out pose);
        Assert.InRange(pose.Pitch, -10.1f, -9.5f);
        Assert.InRange(pose.Bank, 19f, 20.1f);
    }

    [Fact]
    public void ANameOnceGiven_StaysWhenALaterListHasNone()
    {
        var tracks = new FlyingShipTracks();
        tracks.Take(List(At(0, 0)), 0);
        Assert.Equal(string.Empty, tracks.All["pilot"].Name);

        var named = At(1, 0);
        named.Name = "Ada";
        tracks.Take(List(named), 0.1);
        tracks.Take(List(At(2, 0)), 0.2);
        Assert.Equal("Ada", tracks.All["pilot"].Name);
    }

    [Fact]
    public void Clear_ForgetsEverybody()
    {
        var tracks = new FlyingShipTracks();
        tracks.Take(List(At(0, 0)), 0);
        tracks.Clear();
        Assert.Empty(tracks.All);
    }
}
