// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What one <see cref="IncidentState"/> changed for the client.</summary>
    [Flags]
    public enum IncidentEffectsChange
    {
        None = 0,

        /// <summary>The drive failure began: no thrust.</summary>
        ShipFaultOn = 1,

        /// <summary>The drive failure ended: thrust is back.</summary>
        ShipFaultOff = 2,

        /// <summary>The night of shooting stars began.</summary>
        StarfallOn = 4,

        /// <summary>The night of shooting stars ended.</summary>
        StarfallOff = 8,
    }

    /// <summary>The "Incidents" world-options row (#4152): the rule's words on the wire (<c>ServerRules.Incidents</c>), the
    /// click cycle Off → Rare → Normal → Off and the value's locale key.</summary>
    public static class IncidentRuleRow
    {
        /// <summary>The value after <paramref name="current"/> (an unknown word counts as Normal, the default, like
        /// <see cref="ValueKey"/>).</summary>
        public static string Next(string? current) => current switch
        {
            "Off" => "Rare",
            "Rare" => "Normal",
            _ => "Off",
        };

        /// <summary>The locale key of the shown value (an unknown word reads as Normal, the default).</summary>
        public static string ValueKey(string? current) => current switch
        {
            "Off" => "ui.worldopt.incidents_off",
            "Rare" => "ui.worldopt.incidents_rare",
            _ => "ui.worldopt.incidents_normal",
        };
    }

    /// <summary>
    /// The incident effects the client shows (#4152, #4155, #4165), Unity-free so it is tested headless: which effect is active
    /// for which incident (by the server's incident id), folded into <see cref="ShipFault"/> (the drive is down — no thrust)
    /// and <see cref="Starfall"/> (many more shooting stars). An unknown effect kind is ignored (a newer server); the same
    /// "on" twice changes nothing; an effect holds while any incident keeps it on. <see cref="Clear"/> forgets everything —
    /// the world went or the client reconnected, and the server re-sends what still holds.
    /// </summary>
    public sealed class IncidentEffectsState
    {
        private readonly HashSet<(string Id, string Kind)> _active = new HashSet<(string Id, string Kind)>();

        /// <summary>The ship's main drive is down (#4155).</summary>
        public bool ShipFault { get; private set; }

        /// <summary>A night of shooting stars holds (#4165).</summary>
        public bool Starfall { get; private set; }

        /// <summary>The sound cue a change starts: the alarm when the drive fails, the spool-up when it restarts; null otherwise.</summary>
        public static string? CueFor(IncidentEffectsChange change)
        {
            if ((change & IncidentEffectsChange.ShipFaultOn) != 0)
            {
                return "incident_drive_fault";
            }

            return (change & IncidentEffectsChange.ShipFaultOff) != 0 ? "incident_drive_restart" : null;
        }

        /// <summary>Takes one message from the server and says what it switched.</summary>
        public IncidentEffectsChange Apply(IncidentState? message)
        {
            if (message is null || !IsKnown(message.Kind))
            {
                return IncidentEffectsChange.None;
            }

            var entry = (message.Id ?? string.Empty, message.Kind);
            if (message.Active)
            {
                _active.Add(entry);
            }
            else
            {
                _active.Remove(entry);
            }

            return Refresh();
        }

        /// <summary>Forgets every effect (the world went, or a reconnect) without a change to report.</summary>
        public void Clear()
        {
            _active.Clear();
            ShipFault = false;
            Starfall = false;
        }

        private static bool IsKnown(string? kind) => kind == IncidentEffects.ShipFault || kind == IncidentEffects.Starfall;

        private IncidentEffectsChange Refresh()
        {
            bool fault = false, starfall = false;
            foreach (var (_, kind) in _active)
            {
                fault |= kind == IncidentEffects.ShipFault;
                starfall |= kind == IncidentEffects.Starfall;
            }

            var change = IncidentEffectsChange.None;
            if (fault != ShipFault)
            {
                change |= fault ? IncidentEffectsChange.ShipFaultOn : IncidentEffectsChange.ShipFaultOff;
            }

            if (starfall != Starfall)
            {
                change |= starfall ? IncidentEffectsChange.StarfallOn : IncidentEffectsChange.StarfallOff;
            }

            ShipFault = fault;
            Starfall = starfall;
            return change;
        }
    }
}
