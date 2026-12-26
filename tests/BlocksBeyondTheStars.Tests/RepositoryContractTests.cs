// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// One round trip per area of <see cref="IWorldRepository"/> (#4296), run against every repository: the in-memory one
/// (the browser's save, reopened through its snapshot blob), SQLite and — when <c>BBS_POSTGRES_TEST_CONNECTION_STRING</c>
/// is set — PostgreSQL (each case in a throwaway schema). Every case writes, reopens the save and reads back, so it pins
/// what is stored, not what a live object still holds. The two SQL repositories share one base class
/// (<see cref="SqlWorldRepository"/>); these cases are what keeps its statements honest for both dialects.
/// This file: the store, metadata, players, block edits and the per-cell tables; the records are in
/// <c>RepositoryContractTests.Records.cs</c>.
/// </summary>
public sealed partial class RepositoryContractTests
{
    public static TheoryData<string> Kinds => new() { "memory", "sqlite", "postgres" };

    /// <summary>A save of one kind in a temp folder (and, for PostgreSQL, its own schema), reopenable.</summary>
    private sealed class Store : IDisposable
    {
        private readonly string _kind;
        private readonly string _root;
        private readonly string? _connectionString;

        private Store(string kind, string? connectionString)
        {
            _kind = kind;
            _connectionString = connectionString;
            _root = Path.Combine(Path.GetTempPath(), "bbts_contract_" + Guid.NewGuid().ToString("N"));
            Paths = new SaveGamePaths(_root, "pg_" + Guid.NewGuid().ToString("N"));
            Repo = Create();
        }

        public SaveGamePaths Paths { get; }

        public IWorldRepository Repo { get; private set; }

        /// <summary>The store, or null for PostgreSQL when it is not configured (then the case returns).</summary>
        public static Store? Open(string kind)
        {
            if (kind != "postgres")
            {
                return new Store(kind, null);
            }

            string? connectionString = PostgresTestDatabase.ConnectionStringOrSkip();
            return connectionString is null ? null : new Store(kind, connectionString);
        }

        /// <summary>Closes the save and opens it again — the in-memory one through its exported snapshot blob.</summary>
        public IWorldRepository Reopen()
        {
            byte[]? blob = (Repo as MemoryWorldRepository)?.ExportSnapshotBlob();
            Repo.Dispose();
            Repo = Create();
            if (blob is not null)
            {
                ((MemoryWorldRepository)Repo).ImportSnapshotBlob(blob);
            }

            return Repo;
        }

        private IWorldRepository Create()
        {
            IWorldRepository repo = _kind switch
            {
                "memory" => new MemoryWorldRepository(Paths),
                "sqlite" => new SqliteWorldRepository(Paths),
                "postgres" => new PostgreSqlWorldRepository(Paths, _connectionString!),
                _ => throw new InvalidOperationException($"Unknown repository kind '{_kind}'."),
            };
            repo.Initialize();
            return repo;
        }

        public void Dispose()
        {
            Repo.Dispose();
            if (_connectionString is not null)
            {
                PostgresTestDatabase.DropSchema(_connectionString, PostgresTestDatabase.SchemaNameFor(Path.GetFileName(Paths.WorldDirectory)));
            }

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
    }

    private static readonly Vector3i A = new(1, 2, 3);
    private static readonly Vector3i B = new(-4, 5, -6);

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Metadata_RoundTrips(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        Assert.Null(store.Repo.LoadMetadata());
        store.Repo.SaveMetadata(new WorldMetadata { WorldName = "Alpha", Seed = 42, DefaultPlanetType = "ice" });
        store.Repo.SaveMetadata(new WorldMetadata { WorldName = "Beta", Seed = 43, DefaultPlanetType = "ice" });

        var meta = store.Reopen().LoadMetadata();
        Assert.NotNull(meta);
        Assert.Equal("Beta", meta!.WorldName);
        Assert.Equal(43, meta.Seed);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void PlayersAndShips_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SavePlayer(new PlayerState { PlayerId = "pilot", Name = "Pilot" });
        store.Repo.SavePlayer(new PlayerState { PlayerId = "wing", Name = "Wing" });
        store.Repo.SavePlayer(new PlayerState { PlayerId = "pilot", Name = "Pilot Two" });
        store.Repo.SaveShip("ship_pilot", new ShipState { CurrentLocationId = "ice", Hull = 55f });

        var repo = store.Reopen();
        Assert.Equal("Pilot Two", repo.LoadPlayer("pilot")!.Name);
        Assert.Null(repo.LoadPlayer("nobody"));
        Assert.Equal(new[] { "pilot", "wing" }, repo.ListPlayerIds().OrderBy(id => id, StringComparer.Ordinal));
        var ship = repo.LoadShip("ship_pilot");
        Assert.Equal("ice", ship!.CurrentLocationId);
        Assert.Equal(55f, ship.Hull);
        Assert.Null(repo.LoadShip("ship_nobody"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void BlockEdits_RoundTrip_WithTheirAttribution(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        Assert.False(store.Repo.HasAnyBlockEdits("ice"));
        store.Repo.SetBlock("ice", A, 5, tint: 7, glow: 3, shape: 9, owner: "pilot");
        store.Repo.SetBlock("ice", A, 6, tint: 8); // a server-internal write keeps the last editor
        store.Repo.SetBlock("ice", B, 4); // no owner: the procedural world's own edit
        store.Repo.SetBlock("ice", new Vector3i(40, 2, 3), 9, owner: "pilot"); // another chunk

        var repo = store.Reopen();
        var edit = Assert.Single(repo.LoadChunkEdits("ice", new ChunkCoord(0, 0, 0)));
        Assert.Equal((A, (ushort)6, 8, 0, 0), (edit.WorldPosition, edit.Block, edit.Tint, edit.Glow, edit.Shape));
        Assert.Single(repo.LoadChunkEdits("ice", WorldConstants.WorldToChunk(B)));
        Assert.Empty(repo.LoadChunkEdits("rock", new ChunkCoord(0, 0, 0)));
        var attribution = repo.GetBlockAttribution("ice", A);
        Assert.Equal("pilot", attribution!.Value.Owner);
        Assert.NotNull(attribution.Value.EditedUtc);
        Assert.Equal(string.Empty, repo.GetBlockAttribution("ice", B)!.Value.Owner);
        Assert.Null(repo.GetBlockAttribution("ice", new Vector3i(9, 9, 9)));
        Assert.True(repo.HasAnyBlockEdits("ice"));
        Assert.False(repo.HasAnyBlockEdits("rock"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void BlockEditQueries_SeeOnlyPlayerEditsInsideTheBox(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        var min = new Vector3i(-32, -32, -32);
        var max = new Vector3i(31, 31, 31);
        store.Repo.SetBlock("ice", new Vector3i(-1, 2, 3), 5, owner: "pilot");
        store.Repo.SetBlock("ice", new Vector3i(4, 6, 8), 7, shape: 4 << 2, owner: "pilot");
        store.Repo.SetBlock("ice", new Vector3i(4, 9, 8), 7, tint: 3); // the top of column (4, 8), not a player's
        store.Repo.SetBlock("ice", new Vector3i(100, 2, 3), 5, owner: "pilot"); // outside the box

        var repo = store.Reopen();
        Assert.True(repo.HasPlayerBlockEdits("ice", min, max));
        Assert.True(repo.HasPlayerBuiltBlocks("ice", min, max, new ushort[] { 7 }));
        Assert.False(repo.HasPlayerBuiltBlocks("ice", min, max, new ushort[] { 5, 7 }));
        Assert.True(repo.TryGetPlayerBlockEditBounds("ice", min, max, out var lo, out var hi));
        Assert.Equal((new Vector3i(-1, 2, 3), new Vector3i(4, 6, 8)), (lo, hi));
        Assert.Equal(new[] { new ChunkCoord(-1, 0, 0), new ChunkCoord(0, 0, 0) },
            repo.ListPlayerEditedChunks("ice", min, max, 10).OrderBy(c => c.X));
        var matching = repo.ListBlockEditsMatching("ice", min, max, Array.Empty<ushort>(), new[] { 4 }, 10);
        Assert.Equal(new Vector3i(4, 6, 8), Assert.Single(matching).WorldPosition);
        Assert.Equal(2, repo.ListBlockEditsMatching("ice", min, max, new ushort[] { 7 }, Array.Empty<int>(), 10).Count);
        var top = Assert.Single(repo.LoadEditColumnTops("ice", 4, 8, 4, 8));
        Assert.Equal((4, 9, 8, (ushort)7, 3), (top.X, top.Y, top.Z, top.Block, top.Tint));

        repo.DeleteBlockEdits("ice", min, max);
        Assert.False(store.Reopen().HasPlayerBlockEdits("ice", min, max));
        Assert.True(store.Repo.HasAnyBlockEdits("ice")); // the edit outside the box is still there
    }

    /// <summary>#4677: a small box around a chunk corner sees a player's edit in every chunk it touches and none beside it. Asked
    /// of a store with fewer chunks than the box touches, and of one with many (the in-memory store looks up differently).</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void HasPlayerBlockEdits_FindsEditsInEveryChunkTheBoxTouches(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        var repo = store.Repo;
        var min = new Vector3i(14, 15, -2);
        var max = new Vector3i(17, 16, 1);
        repo.SetBlock("ice", new Vector3i(15, 15, -1), 5); // in the box, but the world's own
        for (int pass = 0; pass < 2; pass++)
        {
            Assert.False(repo.HasPlayerBlockEdits("ice", min, max));
            foreach (var cell in new[] { min, max, new Vector3i(14, 16, 0), new Vector3i(17, 15, -1), new Vector3i(15, 15, -1) })
            {
                repo.SetBlock("ice", cell, 5, owner: "pilot");
                Assert.True(repo.HasPlayerBlockEdits("ice", min, max), $"{cell}, pass {pass}");
                Assert.True(repo.HasPlayerBlockEdits("ice", cell, cell), $"{cell} alone, pass {pass}");
                Assert.False(repo.HasPlayerBlockEdits("rock", min, max));
                repo.DeleteBlockEdits("ice", cell, cell);
            }

            foreach (var beside in new[] { new Vector3i(13, 15, -2), new Vector3i(18, 16, 1), new Vector3i(14, 14, 0), new Vector3i(17, 16, 2) })
            {
                repo.SetBlock("ice", beside, 5, owner: "pilot");
                Assert.False(repo.HasPlayerBlockEdits("ice", min, max), $"{beside}, pass {pass}");
            }

            for (int i = 0; i < 30; i++)
            {
                repo.SetBlock("ice", new Vector3i(200 + (i * 16), 0, 0), 5); // many chunks for the second pass
            }
        }
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void StructureEdits_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SetStructureBlock("ship:pilot", A, 42, shape: 5);
        store.Repo.SetStructureBlock("ship:pilot", A, 43, shape: 6);
        store.Repo.SetStructureBlock("ship:wing", B, 44);

        var repo = store.Reopen();
        var edit = Assert.Single(repo.LoadStructureEdits("ship:pilot"));
        Assert.Equal((A, (ushort)43, 6), (edit.WorldPosition, edit.Block, edit.Shape));
        repo.DeleteStructureEdits("ship:pilot");
        Assert.Empty(store.Reopen().LoadStructureEdits("ship:pilot"));
        Assert.Single(store.Repo.LoadStructureEdits("ship:wing"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void FloraRegrowAndWeatherDeposits_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveFloraRegrow("ice", A, 9, 12.5, tint: 0x336699);
        store.Repo.SaveFloraRegrow("ice", B, 9, 1.5);
        store.Repo.SaveWeatherDeposit("ice", A, 11, 30.25);
        store.Repo.SaveWeatherDeposit("ice", A, 11, 20.0);

        var repo = store.Reopen();
        Assert.Equal(2, repo.ListFloraRegrow("ice").Count);
        var flora = repo.ListFloraRegrow("ice").Single(f => f.WorldPosition == A);
        Assert.Equal(((ushort)9, 12.5, 0x336699), (flora.Block, flora.Timer, flora.Tint));
        var deposit = Assert.Single(repo.ListWeatherDeposits("ice"));
        Assert.Equal((A, (ushort)11, 20.0), (deposit.WorldPosition, deposit.Block, deposit.Timer));

        repo.DeleteFloraRegrow("ice", B);
        repo.DeleteWeatherDeposit("ice", A);
        repo = store.Reopen();
        Assert.Equal(A, Assert.Single(repo.ListFloraRegrow("ice")).WorldPosition);
        Assert.Empty(repo.ListWeatherDeposits("ice"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void FluidCellsAndSources_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveFluidCell("ice", A, 3, falling: true);
        store.Repo.SaveFluidCell("ice", A, 4, falling: false);
        store.Repo.SaveFluidCell("ice", B, 7, falling: true);
        store.Repo.SaveFluidSource("ice", A);
        store.Repo.SaveFluidSource("ice", A); // a second save of the same source is no second row

        var repo = store.Reopen();
        Assert.Equal(2, repo.ListFluidCells("ice").Count);
        var cell = repo.ListFluidCells("ice").Single(c => c.WorldPosition == A);
        Assert.Equal(((byte)4, false), (cell.Level, cell.Falling));
        Assert.Equal(A, Assert.Single(repo.ListFluidSources("ice")));
        repo.DeleteFluidCell("ice", B);
        repo.DeleteFluidSource("ice", A);

        // #2515: a player-placed water block without a flowing-cell row becomes a source — once.
        var placed = new Vector3i(7, 7, 7);
        repo.SetBlock("ice", placed, 30, owner: "pilot");
        repo.SetBlock("ice", A, 30, owner: "pilot"); // A still has its flowing-cell row
        Assert.Equal(1, repo.MarkPlacedWaterSources(30));
        Assert.Equal(0, repo.MarkPlacedWaterSources(30));

        repo = store.Reopen();
        Assert.Equal(A, Assert.Single(repo.ListFluidCells("ice")).WorldPosition);
        Assert.Equal(placed, Assert.Single(repo.ListFluidSources("ice")));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void FireCells_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveFireCell("ice", A, 4.5, 2);
        store.Repo.SaveFireCell("ice", A, 3.25, 3);
        store.Repo.SaveFireCell("ice", B, 1.0, 0);

        var repo = store.Reopen();
        var fire = repo.ListFireCells("ice").Single(f => f.WorldPosition == A);
        Assert.Equal((3.25, 3), (fire.Remaining, fire.Generation));
        repo.DeleteFireCell("ice", A);
        Assert.Equal(B, Assert.Single(store.Reopen().ListFireCells("ice")).WorldPosition);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SoundCells_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveSoundCell("ice", A, 5, "pilot");
        store.Repo.SaveSoundCell("ice", A, 6, "wing");
        store.Repo.SaveSoundCell("ice", B, 7, "wing");
        store.Repo.SaveSoundCell("rock", B, 8, "wing");

        var repo = store.Reopen();
        var cell = repo.ListSoundCells("ice").Single(c => c.X == A.X && c.Y == A.Y && c.Z == A.Z);
        Assert.Equal((6, "wing", "ice"), (cell.Glow, cell.Owner, cell.Planet));
        Assert.Equal(2, repo.CountSoundCells("ice", "wing"));
        Assert.Equal(0, repo.CountSoundCells("ice", "pilot"));
        repo.DeleteSoundCell("ice", A);
        Assert.Single(store.Reopen().ListSoundCells("ice"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void BlockPalette_RoundTrips_AndRemapsTheStoredIds(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        var before = new Dictionary<ushort, string> { [5] = "steel_wall", [6] = "torch" };
        var after = new Dictionary<ushort, string> { [5] = "new_block", [6] = "steel_wall", [7] = "torch" };
        store.Repo.SetBlock("ice", A, 5);
        store.Repo.SetStructureBlock("ship:pilot", A, 6);
        store.Repo.SaveFloraRegrow("ice", A, 6, 1.0);
        store.Repo.SaveWeatherDeposit("ice", B, 5, 2.0);
        store.Repo.EnsureBlockPalette(before);

        var repo = store.Reopen();
        Assert.Equal(before, repo.LoadBlockPalette());
        Assert.False(repo.BlockPaletteNeedsRemap(before));
        Assert.True(repo.BlockPaletteNeedsRemap(after));
        repo.EnsureBlockPalette(after);

        repo = store.Reopen();
        Assert.Equal(after, repo.LoadBlockPalette());
        Assert.False(repo.BlockPaletteNeedsRemap(after));
        Assert.Equal(6, Assert.Single(repo.LoadChunkEdits("ice", new ChunkCoord(0, 0, 0))).Block);
        Assert.Equal(7, Assert.Single(repo.LoadStructureEdits("ship:pilot")).Block);
        Assert.Equal(7, Assert.Single(repo.ListFloraRegrow("ice")).Block);
        Assert.Equal(6, Assert.Single(repo.ListWeatherDeposits("ice")).Block);
    }
}
