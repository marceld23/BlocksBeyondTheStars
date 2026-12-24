// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Data.Common;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>
/// PostgreSQL-backed savegame repository. Stores world metadata, per-block player edits and
/// player/ship snapshots in a hosted database for long-running dedicated/MMO-style servers.
/// Each world is isolated in its own schema, while sidecar logs/backups still live on disk.
/// The statements it shares with SQLite live in <see cref="SqlWorldRepository"/>; this class opens the connection,
/// creates the schema, reads the edit-column tops with <c>DISTINCT ON</c> and writes the JSON table dumps.
/// </summary>
public sealed partial class PostgreSqlWorldRepository : SqlWorldRepository
{
    private NpgsqlConnection? _connection;
    private readonly string _connectionString;
    private readonly string _schemaName;

    public PostgreSqlWorldRepository(SaveGamePaths paths, string connectionString)
        : base(paths)
    {
        _connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? throw new ArgumentException("A PostgreSQL connection string is required.", nameof(connectionString))
            : connectionString;
        _schemaName = "bbs_" + NormalizeSchemaSegment(Path.GetFileName(paths.WorldDirectory));
    }

    private protected override DbConnection? OpenConnection => _connection;

    private new NpgsqlConnection Connection =>
        _connection ?? throw new InvalidOperationException("Repository is not initialized. Call Initialize() first.");

    public override void Initialize()
    {
        try
        {
            _paths.EnsureDirectories();

            // #1506: every repository call builds a fresh command, so without automatic preparation each hot
            // statement (SetBlock per fluid/fire cell, LoadChunkEdits per streamed chunk) is re-planned by the
            // server on every round trip. Npgsql's auto-prepare turns the recurring statements into server-side
            // prepared statements transparently; an operator who set MaxAutoPrepare explicitly keeps their value.
            var builder = new NpgsqlConnectionStringBuilder(_connectionString);
            if (builder.MaxAutoPrepare == 0)
            {
                builder.MaxAutoPrepare = 64;
                builder.AutoPrepareMinUsages = 2;
            }

            _connection = new NpgsqlConnection(builder.ConnectionString);
            _connection.Open();

            Execute($"CREATE SCHEMA IF NOT EXISTS {QuoteIdentifier(_schemaName)};");
            Execute($"SET search_path TO {QuoteIdentifier(_schemaName)};");

            Execute(@"
            CREATE TABLE IF NOT EXISTS world_meta (id INTEGER PRIMARY KEY CHECK (id = 0), json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS block_edit (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                block INTEGER NOT NULL, tint INTEGER NOT NULL DEFAULT 0, glow INTEGER NOT NULL DEFAULT 0,
                shape INTEGER NOT NULL DEFAULT 0,
                owner_id INTEGER NOT NULL DEFAULT 0, edited_unix BIGINT NOT NULL DEFAULT 0,
                PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS player_ref (id SERIAL PRIMARY KEY, name TEXT NOT NULL UNIQUE);
            CREATE TABLE IF NOT EXISTS player (id TEXT PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS ship (id TEXT PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS container (
                id TEXT PRIMARY KEY, planet TEXT NOT NULL, kind TEXT NOT NULL,
                x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL, json TEXT NOT NULL,
                filter TEXT NOT NULL DEFAULT '', lifetime DOUBLE PRECISION NOT NULL DEFAULT 0,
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
                px DOUBLE PRECISION NOT NULL, py DOUBLE PRECISION NOT NULL, pz DOUBLE PRECISION NOT NULL, boardable INTEGER NOT NULL, blocks TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS structure_edit (
                structure TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                block INTEGER NOT NULL, PRIMARY KEY (structure, x, y, z));
            CREATE TABLE IF NOT EXISTS flora_regrow (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                block INTEGER NOT NULL, timer DOUBLE PRECISION NOT NULL, tint INTEGER NOT NULL DEFAULT 0, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS weather_deposit (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                block INTEGER NOT NULL, timer DOUBLE PRECISION NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS fluid_cell (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                level INTEGER NOT NULL, falling INTEGER NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS fluid_source (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS fire_cell (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                remaining DOUBLE PRECISION NOT NULL, gen INTEGER NOT NULL, PRIMARY KEY (planet, x, y, z));
            CREATE TABLE IF NOT EXISTS block_palette (numeric_id INTEGER PRIMARY KEY, key TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS paint_design (
                id INTEGER PRIMARY KEY, owner TEXT NOT NULL, pixels TEXT NOT NULL,
                owner_name TEXT NOT NULL DEFAULT '');
            CREATE TABLE IF NOT EXISTS paint_report (
                reporter TEXT NOT NULL, owner TEXT NOT NULL, design_id INTEGER NOT NULL,
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                created_unix BIGINT NOT NULL, kind TEXT NOT NULL DEFAULT 'paint');
            CREATE TABLE IF NOT EXISTS player_report (
                id BIGSERIAL PRIMARY KEY, kind TEXT NOT NULL,
                reporter TEXT NOT NULL, reporter_name TEXT NOT NULL, target TEXT NOT NULL, target_name TEXT NOT NULL,
                note TEXT NOT NULL, planet TEXT NOT NULL, has_pos INTEGER NOT NULL,
                x DOUBLE PRECISION NOT NULL, y DOUBLE PRECISION NOT NULL, z DOUBLE PRECISION NOT NULL,
                evidence TEXT NOT NULL, created_unix BIGINT NOT NULL, state TEXT NOT NULL DEFAULT 'open',
                handled_by TEXT NOT NULL DEFAULT '', handled_unix BIGINT NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS custom_shape (
                id INTEGER PRIMARY KEY, owner TEXT NOT NULL, owner_name TEXT NOT NULL,
                name TEXT NOT NULL, voxels TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS world_texture (
                key TEXT PRIMARY KEY, frames INTEGER NOT NULL, fps INTEGER NOT NULL, data TEXT NOT NULL,
                owner TEXT NOT NULL, owner_name TEXT NOT NULL, created_unix BIGINT NOT NULL);
            CREATE TABLE IF NOT EXISTS structure_overlay (
                planet TEXT NOT NULL, key TEXT NOT NULL, data BYTEA NOT NULL, PRIMARY KEY (planet, key));");
            // (Landing pads are deterministic + live-occupancy now — no per-player landing_zone table; item 38.)
            EnsureSoundLayerSchema(); // #3907: the other side's sound blocks, a table of their own
            EnsureLightSwitchSchema(); // #4587: the lamps of the light switches
            EnsurePosterSchema(); // #4141: posters, keyed by scope (a world or a ship) + id

            // Migrate older saves to carry per-voxel colour modifiers (dyed blocks / coloured lights). The
            // columns are added if absent; on a fresh DB they already exist from the CREATE above, so the
            // ALTERs throw "duplicate column" and are harmlessly ignored.
            TryExecute("ALTER TABLE block_edit ADD COLUMN IF NOT EXISTS tint INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE block_edit ADD COLUMN IF NOT EXISTS glow INTEGER NOT NULL DEFAULT 0;");
            // Migrate older saves to carry the per-voxel shape descriptor (non-cube building forms). Same pattern:
            // harmlessly ignored on a fresh DB where the CREATE already added the column.
            TryExecute("ALTER TABLE block_edit ADD COLUMN IF NOT EXISTS shape INTEGER NOT NULL DEFAULT 0;");

            // #1943: furniture built into a ship keeps its form — older saves default to the cube they stored.
            TryExecute("ALTER TABLE structure_edit ADD COLUMN IF NOT EXISTS shape INTEGER NOT NULL DEFAULT 0;");
            // #4344: a dyed block built into a ship keeps its dye and glow — every older row defaults to undyed.
            TryExecute("ALTER TABLE structure_edit ADD COLUMN IF NOT EXISTS tint INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE structure_edit ADD COLUMN IF NOT EXISTS glow INTEGER NOT NULL DEFAULT 0;");
            // Block attribution (issue #490) — mirrors the SQLite side: interned owner + edit time, 0 = unknown for
            // every row written before this shipped (no back-fill is possible).
            TryExecute("ALTER TABLE block_edit ADD COLUMN IF NOT EXISTS owner_id INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE block_edit ADD COLUMN IF NOT EXISTS edited_unix BIGINT NOT NULL DEFAULT 0;");
            // Player-designed forms (#843) share the report table with paint — every pre-existing row is a paint
            // report, which is exactly what the column default says.
            TryExecute("ALTER TABLE paint_report ADD COLUMN IF NOT EXISTS kind TEXT NOT NULL DEFAULT 'paint';");
            // Attribution for copied designs (#846): pre-existing designs simply have no designer name on record.
            TryExecute("ALTER TABLE paint_design ADD COLUMN IF NOT EXISTS owner_name TEXT NOT NULL DEFAULT '';");
            // Per-container stash filter (#1032): '' = no filter, which is what every pre-existing crate keeps.
            TryExecute("ALTER TABLE container ADD COLUMN IF NOT EXISTS filter TEXT NOT NULL DEFAULT '';");
            // Creature-loot drop packets expire (#1312): remaining lifetime in seconds, 0 = never.
            TryExecute("ALTER TABLE container ADD COLUMN IF NOT EXISTS lifetime DOUBLE PRECISION NOT NULL DEFAULT 0;");
            // Owner-locked crates (#3294): '' = anybody's, which is every pre-existing container.
            TryExecute("ALTER TABLE container ADD COLUMN IF NOT EXISTS owner TEXT NOT NULL DEFAULT '';");
            TryExecute("ALTER TABLE container ADD COLUMN IF NOT EXISTS owner_name TEXT NOT NULL DEFAULT '';");
            // Player-station stamp anchor (#1481): 0 = never stamped (anchors itself on the next boarding).
            TryExecute("ALTER TABLE space_structure ADD COLUMN IF NOT EXISTS stamped INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE space_structure ADD COLUMN IF NOT EXISTS smin_x INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE space_structure ADD COLUMN IF NOT EXISTS smin_y INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE space_structure ADD COLUMN IF NOT EXISTS smin_z INTEGER NOT NULL DEFAULT 0;");
            // A fruit grows back in its tree kind's colour (#2038): the cell's tint modifier, 0 for every other plant.
            TryExecute("ALTER TABLE flora_regrow ADD COLUMN IF NOT EXISTS tint INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE door ADD COLUMN IF NOT EXISTS owner TEXT NOT NULL DEFAULT '';"); // #2253
            TryExecute("ALTER TABLE door ADD COLUMN IF NOT EXISTS lock_id BIGINT NOT NULL DEFAULT 0;"); // #4620
            TryExecute("ALTER TABLE door ADD COLUMN IF NOT EXISTS locked INTEGER NOT NULL DEFAULT 0;");
        }
        // 42P01/42P07 = the stored schema no longer matches what Initialize expects (undefined/duplicate
        // relation). Deliberately NOT 42601 (syntax_error) — that is a bug in our SQL, not a broken save.
        catch (PostgresException ex) when (ex.SqlState is "42P01" or "42P07")
        {
            throw new InvalidDataException(
                $"PostgreSQL database is corrupted or incompatible: {_paths.WorldDirectory}",
                ex);
        }
    }

    public override IReadOnlyList<EditColumnTop> LoadEditColumnTops(string planet, int minX, int minZ, int maxX, int maxZ)
    {
        var result = new List<EditColumnTop>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            // #1871: one range scan of the key, the top row per column chosen by the ORDER BY — the old
            // self-join let the planner scan every edit of the planet per tile (see SqliteWorldRepository).
            cmd.CommandText = "SELECT DISTINCT ON (x, z) x, y, z, block, tint FROM block_edit " +
                              "WHERE planet = @p AND block <> 0 " +
                              "AND x BETWEEN @minx AND @maxx AND z BETWEEN @minz AND @maxz " +
                              "ORDER BY x, z, y DESC;";
            cmd.Parameters.AddWithValue("@p", planet);
            cmd.Parameters.AddWithValue("@minx", minX);
            cmd.Parameters.AddWithValue("@maxx", maxX);
            cmd.Parameters.AddWithValue("@minz", minZ);
            cmd.Parameters.AddWithValue("@maxz", maxZ);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new EditColumnTop(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2),
                    (ushort)reader.GetInt32(3), reader.GetInt32(4)));
            }
        }

        return result;
    }

    // --- Dialect ---

    private protected override void AddBlobParameter(DbCommand command, string name, byte[] value)
        => ((NpgsqlCommand)command).Parameters.AddWithValue(name, NpgsqlDbType.Bytea, value);

    private protected override string InsertedIdSuffix => " RETURNING id;";

    private protected override bool ReadFlag(DbDataReader reader, int ordinal) => reader.GetInt32(ordinal) != 0;

    private protected override string InsertFluidSourceSql =>
        "INSERT INTO fluid_source (planet, x, y, z) VALUES (@p, @x, @y, @z) ON CONFLICT DO NOTHING;";

    private protected override string MarkPlacedWaterSourcesSql =>
        "INSERT INTO fluid_source (planet, x, y, z) " +
        "SELECT e.planet, e.x, e.y, e.z FROM block_edit e " +
        "WHERE e.block = @w AND e.owner_id <> 0 AND NOT EXISTS (" +
        "SELECT 1 FROM fluid_cell f WHERE f.planet = e.planet AND f.x = e.x AND f.y = e.y AND f.z = e.z) " +
        "ON CONFLICT DO NOTHING;";

    private protected override bool IsIgnorableMigrationError(DbException error) => error is PostgresException;

    // --- Maintenance ---

    private protected override void FlushLocked()
    {
        // PostgreSQL commits each statement/transaction durably; no client-side WAL checkpoint is required.
    }

    private protected override string BackupExtension => ".postgresql.json";

    private protected override void WriteBackupLocked(string target) => DumpTables(Connection, target);

    public override string? CreateBackgroundBackup(string label)
    {
        var target = BackupTarget(label);

        // A connection of its own, never _gate: the dump reads while the tick thread keeps writing on the main
        // connection. One REPEATABLE READ transaction pins every table to the same moment, so the copy is
        // consistent across tables although it is read table by table.
        using var connection = new NpgsqlConnection(_connectionString);
        connection.Open();
        using (var path = connection.CreateCommand())
        {
            path.CommandText = $"SET search_path TO {QuoteIdentifier(_schemaName)};";
            path.ExecuteNonQuery();
        }

        using var snapshot = connection.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
        DumpTables(connection, target);
        snapshot.Commit();
        return target;
    }

    // Every table Initialize creates: a backup that leaves one out cannot bring the world back. block_palette
    // matters most — without it the numeric block ids of a restored dump could not be read.
    private static readonly string[] BackupTables =
    {
        "world_meta", "block_palette", "block_edit", "player", "player_ref", "ship", "container", "door", "beacon",
        "beam", "crystal_cell", "base_claim", "base_pad", "alliance", "crew", "crew_member", "story_state", "named_blob",
        "location_status", "mission", "space_structure", "structure_edit", "flora_regrow", "weather_deposit",
        "fluid_cell", "fluid_source", "fire_cell", "paint_design", "paint_report", "custom_shape", "world_texture",
        "player_report", "structure_overlay", "sound_edit", "poster", "light_switch",
    };

    /// <summary>Rows written before the JSON writer hands its buffer to the file — the dump streams, so a large
    /// world is never held in memory as a whole.</summary>
    private const int BackupFlushEveryRows = 2000;

    /// <summary>Writes every table as <c>{ "table": [ { column: value, … }, … ], … }</c>. The file is written
    /// beside the target and swapped in when complete, so a dump that was cut short never looks like a backup.</summary>
    private static void DumpTables(NpgsqlConnection connection, string target)
    {
        string temp = target + BackupRotation.TempSuffix;
        using (var stream = File.Create(temp))
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (string table in BackupTables)
            {
                writer.WritePropertyName(table);
                writer.WriteStartArray();
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = $"SELECT * FROM {QuoteIdentifier(table)};";
                    using var reader = cmd.ExecuteReader();
                    int rows = 0;
                    while (reader.Read())
                    {
                        writer.WriteStartObject();
                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            writer.WritePropertyName(reader.GetName(i));
                            if (reader.IsDBNull(i))
                            {
                                writer.WriteNullValue();
                            }
                            else
                            {
                                JsonSerializer.Serialize(writer, reader.GetValue(i), JsonOptions);
                            }
                        }

                        writer.WriteEndObject();
                        if (++rows % BackupFlushEveryRows == 0)
                        {
                            writer.Flush();
                        }
                    }
                }

                writer.WriteEndArray();
                writer.Flush();
            }

            writer.WriteEndObject();
        }

        File.Move(temp, target, overwrite: true);
    }

    private static string NormalizeSchemaSegment(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "world";
        }

        var chars = value.ToLowerInvariant().ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            bool ok = (chars[i] >= 'a' && chars[i] <= 'z') || (chars[i] >= '0' && chars[i] <= '9');
            chars[i] = ok ? chars[i] : '_';
        }

        var normalized = new string(chars).Trim('_');
        return string.IsNullOrEmpty(normalized) ? "world" : normalized;
    }

    private static string QuoteIdentifier(string value)
        => "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";

    public override void Dispose()
    {
        lock (_gate)
        {
            if (_connection is not null)
            {
                _connection.Dispose();
                _connection = null;
            }

            // #2786: no NpgsqlConnection.ClearAllPools() here — it clears the pools of the WHOLE process, i.e. every other
            // repository's connections too (the SQLite twin lost the same call in #2768). The pool closes our idle
            // connection after its idle lifetime, and a short-lived tool's exit closes it at once.
        }
    }
}
