// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Persistence;

/// <summary>Placed things with a position: player-built space stations, beacons, beam pads, Crystal Net cells, planet
/// bases and their landing pads.</summary>
public abstract partial class SqlWorldRepository
{
    // --- Player-built space stations (item 20 S4) ---

    public void SaveSpaceStructure(StoredSpaceStructure s)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO space_structure (id, owner, name, location, px, py, pz, boardable, blocks, stamped, smin_x, smin_y, smin_z) " +
                              "VALUES (@id, @o, @n, @loc, @px, @py, @pz, @b, @blk, @st, @sx, @sy, @sz) " +
                              "ON CONFLICT(id) DO UPDATE SET owner=excluded.owner, name=excluded.name, location=excluded.location, " +
                              "px=excluded.px, py=excluded.py, pz=excluded.pz, boardable=excluded.boardable, blocks=excluded.blocks, " +
                              "stamped=excluded.stamped, smin_x=excluded.smin_x, smin_y=excluded.smin_y, smin_z=excluded.smin_z;";
            cmd.AddParameter("@id", s.Id);
            cmd.AddParameter("@o", s.OwnerId);
            cmd.AddParameter("@n", s.Name);
            cmd.AddParameter("@loc", s.Location);
            cmd.AddParameter("@px", s.PosX);
            cmd.AddParameter("@py", s.PosY);
            cmd.AddParameter("@pz", s.PosZ);
            cmd.AddParameter("@b", s.Boardable ? 1 : 0);
            cmd.AddParameter("@blk", s.Blocks);
            cmd.AddParameter("@st", s.Stamped ? 1 : 0);
            cmd.AddParameter("@sx", s.StampMinX);
            cmd.AddParameter("@sy", s.StampMinY);
            cmd.AddParameter("@sz", s.StampMinZ);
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
            cmd.CommandText = "DELETE FROM space_structure WHERE id = @id;";
            cmd.AddParameter("@id", id);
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
                              "VALUES (@p, @x, @y, @z, @l, @o) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET label=excluded.label, owner=excluded.owner;";
            cmd.AddParameter("@p", beacon.Planet);
            cmd.AddParameter("@x", beacon.X);
            cmd.AddParameter("@y", beacon.Y);
            cmd.AddParameter("@z", beacon.Z);
            cmd.AddParameter("@l", beacon.Label);
            cmd.AddParameter("@o", beacon.OwnerId);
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
            cmd.CommandText = "SELECT x, y, z, label, owner FROM beacon WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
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
            cmd.CommandText = "DELETE FROM beacon WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", x);
            cmd.AddParameter("@y", y);
            cmd.AddParameter("@z", z);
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
                              "VALUES (@p, @x, @y, @z, @n, @o) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET name=excluded.name, owner=excluded.owner;";
            cmd.AddParameter("@p", beam.Planet);
            cmd.AddParameter("@x", beam.X);
            cmd.AddParameter("@y", beam.Y);
            cmd.AddParameter("@z", beam.Z);
            cmd.AddParameter("@n", beam.Name);
            cmd.AddParameter("@o", beam.OwnerId);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredBeam> ListBeams(string planet)
    {
        var result = new List<StoredBeam>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, name, owner FROM beam WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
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
            cmd.CommandText = "DELETE FROM beam WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", x);
            cmd.AddParameter("@y", y);
            cmd.AddParameter("@z", z);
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
                              "VALUES (@p, @x, @y, @z, @k, @o, @m, @c, @l) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET kind=excluded.kind, owner=excluded.owner, " +
                              "mode=excluded.mode, config=excluded.config, label=excluded.label;";
            cmd.AddParameter("@p", cell.Planet);
            cmd.AddParameter("@x", cell.X);
            cmd.AddParameter("@y", cell.Y);
            cmd.AddParameter("@z", cell.Z);
            cmd.AddParameter("@k", cell.Kind);
            cmd.AddParameter("@o", cell.OwnerId);
            cmd.AddParameter("@m", cell.Mode);
            cmd.AddParameter("@c", cell.Config);
            cmd.AddParameter("@l", cell.Label);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredCrystalCell> ListCrystalCells(string planet)
    {
        var result = new List<StoredCrystalCell>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, kind, owner, mode, config, label FROM crystal_cell WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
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
            cmd.CommandText = "DELETE FROM crystal_cell WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", x);
            cmd.AddParameter("@y", y);
            cmd.AddParameter("@z", z);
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
                              "VALUES (@p, @x, @y, @z, @n, @o) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET name=excluded.name, owner=excluded.owner;";
            cmd.AddParameter("@p", basePoint.Planet);
            cmd.AddParameter("@x", basePoint.X);
            cmd.AddParameter("@y", basePoint.Y);
            cmd.AddParameter("@z", basePoint.Z);
            cmd.AddParameter("@n", basePoint.Name);
            cmd.AddParameter("@o", basePoint.OwnerId);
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
            cmd.CommandText = "DELETE FROM base_claim WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", x);
            cmd.AddParameter("@y", y);
            cmd.AddParameter("@z", z);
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
                              "VALUES (@p, @x, @y, @z, @n, @o, @a) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET name=excluded.name, owner=excluded.owner, access=excluded.access;";
            cmd.AddParameter("@p", pad.Planet);
            cmd.AddParameter("@x", pad.X);
            cmd.AddParameter("@y", pad.Y);
            cmd.AddParameter("@z", pad.Z);
            cmd.AddParameter("@n", pad.Name);
            cmd.AddParameter("@o", pad.OwnerId);
            cmd.AddParameter("@a", pad.Access);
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
            cmd.CommandText = "DELETE FROM base_pad WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", x);
            cmd.AddParameter("@y", y);
            cmd.AddParameter("@z", z);
            cmd.ExecuteNonQuery();
        }
    }

    // --- A whole body (#4789) ---

    /// <summary>The tables <see cref="DeleteBody"/> empties, each with the column that names the location. A new table with a
    /// <c>planet</c> column belongs here or into the written exceptions of the contract test.</summary>
    internal static readonly IReadOnlyList<(string Table, string Column)> BodyTables = new[]
    {
        ("block_edit", "planet"),
        ("structure_overlay", "planet"),
        ("container", "planet"),
        ("door", "planet"),
        ("beacon", "planet"),
        ("beam", "planet"),
        ("crystal_cell", "planet"),
        ("flora_regrow", "planet"),
        ("weather_deposit", "planet"),
        ("fluid_cell", "planet"),
        ("fluid_source", "planet"),
        ("fire_cell", "planet"),
        ("sound_edit", "planet"),
        ("light_switch", "planet"),
        ("poster", "scope"),
    };

    public void DeleteBody(string location)
    {
        RunInTransaction(() =>
        {
            foreach (var (table, column) in BodyTables)
            {
                using var cmd = Connection.CreateCommand();
                cmd.CommandText = $"DELETE FROM {table} WHERE {column} = @p;"; // names from the list above, never from outside
                cmd.AddParameter("@p", location);
                cmd.ExecuteNonQuery();
            }
        });
    }
}
