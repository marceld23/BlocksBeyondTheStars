// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Diagnostics;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A server on a memory save with a parked ship for every player, for the tests of flying over a planet (#4790). The
/// players talk to it as a client does: with messages.</summary>
internal sealed class FlightArena : IDisposable
{
    private readonly MemoryWorldRepository _repo = new(new SaveGamePaths(Path.GetTempPath(), "bbts_flight_" + Guid.NewGuid().ToString("N")));
    private ServerConfig _config = new();
    private int _sequence;

    public FlightArena()
    {
        Server = Open();
        Ada = Join("Ada");
        Bea = Join("Bea");
        Home = Ada.CurrentLocationId;
        string system = SystemOf(Home);
        Near = Server.Galaxy.AllBodies().First(b => IsLandable(b) && b.SystemId == system && b.Id != Home).Id;
        Far = Server.Galaxy.AllBodies().First(b => IsLandable(b) && b.SystemId != system).Id;
        Station = Server.Galaxy.AllBodies().First(b => b.Kind == CelestialKind.SpaceStation && b.SystemId == system).Id;
    }

    public SvGameServer Server { get; private set; }

    public RecordingTransport Transport { get; private set; } = new();

    /// <summary>What the server logs: a handler that throws only leaves a line here.</summary>
    public CapturingLogger Log { get; } = new();

    /// <summary>The rules of the running world.</summary>
    public GameRules Rules => _config.Rules;

    public RecordingGameEventListener Events { get; private set; } = new();

    /// <summary>The pilot.</summary>
    public PlayerSession Ada { get; private set; }

    /// <summary>Somebody on the ground of the home body.</summary>
    public PlayerSession Bea { get; }

    public string Home { get; }

    /// <summary>A planet of the home system nobody was ever on.</summary>
    public string Near { get; }

    /// <summary>A planet of another system.</summary>
    public string Far { get; }

    public string Station { get; }

    public void Dispose()
    {
        Transport.Dispose();
        _repo.Dispose();
    }

    public string SystemOf(string bodyId) => Server.Galaxy.FindBody(bodyId)!.SystemId;

    public PlayerSession Join(string name) => Server.AddLocalPlayer(name);

    /// <summary>The server starts again on the same save. <paramref name="crash"/>: without the goodbye — all it has is the last
    /// autosave.</summary>
    public PlayerSession Restart(bool crash)
    {
        if (crash)
        {
            Server.SaveAllForTest();
        }
        else
        {
            Server.Stop();
        }

        Transport = new RecordingTransport();
        Events = new RecordingGameEventListener();
        Server = Open();
        return Ada = Join("Ada");
    }

    /// <summary>The pilot comes back after they left.</summary>
    public PlayerSession JoinAgain() => Ada = Join("Ada");

    /// <summary>A player who comes with the whole greeting of a client.</summary>
    public PlayerSession JoinOverTheNetwork(string name)
    {
        Server.HandlePayloadForTest(77, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = name,
            Features = new[] { ClientFeatures.AtmosphereFlight1 },
        }));
        return Server.Sessions.Values.Single(s => s.State.PlayerId == name);
    }

    /// <summary>What a client sends.</summary>
    public void Say(PlayerSession who, object message) => Server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(message));

    public void Tick(double seconds, double dt = 0.1)
    {
        for (int i = (int)Math.Round(seconds / dt); i > 0; i--)
        {
            Server.Tick(dt);
        }
    }

    /// <summary>Forgets what was said so far.</summary>
    public void Hush()
    {
        Transport.Sent.Clear();
        Events.Events.Clear();
    }

    public void Launch(PlayerSession who)
    {
        Server.ServeForTest(who); // the launch takes the ship under the cursor
        Server.EnterSpace(who.State.PlayerId);
        Assert.True(Server.InSpace(who.State.PlayerId));
        Server.Tick(0.1);
        Hush();
    }

    public void Dive(PlayerSession who, string bodyId, int x = 400, int z = 100)
        => Say(who, new EnterAtmosphereIntent { BodyId = bodyId, X = x, Z = z, Heading = 90f });

    /// <summary>Ticks until the world of a body is there.</summary>
    public void Load(string bodyId) => Until(() => Server.WorldResidentForTest(bodyId));

    /// <summary>Ticks until something is so. A world is calculated beside the ticks, so this waits by the real clock and lets the
    /// server's own clock almost stand.</summary>
    public void Until(Func<bool> so)
    {
        var clock = Stopwatch.StartNew();
        while (!so() && clock.Elapsed < TimeSpan.FromMinutes(2))
        {
            Server.Tick(0.0001);
            Thread.Sleep(1);
        }

        Assert.True(so());
    }

    /// <summary>A whole dive, from the ground of one body into the sky of another.</summary>
    public void FlyOver(PlayerSession who, string bodyId, int x = 400, int z = 100)
    {
        if (!Server.InSpace(who.State.PlayerId))
        {
            Launch(who);
        }

        Server.EnterAtmosphereForTest(who.State.PlayerId, bodyId, x, z);
        Assert.True(who.Flight.Airborne);
        Assert.Equal(bodyId, who.CurrentLocationId);
        Hush();
    }

    public void LiftOff(PlayerSession who)
    {
        Say(who, new LiftOffIntent());
        Assert.True(who.Flight.Airborne);
    }

    /// <summary>The next pose of a flying ship.</summary>
    public void Pose(PlayerSession who, Vector3f at, float yaw = 0f, float speed = 0f, int? sequence = null)
        => Say(who, new FlightPoseIntent
        {
            X = at.X,
            Y = at.Y,
            Z = at.Z,
            Yaw = yaw,
            Speed = speed,
            WorldId = who.AnnouncedWorldId,
            Sequence = sequence ?? ++_sequence,
        });

    /// <summary>Puts the ship at a height without flying there.</summary>
    public static void Lift(PlayerSession who, float y) => who.State.Position = new Vector3f(who.State.Position.X, y, who.State.Position.Z);

    public bool ShipStands(PlayerSession who)
    {
        Server.ServeForTest(who);
        return Server.PlacedHullOwnersForTest().Contains(who.State.PlayerId);
    }

    /// <summary>The pilot is aboard the ship, which stands on the ground.</summary>
    public void AssertAboardTheParkedShip(PlayerSession who)
    {
        Assert.True(ShipStands(who));
        Assert.True(who.State.AboardShip);
        AssertAtTheShip(who, who.State.Position);
    }

    public void AssertAtTheShip(PlayerSession who, Vector3f place)
    {
        Server.ServeForTest(who);
        var (origin, size) = Server.LandedShipBoundsForTest(who.State.PlayerId);
        Assert.InRange(place.X, origin.X, origin.X + size.X);
        Assert.InRange(place.Y, origin.Y, origin.Y + size.Y);
        Assert.InRange(place.Z, origin.Z, origin.Z + size.Z);
    }

    private SvGameServer Open()
    {
        var config = new ServerConfig
        {
            WorldName = "flight",
            Seed = 3,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
            ViewDistanceChunks = 1,
            AdminPlayers = new List<string> { "Ada" },
            FleetAdminPlayers = new List<string> { "Ada" },
        }.Lean();
        config.Rules.FreeSpaceFlight = true;
        config.Rules.AdminCheats = true;
        config.Rules.AllowCheatsInSurvival = true;
        _config = config; // the server puts the rules of the save into it
        var server = new SvGameServer(config, TestContent.Shared, Transport, _repo, Log);
        server.Start();
        server.AddGameEventListener("*", Events);
        return server;
    }

    private static bool IsLandable(CelestialBody b)
        => b.Kind == CelestialKind.Planet && AtmosphereFlightRules.CanDiveInto(b.Id, b.Kind.ToString(), TestContent.Shared.GetPlanet(b.PlanetType ?? string.Empty));
}
