// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>The sound layer of the other side (#3907): table <c>sound_edit</c>, one row per sound block, keyed by
/// (planet, x, y, z). A table of its own on purpose — <c>block_edit</c> is the real world, and nothing that reads it
/// may ever meet a sound block.</summary>
public abstract partial class SqlWorldRepository
{
    /// <summary>The plain statement; the SQLite repository overrides it with a prepared command.</summary>
    public virtual void SaveSoundCell(string planet, Vector3i worldPosition, int glow, string owner)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO sound_edit (planet, x, y, z, glow, owner) VALUES (@p, @x, @y, @z, @g, @o) " +
                              "ON CONFLICT (planet, x, y, z) DO UPDATE SET glow = excluded.glow, owner = excluded.owner;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.AddParameter("@g", glow);
            cmd.AddParameter("@o", owner ?? string.Empty);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredSoundCell> ListSoundCells(string planet)
    {
        var result = new List<StoredSoundCell>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, glow, owner FROM sound_edit WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredSoundCell
                {
                    Planet = planet,
                    X = reader.GetInt32(0),
                    Y = reader.GetInt32(1),
                    Z = reader.GetInt32(2),
                    Glow = reader.GetInt32(3),
                    Owner = reader.GetString(4),
                });
            }
        }

        return result;
    }

    /// <summary>The plain statement; the SQLite repository overrides it with a prepared command.</summary>
    public virtual void DeleteSoundCell(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM sound_edit WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }

    public int CountSoundCells(string planet, string owner)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM sound_edit WHERE planet = @p AND owner = @o;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@o", owner ?? string.Empty);
            return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }
    }
}
