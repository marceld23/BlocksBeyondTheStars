// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>The per-cell world state beside the block edits: flora regrowth, weather deposits, flowing fluid cells,
/// player-placed water sources and burning cells.</summary>
public abstract partial class SqlWorldRepository
{
    // --- Flora regrowth (harvested plants returning on their cell) ---

    public void SaveFloraRegrow(string planet, Vector3i worldPosition, ushort block, double timer, int tint = 0)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO flora_regrow (planet, x, y, z, block, timer, tint) " +
                              "VALUES (@p, @x, @y, @z, @b, @t, @c) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET block=excluded.block, timer=excluded.timer, tint=excluded.tint;";
            cmd.AddParameter("@c", tint);
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.AddParameter("@b", (int)block);
            cmd.AddParameter("@t", timer);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredFloraRegrow> ListFloraRegrow(string planet)
    {
        var result = new List<StoredFloraRegrow>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, timer, tint FROM flora_regrow WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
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
            cmd.CommandText = "DELETE FROM flora_regrow WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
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
                              "VALUES (@p, @x, @y, @z, @b, @t) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET block=excluded.block, timer=excluded.timer;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.AddParameter("@b", (int)block);
            cmd.AddParameter("@t", timer);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredWeatherDeposit> ListWeatherDeposits(string planet)
    {
        var result = new List<StoredWeatherDeposit>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, timer FROM weather_deposit WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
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
            cmd.CommandText = "DELETE FROM weather_deposit WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Flowing fluid cells (level state, so a restart doesn't promote them to sources — #657) ---

    /// <summary>The plain statement; the SQLite repository overrides it with a prepared command (#1506).</summary>
    public virtual void SaveFluidCell(string planet, Vector3i worldPosition, byte level, bool falling)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO fluid_cell (planet, x, y, z, level, falling) " +
                              "VALUES (@p, @x, @y, @z, @l, @f) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET level=excluded.level, falling=excluded.falling;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.AddParameter("@l", (int)level);
            cmd.AddParameter("@f", falling ? 1 : 0);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredFluidCell> ListFluidCells(string planet)
    {
        var result = new List<StoredFluidCell>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, level, falling FROM fluid_cell WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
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

    /// <summary>The plain statement; the SQLite repository overrides it with a prepared command (#1506).</summary>
    public virtual void DeleteFluidCell(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM fluid_cell WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Player-placed water sources (#2515) ---

    public void SaveFluidSource(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = InsertFluidSourceSql;
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<Vector3i> ListFluidSources(string planet)
    {
        var result = new List<Vector3i>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z FROM fluid_source WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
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
            cmd.CommandText = "DELETE FROM fluid_source WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }

    public int MarkPlacedWaterSources(ushort waterBlock)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = MarkPlacedWaterSourcesSql;
            cmd.AddParameter("@w", (int)waterBlock);
            return cmd.ExecuteNonQuery();
        }
    }

    // --- Burning cells (burn timers, so a restart doesn't strand permanent flames — #784) ---

    /// <summary>The plain statement; the SQLite repository overrides it with a prepared command (#1506).</summary>
    public virtual void SaveFireCell(string planet, Vector3i worldPosition, double remaining, int generation)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO fire_cell (planet, x, y, z, remaining, gen) " +
                              "VALUES (@p, @x, @y, @z, @r, @g) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET remaining=excluded.remaining, gen=excluded.gen;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.AddParameter("@r", remaining);
            cmd.AddParameter("@g", generation);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredFireCell> ListFireCells(string planet)
    {
        var result = new List<StoredFireCell>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, remaining, gen FROM fire_cell WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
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

    /// <summary>The plain statement; the SQLite repository overrides it with a prepared command (#1506).</summary>
    public virtual void DeleteFireCell(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM fire_cell WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.ExecuteNonQuery();
        }
    }
}
