// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A server with pilots in the air over one world (#4795): stone fields to land on, the two steps of a landing, what each
/// client was told, and the same save opened again.</summary>
internal sealed class LandingBench : IDisposable
{
    private readonly IWorldRepository _repo;
    private readonly string _planet;
    private readonly Action<ServerConfig>? _configure;

    public LandingBench(string planet = "varied", Action<ServerConfig>? configure = null, IWorldRepository? repo = null)
    {
        _repo = repo ?? new MemoryWorldRepository(new SaveGamePaths(Path.GetTempPath(), "bbts_landing_" + Guid.NewGuid().ToString("N")));
        _planet = planet;
        _configure = configure;
        Open();
    }

    public SvGameServer Server { get; private set; } = null!;

    public RecordingTransport Wire { get; private set; } = null!;

    public int Around => Server.World.Circumference;

    public int Period => WorldConstants.LatitudePeriodFor(Around);

    /// <summary>A column 60 blocks beside the first pad.</summary>
    public (int X, int Z) Place => (Server.LandingPadForTest(0).X + 60, Server.LandingPadForTest(0).Z);

    private void Open()
    {
        var config = new ServerConfig
        {
            WorldName = "landing",
            Seed = 3,
            StartPlanet = _planet,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
            ViewDistanceChunks = 2,
        }.Lean();
        config.Rules.FreeSpaceFlight = true;
        _configure?.Invoke(config);
        Wire = new RecordingTransport();
        Server = new SvGameServer(config, TestContent.Shared, Wire, _repo);
        Server.Start();
    }

    public void Reopen()
    {
        Server.Stop();
        Open();
    }

    public void Dispose() => _repo.Dispose();

    private static readonly Dictionary<string, BlockId> Ids = new(); // TestContent.Shared compares the whole content at every call

    public static BlockId Block(string key)
    {
        lock (Ids)
        {
            return Ids.TryGetValue(key, out var id) ? id : Ids[key] = TestContent.Shared.GetBlock(key)!.NumericId;
        }
    }

    public void Set(int x, int y, int z, string key, string? owner = null)
        => Server.World.SetBlock(new Vector3i(x, y, z), key.Length == 0 ? BlockId.Air : Block(key), owner: owner ?? string.Empty);

    public ushort At(int x, int y, int z) => Server.World.GetBlock(new Vector3i(x, y, z)).Value;

    /// <summary>A level stone field over the ground with free air above it, in memory like everything
    /// around a pilot; returns the height of its top.</summary>
    public int Field(int cx, int cz, int half, int raise = 1)
    {
        int top = int.MinValue;
        for (int dx = -half; dx <= half; dx += 3)
        {
            for (int dz = -half; dz <= half; dz += 3)
            {
                top = Math.Max(top, Server.SurfaceHeightForTest(cx + dx, cz + dz) + raise);
            }
        }

        for (int dx = -half; dx <= half; dx++)
        {
            for (int dz = -half; dz <= half; dz++)
            {
                for (int y = top - 12; y <= top + 14; y++)
                {
                    Set(cx + dx, y, cz + dz, y <= top ? "stone" : string.Empty);
                }
            }
        }

        Load(cx, cz, half + 16);
        return top;
    }

    public void Hover(PlayerSession who, int x, int z, float y, float speed = 0f) => Server.HoverForTest(who, new Vector3f(x + 0.5f, y, z + 0.5f), speed);

    /// <summary>Lets time pass; the pilots stay where they are.</summary>
    public void Tick(int ticks = 1, double dt = 0.3)
    {
        for (int i = 0; i < ticks; i++)
        {
            foreach (var who in Server.Sessions.Values)
            {
                who.State.Health = 100f;
                who.State.Oxygen = 100f;
            }

            Server.TickForTest(dt);
        }
    }

    public void LandHere(PlayerSession who, int x, int z, bool touchDown = false)
        => Server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(new LandHereIntent { X = x + 0.5f, Z = z + 0.5f, TouchDown = touchDown }));

    public List<T> Told<T>(PlayerSession who) => Wire.Sent.Where(m => m.Conn == who.ConnectionId).Select(m => m.Msg).OfType<T>().ToList();

    /// <summary>Asks to land and waits for the answer.</summary>
    public LandingGuide Ask(PlayerSession who, int x, int z)
    {
        int before = Told<LandingGuide>(who).Count;
        LandHere(who, x, z);
        for (int i = 0; i < 200 && Told<LandingGuide>(who).Count == before; i++)
        {
            Tick(1, 0.1);
        }

        var told = Told<LandingGuide>(who);
        Xunit.Assert.Equal(before + 1, told.Count);
        return told[^1];
    }

    /// <summary>Lands a ship on this column by both steps.</summary>
    public FreeLandingSpot Land(PlayerSession who, int x, int z, int top)
    {
        Hover(who, x, z, top + 20);
        Xunit.Assert.Equal(LandingGuideKinds.Spot, Ask(who, x, z).Kind);
        LandHere(who, x, z, touchDown: true);
        Xunit.Assert.False(who.Flight.Airborne);
        return Xunit.Assert.NotNull(who.AssignedFreeSpot);
    }

    public LandingVerdict Check(PlayerSession who, int x, int z)
    {
        Server.ServeForTest(who);
        return Server.LandingSpotsForTest.Check(who, x, z);
    }

    /// <summary>Brings the ground around a column into memory.</summary>
    public void Load(int x, int z, int radius)
    {
        for (int dx = -radius; dx <= radius; dx += 8)
        {
            for (int dz = -radius; dz <= radius; dz += 8)
            {
                int ground = Server.SurfaceHeightForTest(x + dx, z + dz);
                for (int y = ground - 48; y <= ground + 80; y += 16)
                {
                    Server.World.GetBlock(new Vector3i(x + dx, y, z + dz));
                }
            }
        }
    }
}
