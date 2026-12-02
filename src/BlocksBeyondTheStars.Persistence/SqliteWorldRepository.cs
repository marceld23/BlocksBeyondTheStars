// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Microsoft.Data.Sqlite;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>
/// SQLite-backed savegame repository. Stores world metadata, per-block player edits and
/// player/ship snapshots. Uses WAL mode for durable, low-overhead writes suitable for
/// small self-hosted servers.
/// </summary>
public sealed partial class SqliteWorldRepository : IWorldRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private readonly SaveGamePaths _paths;
    private readonly Lock _gate = new();
    private SqliteConnection? _connection;
    // True while a RunInTransaction batch is open (manual BEGIN/COMMIT via raw SQL — all the per-row write
    // commands then run inside it at the SQLite level without each needing a SqliteTransaction object).
    // Guards against an illegal nested BEGIN so RunInTransaction can be called reentrantly.
    private bool _inTransaction;

    /// <summary>player id → its <c>player_ref</c> surrogate. Block writes are hot (every mined/placed cell), so
    /// the interning lookup must not be a round trip each time. Guarded by <see cref="_gate"/>.</summary>
    private readonly Dictionary<string, int> _playerRefCache = new(StringComparer.Ordinal);

    public string WorldDirectory => _paths.WorldDirectory;

    public SqliteWorldRepository(SaveGamePaths paths)
    {
        _paths = paths;
    }

    private SqliteConnection Connection =>
        _connection ?? throw new InvalidOperationException("Repository is not initialized. Call Initialize() first.");

    // #1506: cached, prepared commands for the hot statements. Microsoft.Data.Sqlite caches prepared
    // statements per SqliteCommand INSTANCE, so the old create-a-command-per-call pattern re-parsed ~400
    // characters of SQL on every block, fluid and fire write and on every streamed chunk's edit load. One
    // long-lived command per statement — parameters added once, values rebound per call — is prepared on first
    // use and disposed with the connection. Every caller holds _gate, so a command is never used concurrently.
    private SqliteCommand? _setBlockCmd;
    private SqliteCommand? _loadChunkEditsCmd;
    private SqliteCommand? _loadEditColumnTopsCmd;
    private SqliteCommand? _saveFluidCellCmd;
    private SqliteCommand? _deleteFluidCellCmd;
    private SqliteCommand? _saveFireCellCmd;
    private SqliteCommand? _deleteFireCellCmd;

    private SqliteCommand Prepared(ref SqliteCommand? slot, string sql, params (string Name, SqliteType Type)[] parameters)
    {
        if (slot is not null && ReferenceEquals(slot.Connection, _connection))
        {
            return slot;
        }

        slot?.Dispose();
        var cmd = Connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, type) in parameters)
        {
            cmd.Parameters.Add(name, type);
        }

        cmd.Prepare();
        slot = cmd;
        return cmd;
    }

    private void DisposePreparedCommands()
    {
        _setBlockCmd?.Dispose();
        _loadChunkEditsCmd?.Dispose();
        _loadEditColumnTopsCmd?.Dispose();
        _saveFluidCellCmd?.Dispose();
        _deleteFluidCellCmd?.Dispose();
        _saveFireCellCmd?.Dispose();
        _deleteFireCellCmd?.Dispose();
        _setBlockCmd = _loadChunkEditsCmd = _loadEditColumnTopsCmd = _saveFluidCellCmd = _deleteFluidCellCmd = _saveFireCellCmd = _deleteFireCellCmd = null;
        DisposeSoundLayerCommands(); // #3907
    }

    /// <summary>Diagnostic: how many <see cref="RunInTransaction"/> batches were opened (nested calls join the
    /// outer batch and do not count). Lets a test prove a simulation step writes as ONE transaction (#1505).</summary>
    public int TransactionsBegun { get; private set; }

    public void Initialize()
    {
        try
        {

            _paths.EnsureDirectories();

            // Unpooled (#2768): the repository keeps this one connection open for its whole life, so a pool gains nothing —
            // and a pooled handle could be disposed under it by a SqliteConnection.ClearAllPools() anywhere in the process
            // (a test class cleaning up, another component), right after Open. Disposing closes the native handle and
            // releases the file by itself.
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _paths.DatabaseFile,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Cache = SqliteCacheMode.Private,
                Pooling = false,
            }.ToString();

            _connection = new SqliteConnection(connectionString);
            _connection.Open();

            Execute("PRAGMA journal_mode=WAL;");
            Execute("PRAGMA synchronous=NORMAL;");
            Execute("PRAGMA foreign_keys=ON;");
            // #1506: a 32 MB page cache (default 2 MB) keeps the block_edit index of a built-up world in memory,
            // mmap lets reads bypass the page-copy path, and temp tables/indices stay off the disk. All three are
            // per-connection, file-format neutral, and safe on the smallest hosts (the mmap is a size CAP).
            Execute("PRAGMA cache_size=-32000;");
            Execute("PRAGMA mmap_size=268435456;");
            Execute("PRAGMA temp_store=MEMORY;");

            Execute(@"
            CREATE TABLE IF NOT EXISTS world_meta (id INTEGER PRIMARY KEY CHECK (id = 0), json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS block_edit (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                block INTEGER NOT NULL, tint INTEGER NOT NULL DEFAULT 0, glow INTEGER NOT NULL DEFAULT 0,
                shape INTEGER NOT NULL DEFAULT 0,
                owner_id INTEGER NOT NULL DEFAULT 0, edited_unix INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS player_ref (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL UNIQUE);
            CREATE TABLE IF NOT EXISTS player (id TEXT PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS ship (id TEXT PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS container (
                id TEXT PRIMARY KEY, planet TEXT NOT NULL, kind TEXT NOT NULL,
                x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL, json TEXT NOT NULL,
                filter TEXT NOT NULL DEFAULT '', lifetime REAL NOT NULL DEFAULT 0,
                owner TEXT NOT NULL DEFAULT '', owner_name TEXT NOT NULL DEFAULT '');
            CREATE TABLE IF NOT EXISTS door (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                kind TEXT NOT NULL, axisx INTEGER NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS beacon (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                label TEXT NOT NULL, owner TEXT NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS beam (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                name TEXT NOT NULL, owner TEXT NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS crystal_cell (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                kind TEXT NOT NULL, owner TEXT NOT NULL, mode INTEGER NOT NULL DEFAULT 0,
                config TEXT NOT NULL DEFAULT '', label TEXT NOT NULL DEFAULT '', PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS base_claim (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                name TEXT NOT NULL, owner TEXT NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS base_pad (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                name TEXT NOT NULL, owner TEXT NOT NULL, access INTEGER NOT NULL DEFAULT 1, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS alliance (
                a TEXT NOT NULL, b TEXT NOT NULL, formed TEXT NOT NULL, PRIMARY KEY (a, b));
            CREATE TABLE IF NOT EXISTS crew (
                id TEXT PRIMARY KEY, name TEXT NOT NULL, owner TEXT NOT NULL, created TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS crew_member (
                crew_id TEXT NOT NULL, player_id TEXT NOT NULL, joined TEXT NOT NULL, PRIMARY KEY (crew_id, player_id));
            CREATE TABLE IF NOT EXISTS story_state (story_id TEXT PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS named_blob (key TEXT PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS location_status (id TEXT PRIMARY KEY, status TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS mission (id TEXT PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS space_structure (
                id TEXT PRIMARY KEY, owner TEXT NOT NULL, name TEXT NOT NULL, location TEXT NOT NULL,
                px REAL NOT NULL, py REAL NOT NULL, pz REAL NOT NULL, boardable INTEGER NOT NULL, blocks TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS structure_edit (
                structure TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                block INTEGER NOT NULL, shape INTEGER NOT NULL DEFAULT 0, PRIMARY KEY (structure, x, y, z));
            CREATE TABLE IF NOT EXISTS flora_regrow (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                block INTEGER NOT NULL, timer REAL NOT NULL, tint INTEGER NOT NULL DEFAULT 0, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS weather_deposit (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                block INTEGER NOT NULL, timer REAL NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS fluid_cell (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                level INTEGER NOT NULL, falling INTEGER NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS fluid_source (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS fire_cell (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                remaining REAL NOT NULL, gen INTEGER NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS block_palette (numeric_id INTEGER PRIMARY KEY, key TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS paint_design (
                id INTEGER PRIMARY KEY, owner TEXT NOT NULL, pixels TEXT NOT NULL,
                owner_name TEXT NOT NULL DEFAULT '');
            CREATE TABLE IF NOT EXISTS paint_report (
                reporter TEXT NOT NULL, owner TEXT NOT NULL, design_id INTEGER NOT NULL,
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                created_unix INTEGER NOT NULL, kind TEXT NOT NULL DEFAULT 'paint');
            CREATE TABLE IF NOT EXISTS player_report (
                id INTEGER PRIMARY KEY AUTOINCREMENT, kind TEXT NOT NULL,
                reporter TEXT NOT NULL, reporter_name TEXT NOT NULL, target TEXT NOT NULL, target_name TEXT NOT NULL,
                note TEXT NOT NULL, planet TEXT NOT NULL, has_pos INTEGER NOT NULL, x REAL NOT NULL, y REAL NOT NULL, z REAL NOT NULL,
                evidence TEXT NOT NULL, created_unix INTEGER NOT NULL, state TEXT NOT NULL DEFAULT 'open',
                handled_by TEXT NOT NULL DEFAULT '', handled_unix INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS custom_shape (
                id INTEGER PRIMARY KEY, owner TEXT NOT NULL, owner_name TEXT NOT NULL,
                name TEXT NOT NULL, voxels TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS world_texture (
                key TEXT PRIMARY KEY, frames INTEGER NOT NULL, fps INTEGER NOT NULL, data TEXT NOT NULL,
                owner TEXT NOT NULL, owner_name TEXT NOT NULL, created_unix INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS structure_overlay (
                planet TEXT NOT NULL, key TEXT NOT NULL, data BLOB NOT NULL, PRIMARY KEY (planet, key));");
            // (Landing pads are deterministic + live-occupancy now — no per-player landing_zone table; item 38.)
            EnsureSoundLayerSchema(); // #3907: the other side's sound blocks, a table of their own
            EnsurePosterSchema(); // #4141: posters, keyed by scope (a world or a ship) + id

            // Migrate older saves to carry per-voxel colour modifiers (dyed blocks / coloured lights). The
            // columns are added if absent; on a fresh DB they already exist from the CREATE above, so the
            // ALTERs throw "duplicate column" and are harmlessly ignored.
            TryExecute("ALTER TABLE block_edit ADD COLUMN tint INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE block_edit ADD COLUMN glow INTEGER NOT NULL DEFAULT 0;");
            // Migrate older saves to carry the per-voxel shape descriptor (non-cube building forms). Same pattern:
            // harmlessly ignored on a fresh DB where the CREATE already added the column.
            TryExecute("ALTER TABLE block_edit ADD COLUMN shape INTEGER NOT NULL DEFAULT 0;");

            // #1943: furniture built into a ship keeps its form — older saves default to the cube they stored.
            TryExecute("ALTER TABLE structure_edit ADD COLUMN shape INTEGER NOT NULL DEFAULT 0;");

            // Block attribution (issue #490): who last changed a cell, and when. The owner is an interned integer
            // rather than the player name — measured at +13.5 % on this table versus +24 % for the name as TEXT,
            // and this is the one table that grows with play. 0 = unknown, which is what every pre-existing row
            // keeps: there is no way to back-fill who built what before this shipped.
            TryExecute("ALTER TABLE block_edit ADD COLUMN owner_id INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE block_edit ADD COLUMN edited_unix INTEGER NOT NULL DEFAULT 0;");

            // Player-designed forms (#843) share the report table with paint. Rows written before this shipped
            // are all paint reports, which is exactly what the column default says.
            TryExecute("ALTER TABLE paint_report ADD COLUMN kind TEXT NOT NULL DEFAULT 'paint';");
            // Attribution for copied designs (#846): pre-existing designs simply have no designer name on record.
            TryExecute("ALTER TABLE paint_design ADD COLUMN owner_name TEXT NOT NULL DEFAULT '';");
            // Per-container stash filter (#1032): '' = no filter, which is what every pre-existing crate keeps.
            TryExecute("ALTER TABLE container ADD COLUMN filter TEXT NOT NULL DEFAULT '';");
            // Creature-loot drop packets expire (#1312): remaining lifetime in seconds, 0 = never (every
            // pre-existing packet is mining overflow and keeps the #853 promise that nothing is destroyed).
            TryExecute("ALTER TABLE container ADD COLUMN lifetime REAL NOT NULL DEFAULT 0;");
            // Owner-locked crates (#3294): '' = anybody's, which is every pre-existing container.
            TryExecute("ALTER TABLE container ADD COLUMN owner TEXT NOT NULL DEFAULT '';");
            TryExecute("ALTER TABLE container ADD COLUMN owner_name TEXT NOT NULL DEFAULT '';");
            // Player-station stamp anchor (#1481): 0 = never stamped, so a pre-existing station anchors itself on its
            // first boarding after the upgrade, exactly where the old min-of-cells stamp put it.
            TryExecute("ALTER TABLE space_structure ADD COLUMN stamped INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE space_structure ADD COLUMN smin_x INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE space_structure ADD COLUMN smin_y INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE space_structure ADD COLUMN smin_z INTEGER NOT NULL DEFAULT 0;");
            // A fruit grows back in its tree kind's colour (#2038): the cell's tint modifier, 0 for every other plant.
            TryExecute("ALTER TABLE flora_regrow ADD COLUMN tint INTEGER NOT NULL DEFAULT 0;");
            // #2253: who hung a player-built door — only their own (or their alliance's) Crystal Net may lock it.
            TryExecute("ALTER TABLE door ADD COLUMN owner TEXT NOT NULL DEFAULT '';");
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 11 or 26)
        {
            throw new InvalidDataException(
                $"SQLite database is corrupted: {_paths.DatabaseFile}",
                ex);
        }
    }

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

    /// <summary>#2751: what a copy taken before a block-id remap had on record — its file, its block palette and the save
    /// version of the build that wrote it last (1 when it carries none).</summary>
    public sealed record PreRemapBackup(string File, IReadOnlyDictionary<ushort, string> Palette, int SaveVersion);

    /// <summary>
    /// #2751: the finished copies taken before a block-id remap (<see cref="BackupRotation.PreRemapPrefix"/>) in this save's
    /// backups folder, oldest first, each with the palette and save version it had on record — what the save looked like
    /// right before that remap. Every copy is opened read-only on a connection of its own and never written; one that
    /// cannot be read (no palette table, locked, damaged) is skipped. SQLite only: the browser save keeps no such copies.
    /// </summary>
    public IReadOnlyList<PreRemapBackup> ReadPreRemapBackups()
    {
        var result = new List<PreRemapBackup>();
        string[] files;
        try
        {
            files = Directory.Exists(_paths.BackupsDirectory)
                ? Directory.GetFiles(_paths.BackupsDirectory, BackupRotation.PreRemapPrefix + "*")
                : Array.Empty<string>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return result;
        }

        foreach (string file in files.Where(f => f.EndsWith(".db", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.Ordinal))
        {
            try
            {
                var connectionString = new SqliteConnectionStringBuilder
                {
                    DataSource = file,
                    Mode = SqliteOpenMode.ReadOnly,
                    Pooling = false,
                }.ToString();
                using var connection = new SqliteConnection(connectionString);
                connection.Open();

                var palette = new Dictionary<ushort, string>();
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT numeric_id, key FROM block_palette;";
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        palette[(ushort)reader.GetInt32(0)] = reader.GetString(1);
                    }
                }

                int saveVersion = 1;
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT json FROM world_meta WHERE id = 0;";
                    if (cmd.ExecuteScalar() is string json && JsonSerializer.Deserialize<WorldMetadata>(json, JsonOptions) is { } meta)
                    {
                        saveVersion = meta.SaveVersion;
                    }
                }

                result.Add(new PreRemapBackup(file, palette, saveVersion));
            }
            catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or JsonException)
            {
                // not readable as a save copy — skipped
            }
        }

        return result;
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
            cmd.CommandText = "INSERT INTO block_palette (numeric_id, key) VALUES ($id, $k);";
            cmd.Parameters.AddWithValue("$id", (int)kv.Key);
            cmd.Parameters.AddWithValue("$k", kv.Value);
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
            upd.CommandText = "UPDATE space_structure SET blocks = $b WHERE id = $id;";
            upd.Parameters.AddWithValue("$b", remapped);
            upd.Parameters.AddWithValue("$id", id);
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
            upd.CommandText = "UPDATE ship SET json = $j WHERE id = $id;";
            upd.Parameters.AddWithValue("$j", remapped);
            upd.Parameters.AddWithValue("$id", id);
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
            cmd.CommandText = "INSERT INTO world_meta (id, json) VALUES (0, $json) " +
                              "ON CONFLICT(id) DO UPDATE SET json = excluded.json;";
            cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(metadata, JsonOptions));
            cmd.ExecuteNonQuery();
        }

        WriteMetaSidecar(metadata);
    }

    /// <summary>Mirrors a few headline stats into <c>world.meta.json</c> so the client world-picker can show
    /// them without opening this SQLite DB. Best-effort: a sidecar write failure never blocks the real (DB)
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
            };
            File.WriteAllText(_paths.MetaSidecarFile, JsonSerializer.Serialize(summary, JsonOptions));
        }
        catch
        {
            // Non-fatal: the DB is the source of truth; the sidecar is a convenience for the menu.
        }
    }

    // --- Block edits ---

    public void SetBlock(string planet, Vector3i worldPosition, ushort block, int tint = 0, int glow = 0, int shape = 0, string owner = "")
    {
        lock (_gate)
        {
            // A server-internal write (worldgen stamp, flora regrowth, structure placement) carries no owner and
            // must not clear an existing one: if a player dyed a block and the world later re-stamps that cell,
            // "who touched this last" is still more useful than nothing. Hence the COALESCE-style keep below.
            int ownerId = string.IsNullOrEmpty(owner) ? 0 : InternPlayerLocked(owner);
            long now = ownerId == 0 ? 0 : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            var cmd = Prepared(ref _setBlockCmd,
                "INSERT INTO block_edit (planet, x, y, z, block, tint, glow, shape, owner_id, edited_unix) " +
                "VALUES ($p, $x, $y, $z, $b, $t, $g, $s, $o, $u) " +
                "ON CONFLICT(planet, x, y, z) DO UPDATE SET block = excluded.block, tint = excluded.tint, " +
                "glow = excluded.glow, shape = excluded.shape, " +
                "owner_id = CASE WHEN excluded.owner_id = 0 THEN block_edit.owner_id ELSE excluded.owner_id END, " +
                "edited_unix = CASE WHEN excluded.owner_id = 0 THEN block_edit.edited_unix ELSE excluded.edited_unix END;",
                ("$p", SqliteType.Text), ("$x", SqliteType.Integer), ("$y", SqliteType.Integer), ("$z", SqliteType.Integer),
                ("$b", SqliteType.Integer), ("$t", SqliteType.Integer), ("$g", SqliteType.Integer), ("$s", SqliteType.Integer),
                ("$o", SqliteType.Integer), ("$u", SqliteType.Integer));
            var ps = cmd.Parameters;
            ps[0].Value = planet;
            ps[1].Value = worldPosition.X;
            ps[2].Value = worldPosition.Y;
            ps[3].Value = worldPosition.Z;
            ps[4].Value = (int)block;
            ps[5].Value = tint;
            ps[6].Value = glow;
            ps[7].Value = shape;
            ps[8].Value = ownerId;
            ps[9].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Maps a player id to its small integer surrogate, inserting it on first use. Callers hold
    /// <c>_gate</c>. Cached in memory because block writes are hot — one dictionary hit per mined block instead
    /// of a round trip.</summary>
    private int InternPlayerLocked(string playerId)
    {
        if (_playerRefCache.TryGetValue(playerId, out int cached))
        {
            return cached;
        }

        using var cmd = Connection.CreateCommand();
        cmd.CommandText = "INSERT INTO player_ref (name) VALUES ($n) ON CONFLICT(name) DO NOTHING; " +
                          "SELECT id FROM player_ref WHERE name = $n;";
        cmd.Parameters.AddWithValue("$n", playerId);
        int id = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        _playerRefCache[playerId] = id;
        return id;
    }

    /// <summary>Reverse of <see cref="InternPlayerLocked"/>: surrogate → player id, empty when unknown.</summary>
    private string PlayerRefNameLocked(int id)
    {
        if (id <= 0)
        {
            return string.Empty;
        }

        using var cmd = Connection.CreateCommand();
        cmd.CommandText = "SELECT name FROM player_ref WHERE id = $i;";
        cmd.Parameters.AddWithValue("$i", id);
        return cmd.ExecuteScalar() as string ?? string.Empty;
    }

    public (string Owner, DateTime? EditedUtc)? GetBlockAttribution(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT owner_id, edited_unix FROM block_edit WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", worldPosition.X);
            cmd.Parameters.AddWithValue("$y", worldPosition.Y);
            cmd.Parameters.AddWithValue("$z", worldPosition.Z);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                return null; // untouched cell — still the procedural baseline
            }

            int ownerId = reader.GetInt32(0);
            long unix = reader.GetInt64(1);
            reader.Close();
            return (PlayerRefNameLocked(ownerId),
                unix > 0 ? DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime : null);
        }
    }

    public void DeleteBlockEdits(string planet, Vector3i min, Vector3i max)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM block_edit WHERE planet = $p " +
                              "AND x BETWEEN $minx AND $maxx AND y BETWEEN $miny AND $maxy AND z BETWEEN $minz AND $maxz;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$minx", min.X);
            cmd.Parameters.AddWithValue("$maxx", max.X);
            cmd.Parameters.AddWithValue("$miny", min.Y);
            cmd.Parameters.AddWithValue("$maxy", max.Y);
            cmd.Parameters.AddWithValue("$minz", min.Z);
            cmd.Parameters.AddWithValue("$maxz", max.Z);
            cmd.ExecuteNonQuery();
        }
    }

    public bool HasPlayerBlockEdits(string planet, Vector3i min, Vector3i max)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM block_edit WHERE planet = $p AND owner_id <> 0 " +
                              "AND x BETWEEN $minx AND $maxx AND y BETWEEN $miny AND $maxy AND z BETWEEN $minz AND $maxz " +
                              "LIMIT 1;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$minx", min.X);
            cmd.Parameters.AddWithValue("$maxx", max.X);
            cmd.Parameters.AddWithValue("$miny", min.Y);
            cmd.Parameters.AddWithValue("$maxy", max.Y);
            cmd.Parameters.AddWithValue("$minz", min.Z);
            cmd.Parameters.AddWithValue("$maxz", max.Z);
            return cmd.ExecuteScalar() is not null;
        }
    }

    public bool HasPlayerBuiltBlocks(string planet, Vector3i min, Vector3i max, IReadOnlyCollection<ushort> passable)
    {
        // The id list holds integers the server built itself (never player text), so it is inlined like ListBlockEditsMatching's;
        // the box and the planet stay parameters. #3176: a cell still holding the weather snow (or festival deposit) it tracks is the sky's.
        string except = passable.Count == 0 ? "-1" : string.Join(",", passable.Select(b => ((int)b).ToString(CultureInfo.InvariantCulture)));
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM block_edit WHERE planet = $p AND owner_id <> 0 AND block <> 0 " +
                              $"AND block NOT IN ({except}) " +
                              "AND x BETWEEN $minx AND $maxx AND y BETWEEN $miny AND $maxy AND z BETWEEN $minz AND $maxz " +
                              "AND NOT EXISTS (SELECT 1 FROM weather_deposit d WHERE d.planet = block_edit.planet AND d.x = block_edit.x AND d.y = block_edit.y AND d.z = block_edit.z AND d.block = block_edit.block) LIMIT 1;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$minx", min.X);
            cmd.Parameters.AddWithValue("$maxx", max.X);
            cmd.Parameters.AddWithValue("$miny", min.Y);
            cmd.Parameters.AddWithValue("$maxy", max.Y);
            cmd.Parameters.AddWithValue("$minz", min.Z);
            cmd.Parameters.AddWithValue("$maxz", max.Z);
            return cmd.ExecuteScalar() is not null;
        }
    }

    public bool TryGetPlayerBlockEditBounds(string planet, Vector3i min, Vector3i max, out Vector3i lo, out Vector3i hi)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT MIN(x), MAX(x), MIN(y), MAX(y), MIN(z), MAX(z) FROM block_edit " +
                              "WHERE planet = $p AND owner_id <> 0 " +
                              "AND x BETWEEN $minx AND $maxx AND y BETWEEN $miny AND $maxy AND z BETWEEN $minz AND $maxz;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$minx", min.X);
            cmd.Parameters.AddWithValue("$maxx", max.X);
            cmd.Parameters.AddWithValue("$miny", min.Y);
            cmd.Parameters.AddWithValue("$maxy", max.Y);
            cmd.Parameters.AddWithValue("$minz", min.Z);
            cmd.Parameters.AddWithValue("$maxz", max.Z);
            using var reader = cmd.ExecuteReader();
            if (!reader.Read() || reader.IsDBNull(0))
            {
                lo = hi = default;
                return false; // the aggregates come back NULL when no row matches
            }

            lo = new Vector3i(reader.GetInt32(0), reader.GetInt32(2), reader.GetInt32(4));
            hi = new Vector3i(reader.GetInt32(1), reader.GetInt32(3), reader.GetInt32(5));
            return true;
        }
    }

    public IReadOnlyList<ChunkCoord> ListPlayerEditedChunks(string planet, Vector3i min, Vector3i max, int limit)
    {
        var result = new List<ChunkCoord>();
        if (limit <= 0)
        {
            return result;
        }

        lock (_gate)
        {
            // SQLite's >> sign-extends a negative left operand, so the shift is the floor division WorldToChunk does
            // (ChunkSize 16 = 1 << 4; the repository tests pin negative cells).
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT x >> 4, y >> 4, z >> 4 FROM block_edit " +
                              "WHERE planet = $p AND owner_id <> 0 " +
                              "AND x BETWEEN $minx AND $maxx AND y BETWEEN $miny AND $maxy AND z BETWEEN $minz AND $maxz LIMIT $limit;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$minx", min.X);
            cmd.Parameters.AddWithValue("$maxx", max.X);
            cmd.Parameters.AddWithValue("$miny", min.Y);
            cmd.Parameters.AddWithValue("$maxy", max.Y);
            cmd.Parameters.AddWithValue("$minz", min.Z);
            cmd.Parameters.AddWithValue("$maxz", max.Z);
            cmd.Parameters.AddWithValue("$limit", limit);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new ChunkCoord(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2)));
            }
        }

        return result;
    }

    public IReadOnlyList<BlockEdit> ListBlockEditsMatching(string planet, Vector3i min, Vector3i max,
        IReadOnlyCollection<ushort> blocks, IReadOnlyCollection<int> shapeIndices, int limit)
    {
        var result = new List<BlockEdit>();
        if ((blocks.Count == 0 && shapeIndices.Count == 0) || limit <= 0)
        {
            return result;
        }

        // The id lists are integers the server built itself (never player text), so they are inlined; the box and
        // the planet stay parameters.
        string blockList = blocks.Count == 0 ? "-1" : string.Join(",", blocks.Select(b => ((int)b).ToString(CultureInfo.InvariantCulture)));
        string shapeList = shapeIndices.Count == 0 ? "-1" : string.Join(",", shapeIndices.Select(s => s.ToString(CultureInfo.InvariantCulture)));
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, tint, glow, shape FROM block_edit WHERE planet = $p AND block <> 0 " +
                              "AND x BETWEEN $minx AND $maxx AND y BETWEEN $miny AND $maxy AND z BETWEEN $minz AND $maxz " +
                              $"AND (block IN ({blockList}) OR ((shape >> 2) & 63) IN ({shapeList})) LIMIT $lim;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$minx", min.X);
            cmd.Parameters.AddWithValue("$maxx", max.X);
            cmd.Parameters.AddWithValue("$miny", min.Y);
            cmd.Parameters.AddWithValue("$maxy", max.Y);
            cmd.Parameters.AddWithValue("$minz", min.Z);
            cmd.Parameters.AddWithValue("$maxz", max.Z);
            cmd.Parameters.AddWithValue("$lim", limit);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var pos = new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
                result.Add(new BlockEdit(pos, (ushort)reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6)));
            }
        }

        return result;
    }

    public bool HasAnyBlockEdits(string planet)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            // A structure overlay is a worldgen stamp too (generation 39) — a body whose only stamp is a landmark was materialised.
            cmd.CommandText = "SELECT 1 WHERE EXISTS (SELECT 1 FROM block_edit WHERE planet = $p) " +
                              "OR EXISTS (SELECT 1 FROM structure_overlay WHERE planet = $p);";
            cmd.Parameters.AddWithValue("$p", planet);
            return cmd.ExecuteScalar() is not null;
        }
    }

    public IReadOnlyList<BlockEdit> LoadChunkEdits(string planet, ChunkCoord chunk)
    {
        var origin = WorldConstants.ChunkOrigin(chunk);
        int maxX = origin.X + WorldConstants.ChunkSize - 1;
        int maxY = origin.Y + WorldConstants.ChunkSize - 1;
        int maxZ = origin.Z + WorldConstants.ChunkSize - 1;

        var result = new List<BlockEdit>();
        lock (_gate)
        {
            // Attribution (owner_id/edited_unix) is deliberately NOT selected here: this runs for every streamed
            // chunk and the mesher has no use for it. Admin queries fetch it per cell via GetBlockAttribution.
            var cmd = Prepared(ref _loadChunkEditsCmd,
                "SELECT x, y, z, block, tint, glow, shape FROM block_edit WHERE planet = $p " +
                "AND x BETWEEN $minx AND $maxx AND y BETWEEN $miny AND $maxy AND z BETWEEN $minz AND $maxz;",
                ("$p", SqliteType.Text), ("$minx", SqliteType.Integer), ("$maxx", SqliteType.Integer),
                ("$miny", SqliteType.Integer), ("$maxy", SqliteType.Integer), ("$minz", SqliteType.Integer), ("$maxz", SqliteType.Integer));
            var ps = cmd.Parameters;
            ps[0].Value = planet;
            ps[1].Value = origin.X;
            ps[2].Value = maxX;
            ps[3].Value = origin.Y;
            ps[4].Value = maxY;
            ps[5].Value = origin.Z;
            ps[6].Value = maxZ;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var pos = new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
                result.Add(new BlockEdit(pos, (ushort)reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6)));
            }
        }

        return result;
    }

    /// <summary>
    /// The far-tile column query (#1821). The inner query finds each column's top non-air y inside the box —
    /// a range scan on the (planet, x, y, z) key. The outer side MUST be the key lookup of exactly those rows:
    /// written as a plain JOIN, SQLite put <c>block_edit e</c> on the outer side with only <c>planet = ?</c> to
    /// search on, i.e. a scan of EVERY edit on the planet per tile, plus a bloom filter over the subquery. On a
    /// city save (808k edits) that was 50–90 ms per tile — empty desert tiles included — and the client asks for
    /// 48 tiles a second after joining, so the tick stalled for a minute and doors opened seconds late (#1871).
    /// <c>CROSS JOIN</c> is SQLite's documented way to pin the join order: the subquery drives, <c>e</c> is
    /// looked up by its full key (0–19 ms on the same save). Internal so a test can pin the plan.
    /// </summary>
    internal const string EditColumnTopsSql =
        "SELECT e.x, e.y, e.z, e.block, e.tint FROM (" +
        "SELECT x, z, MAX(y) AS top FROM block_edit WHERE planet = $p AND block <> 0 " +
        "AND x BETWEEN $minx AND $maxx AND z BETWEEN $minz AND $maxz GROUP BY x, z) t " +
        "CROSS JOIN block_edit e ON e.planet = $p AND e.x = t.x AND e.y = t.top AND e.z = t.z;";

    /// <summary>Test seam (#1871): SQLite's query plan for <see cref="EditColumnTopsSql"/>, one detail line per
    /// step — the test pins the join order (a full-key lookup on <c>e</c>, no automatic index, no planet-wide scan).</summary>
    internal IReadOnlyList<string> ExplainEditColumnTopsForTest()
    {
        var plan = new List<string>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "EXPLAIN QUERY PLAN " + EditColumnTopsSql;
            cmd.Parameters.AddWithValue("$p", "plan");
            cmd.Parameters.AddWithValue("$minx", 0);
            cmd.Parameters.AddWithValue("$maxx", 63);
            cmd.Parameters.AddWithValue("$minz", 0);
            cmd.Parameters.AddWithValue("$maxz", 63);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                plan.Add(reader.GetString(reader.FieldCount - 1)); // the "detail" column comes last
            }
        }

        return plan;
    }

    public IReadOnlyList<EditColumnTop> LoadEditColumnTops(string planet, int minX, int minZ, int maxX, int maxZ)
    {
        var result = new List<EditColumnTop>();
        lock (_gate)
        {
            var cmd = Prepared(ref _loadEditColumnTopsCmd, EditColumnTopsSql,
                ("$p", SqliteType.Text), ("$minx", SqliteType.Integer), ("$maxx", SqliteType.Integer),
                ("$minz", SqliteType.Integer), ("$maxz", SqliteType.Integer));
            var ps = cmd.Parameters;
            ps[0].Value = planet;
            ps[1].Value = minX;
            ps[2].Value = maxX;
            ps[3].Value = minZ;
            ps[4].Value = maxZ;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new EditColumnTop(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2),
                    (ushort)reader.GetInt32(3), reader.GetInt32(4)));
            }
        }

        return result;
    }

    // --- Players ---

    public PlayerState? LoadPlayer(string playerId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM player WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", playerId);
            var json = cmd.ExecuteScalar() as string;
            if (json is null)
            {
                return null;
            }

            return StateMapper.PlayerFromJson(json, playerId, JsonOptions);
        }
    }

    public void SavePlayer(PlayerState player)
    {
        var json = JsonSerializer.Serialize(StateMapper.ToSnapshot(player), JsonOptions);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO player (id, json) VALUES ($id, $json) " +
                              "ON CONFLICT(id) DO UPDATE SET json = excluded.json;";
            cmd.Parameters.AddWithValue("$id", player.PlayerId);
            cmd.Parameters.AddWithValue("$json", json);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<string> ListPlayerIds()
    {
        var ids = new List<string>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id FROM player;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                ids.Add(reader.GetString(0));
            }
        }

        return ids;
    }

    // --- Ship ---

    public ShipState? LoadShip(string shipId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM ship WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", shipId);
            var json = cmd.ExecuteScalar() as string;
            if (json is null)
            {
                return null;
            }

            var snapshot = JsonSerializer.Deserialize<ShipSnapshot>(json, JsonOptions)!;
            return StateMapper.FromSnapshot(snapshot);
        }
    }

    public void SaveShip(string shipId, ShipState ship)
    {
        var json = JsonSerializer.Serialize(StateMapper.ToSnapshot(ship), JsonOptions);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO ship (id, json) VALUES ($id, $json) " +
                              "ON CONFLICT(id) DO UPDATE SET json = excluded.json;";
            cmd.Parameters.AddWithValue("$id", shipId);
            cmd.Parameters.AddWithValue("$json", json);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Containers ---

    public void SaveContainer(StoredContainer container)
    {
        var json = JsonSerializer.Serialize(container.Items, JsonOptions);
        var filter = container.Filter.Count == 0 ? string.Empty : JsonSerializer.Serialize(container.Filter, JsonOptions);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO container (id, planet, kind, x, y, z, json, filter, lifetime, owner, owner_name) " +
                              "VALUES ($id, $p, $k, $x, $y, $z, $json, $filter, $lifetime, $owner, $ownerName) " +
                              "ON CONFLICT(id) DO UPDATE SET planet=excluded.planet, kind=excluded.kind, " +
                              "x=excluded.x, y=excluded.y, z=excluded.z, json=excluded.json, filter=excluded.filter, " +
                              "lifetime=excluded.lifetime, owner=excluded.owner, owner_name=excluded.owner_name;";
            cmd.Parameters.AddWithValue("$id", container.Id);
            cmd.Parameters.AddWithValue("$p", container.Planet);
            cmd.Parameters.AddWithValue("$k", container.Kind);
            cmd.Parameters.AddWithValue("$x", container.Position.X);
            cmd.Parameters.AddWithValue("$y", container.Position.Y);
            cmd.Parameters.AddWithValue("$z", container.Position.Z);
            cmd.Parameters.AddWithValue("$json", json);
            cmd.Parameters.AddWithValue("$filter", filter);
            cmd.Parameters.AddWithValue("$lifetime", container.LifetimeLeft);
            cmd.Parameters.AddWithValue("$owner", container.Owner ?? string.Empty); // #3294
            cmd.Parameters.AddWithValue("$ownerName", container.OwnerName ?? string.Empty);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredContainer> ListContainers(string planet)
    {
        var result = new List<StoredContainer>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, kind, x, y, z, json, filter, lifetime, owner, owner_name FROM container WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var filterJson = reader.GetString(6);
                result.Add(new StoredContainer
                {
                    Id = reader.GetString(0),
                    Planet = planet,
                    Kind = reader.GetString(1),
                    Position = new Vector3i(reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4)),
                    Items = JsonSerializer.Deserialize<List<ItemStack>>(reader.GetString(5), JsonOptions) ?? new List<ItemStack>(),
                    Filter = filterJson.Length == 0
                        ? new List<string>()
                        : JsonSerializer.Deserialize<List<string>>(filterJson, JsonOptions) ?? new List<string>(),
                    LifetimeLeft = reader.GetDouble(7),
                    Owner = reader.GetString(8), // #3294
                    OwnerName = reader.GetString(9),
                });
            }
        }

        return result;
    }

    public void DeleteContainer(string id)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM container WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Doors (player-built) ---

    public void SaveDoor(StoredDoor door)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO door (planet, x, y, z, kind, axisx, owner) " +
                              "VALUES ($p, $x, $y, $z, $k, $a, $o) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET kind=excluded.kind, axisx=excluded.axisx, owner=excluded.owner;";
            cmd.Parameters.AddWithValue("$p", door.Planet);
            cmd.Parameters.AddWithValue("$x", door.X);
            cmd.Parameters.AddWithValue("$y", door.Y);
            cmd.Parameters.AddWithValue("$z", door.Z);
            cmd.Parameters.AddWithValue("$k", door.Kind);
            cmd.Parameters.AddWithValue("$a", door.AxisX ? 1 : 0);
            cmd.Parameters.AddWithValue("$o", door.Owner);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredDoor> ListDoors(string planet)
    {
        var result = new List<StoredDoor>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, kind, axisx, owner FROM door WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredDoor
                {
                    Planet = planet,
                    X = reader.GetInt32(0),
                    Y = reader.GetInt32(1),
                    Z = reader.GetInt32(2),
                    Kind = reader.GetString(3),
                    AxisX = reader.GetInt32(4) != 0,
                    Owner = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                });
            }
        }

        return result;
    }

    public void DeleteDoor(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM door WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", x);
            cmd.Parameters.AddWithValue("$y", y);
            cmd.Parameters.AddWithValue("$z", z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Flora regrowth (harvested plants returning on their cell) ---

    public void SaveFloraRegrow(string planet, Vector3i worldPosition, ushort block, double timer, int tint = 0)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO flora_regrow (planet, x, y, z, block, timer, tint) " +
                              "VALUES ($p, $x, $y, $z, $b, $t, $c) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET block=excluded.block, timer=excluded.timer, tint=excluded.tint;";
            cmd.Parameters.AddWithValue("$c", tint);
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", worldPosition.X);
            cmd.Parameters.AddWithValue("$y", worldPosition.Y);
            cmd.Parameters.AddWithValue("$z", worldPosition.Z);
            cmd.Parameters.AddWithValue("$b", block);
            cmd.Parameters.AddWithValue("$t", timer);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredFloraRegrow> ListFloraRegrow(string planet)
    {
        var result = new List<StoredFloraRegrow>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, timer, tint FROM flora_regrow WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredFloraRegrow(
                    new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2)),
                    (ushort)reader.GetInt32(3),
                    reader.GetDouble(4),
                    reader.GetInt32(5)));
            }
        }

        return result;
    }

    public void DeleteFloraRegrow(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM flora_regrow WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", worldPosition.X);
            cmd.Parameters.AddWithValue("$y", worldPosition.Y);
            cmd.Parameters.AddWithValue("$z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Weather deposits (snow the sky laid down, so the melt pass can tell it from player snow — #900) ---

    public void SaveWeatherDeposit(string planet, Vector3i worldPosition, ushort block, double timer)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO weather_deposit (planet, x, y, z, block, timer) " +
                              "VALUES ($p, $x, $y, $z, $b, $t) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET block=excluded.block, timer=excluded.timer;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", worldPosition.X);
            cmd.Parameters.AddWithValue("$y", worldPosition.Y);
            cmd.Parameters.AddWithValue("$z", worldPosition.Z);
            cmd.Parameters.AddWithValue("$b", block);
            cmd.Parameters.AddWithValue("$t", timer);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredWeatherDeposit> ListWeatherDeposits(string planet)
    {
        var result = new List<StoredWeatherDeposit>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, timer FROM weather_deposit WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredWeatherDeposit(
                    new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2)),
                    (ushort)reader.GetInt32(3),
                    reader.GetDouble(4)));
            }
        }

        return result;
    }

    public void DeleteWeatherDeposit(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM weather_deposit WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", worldPosition.X);
            cmd.Parameters.AddWithValue("$y", worldPosition.Y);
            cmd.Parameters.AddWithValue("$z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Flowing fluid cells (level state, so a restart doesn't promote them to sources — #657) ---

    public void SaveFluidCell(string planet, Vector3i worldPosition, byte level, bool falling)
    {
        lock (_gate)
        {
            var cmd = Prepared(ref _saveFluidCellCmd,
                "INSERT INTO fluid_cell (planet, x, y, z, level, falling) " +
                "VALUES ($p, $x, $y, $z, $l, $f) " +
                "ON CONFLICT(planet, x, y, z) DO UPDATE SET level=excluded.level, falling=excluded.falling;",
                ("$p", SqliteType.Text), ("$x", SqliteType.Integer), ("$y", SqliteType.Integer), ("$z", SqliteType.Integer),
                ("$l", SqliteType.Integer), ("$f", SqliteType.Integer));
            var ps = cmd.Parameters;
            ps[0].Value = planet;
            ps[1].Value = worldPosition.X;
            ps[2].Value = worldPosition.Y;
            ps[3].Value = worldPosition.Z;
            ps[4].Value = (int)level;
            ps[5].Value = falling ? 1 : 0;
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredFluidCell> ListFluidCells(string planet)
    {
        var result = new List<StoredFluidCell>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, level, falling FROM fluid_cell WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredFluidCell(
                    new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2)),
                    (byte)reader.GetInt32(3),
                    reader.GetInt32(4) != 0));
            }
        }

        return result;
    }

    public void DeleteFluidCell(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            var cmd = Prepared(ref _deleteFluidCellCmd,
                "DELETE FROM fluid_cell WHERE planet = $p AND x = $x AND y = $y AND z = $z;",
                ("$p", SqliteType.Text), ("$x", SqliteType.Integer), ("$y", SqliteType.Integer), ("$z", SqliteType.Integer));
            var ps = cmd.Parameters;
            ps[0].Value = planet;
            ps[1].Value = worldPosition.X;
            ps[2].Value = worldPosition.Y;
            ps[3].Value = worldPosition.Z;
            cmd.ExecuteNonQuery();
        }
    }

    // --- Player-placed water sources (#2515) ---

    public void SaveFluidSource(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT OR IGNORE INTO fluid_source (planet, x, y, z) VALUES ($p, $x, $y, $z);";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", worldPosition.X);
            cmd.Parameters.AddWithValue("$y", worldPosition.Y);
            cmd.Parameters.AddWithValue("$z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<Vector3i> ListFluidSources(string planet)
    {
        var result = new List<Vector3i>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z FROM fluid_source WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2)));
            }
        }

        return result;
    }

    public void DeleteFluidSource(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM fluid_source WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", worldPosition.X);
            cmd.Parameters.AddWithValue("$y", worldPosition.Y);
            cmd.Parameters.AddWithValue("$z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }

    public int MarkPlacedWaterSources(ushort waterBlock)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText =
                "INSERT OR IGNORE INTO fluid_source (planet, x, y, z) " +
                "SELECT e.planet, e.x, e.y, e.z FROM block_edit e " +
                "WHERE e.block = $w AND e.owner_id <> 0 AND NOT EXISTS (" +
                "SELECT 1 FROM fluid_cell f WHERE f.planet = e.planet AND f.x = e.x AND f.y = e.y AND f.z = e.z);";
            cmd.Parameters.AddWithValue("$w", (int)waterBlock);
            return cmd.ExecuteNonQuery();
        }
    }

    // --- Burning cells (burn timers, so a restart doesn't strand permanent flames — #784) ---

    public void SaveFireCell(string planet, Vector3i worldPosition, double remaining, int generation)
    {
        lock (_gate)
        {
            var cmd = Prepared(ref _saveFireCellCmd,
                "INSERT INTO fire_cell (planet, x, y, z, remaining, gen) " +
                "VALUES ($p, $x, $y, $z, $r, $g) " +
                "ON CONFLICT(planet, x, y, z) DO UPDATE SET remaining=excluded.remaining, gen=excluded.gen;",
                ("$p", SqliteType.Text), ("$x", SqliteType.Integer), ("$y", SqliteType.Integer), ("$z", SqliteType.Integer),
                ("$r", SqliteType.Real), ("$g", SqliteType.Integer));
            var ps = cmd.Parameters;
            ps[0].Value = planet;
            ps[1].Value = worldPosition.X;
            ps[2].Value = worldPosition.Y;
            ps[3].Value = worldPosition.Z;
            ps[4].Value = remaining;
            ps[5].Value = generation;
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredFireCell> ListFireCells(string planet)
    {
        var result = new List<StoredFireCell>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, remaining, gen FROM fire_cell WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredFireCell(
                    new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2)),
                    reader.GetDouble(3),
                    reader.GetInt32(4)));
            }
        }

        return result;
    }

    public void DeleteFireCell(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            var cmd = Prepared(ref _deleteFireCellCmd,
                "DELETE FROM fire_cell WHERE planet = $p AND x = $x AND y = $y AND z = $z;",
                ("$p", SqliteType.Text), ("$x", SqliteType.Integer), ("$y", SqliteType.Integer), ("$z", SqliteType.Integer));
            var ps = cmd.Parameters;
            ps[0].Value = planet;
            ps[1].Value = worldPosition.X;
            ps[2].Value = worldPosition.Y;
            ps[3].Value = worldPosition.Z;
            cmd.ExecuteNonQuery();
        }
    }

    // --- Player-built space stations (item 20 S4) ---

    public void SaveSpaceStructure(StoredSpaceStructure s)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO space_structure (id, owner, name, location, px, py, pz, boardable, blocks, stamped, smin_x, smin_y, smin_z) " +
                              "VALUES ($id, $o, $n, $loc, $px, $py, $pz, $b, $blk, $st, $sx, $sy, $sz) " +
                              "ON CONFLICT(id) DO UPDATE SET owner=excluded.owner, name=excluded.name, location=excluded.location, " +
                              "px=excluded.px, py=excluded.py, pz=excluded.pz, boardable=excluded.boardable, blocks=excluded.blocks, " +
                              "stamped=excluded.stamped, smin_x=excluded.smin_x, smin_y=excluded.smin_y, smin_z=excluded.smin_z;";
            cmd.Parameters.AddWithValue("$id", s.Id);
            cmd.Parameters.AddWithValue("$o", s.OwnerId);
            cmd.Parameters.AddWithValue("$n", s.Name);
            cmd.Parameters.AddWithValue("$loc", s.Location);
            cmd.Parameters.AddWithValue("$px", s.PosX);
            cmd.Parameters.AddWithValue("$py", s.PosY);
            cmd.Parameters.AddWithValue("$pz", s.PosZ);
            cmd.Parameters.AddWithValue("$b", s.Boardable ? 1 : 0);
            cmd.Parameters.AddWithValue("$blk", s.Blocks);
            cmd.Parameters.AddWithValue("$st", s.Stamped ? 1 : 0);
            cmd.Parameters.AddWithValue("$sx", s.StampMinX);
            cmd.Parameters.AddWithValue("$sy", s.StampMinY);
            cmd.Parameters.AddWithValue("$sz", s.StampMinZ);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredSpaceStructure> ListSpaceStructures()
    {
        var result = new List<StoredSpaceStructure>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, owner, name, location, px, py, pz, boardable, blocks, stamped, smin_x, smin_y, smin_z FROM space_structure;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredSpaceStructure
                {
                    Id = reader.GetString(0),
                    OwnerId = reader.GetString(1),
                    Name = reader.GetString(2),
                    Location = reader.GetString(3),
                    PosX = (float)reader.GetDouble(4),
                    PosY = (float)reader.GetDouble(5),
                    PosZ = (float)reader.GetDouble(6),
                    Boardable = reader.GetInt32(7) != 0,
                    Blocks = reader.GetString(8),
                    Stamped = reader.GetInt32(9) != 0,
                    StampMinX = reader.GetInt32(10),
                    StampMinY = reader.GetInt32(11),
                    StampMinZ = reader.GetInt32(12),
                });
            }
        }

        return result;
    }

    public void DeleteSpaceStructure(string id)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM space_structure WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
    }

    // --- In-space voxel structure edits (own-ship hull deltas, item 20) ---

    public void SetStructureBlock(string structureId, Vector3i position, ushort block, int shape = 0)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO structure_edit (structure, x, y, z, block, shape) VALUES ($s, $x, $y, $z, $b, $sh) " +
                              "ON CONFLICT(structure, x, y, z) DO UPDATE SET block = excluded.block, shape = excluded.shape;";
            cmd.Parameters.AddWithValue("$s", structureId);
            cmd.Parameters.AddWithValue("$x", position.X);
            cmd.Parameters.AddWithValue("$y", position.Y);
            cmd.Parameters.AddWithValue("$z", position.Z);
            cmd.Parameters.AddWithValue("$b", block);
            cmd.Parameters.AddWithValue("$sh", shape);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<BlockEdit> LoadStructureEdits(string structureId)
    {
        var result = new List<BlockEdit>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, shape FROM structure_edit WHERE structure = $s;";
            cmd.Parameters.AddWithValue("$s", structureId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var pos = new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
                result.Add(new BlockEdit(pos, (ushort)reader.GetInt32(3), shape: reader.GetInt32(4)));
            }
        }

        return result;
    }

    public void DeleteStructureEdits(string structureId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM structure_edit WHERE structure = $s;";
            cmd.Parameters.AddWithValue("$s", structureId);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Beacons (placed radio beacons, item 37) ---

    public void SaveBeacon(StoredBeacon beacon)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO beacon (planet, x, y, z, label, owner) " +
                              "VALUES ($p, $x, $y, $z, $l, $o) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET label=excluded.label, owner=excluded.owner;";
            cmd.Parameters.AddWithValue("$p", beacon.Planet);
            cmd.Parameters.AddWithValue("$x", beacon.X);
            cmd.Parameters.AddWithValue("$y", beacon.Y);
            cmd.Parameters.AddWithValue("$z", beacon.Z);
            cmd.Parameters.AddWithValue("$l", beacon.Label);
            cmd.Parameters.AddWithValue("$o", beacon.OwnerId);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredBeacon> ListAllBeacons()
    {
        var result = new List<StoredBeacon>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT planet, x, y, z, label, owner FROM beacon;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredBeacon
                {
                    Planet = reader.GetString(0),
                    X = reader.GetInt32(1),
                    Y = reader.GetInt32(2),
                    Z = reader.GetInt32(3),
                    Label = reader.GetString(4),
                    OwnerId = reader.GetString(5),
                });
            }
        }

        return result;
    }

    public IReadOnlyList<StoredBeam> ListAllBeams()
    {
        var result = new List<StoredBeam>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT planet, x, y, z, name, owner FROM beam;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredBeam
                {
                    Planet = reader.GetString(0),
                    X = reader.GetInt32(1),
                    Y = reader.GetInt32(2),
                    Z = reader.GetInt32(3),
                    Name = reader.GetString(4),
                    OwnerId = reader.GetString(5),
                });
            }
        }

        return result;
    }

    public IReadOnlyList<StoredBeacon> ListBeacons(string planet)
    {
        var result = new List<StoredBeacon>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, label, owner FROM beacon WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredBeacon
                {
                    Planet = planet,
                    X = reader.GetInt32(0),
                    Y = reader.GetInt32(1),
                    Z = reader.GetInt32(2),
                    Label = reader.GetString(3),
                    OwnerId = reader.GetString(4),
                });
            }
        }

        return result;
    }

    public void DeleteBeacon(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM beacon WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", x);
            cmd.Parameters.AddWithValue("$y", y);
            cmd.Parameters.AddWithValue("$z", z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Paint designs (player-painted block bitmaps, referenced by shape-descriptor design bits) ---

    public void SavePaintDesign(StoredPaintDesign design)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO paint_design (id, owner, pixels, owner_name) VALUES ($i, $o, $x, $n) " +
                              "ON CONFLICT(id) DO UPDATE SET owner=excluded.owner, pixels=excluded.pixels, " +
                              "owner_name=excluded.owner_name;";
            cmd.Parameters.AddWithValue("$i", design.Id);
            cmd.Parameters.AddWithValue("$o", design.OwnerId);
            cmd.Parameters.AddWithValue("$x", design.Pixels);
            cmd.Parameters.AddWithValue("$n", design.OwnerName);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredPaintDesign> ListPaintDesigns()
    {
        var result = new List<StoredPaintDesign>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, owner, pixels, owner_name FROM paint_design;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredPaintDesign
                {
                    Id = reader.GetInt32(0),
                    OwnerId = reader.GetString(1),
                    Pixels = reader.GetString(2),
                    OwnerName = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                });
            }
        }

        return result;
    }

    public void DeletePaintDesign(int id)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM paint_design WHERE id = $i;";
            cmd.Parameters.AddWithValue("$i", id);
            cmd.ExecuteNonQuery();
        }
    }

    public void SavePaintReport(StoredPaintReport report)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO paint_report (reporter, owner, design_id, planet, x, y, z, created_unix, kind) " +
                              "VALUES ($r, $o, $d, $p, $x, $y, $z, $c, $k);";
            cmd.Parameters.AddWithValue("$k", string.IsNullOrEmpty(report.Kind) ? "paint" : report.Kind);
            cmd.Parameters.AddWithValue("$r", report.ReporterId);
            cmd.Parameters.AddWithValue("$o", report.OwnerId);
            cmd.Parameters.AddWithValue("$d", report.DesignId);
            cmd.Parameters.AddWithValue("$p", report.Planet);
            cmd.Parameters.AddWithValue("$x", report.X);
            cmd.Parameters.AddWithValue("$y", report.Y);
            cmd.Parameters.AddWithValue("$z", report.Z);
            cmd.Parameters.AddWithValue("$c", report.CreatedUnix);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredPaintReport> ListPaintReports()
    {
        var result = new List<StoredPaintReport>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT reporter, owner, design_id, planet, x, y, z, created_unix, kind FROM paint_report;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredPaintReport
                {
                    ReporterId = reader.GetString(0),
                    OwnerId = reader.GetString(1),
                    DesignId = reader.GetInt32(2),
                    Planet = reader.GetString(3),
                    X = reader.GetInt32(4),
                    Y = reader.GetInt32(5),
                    Z = reader.GetInt32(6),
                    CreatedUnix = reader.GetInt64(7),
                    Kind = reader.IsDBNull(8) ? "paint" : reader.GetString(8),
                });
            }
        }

        return result;
    }

    // --- The world's own report list (#3508) ---

    public long AddPlayerReport(StoredPlayerReport report)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO player_report (kind, reporter, reporter_name, target, target_name, note, planet, has_pos, " +
                              "x, y, z, evidence, created_unix, state, handled_by, handled_unix) VALUES ($k, $r, $rn, $t, $tn, $n, $p, " +
                              "$hp, $x, $y, $z, $e, $c, $s, $hb, $hu); SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("$k", report.Kind);
            cmd.Parameters.AddWithValue("$r", report.ReporterId);
            cmd.Parameters.AddWithValue("$rn", report.ReporterName);
            cmd.Parameters.AddWithValue("$t", report.TargetId);
            cmd.Parameters.AddWithValue("$tn", report.TargetName);
            cmd.Parameters.AddWithValue("$n", report.Note);
            cmd.Parameters.AddWithValue("$p", report.Planet);
            cmd.Parameters.AddWithValue("$hp", report.HasPosition ? 1 : 0);
            cmd.Parameters.AddWithValue("$x", (double)report.X);
            cmd.Parameters.AddWithValue("$y", (double)report.Y);
            cmd.Parameters.AddWithValue("$z", (double)report.Z);
            cmd.Parameters.AddWithValue("$e", report.Evidence);
            cmd.Parameters.AddWithValue("$c", report.CreatedUnix);
            cmd.Parameters.AddWithValue("$s", string.IsNullOrEmpty(report.State) ? "open" : report.State);
            cmd.Parameters.AddWithValue("$hb", report.HandledBy);
            cmd.Parameters.AddWithValue("$hu", report.HandledUnix);
            report.Id = Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
            return report.Id;
        }
    }

    public void SetPlayerReportState(long id, string state, string handledBy, long handledUnix)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "UPDATE player_report SET state = $s, handled_by = $hb, handled_unix = $hu WHERE id = $i;";
            cmd.Parameters.AddWithValue("$s", state);
            cmd.Parameters.AddWithValue("$hb", handledBy);
            cmd.Parameters.AddWithValue("$hu", handledUnix);
            cmd.Parameters.AddWithValue("$i", id);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredPlayerReport> ListPlayerReports()
    {
        var result = new List<StoredPlayerReport>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, kind, reporter, reporter_name, target, target_name, note, planet, has_pos, x, y, z, evidence, " +
                              "created_unix, state, handled_by, handled_unix FROM player_report ORDER BY id;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredPlayerReport
                {
                    Id = reader.GetInt64(0),
                    Kind = reader.GetString(1),
                    ReporterId = reader.GetString(2),
                    ReporterName = reader.GetString(3),
                    TargetId = reader.GetString(4),
                    TargetName = reader.GetString(5),
                    Note = reader.GetString(6),
                    Planet = reader.GetString(7),
                    HasPosition = reader.GetInt64(8) != 0,
                    X = (float)reader.GetDouble(9),
                    Y = (float)reader.GetDouble(10),
                    Z = (float)reader.GetDouble(11),
                    Evidence = reader.GetString(12),
                    CreatedUnix = reader.GetInt64(13),
                    State = reader.GetString(14),
                    HandledBy = reader.GetString(15),
                    HandledUnix = reader.GetInt64(16),
                });
            }
        }

        return result;
    }

    // --- Player-designed block forms (#843) ---

    public void SaveCustomShape(StoredCustomShape shape)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO custom_shape (id, owner, owner_name, name, voxels) VALUES ($i, $o, $n, $m, $v) " +
                              "ON CONFLICT(id) DO UPDATE SET owner=excluded.owner, owner_name=excluded.owner_name, " +
                              "name=excluded.name, voxels=excluded.voxels;";
            cmd.Parameters.AddWithValue("$i", shape.Id);
            cmd.Parameters.AddWithValue("$o", shape.OwnerId);
            cmd.Parameters.AddWithValue("$n", shape.OwnerName);
            cmd.Parameters.AddWithValue("$m", shape.Name);
            cmd.Parameters.AddWithValue("$v", shape.Voxels);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredCustomShape> ListCustomShapes()
    {
        var result = new List<StoredCustomShape>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, owner, owner_name, name, voxels FROM custom_shape;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredCustomShape
                {
                    Id = reader.GetInt32(0),
                    OwnerId = reader.GetString(1),
                    OwnerName = reader.GetString(2),
                    Name = reader.GetString(3),
                    Voxels = reader.GetString(4),
                });
            }
        }

        return result;
    }

    public void DeleteCustomShape(int id)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM custom_shape WHERE id = $i;";
            cmd.Parameters.AddWithValue("$i", id);
            cmd.ExecuteNonQuery();
        }
    }

    // --- World textures (#1958) ---

    public void SaveWorldTexture(StoredWorldTexture texture)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO world_texture (key, frames, fps, data, owner, owner_name, created_unix) " +
                              "VALUES ($k, $f, $s, $d, $o, $n, $c) " +
                              "ON CONFLICT(key) DO UPDATE SET frames=excluded.frames, fps=excluded.fps, data=excluded.data, " +
                              "owner=excluded.owner, owner_name=excluded.owner_name, created_unix=excluded.created_unix;";
            cmd.Parameters.AddWithValue("$k", texture.Key);
            cmd.Parameters.AddWithValue("$f", texture.Frames);
            cmd.Parameters.AddWithValue("$s", texture.Fps);
            cmd.Parameters.AddWithValue("$d", texture.Data);
            cmd.Parameters.AddWithValue("$o", texture.OwnerId);
            cmd.Parameters.AddWithValue("$n", texture.OwnerName);
            cmd.Parameters.AddWithValue("$c", texture.CreatedUnix);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredWorldTexture> ListWorldTextures()
    {
        var result = new List<StoredWorldTexture>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT key, frames, fps, data, owner, owner_name, created_unix FROM world_texture ORDER BY key;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredWorldTexture
                {
                    Key = reader.GetString(0),
                    Frames = reader.GetInt32(1),
                    Fps = reader.GetInt32(2),
                    Data = reader.GetString(3),
                    OwnerId = reader.GetString(4),
                    OwnerName = reader.GetString(5),
                    CreatedUnix = reader.GetInt64(6),
                });
            }
        }

        return result;
    }

    public void DeleteWorldTexture(string key)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM world_texture WHERE key = $k;";
            cmd.Parameters.AddWithValue("$k", key);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Beam blocks (placed teleporter pads) ---

    public void SaveBeam(StoredBeam beam)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO beam (planet, x, y, z, name, owner) " +
                              "VALUES ($p, $x, $y, $z, $n, $o) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET name=excluded.name, owner=excluded.owner;";
            cmd.Parameters.AddWithValue("$p", beam.Planet);
            cmd.Parameters.AddWithValue("$x", beam.X);
            cmd.Parameters.AddWithValue("$y", beam.Y);
            cmd.Parameters.AddWithValue("$z", beam.Z);
            cmd.Parameters.AddWithValue("$n", beam.Name);
            cmd.Parameters.AddWithValue("$o", beam.OwnerId);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredBeam> ListBeams(string planet)
    {
        var result = new List<StoredBeam>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, name, owner FROM beam WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredBeam
                {
                    Planet = planet,
                    X = reader.GetInt32(0),
                    Y = reader.GetInt32(1),
                    Z = reader.GetInt32(2),
                    Name = reader.GetString(3),
                    OwnerId = reader.GetString(4),
                });
            }
        }

        return result;
    }

    public void DeleteBeam(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM beam WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", x);
            cmd.Parameters.AddWithValue("$y", y);
            cmd.Parameters.AddWithValue("$z", z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Crystal Net cells (#2046: conduits + devices, keyed by cell) ---

    public void SaveCrystalCell(StoredCrystalCell cell)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO crystal_cell (planet, x, y, z, kind, owner, mode, config, label) " +
                              "VALUES ($p, $x, $y, $z, $k, $o, $m, $c, $l) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET kind=excluded.kind, owner=excluded.owner, " +
                              "mode=excluded.mode, config=excluded.config, label=excluded.label;";
            cmd.Parameters.AddWithValue("$p", cell.Planet);
            cmd.Parameters.AddWithValue("$x", cell.X);
            cmd.Parameters.AddWithValue("$y", cell.Y);
            cmd.Parameters.AddWithValue("$z", cell.Z);
            cmd.Parameters.AddWithValue("$k", cell.Kind);
            cmd.Parameters.AddWithValue("$o", cell.OwnerId);
            cmd.Parameters.AddWithValue("$m", cell.Mode);
            cmd.Parameters.AddWithValue("$c", cell.Config);
            cmd.Parameters.AddWithValue("$l", cell.Label);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredCrystalCell> ListCrystalCells(string planet)
    {
        var result = new List<StoredCrystalCell>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, kind, owner, mode, config, label FROM crystal_cell WHERE planet = $p;";
            cmd.Parameters.AddWithValue("$p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredCrystalCell
                {
                    Planet = planet,
                    X = reader.GetInt32(0),
                    Y = reader.GetInt32(1),
                    Z = reader.GetInt32(2),
                    Kind = reader.GetString(3),
                    OwnerId = reader.GetString(4),
                    Mode = reader.GetInt32(5),
                    Config = reader.GetString(6),
                    Label = reader.GetString(7),
                });
            }
        }

        return result;
    }

    public void DeleteCrystalCell(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM crystal_cell WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", x);
            cmd.Parameters.AddWithValue("$y", y);
            cmd.Parameters.AddWithValue("$z", z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Planet bases (player-founded "Grundstein" claims) ---

    public void SaveBase(StoredBase basePoint)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO base_claim (planet, x, y, z, name, owner) " +
                              "VALUES ($p, $x, $y, $z, $n, $o) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET name=excluded.name, owner=excluded.owner;";
            cmd.Parameters.AddWithValue("$p", basePoint.Planet);
            cmd.Parameters.AddWithValue("$x", basePoint.X);
            cmd.Parameters.AddWithValue("$y", basePoint.Y);
            cmd.Parameters.AddWithValue("$z", basePoint.Z);
            cmd.Parameters.AddWithValue("$n", basePoint.Name);
            cmd.Parameters.AddWithValue("$o", basePoint.OwnerId);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredBase> ListAllBases()
    {
        var result = new List<StoredBase>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT planet, x, y, z, name, owner FROM base_claim;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredBase
                {
                    Planet = reader.GetString(0),
                    X = reader.GetInt32(1),
                    Y = reader.GetInt32(2),
                    Z = reader.GetInt32(3),
                    Name = reader.GetString(4),
                    OwnerId = reader.GetString(5),
                });
            }
        }

        return result;
    }

    public void DeleteBase(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM base_claim WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", x);
            cmd.Parameters.AddWithValue("$y", y);
            cmd.Parameters.AddWithValue("$z", z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Base landing pads (#3069) ---

    public void SaveBasePad(StoredBasePad pad)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO base_pad (planet, x, y, z, name, owner, access) " +
                              "VALUES ($p, $x, $y, $z, $n, $o, $a) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET name=excluded.name, owner=excluded.owner, access=excluded.access;";
            cmd.Parameters.AddWithValue("$p", pad.Planet);
            cmd.Parameters.AddWithValue("$x", pad.X);
            cmd.Parameters.AddWithValue("$y", pad.Y);
            cmd.Parameters.AddWithValue("$z", pad.Z);
            cmd.Parameters.AddWithValue("$n", pad.Name);
            cmd.Parameters.AddWithValue("$o", pad.OwnerId);
            cmd.Parameters.AddWithValue("$a", pad.Access);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredBasePad> ListAllBasePads()
    {
        var result = new List<StoredBasePad>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT planet, x, y, z, name, owner, access FROM base_pad;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredBasePad
                {
                    Planet = reader.GetString(0),
                    X = reader.GetInt32(1),
                    Y = reader.GetInt32(2),
                    Z = reader.GetInt32(3),
                    Name = reader.GetString(4),
                    OwnerId = reader.GetString(5),
                    Access = reader.GetInt32(6),
                });
            }
        }

        return result;
    }

    public void DeleteBasePad(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM base_pad WHERE planet = $p AND x = $x AND y = $y AND z = $z;";
            cmd.Parameters.AddWithValue("$p", planet);
            cmd.Parameters.AddWithValue("$x", x);
            cmd.Parameters.AddWithValue("$y", y);
            cmd.Parameters.AddWithValue("$z", z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Alliances (player-to-player, server-wide) ---

    public void SaveAlliance(StoredAlliance alliance)
    {
        var (a, b) = StoredAlliance.NormalizePair(alliance.PlayerA, alliance.PlayerB);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO alliance (a, b, formed) VALUES ($a, $b, $f) " +
                              "ON CONFLICT(a, b) DO UPDATE SET formed = excluded.formed;";
            cmd.Parameters.AddWithValue("$a", a);
            cmd.Parameters.AddWithValue("$b", b);
            cmd.Parameters.AddWithValue("$f", alliance.FormedUtc);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredAlliance> ListAlliances()
    {
        var result = new List<StoredAlliance>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT a, b, formed FROM alliance;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredAlliance
                {
                    PlayerA = reader.GetString(0),
                    PlayerB = reader.GetString(1),
                    FormedUtc = reader.GetString(2),
                });
            }
        }

        return result;
    }

    public void DeleteAlliance(string playerA, string playerB)
    {
        var (a, b) = StoredAlliance.NormalizePair(playerA, playerB);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM alliance WHERE a = $a AND b = $b;";
            cmd.Parameters.AddWithValue("$a", a);
            cmd.Parameters.AddWithValue("$b", b);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Crews (#1216, server-wide like the alliance graph) ---

    public void SaveCrew(StoredCrew crew)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO crew (id, name, owner, created) VALUES ($i, $n, $o, $c) " +
                              "ON CONFLICT(id) DO UPDATE SET name = excluded.name, owner = excluded.owner;";
            cmd.Parameters.AddWithValue("$i", crew.CrewId);
            cmd.Parameters.AddWithValue("$n", crew.Name);
            cmd.Parameters.AddWithValue("$o", crew.OwnerId);
            cmd.Parameters.AddWithValue("$c", crew.CreatedUtc);
            cmd.ExecuteNonQuery();
        }
    }

    public void DeleteCrew(string crewId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM crew WHERE id = $i; DELETE FROM crew_member WHERE crew_id = $i;";
            cmd.Parameters.AddWithValue("$i", crewId);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredCrew> ListCrews()
    {
        var result = new List<StoredCrew>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, name, owner, created FROM crew;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredCrew
                {
                    CrewId = reader.GetString(0),
                    Name = reader.GetString(1),
                    OwnerId = reader.GetString(2),
                    CreatedUtc = reader.GetString(3),
                });
            }
        }

        return result;
    }

    public void SaveCrewMember(StoredCrewMember member)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO crew_member (crew_id, player_id, joined) VALUES ($c, $p, $j) " +
                              "ON CONFLICT(crew_id, player_id) DO UPDATE SET joined = excluded.joined;";
            cmd.Parameters.AddWithValue("$c", member.CrewId);
            cmd.Parameters.AddWithValue("$p", member.PlayerId);
            cmd.Parameters.AddWithValue("$j", member.JoinedUtc);
            cmd.ExecuteNonQuery();
        }
    }

    public void DeleteCrewMember(string crewId, string playerId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM crew_member WHERE crew_id = $c AND player_id = $p;";
            cmd.Parameters.AddWithValue("$c", crewId);
            cmd.Parameters.AddWithValue("$p", playerId);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredCrewMember> ListCrewMembers()
    {
        var result = new List<StoredCrewMember>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT crew_id, player_id, joined FROM crew_member;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredCrewMember
                {
                    CrewId = reader.GetString(0),
                    PlayerId = reader.GetString(1),
                    JoinedUtc = reader.GetString(2),
                });
            }
        }

        return result;
    }

    // --- Story state (per active story pack, server-wide) ---

    public void SaveStoryState(StoredStoryState state)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO story_state (story_id, json) VALUES ($id, $json) " +
                              "ON CONFLICT(story_id) DO UPDATE SET json = excluded.json;";
            cmd.Parameters.AddWithValue("$id", state.StoryId);
            cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(state, JsonOptions));
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredStoryState> ListStoryStates()
    {
        var result = new List<StoredStoryState>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM story_state;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (JsonSerializer.Deserialize<StoredStoryState>(reader.GetString(0), JsonOptions) is { } s)
                {
                    result.Add(s);
                }
            }
        }

        return result;
    }

    // --- Named blobs (#2201: the bio lab's register, research books, bred plants) ---

    public void SaveNamedBlob(string key, string json)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO named_blob (key, json) VALUES ($key, $json) " +
                              "ON CONFLICT(key) DO UPDATE SET json = excluded.json;";
            cmd.Parameters.AddWithValue("$key", key);
            cmd.Parameters.AddWithValue("$json", json);
            cmd.ExecuteNonQuery();
        }
    }

    public string? LoadNamedBlob(string key)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM named_blob WHERE key = $key;";
            cmd.Parameters.AddWithValue("$key", key);
            return cmd.ExecuteScalar() as string;
        }
    }

    // --- Location status ---

    public void SetLocationStatus(string locationId, string status)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO location_status (id, status) VALUES ($id, $s) " +
                              "ON CONFLICT(id) DO UPDATE SET status = excluded.status;";
            cmd.Parameters.AddWithValue("$id", locationId);
            cmd.Parameters.AddWithValue("$s", status);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyDictionary<string, string> LoadLocationStatuses()
    {
        var map = new Dictionary<string, string>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, status FROM location_status;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                map[reader.GetString(0)] = reader.GetString(1);
            }
        }

        return map;
    }

    // --- Missions (player/admin-created) ---

    public void SaveMission(MissionDefinition mission)
    {
        var json = JsonSerializer.Serialize(mission, JsonOptions);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO mission (id, json) VALUES ($id, $json) " +
                              "ON CONFLICT(id) DO UPDATE SET json = excluded.json;";
            cmd.Parameters.AddWithValue("$id", mission.Id);
            cmd.Parameters.AddWithValue("$json", json);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<MissionDefinition> ListMissions()
    {
        var result = new List<MissionDefinition>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM mission;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var m = JsonSerializer.Deserialize<MissionDefinition>(reader.GetString(0), JsonOptions);
                if (m is not null)
                {
                    result.Add(m);
                }
            }
        }

        return result;
    }

    public void DeleteMission(string id)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM mission WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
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
                body(); // already inside a batch — SQLite forbids a nested BEGIN, so just join it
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
            // Checkpoint the WAL into the main database file so a copy is fully consistent.
            Execute("PRAGMA wal_checkpoint(TRUNCATE);");
        }
    }

    public string CreateBackup(string label)
    {
        lock (_gate)
        {
            Flush();
            var target = BackupTarget(label);
            VacuumInto(Connection, target);
            return target;
        }
    }

    public bool SupportsAutomaticBackups => true;

    public string? CreateBackgroundBackup(string label)
    {
        var target = BackupTarget(label);

        // A connection of its own, never _gate: in WAL mode a second connection reads a consistent snapshot of the
        // last commit while the tick thread keeps writing on the main one, so the copy costs the tick nothing.
        // Unpooled, so the file handle is released the moment the copy is done.
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _paths.DatabaseFile,
            Mode = SqliteOpenMode.ReadWrite,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        VacuumInto(connection, target);
        return target;
    }

    private string BackupTarget(string label)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            label = label.Replace(c, '_');
        }

        Directory.CreateDirectory(_paths.BackupsDirectory);
        return Path.Combine(_paths.BackupsDirectory, label + ".db");
    }

    /// <summary>VACUUM INTO produces a transactionally consistent standalone copy. It is written beside the
    /// target and swapped in when complete, so a copy that was cut short never looks like a backup.</summary>
    private static void VacuumInto(SqliteConnection connection, string target)
    {
        string temp = target + BackupRotation.TempSuffix;
        if (File.Exists(temp))
        {
            File.Delete(temp);
        }

        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "VACUUM INTO $target;";
            cmd.Parameters.AddWithValue("$target", temp);
            cmd.ExecuteNonQuery();
        }

        File.Move(temp, target, overwrite: true);
    }

    private void Execute(string sql)
    {
        using var cmd = Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    /// <summary>Runs DDL that may legitimately fail on an up-to-date schema (e.g. an idempotent
    /// ADD COLUMN migration that the CREATE already satisfied); swallows the error.</summary>
    private void TryExecute(string sql)
    {
        try
        {
            Execute(sql);
        }
        catch (SqliteException)
        {
            // Column already exists / nothing to migrate.
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_connection is not null)
            {
                DisposePreparedCommands(); // #1506: the cached statements belong to this connection
                try
                {
                    using var cmd = _connection.CreateCommand();
                    cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                    cmd.ExecuteNonQuery();
                }
                catch
                {
                    // best-effort checkpoint on close
                }

                // Unpooled (#2768): this closes the native handle and releases the file. No pool clearing here — that is
                // process-wide and used to dispose connections other components were just opening.
                _connection.Dispose();
                _connection = null;
            }
        }
    }
}
