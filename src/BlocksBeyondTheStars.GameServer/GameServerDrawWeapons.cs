// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Draw weapons (#4182, the energy bow). The client holds the fire control to draw, shoots when it is let go, and sends
/// the draw it measured with the ordinary attack intent (<c>AttackEntityIntent.Charge</c>, 0..1). This file decides
/// what that draw is worth:
/// <list type="bullet">
/// <item><b>The server's clock bounds the draw.</b> A draw can be no longer than the time since this player's last
/// arrow (<see cref="DrawWeaponRules.GrantedCharge"/>, with a little slack for network jitter) — a client cannot claim
/// full draws faster than a bow can be drawn. Every arrow that arrives restarts that clock, whether it lands or not.</item>
/// <item><b>An arrow is a shot.</b> The shot runs down the very path every shot takes (<see cref="AttackEntity"/>: the
/// untouchable and companion refusals, the PvP rules, the cooldown, reach, line of fire, the aim, the suit energy,
/// <c>LandHit</c>) with the draw's own damage and reach — <see cref="DrawWeaponRules.ShotProfile"/> stands in for the
/// held weapon for exactly that call, the pattern of a held beam's tick (#3898). No second damage path.</item>
/// <item><b>A weapon without a draw</b> never comes through here and behaves as before.</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>playerId → uptime of the player's last arrow (hit, refused or on cooldown alike). Kept for the run, like
    /// the swing cooldowns: one number per player who ever shot a draw weapon.</summary>
    private readonly Dictionary<string, double> _drawLastShotAt = new(StringComparer.Ordinal);

    /// <summary>The draw shot being resolved right now — set only for the one <see cref="AttackEntity"/> call it belongs
    /// to; null at every other time.</summary>
    private (PlayerState Player, ToolProperties Profile)? _drawShot;

    /// <summary>During a draw weapon's shot the held weapon's values are that draw's (<see cref="ActiveTool"/> asks).</summary>
    private ToolProperties? DrawShotTool(PlayerState player)
        => _drawShot is { } shot && ReferenceEquals(shot.Player, player) ? shot.Profile : null;

    /// <summary>The draw shot of <paramref name="session"/>'s held weapon for a claimed draw, or null when the held item
    /// is not a draw weapon. Restarts the player's draw clock.</summary>
    private (PlayerState Player, ToolProperties Profile)? NewDrawShot(PlayerSession session, float claimedCharge)
    {
        var p = session.State;
        var tool = ActiveTool(p);
        if (!DrawWeaponRules.IsDrawWeapon(tool))
        {
            return null;
        }

        double since = _drawLastShotAt.TryGetValue(p.PlayerId, out var at) ? _uptime - at : double.PositiveInfinity;
        _drawLastShotAt[p.PlayerId] = _uptime;
        return (p, DrawWeaponRules.ShotProfile(tool, DrawWeaponRules.GrantedCharge(tool, claimedCharge, since)));
    }
}
