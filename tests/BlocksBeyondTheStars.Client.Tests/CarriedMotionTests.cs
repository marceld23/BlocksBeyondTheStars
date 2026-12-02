// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Feel;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4132: the held item's walk bob follows the player's own movement in the frame that carries them — a rider at
/// rest in a moving wagon does not bob, and boarding or leaving a frame is no stride.</summary>
public sealed class CarriedMotionTests
{
    [Fact]
    public void TheFirstStep_IsZero()
    {
        var motion = default(CarriedMotion);
        Assert.Equal(Vector3.Zero, motion.Step(new Vector3(1416f, 128f, 1294f), 0));
    }

    [Fact]
    public void AWalk_IsTheDisplacementSinceTheLastStep()
    {
        var motion = default(CarriedMotion);
        motion.Step(new Vector3(10f, 5f, 10f), 0);
        Assert.Equal(new Vector3(0.1f, 0f, -0.05f), motion.Step(new Vector3(10.1f, 5f, 9.95f), 0), new Near());
    }

    [Fact]
    public void ARiderAtRest_InAMovingWagon_DoesNotMove()
    {
        // The reported ride: the train at 24.69 blocks a second, the rider sitting in the wagon. The world position jumps
        // by 0.41 blocks a frame at 60 fps; the position in the wagon stays where it is.
        var motion = default(CarriedMotion);
        var seat = new Vector3(0.4f, 1.1f, -2f);
        motion.Step(seat, 1);
        for (int frame = 0; frame < 120; frame++)
        {
            Assert.Equal(Vector3.Zero, motion.Step(seat, 1));
        }
    }

    [Fact]
    public void WalkingDownTheWagon_IsAWalk()
    {
        var motion = default(CarriedMotion);
        motion.Step(new Vector3(0f, 1f, -2f), 1);
        Assert.Equal(new Vector3(0f, 0f, 0.07f), motion.Step(new Vector3(0f, 1f, -1.93f), 1), new Near());
    }

    [Fact]
    public void BoardingAndLeaving_AreNoStride()
    {
        var motion = default(CarriedMotion);
        motion.Step(new Vector3(1456f, 84f, 1344f), 0);                              // on the platform, world coordinates
        Assert.Equal(Vector3.Zero, motion.Step(new Vector3(0.2f, 1f, -3f), 1));      // aboard: the wagon's coordinates
        Assert.Equal(new Vector3(0.1f, 0f, 0f), motion.Step(new Vector3(0.3f, 1f, -3f), 1), new Near());
        Assert.Equal(Vector3.Zero, motion.Step(new Vector3(1938f, 105f, 1374f), 2)); // off again, kilometres on
        Assert.Equal(new Vector3(0f, 0f, 0.1f), motion.Step(new Vector3(1938f, 105f, 1374.1f), 2), new Near());
    }

    [Fact]
    public void AfterAReset_TheNextStepIsZero()
    {
        var motion = default(CarriedMotion);
        motion.Step(Vector3.Zero, 0);
        motion.Reset();
        Assert.Equal(Vector3.Zero, motion.Step(new Vector3(50f, 0f, 0f), 0));
    }

    private sealed class Near : System.Collections.Generic.IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < 1e-3f;

        public int GetHashCode(Vector3 v) => 0;
    }
}
