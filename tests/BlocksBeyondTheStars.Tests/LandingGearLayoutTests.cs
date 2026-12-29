// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The legs and the way out of a parked ship (#4796), for a box of 5 × 7 with a hatch of three columns at its rear.</summary>
public sealed class LandingGearLayoutTests
{
    private static readonly Vector3i[] Hatch = Doors(1);

    private static Vector3i[] Doors(int lowest) => new[] { 1, 2, 3 }.SelectMany(x => new[] { new Vector3i(x, lowest, 0), new Vector3i(x, lowest + 1, 0) }).ToArray();

    private static LandingGear Gear(Func<int, int, int> ground, Vector3i[]? hatch = null, Func<Vector3i, bool>? blocked = null, int deepest = int.MinValue,
        Func<int, int, int>? bottom = null, int length = 7)
        => LandingGearLayout.Compute(5, length, bottom ?? ((x, z) => x is >= 0 and < 5 && z >= 0 && z < length ? 0 : int.MaxValue), ground, hatch ?? Hatch,
            blocked ?? (_ => false), deepest);

    [Fact]
    public void OnLevelGround_FourLegsOfOneCell_AndTwoSteps()
    {
        var gear = Gear((_, _) => -2);

        Assert.Equal(new[] { new GearLeg(1, 1, -1, 1), new GearLeg(3, 1, -1, 1), new GearLeg(1, 5, -1, 1), new GearLeg(3, 5, -1, 1) }, gear.Legs);
        Assert.False(gear.IsLadder);
        Assert.Equal(new[] { (0, -1), (-1, -2) }, gear.Ramp.Select(c => (c.Y, c.Z)).Distinct());
        Assert.Equal(new[] { 1, 2, 3 }, gear.Ramp.Where(c => c.Y == 0).Select(c => c.X).OrderBy(x => x));
        Assert.All(gear.Ramp, c => Assert.Equal(((byte)BlockShape.Ramp, (byte)0), (c.Shape, c.Yaw))); // its high side is at +z, at the ship
    }

    [Fact]
    public void OnASlope_EachLegReachesItsOwnGround()
        => Assert.Equal(new[] { 1, 3, 1, 3 }, Gear((x, _) => x < 2 ? -2 : -4).Legs.Select(l => l.Length));

    [Fact]
    public void ALongShip_HasSixLegs()
        => Assert.Equal(new[] { 1, 1, 7, 7, 12, 12 }, Gear((_, _) => -2, length: 14).Legs.Select(l => l.Z));

    [Fact]
    public void ALeg_LooksForTheHull_AndRestsWhereItTouches()
    {
        var gear = Gear((x, z) => z == 5 ? -1 : -2, bottom: (x, z) => x == 1 ? int.MaxValue : 0);

        Assert.Equal(new[] { new GearLeg(2, 1, -1, 1), new GearLeg(3, 1, -1, 1) }, gear.Legs);
    }

    [Fact]
    public void FlatOnTheGround_NoLegs_AndOneStep()
    {
        var gear = Gear((_, _) => -1);

        Assert.Empty(gear.Legs);
        Assert.Equal(new[] { new Vector3i(1, 0, -1), new Vector3i(2, 0, -1), new Vector3i(3, 0, -1) },
            gear.Ramp.Select(c => new Vector3i(c.X, c.Y, c.Z)).OrderBy(c => c.X));
    }

    [Fact]
    public void OnAPad_ALegOverADrop_IsLeftOut()
    {
        Assert.Equal(-5, LandingGearLayout.DeepestOnPad);
        Assert.Equal(new[] { 4, 4 }, Gear((x, _) => x < 2 ? -5 : -6, deepest: LandingGearLayout.DeepestOnPad).Legs.Select(l => l.Length));
        Assert.Equal(new[] { 4, 5, 4, 5 }, Gear((x, _) => x < 2 ? -5 : -6).Legs.Select(l => l.Length)); // on open ground each has its own
    }

    [Fact]
    public void AWayOut_NeedsADoor_ARamp_AndRoomToWalk()
    {
        Assert.True(Out((_, _) => -2));
        Assert.True(Out((_, _) => 0)); // a level doorstep
        Assert.False(Out((_, _) => -2, hatch: Array.Empty<Vector3i>()));
        Assert.False(Out((_, _) => -12)); // a ladder
        Assert.False(Out((_, _) => int.MinValue));
        Assert.False(Out((_, _) => -2, filled: c => c.Z == -2)); // a wall where the second step would be
        Assert.False(Out((_, _) => -2, filled: c => c.Z == -1 && c.Y == 2)); // a beam over the doorstep
        Assert.False(Out((_, _) => 0, filled: c => c.Z == -1 && c.Y == 2));
        Assert.True(Out((_, _) => -2, filled: c => c.Z == -1 && c.Y == 3));
        Assert.True(Out((_, _) => -2, filled: c => c.Z == -3 && c.Y == -1)); // up a step
        Assert.True(Out((_, _) => -2, filled: c => c.Z == -3)); // off to the side
        Assert.False(Out((_, _) => -2, filled: c => c.Z == -3 || c.X is 0 or 4)); // a shaft

        static bool Out(Func<int, int, int> ground, Vector3i[]? hatch = null, Func<Vector3i, bool>? filled = null)
            => LandingGearLayout.WalksOut(5, 7, ground, hatch ?? Hatch, filled ?? (_ => false));
    }

    [Fact]
    public void ALongWayDown_IsALadder()
    {
        var gear = Gear((_, _) => -12);

        Assert.True(gear.IsLadder);
        Assert.Equal(Enumerable.Range(-11, 12).Reverse(), gear.Ramp.Select(c => c.Y));
        Assert.All(gear.Ramp, c => Assert.Equal((2, -1), (c.X, c.Z)));
    }

    [Fact]
    public void ARampThatIsInTheWay_BecomesALadder_AndWhatIsBlockedStaysAway()
    {
        var gear = Gear((_, _) => -2, blocked: c => c.Z == -2);
        Assert.True(gear.IsLadder);
        Assert.Equal(new[] { 0, -1 }, gear.Ramp.Select(c => c.Y));

        Assert.Empty(Gear((_, _) => -2, blocked: c => c.Z < 0).Ramp);
        Assert.All(Gear((_, _) => -2, blocked: c => c.X == 1).Ramp, c => Assert.NotEqual(1, c.X)); // only its side is missing
    }

    [Fact]
    public void WithoutGround_NothingComesOut()
    {
        var gear = Gear((_, _) => int.MinValue);

        Assert.Empty(gear.Legs);
        Assert.Empty(gear.Ramp);
        Assert.False(gear.IsLadder);
    }

    [Fact]
    public void AHatchInTheSide_LooksThere()
    {
        var gear = Gear((_, _) => -2, hatch: new[] { new Vector3i(4, 1, 3) });

        Assert.Equal(new[] { new Vector3i(5, 0, 3), new Vector3i(6, -1, 3) }, gear.Ramp.Select(c => new Vector3i(c.X, c.Y, c.Z)));
        Assert.All(gear.Ramp, c => Assert.Equal((byte)ShapeCode.YawToward(-1, 0), c.Yaw));
    }

    [Fact]
    public void AShipWithoutAHatch_HasLegsOnly()
    {
        var gear = Gear((_, _) => -2, hatch: Array.Empty<Vector3i>());

        Assert.Equal(4, gear.Legs.Count);
        Assert.Empty(gear.Ramp);
    }

    [Fact]
    public void NoPieceIsLongerThanTheRampMayBe()
    {
        Assert.False(Gear((_, _) => -8).IsLadder);
        Assert.Equal(8, Gear((_, _) => -8).Ramp.Select(c => c.Z).Distinct().Count());
        Assert.True(Gear((_, _) => -9).IsLadder);
    }
}
