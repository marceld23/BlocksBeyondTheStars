// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Data.Common;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>
/// The SQL shared by the SQLite and the PostgreSQL savegame repository (#4296). Both store the same tables and run the
/// same statements through one open <see cref="DbConnection"/>; a backend adds what really differs: opening the
/// connection and creating the schema, backups, closing, the few statements whose dialects differ, and (SQLite) prepared
/// commands for the hot paths. Shared statements use <c>@</c> parameters — Npgsql needs them and Microsoft.Data.Sqlite
/// accepts them. This file holds the state, the dialect hooks, the block-id palette migration, the world metadata and
/// maintenance; the other areas live in the <c>SqlWorldRepository.*.cs</c> partial files.
/// </summary>
public abstract partial class SqlWorldRepository : IWorldRepository
{
    private protected static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private protected readonly SaveGamePaths _paths;
    private protected readonly Lock _gate = new();
    // True while a RunInTransaction batch is open (manual BEGIN/COMMIT via raw SQL — all the per-row write
    // commands then run inside it at the database level without each needing a transaction object).
    // Guards against an illegal nested BEGIN so RunInTransaction can be called reentrantly.
    private bool _inTransaction;

    /// <summary>player id → its <c>player_ref</c> surrogate. Block writes are hot (every mined/placed cell), so
    /// the interning lookup must not be a round trip each time. Guarded by <see cref="_gate"/>.</summary>
    private readonly Dictionary<string, int> _playerRefCache = new(StringComparer.Ordinal);

    private protected SqlWorldRepository(SaveGamePaths paths)
    {
        _paths = paths;
    }

    public string WorldDirectory => _paths.WorldDirectory;

    /// <summary>Diagnostic: how many <see cref="RunInTransaction"/> batches were opened (nested calls join the
    /// outer batch and do not count). Lets a test prove a simulation step writes as ONE transaction (#1505).</summary>
    public int TransactionsBegun { get; private set; }

    private protected DbConnection Connection =>
        OpenConnection ?? throw new InvalidOperationException("Repository is not initialized. Call Initialize() first.");

    // --- What a backend provides ---

    /// <summary>The backend's open connection, or null before <see cref="Initialize"/> and after <see cref="Dispose"/>.</summary>
    private protected abstract DbConnection? OpenConnection { get; }

    public abstract void Initialize();

    public abstract string? CreateBackgroundBackup(string label);

    public abstract IReadOnlyList<EditColumnTop> LoadEditColumnTops(string planet, int minX, int minZ, int maxX, int maxZ);

    public abstract void Dispose();

    /// <summary>Adds a binary (BLOB / BYTEA) parameter.</summary>
    private protected abstract void AddBlobParameter(DbCommand command, string name, byte[] value);

    /// <summary>What follows an INSERT's closing parenthesis so the statement's scalar result is the new row's id.</summary>
    private protected abstract string InsertedIdSuffix { get; }

    /// <summary>Reads an INTEGER column holding 0 or 1 (SQLite stores 64-bit integers, PostgreSQL's INTEGER is 32 bits).</summary>
    private protected abstract bool ReadFlag(DbDataReader reader, int ordinal);

    /// <summary>Inserts a player-placed water source unless the cell already holds one (columns planet, x, y, z as
    /// <c>@p</c>, <c>@x</c>, <c>@y</c>, <c>@z</c>).</summary>
    private protected abstract string InsertFluidSourceSql { get; }

    /// <summary>Inserts a source for every player-placed water block (<c>@w</c>) that has no flowing-cell row, skipping
    /// cells that already hold one.</summary>
    private protected abstract string MarkPlacedWaterSourcesSql { get; }

    /// <summary>Makes the committed data durable in the database file before a copy is taken. Caller holds
    /// <see cref="_gate"/>.</summary>
    private protected abstract void FlushLocked();

    /// <summary>Writes a consistent copy of the whole world to <paramref name="target"/>. Caller holds <see cref="_gate"/>.</summary>
    private protected abstract void WriteBackupLocked(string target);

    /// <summary>The file extension of a backup, with its leading dot.</summary>
    private protected abstract string BackupExtension { get; }

    /// <summary>True for the error a schema migration statement raises when there is nothing to migrate (e.g. the column
    /// already exists), which <see cref="TryExecute"/> swallows.</summary>
    private protected abstract bool IsIgnorableMigrationError(DbException error);

    // --- Block-id palette (content-shift migration) ---

    public void EnsureBlockPalette(IReadOnlyDictionary<ushort, string> currentPalette)
    {
        Dictionary<ushort, string> stored;
        lock (_gate)
        {
            Execute("CREATE TABLE IF NOT EXISTS block_palette (numeric_id INTEGER PRIMARY KEY, key TEXT NOT NULL);");
            stored = ReadBlockPalette();
        }

        if (stored.Count == 0)
        {
            // Fresh save, or the first load after this feature shipped: no recorded mapping to remap FROM, so
            // adopt the current assignment as the baseline. From here on, any content change that shifts ids is
            // detected and remapped on the next load.
            WriteBlockPalette(currentPalette);
            return;
        }

        var remap = BlockPaletteMigration.BuildRemap(stored, currentPalette);
        if (remap.Count == 0)
        {
            // Ids unchanged (e.g. new blocks only appended after every stored key): just refresh the record.
            WriteBlockPalette(currentPalette);
            return;
        }

        // Atomic: remap every persisted id AND rewrite the palette in one transaction, so a crash mid-migration
        // never leaves half-remapped data paired with the new palette.
        RunInTransaction(() =>
        {
            RemapBlockColumn("block_edit", remap);
            RemapBlockColumn("structure_edit", remap);
            RemapBlockColumn("flora_regrow", remap);
            RemapBlockColumn("weather_deposit", remap);
            RemapSpaceStructureBlocks(remap);
            RemapShipHulls(remap);
            RemapStructureOverlays(remap);
            WriteBlockPaletteLocked(currentPalette);
        });
    }

    public bool BlockPaletteNeedsRemap(IReadOnlyDictionary<ushort, string> currentPalette)
    {
        Dictionary<ushort, string> stored;
        lock (_gate)
        {
            stored = ReadBlockPalette(); // Initialize created the table
        }

        return stored.Count > 0 && BlockPaletteMigration.BuildRemap(stored, currentPalette).Count > 0;
    }

    public IReadOnlyDictionary<ushort, string> LoadBlockPalette()
    {
        lock (_gate)
        {
            return ReadBlockPalette();
        }
    }

    private Dictionary<ushort, string> ReadBlockPalette()
    {
        var result = new Dictionary<ushort, string>();
        using var cmd = Connection.CreateCommand();
        cmd.CommandText = "SELECT numeric_id, key FROM block_palette;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result[(ushort)reader.GetInt32(0)] = reader.GetString(1);
        }

        return result;
    }

    private void WriteBlockPalette(IReadOnlyDictionary<ushort, string> palette)
        => RunInTransaction(() => WriteBlockPaletteLocked(palette));

    private void WriteBlockPaletteLocked(IReadOnlyDictionary<ushort, string> palette)
    {
        Execute("DELETE FROM block_palette;");
        foreach (var kv in palette)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO block_palette (numeric_id, key) VALUES (@id, @k);";
            cmd.AddParameter("@id", (int)kv.Key);
            cmd.AddParameter("@k", kv.Value);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Executes a palette remap UPDATE on the specified table if <paramref name="remap"/> contains entries.
    /// </summary>
    private void RemapBlockColumn(string table, IReadOnlyDictionary<ushort, ushort> remap)
    {
        var sql = BlockPaletteMigration.BuildBlockColumnRemapSql(table, remap);
        if (sql != null)
        {
            Execute(sql);
        }
    }

    private void RemapSpaceStructureBlocks(IReadOnlyDictionary<ushort, ushort> remap)
    {
        if (remap.Count == 0)
        {
            return;
        }

        var rows = new List<(string Id, string Blocks)>();
        using (var read = Connection.CreateCommand())
        {
            read.CommandText = "SELECT id, blocks FROM space_structure;";
            using var reader = read.ExecuteReader();
            while (reader.Read())
            {
                rows.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        foreach (var (id, blocks) in rows)
        {
            string remapped = BlockPaletteMigration.RemapCellString(blocks, remap);
            if (remapped == blocks)
            {
                continue;
            }

            using var upd = Connection.CreateCommand();
            upd.CommandText = "UPDATE space_structure SET blocks = @b WHERE id = @id;";
            upd.AddParameter("@b", remapped);
            upd.AddParameter("@id", id);
            upd.ExecuteNonQuery();
        }
    }

    /// <summary>Remaps the hull of every self-built ship (#2221). Its cells are not a column: they live inside
    /// the ship's JSON row (<c>BuiltCells</c>, "x:y:z:block"), which no block column covers.</summary>
    private void RemapShipHulls(IReadOnlyDictionary<ushort, ushort> remap)
    {
        if (remap.Count == 0)
        {
            return;
        }

        var rows = new List<(string Id, string Json)>();
        using (var read = Connection.CreateCommand())
        {
            read.CommandText = "SELECT id, json FROM ship;";
            using var reader = read.ExecuteReader();
            while (reader.Read())
            {
                rows.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        foreach (var (id, json) in rows)
        {
            string remapped = BlockPaletteMigration.RemapShipJson(json, remap);
            if (ReferenceEquals(remapped, json))
            {
                continue;
            }

            using var upd = Connection.CreateCommand();
            upd.CommandText = "UPDATE ship SET json = @j WHERE id = @id;";
            upd.AddParameter("@j", remapped);
            upd.AddParameter("@id", id);
            upd.ExecuteNonQuery();
        }
    }

    // --- Metadata ---

    public WorldMetadata? LoadMetadata()
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM world_meta WHERE id = 0;";
            var json = cmd.ExecuteScalar() as string;
            return json is null ? null : JsonSerializer.Deserialize<WorldMetadata>(json, JsonOptions);
        }
    }

    public void SaveMetadata(WorldMetadata metadata)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO world_meta (id, json) VALUES (0, @json) " +
                              "ON CONFLICT(id) DO UPDATE SET json = excluded.json;";
            cmd.AddParameter("@json", JsonSerializer.Serialize(metadata, JsonOptions));
            cmd.ExecuteNonQuery();
        }

        WriteMetaSidecar(metadata);
    }

    /// <summary>Mirrors a few headline stats into <c>world.meta.json</c> so the client world-picker can show
    /// them without opening the database. Best-effort: a sidecar write failure never blocks the real (DB)
    /// save — the picker simply falls back to showing the bare world name.</summary>
    private void WriteMetaSidecar(WorldMetadata metadata)
    {
        try
        {
            var summary = new WorldSaveSummary
            {
                WorldName = metadata.WorldName,
                PlaytimeSeconds = metadata.CumulativePlaytimeSeconds,
                LastPlayedUtc = DateTime.UtcNow.ToString("o"),
                Mode = WorldSaveSummary.ModeOf(metadata), // #3664: the picker shows each world's mode
                Seed = metadata.Seed, // #4079: and its seed
                SaveVersion = metadata.SaveVersion, // #4746: and whether an online server can open it
                Players = RosterForSidecar(), // #4495: and its players, so it can ask before a new name makes a fresh character
            };
            File.WriteAllText(_paths.MetaSidecarFile, JsonSerializer.Serialize(summary, JsonOptions));
        }
        catch
        {
            // Non-fatal: the DB is the source of truth; the sidecar is a convenience for the menu.
        }
    }

    // --- Maintenance ---

    public void RunInTransaction(Action body)
    {
        // The _gate is a Monitor (reentrant on the same thread), so the per-row write methods called inside
        // body() can re-acquire it freely. Holding it for the whole batch also keeps the transaction atomic
        // against any other thread that might write through the same connection.
        lock (_gate)
        {
            if (_inTransaction)
            {
                body(); // already inside a batch — neither database allows a nested BEGIN, so just join it
                return;
            }

            _inTransaction = true;
            TransactionsBegun++;
            Execute("BEGIN;");
            try
            {
                body();
                Execute("COMMIT;");
            }
            catch
            {
                Execute("ROLLBACK;");
                throw;
            }
            finally
            {
                _inTransaction = false;
            }
        }
    }

    public void Flush()
    {
        lock (_gate)
        {
            FlushLocked();
        }
    }

    public string CreateBackup(string label)
    {
        lock (_gate)
        {
            Flush();
            var target = BackupTarget(label);
            WriteBackupLocked(target);
            return target;
        }
    }

    public bool SupportsAutomaticBackups => true;

    private protected string BackupTarget(string label)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            label = label.Replace(c, '_');
        }

        Directory.CreateDirectory(_paths.BackupsDirectory);
        return Path.Combine(_paths.BackupsDirectory, label + BackupExtension);
    }

    private protected void Execute(string sql)
    {
        using var cmd = Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    /// <summary>Runs DDL that may legitimately fail on an up-to-date schema (e.g. an idempotent
    /// ADD COLUMN migration that the CREATE already satisfied); swallows the error.</summary>
    private protected void TryExecute(string sql)
    {
        try
        {
            Execute(sql);
        }
        catch (DbException ex) when (IsIgnorableMigrationError(ex))
        {
            // Column already exists / nothing to migrate.
        }
    }
}
