// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The bare fist on hard material (#4621, rules in <see cref="BareFistRules"/>): in a Hard Survival world a swing
/// without a tool counts on a block that asks for a drill, and every hit costs a little health — more, the further the
/// block is cracked. Nothing else about mining changes: protection is checked before, the block breaks and drops as usual.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Whether the bare fist may work on the block: a Hard Survival world and a block the weakest pickaxe could
    /// break too. The client asks the same rule before it keeps a held button hitting.</summary>
    private bool FistMayBreak(ToolProperties tool, BlockDefinition block)
        => Rules.DeathPenalty == DeathPenalty.Revive && BareFistRules.Covers(tool, block);

    /// <summary>The price of one hit that leaves the block cracked by <paramref name="cracked"/>. False — and the player is
    /// told — when the hit would leave less than <see cref="BareFistRules.HealthFloor"/>: then it does not count at all.
    /// Armour does not help against one's own fist, but the body's own healing waits as after any hit (#3794). A player whom
    /// nothing can hurt (god mode, a Creative override) pays nothing.</summary>
    private bool PayForFistHit(PlayerSession session, float cracked)
    {
        var p = session.State;
        if (!PlayerTakesDamage(p))
        {
            return true;
        }

        float hurt = BareFistRules.Hurt(cracked);
        if (p.Health - hurt < BareFistRules.HealthFloor)
        {
            Reject(session, "mine", "@srv.mine.fist_too_hurt");
            return false;
        }

        NoteHitForHealing(p, DamagePlayer(p, hurt));
        SendPlayerState(session);
        if (!session.Hazards.FistHintTold)
        {
            session.Hazards.FistHintTold = true;
            Send(session, new ServerMessage { Text = Localize(session.Locale, "srv.mine.fist_hint") });
        }

        return true;
    }
}
