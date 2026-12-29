// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>Player block edits (<c>block_edit</c>, with the interned <c>player_ref</c> owners) and the edits of
/// in-space structures (<c>structure_edit</c>).</summary>
public abstract partial class SqlWorldRepository
{
    // --- Block edits ---

    /// <summary>The plain statement; the SQLite repository overrides it with a prepared command (#1506).</summary>
    public virtual void SetBlock(string planet, Vector3i worldPosition, ushort block, int tint = 0, int glow = 0, int shape = 0, string owner = "")
    {
        lock (_gate)
        {
            // A server-internal write (worldgen stamp, flora regrowth, structure placement) carries no owner and
            // must not clear an existing one: if a player dyed a block and the world later re-stamps that cell,
            // "who touched this last" is still more useful than nothing. Hence the COALESCE-style keep below.
            int ownerId = string.IsNullOrEmpty(owner) ? 0 : InternPlayerLocked(owner);
            long now = ownerId == 0 ? 0 : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            using var cmd = Connection.CreateCommand();
            cmd.CommandText =
                "INSERT INTO block_edit (planet, x, y, z, block, tint, glow, shape, owner_id, edited_unix) " +
                "VALUES (@p, @x, @y, @z, @b, @t, @g, @s, @o, @u) " +
                "ON CONFLICT(planet, x, y, z) DO UPDATE SET block = excluded.block, tint = excluded.tint, " +
                "glow = excluded.glow, shape = excluded.shape, " +
                "owner_id = CASE WHEN excluded.owner_id = 0 THEN block_edit.owner_id ELSE excluded.owner_id END, " +
                "edited_unix = CASE WHEN excluded.owner_id = 0 THEN block_edit.edited_unix ELSE excluded.edited_unix END;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);
            cmd.AddParameter("@b", (int)block);
            cmd.AddParameter("@t", tint);
            cmd.AddParameter("@g", glow);
            cmd.AddParameter("@s", shape);
            cmd.AddParameter("@o", ownerId);
            cmd.AddParameter("@u", now);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Maps a player id to its small integer surrogate, inserting it on first use. Callers hold
    /// <c>_gate</c>. Cached in memory because block writes are hot — one dictionary hit per mined block instead
    /// of a round trip.</summary>
    private protected int InternPlayerLocked(string playerId)
    {
        if (_playerRefCache.TryGetValue(playerId, out int cached))
        {
            return cached;
        }

        using var cmd = Connection.CreateCommand();
        cmd.CommandText = "INSERT INTO player_ref (name) VALUES (@n) ON CONFLICT(name) DO NOTHING; " +
                          "SELECT id FROM player_ref WHERE name = @n;";
        cmd.AddParameter("@n", playerId);
        int id = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        _playerRefCache[playerId] = id;
        return id;
    }

    /// <summary>One query joining the owner's name; the SQLite repository overrides it with its two-step lookup.</summary>
    public virtual (string Owner, DateTime? EditedUtc)? GetBlockAttribution(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText =
                "SELECT COALESCE(r.name, ''), e.edited_unix FROM block_edit e " +
                "LEFT JOIN player_ref r ON r.id = e.owner_id " +
                "WHERE e.planet = @p AND e.x = @x AND e.y = @y AND e.z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", worldPosition.X);
            cmd.AddParameter("@y", worldPosition.Y);
            cmd.AddParameter("@z", worldPosition.Z);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                return null; // untouched cell — still the procedural baseline
            }

            string owner = reader.GetString(0);
            long unix = reader.GetInt64(1);
            return (owner, unix > 0 ? DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime : null);
        }
    }

    public void DeleteBlockEdits(string planet, Vector3i min, Vector3i max)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM block_edit WHERE planet = @p " +
                              "AND x BETWEEN @minx AND @maxx AND y BETWEEN @miny AND @maxy AND z BETWEEN @minz AND @maxz;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@minx", min.X);
            cmd.AddParameter("@maxx", max.X);
            cmd.AddParameter("@miny", min.Y);
            cmd.AddParameter("@maxy", max.Y);
            cmd.AddParameter("@minz", min.Z);
            cmd.AddParameter("@maxz", max.Z);
            cmd.ExecuteNonQuery();
        }
    }

    public bool HasPlayerBlockEdits(string planet, Vector3i min, Vector3i max)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM block_edit WHERE planet = @p AND owner_id <> 0 " +
                              "AND x BETWEEN @minx AND @maxx AND y BETWEEN @miny AND @maxy AND z BETWEEN @minz AND @maxz " +
                              "LIMIT 1;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@minx", min.X);
            cmd.AddParameter("@maxx", max.X);
            cmd.AddParameter("@miny", min.Y);
            cmd.AddParameter("@maxy", max.Y);
            cmd.AddParameter("@minz", min.Z);
            cmd.AddParameter("@maxz", max.Z);
            return cmd.ExecuteScalar() is not null;
        }
    }

    public bool HasPlayerBuiltBlocks(string planet, Vector3i min, Vector3i max, IReadOnlyCollection<ushort> passable)
        => HasBlocksBuiltByOthers(planet, min, max, passable, System.Array.Empty<string>());

    public bool HasBlocksBuiltByOthers(string planet, Vector3i min, Vector3i max, IReadOnlyCollection<ushort> passable, IReadOnlyCollection<string> ownPlayerIds)
    {
        // The id list holds integers the server built itself (never player text), so it is inlined like ListBlockEditsMatching's;
        // the box and the planet stay parameters. #3176: a cell still holding the weather snow (or festival deposit) it tracks is the sky's.
        string except = passable.Count == 0 ? "-1" : string.Join(",", passable.Select(b => ((int)b).ToString(CultureInfo.InvariantCulture)));
        string notOwn = ownPlayerIds.Count == 0 ? string.Empty
            : "AND owner_id NOT IN (SELECT id FROM player_ref WHERE name IN (" +
              string.Join(",", Enumerable.Range(0, ownPlayerIds.Count).Select(i => "@o" + i.ToString(CultureInfo.InvariantCulture))) + ")) ";
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            int next = 0;
            foreach (string own in ownPlayerIds)
            {
                cmd.AddParameter("@o" + (next++).ToString(CultureInfo.InvariantCulture), own);
            }

            cmd.CommandText = "SELECT 1 FROM block_edit WHERE planet = @p AND owner_id <> 0 AND block <> 0 " +
                              $"AND block NOT IN ({except}) " + notOwn +
                              "AND x BETWEEN @minx AND @maxx AND y BETWEEN @miny AND @maxy AND z BETWEEN @minz AND @maxz " +
                              "AND NOT EXISTS (SELECT 1 FROM weather_deposit d WHERE d.planet = block_edit.planet AND d.x = block_edit.x AND d.y = block_edit.y AND d.z = block_edit.z AND d.block = block_edit.block) LIMIT 1;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@minx", min.X);
            cmd.AddParameter("@maxx", max.X);
            cmd.AddParameter("@miny", min.Y);
            cmd.AddParameter("@maxy", max.Y);
            cmd.AddParameter("@minz", min.Z);
            cmd.AddParameter("@maxz", max.Z);
            return cmd.ExecuteScalar() is not null;
        }
    }

    public bool TryGetPlayerBlockEditBounds(string planet, Vector3i min, Vector3i max, out Vector3i lo, out Vector3i hi)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT MIN(x), MAX(x), MIN(y), MAX(y), MIN(z), MAX(z) FROM block_edit " +
                              "WHERE planet = @p AND owner_id <> 0 " +
                              "AND x BETWEEN @minx AND @maxx AND y BETWEEN @miny AND @maxy AND z BETWEEN @minz AND @maxz;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@minx", min.X);
            cmd.AddParameter("@maxx", max.X);
            cmd.AddParameter("@miny", min.Y);
            cmd.AddParameter("@maxy", max.Y);
            cmd.AddParameter("@minz", min.Z);
            cmd.AddParameter("@maxz", max.Z);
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
            // >> sign-extends a negative left operand (SQLite and PostgreSQL alike), so the shift is the floor division WorldToChunk does
            // (ChunkSize 16 = 1 << 4; the repository tests pin negative cells).
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT x >> 4, y >> 4, z >> 4 FROM block_edit " +
                              "WHERE planet = @p AND owner_id <> 0 " +
                              "AND x BETWEEN @minx AND @maxx AND y BETWEEN @miny AND @maxy AND z BETWEEN @minz AND @maxz LIMIT @limit;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@minx", min.X);
            cmd.AddParameter("@maxx", max.X);
            cmd.AddParameter("@miny", min.Y);
            cmd.AddParameter("@maxy", max.Y);
            cmd.AddParameter("@minz", min.Z);
            cmd.AddParameter("@maxz", max.Z);
            cmd.AddParameter("@limit", limit);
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
        // the planet stay parameters. The form index is ShapeCode.ShapeOf in SQL: bits 2..7 plus bits 30..31 as its
        // high two bits (#4334). Both SQLite and PostgreSQL shift a negative integer arithmetically, and every bitwise
        // operator is parenthesised because PostgreSQL gives them all the same precedence.
        string blockList = blocks.Count == 0 ? "-1" : string.Join(",", blocks.Select(b => ((int)b).ToString(CultureInfo.InvariantCulture)));
        string shapeList = shapeIndices.Count == 0 ? "-1" : string.Join(",", shapeIndices.Select(s => s.ToString(CultureInfo.InvariantCulture)));
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, tint, glow, shape FROM block_edit WHERE planet = @p AND block <> 0 " +
                              "AND x BETWEEN @minx AND @maxx AND y BETWEEN @miny AND @maxy AND z BETWEEN @minz AND @maxz " +
                              $"AND (block IN ({blockList}) OR (((shape >> 2) & 63) | (((shape >> 30) & 3) << 6)) IN ({shapeList})) LIMIT @lim;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@minx", min.X);
            cmd.AddParameter("@maxx", max.X);
            cmd.AddParameter("@miny", min.Y);
            cmd.AddParameter("@maxy", max.Y);
            cmd.AddParameter("@minz", min.Z);
            cmd.AddParameter("@maxz", max.Z);
            cmd.AddParameter("@lim", limit);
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
            cmd.CommandText = "SELECT 1 WHERE EXISTS (SELECT 1 FROM block_edit WHERE planet = @p) " +
                              "OR EXISTS (SELECT 1 FROM structure_overlay WHERE planet = @p);";
            cmd.AddParameter("@p", planet);
            return cmd.ExecuteScalar() is not null;
        }
    }

    /// <summary>The plain statement; the SQLite repository overrides it with a prepared command (#1506).</summary>
    public virtual IReadOnlyList<BlockEdit> LoadChunkEdits(string planet, ChunkCoord chunk)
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
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, tint, glow, shape FROM block_edit WHERE planet = @p " +
                              "AND x BETWEEN @minx AND @maxx AND y BETWEEN @miny AND @maxy AND z BETWEEN @minz AND @maxz;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@minx", origin.X);
            cmd.AddParameter("@maxx", maxX);
            cmd.AddParameter("@miny", origin.Y);
            cmd.AddParameter("@maxy", maxY);
            cmd.AddParameter("@minz", origin.Z);
            cmd.AddParameter("@maxz", maxZ);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var pos = new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
                result.Add(new BlockEdit(pos, (ushort)reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6)));
            }
        }

        return result;
    }

    // --- In-space voxel structure edits (own-ship hull deltas, item 20) ---

    public void SetStructureBlock(string structureId, Vector3i position, ushort block, int shape = 0, int tint = 0, int glow = 0)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            // #4344: the dye and glow columns (default 0 — every row written before them is undyed).
            cmd.CommandText = "INSERT INTO structure_edit (structure, x, y, z, block, shape, tint, glow) VALUES (@s, @x, @y, @z, @b, @sh, @t, @g) " +
                              "ON CONFLICT(structure, x, y, z) DO UPDATE SET block = excluded.block, shape = excluded.shape, " +
                              "tint = excluded.tint, glow = excluded.glow;";
            cmd.AddParameter("@s", structureId);
            cmd.AddParameter("@x", position.X);
            cmd.AddParameter("@y", position.Y);
            cmd.AddParameter("@z", position.Z);
            cmd.AddParameter("@b", (int)block);
            cmd.AddParameter("@sh", shape);
            cmd.AddParameter("@t", tint);
            cmd.AddParameter("@g", glow);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<BlockEdit> LoadStructureEdits(string structureId)
    {
        var result = new List<BlockEdit>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, block, shape, tint, glow FROM structure_edit WHERE structure = @s;";
            cmd.AddParameter("@s", structureId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var pos = new Vector3i(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
                result.Add(new BlockEdit(pos, (ushort)reader.GetInt32(3), reader.GetInt32(5), reader.GetInt32(6), reader.GetInt32(4)));
            }
        }

        return result;
    }

    public void DeleteStructureEdits(string structureId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM structure_edit WHERE structure = @s;";
            cmd.AddParameter("@s", structureId);
            cmd.ExecuteNonQuery();
        }
    }
}
