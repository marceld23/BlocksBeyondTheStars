// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Plans that teach a blueprint (#4504, <see cref="Shared.Definitions.ItemDefinition.TeachesBlueprint"/> — the Guardian
/// speeder plan from an old SPS garage). Taking one out of a world chest teaches its blueprint to the taker once, and the
/// plan stays in the backpack; using it (right-click with it in hand) teaches whoever does not know the blueprint yet and
/// uses it up — so the finder can hand it to a friend. A player who already knows it keeps the plan. The blueprint itself
/// is hidden (<c>hiddenUntil: blueprint:&lt;key&gt;</c>), so the plan is the only way to it besides Creative's unlock-all.
/// No state of its own: the player's <c>UnlockedBlueprints</c> is the record.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>A stack of <paramref name="itemKey"/> just moved from a world container into the player's backpack: a
    /// plan teaches its blueprint (once — a player who knows it hears nothing).</summary>
    private void LearnFromTakenItem(PlayerSession session, string itemKey)
    {
        if (_content.GetItem(itemKey)?.TeachesBlueprint is { Length: > 0 } key
            && _content.GetBlueprint(key) is { } bp
            && !session.State.UnlockedBlueprints.Contains(bp.Key))
        {
            CompleteBlueprintUnlock(session, bp); // the "blueprint learned" line, the Researcher ladder, the research event
            _repo.SavePlayer(session.State);
        }
    }

    /// <summary>The player uses a plan (the consume path). True when <paramref name="itemKey"/> is a plan — handled here,
    /// learnt or refused with the reason; false for every other item.</summary>
    private bool TryUsePlan(PlayerSession session, string itemKey)
    {
        if (_content.GetItem(itemKey)?.TeachesBlueprint is not { Length: > 0 } key)
        {
            return false;
        }

        var p = session.State;
        if (!p.Inventory.Has(itemKey, 1))
        {
            Reject(session, "consume", "@srv.misc.no_item");
            return true;
        }

        if (_content.GetBlueprint(key) is not { } bp)
        {
            Reject(session, "consume", "@srv.misc.not_consumable");
            return true;
        }

        if (p.UnlockedBlueprints.Contains(bp.Key))
        {
            Reject(session, "consume", "@srv.plan.known"); // keep it: a friend may still need it
            return true;
        }

        p.Inventory.Remove(itemKey, 1);
        CompleteBlueprintUnlock(session, bp); // sends the inventory too
        _repo.SavePlayer(p);
        return true;
    }
}
