// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Persistence;

/// <summary>Posters (#4141, #4142): table <c>poster</c>, one row per poster, keyed by (scope, id) — a world's location
/// id or a ship's store id. A poster is not a block, so it never touches <c>block_edit</c>.</summary>
public abstract partial class SqlWorldRepository
{
    public void SavePoster(StoredPoster poster)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText =
                "INSERT INTO poster (scope, id, x, y, z, face, w, h, palette, pixels, owner_id, owner_name, created_unix, kind, text, dir, style) " +
                "VALUES (@s, @i, @x, @y, @z, @f, @w, @h, @pa, @px, @oi, @on, @c, @k, @t, @d, @st) " +
                "ON CONFLICT(scope, id) DO UPDATE SET x = excluded.x, y = excluded.y, z = excluded.z, face = excluded.face, " +
                "w = excluded.w, h = excluded.h, palette = excluded.palette, pixels = excluded.pixels, " +
                "owner_id = excluded.owner_id, owner_name = excluded.owner_name, created_unix = excluded.created_unix, " +
                "kind = excluded.kind, text = excluded.text, dir = excluded.dir, style = excluded.style;";
            cmd.AddParameter("@s", poster.Scope);
            cmd.AddParameter("@i", poster.Id);
            cmd.AddParameter("@x", poster.X);
            cmd.AddParameter("@y", poster.Y);
            cmd.AddParameter("@z", poster.Z);
            cmd.AddParameter("@f", poster.Face);
            cmd.AddParameter("@w", poster.W);
            cmd.AddParameter("@h", poster.H);
            cmd.AddParameter("@pa", poster.Palette ?? string.Empty);
            cmd.AddParameter("@px", poster.Pixels ?? string.Empty);
            cmd.AddParameter("@oi", poster.OwnerId ?? string.Empty);
            cmd.AddParameter("@on", poster.OwnerName ?? string.Empty);
            cmd.AddParameter("@c", poster.CreatedUnix);
            cmd.AddParameter("@k", poster.Kind);
            cmd.AddParameter("@t", poster.Text ?? string.Empty);
            cmd.AddParameter("@d", poster.Dir);
            cmd.AddParameter("@st", poster.Style);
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
                              "FROM poster WHERE scope = @s ORDER BY id;";
            cmd.AddParameter("@s", scope);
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
            cmd.CommandText = "DELETE FROM poster WHERE scope = @s AND id = @i;";
            cmd.AddParameter("@s", scope);
            cmd.AddParameter("@i", id);
            cmd.ExecuteNonQuery();
        }
    }
}
