// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>The light switches' links (#4587): table <c>light_switch</c>, one row per switch that has lamps, keyed by
/// (planet, x, y, z). Read once per scope and written only when a player changes a link, so the plain statements do for
/// both databases.</summary>
public abstract partial class SqlWorldRepository
{
    public void SaveLightSwitch(StoredLightSwitch row)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO light_switch (planet, x, y, z, lamps) VALUES (@p, @x, @y, @z, @l) " +
                              "ON CONFLICT (planet, x, y, z) DO UPDATE SET lamps = excluded.lamps;";
            cmd.AddParameter("@p", row.Planet);
            cmd.AddParameter("@x", row.X);
            cmd.AddParameter("@y", row.Y);
            cmd.AddParameter("@z", row.Z);
            cmd.AddParameter("@l", row.Lamps ?? string.Empty);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredLightSwitch> ListLightSwitches(string planet)
    {
        var result = new List<StoredLightSwitch>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, lamps FROM light_switch WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredLightSwitch
                {
                    Planet = planet,
                    X = reader.GetInt32(0),
                    Y = reader.GetInt32(1),
                    Z = reader.GetInt32(2),
                    Lamps = reader.GetString(3),
                });
            }
        }

        return result;
    }

    public void DeleteLightSwitch(string planet, Vector3i cell)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM light_switch WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", cell.X);
            cmd.AddParameter("@y", cell.Y);
            cmd.AddParameter("@z", cell.Z);
            cmd.ExecuteNonQuery();
        }
    }
}
