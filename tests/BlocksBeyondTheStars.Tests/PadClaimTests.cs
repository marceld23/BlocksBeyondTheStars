// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The place of a player's ship — an old pad, a base pad or a free spot, never two of them (#4795) — and the other facts
/// of a flight over a planet (#4790) in the save: written, reopened and read back on the in-memory store (the browser's save) and
/// on SQLite.</summary>
public sealed class PadClaimTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_padclaim_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup of the temp folder.
        }
    }

    [Theory]
    [InlineData("memory")]
    [InlineData("sqlite")]
    public void FlightFields_SurviveTheSave(string kind)
    {
        var state = new PlayerState
        {
            PlayerId = "ada",
            Name = "Ada",
            LandingFreeSpot = "sys0-p1|12,64,-300",
            InAirFlight = true,
            BodyNotBooked = true,
            AirSeenCells = { ["sys0-p1"] = new byte[] { 1, 0, 128 } },
            PlaceSightings = { ["sys0-p1|ruin#0"] = 1, ["sys0-p1|city#2"] = 2 },
        };
        var body = new UnfinishedBodyRecord { LocationId = "sys0-p2", LootKeys = { "a", "b" }, TowerGuaranteeSpent = true };

        var (player, meta) = SaveAndReopen(kind, state, new WorldMetadata { WorldName = "Alpha", UnfinishedBodies = new() { body } });

        Assert.Equal("sys0-p1|12,64,-300", player.LandingFreeSpot);
        Assert.True(player.InAirFlight);
        Assert.True(player.BodyNotBooked);
        Assert.Equal(new byte[] { 1, 0, 128 }, Assert.Single(player.AirSeenCells).Value);
        Assert.Equal(2, player.PlaceSightings.Count);
        Assert.Equal(1, player.PlaceSightings["sys0-p1|ruin#0"]);
        Assert.Equal(2, player.PlaceSightings["sys0-p1|city#2"]);
        var record = Assert.Single(meta.UnfinishedBodies!);
        Assert.Equal("sys0-p2", record.LocationId);
        Assert.Equal(new[] { "a", "b" }, record.LootKeys);
        Assert.True(record.TowerGuaranteeSpent);
    }

    [Theory]
    [InlineData("memory")]
    [InlineData("sqlite")]
    public void APlayerWhoNeverFlew_HasNoneOfIt(string kind)
    {
        var (player, meta) = SaveAndReopen(kind, new PlayerState { PlayerId = "ada", Name = "Ada" }, new WorldMetadata());

        AssertNoFlight(player);
        Assert.Null(meta.UnfinishedBodies);
    }

    [Fact]
    public void ASaveFromBefore_LoadsWithoutThem()
        => AssertNoFlight(StateMapper.PlayerFromJson("{\"Id\":\"ada\",\"Name\":\"Ada\",\"LandingPadIndex\":3}", "ada", new()));

    [Fact]
    public void Snapshot_DoesNotShareTheLiveBitmaps()
    {
        var state = new PlayerState { PlayerId = "ada", AirSeenCells = { ["b"] = new byte[] { 1 } } };
        var snapshot = StateMapper.ToSnapshot(state);

        state.AirSeenCells["b"][0] = 7;

        Assert.Equal(1, snapshot.AirSeenCells["b"][0]);
    }

    [Fact]
    public void EachHold_ClearsTheOtherTwo()
    {
        var cell = new Vector3i(-7, 64, 300);
        var spot = new FreeLandingSpot("sys0-p1", 12, 64, -300);
        var session = new PlayerSession(1, new PlayerState { PlayerId = "ada" });
        AssertPlace(session, -1, null, null); // a new player holds nothing

        session.HoldPad(3);
        AssertPlace(session, 3, null, null);
        session.HoldBasePad(cell);
        AssertPlace(session, -1, cell, null);
        session.HoldFreeSpot(spot);
        AssertPlace(session, -1, null, spot);
        session.HoldPad(0);
        AssertPlace(session, 0, null, null);
        session.HoldFreeSpot(spot);
        session.HoldBasePad(cell);
        AssertPlace(session, -1, cell, null);
        session.HoldNoPad();
        AssertPlace(session, -1, null, null);
    }

    [Fact]
    public void AClaimKeptBeforeATry_ComesBackWhole()
    {
        var session = new PlayerSession(1, new PlayerState { PlayerId = "ada" });
        var spot = new FreeLandingSpot("sys0-p1", 12, 64, -300);
        session.HoldFreeSpot(spot);

        var held = session.Claim;
        session.HoldPad(5);
        session.Claim = held;

        AssertPlace(session, -1, null, spot);
        Assert.Equal(new PadClaim(-1, string.Empty, "sys0-p1|12,64,-300"), session.Claim);
    }

    private static void AssertPlace(PlayerSession session, int pad, Vector3i? basePad, FreeLandingSpot? spot)
    {
        Assert.Equal(pad, session.AssignedPadIndex);
        Assert.Equal(basePad, session.AssignedBasePad);
        Assert.Equal(spot, session.AssignedFreeSpot);
    }

    private static void AssertNoFlight(PlayerState player)
    {
        Assert.Equal(string.Empty, player.LandingFreeSpot);
        Assert.False(player.InAirFlight);
        Assert.False(player.BodyNotBooked);
        Assert.Empty(player.AirSeenCells);
        Assert.Empty(player.PlaceSightings);
    }

    private (PlayerState Player, WorldMetadata Meta) SaveAndReopen(string kind, PlayerState state, WorldMetadata meta)
    {
        var paths = new SaveGamePaths(_root, "world_" + kind);
        byte[]? blob;
        using (var repo = Open(kind, paths))
        {
            repo.SavePlayer(state);
            repo.SaveMetadata(meta);
            blob = (repo as MemoryWorldRepository)?.ExportSnapshotBlob();
        }

        using var reopened = Open(kind, paths);
        if (blob is not null)
        {
            ((MemoryWorldRepository)reopened).ImportSnapshotBlob(blob);
        }

        return (reopened.LoadPlayer(state.PlayerId)!, reopened.LoadMetadata()!);
    }

    private static IWorldRepository Open(string kind, SaveGamePaths paths)
    {
        IWorldRepository repo = kind == "memory" ? new MemoryWorldRepository(paths) : new SqliteWorldRepository(paths);
        repo.Initialize();
        return repo;
    }
}
