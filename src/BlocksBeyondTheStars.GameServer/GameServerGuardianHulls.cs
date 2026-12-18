// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4435: the Guardian's drones and UFOs in space fly real block hulls — the hulls of the two ships a player can claim from
/// their wrecks (<see cref="GuardianShips"/>), built from the ship's layout like a peaceful trader's or a raider's
/// (<see cref="BuildNpcShipStructure"/>). The raider's path (#2357) carries them: an ownerless "ship" structure keyed
/// <c>ship:bandit:&lt;entity id&gt;</c>, sent as a "ship_remote" design to the pilots already in the instance and handed to
/// late joiners by the join-time cross-send, the combat debris cut from it when the machine is shot down. Content without
/// the ship or its layout builds no hull, and the client keeps its hand-built model. #4449: the commander space drone flies a
/// hull of its own (<see cref="GuardianShips.EnemyOnlyHull"/>), built from a layout that is no ship, so no player can ever
/// own, find or be granted it; without that layout it flies the drone's. Every hull is its own structure (one
/// per machine): the debris is cut from it, a late joiner gets it like any other ship out there, and a flight holds at
/// most a dozen of them (the finale's eight drones and three UFOs).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The Guardian ship whose hull a space machine of this kind flies, or null for every other kind.</summary>
    internal static string? GuardianHullShipKey(CombatEntityKind kind) => kind switch
    {
        CombatEntityKind.Drone => GuardianShips.Drone,
        CombatEntityKind.Ufo => GuardianShips.Ufo,
        _ => null,
    };

    /// <summary>Puts a drone or UFO into the instance with its hull — every spawn of those kinds goes through here. The
    /// pilots already flying there get the design now; one who arrives later gets it with the join-time cross-send.</summary>
    private void AddGuardianMachine(SpaceInstance instance, CombatEntity machine)
    {
        instance.Entities.Add(machine);
        if (BuildGuardianHull(machine) is not { } hull)
        {
            return;
        }

        hull.Position = machine.Position;
        instance.Structures[hull.Id] = hull;
        foreach (var s in PilotsIn(instance))
        {
            SendShipDesign(s, hull, "ship_remote");
        }
    }

    /// <summary>The hull of a drone or UFO from its Guardian ship's layout, or null: another kind, or content without the
    /// ship, its layout or a hull block (then the client keeps the hand-built model). The ship is checked here and not left
    /// to <see cref="BuildNpcShipStructure"/>, which would fall back to the starter.</summary>
    private SpaceStructure? BuildGuardianHull(CombatEntity machine)
    {
        // #4449: the commander flies a hull that is no ship (a layout alone); without that layout it flies its kind's hull.
        if (GuardianShips.EnemyOnlyHull(machine.EnemyKey) is { } own && _content.GetShipLayout(own) is { Cells.Count: > 0 })
        {
            var commander = BuildShipStructureFrom(RaiderStructureId(machine.Id), string.Empty, new ShipDefinition { Key = own, Layout = own }, persistEdits: false);
            return commander.Cells.Count > 0 ? commander : null;
        }

        string? key = GuardianHullShipKey(machine.Kind);
        if (key is null || _content.GetShip(key) is not { } ship || _content.GetShipLayout(ship.Layout) is not { Cells.Count: > 0 })
        {
            return null;
        }

        var hull = BuildNpcShipStructure(RaiderStructureId(machine.Id), key);
        return hull.Cells.Count > 0 ? hull : null;
    }

    /// <summary>A shot-down drone or UFO: its hull goes (called after the combat debris was cut from it).</summary>
    private static void DropGuardianHull(SpaceInstance instance, CombatEntity machine)
    {
        if (GuardianHullShipKey(machine.Kind) is not null)
        {
            instance.Structures.Remove(RaiderStructureId(machine.Id));
        }
    }

    /// <summary>After machines left the instance in a batch (the win calms the sky, the escort cruiser jumps away with its
    /// drones): every NPC hull whose machine is gone goes too, so a late joiner is not sent a hull nobody flies.</summary>
    private static void DropOrphanNpcHulls(SpaceInstance instance)
    {
        List<string>? orphans = null;
        foreach (var id in instance.Structures.Keys)
        {
            if (!id.StartsWith(RaiderStructurePrefix, System.StringComparison.Ordinal))
            {
                continue;
            }

            string entityId = id.Substring(RaiderStructurePrefix.Length);
            if (!instance.Entities.Exists(e => e.Id == entityId))
            {
                (orphans ??= new List<string>()).Add(id);
            }
        }

        if (orphans is null)
        {
            return;
        }

        foreach (var id in orphans)
        {
            instance.Structures.Remove(id);
        }
    }

    // ---------------- Test hooks ----------------

    /// <summary>Test/util: the finale's gauntlet (eight elite drones, three elite UFOs, the cruiser) spawned into the
    /// player's flight instance now.</summary>
    internal void SpawnGuardianGauntletForTest(string playerId)
    {
        if (_playerInstance.TryGetValue(playerId, out var iid) && _spaceInstances.TryGetValue(iid, out var instance))
        {
            SpawnGuardianGauntlet(instance);
        }
    }

    /// <summary>Test/util: the cells of the NPC hull a space entity flies (<c>ship:bandit:&lt;id&gt;</c>), or null.</summary>
    internal SpaceStructure? NpcHullForTest(string playerId, string entityId)
        => _playerInstance.TryGetValue(playerId, out var iid) && _spaceInstances.TryGetValue(iid, out var instance)
           && instance.Structures.TryGetValue(RaiderStructureId(entityId), out var hull)
            ? hull
            : null;
}
