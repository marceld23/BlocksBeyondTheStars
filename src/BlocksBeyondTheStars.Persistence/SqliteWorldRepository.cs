// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Data.Common;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Microsoft.Data.Sqlite;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>
/// SQLite-backed savegame repository. Stores world metadata, per-block player edits and
/// player/ship snapshots. Uses WAL mode for durable, low-overhead writes suitable for
/// small self-hosted servers. The statements it shares with PostgreSQL live in <see cref="SqlWorldRepository"/>;
/// this class opens the file, creates the schema, keeps prepared commands for the hot paths, takes the
/// <c>VACUUM INTO</c> backups and checkpoints the WAL.
/// </summary>
public sealed partial class SqliteWorldRepository : SqlWorldRepository
{
    private SqliteConnection? _connection;

    public SqliteWorldRepository(SaveGamePaths paths)
        : base(paths)
    {
    }

    private protected override DbConnection? OpenConnection => _connection;

    /// <summary>The open connection, typed: the prepared commands below are <see cref="SqliteCommand"/>s.</summary>
    private new SqliteConnection Connection =>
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

    public override void Initialize()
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
            EnsureLightSwitchSchema(); // #4587: the lamps of the light switches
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
            // #4344: a dyed block built into a ship keeps its dye and glow — every older row defaults to undyed.
            TryExecute("ALTER TABLE structure_edit ADD COLUMN tint INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE structure_edit ADD COLUMN glow INTEGER NOT NULL DEFAULT 0;");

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
            // #4620: the lock a door key was linked to, and whether it is shut; 0 = a door without a lock.
            TryExecute("ALTER TABLE door ADD COLUMN lock_id INTEGER NOT NULL DEFAULT 0;");
            TryExecute("ALTER TABLE door ADD COLUMN locked INTEGER NOT NULL DEFAULT 0;");
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 11 or 26)
        {
            throw new InvalidDataException(
                $"SQLite database is corrupted: {_paths.DatabaseFile}",
                ex);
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

    // --- Prepared hot paths (#1506) and the SQLite-only reads ---

    public override void SetBlock(string planet, Vector3i worldPosition, ushort block, int tint = 0, int glow = 0, int shape = 0, string owner = "")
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

    /// <summary>Two steps — the cell's row, then the owner's name — rather than the base class's join.</summary>
    public override (string Owner, DateTime? EditedUtc)? GetBlockAttribution(string planet, Vector3i worldPosition)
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

    public override IReadOnlyList<BlockEdit> LoadChunkEdits(string planet, ChunkCoord chunk)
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

    public override IReadOnlyList<EditColumnTop> LoadEditColumnTops(string planet, int minX, int minZ, int maxX, int maxZ)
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

    public override void SaveFluidCell(string planet, Vector3i worldPosition, byte level, bool falling)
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

    public override void DeleteFluidCell(string planet, Vector3i worldPosition)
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

    public override void SaveFireCell(string planet, Vector3i worldPosition, double remaining, int generation)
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

    public override void DeleteFireCell(string planet, Vector3i worldPosition)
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

    // --- Dialect ---

    private protected override void AddBlobParameter(DbCommand command, string name, byte[] value)
        => ((SqliteCommand)command).Parameters.Add(name, SqliteType.Blob).Value = value;

    private protected override string InsertedIdSuffix => "; SELECT last_insert_rowid();";

    private protected override bool ReadFlag(DbDataReader reader, int ordinal) => reader.GetInt64(ordinal) != 0;

    private protected override string InsertFluidSourceSql =>
        "INSERT OR IGNORE INTO fluid_source (planet, x, y, z) VALUES (@p, @x, @y, @z);";

    private protected override string MarkPlacedWaterSourcesSql =>
        "INSERT OR IGNORE INTO fluid_source (planet, x, y, z) " +
        "SELECT e.planet, e.x, e.y, e.z FROM block_edit e " +
        "WHERE e.block = @w AND e.owner_id <> 0 AND NOT EXISTS (" +
        "SELECT 1 FROM fluid_cell f WHERE f.planet = e.planet AND f.x = e.x AND f.y = e.y AND f.z = e.z);";

    private protected override bool IsIgnorableMigrationError(DbException error) => error is SqliteException;

    // --- Maintenance ---

    private protected override void FlushLocked()
    {
        // Checkpoint the WAL into the main database file so a copy is fully consistent.
        Execute("PRAGMA wal_checkpoint(TRUNCATE);");
    }

    private protected override string BackupExtension => ".db";

    private protected override void WriteBackupLocked(string target) => VacuumInto(Connection, target);

    public override string? CreateBackgroundBackup(string label)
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

    public override void Dispose()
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
