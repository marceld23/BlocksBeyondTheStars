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

/// <summary>
/// Blueprints for credits (#4234). A counter whose data says <c>"blueprints": true</c> (the sage) has one blueprint on
/// offer on every <see cref="MarketRules.BlueprintOfferEveryDays"/>-th day — which days is a stable function of the place
/// (<c>(day + Pick(seed, place, "blueprint_day", 0, every)) % every == 0</c>) — and a visiting trader's ship has one on
/// about every second visit (<c>Pick(seed, visitKey, "blueprint_visit", 0, 2) == 0</c>). The blueprint itself is
/// <c>MarketMath.Pick(seed, place, "blueprint", day-or-0, candidates)</c> over the candidates in key order: a blueprint
/// with a valued, non-empty unlock cost that is never hidden (<see cref="BlueprintDefinition.HiddenUntil"/> empty — the
/// story's own blueprints all are). The offer is the place's, not one player's: buying it does not take it off the shelf.
/// <para>A counter with blueprints of its own has one of them on offer every day, in turn (#4446) — or all of them, one row
/// each (#4927, <see cref="MarketCounter.BlueprintsAll"/>).</para>
/// <para>Buying replaces only the unlock materials: the knowledge threshold and the prerequisites still hold, the research
/// place (the cockpit) does not. The unlock itself runs the research path's tail (<see cref="CompleteBlueprintUnlock"/>),
/// so the message, the achievement, the event and the hints are the same. The normal unlock is unchanged.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The blueprints a counter may offer, in key order (worked out once — the content never changes in a run).</summary>
    private List<BlueprintDefinition>? _marketBlueprintCandidates;

    /// <summary>The blueprint rows of the quote: none when the counter has no blueprint on offer today (or this visit).</summary>
    private IEnumerable<MarketBlueprintLine> MarketBlueprintLinesOf(PlayerSession session, MarketView view)
    {
        foreach (var bp in MarketBlueprintsOnOffer(view))
        {
            int price = MarketBlueprintPrice(view, bp);
            yield return new MarketBlueprintLine
            {
                Blueprint = bp.Key,
                Price = price,
                Refusal = MarketBlueprintRefusal(session, bp, price) ?? string.Empty,
            };
        }
    }

    /// <summary>What the counter has on offer now: all of its own blueprints (#4927), or the one of the day — or nothing.</summary>
    private List<BlueprintDefinition> MarketBlueprintsOnOffer(MarketView view)
        => view.Counter is { BlueprintsAll: true } all ? OwnBlueprints(all)
            : MarketBlueprintOnOffer(view) is { } one ? new List<BlueprintDefinition> { one }
            : new List<BlueprintDefinition>();

    /// <summary>A counter's own blueprints, in their order. A key the content does not hold is skipped (the content check
    /// reports it).</summary>
    private List<BlueprintDefinition> OwnBlueprints(MarketCounter counter)
        => counter.BlueprintKeys.Where(k => _content.Blueprints.ContainsKey(k)).Select(k => _content.Blueprints[k]).ToList();

    /// <summary>The blueprint the counter has on offer now, or null.</summary>
    private BlueprintDefinition? MarketBlueprintOnOffer(MarketView view)
    {
        long seed = _meta.Seed;
        string key = view.Place.Key;
        long slot;
        if (view.Place.Visitor)
        {
            if (MarketMath.Pick(seed, key, "blueprint_visit", 0, 2) != 0)
            {
                return null;
            }

            slot = 0;
        }
        else
        {
            if (view.Counter is { BlueprintKeys.Count: > 0 } own)
            {
                return OwnBlueprintOnOffer(own, key, view.Day);
            }

            int every = Math.Max(1, _content.Market.Rules.BlueprintOfferEveryDays);
            if (view.Counter is not { Blueprints: true } || (view.Day + MarketMath.Pick(seed, key, "blueprint_day", 0, every)) % every != 0)
            {
                return null;
            }

            slot = view.Day;
        }

        var candidates = MarketBlueprintCandidates();
        int pick = MarketMath.Pick(seed, key, "blueprint", slot, candidates.Count);
        return pick < 0 ? null : candidates[pick];
    }

    /// <summary>#4446: the blueprint a counter with its own list (<see cref="MarketCounter.BlueprintKeys"/>, the DISTRU counter)
    /// has on offer on <paramref name="day"/>: one of them every day, in turn, from a start fixed by the place.</summary>
    private BlueprintDefinition? OwnBlueprintOnOffer(MarketCounter counter, string place, long day)
    {
        var own = OwnBlueprints(counter);
        if (own.Count == 0)
        {
            return null;
        }

        long start = Math.Max(0, MarketMath.Pick(_meta.Seed, place, "blueprint_turn", 0, own.Count));
        long turn = (day + start) % own.Count;
        return own[(int)(turn < 0 ? turn + own.Count : turn)];
    }

    /// <summary>Test seam (#4446): the key of the blueprint the counter of <paramref name="theme"/> at <paramref name="place"/>
    /// has on offer on <paramref name="day"/> by its own list, or "" when the counter names none.</summary>
    internal string OwnBlueprintOnOfferForTest(string theme, string place, long day)
        => MarketCounters.Of(_content.Market, theme) is { } counter ? OwnBlueprintOnOffer(counter, place, day)?.Key ?? string.Empty : string.Empty;

    /// <summary>The blueprints a counter may sell: a non-empty unlock cost with a value, never hidden — sorted by key.</summary>
    private List<BlueprintDefinition> MarketBlueprintCandidates()
        => _marketBlueprintCandidates ??= _content.Blueprints.Values
            .Where(bp => bp.UnlockCost.Count > 0 && _content.MarketValues.Of(bp.UnlockCost) > 0 && string.IsNullOrWhiteSpace(bp.HiddenUntil))
            .OrderBy(bp => bp.Key, StringComparer.Ordinal)
            .ToList();

    /// <summary>What the blueprint costs this player: the shared blueprint price less the flower discount, rounded like a
    /// buy price (to the nearest credit, at least 1); 0 in creative mode.</summary>
    private int MarketBlueprintPrice(MarketView view, BlueprintDefinition bp)
    {
        if (view.Free)
        {
            return 0;
        }

        double raw = MarketCounters.BlueprintPrice(_content.Market, _content.MarketValues, bp) * (1.0 - Math.Clamp(view.Discount, 0, 1));
        return Math.Max(1, (int)Math.Round(raw, MidpointRounding.AwayFromZero));
    }

    /// <summary>Why this player cannot buy <paramref name="bp"/> for <paramref name="price"/>, or null: already known, too
    /// little knowledge, a missing prerequisite, too few credits — in that order.</summary>
    private string? MarketBlueprintRefusal(PlayerSession session, BlueprintDefinition bp, int price)
    {
        var p = session.State;
        if (p.UnlockedBlueprints.Contains(bp.Key))
        {
            return "@srv.unlock.already";
        }

        if (p.KnowledgePoints < bp.KnowledgeCost)
        {
            return "@srv.unlock.knowledge";
        }

        if (bp.Prerequisites.Any(pre => !p.UnlockedBlueprints.Contains(pre)))
        {
            return "@srv.unlock.prerequisite";
        }

        OpenWallet(p); // a character from before the currency gets its starting balance first, as on any payment
        return price > 0 && p.Credits < price ? "@srv.market.no_credits" : null;
    }

    /// <summary>Buys a blueprint the counter has on offer: it must be on offer now, the player must be able to
    /// research it (knowledge, prerequisites) and pay; a share of the price flows into the purse.</summary>
    private MarketTradeResult BuyMarketBlueprint(PlayerSession session, MarketView view, string blueprint)
    {
        var fail = new MarketTradeResult { Item = blueprint };
        if (MarketBlueprintsOnOffer(view).Find(b => b.Key == blueprint) is not { } bp)
        {
            fail.Reason = "@srv.market.not_offered";
            return fail;
        }

        int price = MarketBlueprintPrice(view, bp);
        string? refusal = MarketBlueprintRefusal(session, bp, price);
        if (refusal is not null || !TrySpendCredits(session.State, price))
        {
            fail.Reason = refusal ?? "@srv.market.no_credits";
            return fail;
        }

        if (!view.Free)
        {
            double purse = MarketPurse(view.Place.Key, view.Place.Kind);
            SetMarketPurse(view.Place.Key, view.Place.Kind, purse + price * _content.Market.Rules.PurseShareOfSpending);
        }

        CompleteBlueprintUnlock(session, bp);
        OnMarketTraded(session, view.Place, bp.Key, 1, sold: false);
        return new MarketTradeResult { Success = true, Item = bp.Key, Units = 1, Credits = -price };
    }

    /// <summary>The tail every blueprint unlock shares (research at the cockpit, a purchase at a counter): the blueprint is
    /// learnt, the "Researcher" ladder counts, the player hears it, the research event fires and the hints the blueprint
    /// opens are given. Materials and knowledge are the caller's.</summary>
    private void CompleteBlueprintUnlock(PlayerSession session, BlueprintDefinition bp)
    {
        session.State.UnlockedBlueprints.Add(bp.Key);
        OnAchievementResearch(session); // "Researcher" ladder (#1102)

        // Localized frame + the blueprint's own localized display name (falls back to the raw key).
        Send(session, new ServerMessage
        {
            Text = Localize(session.Locale, "srv.unlock.done")
                .Replace("{name}", LocalizedName(session.Locale, bp.NameKey, bp.Key)),
        });
        SendInventory(session);
        RaiseGameEvent(session, GameEventKeys.ResearchAny, bp.Key); // #2465
        OnCrystalBlueprintUnlockedHint(session, bp.Key); // #2257: the comm radio opens the Crystal Net tab, the conduit the net

        // #2249: the bio lab's blueprints open things no recipe list shows — where the lab is built, and the Change tab.
        if (bp.Key == Shared.Bio.BioItems.LabBlueprint)
        {
            ShipAiHintOnce(session, "bio_lab_unlocked");
        }
        else if (bp.Key == Shared.Bio.BioItems.TuningBlueprint)
        {
            ShipAiHintOnce(session, "bio_tuning_unlocked");
        }
    }

    // ---------------- Test seams ----------------

    /// <summary>Test seam (#4234): the blueprint keys a counter may offer, in key order.</summary>
    internal IReadOnlyList<string> MarketBlueprintCandidatesForTest() => MarketBlueprintCandidates().Select(bp => bp.Key).ToList();
}
