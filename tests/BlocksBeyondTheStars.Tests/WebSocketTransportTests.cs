// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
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
/// The browser gateway over real sockets on 127.0.0.1: join and chunk streaming, the accept loop surviving a faulting
/// request (#417), the connection cap and the handshake window (#424), and the listener's start retry (#1707).
/// <para>In <see cref="RealTimeSensitiveCollection"/> (#4177). The four socket tests were marked <c>Slow</c> since #536
/// because xunit's queue, not the gateway, set their wall time (22 ms of work billed at 132 s) — which kept them off
/// every pull request and still left them exposed: a connect that resumes minutes later finds its connection reaped by
/// the handshake window. In the collection each of them takes its own time.</para>
/// </summary>
[Collection(RealTimeSensitiveCollection.Name)]
public sealed class WebSocketTransportTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public WebSocketTransportTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_ws_" + Guid.NewGuid().ToString("N"));
        _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    }

    [Fact]
    public async Task WebSocketTransport_JoinsAndStreamsChunksAsync()
    {
        int port = FreeTcpPort();
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "browser"));
        using var transport = new WebSocketServerTransport("127.0.0.1");
        var config = new ServerConfig
        {
            WorldName = "browser",
            GameplayPort = port,
            Seed = 11,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            ViewDistanceChunks = 1,
            ChunkStreamPerTick = 8,
        };

        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();

        // The gateway runs its default 15 s handshake window here: the join below has to follow the connect at once.
        using var ws = new ClientWebSocket();
        await RealTimeSensitiveCollection.NoQueueWaitAsync(
            () => ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/"), CancellationToken.None));
        using var receiveCts = new CancellationTokenSource();
        var received = new ConcurrentQueue<byte[]>();
        var receiveTask = ReceiveLoopAsync(ws, received, receiveCts.Token);

        try
        {
            await ws.SendAsync(NetCodec.EncodeJson(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "BrowserPilot", ViewDistanceChunks = 1 }),
                WebSocketMessageType.Binary, true, CancellationToken.None);

            bool joined = false;
            bool receivedChunk = false;
            for (int i = 0; i < 160 && (!joined || !receivedChunk); i++)
            {
                server.Tick(0.1);
                while (received.TryDequeue(out var payload))
                {
                    switch (NetCodec.Decode(payload))
                    {
                        case JoinAccepted:
                            joined = true;
                            break;
                        case ChunkDataMessage:
                            receivedChunk = true;
                            break;
                    }
                }

                await Task.Delay(25);
            }

            Assert.True(joined, "Browser WebSocket clients should complete the join handshake.");
            Assert.True(receivedChunk, "Browser WebSocket clients should receive authoritative world chunks.");
        }
        finally
        {
            await receiveCts.CancelAsync();
            ws.Abort();
            await Task.WhenAny(receiveTask, Task.Delay(500));
            server.Stop();
        }
    }

    [Fact]
    public void NetCodec_TryConvertToJsonPayload_DropsMalformedPayloads()
    {
        Assert.False(NetCodec.TryConvertToJsonPayload(new byte[] { 254, 1, 2, 3 }, out var converted));
        Assert.Empty(converted);
    }

    [Fact]
    public void NetCodec_Decode_DropsOversizedJsonPayloads()
    {
        var payload = new byte[NetCodec.MaxJsonPayloadBytes + 1];
        payload[0] = 255;

        Assert.Null(NetCodec.Decode(payload));
    }

    [Fact]
    public async Task Gateway_AcceptLoop_SurvivesAFaultingRequestAsync()
    {
        int port = FreeTcpPort();
        using var transport = new WebSocketServerTransport("127.0.0.1");
        // A throwing status provider faults request handling exactly where a client resetting the
        // connection mid-response write would — one bad /status poll must never end the accept loop (#417).
        transport.StatusJsonProvider = () => throw new InvalidOperationException("status snapshot failed (simulated)");
        transport.Start(port);

        using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(5) };

        // No keep-alive: on Linux (managed HttpListener) an idle connection is only reaped after the
        // listener's 2-minute idle timeout, and Dispose() below waits for that drain — the test body
        // takes milliseconds, but the CI runs measured it at ~126 s and it blew the fast-tier duration
        // budget on every PR. Windows (http.sys) never showed it. Closing each connection keeps the
        // shutdown immediate without changing what this test covers.
        http.DefaultRequestHeaders.ConnectionClose = true;

        // The faulted request must come back as a real 500, not a connection reset. That is the fix for
        // #536: the accept loop used to Abort() the response, which left the connection for the listener's
        // 2-minute idle sweep and dragged this test to 180-212 s. A clean close frees it immediately, so
        // asserting the status code here is also what pins the teardown behaviour.
        using (var faulted = await RealTimeSensitiveCollection.NoQueueWaitAsync(() => http.GetAsync($"http://127.0.0.1:{port}/status")))
        {
            Assert.Equal(HttpStatusCode.InternalServerError, faulted.StatusCode);
        }

        // The accept loop must still be alive: the next client gets a normal answer.
        using var ok = await http.GetAsync($"http://127.0.0.1:{port}/healthz");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task Gateway_RejectsConnectionsBeyondTheCapAsync()
    {
        int port = FreeTcpPort();

        // ws1/ws2 never send, so the gateway reaps them as slow-loris idlers once the handshake window is over — and a
        // third connect that comes after that is accepted ("no exception was thrown", failed that way 2026-07-27 with
        // the default 15 s window, when the connects resumed minutes apart in xunit's queue). The collection is what
        // keeps the three connects together now (#4177); the long window only says that this test is about the
        // connection CAP — the handshake window has its own test right below.
        using var transport = new WebSocketServerTransport("127.0.0.1", maxConnections: 2,
            handshakeTimeout: TimeSpan.FromMinutes(10));
        transport.Start(port);

        using var ws1 = new ClientWebSocket();
        using var ws2 = new ClientWebSocket();
        await RealTimeSensitiveCollection.NoQueueWaitAsync(
            () => ws1.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/"), CancellationToken.None));
        await RealTimeSensitiveCollection.NoQueueWaitAsync(
            () => ws2.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/"), CancellationToken.None));

        // #424 S9: connection 3 must be refused BEFORE the upgrade — an idler flood would otherwise hold
        // a socket + receive task + buffers each without ever counting against MaxPlayers.
        using var ws3 = new ClientWebSocket();
        await Assert.ThrowsAsync<WebSocketException>(
            () => ws3.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/"), CancellationToken.None));

        ws1.Abort();
        ws2.Abort();
    }

    [Fact]
    public async Task Gateway_DropsAConnectionThatNeverSendsAsync()
    {
        int port = FreeTcpPort();
        using var transport = new WebSocketServerTransport("127.0.0.1", handshakeTimeout: TimeSpan.FromMilliseconds(500));
        transport.Start(port);

        // A slow-loris connection: upgrade completes but no message ever follows. The server must close
        // it once the handshake window expires (#424 S9) instead of parking a receive task forever.
        using var ws = new ClientWebSocket();
        await RealTimeSensitiveCollection.NoQueueWaitAsync(
            () => ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/"), CancellationToken.None));

        var buffer = new byte[256];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        bool closedByServer;
        try
        {
            var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
            closedByServer = result.MessageType == WebSocketMessageType.Close;
        }
        catch (WebSocketException)
        {
            closedByServer = true; // an abortive teardown counts too — the connection is gone either way
        }

        Assert.True(closedByServer, "an idle pre-join connection must be dropped after the handshake window");
    }

    private static async Task ReceiveLoopAsync(ClientWebSocket ws, ConcurrentQueue<byte[]> received, CancellationToken token)
    {
        var buffer = new byte[16 * 1024];
        try
        {
            while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await ws.ReceiveAsync(buffer, token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    await ms.WriteAsync(buffer.AsMemory(0, result.Count), token);
                }
                while (!result.EndOfMessage);

                received.Enqueue(ms.ToArray());
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
    }

    /// <summary>#1707: the managed HttpListener used off Windows races itself at bind time and throws an
    /// ArgumentNullException out of Start(). It ran unguarded straight out of Main, so a lost coin flip killed
    /// the container — five crash reports from one hosted world in a single night. A transient failure is
    /// retried instead.</summary>
    [Fact]
    public void Start_RetriesATransientListenerFailure()
    {
        using var transport = new WebSocketServerTransport("127.0.0.1");
        int attempts = 0;
        transport.StartListenerForTest = () =>
        {
            if (++attempts == 1)
            {
                SimulateMonitorEnterRace(null);
            }
        };

        transport.Start(FreeTcpPort());

        Assert.Equal(2, attempts); // failed once, came up on the retry
    }

    /// <summary>What the listener's own bind race surfaces as: Monitor.Enter on a lock object the
    /// HttpEndPointListener constructor has not assigned yet.</summary>
    private static void SimulateMonitorEnterRace(object? lockObject)
        => throw new ArgumentNullException(nameof(lockObject));

    /// <summary>…but a port that is genuinely unusable must still fail loudly rather than be swallowed: the
    /// retry budget is for a race, not for a real bind error.</summary>
    [Fact]
    public void Start_StillThrows_WhenEveryAttemptFails()
    {
        using var transport = new WebSocketServerTransport("127.0.0.1");
        int attempts = 0;
        transport.StartListenerForTest = () =>
        {
            attempts++;
            throw new HttpListenerException(48, "address already in use");
        };

        Assert.Throws<HttpListenerException>(() => transport.Start(FreeTcpPort()));
        Assert.True(attempts > 1, "the retry budget should have been spent before giving up");
    }

    private static int FreeTcpPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }
}
