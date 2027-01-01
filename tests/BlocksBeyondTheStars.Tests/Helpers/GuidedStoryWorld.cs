// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A world for the story's side of the guided path (#4860): players join with the real message, choose with the real
/// intent, and time only passes when a test says so. Without the training unless the test wants it, so a player's story starts
/// at the join. The world's default is "free"; <see cref="Join"/> switches the path on.</summary>
internal sealed class GuidedStoryWorld : IDisposable
{
    public const string Vega = StoryRegistry.DefaultStoryId;
    public const string Training = SvGameServer.OfficialTutorialPackId;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_guided_story_" + Guid.NewGuid().ToString("N"));
    private readonly Action<ServerConfig>? _configure;
    private SqliteWorldRepository _repo = null!;

    public GuidedStoryWorld(Action<ServerConfig>? configure = null, GameContent? content = null)
    {
        _configure = configure;
        Content = content ?? TestContent.Shared;
        Open();
    }

    public GameContent Content { get; }

    public SvGameServer Server { get; private set; } = null!;

    public RecordingTransport Transport { get; private set; } = null!;

    public void Dispose()
    {
        _repo.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private void Open()
    {
        var config = new ServerConfig
        {
            WorldName = "w",
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            MaxPlayers = 6,
            PlaceStarterShip = false,
        }.Lean();
        config.Rules.TutorialPolicy = TutorialPolicy.Off;
        _configure?.Invoke(config);
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "w"));
        Transport = new RecordingTransport();
        Server = new SvGameServer(config, Content, Transport, _repo);
        Server.Start();
    }

    /// <summary>The server stops and starts again on the same save; after a <paramref name="crash"/> with what it had written by
    /// then.</summary>
    public void Restart(bool crash = false)
    {
        if (!crash)
        {
            Server.Stop();
        }

        _repo.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Open();
    }

    /// <summary>A player of this build. <paramref name="path"/> false = a client from before the path, <paramref name="steps"/>
    /// false = one from before the later texts of the line (v2027.1.1).</summary>
    public PlayerSession Join(int conn, string name, bool guided = true, bool path = true, bool steps = true)
    {
        var features = new List<string> { ClientFeatures.Packs1, ClientFeatures.Cutscenes1, ClientFeatures.Choices1, ClientFeatures.Goals1 };
        if (path)
        {
            features.Add(ClientFeatures.Path1);
        }

        if (path && steps)
        {
            features.Add(ClientFeatures.Goals2);
        }

        Deliver(conn, new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = name, Features = features.ToArray() });
        var p = Server.Sessions[conn];
        p.Throttles.MsgBudget = 60;
        if (guided && path)
        {
            Choose(p, true);
        }

        return p;
    }

    public void Deliver(int conn, object message) => Server.HandlePayloadForTest(conn, NetCodec.Encode(message));

    public void Choose(PlayerSession p, bool guided)
        => Story(p, new StoryPackIntent { PackId = Training, Action = guided ? StoryPackActions.PathGuided : StoryPackActions.PathFree });

    public void Story(PlayerSession p, StoryPackIntent intent)
    {
        p.Throttles.MsgBudget = 60;
        Deliver(p.ConnectionId, intent);
    }

    /// <summary>The world's story goes on until this chapter runs.</summary>
    public void Reach(string chapter)
    {
        int beat = Content.Stories[Vega].Chapters.Single(c => c.Id == chapter).FromBeat;
        for (int i = 0; i < 400 && Server.StorySnapshot.BeatsRevealed <= beat; i++)
        {
            Server.AdminAdvanceStory(1);
        }

        Assert.True(Server.StorySnapshot.BeatsRevealed > beat, chapter);
    }

    /// <summary>Every scene is over, then the story's passes run a few times with quiet in between.</summary>
    public void Settle(PlayerSession p, int rounds = 6)
    {
        for (int i = 0; i < 60 && (i < 4 || p.Story.CutsceneQueue.Count > 0); i++)
        {
            Server.AdvanceUptimeForTest(SvGameServer.CutsceneCooldownSeconds);
            Server.TickCutscenesForTest(p);
        }

        Assert.Empty(p.Story.CutsceneQueue);
        for (int i = 0; i < rounds; i++)
        {
            Server.AdvanceUptimeForTest(SvGameServer.BesideMissionQuietSeconds + 1.0);
            Pass(p);
        }
    }

    /// <summary>One second of the story's passes, in the server's order.</summary>
    public void Pass(PlayerSession p)
    {
        Server.TickGuidedPathStoryForTest(p);
        Server.TickStoryLeadsForTest(p);
        Server.TickStoryMissionsForTest(p);
    }

    /// <summary>The player plays on for this long: they look around, every second the packs and the path get their pass.</summary>
    public void Play(PlayerSession p, int seconds)
    {
        for (int i = 0; i < seconds; i++)
        {
            p.State.Yaw = (p.State.Yaw + 1f) % 360f;
            Server.AdvanceUptimeForTest(1.0);
            Server.TickStoryPacksForTest(p);
            Server.TickGuidedPathStoryForTest(p);
        }
    }

    public void Event(PlayerSession p, string key, string arg = "")
    {
        Server.RaiseGameEventForTest(p, key, arg);
        Pass(p);
    }

    public void SkipMission(PlayerSession p, string mission)
        => Story(p, new StoryPackIntent { PackId = Vega, Action = StoryPackActions.SkipChapter, ChapterId = mission });

    public static bool Done(PlayerSession p, string mission) => p.State.Milestones.Contains(StoryPackKeys.ChapterDone(Vega, mission));

    public static bool Skipped(PlayerSession p, string mission) => p.State.Milestones.Contains(StoryPackKeys.ChapterSkipped(Vega, mission));

    /// <summary>The orders and missions that run for the player.</summary>
    public IReadOnlyList<string> Running(PlayerSession p) => Server.RunningMissionsForTest(p);

    /// <summary>The blueprint toasts the player got, in order.</summary>
    public List<string> GiftToasts(PlayerSession p)
        => Transport.TextsTo(p).Where(x => x.StartsWith("VEGA gives you a blueprint", StringComparison.Ordinal)).ToList();

    public List<string> RewardToasts(PlayerSession p)
        => Transport.TextsTo(p).Where(x => x.StartsWith("VEGA has put something aside", StringComparison.Ordinal)).ToList();

    public GuidedPathState State(PlayerSession p) => Server.GuidedPathForTest.StateOf(p);

    public static int Count(PlayerSession p, string item)
        => p.State.Inventory.CountOf(item) + (p.Ships.TryGetValue(p.ActiveShipId, out var ship) ? ship.Cargo.CountOf(item) : 0);

    /// <summary>Not one free slot in the backpack and the hold.</summary>
    public static void FillEverything(PlayerSession p)
    {
        Fill(p.State.Inventory);
        if (p.Ships.TryGetValue(p.ActiveShipId, out var ship))
        {
            Fill(ship.Cargo);
        }
    }

    public static void Fill(Inventory inventory)
    {
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            inventory.SetSlot(i, new ItemStack("stone", 1024));
        }
    }
}
