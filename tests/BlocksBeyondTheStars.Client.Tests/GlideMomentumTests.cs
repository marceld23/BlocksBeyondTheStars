// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4911: a glide over ground that has not arrived. <see cref="StandInGround"/> slows the body, and
/// <see cref="GlideMomentum"/> must not read that as a wall.</summary>
[Trait("Suite", "ClientCore")]
public sealed class GlideMomentumTests
{
    private const float Dt = 1f / 60f, Cruise = 8f, Accel = 6f; // PlayerGlide's

    /// <summary>Land at height 10; only the chunks up to x = 16 have arrived.</summary>
    private sealed class HalfAWorld : IStandInWorld
    {
        public bool Known(int x, int y, int z) => x < 16;

        public bool? Solid(int x, int y, int z) => x < 16 ? y < 10 : null;

        public bool TryNaturalStand(int x, int z, float feetY, out float standY)
        {
            standY = 10f;
            return true;
        }
    }

    /// <summary>Glides along x, low over a slope that falls away as fast as the glider sinks (the slow-down begins in the chunk
    /// layer the land is in, at most 16 blocks over it); <paramref name="read"/> answers the share the glide is told.</summary>
    private static (float Glide, float Body, bool Missing) Fly(float seconds, Func<StandInGround, float> read)
    {
        var world = new HalfAWorld();
        var rule = new StandInGround();
        const float y = 14f;
        float x = 8f, speed = Cruise, did = Cruise;
        for (float t = 0f; t < seconds; t += Dt)
        {
            rule.Begin(world, x, y, 8f, realGround: false, carried: false, Dt, out _);
            speed = GlideMomentum.Kept(new Vector2(0f, speed), new Vector2(0f, did), read(rule)).Y;
            speed = MathF.Min(Cruise, speed + (Accel * Dt));
            float mx = speed, mz = 0f, vy = -2.5f;
            rule.Limit(world, x, y, 8f, ref mx, ref mz, ref vy, Dt);
            did = mx;
            x += mx * Dt;
        }

        return (speed, did, rule.Missing);
    }

    [Fact]
    public void OverMissingGround_TheGlideKeepsItsSpeed_AndTheBodyOnlyTheSlowDown()
    {
        var (glide, body, missing) = Fly(20f, rule => rule.Share);
        Assert.True(missing);
        Assert.Equal(Cruise, glide, 2);
        Assert.Equal(Cruise * StandInGround.SlowestScale, body, 2); // the walk's own slow-down, never a stop

        // What both gliders did before: every frame's slow-down was taken for a wall, and the glide nearly stopped.
        Assert.True(Fly(20f, _ => 1f).Body < 0.2f);
    }

    [Fact]
    public void AWall_TakesTheSpeed_OnRealAndOverMissingGround()
    {
        var speed = new Vector2(3f, 8f);
        Assert.Equal(speed, GlideMomentum.Kept(speed, speed, 1f));
        Assert.Equal(speed, GlideMomentum.Kept(speed, speed * 2f, 1f)); // pushed from behind: no gift
        Assert.Equal(new Vector2(3f, 0f), GlideMomentum.Kept(speed, new Vector2(3f, 0f), 1f));
        Assert.Equal(new Vector2(3f, 0f), GlideMomentum.Kept(speed, new Vector2(1.5f, 0f), 0.5f));
    }

    [Fact]
    public void TheShare_IsOnePlaceBehindTheMove_AndOneOnRealGround()
    {
        var world = new HalfAWorld();
        var rule = new StandInGround();
        float mx = 6f, mz = 0f, vy = -1f;
        rule.Begin(world, 8f, 10f, 8f, realGround: true, carried: false, Dt, out _);
        rule.Limit(world, 8f, 10f, 8f, ref mx, ref mz, ref vy, Dt);
        Assert.Equal((1f, 6f), (rule.Share, mx));
        rule.Begin(world, 40f, 14f, 8f, realGround: false, carried: false, 3f, out _);
        mx = 6f;
        rule.Limit(world, 40f, 14f, 8f, ref mx, ref mz, ref vy, Dt);
        Assert.True(rule.Share < 1f);
        Assert.Equal(6f * rule.Share, mx);
        rule.Begin(world, 8f, 14f, 8f, realGround: false, carried: false, Dt, out _); // real ground again: the last move still was slow
        Assert.True(rule.Share < 1f);
    }
}
