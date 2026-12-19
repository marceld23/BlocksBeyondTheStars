// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// 12-player smoke test for the raised multiplayer cap (default <see cref="ServerConfig.MaxPlayers"/> = 12).
/// Locks in the two parts of that change against the REAL authoritative server:
///   1. landing-pad supply scales to the cap, so 12 players each get their OWN pad (no pad-0 clustering) under
///      the default-on <see cref="GameRules.PersonalLandingZones"/> rule, and
///   2. the join cap rejects the 13th player once 12 are online.
/// </summary>
public sealed class MaxPlayersTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public MaxPlayersTests()
    {
        _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bbts_maxp_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    private SvGameServer NewServer(string tag, LoopbackLink link, int maxPlayers = 12, long seed = 1)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, tag));
        var config = new ServerConfig
        {
            WorldName = tag,
            Seed = seed,
            StartPlanet = "rocky",       // a full-size planet: pad supply is floored to MaxPlayers
            AutoSaveIntervalMinutes = 9999,
            MaxPlayers = maxPlayers,
            PlaceStarterShip = false,
        }.Lean();
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(link), repo);
        server.Start();
        _repos.Add(repo);
        return server;
    }

    private readonly List<SqliteWorldRepository> _repos = new();

    [Fact]
    public void DefaultMaxPlayers_IsTwelve()
    {
        // Guards the default bump (4 -> 12). A new self-hosted world allows 12 without any config.
        Assert.Equal(12, new ServerConfig().Lean().MaxPlayers);
    }

    [Fact]
    public void TwelvePlayers_EachClaimTheirOwnLandingPad_OnAFullPlanet()
    {
        var server = NewServer("pads12", new LoopbackLink());
        var players = new List<PlayerSession>();
        for (int i = 0; i < 12; i++)
        {
            players.Add(server.AddLocalPlayer("P" + i));
        }

        // The pad floor (PadCountFor) scales a full-size planet's supply up to the player cap, so a full
        // 12-player server never runs out of pads.
        Assert.True(server.LandingPadCount >= 12,
            $"a full planet must offer at least one pad per player (got {server.LandingPadCount} for 12 players).");

        // Each player lands and claims the first free pad, exactly like a real touchdown (holding it via
        // AssignedPadIndex, which is how live occupancy is tracked). No two may land on the same pad.
        var claimed = new List<int>();
        foreach (var p in players)
        {
            var (chosen, reason) = server.TryClaimPadForTest(p, -1);
            Assert.True(chosen >= 0, $"{p.State.Name} found no free pad: '{reason}'.");
            p.AssignedPadIndex = chosen; // hold the pad, as a landed player does
            claimed.Add(chosen);
        }

        Assert.Equal(12, claimed.Distinct().Count()); // every player got their OWN pad — no clustering on pad 0
    }

    /// <summary>#4494: a body's pad count follows the pads the save pinned (#1989), not the player cap of the current start.
    /// A world hosted for friends (cap 16) and continued alone (cap 1) keeps every pinned pad claimable, and a world started
    /// alone and hosted later advertises no pad that does not exist.</summary>
    [Fact]
    public void APinnedBody_KeepsItsPadCount_WhenThePlayerCapChanges()
    {
        int alone = RestartWithAnotherCap("pads_alone_then_hosted", firstCap: 1, laterCap: 16);
        Assert.True(alone < 16, $"the start planet must roll fewer than 16 pads, or this test proves nothing (rolled {alone}).");

        int hosted = RestartWithAnotherCap("pads_hosted_then_alone", firstCap: 16, laterCap: 1);
        Assert.Equal(16, hosted); // the floor of the first start, pinned with the ground
    }

    /// <summary>A seed whose start planet rolls fewer than 16 pads (seed 1 rolls exactly 16).</summary>
    private const long PadSeed = 4494;

    /// <summary>Starts a fresh save under <paramref name="firstCap"/>, restarts it under <paramref name="laterCap"/> and checks
    /// that both starts count exactly the pinned pads. Returns that count.</summary>
    private int RestartWithAnotherCap(string tag, int firstCap, int laterCap)
    {
        var first = NewServer(tag, new LoopbackLink(), firstCap, PadSeed);
        string body = first.ActiveLocationId;
        int pinned = first.LandingPadCount;
        Assert.Equal(pinned, first.PadCountForTest(body));
        first.Stop();
        _repos[^1].Dispose();

        var later = NewServer(tag, new LoopbackLink(), laterCap, PadSeed);
        try
        {
            Assert.Equal(body, later.ActiveLocationId);
            Assert.Equal(pinned, later.LandingPadCount);       // the pin holds the ground (#1989)
            Assert.Equal(pinned, later.PadCountForTest(body)); // and the count the claims and the star map use follows it
            Assert.Equal(pinned, later.FreePadsForTest(body));
            return pinned;
        }
        finally
        {
            later.Stop();
        }
    }

    [Fact]
    public void ThirteenthPlayer_IsRejectedAsFull_WhenTwelveAreOnline()
    {
        var link = new LoopbackLink();
        var server = NewServer("full13", link);

        // Bring twelve players online (each session is Joined == true, which is what the cap counts).
        for (int i = 0; i < 12; i++)
        {
            server.AddLocalPlayer("P" + i);
        }

        // A thirteenth player attempts a REAL join through the transport — it must be refused as full.
        JoinAccepted? accepted = null;
        JoinRejected? rejected = null;
        var client = new LoopbackClientTransport(link);
        client.PayloadReceived += payload =>
        {
            switch (NetCodec.Decode(payload))
            {
                case JoinAccepted a: accepted = a; break;
                case JoinRejected r: rejected = r; break;
            }
        };

        client.Connect("loopback", 0);
        client.Send(NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "P13" }), DeliveryMode.ReliableOrdered);
        for (int i = 0; i < 25 && accepted is null && rejected is null; i++)
        {
            server.Tick(0.1);
            client.Poll();
        }

        Assert.Null(accepted);
        Assert.NotNull(rejected);
        Assert.Contains("full", rejected!.Reason, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var r in _repos)
            {
                r.Dispose();
            }

            if (System.IO.Directory.Exists(_root)) System.IO.Directory.Delete(_root, recursive: true);
        }
        catch { }
    }
}
