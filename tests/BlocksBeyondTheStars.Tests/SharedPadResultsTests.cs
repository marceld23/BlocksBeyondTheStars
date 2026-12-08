// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4300: a new body's landing-pad search is shared by every server of the process that is built on the same content object
/// and reads the same inputs — and by no other. Each test loads its own content, so the shared results it counts are its own.
/// A pad set is compared through the save's pin (<see cref="BlocksBeyondTheStars.Shared.State.WorldMetadata.BodyLandingPads"/>),
/// which carries every field of every pad.
/// </summary>
public sealed class SharedPadResultsTests : IDisposable
{
    private const string Planet = "rocky";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_sharedpads_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
    }

    private static GameContent NewContent() => TestContent.Fresh();

    /// <summary>Starts a fresh save (nothing pinned yet) with the structures off and returns the start body's pinned pads.</summary>
    private string StartAndReadPads(GameContent content, string tag, Action<ServerConfig>? configure = null)
    {
        var config = new ServerConfig
        {
            WorldName = tag,
            Seed = 4300,
            StartPlanet = Planet,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceFactories = false,
            PlaceBanditCamps = false,
            PlaceLodges = false,
        };
        configure?.Invoke(config);
        var server = new SvGameServer(config, content, new LoopbackServerTransport(new LoopbackLink()),
            new MemoryWorldRepository(new SaveGamePaths(_root, tag + "_" + Guid.NewGuid().ToString("N"))));
        try
        {
            server.Start();
            var meta = server.Metadata;
            Assert.True(meta.BodyLandingPads.TryGetValue(meta.ActiveLocationId, out var pads) && pads.Length > 0,
                $"{tag}: the start body pinned no pads");
            return pads!;
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void TheSameSearch_IsAnsweredByTheFirstServersResult_AndEqualsAnUnsharedSearch()
    {
        var content = NewContent();
        string searched = StartAndReadPads(content, "first");
        Assert.Equal(0, SvGameServer.SharedPadResultHitsForTest(content));

        string shared = StartAndReadPads(content, "second");
        Assert.Equal(1, SvGameServer.SharedPadResultHitsForTest(content));
        Assert.Equal(searched, shared);

        SvGameServer.ForgetSharedPadResultsForTest(content);
        string again = StartAndReadPads(content, "unshared");
        Assert.Equal(0, SvGameServer.SharedPadResultHitsForTest(content));
        Assert.Equal(searched, again);
    }

    [Fact]
    public void AnotherMaxPlayers_SearchesItsOwnPads()
    {
        var content = NewContent();
        StartAndReadPads(content, "twelve", c => c.MaxPlayers = 12);
        StartAndReadPads(content, "twenty", c => c.MaxPlayers = 20); // the pad-count floor of a full-size planet
        Assert.Equal(0, SvGameServer.SharedPadResultHitsForTest(content));
    }

    [Fact]
    public void AnotherGeneratorSetting_SearchesItsOwnPads()
    {
        var content = NewContent();
        StartAndReadPads(content, "current");
        StartAndReadPads(content, "older", c => c.World.TerrainGeneration = WorldDescription.CurrentTerrainGeneration - 1);
        StartAndReadPads(content, "flat", c => c.World.TerrainContinents = !c.World.TerrainContinents);
        Assert.Equal(0, SvGameServer.SharedPadResultHitsForTest(content));
    }

    [Fact]
    public void AnotherContentObject_SearchesItsOwnPads()
    {
        var first = NewContent();
        var second = NewContent();
        string a = StartAndReadPads(first, "first");
        string b = StartAndReadPads(second, "second");
        Assert.Equal(0, SvGameServer.SharedPadResultHitsForTest(first));
        Assert.Equal(0, SvGameServer.SharedPadResultHitsForTest(second));
        Assert.Equal(a, b); // the same search on equal content
    }

    [Fact]
    public void AChangedPlanetDefinition_SearchesAgain()
    {
        var content = NewContent();
        string before = StartAndReadPads(content, "before");
        content.GetPlanet(Planet)!.LandingPadCount = 3; // a test may change a definition on its own content object
        string after = StartAndReadPads(content, "after");
        Assert.Equal(0, SvGameServer.SharedPadResultHitsForTest(content));
        Assert.Equal(3, after.Split(';').Length);
        Assert.NotEqual(before, after);
    }

    [Fact]
    public void ServersStartingSideBySide_AllGetTheSamePads()
    {
        var content = NewContent();
        string searched = StartAndReadPads(content, "alone");

        // Four threads of its own, joined. Awaited tasks would do the same work, but the continuation of an await goes to
        // the end of xunit's parallel queue and waits there for minutes while the suite is busy (#1362).
        var results = new string?[4];
        var failures = new Exception?[4];
        var threads = Enumerable.Range(0, 4).Select(i => new Thread(() =>
        {
            try
            {
                results[i] = StartAndReadPads(content, "parallel" + i);
            }
            catch (Exception ex)
            {
                failures[i] = ex; // reported below, on the test's thread
            }
        })).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        Assert.All(failures, Assert.Null);
        Assert.All(results, r => Assert.Equal(searched, r));
        Assert.Equal(4, SvGameServer.SharedPadResultHitsForTest(content));
    }
}
