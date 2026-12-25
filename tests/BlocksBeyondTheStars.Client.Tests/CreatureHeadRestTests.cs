// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>A lying animal lowers its head as far as there is room: a flat one lays its chin on the ground, and its belly
/// comes down all the same.</summary>
public sealed class CreatureHeadRestTests
{
    private const float Unit = 0.5f;

    /// <summary>The lower corners of a head: the back of the jaw and the tip of the snout, in blocks.</summary>
    private static CreatureHeadRest.Corner[] Head(float jointY, float chin, float snout)
        => new[] { new CreatureHeadRest.Corner(jointY, -chin, -0.1f), new CreatureHeadRest.Corner(jointY, -chin, snout) };

    private static float Belly(CreatureHeadRest.Corner[] head, float pitch, float belly, float legLength)
    {
        float limit = CreatureRestPose.LieDownLimit(System.MathF.Min(belly, CreatureHeadRest.LowestAt(head, pitch)), Unit);
        return belly - CreatureRestPose.BodyDrop(1f, false, 0f, legLength, false, limit);
    }

    [Fact]
    public void AHighHead_KeepsTheFullPitch()
        => Assert.Equal(CreatureHeadRest.Full, CreatureHeadRest.PitchFor(Head(0.9f, 0.1f, 0.4f), 0.37f, 0.6f, false, Unit));

    [Fact]
    public void AFlatAnimal_LaysItsChinDown_AndItsBellyToo()
    {
        const float BellyY = 0.14f, Leg = 0.27f;
        var head = Head(0.33f, 0.08f, 0.46f); // a crawler with a long snout
        float pitch = CreatureHeadRest.PitchFor(head, BellyY, Leg, false, Unit);
        Assert.InRange(pitch, 1f, CreatureHeadRest.Full - 1f);
        Assert.True(Belly(head, CreatureHeadRest.Full, BellyY, Leg) > 0.12f, "at the full pitch the snout holds the body up");
        Assert.Equal(CreatureRestPose.Margin(Unit), Belly(head, pitch, BellyY, Leg), 3);
    }

    [Theory]
    [InlineData(0.2f)]
    [InlineData(0.33f)]
    [InlineData(0.6f)]
    [InlineData(1.2f)]
    public void NoHead_GoesIntoTheGround(float jointY)
    {
        foreach (float snout in new[] { 0.1f, 0.3f, 0.5f })
        {
            const float BellyY = 0.25f, Leg = 0.5f;
            var head = Head(jointY, 0.12f, snout);
            float pitch = CreatureHeadRest.PitchFor(head, BellyY, Leg, false, Unit);
            float drop = BellyY - Belly(head, pitch, BellyY, Leg);
            Assert.InRange(pitch, 0f, CreatureHeadRest.Full);
            Assert.True(CreatureHeadRest.LowestAt(head, pitch) - drop >= CreatureRestPose.Margin(Unit) - 1e-4f, "the chin is in the ground");
        }
    }

    [Fact]
    public void ALoweredHead_ReachesDeeper_TheFurtherItStandsOut()
    {
        float before = float.MaxValue;
        foreach (float snout in new[] { 0.1f, 0.3f, 0.5f }.OrderBy(s => s))
        {
            float low = CreatureHeadRest.LowestAt(Head(1f, 0.1f, snout), CreatureHeadRest.Full);
            Assert.True(low < before);
            before = low;
        }
    }
}
