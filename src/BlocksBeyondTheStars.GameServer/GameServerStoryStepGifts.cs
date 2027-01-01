// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What VEGA gives a player: a blueprint (#4872) or items (#4876) — for a finished step, an order, a section.</summary>
public sealed partial class GameServer
{
    /// <summary>Seconds between two requests to make room for a gift.</summary>
    private const double GiftRoomLineSeconds = 60.0;

    /// <summary>
    /// VEGA gives the player a blueprint, whatever it builds on. That is no research: no <c>research:any</c>, nothing for the
    /// "Researcher" ladder. False when the player knows it already (or it does not exist). Somebody else's gift names its own
    /// line (<paramref name="lineKey"/>, <c>{name}</c> = the blueprint).
    /// </summary>
    private bool GiveBlueprint(PlayerSession s, string key, string lineKey = "srv.path.blueprint")
    {
        if (_content.GetBlueprint(key) is not { } blueprint || !s.State.UnlockedBlueprints.Add(key))
        {
            return false;
        }

        Send(s, new ServerMessage
        {
            Text = Localize(s.Locale, lineKey).Replace("{name}", LocalizedName(s.Locale, blueprint.NameKey, blueprint.Key)),
        });
        SendInventory(s);
        CloseResearchSteps(s, key);
        MarkJournalDirty(s);
        _repo.SavePlayer(s.State);
        return true;
    }

    /// <summary>A gift raises no research event, so an open step that asks the player to research exactly this blueprint would
    /// wait for good: it counts the gift, silently. (A lead bridge looks at the blueprint itself, in its own pass.)</summary>
    private void CloseResearchSteps(PlayerSession s, string blueprint)
    {
        foreach (var step in StepsWaitingFor(s, GameEventKeys.ResearchAny))
        {
            if (Array.IndexOf(step.Args, blueprint) < 0 || !s.State.StepProgress.TryGetValue(step.ProgressKey, out int count))
            {
                continue;
            }

            if (count + 1 < step.Required)
            {
                s.State.StepProgress[step.ProgressKey] = count + 1;
            }
            else
            {
                CompleteStep(s, step, silent: true);
            }
        }
    }

    /// <summary>
    /// What a finished step gives (<c>onComplete.blueprints</c> / <c>items</c>) — also when it completed silently: a later step
    /// needs it all the same. Safe to call again (a replay, a quest started once more): a known blueprint is left out, items
    /// come once per player and step.
    /// </summary>
    private void GiveStepGifts(PlayerSession s, CompiledStep step)
    {
        if (step.Def.OnComplete is not { } gifts)
        {
            return;
        }

        foreach (string blueprint in gifts.Blueprints ?? new List<string>())
        {
            GiveBlueprint(s, blueprint);
        }

        var m = MilestonesOf(s);
        if (gifts.Items is { Count: > 0 } && !m.Contains(StoryPackKeys.StepGave(step.Pack.Id, step.Id))
            && m.Add(StoryPackKeys.StepOwes(step.Pack.Id, step.Id)))
        {
            s.Story.OwedGifts?.Add(step.ProgressKey); // null: the first look at the milestones is still ahead and finds it
            HandOverOwedGifts(s);
        }
    }

    /// <summary>
    /// Hands over what finished steps still owe the player — at once, and in the 1 Hz pass while there was no room. A done step
    /// cannot be undone, so the debt is a milestone and survives a restart; VEGA asks for room at once, then once a minute.
    /// </summary>
    private void HandOverOwedGifts(PlayerSession s)
    {
        if (!s.Joined || s.Spectating)
        {
            return;
        }

        var owed = s.Story.OwedGifts ??= FindOwedGifts(s);
        if (owed.Count == 0)
        {
            return;
        }

        var waiting = new List<string>();
        foreach (string progressKey in owed.ToList())
        {
            if (!_stepByProgressKey.TryGetValue(progressKey, out var step) || !PackRunsFor(s, step.Pack))
            {
                continue;
            }

            var items = step.Def.OnComplete!.Items;
            string names = string.Join(", ", items.Select(i => GiftName(s, i)));
            if (!HandOver(s, items))
            {
                waiting.Add(names);
                continue;
            }

            owed.Remove(progressKey);
            MilestonesOf(s).Remove(StoryPackKeys.StepOwes(step.Pack.Id, step.Id));
            MilestonesOf(s).Add(StoryPackKeys.StepGave(step.Pack.Id, step.Id));
            _repo.SavePlayer(s.State);
            Send(s, new ServerMessage { Text = Localize(s.Locale, "srv.path.items").Replace("{name}", names) });
        }

        AskRoomForGifts(s, waiting);
    }

    private List<string> FindOwedGifts(PlayerSession s)
        => _stepByProgressKey.Where(e => e.Value.Def.OnComplete?.Items is { Count: > 0 }
                                         && MilestonesOf(s).Contains(StoryPackKeys.StepOwes(e.Value.Pack.Id, e.Value.Id)))
            .Select(e => e.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();

    private string GiftName(PlayerSession s, ItemAmount item)
        => item.Count + " " + LocalizedName(s.Locale, _content.GetItem(item.Item)?.NameKey, item.Item);

    /// <summary>VEGA asks for room while gifts wait for it: at once, then at most once a minute.</summary>
    private void AskRoomForGifts(PlayerSession s, IReadOnlyCollection<string> waiting)
    {
        if (waiting.Count == 0)
        {
            s.Story.GiftRoomLineAt = double.NegativeInfinity; // the next wait asks at once
            return;
        }

        if (_uptime < s.Story.GiftRoomLineAt)
        {
            return;
        }

        s.Story.GiftRoomLineAt = _uptime + GiftRoomLineSeconds;
        Send(s, new ServerMessage { Text = Localize(s.Locale, "srv.path.items_room").Replace("{name}", string.Join(", ", waiting)) });
    }

    /// <summary>
    /// Hands items over, all or nothing: into the backpack, what does not fit into the hold of the player's own ship. False
    /// when there is no room — then nothing was given and the caller keeps the debt. Never onto the ground.
    /// </summary>
    private bool HandOver(PlayerSession s, IReadOnlyList<ItemAmount> items)
    {
        var pool = MaterialPool.WithParkedHold(_content, s.State, ShipOf(s)); // the player's own ship, never the cursor's
        if (!pool.CanFit(items))
        {
            return false;
        }

        foreach (var item in items)
        {
            pool.Add(item.Item, item.Count);
        }

        SendInventory(s);
        PersistFleet(s); // the hold is a row of its own: the note that the gift was given must not outlive the gift
        return true;
    }
}
