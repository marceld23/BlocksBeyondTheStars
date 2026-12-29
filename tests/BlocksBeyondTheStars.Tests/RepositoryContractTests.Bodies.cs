// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO.Compression;
using System.Text.Json.Nodes;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Microsoft.Data.Sqlite;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>Taking back a whole body (#4789). A new table that names a location is found by itself: it has to be emptied by
/// <see cref="IWorldRepository.DeleteBody"/> or stand in the list of exceptions here, with the reason.</summary>
public sealed partial class RepositoryContractTests
{
    private const string Doomed = "sys0-p1-m1";
    private const string Other = "sys0-p1-m10"; // the name of the doomed one is the beginning of it

    /// <summary>What stays although it names the location: what a player owns there, and what was reported.</summary>
    private static readonly string[] StaysWithTheBody = { "base_claim", "base_pad", "paint_report", "player_report" };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void DeleteBody_RemovesOnlyThatLocation(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        FillEveryTable(store.Repo, Doomed);
        FillEveryTable(store.Repo, Other);
        store.Reopen().DeleteBody(Doomed);

        var repo = store.Reopen();
        AssertGone(repo, Doomed);
        Assert.True(repo.HasAnyBlockEdits(Other));
        Assert.Single(repo.LoadChunkEdits(Other, WorldConstants.WorldToChunk(A)));
        Assert.Single(repo.ListContainers(Other));
        Assert.Single(repo.ListDoors(Other));
        Assert.Single(repo.ListBeacons(Other));
        Assert.Single(repo.ListBeams(Other));
        Assert.Single(repo.ListCrystalCells(Other));
        Assert.Single(repo.ListFloraRegrow(Other));
        Assert.Single(repo.ListWeatherDeposits(Other));
        Assert.Single(repo.ListFluidCells(Other));
        Assert.Single(repo.ListFluidSources(Other));
        Assert.Single(repo.ListFireCells(Other));
        Assert.Single(repo.ListSoundCells(Other));
        Assert.Single(repo.ListLightSwitches(Other));
        Assert.Single(repo.ListPosters(Other));
        Assert.Single(repo.ListStructureOverlays(Other));

        Assert.Equal(new[] { Doomed, Other }, repo.ListAllBases().Select(b => b.Planet).Order(StringComparer.Ordinal));
        Assert.Equal(new[] { Doomed, Other }, repo.ListAllBasePads().Select(p => p.Planet).Order(StringComparer.Ordinal));
        Assert.Equal(2, repo.ListPlayerReports().Count);
        repo.DeleteBody(Doomed); // nothing there any more: no error
    }

    [Fact]
    public void DeleteBody_KnowsEveryTableThatNamesALocation()
    {
        using var store = Store.Open("sqlite")!;
        FillEveryTable(store.Repo, Doomed);
        store.Reopen().DeleteBody(Doomed);
        store.Repo.Dispose();
        using var connection = new SqliteConnection($"Data Source={store.Paths.DatabaseFile};Pooling=False");
        connection.Open();
        var tables = new List<(string Table, string Column)>();
        using (var ask = connection.CreateCommand())
        {
            ask.CommandText = "SELECT t.name, c.name FROM sqlite_master t JOIN pragma_table_info(t.name) c WHERE t.type = 'table' AND c.name IN ('planet', 'scope', 'body');";
            using var reader = ask.ExecuteReader();
            while (reader.Read())
            {
                tables.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        Assert.Equal(
            SqlWorldRepository.BodyTables.Select(t => t.Table).Concat(StaysWithTheBody).Order(StringComparer.Ordinal),
            tables.Select(t => t.Table).Order(StringComparer.Ordinal));
        foreach (var (table, column) in tables)
        {
            using var count = connection.CreateCommand();
            count.CommandText = $"SELECT COUNT(*) FROM {table} WHERE {column} = '{Doomed}';";
            Assert.Equal((table, StaysWithTheBody.Contains(table) ? 1L : 0L), (table, (long)count.ExecuteScalar()!));
        }
    }

    /// <summary>The in-memory save has no schema to ask; its snapshot names every table.</summary>
    [Fact]
    public void DeleteBody_LeavesNoTraceInTheSnapshot()
    {
        using var repo = new MemoryWorldRepository(new SaveGamePaths(Path.GetTempPath(), "bbts_body_" + Guid.NewGuid().ToString("N")));
        FillEveryTable(repo, Doomed);
        var full = TablesThatName(repo, Doomed);
        repo.DeleteBody(Doomed);
        Assert.Equal(new[] { "BasePads", "Bases", "PaintReports", "PlayerReports" }, TablesThatName(repo, Doomed));
        Assert.Equal(SqlWorldRepository.BodyTables.Count + StaysWithTheBody.Length, full.Count);
    }

    private static List<string> TablesThatName(MemoryWorldRepository repo, string location)
    {
        using var packed = new GZipStream(new MemoryStream(repo.ExportSnapshotBlob()), CompressionMode.Decompress);
        return JsonNode.Parse(packed)!.AsObject().Where(t => t.Value?.ToJsonString().Contains(location, StringComparison.Ordinal) == true)
            .Select(t => t.Key).Order(StringComparer.Ordinal).ToList();
    }

    private static void AssertGone(IWorldRepository repo, string body)
    {
        Assert.False(repo.HasAnyBlockEdits(body));
        Assert.Empty(repo.LoadChunkEdits(body, WorldConstants.WorldToChunk(A)));
        Assert.False(repo.HasPlayerBlockEdits(body, new Vector3i(-99, -99, -99), new Vector3i(99, 99, 99)));
        Assert.Empty(repo.ListContainers(body));
        Assert.Empty(repo.ListDoors(body));
        Assert.Empty(repo.ListBeacons(body));
        Assert.Empty(repo.ListBeams(body));
        Assert.Empty(repo.ListCrystalCells(body));
        Assert.Empty(repo.ListFloraRegrow(body));
        Assert.Empty(repo.ListWeatherDeposits(body));
        Assert.Empty(repo.ListFluidCells(body));
        Assert.Empty(repo.ListFluidSources(body));
        Assert.Empty(repo.ListFireCells(body));
        Assert.Empty(repo.ListSoundCells(body));
        Assert.Empty(repo.ListLightSwitches(body));
        Assert.Empty(repo.ListPosters(body));
        Assert.Empty(repo.ListStructureOverlays(body));
    }

    /// <summary>One row in every table that names a location.</summary>
    private static void FillEveryTable(IWorldRepository repo, string body)
    {
        repo.SetBlock(body, A, 5, owner: "pilot");
        repo.SaveStructureOverlay(new StoredStructureOverlay { Planet = body, Key = "landmark:0", Data = new byte[] { 9 } });
        repo.SaveContainer(new StoredContainer { Id = "crate@" + body, Planet = body, Position = A });
        repo.SaveDoor(new StoredDoor { Planet = body, X = 1, Y = 2, Z = 3, Kind = "slide" });
        repo.SaveBeacon(new StoredBeacon { Planet = body, X = 1, Y = 1, Z = 1, Label = "Home", OwnerId = "pilot" });
        repo.SaveBeam(new StoredBeam { Planet = body, X = 3, Y = 3, Z = 3, Name = "Pad", OwnerId = "pilot" });
        repo.SaveCrystalCell(new StoredCrystalCell { Planet = body, X = 4, Y = 4, Z = 4, Kind = "Switch", OwnerId = "pilot" });
        repo.SaveFloraRegrow(body, A, 9, 12.5);
        repo.SaveWeatherDeposit(body, A, 11, 30.25);
        repo.SaveFluidCell(body, A, 3, falling: true);
        repo.SaveFluidSource(body, A);
        repo.SaveFireCell(body, A, 4.5, 2);
        repo.SaveSoundCell(body, A, 5, "pilot");
        repo.SaveLightSwitch(new StoredLightSwitch { Planet = body, X = 1, Y = 2, Z = 3, Lamps = "1,1,1" });
        repo.SavePoster(new StoredPoster { Scope = body, Id = 1, W = 1, H = 1 });
        repo.SaveBase(new StoredBase { Planet = body, X = 1, Y = 1, Z = 1, Name = "Base", OwnerId = "pilot" });
        repo.SaveBasePad(new StoredBasePad { Planet = body, X = 2, Y = 1, Z = 1, Name = "Pad", OwnerId = "pilot" });
        repo.SavePaintReport(new StoredPaintReport { ReporterId = "wing", OwnerId = "pilot", DesignId = 1, Kind = "shape", Planet = body });
        repo.AddPlayerReport(new StoredPlayerReport { Kind = "player", ReporterId = "wing", TargetId = "pilot", Planet = body });
    }
}
