// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>Players, ships, containers and player-built doors.</summary>
public abstract partial class SqlWorldRepository
{
    // --- Players ---

    public PlayerState? LoadPlayer(string playerId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM player WHERE id = @id;";
            cmd.AddParameter("@id", playerId);
            var json = cmd.ExecuteScalar() as string;
            if (json is null)
            {
                return null;
            }

            return StateMapper.PlayerFromJson(json, playerId, JsonOptions);
        }
    }

    public void SavePlayer(PlayerState player)
    {
        var json = JsonSerializer.Serialize(StateMapper.ToSnapshot(player), JsonOptions);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO player (id, json) VALUES (@id, @json) " +
                              "ON CONFLICT(id) DO UPDATE SET json = excluded.json;";
            cmd.AddParameter("@id", player.PlayerId);
            cmd.AddParameter("@json", json);
            cmd.ExecuteNonQuery();
            NoteRosterPlayer(player); // #4495: the sidecar lists the world's players
        }
    }

    public IReadOnlyList<string> ListPlayerIds()
    {
        var ids = new List<string>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id FROM player;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                ids.Add(reader.GetString(0));
            }
        }

        return ids;
    }

    // --- Ship ---

    public ShipState? LoadShip(string shipId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM ship WHERE id = @id;";
            cmd.AddParameter("@id", shipId);
            var json = cmd.ExecuteScalar() as string;
            if (json is null)
            {
                return null;
            }

            var snapshot = JsonSerializer.Deserialize<ShipSnapshot>(json, JsonOptions)!;
            return StateMapper.FromSnapshot(snapshot);
        }
    }

    public void SaveShip(string shipId, ShipState ship)
    {
        var json = JsonSerializer.Serialize(StateMapper.ToSnapshot(ship), JsonOptions);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO ship (id, json) VALUES (@id, @json) " +
                              "ON CONFLICT(id) DO UPDATE SET json = excluded.json;";
            cmd.AddParameter("@id", shipId);
            cmd.AddParameter("@json", json);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Containers ---

    public void SaveContainer(StoredContainer container)
    {
        var json = JsonSerializer.Serialize(container.Items, JsonOptions);
        var filter = container.Filter.Count == 0 ? string.Empty : JsonSerializer.Serialize(container.Filter, JsonOptions);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO container (id, planet, kind, x, y, z, json, filter, lifetime, owner, owner_name) " +
                              "VALUES (@id, @p, @k, @x, @y, @z, @json, @filter, @lifetime, @owner, @ownerName) " +
                              "ON CONFLICT(id) DO UPDATE SET planet=excluded.planet, kind=excluded.kind, " +
                              "x=excluded.x, y=excluded.y, z=excluded.z, json=excluded.json, filter=excluded.filter, " +
                              "lifetime=excluded.lifetime, owner=excluded.owner, owner_name=excluded.owner_name;";
            cmd.AddParameter("@id", container.Id);
            cmd.AddParameter("@p", container.Planet);
            cmd.AddParameter("@k", container.Kind);
            cmd.AddParameter("@x", container.Position.X);
            cmd.AddParameter("@y", container.Position.Y);
            cmd.AddParameter("@z", container.Position.Z);
            cmd.AddParameter("@json", json);
            cmd.AddParameter("@filter", filter);
            cmd.AddParameter("@lifetime", container.LifetimeLeft);
            cmd.AddParameter("@owner", container.Owner ?? string.Empty); // #3294
            cmd.AddParameter("@ownerName", container.OwnerName ?? string.Empty);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredContainer> ListContainers(string planet)
    {
        var result = new List<StoredContainer>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, kind, x, y, z, json, filter, lifetime, owner, owner_name FROM container WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var filterJson = reader.GetString(6);
                result.Add(new StoredContainer
                {
                    Id = reader.GetString(0),
                    Planet = planet,
                    Kind = reader.GetString(1),
                    Position = new Vector3i(reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4)),
                    Items = JsonSerializer.Deserialize<List<ItemStack>>(reader.GetString(5), JsonOptions) ?? new List<ItemStack>(),
                    Filter = filterJson.Length == 0
                        ? new List<string>()
                        : JsonSerializer.Deserialize<List<string>>(filterJson, JsonOptions) ?? new List<string>(),
                    LifetimeLeft = reader.GetDouble(7),
                    Owner = reader.GetString(8), // #3294
                    OwnerName = reader.GetString(9),
                });
            }
        }

        return result;
    }

    public void DeleteContainer(string id)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM container WHERE id = @id;";
            cmd.AddParameter("@id", id);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Doors (player-built) ---

    public void SaveDoor(StoredDoor door)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO door (planet, x, y, z, kind, axisx, owner, lock_id, locked) " +
                              "VALUES (@p, @x, @y, @z, @k, @a, @o, @li, @lo) " +
                              "ON CONFLICT(planet, x, y, z) DO UPDATE SET kind=excluded.kind, axisx=excluded.axisx, owner=excluded.owner, " +
                              "lock_id=excluded.lock_id, locked=excluded.locked;";
            cmd.AddParameter("@p", door.Planet);
            cmd.AddParameter("@x", door.X);
            cmd.AddParameter("@y", door.Y);
            cmd.AddParameter("@z", door.Z);
            cmd.AddParameter("@k", door.Kind);
            cmd.AddParameter("@a", door.AxisX ? 1 : 0);
            cmd.AddParameter("@o", door.Owner);
            cmd.AddParameter("@li", (long)door.LockId); // unsigned 32 bits: the column holds 64
            cmd.AddParameter("@lo", door.Locked ? 1 : 0);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredDoor> ListDoors(string planet)
    {
        var result = new List<StoredDoor>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT x, y, z, kind, axisx, owner, lock_id, locked FROM door WHERE planet = @p;";
            cmd.AddParameter("@p", planet);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredDoor
                {
                    Planet = planet,
                    X = reader.GetInt32(0),
                    Y = reader.GetInt32(1),
                    Z = reader.GetInt32(2),
                    Kind = reader.GetString(3),
                    AxisX = reader.GetInt32(4) != 0,
                    Owner = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                    LockId = (uint)reader.GetInt64(6),
                    Locked = reader.GetInt32(7) != 0,
                });
            }
        }

        return result;
    }

    public void DeleteDoor(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM door WHERE planet = @p AND x = @x AND y = @y AND z = @z;";
            cmd.AddParameter("@p", planet);
            cmd.AddParameter("@x", x);
            cmd.AddParameter("@y", y);
            cmd.AddParameter("@z", z);
            cmd.ExecuteNonQuery();
        }
    }
}
