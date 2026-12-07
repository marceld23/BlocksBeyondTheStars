// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Missions;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>Server-wide records: alliances, crews, story state, named blobs, location status and missions.</summary>
public abstract partial class SqlWorldRepository
{
    // --- Alliances (player-to-player, server-wide) ---

    public void SaveAlliance(StoredAlliance alliance)
    {
        var (a, b) = StoredAlliance.NormalizePair(alliance.PlayerA, alliance.PlayerB);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO alliance (a, b, formed) VALUES (@a, @b, @f) " +
                              "ON CONFLICT(a, b) DO UPDATE SET formed = excluded.formed;";
            cmd.AddParameter("@a", a);
            cmd.AddParameter("@b", b);
            cmd.AddParameter("@f", alliance.FormedUtc);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredAlliance> ListAlliances()
    {
        var result = new List<StoredAlliance>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT a, b, formed FROM alliance;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredAlliance
                {
                    PlayerA = reader.GetString(0),
                    PlayerB = reader.GetString(1),
                    FormedUtc = reader.GetString(2),
                });
            }
        }

        return result;
    }

    public void DeleteAlliance(string playerA, string playerB)
    {
        var (a, b) = StoredAlliance.NormalizePair(playerA, playerB);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM alliance WHERE a = @a AND b = @b;";
            cmd.AddParameter("@a", a);
            cmd.AddParameter("@b", b);
            cmd.ExecuteNonQuery();
        }
    }

    // --- Crews (#1216, server-wide like the alliance graph) ---

    public void SaveCrew(StoredCrew crew)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO crew (id, name, owner, created) VALUES (@i, @n, @o, @c) " +
                              "ON CONFLICT(id) DO UPDATE SET name = excluded.name, owner = excluded.owner;";
            cmd.AddParameter("@i", crew.CrewId);
            cmd.AddParameter("@n", crew.Name);
            cmd.AddParameter("@o", crew.OwnerId);
            cmd.AddParameter("@c", crew.CreatedUtc);
            cmd.ExecuteNonQuery();
        }
    }

    public void DeleteCrew(string crewId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM crew WHERE id = @i; DELETE FROM crew_member WHERE crew_id = @i;";
            cmd.AddParameter("@i", crewId);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredCrew> ListCrews()
    {
        var result = new List<StoredCrew>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, name, owner, created FROM crew;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredCrew
                {
                    CrewId = reader.GetString(0),
                    Name = reader.GetString(1),
                    OwnerId = reader.GetString(2),
                    CreatedUtc = reader.GetString(3),
                });
            }
        }

        return result;
    }

    public void SaveCrewMember(StoredCrewMember member)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO crew_member (crew_id, player_id, joined) VALUES (@c, @p, @j) " +
                              "ON CONFLICT(crew_id, player_id) DO UPDATE SET joined = excluded.joined;";
            cmd.AddParameter("@c", member.CrewId);
            cmd.AddParameter("@p", member.PlayerId);
            cmd.AddParameter("@j", member.JoinedUtc);
            cmd.ExecuteNonQuery();
        }
    }

    public void DeleteCrewMember(string crewId, string playerId)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM crew_member WHERE crew_id = @c AND player_id = @p;";
            cmd.AddParameter("@c", crewId);
            cmd.AddParameter("@p", playerId);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredCrewMember> ListCrewMembers()
    {
        var result = new List<StoredCrewMember>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT crew_id, player_id, joined FROM crew_member;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new StoredCrewMember
                {
                    CrewId = reader.GetString(0),
                    PlayerId = reader.GetString(1),
                    JoinedUtc = reader.GetString(2),
                });
            }
        }

        return result;
    }

    // --- Story state (per active story pack, server-wide) ---

    public void SaveStoryState(StoredStoryState state)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO story_state (story_id, json) VALUES (@id, @json) " +
                              "ON CONFLICT(story_id) DO UPDATE SET json = excluded.json;";
            cmd.AddParameter("@id", state.StoryId);
            cmd.AddParameter("@json", JsonSerializer.Serialize(state, JsonOptions));
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<StoredStoryState> ListStoryStates()
    {
        var result = new List<StoredStoryState>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM story_state;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (JsonSerializer.Deserialize<StoredStoryState>(reader.GetString(0), JsonOptions) is { } s)
                {
                    result.Add(s);
                }
            }
        }

        return result;
    }

    // --- Named blobs (#2201: the bio lab's register, research books, bred plants) ---

    public void SaveNamedBlob(string key, string json)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO named_blob (key, json) VALUES (@key, @json) " +
                              "ON CONFLICT(key) DO UPDATE SET json = excluded.json;";
            cmd.AddParameter("@key", key);
            cmd.AddParameter("@json", json);
            cmd.ExecuteNonQuery();
        }
    }

    public string? LoadNamedBlob(string key)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM named_blob WHERE key = @key;";
            cmd.AddParameter("@key", key);
            return cmd.ExecuteScalar() as string;
        }
    }

    // --- Location status ---

    public void SetLocationStatus(string locationId, string status)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO location_status (id, status) VALUES (@id, @s) " +
                              "ON CONFLICT(id) DO UPDATE SET status = excluded.status;";
            cmd.AddParameter("@id", locationId);
            cmd.AddParameter("@s", status);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyDictionary<string, string> LoadLocationStatuses()
    {
        var map = new Dictionary<string, string>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT id, status FROM location_status;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                map[reader.GetString(0)] = reader.GetString(1);
            }
        }

        return map;
    }

    // --- Missions (player/admin-created) ---

    public void SaveMission(MissionDefinition mission)
    {
        var json = JsonSerializer.Serialize(mission, JsonOptions);
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "INSERT INTO mission (id, json) VALUES (@id, @json) " +
                              "ON CONFLICT(id) DO UPDATE SET json = excluded.json;";
            cmd.AddParameter("@id", mission.Id);
            cmd.AddParameter("@json", json);
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<MissionDefinition> ListMissions()
    {
        var result = new List<MissionDefinition>();
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "SELECT json FROM mission;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var m = JsonSerializer.Deserialize<MissionDefinition>(reader.GetString(0), JsonOptions);
                if (m is not null)
                {
                    result.Add(m);
                }
            }
        }

        return result;
    }

    public void DeleteMission(string id)
    {
        lock (_gate)
        {
            using var cmd = Connection.CreateCommand();
            cmd.CommandText = "DELETE FROM mission WHERE id = @id;";
            cmd.AddParameter("@id", id);
            cmd.ExecuteNonQuery();
        }
    }
}
