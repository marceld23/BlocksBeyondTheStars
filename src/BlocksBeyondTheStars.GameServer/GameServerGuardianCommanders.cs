// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4449, after ideas of Justus: the Guardian's commanders and the legionary.
/// <list type="bullet">
/// <item>The <b>commander space drone</b> leads about one ambient drone flight in five. Such a flight is bigger than an
/// ordinary one: the commander and the world's space-enemy level plus two drones (Normal 4, Extreme 6) around it. It flies
/// its own block hull (<see cref="GuardianShips.DroneCommanderHull"/>, a layout that is no ship).</item>
/// <item>The <b>commander scan drone</b>: now and then a planet's scan drone comes as a commander with three scan drones
/// around it — only while no other commander is about that player. The group comes as one and may stand over the machine
/// cap; nothing else spawns until the world is back under it.</item>
/// <item>The <b>legionary</b>: about every fourth hunter the surface spawner makes carries the Guardian spear instead of
/// its forearm blades.</item>
/// </list>
/// When a commander falls the others fight on: there is no leader link, no flight and no aura. A commander and its drones
/// are ordinary patrols — the truce of a Guardian ship (#4436) holds for them as for every patrol. No state: the flight's
/// size and the rolls are worked out where the flight or the machine is made.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The share of the ambient drone flights that may have a commander which do (the first and the quiet ones never:
    /// see <see cref="CommanderLeadsFlight"/>).</summary>
    internal const double CommanderFlightShare = 0.25;

    /// <summary>A commander brings the world's space-enemy level (<see cref="ActivityCount"/>) plus this many drones.</summary>
    internal const int CommanderEscortsOverLevel = 2;

    /// <summary>The most drones any flight holds — the finale's gauntlet's eight. A commander's flight never has more; at the
    /// highest level it has seven (the commander and six).</summary>
    internal const int CommanderFlightMostDrones = 8;

    /// <summary>The share of scan-drone spawns that come as a commander with its group (when there is room for it).</summary>
    internal const double ScanCommanderShare = 1.0 / 8.0;

    /// <summary>The scan drones a commander scan drone brings.</summary>
    internal const int ScanCommanderEscorts = 3;

    /// <summary>The share of the surface spawner's hunters that are a legionary.</summary>
    internal const double LegionaryShare = 0.25;

    /// <summary>How far (flight units) a commander's drones fly round it.</summary>
    private const float CommanderEscortRing = 14f;

    /// <summary>How far (blocks) a commander scan drone's three drones hover from it.</summary>
    private const int ScanEscortSpacing = 4;

    /// <summary>The commander space drone's movement: the drone's notice range, a little more room for its wings, and a
    /// little slower than the drone's 9 — the big hull is heavier.</summary>
    private static (float Aggro, float MinDist, float Speed) CommanderProfile => (120f, 20f, 7.5f);

    // ---------------- Space ----------------

    /// <summary>The ambient drones of a new flight: the commander's bigger flight when it leads this one, else the ordinary
    /// patrol (#741: every fourth flight one drone quieter). Drones shot down here stay down until the sector re-arms — a
    /// commander counts as one of them, and only a sector nobody has shot a drone of since it re-armed gets a commander, so
    /// one that was cleared stays clear.</summary>
    private void SpawnAmbientDrones(SpaceInstance instance, AmbientWave wave, int flight, int drones)
    {
        bool commander = drones > 0 && wave.DronesKilled == 0 && CommanderLeadsFlight(instance.Id, flight, _meta.Seed);
        if (commander)
        {
            drones = CommanderFlightSize(Rules.SpaceNpcEnemies);
        }
        else if (flight % 4 == 3 && drones > 1)
        {
            drones--;
        }

        drones = System.Math.Max(0, drones - wave.DronesKilled);
        for (int i = 0; i < drones; i++)
        {
            string key = commander && i == 0 ? EnemyCatalog.SpaceDroneCommander : EnemyCatalog.SpaceDrone;
            var at = commander ? CommanderFlightSlot(flight, i) : AmbientDroneSlot(flight, i);
            AddGuardianMachine(instance, NewGuardianPatrol(key, CombatEntityKind.Drone, at)); // #4436: a patrol; #4435: its hull
        }
    }

    /// <summary>Whether a commander leads flight number <paramref name="flight"/> at this place: a stable roll of the place, the
    /// flight and the world. The first flight from a place is always the ordinary patrol, and a quiet flight (#741: every
    /// fourth) stays quiet; a quarter of the others roll a commander — about one flight in five.</summary>
    internal static bool CommanderLeadsFlight(string instanceId, int flight, long seed)
        => flight > 0 && flight % 4 != 3
           && StableHashing.Unit($"commander-flight:{instanceId}:{flight}", seed) < CommanderFlightShare;

    /// <summary>How many drones a commander's flight has at this space-enemy level, the commander included.</summary>
    internal static int CommanderFlightSize(AlienActivity level)
        => System.Math.Min(CommanderFlightMostDrones, 1 + ActivityCount(level) + CommanderEscortsOverLevel);

    /// <summary>An ordinary patrol drone's post: the bearings fan out golden-angle-rotated per flight; the radius stays far
    /// outside the drone's (reduced) aggro range so its patrol drift can never reach the launch point.</summary>
    private static Vector3f AmbientDroneSlot(int flight, int i)
    {
        float ang = -0.71f + flight * 2.39996f + i * 0.35f;
        float rad = 205f + (i % 3) * 18f;
        return new Vector3f(rad * (float)System.Math.Cos(ang), 10f + ((i + flight) % 3 - 1) * 8f, rad * (float)System.Math.Sin(ang));
    }

    /// <summary>A commander's flight keeps together: the commander (<paramref name="i"/> = 0) where the patrol would be, its
    /// drones on a ring round it, a little above and below.</summary>
    private static Vector3f CommanderFlightSlot(int flight, int i)
    {
        float ang = -0.71f + flight * 2.39996f;
        const float rad = 215f;
        var centre = new Vector3f(rad * (float)System.Math.Cos(ang), 10f, rad * (float)System.Math.Sin(ang));
        if (i == 0)
        {
            return centre;
        }

        float around = (i - 1) * 2.39996f;
        float ring = CommanderEscortRing + (i % 2) * 4f;
        return new Vector3f(centre.X + (ring * (float)System.Math.Cos(around)), centre.Y + ((i % 3) - 1) * 4f,
            centre.Z + (ring * (float)System.Math.Sin(around)));
    }

    // ---------------- Planets ----------------

    /// <summary>Whether the scan drone the spawner is about to place near <paramref name="prey"/> comes as a commander with
    /// its group: no commander about that player, and the stable roll of the world's spawn ordinal must say so. The group
    /// comes as one: the commander takes the slot the spawner had free, and its three drones may stand over the machine cap
    /// (the cap of a world with one player on Normal is two, so a group that had to fit under it would never come). The
    /// spawner then waits, as at any cap, until the world is back under it.</summary>
    private bool ScanCommanderTurn(Vector3f prey)
        => ScanCommanderMayLead(prey)
           && ScanCommanderRoll(_world.LocationId, _worlds.Active.EnemySpawnOrdinal, _meta.Seed) < ScanCommanderShare;

    /// <summary>No commander scan drone within a machine's leash of the player.</summary>
    private bool ScanCommanderMayLead(Vector3f prey)
    {
        foreach (var e in _planetEnemies)
        {
            if (e.EnemyKey == EnemyCatalog.ScanDroneCommander && WrapDistSq(e.Position, prey) <= EnemyFarDespawnRange * EnemyFarDespawnRange)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The stable random (0..1) of one spawn ordinal of a world that decides whether a scan drone is a commander.</summary>
    internal static double ScanCommanderRoll(string locationId, int ordinal, long seed)
        => StableHashing.Unit($"scan-commander:{locationId}:{ordinal}", seed);

    /// <summary>The scan drone the spawner just placed becomes the commander (it keeps its id and its spot), and up to three
    /// scan drones join it on free spots round it — a spot over gas or in a wall is left out, so a group in a tight place is
    /// smaller, never bigger.</summary>
    private void LeadScanDroneGroup()
    {
        int last = _planetEnemies.Count - 1;
        if (last < 0 || _planetEnemies[last].Kind != CombatEntityKind.ScanDrone)
        {
            return;
        }

        var drone = _planetEnemies[last];
        var commander = NewEnemy(EnemyCatalog.ScanDroneCommander, EnemyTiers.Normal, CombatEntityKind.ScanDrone, drone.Position);
        commander.Id = drone.Id; // the id the spawner placed stays the machine's
        _planetEnemies[last] = commander;

        int cx = (int)System.Math.Round(commander.Position.X), cz = (int)System.Math.Round(commander.Position.Z);
        for (int k = 0; k < ScanCommanderEscorts; k++)
        {
            double ang = (k * 2.0 * System.Math.PI / ScanCommanderEscorts) + 0.5;
            int ex = cx + (int)System.Math.Round(System.Math.Cos(ang) * ScanEscortSpacing);
            int ez = cz + (int)System.Math.Round(System.Math.Sin(ang) * ScanEscortSpacing);
            int ey = DroneGroundAt(ex, ez, DroneSpawnRefY(ex, ez)) + ScanDroneHover;
            if (!FeetInGasSeaAt(ex, ey, ez) && DroneBodyClear(ex, ez, ey - ScanDroneHover, ScanDroneHover))
            {
                _planetEnemies.Add(NewPlanetMachine(new Vector3f(ex, ey, ez), asDrone: true, tougher: false));
            }
        }
    }

    /// <summary>The surface spawner's machine (<see cref="NewPlanetMachine"/>), except that about every fourth hunter is a
    /// legionary — here and nowhere else: a derelict's bay, a hunter site's guard and the giant's robots stay as they are.</summary>
    private CombatEntity NewSurfaceMachine(Vector3f at, bool asDrone, bool tougher, float damageFactor)
    {
        var machine = NewPlanetMachine(at, asDrone, tougher, damageFactor);
        if (machine.EnemyKey != EnemyCatalog.Hunter || !CarriesGuardianSpear(machine.Id))
        {
            return machine;
        }

        var legionary = NewEnemy(EnemyCatalog.Legionary, EnemyTiers.Normal, CombatEntityKind.AlienMonster, at);
        legionary.Id = machine.Id; // the id that rolled the spear stays the machine's
        legionary.DamagePerSecond *= damageFactor; // a wreck's machines are angrier
        return legionary;
    }

    /// <summary>Whether the hunter with that id is a legionary.</summary>
    internal static bool CarriesGuardianSpear(string id) => StableHashing.Unit("legionary:" + id) < LegionaryShare;

    // ---------------- Test seams ----------------

    /// <summary>Test seam: one scan drone placed near <paramref name="player"/> by the spawner's rules, made a commander with
    /// its group. False when no spot was found.</summary>
    internal bool SpawnScanCommanderGroupNearForTest(Shared.State.PlayerState player)
    {
        if (!SpawnPlanetEnemyNear(player, asDrone: true))
        {
            return false;
        }

        LeadScanDroneGroup();
        return true;
    }

    /// <summary>Test seam: whether a commander scan drone and its drones may come near this point now.</summary>
    internal bool ScanCommanderMayLeadForTest(Vector3f prey) => ScanCommanderMayLead(prey);

    /// <summary>Test seam: a machine as the surface spawner builds it (a hunter's id decides whether it is a legionary).</summary>
    internal CombatEntity NewSurfaceMachineForTest(Vector3f at, bool asDrone, bool tougher) => NewSurfaceMachine(at, asDrone, tougher, 1f);
}
