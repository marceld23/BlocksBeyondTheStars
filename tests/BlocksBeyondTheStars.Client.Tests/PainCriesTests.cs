// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4847: starving is a cry now and then, not two a second; every other pain is heard as before.</summary>
public sealed class PainCriesTests
{
    [Fact]
    public void Starving_CriesAtTheFirstLoss_ThenAtMostEveryEightSeconds()
    {
        var pain = new PainCries();
        Assert.False(pain.Update(100f, false, 0.0)); // the join is no loss
        var at = new System.Collections.Generic.List<double>();
        for (int i = 1; i <= 60; i++) // 30 s, 1.5 health every half second
        {
            if (pain.Update(100f - (1.5f * i), hungerOnly: true, i * 0.5))
            {
                at.Add(i * 0.5);
            }
        }

        Assert.Equal(new[] { 0.5, 8.5, 16.5, 24.5 }, at);
    }

    [Fact]
    public void EveryOtherDamage_IsHeardEachTime_AlsoWhileStarving()
    {
        var pain = new PainCries();
        pain.Update(100f, false, 0.0);
        Assert.True(pain.Update(98.5f, true, 0.5));
        Assert.False(pain.Update(97f, true, 1.0));
        Assert.True(pain.Update(93f, false, 1.5)); // a bite, a fall, a fire on the empty stomach
        Assert.True(pain.Update(89f, false, 2.0));
        Assert.False(pain.Update(87.5f, true, 2.5)); // hunger alone again: its own pause runs on
        Assert.True(pain.Update(86f, true, 8.5));
    }

    [Fact]
    public void SmallLosses_Healing_AndDeath_AreSilent()
    {
        var pain = new PainCries();
        pain.Update(50f, false, 0.0);
        Assert.False(pain.Update(49.5f, false, 0.5));
        Assert.False(pain.Update(60f, false, 1.0));
        Assert.False(pain.Update(0f, false, 1.5));
        Assert.False(pain.Update(100f, false, 2.0));
    }

    /// <summary>The Unity half, guarded as source text: the rule decides, with the server's word on the cause.</summary>
    [Fact]
    public void TheClient_AsksTheRule()
    {
        string audio = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "ClientAudio.cs"));
        Assert.Contains("if (_pain.Update(m.Health, m.HurtByHungerOnly, Time.time))", audio);
    }
}
