// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

public sealed partial class CombatEntity
{
    /// <summary>#4436: one of a flight's ambient Guardian patrols (the drones and the UFO an instance rolls when it is
    /// built) — the only hostiles that keep the truce with a Guardian ship. Story fights (the finale's gauntlet, the escort
    /// cruiser and the drones it calls, the hunter shuttle) and the raiders never carry it.</summary>
    public bool GuardianPatrol { get; set; }
}

/// <summary>The server's side of the Guardian patrols' truce (#4436): the host of <see cref="GuardianTruceSystem"/> and the
/// glue the space combat calls. No state here (ADR 0019).</summary>
public sealed partial class GameServer : IGuardianTruceHost
{
    void IGuardianTruceHost.SendVegaLine(PlayerSession session, string lineKey, byte kind) => SendVegaLine(session, lineKey, kind);

    void IGuardianTruceHost.SavePlayer(PlayerSession session) => _repo.SavePlayer(session.State);

    /// <summary>A flight's ambient patrol: a normal-tier enemy that carries the patrol mark.</summary>
    private CombatEntity NewGuardianPatrol(string enemyKey, CombatEntityKind kind, Vector3f at)
    {
        var patrol = NewEnemy(enemyKey, EnemyTiers.Normal, kind, at);
        patrol.GuardianPatrol = true;
        return patrol;
    }

    /// <summary>Whether this hostile spares this pilot under the truce (an ambient patrol, a pilot in a Guardian ship who
    /// has not fired on the Guardians this flight).</summary>
    private bool GuardianTruceSpares(string pilotId, CombatEntity hostile) => _guardianTruceSystem.Spares(pilotId, hostile);

    /// <summary>Whether the pilot is under the truce right now — every patrol spares them.</summary>
    private bool GuardianTruceHolds(string pilotId) => FindSessionByPlayerId(pilotId) is { } s && _guardianTruceSystem.Holds(s);

    /// <summary>The damage per second a hostile in engage range deals to this pilot: none from a patrol that spares them —
    /// VEGA tells them why, once per player (a Sandbox pilot hears another line: <see cref="SandboxGuardiansHint"/>).</summary>
    private float IncomingFireFrom(PlayerSession pilot, CombatEntity hostile)
    {
        if (!_guardianTruceSystem.Spares(pilot, hostile))
        {
            return hostile.DamagePerSecond;
        }

        if (!InSandbox(pilot))
        {
            _guardianTruceSystem.NoteSpared(pilot);
        }

        return 0f;
    }

    /// <summary>Whether this entity is hostile to this viewer — the entity's own flag, unless it is a patrol that spares
    /// the viewer.</summary>
    private bool HostileTo(PlayerSession viewer, CombatEntity e) => e.Hostile && !_guardianTruceSystem.Spares(viewer, e);

    /// <summary>A weapon hit of this pilot lands on a space entity (every hit passes <c>HitSpaceTarget</c>): a hit on a
    /// Guardian ends the pilot's truce for the rest of the flight.</summary>
    private void NoteGuardianHit(PlayerSession? shooter, CombatEntity target) => _guardianTruceSystem.NoteHit(shooter, target);

    /// <summary>The pilot's flight is over: the next one starts with the truce back.</summary>
    private void EndGuardianTruceFlight(string pilotId) => _guardianTruceSystem.EndFlight(pilotId);

    /// <summary>The flight's contacts as this receiver sees them: under the truce the patrols are not hostile — no hostile
    /// frame, radar mark, auto-target, fire bolts or combat music on that client — while the pilot beside them in an
    /// ordinary ship still sees them hostile. The wire shape is unchanged. <paramref name="entities"/> is
    /// <c>instance.Entities</c> mapped one to one, in order.</summary>
    private NetCombatEntity[] WithGuardianTruce(PlayerSession receiver, SpaceInstance instance, NetCombatEntity[] entities)
    {
        if (!_guardianTruceSystem.Holds(receiver))
        {
            return entities;
        }

        for (int i = 0; i < entities.Length && i < instance.Entities.Count; i++)
        {
            if (instance.Entities[i].GuardianPatrol && entities[i].Id == instance.Entities[i].Id)
            {
                entities[i].Hostile = false;
            }
        }

        return entities;
    }

    /// <summary>Test seam (#4436): gives the player a ship of the given type the way a claimed wreck comes into the fleet
    /// and makes it the active ship. Returns its fleet id.</summary>
    public string FlyShipForTest(string playerId, string shipKey)
    {
        var session = FindSessionByPlayerId(playerId) ?? throw new System.ArgumentException("no such player", nameof(playerId));
        var def = _content.GetShip(shipKey) ?? throw new System.ArgumentException("no such ship", nameof(shipKey));
        Serve(session);
        string id = AddOwnedShipFromDefinition(def, "wreck");
        if (!SwitchShip(id))
        {
            throw new System.InvalidOperationException("the ship could not be made active");
        }

        return id;
    }

    /// <summary>Test seam (#4436): the finale's gauntlet roster — how many hostiles it fields and how many of them carry
    /// the patrol mark (none should: a story fight keeps no truce).</summary>
    public (int Hostiles, int Patrols) GauntletPatrolsForTest()
    {
        var inst = new SpaceInstance { Id = "gauntlet-test", Kind = "orbit" };
        SpawnGuardianGauntlet(inst);
        return (inst.Entities.Count(e => e.Hostile), inst.Entities.Count(e => e.GuardianPatrol));
    }

    /// <summary>Test seam (#4436): whether the player is under the Guardian patrols' truce right now.</summary>
    public bool GuardianTruceHoldsForTest(string playerId) => GuardianTruceHolds(playerId);
}
