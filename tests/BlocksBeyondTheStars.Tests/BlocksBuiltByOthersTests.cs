// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary><see cref="IWorldRepository.HasBlocksBuiltByOthers"/> (#4795): a pilot's own walls and those of their allies are no
/// strangers' walls; the rest is the rule of the landing pads.</summary>
public sealed class BlocksBuiltByOthersTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_others_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    [Theory]
    [InlineData("memory")]
    [InlineData("sqlite")]
    [InlineData("postgres")]
    public void OnlyWhatOthersBuilt_Counts(string kind)
    {
        string? postgres = kind == "postgres" ? PostgresTestDatabase.ConnectionStringOrSkip() : null;
        if (kind == "postgres" && postgres is null)
        {
            return;
        }

        var paths = new SaveGamePaths(_root, "pg_" + Guid.NewGuid().ToString("N"));
        using IWorldRepository repo = kind switch
        {
            "memory" => new MemoryWorldRepository(paths),
            "sqlite" => new SqliteWorldRepository(paths),
            _ => new PostgreSqlWorldRepository(paths, postgres!),
        };
        try
        {
            repo.Initialize();
            Edit(1, 5, "ada");
            Edit(2, 5, "ben");
            Edit(3, 0, "cleo"); // mined
            Edit(4, 7, "cleo"); // a flower
            Edit(5, 5, null);   // the server's own

            Assert.False(Others(1, 5, "ada", "ben"));
            Assert.True(Others(1, 5, "ada"));
            Assert.True(Others(1, 5));
            Assert.False(Others(1, 1, "ada"));
            Assert.False(Others(3, 5));
            Assert.False(Others(1, 1, "ada", "nobody the save knows"));
            Assert.True(repo.HasPlayerBuiltBlocks("ice", new Vector3i(1, 0, 0), new Vector3i(1, 9, 0), new ushort[] { 7 }));
        }
        finally
        {
            if (postgres is not null)
            {
                PostgresTestDatabase.DropSchema(postgres, PostgresTestDatabase.SchemaNameFor(Path.GetFileName(paths.WorldDirectory)));
            }
        }

        void Edit(int x, ushort block, string? owner) => repo.SetBlock("ice", new Vector3i(x, 3, 0), block, owner: owner ?? string.Empty);

        bool Others(int fromX, int toX, params string[] own)
            => repo.HasBlocksBuiltByOthers("ice", new Vector3i(fromX, 0, 0), new Vector3i(toX, 9, 0), new ushort[] { 7 }, own);
    }
}
