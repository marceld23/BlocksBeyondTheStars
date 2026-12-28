// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What one awake guardian giant's armour remembers of its attackers (#4738): when each player's next shot of a gun without
/// a cooldown counts again (<see cref="GuardianGiantRules.GunInterval"/>), when that player was last told that hits
/// bounce off, and when a bounce was last shown. One per fight, runtime only.
/// </summary>
internal sealed class GuardianGiantArmour
{
    /// <summary>Seconds before a player is told again that hits bounce off.</summary>
    internal const double HintSeconds = 10.0;

    /// <summary>The shortest time between two signs of a bounce, whoever struck: nothing else slows down free shots.</summary>
    internal const double SignSeconds = 0.2;

    private readonly Dictionary<string, double> _gunReadyAt = new(System.StringComparer.Ordinal);
    private readonly Dictionary<string, double> _hintAt = new(System.StringComparer.Ordinal);
    private double _signAt = double.NegativeInfinity;

    /// <summary>Whether a rapid gun's shot of this player counts at <paramref name="now"/>; one that does books the next. The
    /// clock is the weapons' own (<see cref="MeleeRules.WeaponSwingDue"/>): a shot that arrives a tick early still counts,
    /// and being early never adds up to more shots.</summary>
    public bool GunShotCounts(string playerId, double now)
    {
        double readyAt = _gunReadyAt.TryGetValue(playerId, out double at) ? at : double.NegativeInfinity;
        if (!MeleeRules.WeaponSwingDue(now, readyAt))
        {
            return false;
        }

        _gunReadyAt[playerId] = MeleeRules.NextWeaponSwingAt(now, readyAt, GuardianGiantRules.GunInterval);
        return true;
    }

    /// <summary>Whether the sign of a bounce is due (and then books it).</summary>
    public bool SignDue(double now)
    {
        if (now < _signAt + SignSeconds)
        {
            return false;
        }

        _signAt = now;
        return true;
    }

    /// <summary>Whether the hint is due for this player (and then books it).</summary>
    public bool HintDue(string playerId, double now)
    {
        if (_hintAt.TryGetValue(playerId, out double at) && now < at + HintSeconds)
        {
            return false;
        }

        _hintAt[playerId] = now;
        return true;
    }
}
