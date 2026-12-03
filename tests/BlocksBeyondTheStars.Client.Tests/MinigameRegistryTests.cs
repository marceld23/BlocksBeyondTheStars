// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BlocksBeyondTheStars.Client.Minigames;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>Verifies the native minigame registry is self-consistent and, when the repo is present, stays in sync
/// with <c>data/minigames/catalog.json</c> — whose order is authoritative for the data-cube → game mapping.</summary>
public sealed class MinigameRegistryTests
{
    [Fact]
    public void EveryKeyCreatesItsGame_AndLookupsAreConsistent()
    {
        Assert.Equal(22, MinigameRegistry.Count); // #3352: the note key, appended; #4154: the start sequence, appended
        var seen = new HashSet<string>();
        for (int i = 0; i < MinigameRegistry.Keys.Count; i++)
        {
            string key = MinigameRegistry.Keys[i];
            Assert.True(seen.Add(key), $"duplicate key {key}");
            Assert.Equal(i, MinigameRegistry.IndexOf(key));
            Assert.True(MinigameRegistry.Has(key));

            var game = MinigameRegistry.Create(key);
            Assert.NotNull(game);
            Assert.Equal(key, game!.Key);
            Assert.False(game.Title.IsEmpty);
        }

        Assert.Null(MinigameRegistry.Create("nope"));
        Assert.Equal(-1, MinigameRegistry.IndexOf("nope"));
    }

    [Fact]
    public void ForSeed_WrapsAndMatchesIndex()
    {
        Assert.Equal(MinigameRegistry.Keys[0], MinigameRegistry.ForSeed(0).Key);
        Assert.Equal(MinigameRegistry.Keys[3], MinigameRegistry.ForSeed(3).Key);
        Assert.Equal(MinigameRegistry.Keys[3], MinigameRegistry.ForSeed(3 + MinigameRegistry.CubeGameCount).Key);
        Assert.Equal(MinigameRegistry.Keys[MinigameRegistry.CubeGameCount - 1], MinigameRegistry.ForSeed(-1).Key);
    }

    /// <summary>#4154: a data cube draws from the first 21 games only — the mapping every existing cube had before the start
    /// sequence was appended (seed mod 21), so a new game never changes which game a cube gives.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(20)]
    [InlineData(21)]
    [InlineData(22)]
    [InlineData(43)]
    [InlineData(-1)]
    [InlineData(-21)]
    [InlineData(-22)]
    [InlineData(123456789)]
    [InlineData(-987654321)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void ForSeed_KeepsTheMappingOfTheFirst21Games(int seed)
    {
        Assert.Equal(MinigameRegistry.Keys[((seed % 21) + 21) % 21], MinigameRegistry.ForSeed(seed).Key);
    }

    [Fact]
    public void TheCubeGames_AreTheFirst21_AndNeverTheStartSequence()
    {
        Assert.Equal(21, MinigameRegistry.CubeGameCount);
        Assert.True(MinigameRegistry.CubeGameCount <= MinigameRegistry.Count);
        Assert.Equal("note_key", MinigameRegistry.Keys[MinigameRegistry.CubeGameCount - 1]); // the last game a cube can give
        Assert.True(MinigameRegistry.IndexOf("start_sequence") >= MinigameRegistry.CubeGameCount);
        var rng = new System.Random(4154);
        for (int i = 0; i < 5000; i++)
        {
            Assert.NotEqual("start_sequence", MinigameRegistry.ForSeed(rng.Next(int.MinValue, int.MaxValue)).Key);
        }

        Assert.Equal(0, MinigameRegistry.CubeGames(0));   // an empty catalogue maps nothing (the Unity side returns null)
        Assert.Equal(5, MinigameRegistry.CubeGames(5));   // a shorter catalogue maps onto what it has
        Assert.Equal(21, MinigameRegistry.CubeGames(22));
    }

    [Fact]
    public void TheUnityCatalogue_MapsWithTheSameRule()
    {
        string source = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "MinigameCatalog.cs"));
        Assert.Contains("int n = BlocksBeyondTheStars.Client.Minigames.MinigameRegistry.CubeGames(Games.Count);", source);
        Assert.Contains("int idx = (int)(((seed % n) + n) % n);", source);
    }

    [Fact]
    public void RegistryOrderMatchesCatalogJson_WhenRepoPresent()
    {
        string? catalog = FindCatalog();
        if (catalog == null)
        {
            return; // running outside the repo tree (e.g. packaged) — the consistency test above still applies
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(catalog));
        var jsonKeys = new List<string>();
        foreach (var g in doc.RootElement.GetProperty("games").EnumerateArray())
        {
            jsonKeys.Add(g.GetProperty("key").GetString()!);
        }

        Assert.Equal(jsonKeys, MinigameRegistry.Keys);
    }

    private static string? FindCatalog()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        for (int up = 0; up < 12 && dir != null; up++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "data", "minigames", "catalog.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
