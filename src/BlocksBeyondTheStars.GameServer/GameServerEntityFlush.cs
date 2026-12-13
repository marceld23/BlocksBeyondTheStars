// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #1530: the end-of-world-tick flush. Entity lists (enemies + bandits, creatures, NPCs) and player states are
/// MARKED by the simulation and sent here at most once per tick and per world — where they used to go out on
/// every event (a creature list per spawn, prune, reconcile AND the 2 Hz beat in the same tick; a player state
/// per biting attacker per tick, followed by a duplicate from the 2 Hz vitals gate). Wire messages and their
/// contents are unchanged; only the count and the moment within the tick differ.
/// </summary>
public sealed partial class GameServer
{
    private void FlushEntityLists()
    {
        var w = _worlds.Active;
        if (w == null)
        {
            return;
        }

        // #2665: the velocities the lists and the motion stream carry are this tick's — sample before anything is sent.
        SampleEntityVelocities();

        // A machine that stops marks nothing. Its last list still says "walking", so one more goes out with everybody at rest —
        // without it the client draws the pause as a slow walk and leaves the machine short of where it stands.
        if (w.EnemyListDirty || (w.EnemyListShowsMotion && !AnyMachineMoves()))
        {
            w.EnemyListDirty = false;
            w.EnemyListShowsMotion = AnyMachineMoves();
            SendPlanetEnemyList();
        }

        if (w.CreatureListDirty)
        {
            w.CreatureListDirty = false;
            SendCreatureList();
        }

        if (w.NpcListDirty)
        {
            w.NpcListDirty = false;
            SendNpcList();
        }

        SendCreatureMotionFrames(); // #2665: the 7.5 Hz positions of the animals near each player

        foreach (var session in JoinedInActiveWorld())
        {
            if (session.Sync.PlayerStateDirty)
            {
                session.Sync.PlayerStateDirty = false;
                SendPlayerState(session);
            }
        }
    }

    /// <summary>Whether anything on the machine list moved in this tick (the velocities just sampled).</summary>
    private bool AnyMachineMoves() => AnyMoves(_planetEnemies) || AnyMoves(_bandits) || AnyMoves(TrainingGuardiansHere);

    private static bool AnyMoves(List<CombatEntity> machines)
    {
        foreach (var m in machines)
        {
            var v = m.TickVel.Velocity;
            if (v.X != 0f || v.Y != 0f || v.Z != 0f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Marks a session's state for the end-of-tick send and records the vitals as sent, so the 2 Hz
    /// vitals gate does not follow up with a duplicate. A lethal hit still sends at once — the death path
    /// (RespawnPlayer) must see the zeroed health on the wire first, exactly as before.</summary>
    private void MarkPlayerStateDirty(PlayerSession session)
    {
        var p = session.State;
        session.Sync.LastSentHealth = p.Health;
        session.Sync.LastSentOxygen = p.Oxygen;
        session.Sync.LastSentEnergy = p.SuitEnergy;
        session.Sync.LastSentHunger = p.Hunger;
        if (p.Health <= 0f)
        {
            session.Sync.PlayerStateDirty = false;
            SendPlayerState(session);
            return;
        }

        session.Sync.PlayerStateDirty = true;
    }
}
