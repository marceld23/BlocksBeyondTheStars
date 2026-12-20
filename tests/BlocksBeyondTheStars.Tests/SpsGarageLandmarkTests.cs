// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The old SPS garage (#4504, terrain generation 58): an ordinary landmark of planets with air — loaded cleanly and named, a
/// weathered ruin that is protected, its back-room chest holding the Guardian speeder's plan beside the garage's own loot
/// table — and the generation gate: a world of generation 57 or older never rolls it and keeps the landmarks it had.
/// </summary>
public sealed class SpsGarageLandmarkTests : IDisposable
{
    private const string Key = "sps_garage";

    private static readonly Lazy<GameContent> Shipped = new(() => TestContent.Fresh());

    private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbts_sps_garage_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            System.IO.Directory.Delete(_root, recursive: true);
        }
        catch (System.IO.IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    private static StructureTemplate Template(string key)
        => Shipped.Value.Landmarks.SingleOrDefault(l => l.Key == key) ?? throw new Xunit.Sdk.XunitException($"no landmark {key}");

    private static Dictionary<string, string> Settings(string data) => data.Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : string.Empty, StringComparer.Ordinal);

    [Fact]
    public void TheTemplate_LoadsCleanly_IsNamed_RolledFrom58_AProtectedRuin_OnPlanetsWithAir()
    {
        var t = Template(Key);
        Assert.True(t.Landmark);
        Assert.Empty(LandmarkRules.Problems(t));
        Assert.Equal($"landmark.{Key}.name", t.NameKey);
        Assert.False(t.PinOnly);
        Assert.Empty(t.PlanetTypes);
        Assert.Equal(WorldDescription.SpsGarageGeneration, t.MinTerrainGeneration);
        Assert.Equal(58, t.MinTerrainGeneration);
        Assert.Equal(4 * Template("blocks_king").Weight, t.Weight); // four ordinary landmarks: the plan should be found
        Assert.True(LandmarkRules.IsRuin(t));
        Assert.Equal(LandmarkRules.ProfileMasonry, t.RuinProfile);
        Assert.Equal(LandmarkRules.ProtectionProtected, LandmarkRules.ProtectionOf(t));
        Assert.Equal(new[] { LandmarkRules.RequiresAtmosphere }, t.Requires);
        foreach (string code in new[] { "en", "de" })
        {
            var table = TestLocales.Load(code);
            Assert.False(string.IsNullOrWhiteSpace(table.GetValueOrDefault($"landmark.{Key}.name")), $"{code}: no name");
            Assert.False(string.IsNullOrWhiteSpace(table.GetValueOrDefault($"landmark.{Key}.desc")), $"{code}: no Codex text");
        }
    }

    [Fact]
    public void TheOneChest_HoldsThePlan_AndRollsTheGaragesLootTable()
    {
        var t = Template(Key);
        var chest = Assert.Single(t.Cells, c => c.Kind == "marker" && c.Id == "chest");
        var settings = Settings(chest.Config);
        Assert.Equal("guardian_speeder_plan:1", settings["items"]);
        Assert.Equal("sps_garage", settings["table"]);
        Assert.False(settings.ContainsKey("chance")); // always there: the plan is the reason to come
        Assert.True(Shipped.Value.LootTables.ContainsKey("sps_garage"));
        Assert.NotNull(Shipped.Value.GetItem("guardian_speeder_plan"));
    }

    [Fact]
    public void AWorldOf57OrOlder_NeverRollsTheGarage_And58Does()
    {
        var pool = Shipped.Value.LandmarksFor(null, "meadowlands", atmosphere: true, inhabited: false);
        Assert.Contains(pool, l => l.Key == Key);
        Assert.DoesNotContain(Shipped.Value.LandmarksFor(null, "meadowlands", atmosphere: false, inhabited: false), l => l.Key == Key);

        List<string> Gated(int generation)
        {
            var list = pool.ToList();
            SvGameServer.RemoveYoungerLandmarks(list, generation);
            return list.Select(l => l.Key).ToList();
        }

        Assert.DoesNotContain(Key, Gated(WorldDescription.SpsGarageGeneration - 1));
        Assert.Contains(Key, Gated(WorldDescription.SpsGarageGeneration));
        Assert.Equal(Gated(WorldDescription.SpsGarageGeneration - 1), Gated(WorldDescription.SpsGarageGeneration).Where(k => k != Key));

        var server = GuardianSpeederTests.NewServer(_root, _repos, Shipped.Value, "garage_gate");
        int garages = 0;
        const int Bodies = 600;
        for (int i = 0; i < Bodies; i++)
        {
            string body = "sys" + (i % 23).ToString(CultureInfo.InvariantCulture) + ":p" + i.ToString(CultureInfo.InvariantCulture);
            Assert.NotEqual(Key, server.LandmarkPickForTest(pool, WorldDescription.SpsGarageGeneration - 1, body));
            garages += server.LandmarkPickForTest(pool, WorldDescription.SpsGarageGeneration, body) == Key ? 1 : 0;
        }

        Assert.True(garages > 0, "the garage was never rolled at generation 58");
        server.Stop();
    }
}
