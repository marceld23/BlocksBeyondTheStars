// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Microsoft.Data.Sqlite;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>Posters (#4141, #4142) in the SQLite save: table <c>poster</c>, one row per poster, keyed by (scope, id) — a
/// world's location id or a ship's store id. A poster is not a block, so it never touches <c>block_edit</c>.</summary>
public sealed partial class SqliteWorldRepository
{
    /// <summary>Creates the table on a save that has none (every save written before posters) and adds the sign columns
    /// (#4249, and #4258's <c>style</c>) to one written before signs. Additive: an older build simply never reads them.</summary>
    private void EnsurePosterSchema()
    {
        Execute(@"
            CREATE TABLE IF NOT EXISTS poster (
                scope TEXT NOT NULL, id INTEGER NOT NULL,
                x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL, face INTEGER NOT NULL,
                w INTEGER NOT NULL, h INTEGER NOT NULL, palette TEXT NOT NULL, pixels TEXT NOT NULL,
                owner_id TEXT NOT NULL DEFAULT '', owner_name TEXT NOT NULL DEFAULT '', created_unix INTEGER NOT NULL DEFAULT 0,
                kind INTEGER NOT NULL DEFAULT 0, text TEXT NOT NULL DEFAULT '', dir INTEGER NOT NULL DEFAULT 0,
                style INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (scope, id));");
        // #4249: signs share the table. A save written before them gets the three columns; on a fresh one the CREATE
        // above already made them, the ALTERs throw "duplicate column" and are harmlessly ignored.
        TryExecute("ALTER TABLE poster ADD COLUMN kind INTEGER NOT NULL DEFAULT 0;");
        TryExecute("ALTER TABLE poster ADD COLUMN text TEXT NOT NULL DEFAULT '';");
        TryExecute("ALTER TABLE poster ADD COLUMN dir INTEGER NOT NULL DEFAULT 0;");
        // #4258: a sign's look; a save written before holo signs reads 0, wood.
        TryExecute("ALTER TABLE poster ADD COLUMN style INTEGER NOT NULL DEFAULT 0;");
    }

    public void SavePoster(StoredPoster poster)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText =
                "INSERT INTO poster (scope, id, x, y, z, face, w, h, palette, pixels, owner_id, owner_name, created_unix, kind, text, dir, style) " +
                "VALUES ($s, $i, $x, $y, $z, $f, $w, $h, $pa, $px, $oi, $on, $c, $k, $t, $d, $st) " +
                "ON CONFLICT(scope, id) DO UPDATE SET x = excluded.x, y = excluded.y, z = excluded.z, face = excluded.face, " +
                "w = excluded.w, h = excluded.h, palette = excluded.palette, pixels = excluded.pixels, " +
                "owner_id = excluded.owner_id, owner_name = excluded.owner_name, created_unix = excluded.created_unix, " +
                "kind = excluded.kind, text = excluded.text, dir = excluded.dir, style = excluded.style;";
            cmd.Parameters.AddWithValue("$s", poster.Scope);
            cmd.Parameters.AddWithValue("$i", poster.Id);
            cmd.Parameters.AddWithValue("$x", poster.X);
            cmd.Parameters.AddWithValue("$y", poster.Y);
            cmd.Parameters.AddWithValue("$z", poster.Z);
            cmd.Parameters.AddWithValue("$f", poster.Face);
            cmd.Parameters.AddWithValue("$w", poster.W);
            cmd.Parameters.AddWithValue("$h", poster.H);
            cmd.Parameters.AddWithValue("$pa", poster.Palette ?? string.Empty);
            cmd.Parameters.AddWithValue("$px", poster.Pixels ?? string.Empty);
            cmd.Parameters.AddWithValue("$oi", poster.OwnerId ?? string.Empty);
            cmd.Parameters.AddWithValue("$on", poster.OwnerName ?? string.Empty);
            cmd.Parameters.AddWithValue("$c", poster.CreatedUnix);
            cmd.Parameters.AddWithValue("$k", poster.Kind);
            cmd.Parameters.AddWithValue("$t", poster.Text ?? string.Empty);
            cmd.Parameters.AddWithValue("$d", poster.Dir);
            cmd.Parameters.AddWithValue("$st", poster.Style);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredPoster> ListPosters(string scope)
    {
        var result = new List<StoredPoster>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, x, y, z, face, w, h, palette, pixels, owner_id, owner_name, created_unix, kind, text, dir, style " +
                              "FROM poster WHERE scope = $s ORDER BY id;";
            cmd.Parameters.AddWithValue("$s", scope);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredPoster
                {
                    Scope = scope,
                    Id = reader.GetInt32(0),
                    X = reader.GetInt32(1),
                    Y = reader.GetInt32(2),
                    Z = reader.GetInt32(3),
                    Face = reader.GetInt32(4),
                    W = reader.GetInt32(5),
                    H = reader.GetInt32(6),
                    Palette = reader.GetString(7),
                    Pixels = reader.GetString(8),
                    OwnerId = reader.GetString(9),
                    OwnerName = reader.GetString(10),
                    CreatedUnix = reader.GetInt64(11),
                    Kind = reader.GetInt32(12),
                    Text = reader.GetString(13),
                    Dir = reader.GetInt32(14),
                    Style = reader.GetInt32(15),
                });
            }
        }

        return result;
    }

    public void DeletePoster(string scope, int id)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM poster WHERE scope = $s AND id = $i;";
            cmd.Parameters.AddWithValue("$s", scope);
            cmd.Parameters.AddWithValue("$i", id);
            cmd.ExecuteNonQuery();
        }
    }
}
