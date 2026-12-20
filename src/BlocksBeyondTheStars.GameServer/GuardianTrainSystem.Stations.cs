// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The Guardian stations' guards (#4506): four robots and an Archive Guardian per station on their posts
/// (<see cref="CombatEntity.Post"/>), woken when a player comes near. They are ordinary posted machines — moved, shooting, hit
/// and looted by the machines' rules, outside the machine cap. A beaten guard stays away until nobody was near the
/// stations for <see cref="GuardianTrainRules.StationRespawnSeconds"/>.
/// </summary>
internal sealed partial class GuardianTrainSystem
{
    private void TickStations(WorldFight w, double dt)
    {
        if ((w.StationBeat += dt) < StationBeatSeconds)
        {
            return;
        }

        w.StationBeat = 0;
        if (!_host.MachinesActive)
        {
            StandDownStations(w);
            return;
        }

        bool changed = false;
        foreach (var (key, guard) in w.StationGuards.ToList())
        {
            if (!_host.PlanetEnemies.Contains(guard))
            {
                w.StationGuards.Remove(key); // beaten (or gone with the world's machines): it waits for an empty station
                w.StationBeaten.Add(key);
            }
        }

        bool anyNear = false;
        foreach (var (key, at, archive, station) in _host.GuardianStationPosts())
        {
            if (!AnyoneWithin(station, GuardianTrainRules.StationWakeRange))
            {
                continue;
            }

            anyNear = true;
            if (!w.StationGuards.ContainsKey(key) && !w.StationBeaten.Contains(key))
            {
                var guard = archive ? _host.NewArchiveGuard(at) : _host.NewGuardRobot(at);
                guard.Post = at;
                _host.PlanetEnemies.Add(guard);
                w.StationGuards[key] = guard;
                changed = true;
            }
        }

        if (anyNear)
        {
            w.StationLastNear = _host.Uptime;
        }
        else if (w.StationBeaten.Count > 0 && _host.Uptime - w.StationLastNear >= GuardianTrainRules.StationRespawnSeconds)
        {
            w.StationBeaten.Clear();
        }

        if (changed)
        {
            _host.BroadcastPlanetEnemies();
        }
    }

    /// <summary>Hostile machines were switched off: the station guards go.</summary>
    private void StandDownStations(WorldFight w)
    {
        if (w.StationGuards.Count == 0)
        {
            return;
        }

        foreach (var guard in w.StationGuards.Values)
        {
            _host.PlanetEnemies.Remove(guard);
        }

        w.StationGuards.Clear();
        _host.BroadcastPlanetEnemies();
    }
}
