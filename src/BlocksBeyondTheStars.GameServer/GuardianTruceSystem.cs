// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="GuardianTruceSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019).
/// Implemented in <c>GameServerGuardianTruce.cs</c>.</summary>
internal interface IGuardianTruceHost : IServerHost
{
    void SendVegaLine(PlayerSession session, string lineKey, byte kind);

    void SavePlayer(PlayerSession session);
}

/// <summary>
/// The Guardian patrols' truce (#4436): a pilot whose ACTIVE ship is a Guardian ship (<see cref="ShipDefinition.Faction"/>
/// = <see cref="ShipDefinition.FactionGuardian"/>, the claimed drone and UFO wrecks) is taken for one of their own by the
/// ambient patrols of a flight (<see cref="CombatEntity.GuardianPatrol"/>): they neither hunt nor hit that pilot, and that
/// pilot sees them as neutral. The pilot's first weapon hit on any Guardian machine in space — patrol, cruiser, hunter
/// shuttle, a boss's escort; a shot the pilot fires, never the point-defence turret's — ends it for the rest of the flight; landing, docking, leaving the flight instance (a jump
/// included), losing the ship or leaving the game starts the next flight with the truce back. Story fights (the finale's
/// gauntlet, the escort cruiser and its drones, the hunter shuttle) never carry the patrol mark, so they treat a Guardian
/// ship like any other. Per pilot: another pilot in the same flight is hunted as always.
/// <para>Runtime state only, never persisted. Built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</para>
/// </summary>
internal sealed class GuardianTruceSystem
{
    /// <summary>VEGA's line the first time a patrol leaves the pilot alone.</summary>
    internal const string SparedLineKey = "vega.sys.guardian_truce";

    /// <summary>The player milestone that remembers VEGA said it (#4675) — the mark of every once-per-player line.</summary>
    internal const string SparedMilestone = "vega:hint:guardian_truce";

    /// <summary>VEGA's line when the pilot's own hit ends the truce.</summary>
    internal const string BrokenLineKey = "vega.sys.guardian_truce_broken";

    private const byte SystemLine = 3; // ShipAiLine.Kind: a system notice, never muted

    private readonly IGuardianTruceHost _host;
    private readonly GameContent _content;
    private readonly HashSet<string> _provoked = new(System.StringComparer.Ordinal); // pilots who hit a Guardian this flight

    internal GuardianTruceSystem(IGuardianTruceHost host, GameContent content)
    {
        _host = host;
        _content = content;
    }

    /// <summary>The Guardian machines of space: a hit on one of them is a hit on the Guardians.</summary>
    internal static bool IsGuardianKind(CombatEntityKind kind)
        => kind is CombatEntityKind.Drone or CombatEntityKind.Ufo or CombatEntityKind.Cruiser or CombatEntityKind.HunterShuttle;

    /// <summary>Whether this pilot's active ship is a Guardian ship.</summary>
    internal bool FliesGuardianShip(PlayerSession pilot)
        => pilot.Ships.TryGetValue(pilot.ActiveShipId, out var ship)
           && _content.GetShip(ship.ShipType)?.Faction == ShipDefinition.FactionGuardian;

    /// <summary>Whether the pilot is under the truce right now: in a Guardian ship and no hit on a Guardian this flight.</summary>
    internal bool Holds(PlayerSession pilot) => !_provoked.Contains(pilot.State.PlayerId) && FliesGuardianShip(pilot);

    /// <summary>Whether this hostile spares this pilot: an ambient patrol, and the pilot is under the truce.</summary>
    internal bool Spares(string pilotId, CombatEntity hostile)
        => hostile.GuardianPatrol && !_provoked.Contains(pilotId)
           && _host.FindSessionByPlayerId(pilotId) is { } pilot && FliesGuardianShip(pilot);

    /// <inheritdoc cref="Spares(string, CombatEntity)"/>
    internal bool Spares(PlayerSession pilot, CombatEntity hostile) => hostile.GuardianPatrol && Holds(pilot);

    /// <summary>A patrol near the pilot leaves them alone: VEGA says why, once per player (#4675).</summary>
    internal void NoteSpared(PlayerSession pilot)
    {
        if (pilot.State.Milestones.Add(SparedMilestone))
        {
            _host.SavePlayer(pilot);
            _host.SendVegaLine(pilot, SparedLineKey, SystemLine);
        }
    }

    /// <summary>A weapon hit of this pilot lands on <paramref name="target"/>. A hit on a Guardian machine ends the truce
    /// for the rest of the flight — VEGA says so once, when there was a truce to end (the pilot flies a Guardian ship).
    /// Returns true when it ended one now.</summary>
    internal bool NoteHit(PlayerSession? shooter, CombatEntity target)
    {
        if (shooter is null || !IsGuardianKind(target.Kind) || !_provoked.Add(shooter.State.PlayerId))
        {
            return false;
        }

        if (!FliesGuardianShip(shooter))
        {
            return false; // no truce to end — the mark only keeps a later switch to a Guardian ship from restoring it
        }

        _host.SendVegaLine(shooter, BrokenLineKey, SystemLine);
        return true;
    }

    /// <summary>The pilot's flight is over (landed, docked, left the instance, ship lost, left the game): the next flight
    /// starts with the truce back.</summary>
    internal void EndFlight(string pilotId)
    {
        _provoked.Remove(pilotId);
    }

    /// <summary>Whether the pilot's hit ended the truce in this flight.</summary>
    internal bool Provoked(string pilotId) => _provoked.Contains(pilotId);
}
