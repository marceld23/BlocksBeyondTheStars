// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>Flying over a planet (#4790), what a session knows of it: the word in both directions at the join, the question "is this
/// player on the ground", and what is forgotten when a flight or a landing ends.</summary>
public sealed class AtmosphereFlightSessionTests : IDisposable
{
    private readonly MemoryWorldRepository _repo = new(new SaveGamePaths(Path.GetTempPath(), "bbts_airsession_" + Guid.NewGuid().ToString("N")));

    public void Dispose() => _repo.Dispose();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheJoin_SaysWhetherOneCanFly_AsTheRuleSays(bool allowed)
    {
        var (server, transport) = World(allowed);

        server.HandlePayloadForTest(7, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = "Ada",
            Features = new[] { ClientFeatures.AtmosphereFlight1 },
        }));

        var ada = server.Sessions[7];
        Assert.Equal(allowed, Assert.Single(transport.To<JoinAccepted>(ada)).AtmosphereFlightSupported);
        Assert.True(ada.SupportsAtmosphereFlight);
    }

    [Fact]
    public void AnOlderClient_DoesNotKnowTheWord_TheLocalPlayerDoes()
    {
        var (server, _) = World();
        server.HandlePayloadForTest(7, NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "Ada" }));

        Assert.False(server.Sessions[7].SupportsAtmosphereFlight);
        Assert.True(server.AddLocalPlayer("Ben").SupportsAtmosphereFlight);
    }

    [Fact]
    public void OffGround_IsInTheAirOrInSpace()
    {
        var (server, _) = World();
        IServerHost host = server;
        var ada = server.AddLocalPlayer("Ada");
        string id = ada.State.PlayerId;
        Assert.False(server.IsAirborne(id));
        Assert.False(server.OffGround(id));

        ada.Flight.Phase = AirFlightPhase.Entering; // still in space, the space instance answers for it
        Assert.False(server.IsAirborne(id));

        ada.Flight.Phase = AirFlightPhase.Airborne;
        Assert.True(server.IsAirborne(id));
        Assert.True(server.OffGround(id));
        Assert.True(host.OffGround(id));
        Assert.False(server.InSpace(id));

        ada.Flight.Phase = AirFlightPhase.None;
        ada.State.AboardShip = true;
        server.EnterSpace(id);
        Assert.True(server.InSpace(id));
        Assert.True(server.OffGround(id));
        Assert.False(server.IsAirborne(id));
        Assert.False(server.OffGround("nobody"));
    }

    [Fact]
    public void AReservation_CountsForItsPadAndItsTime()
    {
        var flight = new PlayerSessionFlight();
        Assert.False(flight.Reserves(-1, 0));

        flight.ReservedPadIndex = 2;
        flight.ReservedUntil = 90;
        Assert.True(flight.Reserves(2, 89.9));
        Assert.False(flight.Reserves(1, 10));
        Assert.False(flight.Reserves(2, 90));

        flight.ReservedPadIndex = -1; // a base pad is reserved instead: no old pad is
        flight.ReservedBasePad = new Vector3i(1, 2, 3);
        Assert.False(flight.Reserves(-1, 10));
    }

    [Fact]
    public void ClearLanding_LeavesTheFlight_AndClear_LeavesOnlyTheUnbookedBodyAndTheCount()
    {
        var flight = new PlayerSessionFlight
        {
            Phase = AirFlightPhase.Airborne,
            EntryBodyId = "sys0-p1",
            CoverClosed = true,
            BodyNotBooked = true,
            Speed = 40f,
            Ceiling = 300f,
            LastSequence = 77,
            HeldSpot = new FreeLandingSpot("sys0-p1", 1, 2, 3),
            HeldSpotUntil = 90,
            ReservedPadIndex = 2,
            ReservedUntil = 90,
            RingSent = new LandingSpotState(),
            Search = new LandingSearch(),
            StreamTarget = new Vector3i(1, 2, 3),
        };

        flight.ClearLanding();
        Assert.Null(flight.HeldSpot);
        Assert.False(flight.Reserves(2, 10));
        Assert.NotNull(flight.RingSent); // the client still shows it
        Assert.Null(flight.Search);
        Assert.Null(flight.StreamTarget);
        Assert.True(flight.Airborne);
        Assert.Equal(40f, flight.Speed);

        flight.Clear();
        Assert.Equal(AirFlightPhase.None, flight.Phase);
        Assert.Null(flight.RingSent);
        Assert.Equal(string.Empty, flight.EntryBodyId);
        Assert.False(flight.CoverClosed);
        Assert.Equal(0f, flight.Ceiling);
        Assert.True(flight.BodyNotBooked); // the first landing still has to count
        Assert.Equal(77, flight.LastSequence); // a late pose of this flight stays old in the next one
    }

    private (SvGameServer Server, RecordingTransport Transport) World(bool freeFlight = true)
    {
        var transport = new RecordingTransport();
        var config = new ServerConfig
        {
            WorldName = "airsession",
            Seed = 3,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
            ViewDistanceChunks = 1,
        }.Lean();
        config.Rules.FreeSpaceFlight = freeFlight;
        var server = new SvGameServer(config, TestContent.Shared, transport, _repo);
        server.Start();
        return (server, transport);
    }
}
