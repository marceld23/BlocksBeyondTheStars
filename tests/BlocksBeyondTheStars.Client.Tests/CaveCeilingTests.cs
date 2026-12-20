// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4500 (Justus: "I built a house, but when I go inside it makes these dripping sounds!"): the cave bed plays only under a
/// ceiling of natural ground (<see cref="CaveCeiling"/>), never under a built roof or a tree crown — and so does the cave music.
/// </summary>
public sealed class CaveCeilingTests
{
    /// <summary>A column of categories from <paramref name="from"/> upwards; anything outside is air.</summary>
    private static System.Func<int, string?> Column(int from, params string?[] categories)
    {
        var map = new Dictionary<int, string?>();
        for (int i = 0; i < categories.Length; i++)
        {
            map[from + i] = categories[i];
        }

        return y => map.TryGetValue(y, out var c) ? c : null;
    }

    [Theory]
    [InlineData("terrain")]
    [InlineData("ore")]
    public void NaturalGroundOverhead_IsACave(string category)
        => Assert.True(CaveCeiling.IsCave(12, 12 + CaveCeiling.Reach, Column(15, category)));

    [Theory]
    [InlineData("building")] // concrete, planks, iron walls — Justus' house
    [InlineData("light")]
    [InlineData("door")]
    [InlineData("machine")]
    [InlineData("flora")]    // a tree crown
    [InlineData("")]         // an unknown block
    public void ABuiltRoofOrLeaves_IsNoCave(string category)
        => Assert.False(CaveCeiling.IsCave(12, 12 + CaveCeiling.Reach, Column(15, category)));

    [Fact]
    public void TheFirstBlockOverhead_Decides()
    {
        // A house dug into a hill: its concrete ceiling comes first, the rock above it does not count.
        Assert.False(CaveCeiling.IsCave(12, 12 + CaveCeiling.Reach, Column(15, "building", null, "terrain", "terrain")));

        // A cave with a lamp hanging far above: the rock comes first.
        Assert.True(CaveCeiling.IsCave(12, 12 + CaveCeiling.Reach, Column(14, "terrain", "light")));
    }

    [Fact]
    public void OpenSky_IsNoCave()
        => Assert.False(CaveCeiling.IsCave(12, 12 + CaveCeiling.Reach, _ => null));

    [Fact]
    public void TheCaveBedAndTheCaveMusic_AskTheCeiling()
    {
        string scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        string audio = File.ReadAllText(Path.Combine(scripts, "ClientAudio.cs"));
        Assert.Contains("&& !Game.Aboard && !Game.InSpace && UnderNaturalCeiling(Game);", audio);
        Assert.Contains("CaveCeiling.IsCave(py + 2, py + CaveCeiling.Reach,", audio);
        string music = File.ReadAllText(Path.Combine(scripts, "ClientMusic.cs"));
        Assert.Contains("if (!game.ExposedToSky && ClientAudio.UnderNaturalCeiling(game))", music); // the cave track drips too
    }
}
