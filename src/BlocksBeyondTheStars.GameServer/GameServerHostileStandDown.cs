// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Missions;

namespace BlocksBeyondTheStars.GameServer;

public sealed partial class CombatEntity
{
    /// <summary>#4668: a robber who stands calm in a world without robbers because a held mission still needs him.</summary>
    public bool CalmForMission { get; set; }
}

/// <summary>The server's side of <see cref="HostileStandDownSystem"/> (#4668): its host. No state here (ADR 0019).</summary>
public sealed partial class GameServer : IHostileStandDownHost
{
    bool IHostileStandDownHost.MachinesOn => PlanetEnemiesActive;

    bool IHostileStandDownHost.BanditsOn => BanditsActive;

    IReadOnlyList<BanditCampInstance> IHostileStandDownHost.BanditCamps => _banditCamps;

    void IHostileStandDownHost.ForgetMachine(string id) => ForgetMachine(id);

    void IHostileStandDownHost.ForgetHunterGuard()
    {
        if (_hunterSiteRuntime.TryGetValue(_world.LocationId, out var rt))
        {
            rt.GuardId = string.Empty; // else a player standing there would have beaten it
        }
    }

    bool IHostileStandDownHost.MissionNeeds(CombatEntity robber)
    {
        if (robber.WantedMissionId.Length > 0)
        {
            return FindSessionByPlayerId(robber.WantedHolderId) is { } holder && holder.CurrentLocationId == _world.LocationId
                && OpenPoliceMission(holder.State)?.MissionId == robber.WantedMissionId;
        }

        return robber.CampKey.Length > 0
            && _banditCamps.Find(c => c.Key == robber.CampKey) is { Cleared: false } camp && CampClearingHeld(camp);
    }

    bool IHostileStandDownHost.MissionNeedsCamp(BanditCampInstance camp) => CampClearingHeld(camp);

    void IHostileStandDownHost.CallOffHoldUp(CombatEntity robber)
    {
        foreach (var s in JoinedInActiveWorld())
        {
            if (s.Bandit.BanditDemandId != 0 && !s.Bandit.BanditDemandFromShip && s.Bandit.BanditDemandBanditId == robber.Id)
            {
                SendBanditResult(s, "fled");
                ClearBanditDemand(s);
            }
        }
    }

    void IHostileStandDownHost.SpawnCampGuards(BanditCampInstance camp)
        => SpawnBanditCampGuards(camp, new System.Random(unchecked((int)WorldGeneration.WorldGenerator.StableHash("campguards:" + camp.Key))));

    void IHostileStandDownHost.TickWantedRobbers()
    {
        var onFoot = new List<PlayerSession>();
        foreach (var s in JoinedInActiveWorld())
        {
            if (!s.State.AboardShip && !InSpace(s.State.PlayerId) && !s.Spectating && !s.OtherSide)
            {
                onFoot.Add(s);
            }
        }

        TickWantedRobbers(onFoot);
    }

    bool IHostileStandDownHost.DazeEnded(CombatEntity robber) => StaggerJustEnded(robber);

    void IHostileStandDownHost.BroadcastPlanetEnemies() => BroadcastPlanetEnemies();

    /// <summary>Whether a player on this world holds an open mission that asks for this camp to be cleared: its bounty from a
    /// mission board, or a mission chain's "clear the camp" step taken here (any camp counts for that one).</summary>
    private bool CampClearingHeld(BanditCampInstance camp)
    {
        foreach (var s in JoinedInActiveWorld())
        {
            foreach (var pr in s.State.Missions)
            {
                if (pr.Status != MissionStatus.Active)
                {
                    continue;
                }

                bool held = string.IsNullOrEmpty(pr.ChainId)
                    ? TryCampBountyKey(pr.MissionId, out string key) && key == camp.Key
                    : HasCampObjective(pr) && ChainStepTakenOnThisWorld(pr);
                if (held)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
