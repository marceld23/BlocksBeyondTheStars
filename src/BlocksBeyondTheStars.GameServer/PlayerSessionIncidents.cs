// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Per-connection bookkeeping of the random mini events (#4152) for a <see cref="PlayerSession"/>: the player's
/// own roll schedule, the per-key cooldowns and the last story progress the quiet check waits out. RAM only, never
/// persisted — a rejoin starts a fresh schedule (and the first roll never comes in the first eight minutes).</summary>
public sealed class PlayerSessionIncidents
{
    /// <summary>Whether the schedule has been armed for this session (the first roll is set on the first pass after the join).</summary>
    public bool Armed { get; set; }

    /// <summary>The server uptime of the player's next roll.</summary>
    public double NextRollAt { get; set; }

    /// <summary>The server uptime of the player's last story progress (a step or chapter done, a mission taken or handed in,
    /// a story beat heard, a lore text or net fragment read) — no incident starts within five minutes of it.</summary>
    public double LastStoryProgressAt { get; set; } = double.NegativeInfinity;

    /// <summary>Incident key → the uptime until which that key is not picked again for this player (two full intervals after
    /// it started for them).</summary>
    public Dictionary<string, double> CooldownUntil { get; } = new(System.StringComparer.Ordinal);

    /// <summary>The reason word of the last roll that did not start anything ("" = none yet) — diagnostics and tests.</summary>
    public string LastRefusal { get; set; } = string.Empty;
}
