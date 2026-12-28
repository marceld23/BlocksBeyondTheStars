// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4732: the names the server coins for a base and a wreck are stored in English and read in the player's own language.
/// #4736: the energy fence gate is called after its fence and says what a house takes instead.
/// </summary>
public sealed class CoinedNamesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_coined_" + Guid.NewGuid().ToString("N"));
    private SqliteWorldRepository? _repo;
    private SvGameServer? _server;

    public void Dispose()
    {
        Close();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // a temp folder the OS still holds — the next run uses a new one
        }
    }

    private void Close()
    {
        _server?.Stop();
        _repo?.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    }

    private (SvGameServer Server, RecordingTransport Transport) Boot(string name, long seed, bool wrecks)
    {
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceRuins = false,
            PlaceRailRuins = false,
            PlaceChests = false,
            PlaceVaults = false,
            PlaceDataCubes = false,
            PlaceMonuments = false,
            PlaceFactories = false,
            PlaceBanditCamps = false,
            PlaceLodges = false,
            PlacePioneers = false,
            PlaceLandmarks = false,
            PlaceWrecks = wrecks,
        };
        var transport = new RecordingTransport();
        _server = new SvGameServer(config, TestContent.Shared, transport, _repo);
        _server.Start();
        return (_server, transport);
    }

    [Fact]
    public void AStoredName_IsReadBackIntoItsParts_AndATypedNameIsLeftAlone()
    {
        Assert.Equal("Alex's Base", CoinedNames.DefaultBase("Alex"));
        Assert.Equal("Alex", CoinedNames.OwnerOfDefaultBase("Alex's Base"));
        Assert.Equal("Alex's", CoinedNames.OwnerOfDefaultBase("Alex's's Base"));
        Assert.Null(CoinedNames.OwnerOfDefaultBase("Sunny Hill"));
        Assert.Null(CoinedNames.OwnerOfDefaultBase("'s Base"));
        Assert.Null(CoinedNames.OwnerOfDefaultBase(null));

        foreach (string? origin in new[] { null, "human", "alien", ShipWreckRules.OriginGuardian })
        {
            string stored = CoinedNames.Wreck(origin, "SC-123");
            var parts = CoinedNames.SplitWreck(stored);
            Assert.Equal("SC-123", parts!.Value.Id);
            Assert.Equal(stored, TestLocales.Load("en")[parts.Value.Key].Replace("{id}", "SC-123")); // English reads what is stored
        }

        Assert.Equal("Alex's Base", TestLocales.Load("en")[CoinedNames.BaseKey].Replace("{name}", "Alex"));
        Assert.Null(CoinedNames.SplitWreck("Wanderer Seven"));
    }

    [Fact]
    public void ABaseNobodyNamed_IsCalledAfterItsOwner_InEachPlayersLanguage()
    {
        var (server, transport) = Boot("coined_base", 1, wrecks: false);
        var owner = server.AddLocalPlayer("Alex");
        owner.Locale = "de";
        owner.State.Position = new Vector3f(0, 200, 0);
        server.PlaceBaseForTest(owner, new Vector3i(1, 200, 0));

        Assert.Equal("Alex's Base", server.BaseSnapshots.Single().Name); // the save keeps the one form
        Assert.Equal("Basis von Alex", transport.To<BaseList>(owner).Last().Bases.Single().Name);
        Assert.Equal("Basis von Alex", transport.To<StarMapData>(owner).Last().MyBases.Single().Name);

        // The rename card shows the German name: sent back as it is, the base keeps the name every language can read.
        server.RenameBaseForTest(owner, "Basis von Alex");
        Assert.Equal("Alex's Base", server.BaseSnapshots.Single().Name);
        server.RenameBaseForTest(owner, "Sonnenhügel");
        Assert.Equal("Sonnenhügel", server.BaseSnapshots.Single().Name);
        Assert.Equal("Sonnenhügel", transport.To<BaseList>(owner).Last().Bases.Single().Name);
    }

    [Fact]
    public void ATypedName_ThatLooksLikeADefaultOne_IsLeftAlone()
    {
        var (server, transport) = Boot("coined_typed", 1, wrecks: false);
        var owner = server.AddLocalPlayer("Alex");
        owner.State.Position = new Vector3f(0, 200, 0);
        server.PlaceBaseForTest(owner, new Vector3i(1, 200, 0));
        var reader = server.AddLocalPlayer("Marie");
        reader.Locale = "de";
        reader.State.NpcMemory["test|settler"] = new NpcRelationship { Name = "Mira", Value = 5, Place = "Alex's Base" };
        string Place() => server.KnownNpcsForTest("Marie").Single().Place;
        Assert.Equal("Basis von Alex", Place()); // Alex owns a base of this name

        owner.Locale = "de";
        server.RenameBaseForTest(owner, "Dragon's Base"); // nobody called Dragon owns it
        Assert.Equal("Dragon's Base", transport.To<BaseList>(owner).Last().Bases.Single().Name);
        Assert.Equal("Dragon's Base", transport.To<StarMapData>(owner).Last().MyBases.Single().Name);
        reader.State.NpcMemory["test|settler"].Place = "Dragon's Base";
        Assert.Equal("Dragon's Base", Place());

        // A player's own default name stays readable for them after the base is gone (a stored home spawn, say).
        reader.State.NpcMemory["test|settler"].Place = "Marie's Base";
        Assert.Equal("Basis von Marie", Place());
    }

    [Fact]
    public void AWreckOnAPlanet_IsNamedInThePlayersLanguage()
    {
        for (int seed = 1; seed <= 60; seed++)
        {
            var (server, _) = Boot("coined_wreck_" + seed, seed, wrecks: true);
            if (!server.HasWreck)
            {
                Close();
                continue;
            }

            var p = server.AddLocalPlayer("Alex");
            server.Metadata.RevealedPois.Add(server.ActiveLocationId + "|wreck"); // a villager has told of it
            var (key, id) = CoinedNames.SplitWreck(server.WreckName)!.Value;
            foreach (string language in new[] { "en", "de", "ja" })
            {
                p.Locale = language;
                string shown = Assert.Single(server.PlanetPoisForTest("Alex"), poi => poi.Type == "wreck").Name;
                Assert.Equal(TestLocales.Load(language)[key].Replace("{id}", id), shown);
                Assert.Equal(language == "en", shown == server.WreckName);
            }

            return;
        }

        Assert.Fail("No wreck on 'rocky' across 60 seeds.");
    }

    public static TheoryData<string> Languages()
    {
        var data = new TheoryData<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(TestPaths.DataDir(), "locales"), "*.json"))
        {
            data.Add(Path.GetFileNameWithoutExtension(file));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryLanguage_HasTheNames_AndTheGateOfTheFence(string language)
    {
        var texts = TestLocales.Load(language);
        Assert.Contains("{name}", texts[CoinedNames.BaseKey], StringComparison.Ordinal);
        foreach (string key in new[] { CoinedNames.WreckKey, CoinedNames.AlienWreckKey, CoinedNames.GuardianWreckKey })
        {
            Assert.Contains("{id}", texts[key], StringComparison.Ordinal);
        }

        // The gate names its fence and both texts send a house builder to the two doors; no text uses the old name.
        string gate = texts["item.energy_gate.name"];
        Assert.Equal(gate, texts["block.energy_gate.name"]);
        foreach (string key in new[] { "item.energy_fence.desc", "block.energy_fence.desc" })
        {
            Assert.DoesNotContain("Energy Gate", texts[key], StringComparison.Ordinal);
        }

        if (language is "en" or "de")
        {
            Assert.Contains(texts["item.energy_fence.name"], gate, StringComparison.Ordinal);
            foreach (string key in new[] { "item.energy_gate.desc", "block.energy_gate.desc" })
            {
                Assert.Contains(texts["item.door_slide.name"], texts[key], StringComparison.OrdinalIgnoreCase);
                Assert.Contains(texts["item.door_energy.name"], texts[key], StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
