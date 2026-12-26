// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="HostileStandDownSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019).
/// Implemented in <c>GameServerHostileStandDown.cs</c>.</summary>
internal interface IHostileStandDownHost : IServerHost
{
    /// <summary>Whether hostile machines may exist under the world's rules right now.</summary>
    bool MachinesOn { get; }

    /// <summary>Whether robbers may exist under the world's rules right now.</summary>
    bool BanditsOn { get; }

    /// <summary>The bandit camps of the active world.</summary>
    IReadOnlyList<BanditCampInstance> BanditCamps { get; }

    /// <summary>Drops what the server remembers about a machine that is taken away.</summary>
    void ForgetMachine(string id);

    /// <summary>The guard of a landed hunter shuttle's camp was taken away — that is no defeat.</summary>
    void ForgetHunterGuard();

    /// <summary>Whether a mission that a player here still holds needs this robber: the wanted robber of a police mission,
    /// a guard of a camp somebody was asked to clear.</summary>
    bool MissionNeeds(CombatEntity robber);

    /// <summary>Whether a player here holds an open mission to clear this camp.</summary>
    bool MissionNeedsCamp(BanditCampInstance camp);

    /// <summary>Closes the hold-up of a robber who is taken away: the player's dialog shuts and nothing is lost.</summary>
    void CallOffHoldUp(CombatEntity robber);

    /// <summary>Puts the guards of a camp at their places (they join <see cref="LoadedWorld.Bandits"/>).</summary>
    void SpawnCampGuards(BanditCampInstance camp);

    /// <summary>Runs the police missions' own bookkeeping (a missing wanted robber is placed, one nobody looks for goes).</summary>
    void TickWantedRobbers();

    /// <summary>Whether the robber's daze ended in this tick (his picture changes then).</summary>
    bool DazeEnded(CombatEntity robber);

    void BroadcastPlanetEnemies();
}

/// <summary>
/// What happens to the machines and robbers of a world when its rules stop allowing them (#4668) — the world is switched to
/// Sandbox, or an admin turns them off. The spawners just stopped then, and whoever was there stood on for ever, beside the
/// player, and looked like an attacker.
/// <list type="bullet">
/// <item><b>Machines</b> that roam go. A guard with a post (<see cref="CombatEntity.Post"/>: the core, the archives, the
/// Guardian stations) is left to the system that keeps the post — it takes the guard away without booking a defeat. An awake
/// guardian giant walks home and lies down by its own rules.</item>
/// <item><b>Robbers</b> go too, and a running hold-up is called off. Only a robber a mission still needs stays: the wanted
/// robber of a police mission and the guards of a camp somebody was asked to clear. They stand calm
/// (<see cref="CombatEntity.CalmForMission"/>), so the mission can still be finished.</item>
/// <item><b>Switched on again</b>, a world starts like a fresh one: the machines arrive at the quick start's pace, and every
/// camp that was not cleared has its guards back.</item>
/// </list>
/// <para>Per loaded world and read from the world's own tick, so every world of the server follows, one nobody is in as soon as
/// somebody returns. Runtime state only. Built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</para>
/// </summary>
internal sealed class HostileStandDownSystem
{
    private const double CalmBeatSeconds = 1.0;

    private readonly IHostileStandDownHost _host;
    private readonly IGameLogger _log;
    private readonly ConditionalWeakTable<LoadedWorld, Seen> _seen = new();

    /// <summary>The rules a world was last ticked under; null before its first tick.</summary>
    private sealed class Seen
    {
        public bool? Machines;
        public bool? Bandits;
        public double CalmBeat;
    }

    internal HostileStandDownSystem(IHostileStandDownHost host, IGameLogger log)
    {
        _host = host;
        _log = log;
    }

    /// <summary>The active world's machines: true when they may act in this tick. The first tick without them takes the
    /// roaming ones out of the world.</summary>
    internal bool MachinesMayAct()
    {
        var world = _host.Worlds.Active;
        var seen = _seen.GetValue(world, _ => new Seen());
        bool on = _host.MachinesOn;
        if (seen.Machines == true && !on)
        {
            RemoveRoamingMachines(world);
        }

        seen.Machines = on;
        return on;
    }

    /// <summary>The active world's robbers: true when they may act in this tick. The first tick without them sends them away,
    /// the first tick with them again puts the camps' guards back.</summary>
    internal bool BanditsMayAct(double dt)
    {
        var world = _host.Worlds.Active;
        var seen = _seen.GetValue(world, _ => new Seen());
        bool on = _host.BanditsOn;
        if (seen.Bandits == true && !on)
        {
            SendRobbersAway(world);
        }
        else if (seen.Bandits == false && on)
        {
            WakeRobbers(world);
        }

        seen.Bandits = on;
        if (!on)
        {
            TickCalm(world, seen, dt);
        }

        return on;
    }

    private void RemoveRoamingMachines(LoadedWorld world)
    {
        int gone = 0;
        for (int i = world.PlanetEnemies.Count - 1; i >= 0; i--)
        {
            var e = world.PlanetEnemies[i];
            if (e.Post is not null || e.Kind == CombatEntityKind.GuardianGiant)
            {
                continue; // the keeper of the post, or the giant's own fight, sees the rules too
            }

            world.PlanetEnemies.RemoveAt(i);
            _host.ForgetMachine(e.Id);
            gone++;
        }

        _host.ForgetHunterGuard();
        world.EnemySpawnTimer = 0; // switched on again, the machines arrive as on a fresh world
        world.EnemyCapSeen = false;
        world.EnemyQuickSpawns = 0;
        if (gone > 0)
        {
            _host.BroadcastPlanetEnemies();
            _log.Info($"The rules of '{world.LocationId}' allow no machines any more: {gone} taken away.");
        }
    }

    private void SendRobbersAway(LoadedWorld world)
    {
        if (world.Bandits.Count == 0)
        {
            return;
        }

        for (int i = world.Bandits.Count - 1; i >= 0; i--)
        {
            var robber = world.Bandits[i];
            _host.CallOffHoldUp(robber);
            if (_host.MissionNeeds(robber))
            {
                Calm(robber);
            }
            else
            {
                world.Bandits.RemoveAt(i);
                _host.ForgetMachine(robber.Id);
            }
        }

        _host.BroadcastPlanetEnemies();
        _log.Info($"The rules of '{world.LocationId}' allow no robbers any more: {world.Bandits.Count} stay for a mission.");
    }

    private void WakeRobbers(LoadedWorld world)
    {
        foreach (var robber in world.Bandits)
        {
            if (robber.CalmForMission)
            {
                robber.CalmForMission = false;
                robber.Hostile = true; // a camp guard and a wanted robber fight on sight
                robber.BanditPhase = BanditPhase.None;
            }
        }

        foreach (var camp in _host.BanditCamps)
        {
            if (!camp.Cleared && !HasGuards(world, camp))
            {
                _host.SpawnCampGuards(camp);
            }
        }

        if (world.Bandits.Count > 0)
        {
            _host.BroadcastPlanetEnemies();
        }
    }

    /// <summary>A world without robbers: only the ones a mission needs are looked after, once a second.</summary>
    private void TickCalm(LoadedWorld world, Seen seen, double dt)
    {
        foreach (var robber in world.Bandits)
        {
            if (_host.DazeEnded(robber))
            {
                _host.BroadcastPlanetEnemies(); // the cuffs knocked him down and nobody came: he gets up again
            }
        }

        if ((seen.CalmBeat += dt) < CalmBeatSeconds)
        {
            return;
        }

        seen.CalmBeat = 0;
        _host.TickWantedRobbers();
        bool changed = false;
        foreach (var camp in _host.BanditCamps)
        {
            if (!camp.Cleared && _host.MissionNeedsCamp(camp) && !HasGuards(world, camp))
            {
                _host.SpawnCampGuards(camp);
                CalmGuardsOf(world, camp);
                changed = true;
            }
        }

        for (int i = world.Bandits.Count - 1; i >= 0; i--)
        {
            var robber = world.Bandits[i];
            if (robber.CalmForMission && !_host.MissionNeeds(robber))
            {
                world.Bandits.RemoveAt(i);
                _host.ForgetMachine(robber.Id);
                changed = true;
            }
        }

        if (changed)
        {
            _host.BroadcastPlanetEnemies();
        }
    }

    private static bool HasGuards(LoadedWorld world, BanditCampInstance camp)
        => world.Bandits.Exists(b => b.CampKey == camp.Key);

    private static void CalmGuardsOf(LoadedWorld world, BanditCampInstance camp)
    {
        foreach (var guard in world.Bandits)
        {
            if (guard.CampKey == camp.Key)
            {
                Calm(guard);
            }
        }
    }

    private static void Calm(CombatEntity robber)
    {
        robber.CalmForMission = true;
        robber.Hostile = false;
        robber.BanditPhase = BanditPhase.None;
        robber.BanditTargetId = string.Empty;
    }
}
