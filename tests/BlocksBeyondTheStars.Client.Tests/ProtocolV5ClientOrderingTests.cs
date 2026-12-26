// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#1534 (protocol v5): chunks and block changes arrive on their own transport channel, so the client
/// orders them against JoinAccepted / WorldReset by WorldId — held before the join, and after a world switch either
/// early ground for a world still to come or a leftover of one just left (<see cref="WorldStreamOrder"/>, #4670).</summary>
public sealed class ProtocolV5ClientOrderingTests
{
    // #2222: the client only accepts a world whose block palette is its own — client and JoinAccepted name the same one.
    private const string Palette = "test-palette";

    /// <summary>An in-memory client transport: the test hands it server payloads in any order it likes.</summary>
    private sealed class ScriptedClientTransport : IClientTransport
    {
        public event Action? Connected;
        public event Action? Disconnected;
        public event Action<byte[]>? PayloadReceived;

        public void Connect(string host, int port) => Connected?.Invoke();

        public void Send(byte[] payload, DeliveryMode mode)
        {
        }

        public void Poll()
        {
        }

        public void Disconnect() => Disconnected?.Invoke();

        public void Dispose()
        {
        }

        public void Deliver(object message) => PayloadReceived?.Invoke(NetCodec.Encode(message));
    }

    private static ChunkDataMessage Chunk(int worldId, int cx, ushort block = 0)
    {
        var blocks = new ushort[WorldConstants.BlocksPerChunk];
        Array.Fill(blocks, block);
        return new() { Cx = cx, Cy = 0, Cz = 0, WorldId = worldId, Blocks = blocks };
    }

    [Fact]
    public void WorldStream_ArrivingBeforeJoinAccepted_IsReplayedAfterIt()
    {
        var transport = new ScriptedClientTransport();
        var client = new NetworkClient(transport) { ContentFingerprint = Palette };
        var order = new List<string>();
        client.JoinAccepted += _ => order.Add("join");
        client.ChunkReceived += c => order.Add("chunk" + c.Cx);
        client.BlockChanged += b => order.Add("block" + b.X);

        transport.Deliver(Chunk(worldId: 1, cx: 7));
        transport.Deliver(new BlockChanged { X = 3, WorldId = 1 });
        client.Poll();
        Assert.Empty(order); // held: nothing dispatched before the join

        transport.Deliver(new JoinAccepted { WorldId = 1, ContentFingerprint = Palette });
        client.Poll();

        Assert.Equal(new[] { "join", "chunk7", "block3" }, order);
        Assert.Equal(1, client.CurrentWorldId);
    }

    [Fact]
    public void WorldStream_OfTheWorldJustLeft_IsDropped()
    {
        var transport = new ScriptedClientTransport();
        var client = new NetworkClient(transport) { ContentFingerprint = Palette };
        var chunks = new List<int>();
        client.ChunkReceived += c => chunks.Add(c.Cx);

        transport.Deliver(new JoinAccepted { WorldId = 1, ContentFingerprint = Palette });
        transport.Deliver(Chunk(1, 1));
        transport.Deliver(new WorldReset { WorldId = 2 });
        transport.Deliver(Chunk(1, 99)); // a straggler from world 1, still draining on its channel
        transport.Deliver(Chunk(2, 2));
        client.Poll();

        Assert.Equal(new[] { 1, 2 }, chunks);
        Assert.Equal(2, client.CurrentWorldId);
        Assert.Equal(0, client.PendingFutureWorldMessages);
    }

    [Fact]
    public void WorldStream_OfAnUnannouncedWorld_WaitsForItsWorldReset()
    {
        var transport = new ScriptedClientTransport();
        var client = new NetworkClient(transport) { ContentFingerprint = Palette };
        var order = new List<string>();
        client.ChunkReceived += c => order.Add("chunk" + c.Cx);
        client.BlockChanged += b => order.Add("block" + b.X);
        client.WorldResetReceived += _ => order.Add("reset");

        transport.Deliver(new JoinAccepted { WorldId = 1, ContentFingerprint = Palette });
        transport.Deliver(Chunk(2, 5));                       // the new world's stream overtook its WorldReset
        transport.Deliver(new BlockChanged { X = 9, WorldId = 2 });
        client.Poll();
        Assert.Empty(order);
        Assert.Equal(2, client.PendingFutureWorldMessages);

        transport.Deliver(new WorldReset { WorldId = 2 });
        client.Poll();

        Assert.Equal(new[] { "reset", "chunk5", "block9" }, order);
        Assert.Equal(0, client.PendingFutureWorldMessages);
    }

    /// <summary>#4670: the WorldId belongs to the place, so on A → B → A the first ground of the second visit carries the
    /// number of the world just left. It overtakes the WorldReset like any other and must not be lost: the server counts it
    /// as sent.</summary>
    [Fact]
    public void WorldStream_OfTheWorldLeftBefore_IsKeptForTheWayBack()
    {
        var (transport, client, order) = Joined(worldId: 1);
        transport.Deliver(new WorldReset { WorldId = 2 });
        transport.Deliver(Chunk(2, 20));
        transport.Deliver(Chunk(1, 37));                      // the arrival chunk overtook its WorldReset
        transport.Deliver(new BlockChanged { X = 9, WorldId = 1 });
        client.Poll();
        Assert.Equal(new[] { "reset2", "chunk20" }, order);   // not in B

        transport.Deliver(new WorldReset { WorldId = 1 });
        transport.Deliver(Chunk(1, 38));
        client.Poll();

        Assert.Equal(new[] { "reset2", "chunk20", "reset1", "chunk37", "block9", "chunk38" }, order);
        Assert.Equal(0, client.PendingFutureWorldMessages);
    }

    /// <summary>The other side of #4670: ground of the first visit that arrives late looks the same. The first message of B
    /// proves it was sent before the journey — it never comes back, however soon the player returns.</summary>
    [Fact]
    public void WorldStream_LeftoversOfTheFirstVisit_NeverComeBack()
    {
        var (transport, client, order) = Joined(worldId: 1);
        transport.Deliver(new WorldReset { WorldId = 2 });
        transport.Deliver(Chunk(1, 99));                      // still draining from before the journey
        transport.Deliver(new BlockChanged { X = 99, WorldId = 1 });
        transport.Deliver(Chunk(2, 20));
        transport.Deliver(Chunk(1, 37));                      // and this one is early
        transport.Deliver(new WorldReset { WorldId = 1 });
        client.Poll();

        Assert.Equal(new[] { "reset2", "chunk20", "reset1", "chunk37" }, order);
    }

    /// <summary>B was left again before it sent anything, so nothing tells a leftover from early ground. Then the order does
    /// it: the old piece comes first, and whatever the server sent since replaces it.</summary>
    [Fact]
    public void WorldStream_AnOldPiece_NeverFollowsANewerOne()
    {
        var (transport, client, order) = Joined(worldId: 1);
        var ground = new Dictionary<int, ushort>();
        client.ChunkReceived += c => ground[c.Cx] = c.Blocks[0];

        transport.Deliver(new WorldReset { WorldId = 2 });
        transport.Deliver(Chunk(1, 5, block: 11));            // before the journey
        transport.Deliver(Chunk(1, 6, block: 11));
        transport.Deliver(Chunk(1, 5, block: 22));            // the second visit, early: dug out in between
        transport.Deliver(new WorldReset { WorldId = 1 });
        transport.Deliver(Chunk(1, 6, block: 22));            // the second visit, in time
        client.Poll();

        Assert.Equal(new[] { "reset2", "reset1", "chunk5", "chunk6", "chunk5", "chunk6" }, order);
        Assert.Equal(22, ground[5]);
        Assert.Equal(22, ground[6]);
    }

    [Fact]
    public void WorldStream_OfTheWorldLeftBefore_IsDroppedWhenAnotherWorldIsAnnounced()
    {
        var (transport, client, order) = Joined(worldId: 1);
        transport.Deliver(new WorldReset { WorldId = 2 });
        transport.Deliver(Chunk(1, 99));
        transport.Deliver(new WorldReset { WorldId = 3 });
        client.Poll();
        Assert.Equal(0, client.PendingFutureWorldMessages);

        transport.Deliver(new WorldReset { WorldId = 1 });
        client.Poll();
        Assert.Equal(new[] { "reset2", "reset3", "reset1" }, order);
    }

    /// <summary>A pilot who dies in flight above A recovers on A: the same world is announced twice in a row, and its first
    /// ground may be there before the announcement that clears the world.</summary>
    [Fact]
    public void WorldStream_ThatOvertookARepeatedAnnouncement_IsHandedOnAgain()
    {
        var (transport, client, order) = Joined(worldId: 1);
        transport.Deliver(Chunk(1, 37));
        transport.Deliver(new WorldReset { WorldId = 1 });
        transport.Deliver(Chunk(1, 38));
        client.Poll();

        Assert.Equal(new[] { "chunk37", "reset1", "chunk37", "chunk38" }, order);
    }

    private static (ScriptedClientTransport Transport, NetworkClient Client, List<string> Order) Joined(int worldId)
    {
        var transport = new ScriptedClientTransport();
        var client = new NetworkClient(transport) { ContentFingerprint = Palette };
        var order = new List<string>();
        client.ChunkReceived += c => order.Add("chunk" + c.Cx);
        client.BlockChanged += b => order.Add("block" + b.X);
        client.WorldResetReceived += r => order.Add("reset" + r.WorldId);
        transport.Deliver(new JoinAccepted { WorldId = worldId, ContentFingerprint = Palette });
        client.Poll();
        return (transport, client, order);
    }

    [Fact]
    public void WorldStream_WithoutAWorldId_IsAcceptedAsBefore()
    {
        var transport = new ScriptedClientTransport();
        var client = new NetworkClient(transport) { ContentFingerprint = Palette };
        var chunks = new List<int>();
        client.ChunkReceived += c => chunks.Add(c.Cx);

        transport.Deliver(new JoinAccepted { WorldId = 3, ContentFingerprint = Palette });
        transport.Deliver(Chunk(worldId: 0, cx: 4)); // e.g. a path that does not number worlds
        client.Poll();

        Assert.Equal(new[] { 4 }, chunks);
    }

    [Fact]
    public void Disconnect_ResetsTheOrderingState()
    {
        var transport = new ScriptedClientTransport();
        var client = new NetworkClient(transport) { ContentFingerprint = Palette };
        var chunks = new List<int>();
        client.ChunkReceived += c => chunks.Add(c.Cx);

        transport.Connect("x", 1);
        transport.Deliver(new JoinAccepted { WorldId = 1, ContentFingerprint = Palette });
        client.Poll();
        transport.Disconnect();
        Assert.Equal(0, client.CurrentWorldId);

        transport.Deliver(Chunk(1, 8)); // before the next join: held again, not dispatched
        client.Poll();
        Assert.Empty(chunks);
    }
}
