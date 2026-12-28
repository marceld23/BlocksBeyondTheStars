// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// A ship lost in a flight that other pilots share (#3903). <see cref="DisableShip"/> used to send EVERY pilot of the
/// flight instance home and unload the instance when one ship's hull was gone — in a fight flown together (the escort
/// cruiser) one unlucky pilot ended it for all. Now, while at least one other pilot flies in the instance, only the
/// downed ship's crew goes home: its pilot, and a friend docked aboard it. The instance, its hostiles and the other
/// pilots stay. A pilot alone in the instance takes the old path unchanged.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>#4427: the share of its hull a ship rescued under <see cref="Shared.Configuration.GameRules.KeepShipOnDeath"/>
    /// comes home with. It used to be all of it, which made losing the ship the cheapest repair in the game — a school
    /// playtester: "I crashed, but on the planet I could fly on at once". Half keeps the safety net (nothing is lost,
    /// the ship launches again at once) and leaves the repair at the cockpit worth doing; it stays above VEGA's
    /// low-hull warning (<see cref="Shared.Definitions.CrystalNetRules.ShipHullLowFraction"/>).</summary>
    public const float RescuedHullFraction = 0.5f;

    /// <summary>What becomes of the ship cursor's ship once its hull is gone: rescued with half its hull and its shield
    /// back (<paramref name="keepShip"/>), or left a wreck — hull at zero, a chunk carved away, grounded until repaired
    /// (the gate in <see cref="EnterSpace"/>).</summary>
    private void SettleLostShip(bool keepShip, string ownerId)
    {
        if (keepShip)
        {
            _ship.Hull = _shipHullMax * RescuedHullFraction;
            _ship.Shield = _shipShieldMax; // baseline + modules
            _ship.Downed = false;
            return;
        }

        _ship.Hull = 0f;
        _ship.Shield = 0f;
        _ship.Downed = true;
        WreckShipHull(ownerId); // carve a chunk of the hull (durable) so it reads + repairs as a wreck
    }

    /// <summary>The ship cursor's ship was defeated. When other pilots fly in the instance, sends only that ship's crew
    /// home and returns true (the flight goes on); returns false — nothing done — when the pilot is alone, so the caller
    /// runs the classic path. The outcome for the ship itself follows <see cref="Shared.Configuration.GameRules.KeepShipOnDeath"/>
    /// exactly as there: rescued with half its hull, or left a wreck on its owner's pad.</summary>
    private bool TryDisableOneShipOfSeveral(SpaceInstance instance)
    {
        if (_current is not { } pilot || instance.Players.Count < 2 || !instance.Players.Contains(pilot.State.PlayerId))
        {
            return false;
        }

        string playerId = pilot.State.PlayerId;
        bool keepShip = Rules.KeepShipOnDeath;
        bool toCruiser = LosingToEscortCruiser(instance, playerId);
        SettleLostShip(keepShip, playerId);

        SendShipGuestHome(pilot, "@srv.visit.host_left"); // a friend docked aboard this ship goes home with it

        // Out of the flight, by hand: LeaveSpace would close the view with "returned" instead of the ship's loss.
        _playerInstance.Remove(playerId);
        EndGuardianTruceFlight(playerId); // #4436: the flight is over for this pilot
        instance.Players.Remove(playerId);
        instance.PilotSims.Remove(playerId);
        instance.ShipPoses.Remove(playerId);
        instance.PlayerPoses.Remove(playerId);
        instance.Structures.Remove("ship:" + playerId);

        var p = pilot.State;
        p.InEva = false;
        p.Health = 100f;
        p.Oxygen = 100f;
        string reason = keepShip ? "@srv.space.ship_disabled" : "@srv.space.ship_destroyed";
        Send(pilot, new SpaceClosed { Reason = reason, ShipDisabled = true });
        RecoverToShip(pilot, reason, salvaged: false, died: false, parkShip: !keepShip);
        SendShipCombatStatus(pilot);
        SendShipRepairStatus(pilot); // the wreck's job, or (#4428) the rescued ship's — never the card from before the loss
        AdviseAfterCruiserLoss(pilot, toCruiser); // #4740

        foreach (var other in PilotsIn(instance))
        {
            Send(other, new ServerMessage { Text = "@srv.space.ally_ship_down:" + p.Name });
        }

        BroadcastSpaceState(instance); // the others stop drawing that ship
        _log.Info($"Ship of '{playerId}' was lost in '{instance.Id}'; {instance.Players.Count} pilot(s) fly on.");
        return true;
    }
}
