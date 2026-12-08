// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>What players make and report: paint designs and their reports, the world's report list, custom block
/// forms and world textures.</summary>
public abstract partial class SqlWorldRepository
{
    // --- Paint designs (player-painted block bitmaps, referenced by shape-descriptor design bits) ---

    public void SavePaintDesign(StoredPaintDesign design)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO paint_design (id, owner, pixels, owner_name) VALUES (@i, @o, @x, @n) " +
                              "ON CONFLICT(id) DO UPDATE SET owner=excluded.owner, pixels=excluded.pixels, " +
                              "owner_name=excluded.owner_name;";
            cmd.AddParameter("@i", design.Id);
            cmd.AddParameter("@o", design.OwnerId);
            cmd.AddParameter("@x", design.Pixels);
            cmd.AddParameter("@n", design.OwnerName);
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
            cmd.CommandText = "DELETE FROM paint_design WHERE id = @i;";
            cmd.AddParameter("@i", id);
            cmd.ExecuteNonQuery();
        }
    }

    public void SavePaintReport(StoredPaintReport report)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO paint_report (reporter, owner, design_id, planet, x, y, z, created_unix, kind) " +
                              "VALUES (@r, @o, @d, @p, @x, @y, @z, @c, @k);";
            cmd.AddParameter("@k", string.IsNullOrEmpty(report.Kind) ? "paint" : report.Kind);
            cmd.AddParameter("@r", report.ReporterId);
            cmd.AddParameter("@o", report.OwnerId);
            cmd.AddParameter("@d", report.DesignId);
            cmd.AddParameter("@p", report.Planet);
            cmd.AddParameter("@x", report.X);
            cmd.AddParameter("@y", report.Y);
            cmd.AddParameter("@z", report.Z);
            cmd.AddParameter("@c", report.CreatedUnix);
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
                              "x, y, z, evidence, created_unix, state, handled_by, handled_unix) VALUES (@k, @r, @rn, @t, @tn, @n, @p, " +
                              "@hp, @x, @y, @z, @e, @c, @s, @hb, @hu)" + InsertedIdSuffix;
            cmd.AddParameter("@k", report.Kind);
            cmd.AddParameter("@r", report.ReporterId);
            cmd.AddParameter("@rn", report.ReporterName);
            cmd.AddParameter("@t", report.TargetId);
            cmd.AddParameter("@tn", report.TargetName);
            cmd.AddParameter("@n", report.Note);
            cmd.AddParameter("@p", report.Planet);
            cmd.AddParameter("@hp", report.HasPosition ? 1 : 0);
            cmd.AddParameter("@x", (double)report.X);
            cmd.AddParameter("@y", (double)report.Y);
            cmd.AddParameter("@z", (double)report.Z);
            cmd.AddParameter("@e", report.Evidence);
            cmd.AddParameter("@c", report.CreatedUnix);
            cmd.AddParameter("@s", string.IsNullOrEmpty(report.State) ? "open" : report.State);
            cmd.AddParameter("@hb", report.HandledBy);
            cmd.AddParameter("@hu", report.HandledUnix);
            report.Id = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            return report.Id;
        }
    }

    public void SetPlayerReportState(long id, string state, string handledBy, long handledUnix)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "UPDATE player_report SET state = @s, handled_by = @hb, handled_unix = @hu WHERE id = @i;";
            cmd.AddParameter("@s", state);
            cmd.AddParameter("@hb", handledBy);
            cmd.AddParameter("@hu", handledUnix);
            cmd.AddParameter("@i", id);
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
                    HasPosition = ReadFlag(reader, 8),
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
            cmd.CommandText = "INSERT INTO custom_shape (id, owner, owner_name, name, voxels) VALUES (@i, @o, @n, @m, @v) " +
                              "ON CONFLICT(id) DO UPDATE SET owner=excluded.owner, owner_name=excluded.owner_name, " +
                              "name=excluded.name, voxels=excluded.voxels;";
            cmd.AddParameter("@i", shape.Id);
            cmd.AddParameter("@o", shape.OwnerId);
            cmd.AddParameter("@n", shape.OwnerName);
            cmd.AddParameter("@m", shape.Name);
            cmd.AddParameter("@v", shape.Voxels);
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
            cmd.CommandText = "DELETE FROM custom_shape WHERE id = @i;";
            cmd.AddParameter("@i", id);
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
                              "VALUES (@k, @f, @s, @d, @o, @n, @c) " +
                              "ON CONFLICT(key) DO UPDATE SET frames=excluded.frames, fps=excluded.fps, data=excluded.data, " +
                              "owner=excluded.owner, owner_name=excluded.owner_name, created_unix=excluded.created_unix;";
            cmd.AddParameter("@k", texture.Key);
            cmd.AddParameter("@f", texture.Frames);
            cmd.AddParameter("@s", texture.Fps);
            cmd.AddParameter("@d", texture.Data);
            cmd.AddParameter("@o", texture.OwnerId);
            cmd.AddParameter("@n", texture.OwnerName);
            cmd.AddParameter("@c", texture.CreatedUnix);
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
            cmd.CommandText = "DELETE FROM world_texture WHERE key = @k;";
            cmd.AddParameter("@k", key);
            cmd.ExecuteNonQuery();
        }
    }
}
