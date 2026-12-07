// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4303: one voice pitch for a newly drawn creature and for a shapeshifter's new shape — a recorded voice keeps
/// its own pitch in both.</summary>
public sealed class CreatureVoicePitchTests
{
    [Fact]
    public void AGeneratedVoice_FollowsTheBody_TimesTheSpeciesOffset()
    {
        // size 1 → 1.15; step 0 → 0.82
        Assert.Equal(Math.Clamp(1.15f * 0.82f, 0.6f, 1.85f), CreatureVoicePitch.For(1f, 0, false), 5);
        Assert.True(CreatureVoicePitch.For(0.3f, 18, false) > CreatureVoicePitch.For(3f, 18, false)); // small sings higher
        Assert.Equal(0.7f * (0.82f + 36 / 37f * 0.45f), CreatureVoicePitch.For(20f, 36, false), 5);    // a titan's floor
    }

    [Theory]
    [InlineData(0.3f)]
    [InlineData(1f)]
    [InlineData(6f)]
    public void ARecordedVoice_KeepsItsPitch_WhateverTheBodySize(float size)
    {
        Assert.Equal(0.96f, CreatureVoicePitch.For(size, 0, true), 5);
        Assert.Equal(0.96f + 36 / 37f * 0.08f, CreatureVoicePitch.For(size, 36, true), 5);
    }

    /// <summary>The new-creature path's former inline arithmetic, replayed over sizes and steps (the shape change now uses
    /// the same rule; before, it always took the generated branch).</summary>
    [Fact]
    public void ThePitch_MatchesTheNewCreaturePathsFormerArithmetic()
    {
        for (int step = 0; step < 37; step++)
        {
            for (float size = 0.1f; size < 12f; size += 0.37f)
            {
                foreach (bool natural in new[] { false, true })
                {
                    float sizePitch = Math.Clamp(1.5f - 0.35f * size, 0.7f, 1.6f);
                    float speciesOffset = 0.82f + step / 37f * 0.45f;
                    if (natural)
                    {
                        sizePitch = 1f;
                        speciesOffset = 0.96f + step / 37f * 0.08f;
                    }

                    Assert.Equal(Math.Clamp(sizePitch * speciesOffset, 0.6f, 1.85f), CreatureVoicePitch.For(size, step, natural));
                }
            }
        }
    }

    [Fact]
    public void TheVoiceOverload_AsksTheSharedNaturalPitchRule()
    {
        var generated = new CreatureVoice("creature_call_a", string.Empty, 0, 0, VoiceOp.None, 0, 0, 1, 200,
            VoiceContour.Flat, 4f, 9f, 12);
        Assert.Equal(CreatureVoicePitch.For(2f, 12, CreatureVoices.KeepsNaturalPitch(generated, "Biped")),
            CreatureVoicePitch.For(generated, "Biped", 2f));
        Assert.Equal(CreatureVoicePitch.For(2f, 12, false), CreatureVoicePitch.For(generated, "Biped", 2f));

        // A sung body (a Soaniri recorded voice) keeps its pitch even on a big body — the case the shape change got wrong.
        Assert.True(CreatureVoices.KeepsNaturalPitch("Soundrak"));
        Assert.Equal(CreatureVoicePitch.For(4f, 12, true), CreatureVoicePitch.For(generated, "Soundrak", 4f));
        Assert.NotEqual(CreatureVoicePitch.For(4f, 12, false), CreatureVoicePitch.For(generated, "Soundrak", 4f));
    }
}
