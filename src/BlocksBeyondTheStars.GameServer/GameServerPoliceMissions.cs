// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Police missions (#4482, Justus: "missions in which you have to catch a certain kind of criminal, i.e. robbers"). The
/// mission board of a settlement with a police station (a <see cref="CityPosts.PoliceOfficer"/> marker, #4480) offers one
/// "Wanted: &lt;nickname&gt;" — a named robber or robber with a rifle, the police officer as the giver. The offer is coined
/// deterministically per board and running number like every board job (<see cref="PoliceMissionIds"/>), and stored the
/// moment it is taken (it is a bounty for <see cref="IsBountyMissionId"/>: credits from its item reward, the definition
/// persisted). One police mission per player at a time.
/// <para>While the mission is held and not yet done, its robber is placed for the holder at his hideout — a spot just outside
/// the settlement, the same for every try (<see cref="TryWantedHideout"/>), never with a player on it — and the hideout is
/// on the holder's planet map. He keeps to it like a camp guard and fights whoever comes near. He belongs to the holder:
/// he leaves when the holder leaves the world or the mission ends, and comes back when they return. Only an arrest with
/// the shock cuffs counts (<c>GameServerShockCuffs.cs</c>) — whoever cuffs him, the holder's objective completes. Beaten in
/// a fight he runs off (no loot: he carries nothing) and is back at his hideout after <see cref="ArrestRules.ReturnSeconds"/>.
/// The holder reports back at a settlement board, as for every board job, or at any police officer (#4742).</para>
/// </summary>
public sealed partial class GameServer
{
    private const string PoliceMarkerPrefix = "police:";
    private const int PoliceMarkerIcon = 3;  // danger
    private const int PoliceMarkerColor = 4; // blue — the police's colour

    /// <summary>Whether a settlement has a police station (its officer's marker).</summary>
    private static bool HasPoliceStation(SettlementInstance s)
    {
        foreach (var (type, _) in s.Markers)
        {
            if (type == CityPosts.PoliceOfficer)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Puts this board's police mission on offer (only with a police station, only while bandits exist, the player
    /// holds no other one and the robber has a spot to hide, #4734) and keeps the police missions the player holds from this
    /// board on it, so they are turned in here.</summary>
    private void EnsurePoliceMission(PlayerState player, string boardKey, SettlementInstance s, HashSet<string> currentBoardIds)
    {
        int nextSlot = 0;
        bool holdsOne = false;
        foreach (var m in player.Missions)
        {
            if (!PoliceMissionIds.TryParse(m.MissionId, out var parsed))
            {
                continue;
            }

            bool open = m.Status != MissionStatus.TurnedIn;
            holdsOne |= open;
            if (parsed.Place != boardKey)
            {
                continue;
            }

            nextSlot = System.Math.Max(nextSlot, parsed.Slot + 1);
            if (open)
            {
                OfferPoliceMission(m.MissionId, boardKey, parsed, s, currentBoardIds);
            }
        }

        if (holdsOne || !BanditsActive || !HasPoliceStation(s))
        {
            return;
        }

        _ = TryOfferPoliceSlot(boardKey, s, nextSlot, currentBoardIds);
    }

    /// <summary>Coins the police job number <paramref name="slot"/> of this board and puts it on offer; null (nothing offered) when its
    /// robber has no spot to hide.</summary>
    private string? TryOfferPoliceSlot(string boardKey, SettlementInstance s, int slot, HashSet<string> currentBoardIds)
    {
        var rng = BoardRng(boardKey, "police", slot, legacy: false);
        int nickname = rng.Next(1, ArrestRules.NicknameCount + 1);
        bool gunner = rng.NextDouble() < 0.4;
        string id = PoliceMissionIds.Build(boardKey, slot, nickname, gunner);
        if (!TryWantedHideout(s, id, out _))
        {
            return null; // #4734: no spot around the city — the robber could never appear, and the job would block every other one
        }

        OfferPoliceMission(id, boardKey, new PoliceMissionIds.Parsed(boardKey, slot, nickname, gunner), s, currentBoardIds);
        return id;
    }

    private void OfferPoliceMission(string id, string boardKey, PoliceMissionIds.Parsed parsed, SettlementInstance s, HashSet<string> currentBoardIds)
    {
        if (!_missionDefs.ContainsKey(id))
        {
            _missionDefs[id] = BuildPoliceMission(id, boardKey, parsed, PoliceGiverName(s));
        }

        s.MissionIds.Add(id);
        currentBoardIds.Add(id);
    }

    /// <summary>A job of another world is known here only from its id (the definitions are not saved): coined again from it, with
    /// the very same reward, so that it can be turned in at any station (#4742).</summary>
    private void EnsurePoliceMissionDef(string id, SettlementInstance here)
    {
        if (_missionDefs.ContainsKey(id) || !PoliceMissionIds.TryParse(id, out var parsed))
        {
            return;
        }

        var home = _settlements.Find(s => !s.Ruined && SettlementPlaceKey(s) == parsed.Place) ?? here;
        _missionDefs[id] = BuildPoliceMission(id, parsed.Place, parsed, PoliceGiverName(home));
    }

    /// <summary>Coins a police mission: catch the wanted robber (the cuffs objective), a few titanium plates — a gold bar on
    /// top for the robber with a rifle — and the credits a bounty pays for them.</summary>
    private MissionDefinition BuildPoliceMission(string id, string boardKey, PoliceMissionIds.Parsed parsed, string giverName)
    {
        var rng = BoardRng(boardKey, "police_reward", parsed.Slot, legacy: false);
        var def = new MissionDefinition
        {
            Id = id,
            Source = MissionSource.System,
            NameKey = "mission.police.title",
            DescriptionKey = parsed.Gunner ? "mission.police.desc_gunner" : "mission.police.desc",
            GiverName = giverName,
            Objectives = { new MissionObjective { Type = MissionObjectiveType.Defeat, Target = ArrestRules.WantedTarget, Required = 1 } },
            Rewards = { new ItemAmount("titanium_plate", 2 + rng.Next(0, 2)) },
            Active = true,
        };
        if (parsed.Gunner)
        {
            def.Rewards.Add(new ItemAmount("gold_ingot", 1));
        }

        return def;
    }

    /// <summary>The police officer of the settlement by name — else (no officer standing there yet) the board's
    /// quartermaster, so the posting always names somebody.</summary>
    private string PoliceGiverName(SettlementInstance s)
    {
        foreach (var n in _npcs)
        {
            if (n.Job == CityPosts.PoliceOfficer && n.Settlement == s.Name && !string.IsNullOrEmpty(n.Name))
            {
                return n.Name;
            }
        }

        return SettlementGiverName(s);
    }

    /// <summary>The wanted poster in the player's language: "Wanted: Sneaky Sid" and the job, the nickname and the giver
    /// filled in. Null for every other mission.</summary>
    private MissionTextResult? PoliceMissionText(MissionDefinition def, string locale)
    {
        if (!PoliceMissionIds.TryParse(def.Id, out var parsed))
        {
            return null;
        }

        string nickname = Localize(locale, ArrestRules.NicknameKey(parsed.Nickname));
        return new MissionTextResult
        {
            Title = Localize(locale, def.NameKey).Replace("{name}", nickname),
            Description = Localize(locale, def.DescriptionKey).Replace("{name}", nickname).Replace("{giver}", def.GiverName),
        };
    }

    /// <summary>Why this player may not take <paramref name="missionId"/> now, or null: one police mission at a time.</summary>
    private static string? PoliceMissionRefusal(PlayerState player, string missionId)
    {
        if (!PoliceMissionIds.IsPoliceMission(missionId))
        {
            return null;
        }

        foreach (var m in player.Missions)
        {
            if (m.Status != MissionStatus.TurnedIn && m.MissionId != missionId && PoliceMissionIds.IsPoliceMission(m.MissionId))
            {
                return "@srv.police.one_at_a_time";
            }
        }

        return null;
    }

    /// <summary>Accept-time: the robber is placed on the next bandit tick and his hideout goes on the map.</summary>
    private void OnPoliceMissionAccepted(PlayerSession session, MissionDefinition def)
    {
        if (!PoliceMissionIds.IsPoliceMission(def.Id))
        {
            return;
        }

        session.Bandit.WantedReturnAt = 0;
        SendMarkers(session);
    }

    /// <summary>The police mission this player is still after (held, active, its robber not caught yet), or null.</summary>
    private static MissionProgress? OpenPoliceMission(PlayerState player)
    {
        foreach (var m in player.Missions)
        {
            if (m.Status == MissionStatus.Active && PoliceMissionIds.IsPoliceMission(m.MissionId)
                && (m.ObjectiveProgress.Count == 0 || m.ObjectiveProgress[0] < 1))
            {
                return m;
            }
        }

        return null;
    }

    /// <summary>The settlement of a police mission's board on the active world (null when it stands elsewhere or lies in ruins).</summary>
    private SettlementInstance? PoliceSettlement(string placeKey)
    {
        foreach (var s in _settlements)
        {
            if (!s.Ruined && !string.IsNullOrEmpty(s.Name) && SettlementPlaceKey(s) == placeKey)
            {
                return s;
            }
        }

        return null;
    }

    /// <summary>The wanted robber's hideout: <see cref="ArrestRules.HideoutMargin"/> outside the settlement's footprint, on a
    /// bearing seeded by the mission id, the first of eight bearings whose column a robber may stand on (the lone robbers'
    /// rule: no walled yard, no base room, no water, no wall top). The same spot every time, so the map marker and the
    /// robber agree.</summary>
    private bool TryWantedHideout(SettlementInstance s, string missionId, out Vector3f hideout)
    {
        int circ = _world.Circumference;
        double cx = (s.Min.X + s.Max.X) * 0.5, cz = (s.Min.Z + s.Max.Z) * 0.5;
        double dist = (0.5 * System.Math.Max(s.Max.X - s.Min.X, s.Max.Z - s.Min.Z)) + ArrestRules.HideoutMargin;
        double start = StableHashing.Unit("police_hideout:" + missionId) * System.Math.PI * 2.0;
        for (int k = 0; k < ScoutSpawnBearings; k++)
        {
            double a = start + (k * (System.Math.PI * 2.0 / ScoutSpawnBearings));
            int x = (int)System.Math.Floor(WorldConstants.WrapX(cx + (System.Math.Cos(a) * dist), circ));
            int z = (int)System.Math.Floor(WorldConstants.WrapZ(cz + (System.Math.Sin(a) * dist), circ));
            int y = GroundFeetYAt(x, z, GroundProbeRefY(x, z));
            if (!BanditColumnRejected(x, y, z))
            {
                hideout = new Vector3f(x + 0.5f, y, z + 0.5f);
                return true;
            }
        }

        hideout = default;
        return false;
    }

    /// <summary>The bandit tick's police pass: a wanted robber whose holder left this world or whose mission ended goes;
    /// a missing one is placed for every holder on this surface whose return time has come.</summary>
    private void TickWantedRobbers(List<PlayerSession> targets)
    {
        for (int i = _bandits.Count - 1; i >= 0; i--)
        {
            var b = _bandits[i];
            if (b.WantedMissionId.Length == 0)
            {
                continue;
            }

            var holder = FindSessionByPlayerId(b.WantedHolderId);
            if (holder is null || holder.CurrentLocationId != _world.LocationId || OpenPoliceMission(holder.State)?.MissionId != b.WantedMissionId)
            {
                _bandits.RemoveAt(i); // quietly: the next list no longer carries him
                _enemyWander.Remove(b.Id);
                BroadcastPlanetEnemies();
            }
        }

        foreach (var session in targets)
        {
            TryPlaceWantedRobber(session, targets);
        }
    }

    /// <summary>Places the holder's wanted robber at his hideout when he is missing and his time has come.</summary>
    private void TryPlaceWantedRobber(PlayerSession session, List<PlayerSession> targets)
    {
        if (_uptime < session.Bandit.WantedReturnAt || OpenPoliceMission(session.State) is not { } open
            || !PoliceMissionIds.TryParse(open.MissionId, out var parsed))
        {
            return;
        }

        foreach (var b in _bandits)
        {
            if (b.WantedMissionId == open.MissionId)
            {
                return;
            }
        }

        session.Bandit.WantedReturnAt = _uptime + ArrestRules.RetrySeconds; // a failed try waits a moment
        if (PoliceSettlement(parsed.Place) is not { } s || !TryWantedHideout(s, open.MissionId, out var hideout))
        {
            return;
        }

        foreach (var t in targets)
        {
            if (WrapDistSq(t.State.Position, hideout) < ArrestRules.SpawnClearance * ArrestRules.SpawnClearance)
            {
                return; // never on top of a player
            }
        }

        var robber = NewBandit(parsed.Gunner, EnemyTiers.Normal, hideout);
        robber.Name = Localize("en", ArrestRules.NicknameKey(parsed.Nickname)); // the face seed; players read his nickname in their language
        robber.Hostile = BanditsActive;
        robber.CalmForMission = !BanditsActive; // #4668: a world without robbers — he only waits there to be caught
        robber.BanditPhase = BanditPhase.None;
        robber.PatrolInitialized = true;
        robber.PatrolCenter = hideout;
        robber.Loot.Clear(); // nothing to win in a fight — the reward is the mission's
        robber.WantedMissionId = open.MissionId;
        robber.WantedHolderId = session.State.PlayerId;
        _bandits.Add(robber);
        BroadcastPlanetEnemies();
    }

    /// <summary>The wanted robber was arrested: his holder's objective completes (whoever cuffed him) and the marker goes.
    /// Clears his mission id. True when the holder is the arrester and has been told already.</summary>
    private bool OnWantedRobberArrested(CombatEntity robber, PlayerSession arrester)
    {
        string missionId = robber.WantedMissionId;
        robber.WantedMissionId = string.Empty;
        var holder = FindSessionByPlayerId(robber.WantedHolderId);
        var pr = holder?.State.Missions.Find(m => m.MissionId == missionId && m.Status == MissionStatus.Active);
        if (holder is null || pr is null || !PoliceMissionIds.TryParse(missionId, out var parsed))
        {
            return false;
        }

        CompleteDefeatObjectives(pr, ArrestRules.WantedTarget);
        _repo.SavePlayer(holder.State);
        SendMissionList(holder);
        SendMarkers(holder);
        Send(holder, new ServerMessage { Text = "@srv.police.caught:" + Localize(holder.Locale, ArrestRules.NicknameKey(parsed.Nickname)) });
        return ReferenceEquals(holder, arrester);
    }

    /// <summary>A wanted robber left the world some other way than in cuffs (beaten in a fight, a sentry, fire): he ran off
    /// and is back at his hideout after <see cref="ArrestRules.ReturnSeconds"/>.</summary>
    private void OnWantedRobberGone(CombatEntity robber)
    {
        if (robber.WantedMissionId.Length == 0 || FindSessionByPlayerId(robber.WantedHolderId) is not { } holder
            || !PoliceMissionIds.TryParse(robber.WantedMissionId, out var parsed))
        {
            return;
        }

        holder.Bandit.WantedReturnAt = _uptime + ArrestRules.ReturnSeconds;
        Send(holder, new ServerMessage { Text = "@srv.police.escaped:" + Localize(holder.Locale, ArrestRules.NicknameKey(parsed.Nickname)) });
    }

    /// <summary>A player beat <paramref name="target"/> in a fight (already taken off the list): when he is the wanted robber
    /// of a police mission he only runs off and comes back — no win, no achievement, no defeat event, no bounty step (else
    /// every return could be farmed) — and this returns true; false for everybody else.</summary>
    private bool WantedRobberRanOff(PlayerSession session, CombatEntity target)
    {
        if (target.WantedMissionId.Length == 0)
        {
            return false;
        }

        BroadcastToWorld(new PlanetEnemyDefeated { Id = target.Id });
        OnBanditKilled(target, session); // → OnWantedRobberGone: "… ran off!" and the return clock
        BroadcastPlanetEnemies();
        return true;
    }

    /// <summary>The marker of the viewer's police mission: the wanted robber's hideout, labelled with his nickname.</summary>
    private void AddPoliceMarkers(PlayerSession viewer, string loc, List<NetMarker> into)
    {
        if (loc != _world.LocationId || OpenPoliceMission(viewer.State) is not { } open
            || !PoliceMissionIds.TryParse(open.MissionId, out var parsed)
            || PoliceSettlement(parsed.Place) is not { } s || !TryWantedHideout(s, open.MissionId, out var hideout))
        {
            return;
        }

        string label = Localize(viewer.Locale, ArrestRules.NicknameKey(parsed.Nickname));
        into.Add(new NetMarker
        {
            Id = PoliceMarkerPrefix + open.MissionId,
            OwnerId = viewer.State.PlayerId,
            X = hideout.X,
            Y = hideout.Y,
            Z = hideout.Z,
            Label = label.Length > 24 ? label.Substring(0, 24) : label,
            Icon = PoliceMarkerIcon,
            Color = PoliceMarkerColor,
        });
    }

    // ---------------- Test hooks ----------------

    /// <summary>Test seam (#4482): takes every police station of the active world's settlements away and, with
    /// <paramref name="present"/>, gives every settlement with a mission board one (the officer's marker at the board), as the
    /// generator of #4480 stamps one in some cities. Returns how many settlements have one afterwards.</summary>
    internal int SetPoliceStationsForTest(bool present)
    {
        int count = 0;
        foreach (var s in _settlements)
        {
            s.Markers.RemoveAll(m => m.Type == CityPosts.PoliceOfficer);
            if (!present)
            {
                continue;
            }

            var board = s.Markers.FindIndex(m => m.Type == "mission_board");
            if (board >= 0)
            {
                s.Markers.Add((CityPosts.PoliceOfficer, s.Markers[board].Pos));
                count++;
            }
        }

        return count;
    }

    /// <summary>Test seam (#4482): the wanted robber placed for this player, or null.</summary>
    public CombatEntity? WantedRobberForTest(string playerId)
        => _bandits.Find(b => b.WantedHolderId == playerId && b.WantedMissionId.Length > 0);

    /// <summary>Test seam (#4482): the hideout of a police mission on the active world, or null.</summary>
    internal Vector3f? PoliceHideoutForTest(string missionId)
        => PoliceMissionIds.TryParse(missionId, out var parsed) && PoliceSettlement(parsed.Place) is { } s
           && TryWantedHideout(s, missionId, out var hideout) ? hideout : null;

    /// <summary>Test seam (#4482): the wanted poster's title and text in the player's language, or null.</summary>
    internal MissionTextResult? PoliceMissionTextForTest(string playerId, string missionId)
        => FindSessionByPlayerId(playerId) is { } session && GetMissionDef(missionId) is { } def ? PoliceMissionText(def, session.Locale) : null;
}
