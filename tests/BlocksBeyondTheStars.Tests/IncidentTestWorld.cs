// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Story;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The quiet world the random mini event tests (#4152) run in: rocky, no world story, no tutorial, no machines, animals or
/// robbers, free flight — so nothing but the condition a test sets up keeps an incident from starting. Not a test class.
/// </summary>
internal sealed class IncidentTestWorld : IDisposable
{
    /// <summary>The shipped content, loaded once for every incident test.</summary>
    private static readonly Lazy<GameContent> Shipped = new(() => TestContent.Shared);

    private readonly string _root;
    private readonly SqliteWorldRepository _repo;

    public IncidentTestWorld(string name, Action<ServerConfig>? configure = null)
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_incident_" + Guid.NewGuid().ToString("N"));
        Transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 4152,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            MaxPlayers = 6,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceWrecks = false,
            PlaceBanditCamps = false,
        };
        config.Rules.TutorialPolicy = TutorialPolicy.Off;
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        config.Rules.PlanetEnemies = AlienActivity.Off;
        config.Rules.CreatureAbundance = AlienActivity.Off;
        config.Rules.Bandits = AlienActivity.Off;
        config.Rules.AlienUfos = AlienActivity.Off;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        config.Rules.FreeSpaceFlight = true;
        configure?.Invoke(config);
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        Server = new SvGameServer(config, Shipped.Value, Transport, _repo);
        Server.Start();
        Server.SetSickShareForTest(0); // nobody has a cold unless the test is about it (SickDayTests)
    }

    public SvGameServer Server { get; }

    public RecordingTransport Transport { get; }

    public static GameContent Content => Shipped.Value;

    /// <summary>A player on foot on the start body, with a client that draws VEGA's buttons (unless
    /// <paramref name="choices"/> is false); the clock moved on past every quiet window of the join.</summary>
    public PlayerSession OnFoot(string name, bool choices = true)
    {
        var s = Server.AddLocalPlayer(name);
        s.State.AboardShip = false;
        if (choices)
        {
            s.ClientFeatures.Add(ClientFeatures.Choices1);
        }

        Server.AdvanceUptimeForTest(1000);
        return s;
    }

    /// <summary>The player takes off into a flight over the start body.</summary>
    public void Fly(PlayerSession s)
    {
        s.State.AboardShip = true;
        Server.EnterSpace(s.State.PlayerId);
        Server.ShipMove(s.State.PlayerId, 0f, 0f, 0f);
    }

    /// <summary>Sends a message as the client would.</summary>
    public void Deliver(PlayerSession s, object message) => Server.HandlePayloadForTest(s.ConnectionId, NetCodec.Encode(message));

    public void Dispose()
    {
        try
        {
            Server.Stop();
        }
        finally
        {
            _repo.Dispose();
            try
            {
                Directory.Delete(_root, recursive: true);
            }
            catch (IOException)
            {
                // a temp folder the OS still holds — the next run uses a new one
            }
        }
    }
}

/// <summary>A test-only incident handler that records what the director hands it (#4152).</summary>
internal sealed class IncidentProbe
{
    public List<(PlayerSession Who, string Choice)> Choices { get; } = new();

    public List<(PlayerSession Who, bool Skipped)> Minigames { get; } = new();

    public List<bool> Ends { get; } = new();

    public int Ticks { get; set; }

    /// <summary>A handler whose start runs <paramref name="start"/> (true = started) and that records everything else.</summary>
    public IncidentHandler Handler(Func<PlayerSession, Incident, bool> start) => new(start)
    {
        Choice = (_, who, choice) => Choices.Add((who, choice)),
        MinigameDone = (_, who, skipped) => Minigames.Add((who, skipped)),
        End = (_, completed) => Ends.Add(completed),
        Tick = _ => Ticks++,
    };

    /// <summary>A plain test definition (any place, a few minutes, one knowledge point).</summary>
    public static IncidentDefinition Definition(string key = "test_probe")
        => new() { Key = key, Where = IncidentDefinition.WhereAny, Weight = 1, LifetimeSeconds = 300, Knowledge = 1 };
}
